using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Real frames from inside the defence mode, taken in a headless editor under a virtual display.
// Nothing is uploaded: each frame leaves the job log as chunked base64, so the pictures can be looked
// at without a public host and without any extra token scope.
//
// Two things this has to survive, both learned on the main game:
//  - it is driven by EditorApplication.update, never by a loop: a blocking loop stops the editor
//    ticking, play mode never enters, and the game never boots.
//  - entering play mode reloads the script domain and wipes every static here, so the session flag
//    lives in SessionState and the game reference is looked up again instead of trusted.
[InitializeOnLoad]
public static class HayyCapture
{
    const int W = 1280, H = 720;
    const string ACTIVE = "HAYYCAP_ACTIVE";
    static HayyGame game;
    static IEnumerator seq;
    static double t0;

    static HayyCapture()
    {
        if (SessionState.GetBool(ACTIVE, false))
        {
            t0 = EditorApplication.timeSinceStartup;
            if (seq == null) seq = Sequence();
            EditorApplication.update += Tick;
        }
    }

    public static void Run()
    {
        try
        {
            Directory.CreateDirectory("Shots");
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var go = new GameObject("Hayy");
            game = go.AddComponent<HayyGame>();
            SessionState.SetBool(ACTIVE, true);
            seq = Sequence();
            t0 = EditorApplication.timeSinceStartup;
            EditorApplication.update += Tick;
            Debug.Log("SHOTS: entering play mode");
            EditorApplication.EnterPlaymode();
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("SHOTS: failed " + One(e));
            Finish(1);
        }
    }

    static void Tick()
    {
        try
        {
            if (EditorApplication.timeSinceStartup - t0 > 900.0) { Debug.LogWarning("SHOTS: timed out after 15 min"); Finish(1); return; }
            if (seq == null) return;
            if (!seq.MoveNext()) { seq = null; Finish(0); }
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("SHOTS: failed " + One(e));
            Finish(1);
        }
    }

    static void Finish(int code)
    {
        SessionState.SetBool(ACTIVE, false);
        try { EditorApplication.update -= Tick; } catch { }
        Debug.Log("SHOTS: exiting " + code);
        try { EditorApplication.Exit(code); } catch { }
    }

    static string One(System.Exception e)
    {
        string st = e.StackTrace ?? "";
        int nl = st.IndexOf('\n');
        if (nl > 0) st = st.Substring(0, nl);
        return e.GetType().Name + ": " + e.Message + " @ " + st.Trim();
    }

    static IEnumerator Frames(int n)
    {
        for (int i = 0; i < n; i++) yield return null;
    }

    static IEnumerator Seconds(float s)
    {
        float until = Time.time + s;
        while (Time.time < until) yield return null;
    }

    static float YawTo(Vector3 from, Vector3 to)
    {
        Vector3 d = to - from;
        return Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
    }

    static float PitchTo(Vector3 from, Vector3 to)
    {
        Vector3 d = to - from;
        float flat = new Vector2(d.x, d.z).magnitude;
        return Mathf.Atan2(d.y, flat) * Mathf.Rad2Deg;
    }

    static IEnumerator Sequence()
    {
        int n = 0;
        while (!Application.isPlaying)
        {
            n++;
            if (n > 1800) { Debug.LogWarning("SHOTS: play mode never started"); yield break; }
            yield return null;
        }
        Debug.Log("SHOTS: play mode is running");
        n = 0;
        while (!HayyGame.Ready)
        {
            n++;
            if (n > 9000) { Debug.LogWarning("SHOTS: the mode never finished booting, frames=" + Time.frameCount); yield break; }
            yield return null;
        }
        if (game == null) game = Object.FindFirstObjectByType<HayyGame>();
        Debug.Log("SHOTS: ready after " + n + " frames, game=" + (game != null));
        if (game == null) yield break;
        yield return Seconds(1.5f);

        // the intro card is drawn by OnGUI, so it needs a screen grab rather than a camera render
        ScreenShot("00_intro");
        yield return Frames(4);

        game.CapBegin();
        yield return Frames(6);

        Pose(new Vector3(0f, 1.75f, 34f), new Vector3(12f, 3.5f, 0f), "01_street");
        yield return Frames(10);
        WorldShot("01_street");

        Pose(new Vector3(6.5f, 1.65f, 0f), new Vector3(12.25f, 1.5f, 0f), "02_front_door");
        yield return Frames(8);
        WorldShot("02_front_door");

        Pose(new Vector3(6.5f, 1.65f, -7.5f), new Vector3(12.25f, 1.7f, -7.5f), "03_window");
        yield return Frames(8);
        WorldShot("03_window");

        Pose(new Vector3(26f, 1.65f, 0f), new Vector3(12.25f, 1.5f, 0f), "04_interior");
        yield return Frames(8);
        WorldShot("04_interior");

        Pose(new Vector3(20f, 11.9f, 4f), new Vector3(6f, 1f, 8f), "05_roof");
        yield return Frames(8);
        WorldShot("05_roof");

        // a live wave, spawned close enough to be in the frame: the first wave's walk-in takes 15 s
        // and a screenshot is not worth fifteen seconds of a build slot
        game.CapSpawnNear(5);
        yield return Seconds(2.5f);
        Pose(new Vector3(19f, 1.65f, 0f), new Vector3(12.25f, 1.6f, 0f), "06_wave");
        yield return Frames(10);
        WorldShot("06_wave");

        Vector3 ep = game.CapEnemy(0);
        if (ep != Vector3.zero)
        {
            Vector3 cp = ep + new Vector3(-4.5f, 0f, -3.5f);
            cp.y = ep.y + 1.65f;
            Pose(cp, ep + Vector3.up * 1.1f, "07_soldier");
            yield return Frames(8);
            WorldShot("07_soldier");
        }
        else Debug.LogWarning("SHOTS: no enemy to frame, 07 skipped");

        // the intermission panel and a story beat: both are OnGUI, both go through a screen grab
        game.CapBreak();
        yield return Frames(8);
        ScreenShot("08_intermission");

        game.CapStory(1);
        yield return Seconds(1.2f);
        ScreenShot("09_story");
        yield return Frames(4);

        game.CapStory(2);
        yield return Seconds(1.2f);
        ScreenShot("10_story_final");

        Debug.Log("SHOTS: sequence done");
    }

    static void Pose(Vector3 pos, Vector3 lookAt, string name)
    {
        try
        {
            game.CapPose(pos, YawTo(pos, lookAt), PitchTo(pos, lookAt));
        }
        catch (System.Exception e) { Debug.LogWarning("SHOTS: pose " + name + " failed " + One(e)); }
    }

    // a camera render: the geometry, the soldiers, the barricades, the tracers
    static void WorldShot(string name)
    {
        try
        {
            var cam = game.CapCam != null ? game.CapCam.GetComponent<Camera>() : null;
            if (cam == null) { Debug.LogWarning("SHOTS: no camera for " + name); return; }
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            try
            {
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                tex.Apply();
                cam.targetTexture = null;
                RenderTexture.active = null;
                try { File.WriteAllBytes("Shots/" + name + ".jpg", tex.EncodeToJPG(88)); } catch { }
                Emit(name, tex, 88);
            }
            finally
            {
                cam.targetTexture = null;
                RenderTexture.active = null;
                Object.DestroyImmediate(tex);
                rt.Release();
            }
        }
        catch (System.Exception e) { Debug.LogWarning("SHOTS: world shot " + name + " failed " + One(e)); }
    }

    // a screen grab: the only way to get the HUD, the intermission panel and the story cards, because
    // OnGUI draws after every camera has finished
    static void ScreenShot(string name)
    {
        try
        {
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            if (tex == null) { Debug.LogWarning("SCRNSHOT " + name + " returned nothing"); return; }
            bool blank = IsBlank(tex);
            Debug.Log("SCRNSHOT " + name + " " + tex.width + "x" + tex.height + " blank=" + blank);
            if (!blank) Emit(name, tex, 86);
            else Object.DestroyImmediate(tex);
        }
        catch (System.Exception e) { Debug.LogWarning("SCRNSHOT " + name + " failed " + One(e)); }
    }

    static bool IsBlank(Texture2D t)
    {
        try
        {
            var c0 = t.GetPixel(t.width / 3, t.height / 3);
            var c1 = t.GetPixel(t.width / 2, t.height / 2);
            var c2 = t.GetPixel(t.width * 2 / 3, t.height / 4);
            return Mathf.Abs(c0.r - c1.r) + Mathf.Abs(c1.r - c2.r) + Mathf.Abs(c0.g - c2.g) < 0.01f;
        }
        catch { return true; }
    }

    static void Emit(string name, Texture2D t, int quality)
    {
        try
        {
            byte[] jpg = t.EncodeToJPG(quality);
            string b = System.Convert.ToBase64String(jpg);
            const int step = 900;
            int parts = (b.Length + step - 1) / step;
            for (int i = 0; i < parts; i++)
            {
                int len = Mathf.Min(step, b.Length - i * step);
                Debug.Log("SHOTB64 " + name + " " + (i + 1) + "/" + parts + " " + b.Substring(i * step, len));
            }
            Debug.Log("SHOTJPG " + name + " " + jpg.Length + " bytes " + t.width + "x" + t.height);
        }
        catch (System.Exception e) { Debug.LogWarning("SHOTB64 " + name + " failed: " + e.Message); }
        finally { Object.DestroyImmediate(t); }
    }
}
