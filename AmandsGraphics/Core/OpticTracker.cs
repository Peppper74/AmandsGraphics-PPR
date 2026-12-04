using System;
using System.Reflection;
using EFT;
using EFT.CameraControl;
using EFT.InventoryLogic;
using SPTushonka.Reflection.Patching;
using UnityEngine;

namespace AmandsGraphics.Core;

/// <summary>
/// Tracks the two objects the aim-dependent effects need: the local player and the optic's back lens
/// (the glass the eye sits behind — the 4.1 mod focused DOF on it).
///
/// In 4.1 the lens was found from OpticSight.OnEnable. The 1.3.5 optic camera is
/// GameplayCameraOptic(Clone) + OpticCameraUpdaterRs and OpticSight may no longer fire, so there is a
/// name-based fallback that only runs while the player is actually aiming.
/// </summary>
internal static class OpticTracker
{
    public static Player Player;
    public static Transform BackLens;
    public static SightComponent Sight;

    private static float _nextLensSearch;
    private static bool _opticSightSeen;
    private static bool _playerSeen;

    public static void OnLocalPlayer(Player player)
    {
        if (player == null) return;
        Player = player;

        if (!_playerSeen)
        {
            _playerSeen = true;
            ALog.Info($"[ags] local player tracked ({(player.IsYourPlayer ? "local" : "other")})");
        }
    }

    public static void OnOpticSight(OpticSight sight)
    {
        try
        {
            var go = sight.gameObject;
            if (!_opticSightSeen)
            {
                _opticSightSeen = true;
                ALog.Info($"[ags] OpticSight.OnEnable fired on '{go.name}' — optic path is alive");
            }

            var t = go.transform;
            int n = t.childCount;
            for (int i = 0; i < n; i++)
            {
                var child = t.GetChild(i);
                if (child == null) continue;

                string name = null;
                try { name = child.name; } catch { }
                if (name != null && name.Contains("backLens"))
                {
                    BackLens = child;
                    ALog.Info($"[ags] back lens found: '{name}'");
                }
            }

            try
            {
                var controllers = go.GetComponentInParent<SightModVisualControllers>();
                if (controllers != null && controllers.SightMod != null) Sight = controllers.SightMod;
            }
            catch (Exception ex)
            {
                ALog.Warn($"[ags] SightModVisualControllers lookup failed: {ex.GetType().Name}");
            }
        }
        catch (Exception ex)
        {
            ALog.Warn($"[ags] optic sight probe failed: {ex.GetType().Name}: {ex.Message}");
        }
    }

    /// <summary>Last-resort lookup, throttled: only called while aiming through an optic.</summary>
    public static void TryFindBackLensFallback()
    {
        if (BackLens != null) return;
        if (Time.time < _nextLensSearch) return;
        _nextLensSearch = Time.time + 2f;

        try
        {
            var found = GameObject.Find("backLens");
            if (found != null)
            {
                BackLens = found.transform;
                ALog.Info("[ags] back lens found by name fallback");
            }
        }
        catch { }
    }

    public static void Reset()
    {
        Player = null;
        BackLens = null;
        Sight = null;
    }
}

/// <summary>Player.Init fires for every player; only the local one is stored.</summary>
public sealed class PlayerInitPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        var method = typeof(Player).GetMethod(nameof(Player.Init), BindingFlags.Instance | BindingFlags.Public);
        return method ?? throw new MissingMethodException(typeof(Player).FullName, nameof(Player.Init));
    }

    [PatchPostfix]
    private static void Postfix(Player __instance)
    {
        try
        {
            if (__instance != null && __instance.IsYourPlayer) OpticTracker.OnLocalPlayer(__instance);
        }
        catch { }
    }
}

/// <summary>4.1 anchor for the back lens; kept, but the port does not depend on it firing.</summary>
public sealed class OpticSightPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() =>
        typeof(OpticSight).GetMethod(nameof(OpticSight.OnEnable), BindingFlags.Instance | BindingFlags.Public);

    [PatchPostfix]
    private static void Postfix(OpticSight __instance)
    {
        try
        {
            OpticTracker.OnOpticSight(__instance);
        }
        catch { }
    }
}
