using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AmandsGraphics.Core;

/// <summary>
/// Per-map fog and sky ("MysticalGlow") from 4.1, which drove LevelSettings.ZeroLevel and
/// LevelSettings.SkyColor. LevelSettings still exists on the location object; in 4.1 it was found by a
/// hand-written per-scene object name table, kept here, with a scene scan as the fallback because the
/// object names are not contractual.
/// </summary>
internal static class WorldSettings
{
    private static readonly Dictionary<string, string> LocationObjects = new()
    {
        { "Sandbox_Scripts", "---Sandbox_ levelsettings ---" },
        { "City_Scripts", "---City_ levelsettings ---" },
        { "Laboratory_Scripts", "---Laboratory_levelsettings---" },
        { "custom_Scripts", "---Custom_levelsettings---" },
        { "Factory_Rework_Day_Scripts", "---FactoryDay_levelsettings---" },
        { "Factory_Rework_Night_Scripts", "---FactoryDay_levelsettings---" },
        { "Lighthouse_Scripts", "---Lighthouse_levelsettings---" },
        { "Shopping_Mall_Scripts", "---Interchange_levelsettings---" },
        { "woods_Scripts", "---Woods_levelsettings---" },
        { "Reserve_Base_Scripts", "---Reserve_levelsettings---" },
        { "shoreline_scripts", "---ShoreLine_levelsettings---" },
        { "default", "!settings" }
    };

    private static LevelSettings _settings;
    private static string _scene;
    private static bool _baseline;
    private static float _baseZeroLevel;
    private static Color _baseSkyColor;

    public static bool Apply(bool on, out string detail)
    {
        detail = null;

        var settings = Find();
        if (settings == null)
        {
            detail = "LevelSettings not found in this scene";
            return false;
        }

        if (!_baseline)
        {
            try
            {
                _baseZeroLevel = settings.ZeroLevel;
                _baseSkyColor = settings.SkyColor;
                _baseline = true;
                ALog.Info($"[ags] world baseline: zeroLevel={_baseZeroLevel:0.###} sky={_baseSkyColor}");
            }
            catch (Exception ex)
            {
                ALog.Warn($"[ags] world baseline read failed: {ex.GetType().Name}");
            }
        }

        bool glow = on && Plugin.AmandsPlugin.MysticalGlow != null && Plugin.AmandsPlugin.MysticalGlow.Value;
        float fogDelta = on && Plugin.AmandsPlugin.FogLevel != null ? Plugin.AmandsPlugin.FogLevel.Value : 0f;

        try
        {
            settings.ZeroLevel = _baseZeroLevel + fogDelta;

            if (glow)
            {
                float intensity = Plugin.AmandsPlugin.MysticalGlowIntensity != null
                    ? Plugin.AmandsPlugin.MysticalGlowIntensity.Value : 0.35f;

                // SkyColor is the ambient colour, not a sky texture: blend from the map's own colour
                // towards white so a small value slightly lifts the scene instead of flooding it
                float t = Mathf.Clamp01(intensity);
                settings.SkyColor = Color.Lerp(_baseSkyColor, Color.white, t);
            }
            else
            {
                settings.SkyColor = _baseSkyColor;
            }
        }
        catch (Exception ex)
        {
            detail = $"{ex.GetType().Name}: {ex.Message}";
            return false;
        }

        string scene = "?";
        try { scene = SceneManager.GetActiveScene().name; } catch { }
        detail = $"scene={scene} zeroLevel={_baseZeroLevel + fogDelta:0.###} fogDelta={fogDelta:0.##} glow={(glow ? "on" : "off")}";
        return true;
    }

    private static LevelSettings Find()
    {
        string scene = "?";
        try { scene = SceneManager.GetActiveScene().name; } catch { }

        // a destroyed proxy compares null, which also means the previous raid's baseline is void
        if (_settings == null && _scene != null)
        {
            _baseline = false;
        }

        if (_settings != null && _scene == scene) return _settings;

        _scene = scene;

        string objectName = LocationObjects.TryGetValue(scene, out var mapped) ? mapped : "!settings";
        try
        {
            var go = GameObject.Find(objectName);
            if (go != null)
            {
                _settings = go.GetComponent<LevelSettings>();
                if (_settings != null) return _settings;
            }
        }
        catch { }

        // fallback: any LevelSettings in the loaded scene (names above are not contractual)
        try
        {
            var all = UnityEngine.Object.FindObjectsOfType(Il2CppInterop.Runtime.Il2CppType.From(typeof(LevelSettings)), true);
            if (all != null)
            {
                for (int i = 0; i < all.Length; i++)
                {
                    var candidate = all[i];
                    if (candidate == null) continue;

                    var settings = candidate.TryCast<LevelSettings>();
                    if (settings != null)
                    {
                        _settings = settings;
                        ALog.Info($"[ags] LevelSettings found by scan: '{settings.gameObject.name}'");
                        return _settings;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            ALog.Warn($"[ags] LevelSettings scan failed: {ex.GetType().Name}");
        }

        return null;
    }
}
