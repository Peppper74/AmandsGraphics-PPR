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
    public static ConfigEntry<float> DOFAperture;
    public static ConfigEntry<float> DOFMaxBlur;
    public static ConfigEntry<float> DOFFocusDistance;
    public static ConfigEntry<float> DOFFocusRange;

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
        DOFAperture = Config.Bind("Depth of field", "Aperture", 8f,
            new ConfigDescription("Lower = shallower depth of field", new AcceptableValueRange<float>(0.01f, 128f)));
        DOFMaxBlur = Config.Bind("Depth of field", "MaxBlur", 1.5f,
            new ConfigDescription("Maximum blur radius", new AcceptableValueRange<float>(0.01f, 10f)));
        DOFFocusDistance = Config.Bind("Depth of field", "FocusDistance", 0.95f,
            new ConfigDescription("Focus point, 0..1 of the far plane (0.95 keeps the world sharp, foreground soft)",
                new AcceptableValueRange<float>(0.01f, 1f)));
        DOFFocusRange = Config.Bind("Depth of field", "FocusRange", 0.25f,
            new ConfigDescription("Band around the focus point that stays sharp", new AcceptableValueRange<float>(0f, 1f)));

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

        // F12 (ConfigurationManager) edits must take effect without re-toggling the mode
        MotionBlurEnabled.SettingChanged += (_, __) => Reapply("config change");
        DOFEnabled.SettingChanged += (_, __) => Reapply("config change");

        TryEnable(new PlayerInitPatch(), "Player.Init");
        TryEnable(new OpticSightPatch(), "OpticSight.OnEnable");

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

    private static void Reapply(string reason)
    {
        try
        {
            if (GraphicsController.IsModeOn) GraphicsController.SetMode(true, reason);
        }
        catch (Exception ex)
        {
            Logger?.LogWarning($"[ags] reapply failed: {ex.GetType().Name}: {ex.Message}");
        }
    }
}
