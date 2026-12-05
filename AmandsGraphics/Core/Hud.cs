using System;
using Il2CppInterop.Runtime;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AmandsGraphics.Core;

/// <summary>
/// "AMANDS ON" toast. In 4.1 this hung off EftBattleUIScreen.Show; that method no longer exists, so the
/// HUD builds and owns its own overlay canvas. Created lazily, hidden after a couple of seconds.
/// </summary>
internal static class Hud
{
    private static GameObject _root;
    private static TextMeshProUGUI _label;
    private static float _hideAt = -1f;
    private static bool _failed;

    public static void Show(string text, float seconds = 2f)
    {
        if (_failed) return;

        try
        {
            EnsureRoot();
            if (_label == null) return;

            _label.text = text;
            _root.SetActive(true);
            _hideAt = Time.time + seconds;
        }
        catch (Exception ex)
        {
            _failed = true;
            ALog.Warn($"[ags] hud failed: {ex.GetType().Name}: {ex.Message}");
        }
    }

    /// <summary>Called from the controller each frame to hide the toast.</summary>
    public static void Update()
    {
        if (_root == null || _hideAt < 0f) return;
        if (Time.time < _hideAt) return;

        _hideAt = -1f;
        try { _root.SetActive(false); } catch { }
    }

    private static void EnsureRoot()
    {
        if (_root != null) return;

        _root = new GameObject("AmandsGraphicsHud");
        _root.hideFlags = HideFlags.HideAndDontSave;
        UnityEngine.Object.DontDestroyOnLoad(_root);

        var canvas = _root.AddComponent(Il2CppType.From(typeof(Canvas))).TryCast<Canvas>();
        if (canvas == null) throw new InvalidOperationException("Canvas not created");

        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 30000;

        var scaler = _root.AddComponent(Il2CppType.From(typeof(CanvasScaler))).TryCast<CanvasScaler>();
        if (scaler != null)
        {
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
        }

        var labelGo = new GameObject("label");
        labelGo.transform.SetParent(_root.transform, false);

        _label = labelGo.AddComponent(Il2CppType.From(typeof(TextMeshProUGUI))).TryCast<TextMeshProUGUI>();
        if (_label == null) throw new InvalidOperationException("TextMeshProUGUI not created");

        _label.text = "";
        _label.fontSize = 26f;
        _label.alignment = TextAlignmentOptions.Center;
        _label.color = new Color(0.84f, 0.88f, 0.95f, 0.69f);
        _label.enableWordWrapping = false;

        var rect = _label.rectTransform;
        rect.anchorMin = new Vector2(0.5f, 1f);
        rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(0f, -60f);
        rect.sizeDelta = new Vector2(600f, 60f);

        _root.SetActive(false);
        ALog.Info("[ags] hud created");
    }
}
