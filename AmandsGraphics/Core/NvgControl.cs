using System;
using RenderStackStructure.ImageEffects.NightVisionStructure;

namespace AmandsGraphics.Core;

/// <summary>
/// Night vision tuning (4.1 NVGNoiseIntensity / NVGAmbientContrast).
///
/// Measured facts: the client never calls the effect's setters nor ApplySettings/RebuildSetupCommandBuffer
/// during a raid, so the setup buffer keeps the values it was built with. The mod therefore writes the
/// properties and rebuilds the buffer itself.
///
/// Two rules learned the hard way:
///  - the original values are captured before the first write and restored when the feature is turned
///    off, otherwise the tuned look sticks forever;
///  - the rebuild is expensive and touches live render resources, so it only runs on NVG setting changes,
///    not on every config edit.
/// </summary>
internal static class NvgControl
{
    public static bool Tuning { get; private set; }

    private static bool _baseline;
    private static float _noise, _intensity;
    private static bool _useNoise;

    private static int _nextLog;
    private static bool _inPush;

    public static void SetTuning(bool on, out string detail)
    {
        detail = null;
        Tuning = on;

        var effect = RenderStackBridge.EffectAs<NightVision>(RenderStackBridge.MainRenderer(), typeof(NightVision));
        if (effect == null)
        {
            detail = "NightVision effect absent on MainCamera";
            return;
        }

        if (on)
        {
            if (!_baseline) Capture(effect);
            Push(effect);
        }
        else if (_baseline)
        {
            Restore(effect);
        }

        detail = $"tuning={(on ? "on" : "off")} noise={Safe(() => effect.NoiseIntensity)} intensity={Safe(() => effect.Intensity)}";
    }

    public static string StatusLine()
    {
        var effect = RenderStackBridge.EffectAs<NightVision>(RenderStackBridge.MainRenderer(), typeof(NightVision));
        if (effect == null) return "no-effect";
        return $"tuning={Tuning} noise={Safe(() => effect.NoiseIntensity)} intensity={Safe(() => effect.Intensity)}";
    }

    /// <summary>Re-applies the tuned values (NVG settings changed while the feature is on).</summary>
    public static void PushAll()
    {
        if (!Tuning) return;
        Push(RenderStackBridge.EffectAs<NightVision>(RenderStackBridge.MainRenderer(), typeof(NightVision)));
        Push(RenderStackBridge.EffectAs<NightVision>(RenderStackBridge.OpticRenderer(), typeof(NightVision)));
    }

    private static void Capture(NightVision effect)
    {
        try
        {
            _noise = effect.NoiseIntensity;
            _intensity = effect.Intensity;
            _useNoise = effect.UseNoise;
            _baseline = true;
            ALog.Info($"[ags] nvg baseline: noise={_noise:0.##} intensity={_intensity:0.##} useNoise={_useNoise}");
        }
        catch (Exception ex)
        {
            ALog.Warn($"[ags] nvg baseline read failed: {ex.GetType().Name}: {ex.Message}");
        }
    }

    private static void Push(NightVision effect)
    {
        if (!Tuning || effect == null || _inPush) return;
        _inPush = true;

        try
        {
            float noise = Plugin.AmandsPlugin.NvgNoiseIntensity != null ? Plugin.AmandsPlugin.NvgNoiseIntensity.Value : 0.8f;
            float intensity = Plugin.AmandsPlugin.NvgIntensity != null ? Plugin.AmandsPlugin.NvgIntensity.Value : 1f;
            bool useNoise = Plugin.AmandsPlugin.NvgUseNoise == null || Plugin.AmandsPlugin.NvgUseNoise.Value;

            Apply(effect, useNoise ? noise : 0f, intensity, useNoise);
            ALog.Info($"[ags] nvg pushed: noise={(useNoise ? noise : 0f):0.##} intensity={intensity:0.##} keyword={(useNoise ? "on" : "off")}");
        }
        catch (Exception ex)
        {
            ALog.Warn($"[ags] nvg push failed: {ex.GetType().Name}: {ex.Message}");
        }
        finally
        {
            _inPush = false;
        }
    }

    private static void Restore(NightVision effect)
    {
        try
        {
            Apply(effect, _noise, _intensity, _useNoise);
            ALog.Info($"[ags] nvg restored: noise={_noise:0.##} intensity={_intensity:0.##} useNoise={_useNoise}");
        }
        catch (Exception ex)
        {
            ALog.Warn($"[ags] nvg restore failed: {ex.GetType().Name}: {ex.Message}");
        }
    }

    /// <summary>Writes the effect properties, toggles the noise keyword on the material and rebuilds the buffer.</summary>
    private static void Apply(NightVision effect, float noise, float intensity, bool useNoise)
    {
        effect.NoiseIntensity = noise;
        effect.Intensity = intensity;
        effect.UseNoise = useNoise;

        var material = effect._material;
        if (material != null)
        {
            if (useNoise) material.EnableKeyword(NightVision.NightVisionNoiseKeyword);
            else material.DisableKeyword(NightVision.NightVisionNoiseKeyword);
        }

        try { effect.ApplySettings(); } catch { }
        effect.RebuildSetupCommandBuffer();
    }

    private static string Safe(Func<float> read)
    {
        try { return read().ToString("0.##"); } catch { return "?"; }
    }
}
