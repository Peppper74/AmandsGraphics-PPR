using System;
using RenderStackStructure.ImageEffects.NightVisionStructure;

namespace AmandsGraphics.Core;

/// <summary>
/// Night vision tuning (4.1 NVGNoiseIntensity / NVGAmbientContrast / NVGMoonLightIntensity).
///
/// In 1.3.5 NVG is a RenderStack image effect on both the main and the optic camera, and it exposes
/// plain properties (NoiseIntensity / Intensity / UseNoise / CurrentColor) rather than a VolumeValue.
/// The effect only renders while the player wears NVGs, so writing its values is safe at any time —
/// the original values are captured once and restored when the feature is switched off.
/// </summary>
internal static class NvgControl
{
    private static bool _baseline;
    private static float _noise, _intensity;
    private static bool _useNoise;

    private static NightVision _main;
    private static NightVision _optic;

    public static bool Apply(bool on, out string detail)
    {
        detail = null;

        _main = RenderStackBridge.EffectAs<NightVision>(RenderStackBridge.MainRenderer(), typeof(NightVision));
        _optic = RenderStackBridge.EffectAs<NightVision>(RenderStackBridge.OpticRenderer(), typeof(NightVision));

        if (_main == null && _optic == null)
        {
            detail = "NightVision effect absent on both cameras";
            return false;
        }

        var target = _main ?? _optic;

        if (!_baseline)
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

        float noiseValue = on && Plugin.AmandsPlugin.NvgNoiseIntensity != null
            ? Plugin.AmandsPlugin.NvgNoiseIntensity.Value : _noise;
        float intensityValue = on && Plugin.AmandsPlugin.NvgIntensity != null
            ? Plugin.AmandsPlugin.NvgIntensity.Value : _intensity;
        bool useNoiseValue = on && Plugin.AmandsPlugin.NvgUseNoise != null
            ? Plugin.AmandsPlugin.NvgUseNoise.Value : _useNoise;

        string error = null;
        foreach (var effect in new[] { _main, _optic })
        {
            if (effect == null) continue;
            try
            {
                effect.NoiseIntensity = noiseValue;
                effect.Intensity = intensityValue;
                effect.UseNoise = useNoiseValue;
            }
            catch (Exception ex) { error = ex.GetType().Name + ": " + ex.Message; }
        }

        string state = "?";
        try { state = $"enabled={target.IsEnabled}"; } catch { }

        detail = $"noise={noiseValue:0.##} intensity={intensityValue:0.##} useNoise={useNoiseValue} {state}"
               + (error != null ? $" error={error}" : "");
        return error == null;
    }

    /// <summary>Current NVG values for the heartbeat log.</summary>
    public static string Describe()
    {
        var effect = RenderStackBridge.EffectAs<NightVision>(RenderStackBridge.MainRenderer(), typeof(NightVision));
        if (effect == null) return "no-effect";

        try { return $"noise={effect.NoiseIntensity:0.##} intensity={effect.Intensity:0.##} on={effect.IsEnabled}"; }
        catch { return "?"; }
    }
}
