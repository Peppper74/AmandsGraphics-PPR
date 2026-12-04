using System;
using System.Collections.Generic;
using System.Reflection;
using EFT;
using UnityEngine;
using Il2CppInterop.Runtime.InteropTypes;
using RenderStackStructure.Volumes;
using SPTushonka.Reflection.Patching;

namespace AmandsGraphics.Diag;

/// <summary>
/// Read-only dump of the render stack that the 1.3.5 client actually builds.
/// Every entry point is wrapped: a throw inside a Harmony postfix on a native-called
/// method would otherwise end the process.
/// </summary>
internal static class CameraDump
{
    private static readonly HashSet<int> DumpedCameras = new();
    private static string _activeVolumesSignature;
    private const int MaxItems = 120;

    public static void DumpCamera(GameObject go, string source)
    {
        if (go == null) return;

        int id;
        try { id = go.GetInstanceID(); }
        catch { return; }

        if (!DumpedCameras.Add(id)) return;

        try
        {
            DiagRefs.Log.LogInfo($"[diag] --- camera dump ({source}): '{go.name}' ---");
            DumpComponents(go);
            DumpVolume(go);
            RenderStackDump.Dump(go, source);
        }
        catch (Exception ex)
        {
            DiagRefs.Log.LogWarning($"[diag] camera dump '{go.name}' failed: {ex.GetType().Name}: {ex.Message}");
        }
    }

    private static void DumpComponents(GameObject go)
    {
        var components = go.GetComponents<Component>();
        int count = components?.Length ?? 0;
        DiagRefs.Log.LogInfo($"[diag] components: {count}");

        for (int i = 0; i < count && i < MaxItems; i++)
        {
            var c = components[i];
            if (c == null) continue;
            DiagRefs.Log.LogInfo($"[diag]   [{i}] {TypeName(c)}");
        }
    }

    private static void DumpVolume(GameObject go)
    {
        var volume = go.GetComponent<RenderStackVolume>();
        if (volume == null)
        {
            DiagRefs.Log.LogInfo("[diag] RenderStackVolume: none on this object");
            return;
        }

        DiagRefs.Log.LogInfo($"[diag] RenderStackVolume: {TypeName(volume)} global={Str(() => volume.IsGlobal.ToString())} priority={Str(() => volume.Priority.ToString())}");

        var props = volume.Properties;
        if (props == null)
        {
            DiagRefs.Log.LogInfo("[diag] volume properties: null");
            return;
        }

        // IL2CPP hands back an interface proxy; the concrete backing store is a List<T>.
        var list = props.TryCast<Il2CppSystem.Collections.Generic.List<RenderStackVolumeProperty>>();
        int n;
        if (list != null) n = list.Count;
        else { try { n = props.Count; } catch { n = -1; } }

        DiagRefs.Log.LogInfo($"[diag] volume properties: {n} (asList={list != null})");
        for (int i = 0; i < n && i < MaxItems; i++)
        {
            RenderStackVolumeProperty p;
            try { p = list != null ? list[i] : props[i]; }
            catch (Exception ex)
            {
                DiagRefs.Log.LogWarning($"[diag]   prop[{i}] read failed: {ex.GetType().Name}");
                continue;
            }

            if (p == null) continue;
            DiagRefs.Log.LogInfo($"[diag]   prop[{i}] {TypeName(p)} fields={Str(() => p.Fields.ToString())} params={Str(() => (p.Parameters?.Length ?? -1).ToString())}");
        }
    }

    /// <summary>All volumes currently active in the scene — shows which profile set the FPS camera resolves.</summary>
    public static void ActiveVolumes(string source)
    {
        try
        {
            var all = RenderStackVolume.FindActive();
            int n = all?.Length ?? 0;

            // re-log whenever the resolved set changes (menu -> raid -> optic camera, etc.)
            var names = new List<string>();
            for (int i = 0; i < n && i < 40; i++)
            {
                var v = all[i];
                if (v != null) names.Add(Str(() => v.name));
            }
            string signature = n + "|" + string.Join(",", names);
            if (signature == _activeVolumesSignature) return;
            _activeVolumesSignature = signature;

            DiagRefs.Log.LogInfo($"[diag] active RenderStackVolumes ({source}): {n}");
            for (int i = 0; i < n && i < 40; i++)
            {
                var v = all[i];
                if (v == null) continue;
                DiagRefs.Log.LogInfo($"[diag]   vol[{i}] '{Str(() => v.name)}' type={TypeName(v)} global={Str(() => v.IsGlobal.ToString())} prio={Str(() => v.Priority.ToString())}");
            }
        }
        catch (Exception ex)
        {
            DiagRefs.Log.LogWarning($"[diag] FindActive failed: {ex.GetType().Name}: {ex.Message}");
        }
    }

    /// <summary>Dumps every camera in the scene — the answer that does not depend on Prism still being wired.</summary>
    public static void AllCameras(string source)
    {
        try
        {
            var cams = Camera.allCameras;
            int n = cams?.Length ?? 0;
            DiagRefs.Log.LogInfo($"[diag] cameras in scene ({source}): {n}");
            for (int i = 0; i < n && i < 12; i++)
            {
                var cam = cams[i];
                if (cam == null) continue;
                DumpCamera(cam.gameObject, $"{source}/allCameras[{i}]");
            }
        }
        catch (Exception ex)
        {
            DiagRefs.Log.LogWarning($"[diag] Camera.allCameras failed: {ex.GetType().Name}: {ex.Message}");
        }
    }

    private static string TypeName(object o)
    {
        // Il2CppInterop generates one proxy class per game type, so GetType() already carries it.
        try { return o.GetType().FullName; }
        catch { return "<unknown>"; }
    }

    private static string Str(Func<string> f)
    {
        try { return f() ?? "null"; }
        catch (Exception ex) { return "<err:" + ex.GetType().Name + ">"; }
    }
}

/// <summary>Prism still drives the per-location post-processing in 4.x; does it in 1.3.5?</summary>
internal sealed class PrismOnEnablePatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() =>
        typeof(PrismEffects).GetMethod(nameof(PrismEffects.OnEnable), BindingFlags.Instance | BindingFlags.Public);

    [PatchPostfix]
    private static void Postfix(PrismEffects __instance)
    {
        try
        {
            DiagRefs.Log.LogInfo($"[diag] PrismEffects.OnEnable on '{__instance.gameObject.name}'");
            CameraDump.DumpCamera(__instance.gameObject, "Prism.OnEnable");
            CameraDump.ActiveVolumes("Prism.OnEnable");
        }
        catch (Exception ex) { DiagRefs.Log.LogWarning($"[diag] Prism dump: {ex.GetType().Name}: {ex.Message}"); }
    }
}

/// <summary>FastBlur on the FPS camera is the 4.x anchor for the hit-effect path.</summary>
internal sealed class FastBlurStartPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() =>
        typeof(FastBlur).GetMethod(nameof(FastBlur.Start), BindingFlags.Instance | BindingFlags.Public);

    [PatchPostfix]
    private static void Postfix(FastBlur __instance)
    {
        try
        {
            DiagRefs.Log.LogInfo($"[diag] FastBlur.Start on '{__instance.gameObject.name}'");
            if (__instance.gameObject.name == "FPS Camera")
                CameraDump.DumpCamera(__instance.gameObject, "FastBlur.Start");
        }
        catch (Exception ex) { DiagRefs.Log.LogWarning($"[diag] FastBlur dump: {ex.GetType().Name}: {ex.Message}"); }
    }
}

/// <summary>Counts HBAO_Core usage: proves whether the legacy HBAO component is still live or superseded by RenderStack's HbaoFeature.</summary>
internal sealed class HbaoApplyPresetPatch : ModulePatch
{
    private static int _calls;

    protected override MethodBase GetTargetMethod() =>
        typeof(HBAO_Core).GetMethod(nameof(HBAO_Core.ApplyPreset), BindingFlags.Instance | BindingFlags.Public);

    [PatchPostfix]
    private static void Postfix(HBAO_Core __instance)
    {
        try
        {
            int n = ++_calls;
            if (n <= 3 || n % 100 == 0)
                DiagRefs.Log.LogInfo($"[diag] HBAO_Core.ApplyPreset call #{n} on '{__instance.gameObject.name}'");
            CameraDump.DumpCamera(__instance.gameObject, "HBAO.ApplyPreset");
        }
        catch { }
    }
}

/// <summary>Player.Init fires on every player including bots; it is the reliable "raid is live" marker.</summary>
internal sealed class PlayerInitPatch : ModulePatch
{
    private static bool _localSeen;

    protected override MethodBase GetTargetMethod()
    {
        var m = typeof(Player).GetMethod(nameof(Player.Init), BindingFlags.Instance | BindingFlags.Public);
        return m ?? throw new MissingMethodException(typeof(Player).FullName, nameof(Player.Init));
    }

    [PatchPostfix]
    private static void Postfix(Player __instance)
    {
        try
        {
            if (__instance == null || !__instance.IsYourPlayer) return;

            if (!_localSeen)
            {
                _localSeen = true;
                DiagRefs.Log.LogInfo("[diag] local Player.Init seen");
            }

            // the raid camera is not necessarily up at this exact moment - dump whatever exists now,
            // the scanner picks up the rest a beat later
            CameraDump.AllCameras("Player.Init");
            CameraDump.ActiveVolumes("Player.Init");
        }
        catch (Exception ex) { DiagRefs.Log.LogWarning($"[diag] Player dump: {ex.GetType().Name}: {ex.Message}"); }
    }
}

/// <summary>
/// Polls the camera set every couple of seconds. This is the anchor that survives the removal of
/// Prism/FastBlur/HBAO from the camera: it reports the real raid camera and its component list.
/// </summary>
public sealed class DiagTicker : MonoBehaviour
{
    public DiagTicker(IntPtr ptr) : base(ptr) { }

    private float _nextScan;
    private int _scans;

    public void Update()
    {
        try
        {
            float now = Time.time;
            if (now < _nextScan) return;
            _nextScan = now + 2f;

            string scene = "?";
            try { scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name; } catch { }

            var cams = Camera.allCameras;
            int n = cams?.Length ?? 0;
            for (int i = 0; i < n && i < 12; i++)
            {
                var cam = cams[i];
                if (cam == null) continue;
                CameraDump.DumpCamera(cam.gameObject, $"scan[{i}] scene={scene}");
            }

            var fps = GameObject.Find("FPS Camera RS");
            if (fps == null) fps = GameObject.Find("FPS Camera");
            if (fps != null)
            {
                CameraDump.DumpCamera(fps, $"scan/find scene={scene}");
                RenderStackDump.Dump(fps, $"scan/find scene={scene}");
            }

            CameraDump.ActiveVolumes($"scan scene={scene}");

            if (++_scans <= 10 && n > 0)
                DiagRefs.Log.LogInfo($"[diag] scan #{_scans}: scene='{scene}' cameras={n}");
        }
        catch { }
    }
}

/// <summary>Night vision path: NoiseIntensity/ApplySettings are the 4.x NVG features.</summary>
internal sealed class NightVisionStartSwitchPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() =>
        typeof(BSG.CameraEffects.NightVision).GetMethod(nameof(BSG.CameraEffects.NightVision.StartSwitch), BindingFlags.Instance | BindingFlags.Public);

    [PatchPostfix]
    private static void Postfix(BSG.CameraEffects.NightVision __instance)
    {
        try
        {
            DiagRefs.Log.LogInfo($"[diag] NightVision.StartSwitch on '{__instance.gameObject.name}' noise={__instance.NoiseIntensity} on={__instance.On}");
        }
        catch { }
    }
}
