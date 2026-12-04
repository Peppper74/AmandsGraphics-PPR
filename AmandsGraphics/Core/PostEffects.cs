using System;
using RenderStackStructure.ImageEffects.BloomStructure;
using RenderStackStructure.ImageEffects.SharpenStructure;
using RenderStackStructure.ImageEffects.TonemappingStructure;
using RenderStackStructure.ImageEffects.VintageStructure;

namespace AmandsGraphics.Core;

/// <summary>
/// Always-on post effects, the 5.0 replacement for the 4.1 Prism tonemap, BloomAndFlares and CC_Sharpen.
/// Each effect keeps its own settings struct inside a VolumeValue; the write path is always
/// Stage() -> read Staged -> mutate -> write Staged -> ApplyStaged(). Fields not touched here
/// (bloom Threshold/Spread, tonemap ShadowPivot) are preserved because Staged is read first.
/// </summary>
internal static class PostEffects
{
    public static void ApplyBloom(bool on, out string detail)
    {
        detail = null;

        var renderer = RenderStackBridge.MainRenderer();
        if (renderer == null) { detail = "no renderer"; return; }

        var effect = RenderStackBridge.EffectAs<Bloom>(renderer, typeof(Bloom));
        if (effect == null) { detail = "Bloom absent on MainCamera"; return; }

        var value = effect.VolumeValue;
        if (value == null) { detail = "Bloom.VolumeValue null"; return; }

        var staged = Read(value);
        staged.Enabled = on;
        if (on && Plugin.AmandsPlugin.BloomIntensity != null)
            staged.Intensity = Plugin.AmandsPlugin.BloomIntensity.Value;
        Write(value, staged);

        detail = $"enabled={staged.Enabled} intensity={staged.Intensity:0.##} is={effect.IsEnabled}";
    }

    public static void ApplySharpen(bool on, out string detail)
    {
        detail = null;

        var renderer = RenderStackBridge.MainRenderer();
        if (renderer == null) { detail = "no renderer"; return; }

        var effect = RenderStackBridge.EffectAs<Sharpen>(renderer, typeof(Sharpen));
        if (effect == null) { detail = "Sharpen absent on MainCamera"; return; }

        var value = effect.VolumeValue;
        if (value == null) { detail = "Sharpen.VolumeValue null"; return; }

        var staged = Read(value);
        staged.Enabled = on;
        if (on && Plugin.AmandsPlugin.SharpenStrength != null)
            staged.Strength = Plugin.AmandsPlugin.SharpenStrength.Value;
        Write(value, staged);

        detail = $"enabled={staged.Enabled} strength={staged.Strength:0.##} is={effect.IsEnabled}";
    }

    public static void ApplyTonemapping(bool on, out string detail)
    {
        detail = null;

        var renderer = RenderStackBridge.MainRenderer();
        if (renderer == null) { detail = "no renderer"; return; }

        var effect = RenderStackBridge.EffectAs<Tonemapping>(renderer, typeof(Tonemapping));
        if (effect == null) { detail = "Tonemapping absent on MainCamera"; return; }

        var value = effect.VolumeValue;
        if (value == null) { detail = "Tonemapping.VolumeValue null"; return; }

        var staged = Read(value);
        staged.Enabled = on;
        if (on)
        {
            if (Plugin.AmandsPlugin.TonemapContrast != null) staged.ShadowContrast = Plugin.AmandsPlugin.TonemapContrast.Value;
            if (Plugin.AmandsPlugin.TonemapBalance != null) staged.ShadowBalance = Plugin.AmandsPlugin.TonemapBalance.Value;
        }
        Write(value, staged);

        detail = $"enabled={staged.Enabled} contrast={staged.ShadowContrast:0.##} balance={staged.ShadowBalance:0.##} is={effect.IsEnabled}";
    }

    public static void ApplyVintage(bool on, out string detail)
    {
        detail = null;

        var renderer = RenderStackBridge.MainRenderer();
        if (renderer == null) { detail = "no renderer"; return; }

        var effect = RenderStackBridge.EffectAs<Vintage>(renderer, typeof(Vintage));
        if (effect == null) { detail = "Vintage absent on MainCamera"; return; }

        var value = effect.VolumeValue;
        if (value == null) { detail = "Vintage.VolumeValue null"; return; }

        var staged = Read(value);
        staged.Enabled = on;
        Write(value, staged);

        detail = $"enabled={staged.Enabled} is={effect.IsEnabled}";
    }

    private static BloomSettings Read(RenderStackStructure.Core.VolumeValue<BloomSettings> value)
    {
        try { value.Stage(); } catch { }
        try { return value.Staged; } catch { return default; }
    }

    private static void Write(RenderStackStructure.Core.VolumeValue<BloomSettings> value, BloomSettings staged)
    {
        try { value.Staged = staged; value.ApplyStaged(); }
        catch (Exception ex) { ALog.Warn($"[ags] bloom write failed: {ex.GetType().Name}"); }
    }

    private static SharpenSettings Read(RenderStackStructure.Core.VolumeValue<SharpenSettings> value)
    {
        try { value.Stage(); } catch { }
        try { return value.Staged; } catch { return default; }
    }

    private static void Write(RenderStackStructure.Core.VolumeValue<SharpenSettings> value, SharpenSettings staged)
    {
        try { value.Staged = staged; value.ApplyStaged(); }
        catch (Exception ex) { ALog.Warn($"[ags] sharpen write failed: {ex.GetType().Name}"); }
    }

    private static TonemappingSettings Read(RenderStackStructure.Core.VolumeValue<TonemappingSettings> value)
    {
        try { value.Stage(); } catch { }
        try { return value.Staged; } catch { return default; }
    }

    private static void Write(RenderStackStructure.Core.VolumeValue<TonemappingSettings> value, TonemappingSettings staged)
    {
        try { value.Staged = staged; value.ApplyStaged(); }
        catch (Exception ex) { ALog.Warn($"[ags] tonemap write failed: {ex.GetType().Name}"); }
    }

    private static VintageSettings Read(RenderStackStructure.Core.VolumeValue<VintageSettings> value)
    {
        try { value.Stage(); } catch { }
        try { return value.Staged; } catch { return default; }
    }

    private static void Write(RenderStackStructure.Core.VolumeValue<VintageSettings> value, VintageSettings staged)
    {
        try { value.Staged = staged; value.ApplyStaged(); }
        catch (Exception ex) { ALog.Warn($"[ags] vintage write failed: {ex.GetType().Name}"); }
    }
}
