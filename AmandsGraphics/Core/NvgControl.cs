using System;
using System.Reflection;
using RenderStackStructure.ImageEffects.NightVisionStructure;
using SPTushonka.Reflection.Patching;
using UnityEngine.Rendering;

namespace AmandsGraphics.Core;

/// <summary>
/// Night vision tuning (4.1 NVGNoiseIntensity / NVGAmbientContrast).
///
/// Measured facts: the effect's property setters are never called (0 hits in a full raid), and values
/// written from the outside are overwritten. The client feeds the shader through the material and a
/// setup command buffer built by ApplySettings / RebuildSetupCommandBuffer, so the tuned values are
/// pushed right after those run — material first, then appended to the command buffer so they execute
/// after the game's own SetFloat calls.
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

    /// <summary>
    /// Sets the effect properties and rebuilds its setup command buffer. Measured: the client never
    /// calls the setters nor ApplySettings/RebuildSetupCommandBuffer during a raid, so the buffer keeps
    /// whatever values it was built with — the only way to change them is to write the properties and
    /// rebuild the buffer ourselves.
    /// </summary>
    public static void Push(NightVision effect)
    {
        if (!Tuning || effect == null) return;

        float noise = Plugin.AmandsPlugin.NvgNoiseIntensity != null ? Plugin.AmandsPlugin.NvgNoiseIntensity.Value : 0.8f;
        float intensity = Plugin.AmandsPlugin.NvgIntensity != null ? Plugin.AmandsPlugin.NvgIntensity.Value : 1f;
        bool useNoise = Plugin.AmandsPlugin.NvgUseNoise == null || Plugin.AmandsPlugin.NvgUseNoise.Value;

        string result = null;
        try
        {
            effect.NoiseIntensity = noise;
            effect.Intensity = intensity;
            effect.UseNoise = useNoise;
            result = $"noise={Safe(() => effect.NoiseIntensity)} intensity={Safe(() => effect.Intensity)}";
        }
        catch (Exception ex)
        {
            ALog.Warn($"[ags] nvg property write failed: {ex.GetType().Name}: {ex.Message}");
            return;
        }

        try { effect.ApplySettings(); }
        catch (Exception ex) { ALog.Warn($"[ags] nvg ApplySettings failed: {ex.GetType().Name}"); }

        try
        {
            effect.RebuildSetupCommandBuffer();
            ALog.Info($"[ags] nvg pushed: {result} (buffer rebuilt)");
        }
        catch (Exception ex)
        {
            ALog.Warn($"[ags] nvg rebuild failed: {ex.GetType().Name}: {ex.Message}; got {result}");
        }
    }

    public static void PushAll()
    {
        Push(RenderStackBridge.EffectAs<NightVision>(RenderStackBridge.MainRenderer(), typeof(NightVision)));
        Push(RenderStackBridge.EffectAs<NightVision>(RenderStackBridge.OpticRenderer(), typeof(NightVision)));
    }

    private static void Note(string what)
    {
        int now = Environment.TickCount;
        if (now < _nextLog) return;
        _nextLog = now + 5000;
        ALog.Info($"[ags] nvg pushed to shader: {what}");
    }

    private static string Safe(Func<float> read)
    {
        try { return read().ToString("0.##"); } catch { return "?"; }
    }
}

/// <summary>Material gets the tuned values right after the game applies its own.</summary>
public sealed class NvgApplySettingsPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() =>
        typeof(NightVision).GetMethod(nameof(NightVision.ApplySettings), BindingFlags.Instance | BindingFlags.Public)
        ?? throw new MissingMethodException(typeof(NightVision).FullName, nameof(NightVision.ApplySettings));

    [PatchPostfix]
    private static void Postfix(NightVision __instance)
    {
        try { NvgControl.Push(__instance); } catch { }
    }
}

/// <summary>Tuned values are appended to the setup buffer after the game builds it.</summary>
public sealed class NvgRebuildSetupPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() =>
        typeof(NightVision).GetMethod(nameof(NightVision.RebuildSetupCommandBuffer), BindingFlags.Instance | BindingFlags.Public)
        ?? throw new MissingMethodException(typeof(NightVision).FullName, nameof(NightVision.RebuildSetupCommandBuffer));

    [PatchPostfix]
    private static void Postfix(NightVision __instance)
    {
        try { NvgControl.Push(__instance); } catch { }
    }
}
