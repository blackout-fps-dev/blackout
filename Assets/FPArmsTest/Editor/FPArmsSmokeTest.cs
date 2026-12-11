using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;

// THE AUTOMATED FIRST PASS, IN PLAY MODE, WITH NOBODY CLICKING.
//
// It builds the same scene FPArmsBuild ships (FPArmsBuild.MakeScene, one definition for both), enters play
// mode, lets the rig build itself, drives the states it has - idle, reload, back to idle - and measures what
// came out. It exits non-zero on any exception or error, and on the one number that says whether the apk is
// worth installing at all: the weapon's on-screen box. The build that went to the phone had GUN 2400x0 px -
// full width, zero height - and the screen was empty. A zero there now fails the run before an apk is built.
//
// WHAT IT CANNOT SEE: it runs with -nographics, so nothing is rasterised. The camera's projection is real
// maths and runs anyway, so "the weapon is inside the frustum" is a genuine measurement; "the pixels look
// right" is not, and this test does not claim it.
//
// WHY SessionState: entering play mode reloads the domain and wipes every static field. The armed flag and
// the re-hook survive that reload, so the measurement loop is still attached when the scene starts running.
public static class FPArmsSmokeTest
{
    const string Armed = "fparms.smoke.armed";
    const float MinViewport = 0.10f;   // a weapon has to cover at least a tenth of the frame in each direction

    static readonly List<string> errors = new List<string>();
    static readonly List<float> frames = new List<float>();
    static readonly StringBuilder lines = new StringBuilder();
    static bool hooked, finished;
    static double t0;
    static int phase;

    [InitializeOnLoadMethod]
    static void AfterDomainReload()
    {
        if (SessionState.GetBool(Armed, false)) Hook();
    }

    // the -executeMethod entry point
    public static void Run()
    {
        SessionState.SetBool(Armed, true);
        errors.Clear(); frames.Clear(); lines.Length = 0;
        phase = 0; finished = false; t0 = 0;
        FPArmsBuild.MakeAssets();   // the mask and the controller a fresh checkout does not have
        FPArmsBuild.MakeScene();
        Hook();
        Debug.Log("SMOKE: assets and scene built, entering play mode");
        EditorApplication.EnterPlaymode();
    }

    static void Hook()
    {
        if (hooked) return;
        hooked = true;
        Application.logMessageReceived += OnLog;
        EditorApplication.update += Tick;
    }

    static void OnLog(string message, string stack, LogType type)
    {
        if (type != LogType.Exception && type != LogType.Error && type != LogType.Assert) return;
        string first = stack != null && stack.Length > 0 ? stack.Split('\n')[0] : "";
        errors.Add(type + ": " + message + (first.Length > 0 ? " | " + first : ""));
    }

    static void Tick()
    {
        if (finished || !EditorApplication.isPlaying) return;
        if (t0 <= 0) t0 = EditorApplication.timeSinceStartup;
        frames.Add(Time.unscaledDeltaTime * 1000f);
        float t = (float)(EditorApplication.timeSinceStartup - t0);

        if (phase == 0 && t > 1.5f) { phase = 1; Sample("idle"); Call("StartReload"); }
        else if (phase == 1 && t > 3.5f) { phase = 2; Sample("reload"); }
        else if (phase == 2 && t > 5.0f) { Sample("idle again"); Finish(); }
    }

    static void Call(string method)
    {
        var rig = Rig();
        if (rig == null) { errors.Add("Error: no FPArmsRig in the running scene"); return; }
        var m = rig.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        if (m == null) { errors.Add("Error: FPArmsRig has no method " + method); return; }
        try { m.Invoke(rig, null); }
        catch (Exception e) { errors.Add("Exception: " + method + " threw " + e.GetType().Name + ": " + e.Message); }
    }

    static GameObject Rig()
    {
        var go = GameObject.Find("FPArmsTest");
        return go;
    }

    static void Sample(string label)
    {
        var go = Rig();
        if (go == null) { errors.Add("Error: no FPArmsTest object at sample " + label); return; }
        var cam = go.GetComponentInChildren<Camera>(true);
        if (cam == null) { errors.Add("Error: no camera at sample " + label); return; }

        var gun = GameObject.Find("FP_Weapon");
        var soldier = GameObject.Find("FP_Soldier");
        float gw, gh; bool gok = Box(gun, cam, out gw, out gh);
        float bw, bh; bool bok = Box(soldier, cam, out bw, out bh);

        string hand = "none";
        if (soldier != null)
        {
            var anim = soldier.GetComponentInChildren<Animator>(true);
            if (anim != null)
            {
                var bone = anim.GetBoneTransform(HumanBodyBones.RightHand);
                if (bone != null)
                {
                    Vector3 v = cam.transform.InverseTransformPoint(bone.position);
                    hand = v.ToString("F3");
                }
            }
        }
        string line = "SMOKE " + label.PadRight(11)
            + " gun=" + (gok ? (gw * 100f).ToString("F1") + "%x" + (gh * 100f).ToString("F1") + "%" : "none")
            + " body=" + (bok ? (bw * 100f).ToString("F1") + "%x" + (bh * 100f).ToString("F1") + "%" : "none")
            + " hand(eye)=" + hand;
        lines.AppendLine(line);
        Debug.Log(line);
    }

    // the same measurement the rig's overlay shows, in viewport fractions so it does not depend on the
    // batchmode screen size. The box is clamped to the frame, which is why a weapon below the screen reads
    // as full width and zero height instead of a negative number.
    static bool Box(GameObject root, Camera cam, out float w, out float h)
    {
        w = 0f; h = 0f;
        if (root == null || cam == null) return false;
        var rs = root.GetComponentsInChildren<Renderer>(true);
        bool any = false; Bounds b = new Bounds();
        foreach (var r in rs)
        {
            if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
            if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
        }
        if (!any) return false;
        float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
        int used = 0;
        for (int i = 0; i < 8; i++)
        {
            Vector3 p = b.center + new Vector3((i & 1) == 0 ? -b.extents.x : b.extents.x,
                                              (i & 2) == 0 ? -b.extents.y : b.extents.y,
                                              (i & 4) == 0 ? -b.extents.z : b.extents.z);
            Vector3 v = cam.WorldToViewportPoint(p);
            if (v.z <= 0f) continue;
            used++;
            minX = Mathf.Min(minX, v.x); maxX = Mathf.Max(maxX, v.x);
            minY = Mathf.Min(minY, v.y); maxY = Mathf.Max(maxY, v.y);
        }
        if (used < 2) return false;
        w = Mathf.Max(0f, Mathf.Clamp01(maxX) - Mathf.Clamp01(minX));
        h = Mathf.Max(0f, Mathf.Clamp01(maxY) - Mathf.Clamp01(minY));
        return true;
    }

    static void Finish()
    {
        finished = true;
        SessionState.SetBool(Armed, false);

        var gun = GameObject.Find("FP_Weapon");
        var go = Rig();
        var cam = go != null ? go.GetComponentInChildren<Camera>(true) : null;
        float gw, gh; bool gok = Box(gun, cam, out gw, out gh);

        frames.Sort();
        float avg = 0f; foreach (var f in frames) avg += f;
        if (frames.Count > 0) avg /= frames.Count;
        float p95 = frames.Count > 0 ? frames[Mathf.Clamp(Mathf.RoundToInt(frames.Count * 0.95f), 0, frames.Count - 1)] : 0f;

        var verdict = new StringBuilder();
        verdict.AppendLine("SMOKE RESULT");
        verdict.Append(lines.ToString());
        verdict.AppendLine("SMOKE frames=" + frames.Count + " avg=" + avg.ToString("F2") + "ms p95=" + p95.ToString("F2") + "ms"
                           + " (" + (avg > 0f ? (1000f / avg).ToString("F0") : "?") + " fps avg)");
        verdict.AppendLine("SMOKE screen=" + Screen.width + "x" + Screen.height + " graphics=" + SystemInfo.graphicsDeviceType);
        verdict.AppendLine("SMOKE errors=" + errors.Count);
        foreach (var e in errors) verdict.AppendLine("  ! " + e);

        string why = null;
        if (errors.Count > 0) why = errors.Count + " exception/error lines";
        else if (!gok) why = "the weapon could not be projected at all";
        else if (gh < MinViewport) why = "the weapon's box is " + (gh * 100f).ToString("F1") + "% of the frame height, under " + (MinViewport * 100f).ToString("F0") + "%";
        else if (gw < MinViewport) why = "the weapon's box is " + (gw * 100f).ToString("F1") + "% of the frame width, under " + (MinViewport * 100f).ToString("F0") + "%";

        verdict.AppendLine(why == null
            ? "SMOKE PASSED: gun box " + (gw * 100f).ToString("F1") + "%x" + (gh * 100f).ToString("F1") + "% of the frame, no exceptions"
            : "SMOKE FAILED: " + why);
        Console.Out.Write(verdict.ToString());
        Console.Out.Flush();

        EditorApplication.isPlaying = false;
        EditorApplication.Exit(why == null ? 0 : 1);
    }
}
