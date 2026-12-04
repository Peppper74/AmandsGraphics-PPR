using System;
using System.Reflection;
using RenderStackStructure.ImageEffects.NightVisionStructure;
using SPTushonka.Reflection.Patching;

namespace AmandsGraphics.Core;

/// <summary>
/// Night vision tuning (4.1 NVGNoiseIntensity / NVGAmbientContrast).
///
/// Writing the effect's properties from the outside does not stick: the render stack re-applies its own
/// values every frame (observed noise 0.02 / intensity 2.4 coming back right after a write). So the
/// setters are patched instead and their argument is substituted while tuning is on — whatever the game
/// pushes, the shader gets the configured value. Turning the feature off restores stock behaviour on the
/// next update, with no baseline to track.
/// </summary>
internal static class NvgControl
{
    public static bool Tuning { get; private set; }

    private static int _nextLog;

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

        detail = $"tuning={(on ? "on" : "off")} noise={Safe(() => effect.NoiseIntensity)} intensity={Safe(() => effect.Intensity)}";
    }

    public static string StatusLine()
    {
        var effect = RenderStackBridge.EffectAs<NightVision>(RenderStackBridge.MainRenderer(), typeof(NightVision));
        if (effect == null) return "no-effect";
        return $"tuning={Tuning} noise={Safe(() => effect.NoiseIntensity)} intensity={Safe(() => effect.Intensity)}";
    }

    /// <summary>Called from the setter prefixes; throttled so a per-frame setter does not flood the log.</summary>
    public static void NoteSubstitution(string member, float value)
    {
        // Environment.TickCount, not UnityEngine.Time: a setter can be driven from outside the main
        // thread's usual path and Unity's Time API is not safe to touch there.
        int now = Environment.TickCount;
        if (now < _nextLog) return;
        _nextLog = now + 5000;
        ALog.Info($"[ags] nvg substituting {member}={value:0.##} (game tried another value)");
    }

    private static string Safe(Func<float> read)
    {
        try { return read().ToString("0.##"); } catch { return "?"; }
    }
}

/// <summary>NoiseIntensity setter substitution.</summary>
public sealed class NvgNoiseSetterPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() =>
        typeof(NightVision).GetProperty(nameof(NightVision.NoiseIntensity))?.GetSetMethod(true)
        ?? throw new MissingMethodException(typeof(NightVision).FullName, "set_NoiseIntensity");

    [PatchPrefix]
    private static void Prefix(ref float value)
    {
        try
        {
            if (!NvgControl.Tuning) return;
            var cfg = Plugin.AmandsPlugin.NvgNoiseIntensity;
            if (cfg == null) return;
            if (Math.Abs(value - cfg.Value) > 0.0001f) NvgControl.NoteSubstitution("NoiseIntensity", cfg.Value);
            value = cfg.Value;
        }
        catch { }
    }
}

/// <summary>Intensity setter substitution.</summary>
public sealed class NvgIntensitySetterPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() =>
        typeof(NightVision).GetProperty(nameof(NightVision.Intensity))?.GetSetMethod(true)
        ?? throw new MissingMethodException(typeof(NightVision).FullName, "set_Intensity");

    [PatchPrefix]
    private static void Prefix(ref float value)
    {
        try
        {
            if (!NvgControl.Tuning) return;
            var cfg = Plugin.AmandsPlugin.NvgIntensity;
            if (cfg == null) return;
            value = cfg.Value;
        }
        catch { }
    }
}

/// <summary>UseNoise setter substitution.</summary>
public sealed class NvgUseNoiseSetterPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() =>
        typeof(NightVision).GetProperty(nameof(NightVision.UseNoise))?.GetSetMethod(true)
        ?? throw new MissingMethodException(typeof(NightVision).FullName, "set_UseNoise");

    [PatchPrefix]
    private static void Prefix(ref bool value)
    {
        try
        {
            if (!NvgControl.Tuning) return;
            var cfg = Plugin.AmandsPlugin.NvgUseNoise;
            if (cfg == null) return;
            value = cfg.Value;
        }
        catch { }
    }
}
