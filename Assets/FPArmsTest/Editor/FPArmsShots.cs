using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;

// FRAMES OUT OF THE ENGINE CAMERA, NOT A SCREENSHOT OF A PHONE.
//
// Builds the same scene and the same assets the apk gets, enters play mode, and renders the rig's own camera
// into a 1080x2400 portrait RenderTexture at the states this scene has: idle with the rifle, and aiming down
// the sights. Each frame is written as a PNG under Builds/shots/ and uploaded with the apk artifact.
//
// It also refuses to pass on a blank frame: the background is a known flat colour, so a frame where almost
// every pixel is still that colour is an empty shot, and the run fails instead of shipping a black rectangle.
//
// WHAT THIS SCENE DOES NOT HAVE: one weapon (the AK-47 the rig is built around) and no pause screen. Those are
// game features, not viewmodel-standalone ones; the shot list here is every state this scene can show.
//
// It needs a renderer. The runner has no GPU, so the workflow runs this one under Xvfb with Mesa's software
// GL, without -nographics. That is why the numeric check (FPArmsSmokeTest) stays a separate step: the numbers
// must survive even if the software renderer is the thing that breaks.
public static class FPArmsShots
{
    const string Armed = "fparms.shots.armed";
    const int W = 1080, H = 2400;
    const string OutDir = "Builds/shots";
    const float BlankFraction = 0.02f;   // at least 2% of the frame has to differ from the background

    static readonly List<string> errors = new List<string>();
    static readonly StringBuilder log = new StringBuilder();
    static bool hooked, finished;
    static double t0;
    static int phase;
    static int shotIndex;

    [InitializeOnLoadMethod]
    static void AfterDomainReload()
    {
        if (SessionState.GetBool(Armed, false)) Hook();
    }

    public static void Run()
    {
        SessionState.SetBool(Armed, true);
        errors.Clear(); log.Length = 0;
        phase = 0; shotIndex = 0; finished = false; t0 = 0;
        Directory.CreateDirectory(OutDir);
        FPArmsBuild.MakeAssets();
        FPArmsBuild.MakeScene();
        Hook();
        Debug.Log("SHOTS: assets and scene built, entering play mode");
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
        float t = (float)(EditorApplication.timeSinceStartup - t0);

        if (phase == 0 && t > 1.5f) { phase = 1; Capture("idle"); SetAim(true); }
        else if (phase == 1 && t > 3.5f) { phase = 2; Capture("ads"); SetAim(false); }
        else if (phase == 2 && t > 5.0f) { Finish(); }
    }

    static void SetAim(bool on)
    {
        var go = GameObject.Find("FPArmsTest");
        if (go == null) { errors.Add("Error: no FPArmsTest object"); return; }
        var rig = go.GetComponent<FPArmsRig>();
        if (rig == null) { errors.Add("Error: no FPArmsRig"); return; }
        var f = rig.GetType().GetField("aimed", BindingFlags.Instance | BindingFlags.NonPublic);
        if (f == null) { errors.Add("Error: FPArmsRig has no 'aimed' field"); return; }
        f.SetValue(rig, on);
    }

    static void Capture(string label)
    {
        var go = GameObject.Find("FPArmsTest");
        if (go == null) { errors.Add("Error: no FPArmsTest object at shot " + label); return; }
        var cam = go.GetComponentInChildren<Camera>(true);
        if (cam == null) { errors.Add("Error: no camera at shot " + label); return; }

        RenderTexture rt = null;
        RenderTexture prev = cam.targetTexture;
        float prevAspect = cam.aspect;
        try
        {
            rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            rt.antiAliasing = 1;
            rt.Create();
            cam.targetTexture = rt;
            cam.aspect = (float)W / H;
            cam.Render();

            RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();

            byte[] png = tex.EncodeToPNG();
            shotIndex++;
            string path = OutDir + "/" + shotIndex.ToString("00") + "_" + label + ".png";
            File.WriteAllBytes(path, png);

            float lit = LitFraction(tex, cam.backgroundColor);
            string line = "SHOTS " + path + " " + W + "x" + H + " bytes=" + png.Length
                        + " non-background=" + (lit * 100f).ToString("F1") + "%";
            log.AppendLine(line);
            Debug.Log(line);
            UnityEngine.Object.DestroyImmediate(tex);
            if (lit < BlankFraction) errors.Add("Error: " + path + " is blank (" + (lit * 100f).ToString("F2") + "% of the frame is not the background)");
        }
        catch (Exception e)
        {
            errors.Add("Exception: capture " + label + " failed: " + e.GetType().Name + " " + e.Message);
        }
        finally
        {
            cam.targetTexture = prev;
            cam.aspect = prevAspect;
            RenderTexture.active = null;
            if (rt != null) { rt.Release(); UnityEngine.Object.DestroyImmediate(rt); }
        }
    }

    // how much of the frame is not the camera's own clear colour. A flat background reads ~0%; a gun and a
    // wall in front of it read far above it. The threshold is on the difference, not on brightness, so a dark
    // model on a dark background still counts as content.
    static float LitFraction(Texture2D tex, Color bg)
    {
        var px = tex.GetPixels32();
        int lit = 0;
        byte br = (byte)Mathf.Clamp(Mathf.RoundToInt(bg.r * 255f), 0, 255);
        byte bgg = (byte)Mathf.Clamp(Mathf.RoundToInt(bg.g * 255f), 0, 255);
        byte bb = (byte)Mathf.Clamp(Mathf.RoundToInt(bg.b * 255f), 0, 255);
        for (int i = 0; i < px.Length; i++)
        {
            int dr = Mathf.Abs(px[i].r - br), dg = Mathf.Abs(px[i].g - bgg), db = Mathf.Abs(px[i].b - bb);
            if (dr > 6 || dg > 6 || db > 6) lit++;
        }
        return px.Length > 0 ? (float)lit / px.Length : 0f;
    }

    static void Finish()
    {
        finished = true;
        SessionState.SetBool(Armed, false);

        var verdict = new StringBuilder();
        verdict.AppendLine("SHOTS RESULT");
        verdict.Append(log.ToString());
        verdict.AppendLine("SHOTS errors=" + errors.Count);
        foreach (var e in errors) verdict.AppendLine("  ! " + e);
        verdict.AppendLine(errors.Count == 0
            ? "SHOTS PASSED: " + shotIndex + " frames in " + OutDir
            : "SHOTS FAILED: " + errors.Count + " problem(s)");
        Console.Out.Write(verdict.ToString());
        Console.Out.Flush();

        EditorApplication.isPlaying = false;
        EditorApplication.Exit(errors.Count == 0 ? 0 : 1);
    }
}
