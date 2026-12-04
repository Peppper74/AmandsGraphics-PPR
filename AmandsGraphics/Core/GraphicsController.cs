using System;
using AmandsGraphics.Plugin;
using UnityEngine;

namespace AmandsGraphics.Core;

/// <summary>
/// Injected per-frame host. BasePlugin is not a MonoBehaviour, so the mod owns this one component for
/// input and periodic state work (same pattern as the other 5.0 ports on this install).
/// </summary>
public sealed class GraphicsController : MonoBehaviour
{
    public GraphicsController(IntPtr ptr) : base(ptr) { }

    private static bool _graphicsMode;
    private static float _nextStatusLog;
    private static bool _inputBroken;

    /// <summary>Current master switch state — config edits re-apply through SetMode only when this is on.</summary>
    public static bool IsModeOn => _graphicsMode;

    public void Update()
    {
        try
        {
            var key = AmandsPlugin.ToggleKey != null ? AmandsPlugin.ToggleKey.Value.MainKey : KeyCode.Insert;
            if (Input.GetKeyDown(key))
            {
                _graphicsMode = !_graphicsMode;
                SetMode(_graphicsMode, "hotkey");
            }

            // aim-dependent effects have to run every frame; they no-op unless the mode is on
            SurroundDofFeature.Update(_graphicsMode);

            // cheap heartbeat: proves the controller runs and whether the renderer is resolvable yet
            if (Time.time >= _nextStatusLog)
            {
                _nextStatusLog = Time.time + 30f;
                var renderer = RenderStackBridge.MainRenderer();
                ALog.Info($"[ags] status: mode={_graphicsMode} renderer={(renderer != null ? "ready" : "none")} renderers={RenderStackBridge.RendererCount()} motionblur={MotionBlurFeature.Describe()}");
            }
        }
        catch (Exception ex)
        {
            if (!_inputBroken)
            {
                _inputBroken = true;
                ALog.Warn($"[ags] controller update failed: {ex.GetType().Name}: {ex.Message}");
            }
        }
    }

    public static void SetMode(bool on, string reason)
    {
        _graphicsMode = on;

        // Motion blur must follow its own config entry, not the master switch
        bool motionBlurOn = on && (AmandsPlugin.MotionBlurEnabled != null && AmandsPlugin.MotionBlurEnabled.Value);
        if (MotionBlurFeature.Apply(motionBlurOn, out var detail))
            ALog.Info($"[ags] graphics {(on ? "ON" : "OFF")} ({reason}); motionblur({(motionBlurOn ? "on" : "off")}): {detail}");
        else
            ALog.Warn($"[ags] graphics {(on ? "ON" : "OFF")} ({reason}); motionblur NOT applied: {detail}");

        // DOF only when explicitly enabled: a static DOF with default lens values blurs the whole frame
        bool dofOn = on && (AmandsPlugin.DOFEnabled != null && AmandsPlugin.DOFEnabled.Value);
        if (DepthOfFieldFeature.Apply(dofOn, out var dofDetail))
            ALog.Info($"[ags] dof ({(dofOn ? "on" : "off")}): {dofDetail}");
        else
            ALog.Warn($"[ags] dof NOT applied: {dofDetail}");
    }
}
