using System;
using System.Reflection;
using SPTushonka.Reflection.Patching;
using UnityEngine;

namespace AmandsGraphics.Core;

/// <summary>
/// Health-effect tweaks from 4.1: painkiller removes/softens the pain desaturation, and the "pain"
/// switch suppresses the radial blur that fires on damage.
///
/// Both are driven by effect accumulators that live on the player's EffectsController and are still
/// intact in 1.3.5 (AddEffect/DeleteEffect/MaxEffectValue/ActiveEffects, CC_RadialBlurAccumulator.Toggle).
/// </summary>
internal static class EffectsControl
{
    public static void ApplyPainkiller(EffectsController.DesaturateMaskAccumulator accumulator)
    {
        if (accumulator == null) return;

        var enabled = Plugin.AmandsPlugin.PainkillerEnabled;
        if (enabled == null || !enabled.Value) return;

        int count = 0;
        try { count = accumulator.ActiveEffects?.Count ?? 0; } catch { }

        float saturation = Plugin.AmandsPlugin.PainkillerSaturation != null
            ? Plugin.AmandsPlugin.PainkillerSaturation.Value : 1f;

        try
        {
            accumulator.MaxEffectValue = count == 0 ? 0f : Mathf.Min(saturation, 1f);
            ALog.Info($"[ags] painkiller: active={count} maxEffectValue={accumulator.MaxEffectValue:0.##}");
        }
        catch (Exception ex)
        {
            ALog.Warn($"[ags] painkiller failed: {ex.GetType().Name}: {ex.Message}");
        }
    }

    public static bool SuppressPainBlur()
    {
        var pain = Plugin.AmandsPlugin.PainEnabled;
        return pain != null && pain.Value;
    }
}

/// <summary>Painkiller added: recompute the desaturation ceiling.</summary>
public sealed class PainkillerAddPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() =>
        typeof(EffectsController.DesaturateMaskAccumulator).GetMethod(
            nameof(EffectsController.DesaturateMaskAccumulator.AddEffect),
            BindingFlags.Instance | BindingFlags.Public)
        ?? throw new MissingMethodException(typeof(EffectsController.DesaturateMaskAccumulator).FullName, "AddEffect");

    [PatchPostfix]
    private static void Postfix(EffectsController.DesaturateMaskAccumulator __instance)
    {
        try { EffectsControl.ApplyPainkiller(__instance); } catch { }
    }
}

/// <summary>Painkiller removed: recompute the desaturation ceiling.</summary>
public sealed class PainkillerDeletePatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() =>
        typeof(EffectsController.DesaturateMaskAccumulator).GetMethod(
            nameof(EffectsController.DesaturateMaskAccumulator.DeleteEffect),
            BindingFlags.Instance | BindingFlags.Public)
        ?? throw new MissingMethodException(typeof(EffectsController.DesaturateMaskAccumulator).FullName, "DeleteEffect");

    [PatchPostfix]
    private static void Postfix(EffectsController.DesaturateMaskAccumulator __instance)
    {
        try { EffectsControl.ApplyPainkiller(__instance); } catch { }
    }
}

/// <summary>Damage radial blur: forced off when the "pain" switch is on.</summary>
public sealed class PainTogglePatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() =>
        typeof(EffectsController.CC_RadialBlurAccumulator).GetMethod(
            nameof(EffectsController.CC_RadialBlurAccumulator.Toggle),
            BindingFlags.Instance | BindingFlags.Public)
        ?? throw new MissingMethodException(typeof(EffectsController.CC_RadialBlurAccumulator).FullName, "Toggle");

    [PatchPrefix]
    private static void Prefix(ref bool value)
    {
        try
        {
            if (EffectsControl.SuppressPainBlur()) value = false;
        }
        catch { }
    }
}
