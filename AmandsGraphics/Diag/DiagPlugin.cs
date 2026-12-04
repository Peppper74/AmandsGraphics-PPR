using System;
using System.Reflection;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using Il2CppInterop.Runtime.Injection;
using SPTushonka.Reflection.Patching;
using UnityEngine;

namespace AmandsGraphics.Diag;

/// <summary>
/// Stage-0 diagnostic build for the SPT 5.0 / BepInEx 6 IL2CPP port.
/// It changes nothing in the game: it only installs a handful of read-only patches and
/// dumps what actually exists on the FPS camera in EFT 1.3.5.x, which is the one fact
/// that decides how much of AmandsGraphics can be ported 1:1 and how much has to move
/// onto BSG's RenderStack.
/// </summary>
[BepInPlugin(AmandsGraphicsCompileConstants.PLUGIN_GUID, AmandsGraphicsCompileConstants.PLUGIN_NAME, AmandsGraphicsCompileConstants.PLUGIN_VERSION)]
public sealed class DiagPlugin : BasePlugin
{
    internal static ManualLogSource Logger;

    public override void Load()
    {
        Logger = Log;
        Logger.LogInfo("[diag] AmandsGraphics diagnostics build loaded (SPT 5.0 / BepInEx 6 IL2CPP)");

        Enable(new PrismOnEnablePatch(), "PrismEffects.OnEnable");
        Enable(new FastBlurStartPatch(), "FastBlur.Start");
        Enable(new HbaoApplyPresetPatch(), "HBAO_Core.ApplyPreset");
        Enable(new PlayerInitPatch(), "Player.Init");
        Enable(new NightVisionStartSwitchPatch(), "NightVision.StartSwitch");

        // Prism/FastBlur/HBAO anchors are silent when the component is not on the camera any more,
        // so the camera set is also polled: this is what actually reports the raid camera.
        try
        {
            ClassInjector.RegisterTypeInIl2Cpp<DiagTicker>();
            var host = new GameObject("AmandsGraphicsDiag");
            host.hideFlags = HideFlags.HideAndDontSave;
            UnityEngine.Object.DontDestroyOnLoad(host);
            host.AddComponent<DiagTicker>();
            Logger.LogInfo("[diag] camera scanner started");
        }
        catch (Exception ex)
        {
            Logger.LogError($"[diag] camera scanner failed: {ex.GetType().Name}: {ex.Message}");
        }

        Logger.LogInfo("[diag] diagnostics ready");
    }

    private static void Enable(ModulePatch patch, string name)
    {
        try
        {
            patch.Enable();
            Logger.LogInfo($"[diag] patch {name}: installed");
        }
        catch (Exception ex)
        {
            // one dead anchor must never take the whole diagnostic build down
            Logger.LogError($"[diag] patch {name}: FAILED {ex.GetType().Name}: {ex.Message}");
        }
    }
}

internal static class DiagRefs
{
    public static ManualLogSource Log => DiagPlugin.Logger;
}
