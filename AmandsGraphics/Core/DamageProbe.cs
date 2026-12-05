using System;
using System.Reflection;
using RenderStackStructure.ImageEffects.DesaturateStructure;
using SPTushonka.Reflection.Patching;

namespace AmandsGraphics.Core;

/// <summary>
/// Temporary probe: what actually changes when the player takes damage. HealthDesaturate reads 0 both
/// idle and in pain, so the pain colour loss must be carried by another field; this logs the state of
/// the Desaturate effect right after OnPlayerDamaged.
/// </summary>
internal static class DamageProbe
{
    private static int _nextLog;

    public static void OnDamaged()
    {
        int now = Environment.TickCount;
        if (now < _nextLog) return;
        _nextLog = now + 1000;

        try
        {
            var renderer = RenderStackBridge.MainRenderer();
            if (renderer == null) { ALog.Info("[ags] damage probe: no renderer"); return; }

            var desaturate = RenderStackBridge.EffectAs<Desaturate>(renderer, typeof(Desaturate));
            if (desaturate == null) { ALog.Info("[ags] damage probe: no Desaturate effect"); return; }

            var value = desaturate.VolumeValue;
            if (value == null) { ALog.Info("[ags] damage probe: no VolumeValue"); return; }

            DesaturateSettings staged = default;
            try { staged = value.Staged; } catch { }

            ALog.Info($"[ags] damage probe desaturate: enabled={staged.Enabled} health={staged.HealthDesaturate:0.##} weather={staged.WeatherDesaturate:0.##} mask={staged.MaskDesaturate:0.##}");
        }
        catch (Exception ex)
        {
            ALog.Warn($"[ags] damage probe failed: {ex.GetType().Name}: {ex.Message}");
        }
    }
}

/// <summary>Damage event: the only reliable moment to see which effect field reacts.</summary>
public sealed class PlayerDamagedPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() =>
        typeof(EffectsController).GetMethod(nameof(EffectsController.OnPlayerDamaged),
            BindingFlags.Instance | BindingFlags.Public, null, new[] { typeof(float) }, null)
        ?? throw new MissingMethodException(typeof(EffectsController).FullName, "OnPlayerDamaged");

    [PatchPostfix]
    private static void Postfix(EffectsController __instance)
    {
        try { DamageProbe.OnDamaged(); } catch { }
    }
}
