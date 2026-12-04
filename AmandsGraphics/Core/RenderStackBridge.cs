using System;
using System.Collections.Generic;
using RenderStackStructure.Core;
using RenderStackStructure.Volumes;
using UnityEngine;

namespace AmandsGraphics.Core;

/// <summary>
/// Thin access layer over BSG's RenderStack. Everything the mod needs to touch post-processing goes
/// through here: resolve the global stack, find the camera renderer, get an image effect by Type.
/// No generic calls into the interop — `GetImageEffect(Type)` and `GetFeature(Type)` exist as
/// non-generic overloads, so nothing depends on a generic instantiation the game may never generate.
/// </summary>
internal static class RenderStackBridge
{
    public const string MainCameraName = "FPS Camera RS";
    public const string LegacyMainCameraName = "FPS Camera";
    public const string OpticCameraName = "GameplayCameraOptic(Clone)";
    public const string LegacyOpticCameraName = "BaseOpticCamera(Clone)";
    public const string WeaponCameraName = "Weapon Camera(Clone)";

    private static RenderStack _stack;

    public static RenderStack Stack
    {
        get
        {
            try
            {
                // Never keep a reference across a scene unload: after the raid ends the native stack is
                // freed and touching it from managed code is an access violation, not an exception.
                var current = RenderStackInstance.Instance;
                if (current == null)
                {
                    if (_stack != null)
                    {
                        ALog.Info("[ags] RenderStack released");
                        // the player and optic come from the raid we just left - drop them too,
                        // otherwise the next frame reads freed IL2CPP objects
                        OpticTracker.Reset();
                    }
                    _stack = null;
                    return null;
                }

                if (_stack == null || _stack.Pointer != current.Pointer)
                {
                    _stack = current;
                    ALog.Info($"[ags] RenderStack resolved, initialized={SafeIsInitialized()} renderers={RendererCount()}");
                }
            }
            catch (Exception ex)
            {
                _stack = null;
                ALog.Warn($"[ags] RenderStackInstance failed: {ex.GetType().Name}: {ex.Message}");
            }

            return _stack;
        }
    }

    /// <summary>Drops the cached stack (call on raid end / scene change so the next raid re-resolves).</summary>
    public static void Reset() => _stack = null;

    public static CameraRenderer Renderer(string cameraObjectName)
    {
        var stack = Stack;
        if (stack == null) return null;

        try
        {
            var list = stack._renderers;
            if (list == null) return null;

            for (int i = 0; i < list.Count; i++)
            {
                var r = list[i];
                if (r == null) continue;

                try
                {
                    var cam = r.Camera;
                    if (cam != null && cam.gameObject.name == cameraObjectName) return r;
                }
                catch { }
            }
        }
        catch (Exception ex)
        {
            ALog.Warn($"[ags] renderer scan failed: {ex.GetType().Name}: {ex.Message}");
        }

        return null;
    }

    public static CameraRenderer MainRenderer() =>
        Renderer(MainCameraName) ?? Renderer(LegacyMainCameraName);

    public static CameraRenderer OpticRenderer() =>
        Renderer(OpticCameraName) ?? Renderer(LegacyOpticCameraName);

    /// <summary>Image effect of the given type on a camera renderer, or null when the camera has none.</summary>
    public static IImageEffect Effect(CameraRenderer renderer, Type effectType)
    {
        if (renderer == null || effectType == null) return null;
        try { return renderer.GetImageEffect(effectType); }
        catch (Exception ex)
        {
            ALog.Warn($"[ags] GetImageEffect({effectType.Name}) failed: {ex.GetType().Name}: {ex.Message}");
            return null;
        }
    }

    public static T EffectAs<T>(CameraRenderer renderer, Type effectType) where T : class
    {
        var e = Effect(renderer, effectType);
        if (e == null) return null;
        try { return e.TryCast<T>(); } catch { return null; }
    }

    /// <summary>
    /// Feature of the given type (HbaoFeature, Scattering, ...). Features are not image effects and have
    /// no per-renderer accessor, so the whole feature set is walked and matched by runtime type.
    /// </summary>
    public static T FeatureAs<T>(Type featureType) where T : class
    {
        var stack = Stack;
        if (stack == null || featureType == null) return null;

        try
        {
            var set = stack._features;
            var list = set?._features;
            if (list == null) return null;

            for (int i = 0; i < list.Count; i++)
            {
                var feature = list[i];
                if (feature == null) continue;

                if (feature.GetType() == featureType)
                    return feature.TryCast<T>();
            }
        }
        catch (Exception ex)
        {
            ALog.Warn($"[ags] feature scan failed: {ex.GetType().Name}: {ex.Message}");
        }

        return null;
    }

    public static int RendererCount()
    {
        try { return _stack?._renderers?.Count ?? -1; } catch { return -1; }
    }

    private static bool SafeIsInitialized()
    {
        try { return RenderStackInstance.IsInitialized; } catch { return false; }
    }
}

/// <summary>Log helper so feature code never throws because a log call failed.</summary>
internal static class ALog
{
    public static void Info(string message)
    {
        try { Plugin.AmandsPlugin.Logger?.LogInfo(message); } catch { }
    }

    public static void Warn(string message)
    {
        try { Plugin.AmandsPlugin.Logger?.LogWarning(message); } catch { }
    }

    public static void Error(string message)
    {
        try { Plugin.AmandsPlugin.Logger?.LogError(message); } catch { }
    }
}
