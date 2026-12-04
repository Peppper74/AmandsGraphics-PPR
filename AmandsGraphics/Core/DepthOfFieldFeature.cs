using System;
using RenderStackStructure.ImageEffects.DepthOfFieldStructure;

namespace AmandsGraphics.Core;

/// <summary>
/// Depth of field on the main (FPS) camera, the 5.0 replacement for the Post Processing v2 DOF that
/// SurroundDepthOfField / UIDepthOfField used in 4.1.
///
/// For now this is a static application of the configured lens values; the per-frame focus animation
/// (back lens distance, aim zoom, inventory blur) is the next step and lives in the controller.
/// </summary>
internal static class DepthOfFieldFeature
{
    public static bool Apply(bool enabled, out string detail)
    {
        detail = null;

        var renderer = RenderStackBridge.MainRenderer();
        if (renderer == null)
        {
            detail = "MainCamera renderer not found";
            return false;
        }

        var effect = RenderStackBridge.EffectAs<DepthOfField>(renderer, typeof(DepthOfField));
        if (effect == null)
        {
            detail = "DepthOfField effect absent on MainCamera";
            return false;
        }

        var value = effect.VolumeValue;
        if (value == null)
        {
            detail = "DepthOfField.VolumeValue is null";
            return false;
        }

        try { value.Stage(); }
        catch (Exception ex) { ALog.Warn($"[ags] DOF.Stage failed: {ex.GetType().Name}: {ex.Message}"); }

        var staged = value.Staged;
        staged.Enabled = enabled;
        if (enabled)
        {
            staged.Aperture = Plugin.AmandsPlugin.DOFAperture != null ? Plugin.AmandsPlugin.DOFAperture.Value : 5.6f;
            staged.MaxBlur = Plugin.AmandsPlugin.DOFMaxBlur != null ? Plugin.AmandsPlugin.DOFMaxBlur.Value : 2f;
            staged.FocusDistance = Plugin.AmandsPlugin.DOFFocusDistance != null ? Plugin.AmandsPlugin.DOFFocusDistance.Value : 0.35f;
            staged.FocusRange = Plugin.AmandsPlugin.DOFFocusRange != null ? Plugin.AmandsPlugin.DOFFocusRange.Value : 0.1f;
        }
        value.Staged = staged;

        string applyError = null;
        try { value.ApplyStaged(); }
        catch (Exception ex) { applyError = ex.GetType().Name + ": " + ex.Message; }

        DepthOfFieldSettings readBack = default;
        try { readBack = value.Staged; } catch { }

        detail = $"enabled={readBack.Enabled} aperture={readBack.Aperture:0.##} maxBlur={readBack.MaxBlur:0.##} "
               + $"focus={readBack.FocusDistance:0.##}/{readBack.FocusRange:0.##} is={effect.IsEnabled}"
               + (applyError != null ? $" applyError={applyError}" : "");
        return applyError == null;
    }

    public static string Describe()
    {
        var renderer = RenderStackBridge.MainRenderer();
        if (renderer == null) return "no-renderer";

        var effect = RenderStackBridge.EffectAs<DepthOfField>(renderer, typeof(DepthOfField));
        if (effect == null) return "no-effect";

        var value = effect.VolumeValue;
        if (value == null) return "no-value";

        DepthOfFieldSettings s = default;
        try { s = value.Staged; } catch { }
        return $"staged={s.Enabled}/{s.Aperture:0.##} is={effect.IsEnabled}";
    }
}
