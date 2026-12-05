using System;
using System.Reflection;
using SPTushonka.Reflection.Patching;
using UnityEngine;

namespace AmandsGraphics.Core;

/// <summary>
/// Flashlight range/intensity (4.1 Flashlight feature). In 4.1 the lights lived in a field called
/// "light_0" on TacticalComboVisualController; in 1.3.5 it is the typed array `_lights`, so no Traverse
/// is needed. Values are re-applied on every beam update, because the game refreshes them on toggle.
/// </summary>
internal static class FlashlightControl
{
    public static void Apply(TacticalComboVisualController controller)
    {
        if (controller == null) return;

        var config = Plugin.AmandsPlugin.FlashlightEnabled;
        if (config == null || !config.Value) return;

        float range = Plugin.AmandsPlugin.FlashlightRange != null ? Plugin.AmandsPlugin.FlashlightRange.Value : 0f;
        float intensity = Plugin.AmandsPlugin.FlashlightIntensity != null ? Plugin.AmandsPlugin.FlashlightIntensity.Value : 0f;
        if (range <= 0f && intensity <= 0f) return;

        try
        {
            var lights = controller._lights;
            if (lights == null) return;

            for (int i = 0; i < lights.Length; i++)
            {
                var light = lights[i];
                if (light == null) continue;

                if (range > 0f) light.range = range;
                if (intensity > 0f) light.intensity = intensity;
            }

            Note($"lights={lights.Length} range={range:0.##} intensity={intensity:0.##}");
        }
        catch (Exception ex)
        {
            ALog.Warn($"[ags] flashlight failed: {ex.GetType().Name}: {ex.Message}");
        }
    }

    private static int _nextLog;

    private static void Note(string what)
    {
        int now = Environment.TickCount;
        if (now < _nextLog) return;
        _nextLog = now + 5000;
        ALog.Info($"[ags] flashlight: {what}");
    }
}

/// <summary>Beams are rebuilt on every toggle/equip; tint them afterwards.</summary>
public sealed class FlashlightPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() =>
        typeof(TacticalComboVisualController).GetMethod(
            nameof(TacticalComboVisualController.UpdateBeams),
            BindingFlags.Instance | BindingFlags.Public)
        ?? throw new MissingMethodException(typeof(TacticalComboVisualController).FullName, "UpdateBeams");

    [PatchPostfix]
    private static void Postfix(TacticalComboVisualController __instance)
    {
        try { FlashlightControl.Apply(__instance); } catch { }
    }
}
