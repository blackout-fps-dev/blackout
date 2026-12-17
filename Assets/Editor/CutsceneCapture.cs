using System;
using System.Collections;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Blackout.Cinematics;

// CAPTURE ONLY. Films the story's opening cutscene from the game's own camera and writes the frames.
//
// Nothing in this file runs in a build, and it changes nothing in the game: it boots the game the way
// the player does, lets the chapter's opening play, and reads the picture off the player's camera. The
// one thing it touches is the "seen" flag for the cutscene it is about to film, because an opening is
// a once-per-device thing and a capture wants to see it.
//
//   xvfb-run -a /opt/unity/Editor/Unity -batchmode -force-glcore -projectPath /project \
//     -executeMethod CutsceneCapture.Run -logFile /project/Builds/cut.log
//
// Frames land in Shots/cut/f00000.png ... one per 1/30 s of game time, and the log says which cutscene
// was caught, how long it ran, and what the middle pixel of every thirtieth frame was, so a black or
// frozen picture is visible in the log and not only in the video.
public static class CutsceneCapture
{
    const string ACTIVE = "CUTCAP_ACTIVE";
    const int W = 1920, H = 1080, FPS = 30;
    const int MAXSECONDS = 70;          // the opening is 40 s; this is the ceiling, not the target
    const string OUTDIR = "Shots/cut";

    static double t0;
    static IEnumerator seq;

    static CutsceneCapture()
    {
        // entering play mode reloads the script domain and empties every static here; the session flag
        // is what survives, so the tick is re-armed from it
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
            Directory.CreateDirectory(OUTDIR);
            Directory.CreateDirectory("Builds");
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            // THE OPENING BELONGS TO THE CHAPTER'S MAP. The build opens on whatever map it was last
            // left on, and a chapter only plays its opening when its own map is built (Level.Build ->
            // Campaign.ChapterForMap -> CinemaHooks.PlayChapterOnce). Starting anywhere else films a
            // match with no opening in it, which is exactly what the first run did.
            int map = Campaign.MapOf(0);
            Level.Index = map;
            Debug.Log("CUTCAP: chapter 1 is on map " + map + " (" + Level.Name + ")");

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var go = new GameObject("Game");
            go.AddComponent<FpsGame>();
            SessionState.SetBool(ACTIVE, true);
            seq = Sequence();
            t0 = EditorApplication.timeSinceStartup;
            EditorApplication.update += Tick;
            Debug.Log("CUTCAP: entering play mode");
            EditorApplication.EnterPlaymode();
        }
        catch (Exception e)
        {
            Debug.LogWarning("CUTCAP: failed " + One(e));
            Finish(1);
        }
    }

    static void Tick()
    {
        try
        {
            if (EditorApplication.timeSinceStartup - t0 > 2400.0) { Debug.LogWarning("CUTCAP: timed out"); Finish(1); return; }
            if (seq == null) return;
            if (!seq.MoveNext()) { seq = null; Finish(0); }
        }
        catch (Exception e)
        {
            Debug.LogWarning("CUTCAP: failed " + One(e));
            Finish(1);
        }
    }

    static void Finish(int code)
    {
        SessionState.SetBool(ACTIVE, false);
        try { EditorApplication.update -= Tick; } catch { }
        Debug.Log("CUTCAP: exiting " + code);
        try { EditorApplication.Exit(code); } catch { }
    }

    static string One(Exception e)
    {
        string st = e.StackTrace ?? "";
        int nl = st.IndexOf('\n');
        if (nl > 0) st = st.Substring(0, nl);
        return e.GetType().Name + ": " + e.Message + " @ " + st.Trim();
    }


    // Does the camera see anything but black? A capture that starts before the match has drawn has to
    // know, and a pixel is the only honest answer: the first run wrote 72 frames of 0.00,0.00,0.00.
    static bool CameraSeesSomething(Camera cam)
    {
        var rt = new RenderTexture(16, 16, 24, RenderTextureFormat.ARGB32);
        var tex = new Texture2D(16, 16, TextureFormat.RGB24, false);
        try
        {
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, 16, 16), 0, 0);
            tex.Apply();
            cam.targetTexture = null;
            RenderTexture.active = null;
            for (int x = 0; x < 16; x += 4)
                for (int y = 0; y < 16; y += 4)
                {
                    Color c = tex.GetPixel(x, y);
                    if (c.r + c.g + c.b > 0.03f) return true;
                }
            return false;
        }
        catch { return false; }
        finally
        {
            UnityEngine.Object.DestroyImmediate(tex);
            rt.Release();
        }
    }

    static IEnumerator Sequence()
    {
        int n = 0;
        double playFrom = EditorApplication.timeSinceStartup;
        while (!Application.isPlaying)
        {
            n++;
            if (EditorApplication.timeSinceStartup - playFrom > 180.0) { Debug.LogWarning("CUTCAP: play mode never started"); yield break; }
            yield return null;
        }
        Debug.Log("CUTCAP: play mode is running");

        // A COUNT OF EDITOR TICKS IS NOT A COUNT OF FRAMES: under software GL the editor can tick
        // thousands of times between two rendered frames, so a frame budget expires while the game is
        // still booting. This waits on the clock instead.
        n = 0;
        double bootFrom = EditorApplication.timeSinceStartup;
        while (!FpsGame.Ready)
        {
            n++;
            if (EditorApplication.timeSinceStartup - bootFrom > 480.0)
            {
                Debug.LogWarning("CUTCAP: the game never finished booting after 8 min, frames=" + Time.frameCount);
                yield break;
            }
            yield return null;
        }
        // a domain reload empties the field above; the game object itself is still in the scene
        FpsGame game = UnityEngine.Object.FindFirstObjectByType<FpsGame>();
        if (game == null) { Debug.LogWarning("CUTCAP: no game in the scene"); yield break; }
        Debug.Log("CUTCAP: ready after " + n + " frames");

        var cam = game.CapCam != null ? game.CapCam.GetComponent<Camera>() : null;
        if (cam == null) { Debug.LogWarning("CUTCAP: no capture camera"); yield break; }

        // the opening is once per device. A capture wants to see it, so the flags of the cutscenes we
        // film go, and nothing else does.

        // the clock is fixed from here on: every frame is 1/30 s of game time, so the cutscene runs at
        // the speed it is authored at and not at the speed the CI machine happens to render
        int savedFramerate = Time.captureFramerate;
        Time.captureFramerate = FPS;

        // THE FRONT END OWNS THE STATE UNTIL ITS LAUNCH VIDEO IS DONE. Starting the match before that
        // is what every failed take had in common: the match was built, and then the video ended and
        // put the game back on the Title screen, so the film was taken over a title screen with a body
        // that never moved. Wait for the front end to settle first, then start the match.
        {
            double frontFrom = EditorApplication.timeSinceStartup;
            while (EditorApplication.timeSinceStartup - frontFrom < 240.0)
            {
                string st = game.CapStateName;
                if (st == "Title" || st == "Menu") break;
                yield return null;
            }
            Debug.Log("CUTCAP: front end settled on " + game.CapStateName + " after "
                + (EditorApplication.timeSinceStartup - frontFrom).ToString("F1") + " s");
        }

        // THE SEEN FLAG GOES BEFORE THE MATCH STARTS, NOT AFTER. A first start that the front end then
        // stomped still wrote the flag, and the second start then refused to play the opening at all:
        // "no cutscene started within 40 s" with the game finally in Playing.
        foreach (string id in new[] { "chapter_01", "frame_anchor", "walk_ch1_entry" })
        {
            CutsceneData d = CutscenePlayer.Load(id);
            if (d != null && !string.IsNullOrEmpty(d.seenKey)) PlayerPrefs.DeleteKey(d.seenKey);
        }
        PlayerPrefs.Save();

        game.CapPlay();
        Debug.Log("CUTCAP: match started, waiting for the opening");

        // THE MATCH IS NOT PLAYING YET, IT IS ON THE INTRO. The probe caught the state as IntroVideo,
        // and a game that is not in Playing never runs the movement block: the body stays at its spawn
        // and the world behind the intro is not lit. The intro is the front end's own screen, not part
        // of the story, so the capture ends it the way the capture API already allows and waits for the
        // match itself to be playing.
        {
            // PLAYING HAS TO HOLD. The front end starts its launch video on its own clock, and ending
            // it once was not enough: the state read Playing for two frames and then went back to
            // IntroVideo, which is why the body never moved in the run before this one. So this waits
            // for Playing to survive a stretch of frames, and ends the intro again if it comes back.
            int guard = 0, held = 0;
            while (guard < 1200)
            {
                guard++;
                string st = game.CapStateName;
                if (st == "Playing") { held++; if (held >= 90) break; }
                else
                {
                    held = 0;
                    if (st == "IntroVideo" || st == "Intro")
                    {
                        Debug.Log("CUTCAP: ending the intro (state " + st + ") so the match can start");
                        try { game.CapEndIntro(); } catch (System.Exception e) { Debug.LogWarning("CUTCAP: end intro failed " + e.Message); }
                    }
                }
                yield return null;
            }
            Debug.Log("CUTCAP: game state is " + game.CapStateName + " and held Playing for " + held + " frames after " + guard);
        }

        // a chapter opening may be a walk sequence (WalkDirector) or a camera cutscene (CutscenePlayer);
        // the opening the story actually plays is whichever of the two took the data
        // THE OPENING IS STARTED HERE, NOT WAITED FOR. The level is built once, at the first match
        // start, and the front end stomps that one; the second start reuses the built level, so
        // Level.Build never runs again and the chapter's opening is never fired by the map. Every take
        // so far waited 40 s for something that had already had its one chance. So: if nothing is
        // playing, start the chapter's own opening directly, from its own data.
        if (!CutscenePlayer.IsPlaying && !WalkDirector.IsPlaying)
        {
            CutsceneData opening = CutscenePlayer.Load("chapter_01");
            if (opening == null) { Debug.LogWarning("CUTCAP: no chapter_01 data"); Time.captureFramerate = savedFramerate; yield break; }
            if (opening.walkMode)
            {
                bool started = WalkDirector.Play("chapter_01");
                Debug.Log("CUTCAP: started the opening as a walk directly: " + started);
                if (!started) { Time.captureFramerate = savedFramerate; yield break; }
            }
            else
            {
                bool started = CutscenePlayer.Play("chapter_01");
                Debug.Log("CUTCAP: started the opening as a cutscene directly: " + started);
                if (!started) { Time.captureFramerate = savedFramerate; yield break; }
            }
            for (int f = 0; f < 3; f++) yield return null;
        }
        if (!CutscenePlayer.IsPlaying && !WalkDirector.IsPlaying)
        {
            Debug.LogWarning("CUTCAP: the opening did not start");
            Time.captureFramerate = savedFramerate;
            yield break;
        }

        // THE OPENING STARTS INSIDE THE LEVEL BUILD, before the match has drawn a single frame: the map
        // is still being put together when Level.Build fires the chapter's opening. Filming from there
        // gave 72 black frames at a body that had not been placed yet. So the first play is a warm-up:
        // wait until the camera actually sees the world, then play the same opening again from the top,
        // with a scene that is ready, and film that.
        int warm = 0;
        while (warm < FPS * 20 && !CameraSeesSomething(cam))
        {
            warm++;
            yield return null;
        }
        Debug.Log("CUTCAP: scene is drawing after " + warm + " frames");

        if (WalkDirector.IsPlaying) WalkDirector.Skip();
        if (CutscenePlayer.IsPlaying) CutscenePlayer.Skip();
        foreach (string id in new[] { "chapter_01", "frame_anchor", "walk_ch1_entry" })
        {
            CutsceneData d = CutscenePlayer.Load(id);
            if (d != null && !string.IsNullOrEmpty(d.seenKey)) PlayerPrefs.DeleteKey(d.seenKey);
        }
        PlayerPrefs.Save();
        for (int f = 0; f < 6; f++) yield return null;

        if (!WalkDirector.Play("chapter_01"))
        {
            Debug.LogWarning("CUTCAP: could not restart the opening after the warm-up");
            Time.captureFramerate = savedFramerate;
            yield break;
        }
        Debug.Log("CUTCAP: opening restarted for the film");

        // WHY IS HE NOT MOVING? The walk asks for 1.50 m/s and the body does not leave its spawn. A body
        // inside a collider answers both that and the black picture: he cannot move and the camera is
        // looking at the inside of a wall. This asks the physics the same question the movement does.
        {
            Vector3 p0 = game.CapPlayerPos;
            // the body's own CharacterController is a collider, so a plain CheckSphere at the body
            // always says "inside". Ask what else is there, and ignore the player.
            Collider[] around = Physics.OverlapSphere(p0 + Vector3.up * 0.9f, 0.35f);
            int others = 0;
            string first = "";
            for (int i = 0; i < around.Length; i++)
            {
                if (around[i] == null) continue;
                if (around[i].transform == game.transform) continue;
                others++;
                if (first.Length == 0) first = around[i].name;
            }
            bool inside = others > 0;
            RaycastHit hit;
            bool ahead = Physics.Raycast(p0 + Vector3.up * 1.6f, cam.transform.forward, out hit, 3f);
            Debug.Log("CUTCAP: spawn " + p0.ToString("F2") + " state " + game.CapStateName + " other colliders " + others + " (" + first + ") inside collider " + inside
                + " | map start " + Level.PlayerStart.ToString("F2")
                + " | wall ahead " + (ahead ? (hit.distance.ToString("F2") + " m, " + hit.collider.name) : "none within 3 m")
                + " | cam at " + cam.transform.position.ToString("F2") + " facing " + cam.transform.forward.ToString("F2"));
        }
        Debug.Log("CUTCAP: playing as " + (WalkDirector.IsPlaying ? "a walk sequence" : "a camera cutscene")
            + ", first shot " + (CutscenePlayer.CurrentShot != null ? CutscenePlayer.CurrentShot.id : "(walk)"));

        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        int written = 0, total = FPS * MAXSECONDS;
        string lastShot = "";
        Vector3 lastPos = game.CapPlayerPos;
        int stalled = 0;
        while ((CutscenePlayer.IsPlaying || WalkDirector.IsPlaying) && written < total)
        {
            yield return null;
            try
            {
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                tex.Apply();
                cam.targetTexture = null;
                RenderTexture.active = null;
                File.WriteAllBytes(OUTDIR + "/f" + written.ToString("D5") + ".png", tex.EncodeToPNG());
                string shot = CutscenePlayer.CurrentShot != null ? CutscenePlayer.CurrentShot.id : "?";
                if (shot != lastShot)
                {
                    Debug.Log("CUTCAP: shot " + shot + " at frame " + written + " (" + (written / (float)FPS).ToString("F2") + " s)");
                    lastShot = shot;
                }
                // the body, once a second: a walk that stops moving is walking into something, and the
                // log has to say so rather than leaving it to be spotted in the film
                if (written % FPS == 0)
                {
                    Vector3 p = game.CapPlayerPos;
                    if (Vector3.Distance(p, lastPos) < 0.05f)
                    {
                        stalled++;
                        Debug.LogWarning("CUTCAP: no movement at frame " + written + " (" + (written / (float)FPS).ToString("F1")
                            + " s), position " + p.ToString("F1") + " for " + stalled + " s");
                    }
                    else stalled = 0;
                    lastPos = p;
                    Debug.Log("CUTCAP: frame " + written + " state " + game.CapStateName + " position " + p.ToString("F1") + " stalled " + stalled
                        + " s, walk pace " + WalkDirector.SpeedTarget.ToString("F2")
                        + " m/s, control return " + WalkDirector.ControlReturn.ToString("F2")
                        + ", walk running " + WalkDirector.IsPlaying);
                }
                // ONCE IN A WHILE, THE SAME FRAME THE STILLS PASS WAY: a fresh RenderTexture, one
                // Render() call, read straight back. If that one is lit and the reused one is not, the
                // fault is the target texture and not the scene. If both are dark, it is the look.
                if (written == 30 || written == 600)
                {
                    var fresh = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
                    var ftex = new Texture2D(W, H, TextureFormat.RGB24, false);
                    cam.targetTexture = fresh;
                    cam.Render();
                    RenderTexture.active = fresh;
                    ftex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                    ftex.Apply();
                    cam.targetTexture = null;
                    RenderTexture.active = null;
                    Color fc = ftex.GetPixel(W / 2, H / 2);
                    Color fe = ftex.GetPixel(W / 2, H / 3);
                    float max = 0f;
                    for (int x = 0; x < W; x += 64)
                        for (int y = 0; y < H; y += 64)
                        {
                            Color p2 = ftex.GetPixel(x, y);
                            max = Mathf.Max(max, p2.r + p2.g + p2.b);
                        }
                    Debug.Log("CUTCAP: fresh-RT frame " + written + " centre " + fc.r.ToString("F2") + "," + fc.g.ToString("F2")
                        + "," + fc.b.ToString("F2") + " lower " + fe.r.ToString("F2") + "," + fe.g.ToString("F2") + "," + fe.b.ToString("F2")
                        + " brightest sample " + max.ToString("F2")
                        + " ambient " + RenderSettings.ambientLight.r.ToString("F2") + "," + RenderSettings.ambientLight.g.ToString("F2")
                        + "," + RenderSettings.ambientLight.b.ToString("F2")
                        + " ambientMode " + RenderSettings.ambientMode
                        + " fog " + RenderSettings.fog + " density " + RenderSettings.fogDensity.ToString("F3")
                        + " camHDR " + cam.allowHDR + " post " + (cam.GetComponent("PostFX") != null));
                    UnityEngine.Object.DestroyImmediate(ftex);
                    fresh.Release();
                }
                if (written % 300 == 0)
                {
                    var lights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
                    int on = 0; float sum = 0f; string nearest = "-"; float nd = 1e9f;
                    for (int i = 0; i < lights.Length; i++)
                    {
                        if (lights[i] == null || !lights[i].enabled) continue;
                        on++; sum += lights[i].intensity;
                        float d = Vector3.Distance(lights[i].transform.position, cam.transform.position);
                        if (d < nd) { nd = d; nearest = lights[i].name + " " + lights[i].intensity.ToString("F2") + " at " + d.ToString("F1") + " m (" + lights[i].type + ")"; }
                    }
                    Debug.Log("CUTCAP: lights total " + lights.Length + " enabled " + on + " intensity sum " + sum.ToString("F1")
                        + " nearest " + nearest + " renderMode " + RenderSettings.ambientMode);
                }
                if (written % 30 == 0)
                {
                    Color c = tex.GetPixel(W / 2, H / 2);
                    Color e = tex.GetPixel(W / 2, H / 4);
                    Debug.Log("CUTCAP: frame " + written + " centre " + c.r.ToString("F2") + "," + c.g.ToString("F2")
                        + "," + c.b.ToString("F2") + " lower " + e.r.ToString("F2") + "," + e.g.ToString("F2") + "," + e.b.ToString("F2"));
                }
                written++;
            }
            catch (Exception e)
            {
                Debug.LogWarning("CUTCAP: frame failed " + e.Message);
            }
        }

        Time.captureFramerate = savedFramerate;
        UnityEngine.Object.DestroyImmediate(tex);
        rt.Release();
        Debug.Log("CUTCAP: wrote " + written + " frames, " + (written / (float)FPS).ToString("F1") + " s of picture");
    }
}
