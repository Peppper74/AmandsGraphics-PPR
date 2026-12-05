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

    private static bool _reapplyPending;
    private static float _reapplyAt;

    private static bool _nvgRepushPending;
    private static float _nvgRepushAt;

    /// <summary>Current master switch state — config edits re-apply through SetMode only when this is on.</summary>
    public static bool IsModeOn => _graphicsMode;

    /// <summary>Queues one re-apply; a slider drag fires dozens of changes, so they collapse into one.</summary>
    public static void RequestReapply(string reason)
    {
        _reapplyPending = true;
        _reapplyAt = Time.time + 0.15f;
    }

    /// <summary>NVG-specific re-push: rebuilds the effect's command buffer, so it must not run on every edit.</summary>
    public static void RequestNvgRepush()
    {
        _nvgRepushPending = true;
        _nvgRepushAt = Time.time + 0.6f;
    }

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
            UpdateNvgMode();
            Hud.Update();

            // a config edit while the mode is on re-applies everything (debounced)
            if (_reapplyPending && Time.time >= _reapplyAt)
            {
                _reapplyPending = false;
                if (_graphicsMode) SetMode(true, "config change");
            }

            // NVG rebuilds its command buffer, so it is repushed only on its own settings, not on every edit
            if (_nvgRepushPending && Time.time >= _nvgRepushAt)
            {
                _nvgRepushPending = false;
                if (_graphicsMode) NvgControl.PushAll();
            }

            // cheap heartbeat: proves the controller runs and whether the renderer is resolvable yet
            if (Time.time >= _nextStatusLog)
            {
                _nextStatusLog = Time.time + 30f;
                var renderer = RenderStackBridge.MainRenderer();
                ALog.Info($"[ags] status: mode={_graphicsMode} renderer={(renderer != null ? "ready" : "none")} renderers={RenderStackBridge.RendererCount()} motionblur={MotionBlurFeature.Describe()} nvg={NvgControl.StatusLine()}");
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

        Hud.Show(on ? "AMANDS ON" : "AMANDS OFF");

        // DOF only when explicitly enabled: a static DOF with default lens values blurs the whole frame
        bool dofOn = on && (AmandsPlugin.DOFEnabled != null && AmandsPlugin.DOFEnabled.Value);
        if (DepthOfFieldFeature.Apply(dofOn, out var dofDetail))
            ALog.Info($"[ags] dof ({(dofOn ? "on" : "off")}): {dofDetail}");
        else
            ALog.Warn($"[ags] dof NOT applied: {dofDetail}");

        ApplyPostEffects(on);
    }

    /// <summary>Bloom / sharpen / tonemapping / vintage — each follows its own config switch.</summary>
    private static void ApplyPostEffects(bool on)
    {
        try
        {
            bool bloom = on && AmandsPlugin.BloomEnabled != null && AmandsPlugin.BloomEnabled.Value;
            PostEffects.ApplyBloom(bloom, out var bloomDetail);
            ALog.Info($"[ags] bloom({(bloom ? "on" : "off")}): {bloomDetail}");
        }
        catch (Exception ex) { ALog.Warn($"[ags] bloom failed: {ex.GetType().Name}: {ex.Message}"); }

        try
        {
            bool sharpen = on && AmandsPlugin.SharpenEnabled != null && AmandsPlugin.SharpenEnabled.Value;
            PostEffects.ApplySharpen(sharpen, out var detail);
            ALog.Info($"[ags] sharpen({(sharpen ? "on" : "off")}): {detail}");
        }
        catch (Exception ex) { ALog.Warn($"[ags] sharpen failed: {ex.GetType().Name}: {ex.Message}"); }

        try
        {
            bool tonemap = on && AmandsPlugin.TonemapEnabled != null && AmandsPlugin.TonemapEnabled.Value;
            PostEffects.ApplyTonemapping(tonemap, out var detail);
            ALog.Info($"[ags] tonemap({(tonemap ? "on" : "off")}): {detail}");
        }
        catch (Exception ex) { ALog.Warn($"[ags] tonemap failed: {ex.GetType().Name}: {ex.Message}"); }

        try
        {
            bool vintage = on && AmandsPlugin.VintageEnabled != null && AmandsPlugin.VintageEnabled.Value;
            PostEffects.ApplyVintage(vintage, out var detail);
            ALog.Info($"[ags] vintage({(vintage ? "on" : "off")}): {detail}");
        }
        catch (Exception ex) { ALog.Warn($"[ags] vintage failed: {ex.GetType().Name}: {ex.Message}"); }

        try
        {
            bool hbao = on && AmandsPlugin.HbaoEnabled != null && AmandsPlugin.HbaoEnabled.Value;
            if (HbaoControl.Apply(hbao, out var detail))
                ALog.Info($"[ags] hbao({(hbao ? "on" : "off")}): {detail}");
            else
                ALog.Warn($"[ags] hbao NOT applied: {detail}");
        }
        catch (Exception ex) { ALog.Warn($"[ags] hbao failed: {ex.GetType().Name}: {ex.Message}"); }

        try
        {
            UpdateNvgMode();
        }
        catch (Exception ex) { ALog.Warn($"[ags] nvg failed: {ex.GetType().Name}: {ex.Message}"); }

        try
        {
            if (WorldSettings.Apply(on, out var worldDetail))
                ALog.Info($"[ags] world({(on ? "on" : "off")}): {worldDetail}");
            else
                ALog.Warn($"[ags] world NOT applied: {worldDetail}");
        }
        catch (Exception ex) { ALog.Warn($"[ags] world failed: {ex.GetType().Name}: {ex.Message}"); }

        try
        {
            bool painkiller = on && AmandsPlugin.PainkillerEnabled != null && AmandsPlugin.PainkillerEnabled.Value;
            if (PainkillerControl.Apply(painkiller, out var detail))
                ALog.Info($"[ags] painkiller({(painkiller ? "on" : "off")}): {detail}");
            else
                ALog.Warn($"[ags] painkiller NOT applied: {detail}");
        }
        catch (Exception ex) { ALog.Warn($"[ags] painkiller failed: {ex.GetType().Name}: {ex.Message}"); }
    }

    /// <summary>
    /// Turns NVG substitution on/off. The effect values themselves are substituted in the patched
    /// setters, so there is nothing to write here.
    /// </summary>
    private static void UpdateNvgMode()
    {
        bool want = _graphicsMode && (AmandsPlugin.NvgEnabled != null && AmandsPlugin.NvgEnabled.Value);
        if (want == NvgControl.Tuning) return;

        NvgControl.SetTuning(want, out var detail);
        ALog.Info($"[ags] nvg: {detail}");

        if (want) NvgControl.PushAll();
    }
}
