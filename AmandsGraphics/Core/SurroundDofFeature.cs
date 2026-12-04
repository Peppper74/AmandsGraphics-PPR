using System;
using RenderStackStructure.ImageEffects.DepthOfFieldStructure;
using UnityEngine;

namespace AmandsGraphics.Core;

/// <summary>
/// Surround DOF, as it worked in 4.1: depth of field only while the player is looking through a real
/// optic, focused on the aim point so the sight picture stays sharp and the rest of the frame blurs.
///
/// Two things stop the effect from firing before the scope is actually up:
///  - `_currentScopeWeight` gates the start (IsAiming is already true while the weapon is still rising);
///  - the strength ramps with MoveTowards instead of switching, which is what 4.1's animated
///    SurroundDOFAnimation did. Without it the background pops a frame before the scope picture appears.
/// </summary>
internal static class SurroundDofFeature
{
    private static float _strength;
    private static float _focus01Smooth = -1f;
    private static float _lastFocus01 = -1f;
    private static bool _loggedOn;
    private static bool _modeHintLogged;

    public static void Update(bool graphicsMode)
    {
        float speed = Plugin.AmandsPlugin.SurroundDofSpeed != null ? Plugin.AmandsPlugin.SurroundDofSpeed.Value : 6f;

        var config = Plugin.AmandsPlugin.SurroundDof;
        if (config == null || !config.Value) { FadeOut(speed); return; }

        var player = OpticTracker.Player;
        if (player == null) { FadeOut(speed); return; }

        var pwa = player.ProceduralWeaponAnimation;
        if (pwa == null || !pwa.IsAiming) { FadeOut(speed); return; }

        var mod = pwa.CurrentAimingMod;
        if (mod == null) { FadeOut(speed); return; }

        float zoom;
        bool collimator;
        try
        {
            zoom = mod.GetCurrentOpticZoom();
            collimator = mod.SelectedScopeIndex != 0;    // 0 = through the scope, otherwise reflex/iron
        }
        catch (Exception ex)
        {
            ALog.Warn($"[ags] optic zoom read failed: {ex.GetType().Name}");
            FadeOut(speed);
            return;
        }

        float threshold = Plugin.AmandsPlugin.SurroundDofZoom != null ? Plugin.AmandsPlugin.SurroundDofZoom.Value : 2f;
        if (collimator || zoom < threshold) { FadeOut(speed); return; }

        if (!graphicsMode)
        {
            FadeOut(speed);
            if (!_modeHintLogged)
            {
                _modeHintLogged = true;
                ALog.Warn($"[ags] surround dof waiting: graphics mode is OFF — press {Plugin.AmandsPlugin.ToggleKey?.Value.MainKey.ToString() ?? "Insert"} to enable it");
            }
            return;
        }

        // IsAiming is already true while the weapon is still coming up - wait for the scope to be in view
        float scopeWeight = -1f;
        try { scopeWeight = pwa._currentScopeWeight; } catch { }
        if (scopeWeight >= 0f && scopeWeight < 0.8f) { FadeOut(speed); return; }

        OpticTracker.TryFindBackLensFallback();
        var lens = OpticTracker.BackLens;

        var renderer = RenderStackBridge.MainRenderer();
        if (renderer == null) { FadeOut(speed); return; }

        var effect = RenderStackBridge.EffectAs<DepthOfField>(renderer, typeof(DepthOfField));
        if (effect == null) { FadeOut(speed); return; }

        Camera cam = null;
        try { cam = renderer.Camera; } catch { }
        if (cam == null) { FadeOut(speed); return; }

        // focus on whatever the aim point covers; the back lens only feeds the fallback distance
        float focusDistance;
        bool raycaster = false;
        try
        {
            int mask = LayerMask.GetMask("Terrain", "HighPolyCollider", "HitCollider");
            RaycastHit hit;
            if (Physics.Raycast(cam.transform.position, cam.transform.forward, out hit, 1000f, mask, QueryTriggerInteraction.Ignore))
            {
                focusDistance = Math.Max(0.5f, hit.distance);
                raycaster = true;
            }
            else focusDistance = 500f;
        }
        catch (Exception ex)
        {
            ALog.Warn($"[ags] focus raycast failed: {ex.GetType().Name}");
            focusDistance = lens != null ? 30f : 500f;
        }

        float focus01;
        try { focus01 = effect.GetFocalDistance01(focusDistance, cam); }
        catch (Exception ex)
        {
            ALog.Warn($"[ags] GetFocalDistance01 failed: {ex.GetType().Name}");
            FadeOut(speed);
            return;
        }

        _focus01Smooth = _focus01Smooth <= 0f ? focus01 : Mathf.Lerp(_focus01Smooth, focus01, Math.Min(1f, Time.deltaTime * 8f));

        _strength = Mathf.MoveTowards(_strength, 1f, Time.deltaTime * speed);

        float aperture = Plugin.AmandsPlugin.DOFAperture != null ? Plugin.AmandsPlugin.DOFAperture.Value : 8f;
        float maxBlur = Plugin.AmandsPlugin.DOFMaxBlur != null ? Plugin.AmandsPlugin.DOFMaxBlur.Value : 1.5f;

        Apply(effect, _focus01Smooth, aperture, maxBlur * _strength, _strength);

        if (!_loggedOn)
        {
            _loggedOn = true;
            ALog.Info($"[ags] surround dof ON: zoom={zoom:0.##} weight={scopeWeight:0.##} focusDist={focusDistance:0.#}m ray={raycaster} focus01={_focus01Smooth:0.####} aperture={aperture:0.##} maxBlur={maxBlur:0.##}");
        }
        else if (Math.Abs(_focus01Smooth - _lastFocus01) > 0.0005f)
        {
            _lastFocus01 = _focus01Smooth;
            ALog.Info($"[ags] surround dof focus {_focus01Smooth:0.####} (focusDist={focusDistance:0.#}m ray={raycaster}) strength={_strength:0.##}");
        }
    }

    private static void Apply(DepthOfField effect, float focus01, float aperture, float maxBlur, float strength)
    {
        var value = effect.VolumeValue;
        if (value == null) return;

        try { value.Stage(); } catch { }

        var staged = value.Staged;
        staged.Enabled = strength > 0.02f;
        staged.FocusDistance = focus01;
        staged.FocusRange = Math.Max(0.001f, focus01 * 0.25f);
        staged.Aperture = aperture;
        staged.MaxBlur = Math.Max(0.01f, maxBlur);
        value.Staged = staged;

        try { value.ApplyStaged(); } catch (Exception ex) { ALog.Warn($"[ags] surround dof apply failed: {ex.GetType().Name}"); }
    }

    private static void FadeOut(float speed)
    {
        if (_strength <= 0.001f)
        {
            if (_loggedOn) Disable();
            return;
        }

        _strength = Mathf.MoveTowards(_strength, 0f, Time.deltaTime * speed);

        var renderer = RenderStackBridge.MainRenderer();
        var effect = renderer == null ? null : RenderStackBridge.EffectAs<DepthOfField>(renderer, typeof(DepthOfField));
        if (effect != null && _strength > 0.02f)
        {
            float aperture = Plugin.AmandsPlugin.DOFAperture != null ? Plugin.AmandsPlugin.DOFAperture.Value : 8f;
            float maxBlur = Plugin.AmandsPlugin.DOFMaxBlur != null ? Plugin.AmandsPlugin.DOFMaxBlur.Value : 1.5f;
            Apply(effect, _focus01Smooth, aperture, maxBlur * _strength, _strength);
        }
        else
        {
            Disable();
        }
    }

    private static void Disable()
    {
        _strength = 0f;
        _focus01Smooth = -1f;
        _lastFocus01 = -1f;

        bool wasOn = _loggedOn;
        _loggedOn = false;

        try
        {
            var renderer = RenderStackBridge.MainRenderer();
            var effect = renderer == null ? null : RenderStackBridge.EffectAs<DepthOfField>(renderer, typeof(DepthOfField));
            var value = effect?.VolumeValue;
            if (value == null) return;

            value.Stage();
            var staged = value.Staged;
            staged.Enabled = false;
            value.Staged = staged;
            value.ApplyStaged();

            if (wasOn) ALog.Info("[ags] surround dof OFF");
        }
        catch (Exception ex)
        {
            ALog.Warn($"[ags] surround dof disable failed: {ex.GetType().Name}: {ex.Message}");
        }
    }
}
