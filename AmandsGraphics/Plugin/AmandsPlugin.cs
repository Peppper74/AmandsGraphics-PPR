using System;
using AmandsGraphics.Core;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using Il2CppInterop.Runtime.Injection;
using UnityEngine;

namespace AmandsGraphics.Plugin;

/// <summary>
/// SPT 5.0 / BepInEx 6 IL2CPP entry point. Replaces the 4.1 BaseUnityPlugin: BasePlugin has no
/// Awake/Start and is not a MonoBehaviour, so config work happens in Load() and per-frame work lives in
/// an injected GraphicsController.
/// </summary>
[BepInPlugin(AmandsGraphicsCompileConstants.PLUGIN_GUID, AmandsGraphicsCompileConstants.PLUGIN_NAME, AmandsGraphicsCompileConstants.PLUGIN_VERSION)]
public sealed class AmandsPlugin : BasePlugin
{
    internal static ManualLogSource Logger;

    public static ConfigEntry<KeyboardShortcut> ToggleKey;
    public static ConfigEntry<bool> MotionBlurEnabled;

    public static ConfigEntry<bool> DOFEnabled;
    public static ConfigEntry<bool> SurroundDof;
    public static ConfigEntry<float> SurroundDofZoom;
    public static ConfigEntry<float> SurroundDofSpeed;
    public static ConfigEntry<float> DOFAperture;
    public static ConfigEntry<float> DOFMaxBlur;
    public static ConfigEntry<float> DOFFocusDistance;
    public static ConfigEntry<float> DOFFocusRange;

    public static ConfigEntry<bool> BloomEnabled;
    public static ConfigEntry<float> BloomIntensity;
    public static ConfigEntry<bool> SharpenEnabled;
    public static ConfigEntry<float> SharpenStrength;
    public static ConfigEntry<bool> TonemapEnabled;
    public static ConfigEntry<float> TonemapContrast;
    public static ConfigEntry<float> TonemapBalance;
    public static ConfigEntry<bool> VintageEnabled;

    public static ConfigEntry<bool> HbaoEnabled;
    public static ConfigEntry<float> HbaoIntensity;

    public static ConfigEntry<bool> NvgEnabled;
    public static ConfigEntry<float> NvgNoiseIntensity;
    public static ConfigEntry<float> NvgIntensity;
    public static ConfigEntry<bool> NvgUseNoise;

    public static ConfigEntry<bool> PainkillerEnabled;
    public static ConfigEntry<float> PainkillerSaturation;
    public static ConfigEntry<bool> PainEnabled;

    public static ConfigEntry<float> FogLevel;
    public static ConfigEntry<bool> MysticalGlow;
    public static ConfigEntry<float> MysticalGlowIntensity;

    public static ConfigEntry<bool> FlashlightEnabled;
    public static ConfigEntry<float> FlashlightRange;
    public static ConfigEntry<float> FlashlightIntensity;

    public override void Load()
    {
        Logger = Log;
        Logger.LogInfo("[ags] loading AmandsGraphics — SPT 5.0 port, stage 1 (RenderStack)");

        try
        {
            ConfigConverters.RegisterAll();
        }
        catch (Exception ex)
        {
            // without the converters the Vector3/Vector4 entries would abort Load() entirely
            Logger.LogError($"[ags] converter registration failed: {ex.GetType().Name}: {ex.Message}");
        }

        ToggleKey = Config.Bind("AmandsGraphics", "Toggle key", new KeyboardShortcut(KeyCode.Insert),
            "Turns the Amands graphics mode on/off");

        MotionBlurEnabled = Config.Bind("AmandsGraphics", "MotionBlur", false,
            "Cinematic motion blur (RenderStack MotionBlur on the FPS camera)");

        DOFEnabled = Config.Bind("Depth of field", "Enabled", false,
            "Depth of field on the FPS camera. Off by default: the 4.1 mod only ever applied it while aiming through an optic.");
        SurroundDof = Config.Bind("Depth of field", "SurroundDOF", false,
            "Blur everything except the sight picture while aiming through an optic (4.1 SurroundDepthOfField)");
        SurroundDofZoom = Config.Bind("Depth of field", "SurroundDOF Zoom", 2f,
            new ConfigDescription("Minimum optic zoom for SurroundDOF to engage", new AcceptableValueRange<float>(1f, 25f)));
        SurroundDofSpeed = Config.Bind("Depth of field", "SurroundDOF Speed", 6f,
            new ConfigDescription("How fast the blur ramps in and out", new AcceptableValueRange<float>(0.5f, 32f)));
        DOFAperture = Config.Bind("Depth of field", "Aperture", 8f,
            new ConfigDescription("Lower = shallower depth of field", new AcceptableValueRange<float>(0.01f, 128f)));
        DOFMaxBlur = Config.Bind("Depth of field", "MaxBlur", 1.5f,
            new ConfigDescription("Maximum blur radius", new AcceptableValueRange<float>(0.01f, 10f)));
        DOFFocusDistance = Config.Bind("Depth of field", "FocusDistance", 0.95f,
            new ConfigDescription("Focus point, 0..1 of the far plane (0.95 keeps the world sharp, foreground soft)",
                new AcceptableValueRange<float>(0.01f, 1f)));
        DOFFocusRange = Config.Bind("Depth of field", "FocusRange", 0.25f,
            new ConfigDescription("Band around the focus point that stays sharp", new AcceptableValueRange<float>(0f, 1f)));

        BloomEnabled = Config.Bind("Post effects", "Bloom", false, "Bloom on the FPS camera");
        BloomIntensity = Config.Bind("Post effects", "Bloom Intensity", 0.5f,
            new ConfigDescription("", new AcceptableValueRange<float>(0f, 5f)));
        SharpenEnabled = Config.Bind("Post effects", "Sharpen", false, "Sharpening filter (4.1 CC_Sharpen)");
        SharpenStrength = Config.Bind("Post effects", "Sharpen Strength", 1f,
            new ConfigDescription("", new AcceptableValueRange<float>(0f, 3f)));
        TonemapEnabled = Config.Bind("Post effects", "Tonemapping", false,
            "Shadow tonemapping (4.1 Prism ACES/Filmic presets cannot be mapped 1:1)");
        TonemapContrast = Config.Bind("Post effects", "Tonemapping ShadowContrast", 1f,
            new ConfigDescription("", new AcceptableValueRange<float>(0f, 3f)));
        TonemapBalance = Config.Bind("Post effects", "Tonemapping ShadowBalance", 0.5f,
            new ConfigDescription("", new AcceptableValueRange<float>(0f, 1f)));
        VintageEnabled = Config.Bind("Post effects", "Vintage", false, "Vintage colour grading (4.1 CC_Vintage)");

        HbaoEnabled = Config.Bind("HBAO", "Enabled", false, "Ambient occlusion (RenderStack HbaoFeature)");
        HbaoIntensity = Config.Bind("HBAO", "Intensity", 1f,
            new ConfigDescription("", new AcceptableValueRange<float>(0f, 4f)));

        NvgEnabled = Config.Bind("NVG", "Enabled", false,
            "Night vision tuning (4.1 NVGNoiseIntensity / NVGAmbientContrast)");
        NvgNoiseIntensity = Config.Bind("NVG", "Noise Intensity", 0.8f,
            new ConfigDescription("", new AcceptableValueRange<float>(0f, 2f)));
        NvgIntensity = Config.Bind("NVG", "Intensity", 1f,
            new ConfigDescription("Overall NVG brightness", new AcceptableValueRange<float>(0.2f, 3f)));
        NvgUseNoise = Config.Bind("NVG", "Use Noise", true, "");

        PainkillerEnabled = Config.Bind("Effects", "Painkiller", false,
            "Keep colour while under painkillers (4.1 HealthEffectPainkiller)");
        PainkillerSaturation = Config.Bind("Effects", "Painkiller Saturation", 1f,
            new ConfigDescription("Colour kept while the painkiller is active", new AcceptableValueRange<float>(0f, 1f)));
        PainEnabled = Config.Bind("Effects", "Pain", false,
            "Suppress the radial blur that fires when taking damage (4.1 HealthEffectPain)");

        FogLevel = Config.Bind("World", "Fog Level", 0f,
            new ConfigDescription("Added to the map's base fog (LevelSettings.ZeroLevel)", new AcceptableValueRange<float>(-5f, 5f)));
        MysticalGlow = Config.Bind("World", "Mystical Glow", false,
            "Lift the map ambient colour (LevelSettings.SkyColor). Affects the whole scene, not just the sky.");
        MysticalGlowIntensity = Config.Bind("World", "Mystical Glow Intensity", 0.35f,
            new ConfigDescription("0 = vanilla ambient, 1 = fully white", new AcceptableValueRange<float>(0f, 1f)));

        FlashlightEnabled = Config.Bind("Flashlight", "Enabled", false,
            "Override tactical flashlight range/intensity (4.1 Flashlight)");
        FlashlightRange = Config.Bind("Flashlight", "Range", 0f,
            new ConfigDescription("0 keeps the vanilla range", new AcceptableValueRange<float>(0f, 200f)));
        FlashlightIntensity = Config.Bind("Flashlight", "Intensity", 0f,
            new ConfigDescription("0 keeps the vanilla intensity", new AcceptableValueRange<float>(0f, 20f)));

        try
        {
            ClassInjector.RegisterTypeInIl2Cpp<GraphicsController>();

            var host = new GameObject("AmandsGraphics");
            host.hideFlags = HideFlags.HideAndDontSave;
            UnityEngine.Object.DontDestroyOnLoad(host);
            host.AddComponent<GraphicsController>();

            Logger.LogInfo("[ags] controller injected");
        }
        catch (Exception ex)
        {
            Logger.LogError($"[ags] controller injection failed: {ex.GetType().Name}: {ex.Message}");
        }

        if (MotionBlurEnabled.Value)
            GraphicsController.SetMode(true, "config");

        // Any config edit (F12 sliders included) re-applies the whole set; debounced in the controller
        Config.SettingChanged += (_, __) => GraphicsController.RequestReapply("config change");

        // NVG rebuilds a command buffer - only its own settings trigger that, and at a slower rate
        NvgEnabled.SettingChanged += (_, __) => GraphicsController.RequestNvgRepush();
        NvgNoiseIntensity.SettingChanged += (_, __) => GraphicsController.RequestNvgRepush();
        NvgIntensity.SettingChanged += (_, __) => GraphicsController.RequestNvgRepush();
        NvgUseNoise.SettingChanged += (_, __) => GraphicsController.RequestNvgRepush();

        TryEnable(new PlayerInitPatch(), "Player.Init");
        TryEnable(new OpticSightPatch(), "OpticSight.OnEnable");
        TryEnable(new PainkillerAddPatch(), "DesaturateMaskAccumulator.AddEffect");
        TryEnable(new PainkillerDeletePatch(), "DesaturateMaskAccumulator.DeleteEffect");
        TryEnable(new PainTogglePatch(), "CC_RadialBlurAccumulator.Toggle");
        TryEnable(new FlashlightPatch(), "TacticalComboVisualController.UpdateBeams");

        Logger.LogInfo("[ags] ready");
    }

    private void TryEnable(SPTushonka.Reflection.Patching.ModulePatch patch, string name)
    {
        try
        {
            patch.Enable();
            Logger.LogInfo($"[ags] patch {name}: installed");
        }
        catch (Exception ex)
        {
            // one dead anchor must cost one feature, not the whole plugin
            Logger.LogWarning($"[ags] patch {name}: FAILED {ex.GetType().Name}: {ex.Message}");
        }
    }
}
