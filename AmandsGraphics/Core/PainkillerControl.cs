using System;
using RenderStackStructure.ImageEffects.DesaturateStructure;
using UnityEngine;

namespace AmandsGraphics.Core;

/// <summary>
/// Painkiller colour (4.1 HealthEffectPainkiller).
///
/// In 4.1 this raised `DesaturateMaskAccumulator.MaxEffectValue`; that accumulator is still in the build
/// but its AddEffect/DeleteEffect are never called during a raid, so it is dead. The live desaturation is
/// the RenderStack `Desaturate` effect, which separates health, weather and mask sources:
/// `HealthDesaturate` is the pain/wound colour loss this feature controls.
///
/// 0 = colour never drains, 1 = vanilla loss.
/// </summary>
internal static class PainkillerControl
{
    private static bool _baseline;
    private static bool _restored;
    private static float _baseHealth;

    public static bool Apply(bool on, out string detail)
    {
        detail = null;

        var renderer = RenderStackBridge.MainRenderer();
        if (renderer == null) { detail = "no renderer"; return false; }

        var effect = RenderStackBridge.EffectAs<Desaturate>(renderer, typeof(Desaturate));
        if (effect == null) { detail = "Desaturate effect absent on MainCamera"; return false; }

        var value = effect.VolumeValue;
        if (value == null) { detail = "Desaturate.VolumeValue null"; return false; }

        try { value.Stage(); }
        catch (Exception ex) { ALog.Warn($"[ags] desaturate stage failed: {ex.GetType().Name}"); }

        var staged = value.Staged;

        if (!_baseline)
        {
            _baseHealth = staged.HealthDesaturate;
            _baseline = true;
            ALog.Info($"[ags] desaturate baseline: health={_baseHealth:0.##}");
        }

        float saturation = Plugin.AmandsPlugin.PainkillerSaturation != null
            ? Mathf.Clamp01(Plugin.AmandsPlugin.PainkillerSaturation.Value) : 1f;

        if (!on && _restored)
        {
            // already put the vanilla value back; leave it alone so the game can drive it again
            detail = $"health={staged.HealthDesaturate:0.##} (base {_baseHealth:0.##}) untouched";
            return true;
        }

        staged.Enabled = true;
        staged.HealthDesaturate = on ? saturation : _baseHealth;
        _restored = !on;
        value.Staged = staged;

        string applyError = null;
        try { value.ApplyStaged(); }
        catch (Exception ex) { applyError = ex.GetType().Name + ": " + ex.Message; }

        detail = $"health={staged.HealthDesaturate:0.##} (base {_baseHealth:0.##}) enabled={staged.Enabled}"
               + (applyError != null ? $" error={applyError}" : "");
        return applyError == null;
    }
}
