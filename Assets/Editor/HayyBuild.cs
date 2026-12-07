using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

// Entry point for the defence mode: builds the scene from code, then the APK, then asks a second
// editor process for real frames.
//
// The scene is written by this file rather than committed: the main game does the same thing in
// BuildScript, and a scene asset that only ever exists inside a build can never drift from the code
// that made it.
public class HayyBuild
{
    const string ScenePath = "Assets/Scenes/Hayy.unity";
    const string ApkPath = "Builds/HayyPrototype.apk";

    [InitializeOnLoadMethod]
    static void OnLoad()
    {
        try { Ensure(); } catch (System.Exception e) { Debug.LogError("HAYYPREP " + e); }
    }

    public static void Ensure()
    {
        // the shared asset pass: materials, the soldier rig, the weapon models and the sky. This mode
        // reuses them rather than making its own copies.
        BuildScript.Prepare();
        if (File.Exists(ScenePath)) return;
        Directory.CreateDirectory("Assets/Scenes");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var go = new GameObject("Hayy");
        go.AddComponent<HayyGame>();
        EditorSceneManager.SaveScene(scene, ScenePath);
        Debug.Log("HAYY scene written: " + ScenePath);
    }

    public static void BuildAndroid()
    {
        Ensure();
        // Its own package id, so this build sits on the phone next to BLACKOUT instead of replacing
        // it: he has to be able to open the main game after trying the campaign.
        PlayerSettings.productName = "BLACKOUT HAYY";
        PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, "com.sostawy.fps.hayy");
        PlayerSettings.Android.bundleVersionCode = 1;
        PlayerSettings.bundleVersion = "0.1";
        Debug.Log("HAYY package com.sostawy.fps.hayy");
        Directory.CreateDirectory("Builds");
        var options = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = ApkPath,
            target = BuildTarget.Android,
            options = BuildOptions.None
        };
        BuildReport report = BuildPipeline.BuildPlayer(options);
        Debug.Log("HAYY BUILD RESULT: " + report.summary.result + " size=" + report.summary.totalSize);
        if (report.summary.result == BuildResult.Succeeded) CaptureShots();
        EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
    }

    // The build runs with -nographics, where no camera can render. So the frames come from a second
    // editor process with a virtual display and software OpenGL, started here, and every frame is
    // printed as chunked base64 in the job log. Best effort: it never fails the build.
    static void CaptureShots()
    {
        try
        {
            double mins = (System.DateTime.Now - System.Diagnostics.Process.GetCurrentProcess().StartTime).TotalMinutes;
            if (mins > 105) { Debug.Log("HAYYSHOTS: skipped, " + mins.ToString("F0") + " min into the job"); return; }
            const string unity = "/opt/unity/Editor/Unity";
            if (!File.Exists(unity)) { Debug.Log("HAYYSHOTS: no editor at " + unity); return; }
            if (!Sh("which xvfb-run").Contains("xvfb-run")) { Debug.Log("HAYYSHOTS: no xvfb-run"); return; }
            const string dst = "/tmp/hayycap";
            if (!Directory.Exists(dst + "/Assets")) { Debug.Log("HAYYSHOTS: copying the project to " + dst); Sh("cp -a /project " + dst); }
            if (!Directory.Exists(dst + "/Assets")) { Debug.Log("HAYYSHOTS: copy failed"); return; }
            string cmd = "timeout 1800 xvfb-run -a " + unity + " -batchmode -force-glcore -projectPath " + dst
                + " -executeMethod HayyCapture.Run -logFile /project/hayycap.log";
            Debug.Log("HAYYSHOTS: starting " + cmd);
            Debug.Log(Sh(cmd));
            string log = "";
            try { log = File.ReadAllText("/project/hayycap.log"); } catch { }
            var all = log.Split('\n');
            int shown = 0;
            foreach (var line in all)
            {
                if (line.Contains("SHOTB64") || line.Contains("SHOTJPG") || line.Contains("SHOT ") || line.Contains("SHOTS:")
                    || line.Contains("HAYY") || line.Contains("SCRNSHOT"))
                {
                    Debug.Log("[hayycap] " + line.Trim());
                    shown++;
                }
            }
            Debug.Log("HAYYSHOTS: log lines=" + all.Length + " shown=" + shown);
            if (shown == 0)
            {
                int from = Mathf.Max(0, all.Length - 60);
                for (int i = from; i < all.Length; i++) Debug.Log("[hayytail] " + all[i].Trim());
            }
        }
        catch (System.Exception e) { Debug.LogWarning("HAYYSHOTS: skipped " + e.Message); }
    }

    static string Sh(string cmd)
    {
        try
        {
            var psi = new System.Diagnostics.ProcessStartInfo("bash", "-lc " + Quote(cmd));
            psi.RedirectStandardOutput = true; psi.RedirectStandardError = true; psi.UseShellExecute = false;
            var p = System.Diagnostics.Process.Start(psi);
            string outp = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
            p.WaitForExit(1000000);
            return outp;
        }
        catch (System.Exception e) { return "SH: " + e.Message; }
    }

    static string Quote(string s) { return "'" + s.Replace("'", "'\\''") + "'"; }
}
