using System;
using System.Collections.Generic;
using RenderStackStructure.Core;
using RenderStackStructure.Volumes;
using UnityEngine;

namespace AmandsGraphics.Diag;

/// <summary>
/// Second-stage dump: reaches the live render stack and lists what the client actually renders with —
/// image effects per camera renderer, features, and the volume system.
/// `RenderStackInstance.Instance` is the global stack (all cameras); a `RenderStackBehavior` on a camera
/// carries a per-camera stack that may be a different object, so both are reported.
/// </summary>
internal static class RenderStackDump
{
    private static string _dumpedScene;

    public static void Dump(GameObject go, string source)
    {
        try
        {
            string scene = "?";
            try { scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name; } catch { }
            if (scene == _dumpedScene) return;

            bool dumpedSomething = false;

            RenderStack global = null;
            try
            {
                global = RenderStackInstance.Instance;
                bool init = false;
                try { init = RenderStackInstance.IsInitialized; } catch { }
                if (global == null)
                {
                    Log($"[diag] GLOBAL RenderStack (scene={scene}): Instance=null initialized={init}");
                }
                else
                {
                    dumpedSomething = true;
                    Log($"[diag] ===== GLOBAL RenderStack (scene={scene}) initialized={init} ptr=0x{global.Pointer.ToInt64():X} =====");
                    DumpFeatures(global);
                    DumpRenderers(global);
                    DumpVolumeSystem(global);
                }
            }
            catch (Exception ex)
            {
                Log($"[diag] RenderStackInstance failed: {ex.GetType().Name}: {ex.Message}");
            }

            var behavior = go.GetComponent<RenderStackBehavior>();
            var local = behavior?._renderStack;
            if (local != null && (global == null || local.Pointer != global.Pointer))
            {
                dumpedSomething = true;
                Log($"[diag] ===== PER-CAMERA RenderStack via '{go.name}' ptr=0x{local.Pointer.ToInt64():X} =====");
                DumpFeatures(local);
                DumpRenderers(local);
                DumpVolumeSystem(local);
            }

            if (dumpedSomething) _dumpedScene = scene;
            else Log($"[diag] RenderStack not resolvable yet (scene={scene}) - will retry");
        }
        catch (Exception ex)
        {
            Log($"[diag] RenderStack dump failed: {ex.GetType().Name}: {ex.Message}");
        }
    }

    private static void DumpFeatures(RenderStack stack)
    {
        var set = stack._features;
        var list = set?._features;
        int n = list?.Count ?? -1;
        Log($"[diag] features: {n}");
        for (int i = 0; i < n; i++)
        {
            var f = list[i];
            if (f == null) continue;
            Log($"[diag]   feature[{i}] {TypeName(f)}");
        }
    }

    private static void DumpRenderers(RenderStack stack)
    {
        var renderers = stack._renderers;
        int n = renderers?.Count ?? -1;
        Log($"[diag] camera renderers: {n}");
        for (int i = 0; i < n; i++)
        {
            var r = renderers[i];
            if (r == null) continue;

            string camName = "?", goName = "?", camType = "?";
            try { camName = r._context?.CameraName; } catch { }
            try { goName = r.Camera != null ? r.Camera.gameObject.name : "null"; } catch { }
            try { camType = r.CameraType != null ? r.CameraType.name : "null"; } catch { }

            var effects = r._imageEffects;
            var list = effects?._imageEffects;
            int en = list?.Count ?? -1;

            var names = new List<string>();
            for (int j = 0; j < en; j++)
            {
                var e = list[j];
                if (e != null) names.Add(TypeName(e));
            }

            bool hasEnabled = false;
            try { hasEnabled = effects != null && effects.HasEnabledEffects; } catch { }

            Log($"[diag]   renderer[{i}] camType='{camType}' cam='{camName}' go='{goName}' enabled={hasEnabled} effects({en})=[{string.Join(", ", names)}]");
        }
    }

    private static void DumpVolumeSystem(RenderStack stack)
    {
        var vs = stack._volumeSystem;
        if (vs == null)
        {
            Log("[diag] volume system: null");
            return;
        }

        int vols = -1, players = -1;
        try { vols = vs.Volumes?.Count ?? -1; } catch { }
        try { players = vs.PlayerVolumes?.Count ?? -1; } catch { }
        Log($"[diag] volume system: volumes={vols} playerVolumes={players}");

        try
        {
            var global = vs.GlobalVolume;
            if (global != null)
            {
                Log("[diag] global volume:");
                LogVolume(global, "    ");
            }
        }
        catch (Exception ex) { Log($"[diag] GlobalVolume failed: {ex.GetType().Name}"); }

        try
        {
            var list = vs.Volumes;
            for (int i = 0; i < list.Count && i < 20; i++)
            {
                var v = list[i];
                if (v == null) continue;
                LogVolume(v, $"  vol[{i}] ");
            }
        }
        catch (Exception ex) { Log($"[diag] Volumes failed: {ex.GetType().Name}"); }
    }

    private static void LogVolume(RenderStackVolume v, string indent)
    {
        string name = "?", isGlobal = "?", prio = "?";
        try { name = v.name; } catch { }
        try { isGlobal = v.IsGlobal.ToString(); } catch { }
        try { prio = v.Priority.ToString(); } catch { }

        var props = v.Properties;
        int n = -1;
        try { n = props?.Count ?? -1; } catch { }
        Log($"[diag]{indent}volume '{name}' type={TypeName(v)} global={isGlobal} prio={prio} props={n}");

        if (props == null) return;
        for (int i = 0; i < n && i < 40; i++)
        {
            RenderStackVolumeProperty p;
            try { p = props[i]; } catch { continue; }
            if (p == null) continue;
            string fields = "?";
            try { fields = p.Fields.ToString(); } catch { }
            Log($"[diag]{indent}  prop[{i}] {TypeName(p)} fields={fields}");
        }
    }

    private static string TypeName(object o)
    {
        try { return o.GetType().FullName; }
        catch { return "<unknown>"; }
    }

    private static void Log(string s)
    {
        try { DiagRefs.Log.LogInfo(s); } catch { }
    }
}
