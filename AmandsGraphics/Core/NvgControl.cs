using System;
using RenderStackStructure.ImageEffects.NightVisionStructure;

namespace AmandsGraphics.Core;

/// <summary>
/// Night vision tuning (4.1 NVGNoiseIntensity / NVGAmbientContrast / NVGMoonLightIntensity).
///
/// In 1.3.5 NVG is a RenderStack image effect on the main and optic cameras. Two things matter here:
///  - `IsEnabled` is true even when the player is not wearing NVGs, so activity must be read from the
///    private `_isEnabled` flag; tuning while it is false does nothing visible;
///  - the game refreshes the effect when NVGs are equipped, so the values are re-applied on the frame
///    the effect becomes active instead of only on the mode/config toggle.
/// Original values are captured once and restored whenever the feature is off or NVGs are down.
/// </summary>
internal static class NvgControl
{
    private static bool _baseline;
    private static float _noise, _intensity;
    private static bool _useNoise;

    private static bool? _lastApplied;

    /// <summary>Called every frame from the controller.</summary>
    public static void Update(bool graphicsMode)
    {
        var config = Plugin.AmandsPlugin.NvgEnabled;
        bool wantTuning = graphicsMode && config != null && config.Value;

        var main = RenderStackBridge.EffectAs<NightVision>(RenderStackBridge.MainRenderer(), typeof(NightVision));
        var optic = RenderStackBridge.EffectAs<NightVision>(RenderStackBridge.OpticRenderer(), typeof(NightVision));
        var target = main ?? optic;
        if (target == null) return;

        if (!_baseline) Capture(target);

        bool active;
        try { active = target._isEnabled; }
        catch { return; }

        bool applyTuned = wantTuning && active;
        if (_lastApplied == applyTuned) return;
        _lastApplied = applyTuned;

        float noise = applyTuned && Plugin.AmandsPlugin.NvgNoiseIntensity != null
            ? Plugin.AmandsPlugin.NvgNoiseIntensity.Value : _noise;
        float intensity = applyTuned && Plugin.AmandsPlugin.NvgIntensity != null
            ? Plugin.AmandsPlugin.NvgIntensity.Value : _intensity;
        bool useNoise = applyTuned && Plugin.AmandsPlugin.NvgUseNoise != null
            ? Plugin.AmandsPlugin.NvgUseNoise.Value : _useNoise;

        string error = null;
        foreach (var effect in new[] { main, optic })
        {
            if (effect == null) continue;
            try
            {
                effect.NoiseIntensity = noise;
                effect.Intensity = intensity;
                effect.UseNoise = useNoise;
            }
            catch (Exception ex) { error = ex.GetType().Name + ": " + ex.Message; }
        }

        ALog.Info($"[ags] nvg {(applyTuned ? "tuned" : "restored")}: active={active} noise={noise:0.##} intensity={intensity:0.##} useNoise={useNoise}"
               + (error != null ? $" error={error}" : ""));
    }

    private static void Capture(NightVision target)
    {
        try
        {
            _noise = target.NoiseIntensity;
            _intensity = target.Intensity;
            _useNoise = target.UseNoise;
            _baseline = true;
            ALog.Info($"[ags] nvg baseline: noise={_noise:0.##} intensity={_intensity:0.##} useNoise={_useNoise}");
        }
        catch (Exception ex)
        {
            ALog.Warn($"[ags] nvg baseline read failed: {ex.GetType().Name}: {ex.Message}");
        }
    }

    public static string Describe()
    {
        var effect = RenderStackBridge.EffectAs<NightVision>(RenderStackBridge.MainRenderer(), typeof(NightVision));
        if (effect == null) return "no-effect";

        try
        {
            string active;
            try { active = effect._isEnabled.ToString(); } catch { active = "?"; }
            return $"noise={effect.NoiseIntensity:0.##} intensity={effect.Intensity:0.##} active={active}";
        }
        catch { return "?"; }
    }
}
