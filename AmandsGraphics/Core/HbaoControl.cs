using System;
using RenderStackStructure.HbaoStructure;

namespace AmandsGraphics.Core;

/// <summary>
/// HBAO in 1.3.5 is a RenderStack feature (RenderStackStructure.HbaoStructure.HbaoFeature), not a
/// camera component: the old HBAO_Core type is still in the build but nothing attaches it.
/// Accessed through the feature set, written through VolumeValue&lt;HbaoSettings&gt;.
/// </summary>
internal static class HbaoControl
{
    public static bool Apply(bool enabled, out string detail)
    {
        detail = null;

        var feature = RenderStackBridge.FeatureAs<HbaoFeature>(typeof(HbaoFeature));
        if (feature == null)
        {
            detail = "HbaoFeature not found in the feature set";
            return false;
        }

        var value = feature.VolumeValue;
        if (value == null)
        {
            detail = "HbaoFeature.VolumeValue is null";
            return false;
        }

        try { value.Stage(); }
        catch (Exception ex) { ALog.Warn($"[ags] HBAO.Stage failed: {ex.GetType().Name}"); }

        var staged = value.Staged;
        staged.Enabled = enabled;
        if (enabled && Plugin.AmandsPlugin.HbaoIntensity != null)
            staged.Intensity = Plugin.AmandsPlugin.HbaoIntensity.Value;
        value.Staged = staged;

        string applyError = null;
        try { value.ApplyStaged(); }
        catch (Exception ex) { applyError = ex.GetType().Name + ": " + ex.Message; }

        HbaoSettings readBack = default;
        try { readBack = value.Staged; } catch { }

        detail = $"enabled={readBack.Enabled} intensity={readBack.Intensity:0.##} radius={readBack.Radius:0.##}"
               + (applyError != null ? $" applyError={applyError}" : "");
        return applyError == null;
    }

    public static string Describe()
    {
        var feature = RenderStackBridge.FeatureAs<HbaoFeature>(typeof(HbaoFeature));
        if (feature == null) return "no-feature";

        var value = feature.VolumeValue;
        if (value == null) return "no-value";

        HbaoSettings s = default;
        try { s = value.Staged; } catch { }
        return $"staged={s.Enabled}/{s.Intensity:0.##} quality={DescribeQuality(feature)}";
    }

    private static string DescribeQuality(HbaoFeature feature)
    {
        try { return feature.QualityPreset.ToString(); } catch { return "?"; }
    }
}
