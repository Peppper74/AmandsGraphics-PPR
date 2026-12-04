using System;
using RenderStackStructure.ImageEffects.DepthOfFieldStructure;
using UnityEngine;

namespace AmandsGraphics.Core;

/// <summary>
/// Surround DOF, as it worked in 4.1: depth of field only while the player is looking through a real
/// optic (zoom at or above the threshold), focused on the optic's back lens so the world around the
/// scope blurs and the sight picture stays sharp.
///
/// Focus units matter: the RenderStack DOF expects 0..1 of the far plane, while the lens distance is in
/// metres, so every distance goes through DepthOfField.GetFocalDistance01(distance, camera).
/// </summary>
internal static class SurroundDofFeature
{
    private static bool _applied;
    private static float _lastFocus01 = -1f;
    private static float _focus01Smooth = -1f;
    private static bool _modeHintLogged;

    public static void Update(bool graphicsMode)
    {
        var config = Plugin.AmandsPlugin.SurroundDof;
        if (config == null || !config.Value)
        {
            Disable();
            return;
        }

        var player = OpticTracker.Player;
        if (player == null)
        {
            Disable();
            return;
        }

        var pwa = player.ProceduralWeaponAnimation;
        if (pwa == null || !pwa.IsAiming)
        {
            Disable();
            return;
        }

        var mod = pwa.CurrentAimingMod;
        if (mod == null)
        {
            Disable();
            return;
        }

        float zoom = 0f;
        bool collimator = true;
        try
        {
            zoom = mod.GetCurrentOpticZoom();
            collimator = mod.SelectedScopeIndex != 0;    // 0 = through the scope, otherwise reflex/iron
        }
        catch (Exception ex)
        {
            ALog.Warn($"[ags] optic zoom read failed: {ex.GetType().Name}");
            Disable();
            return;
        }

        float threshold = Plugin.AmandsPlugin.SurroundDofZoom != null ? Plugin.AmandsPlugin.SurroundDofZoom.Value : 2f;
        if (collimator || zoom < threshold)
        {
            Disable();
            return;
        }

        // engaged optic but the mode is off: say so once instead of silently doing nothing
        if (!graphicsMode)
        {
            Disable();
            if (!_modeHintLogged)
            {
                _modeHintLogged = true;
                ALog.Warn($"[ags] surround dof waiting: graphics mode is OFF — press {Plugin.AmandsPlugin.ToggleKey?.Value.MainKey.ToString() ?? "Insert"} to enable it");
            }
            return;
        }

        OpticTracker.TryFindBackLensFallback();
        var lens = OpticTracker.BackLens;

        var renderer = RenderStackBridge.MainRenderer();
        if (renderer == null)
        {
            Disable();
            return;
        }

        var effect = RenderStackBridge.EffectAs<DepthOfField>(renderer, typeof(DepthOfField));
        if (effect == null)
        {
            Disable();
            return;
        }

        Camera cam = null;
        try { cam = renderer.Camera; } catch { }
        if (cam == null)
        {
            Disable();
            return;
        }

        // Focus on whatever the aim point covers. Focusing on the back lens (0.16 m) put the sharp
        // zone 15 cm in front of the eye, which blurs the whole frame; the lens is only the fallback.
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
            Disable();
            return;
        }

        // smooth so the blur does not pop between rays
        _focus01Smooth = _focus01Smooth <= 0f ? focus01 : Mathf.Lerp(_focus01Smooth, focus01, Math.Min(1f, Time.deltaTime * 8f));

        float aperture = Plugin.AmandsPlugin.DOFAperture != null ? Plugin.AmandsPlugin.DOFAperture.Value : 8f;
        float maxBlur = Plugin.AmandsPlugin.DOFMaxBlur != null ? Plugin.AmandsPlugin.DOFMaxBlur.Value : 1.5f;

        Apply(effect, _focus01Smooth, aperture, maxBlur);

        if (!_applied)
        {
            _applied = true;
            ALog.Info($"[ags] surround dof ON: zoom={zoom:0.##} focusDist={focusDistance:0.#}m ray={raycaster} focus01={_focus01Smooth:0.####} aperture={aperture:0.##} maxBlur={maxBlur:0.##}");
        }
        else if (Math.Abs(_focus01Smooth - _lastFocus01) > 0.0005f)
        {
            _lastFocus01 = _focus01Smooth;
            ALog.Info($"[ags] surround dof focus {_focus01Smooth:0.####} (focusDist={focusDistance:0.#}m ray={raycaster})");
        }
    }

    private static void Apply(DepthOfField effect, float focus01, float aperture, float maxBlur)
    {
        var value = effect.VolumeValue;
        if (value == null) return;

        try { value.Stage(); } catch { }

        var staged = value.Staged;
        staged.Enabled = true;
        staged.FocusDistance = focus01;
        staged.FocusRange = Math.Max(0.001f, focus01 * 0.25f);
        staged.Aperture = aperture;
        staged.MaxBlur = maxBlur;
        value.Staged = staged;

        try { value.ApplyStaged(); } catch (Exception ex) { ALog.Warn($"[ags] surround dof apply failed: {ex.GetType().Name}"); }
    }

    private static void Disable()
    {
        if (!_applied) return;
        _applied = false;
        _lastFocus01 = -1f;
        _focus01Smooth = -1f;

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

            ALog.Info("[ags] surround dof OFF");
        }
        catch (Exception ex)
        {
            ALog.Warn($"[ags] surround dof disable failed: {ex.GetType().Name}: {ex.Message}");
        }
    }
}
