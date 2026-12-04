using System;
using RenderStackStructure.ImageEffects.MotionBlurStructure;

namespace AmandsGraphics.Core;

/// <summary>
/// Motion blur on the main (FPS) camera. In 4.x this was a Post Processing v2 override; in 1.3.5 it is a
/// RenderStack image effect whose value lives in a VolumeValue&lt;MotionBlurSettings&gt;.
///
/// Write path: Stage() -> mutate Staged -> ApplyStaged(). The struct is a value type, so Staged must be
/// read, modified and written back; mutating the returned copy in place would silently do nothing.
/// </summary>
internal static class MotionBlurFeature
{
    public static bool Apply(bool enabled, out string detail)
    {
        detail = null;

        var renderer = RenderStackBridge.MainRenderer();
        if (renderer == null)
        {
            detail = "MainCamera renderer not found (not in raid yet?)";
            return false;
        }

        var effect = RenderStackBridge.EffectAs<MotionBlur>(renderer, typeof(MotionBlur));
        if (effect == null)
        {
            detail = "MotionBlur effect absent on MainCamera";
            return false;
        }

        var value = effect.VolumeValue;
        if (value == null)
        {
            detail = "MotionBlur.VolumeValue is null";
            return false;
        }

        try { value.Stage(); }
        catch (Exception ex) { ALog.Warn($"[ags] MotionBlur.Stage failed: {ex.GetType().Name}: {ex.Message}"); }

        var staged = value.Staged;
        staged.Enabled = enabled;
        if (enabled && staged.Amount <= 0.0001f) staged.Amount = 1f;
        value.Staged = staged;

        string applyError = null;
        try { value.ApplyStaged(); }
        catch (Exception ex) { applyError = ex.GetType().Name + ": " + ex.Message; }

        MotionBlurSettings readBack = default;
        try { readBack = value.Staged; } catch { }

        detail = $"staged.enabled={readBack.Enabled} staged.amount={readBack.Amount} effect.IsEnabled={effect.IsEnabled}"
               + (applyError != null ? $" applyError={applyError}" : "");
        return applyError == null;
    }

    /// <summary>Current state as one log-friendly line — used by the heartbeat to prove the value sticks.</summary>
    public static string Describe()
    {
        var renderer = RenderStackBridge.MainRenderer();
        if (renderer == null) return "no-renderer";

        var effect = RenderStackBridge.EffectAs<MotionBlur>(renderer, typeof(MotionBlur));
        if (effect == null) return "no-effect";

        var value = effect.VolumeValue;
        if (value == null) return "no-value";

        MotionBlurSettings staged = default;
        try { staged = value.Staged; } catch { }

        return $"staged={staged.Enabled}/{staged.Amount:0.##} is={effect.IsEnabled}";
    }
}
