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
    // THE OPENING IS 40.3 s OF PICTURE AND THE WALK IS WHAT ENDS IT. The walk restarts when it
    // finishes (the log shows it starting again after "[WALK] finished chapter_01"), so the film is
    // cut at the length of the sound rather than left to run into a second pass.
    const int FILMFRAMES = 1209;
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
            // THE BUILD PINS THE LUT'S IMPORT AND A CAPTURE HAS TO AS WELL. Assets/Editor/GradeImport.cs is
            // run by the build scripts before anything renders: sRGB off, uncompressed, no mips, clamp,
            // bilinear, no alpha, max 1024. The grade's low-definition-range path samples that 1024x32
            // table directly, so Unity's default import of it is a different table - and a table decoded
            // or compressed wrongly is a whole grading pass that comes out black while every other effect
            // in the volume measures normal. Called here, before play mode, so the film is drawn through
            // the same table a phone would get.
            try { GradeImport.Run(); Debug.Log("CUTCAP: the grade's LUT import is pinned as a build pins it"); }
            catch (Exception e) { Debug.LogWarning("CUTCAP: GradeImport failed " + One(e)); }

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
        routeIdx = 0;
        // THE CAMERA MUST NOT DRAW THE MAN IT IS INSIDE. The game cuts the head off the player's mesh so
        // that its own camera can be where a head is; on this branch that cut leaves a renderer whose
        // bounds sit 0.11 m from the lens with its node at ankle height, and the whole frame comes back
        // black. A first-person camera does not draw the player's body, so the capture takes the body's
        // own layer out of the camera's mask - the layer the game itself puts it on, PlayerBody.BodyLayer.
        {
            int before = cam.cullingMask;
            cam.cullingMask &= ~(1 << PlayerBody.BodyLayer);
            Debug.Log("CUTCAP: the camera no longer draws the player's body: layer " + PlayerBody.BodyLayer
                + " mask " + before + " -> " + cam.cullingMask);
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
        while ((CutscenePlayer.IsPlaying || WalkDirector.IsPlaying) && written < total && written < FILMFRAMES)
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
                // WHY IS THE FRAME DARK? The light rig and the picture are asked the same question on
                // the same frame, so the answers cannot differ by the weather.
                if (written == 30 || written == 600)
                {
                    DarkProbe(cam, written);
                    if (written == 600) { EffectProbe(cam); GradeProbe(cam); }
                }
                if (written == 30) { CacheNearRenderers(cam); CacheBody(cam); }
                if (WalkDirector.IsPlaying) SteerRoute(game, written);
                if (written % 30 == 0)
                {
                    LogLens(cam, written);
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


    static string F(Color c) { return c.r.ToString("F2") + "," + c.g.ToString("F2") + "," + c.b.ToString("F2"); }

    // mean and peak of one 128x128 render of this camera, so two settings can be compared by number
    static float[] Shot(Camera cam, int n)
    {
        var rt = new RenderTexture(n, n, 24, RenderTextureFormat.ARGB32);
        var tex = new Texture2D(n, n, TextureFormat.RGB24, false);
        try
        {
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, n, n), 0, 0);
            tex.Apply();
            cam.targetTexture = null;
            RenderTexture.active = null;
            float sum = 0f, max = 0f;
            int count = 0;
            for (int x = 0; x < n; x += 4)
                for (int y = 0; y < n; y += 4)
                {
                    Color c = tex.GetPixel(x, y);
                    float v = (c.r + c.g + c.b) / 3f;
                    sum += v; count++;
                    if (v > max) max = v;
                }
            return new float[] { sum / Mathf.Max(1, count), max };
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(tex);
            rt.Release();
        }
    }

    // The whole question in one place: what the rig says, what the street's own lamps are, and three
    // renders of the same frame - as the game draws it, with the post stack off, and with the rig
    // turned up. Bright with the rig up means the geometry is fine and the light is the fault.
    static void DarkProbe(Camera cam, int frame)
    {
        try
        {
            var sunGo = GameObject.Find("Sun");
            if (sunGo == null) sunGo = GameObject.Find("Moon");
            Light sun = sunGo != null ? sunGo.GetComponent<Light>() : null;
            Debug.Log("CUTCAP: probe " + frame + " | sun " + (sun != null
                    ? (sunGo.name + " on " + sun.enabled + " " + sun.type + " int " + sun.intensity.ToString("F2")
                       + " col " + F(sun.color) + " rot " + sun.transform.eulerAngles.ToString("F0") + " shadows " + sun.shadows)
                    : "NONE")
                + " | ambient " + RenderSettings.ambientMode + " sky " + F(RenderSettings.ambientSkyColor)
                + " eq " + F(RenderSettings.ambientEquatorColor) + " gnd " + F(RenderSettings.ambientGroundColor)
                + " int " + RenderSettings.ambientIntensity.ToString("F2")
                + " | fog " + RenderSettings.fog + " " + RenderSettings.fogMode + " " + F(RenderSettings.fogColor)
                + " " + RenderSettings.fogStartDistance.ToString("F0") + "-" + RenderSettings.fogEndDistance.ToString("F0")
                + " | cam clear " + cam.clearFlags + " bg " + F(cam.backgroundColor)
                + " far " + cam.farClipPlane.ToString("F0") + " hdr " + cam.allowHDR + " mask " + cam.cullingMask
                + " | quality " + QualitySettings.names[QualitySettings.GetQualityLevel()]
                + " pixelLights " + QualitySettings.pixelLightCount + " shadows " + QualitySettings.shadows
                + " shadowDist " + QualitySettings.shadowDistance.ToString("F0")
                + " | timeOfDay " + FpsGame.TimeOfDay.ToString("F2") + " float " + FpsGame.TimeFloat
                + " | nightfx " + NightFX.Active + "/" + NightFX.Tier + " effective " + NightFX.EffectiveOn);
            var post = cam.GetComponent<PostFX>();
            Debug.Log("CUTCAP: probe " + frame + " postfx " + (post != null
                ? ("on " + post.enabled + " grade " + post.grade + " bloom " + post.bloom
                   + " exposure " + post.exposure.ToString("F2") + " brightness " + post.brightness.ToString("F2")
                   + " contrast " + post.contrast.ToString("F2") + " tint " + post.tint.ToString("F2")
                   + " vignette " + post.vignette.ToString("F2"))
                : "NONE"));

            // the lamps that should be lighting the street: the five nearest, by distance
            var lights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
            int on = 0;
            float sumI = 0f;
            float[] d5 = new float[5];
            string[] n5 = new string[5];
            for (int i = 0; i < 5; i++) { d5[i] = 1e9f; n5[i] = "-"; }
            for (int i = 0; i < lights.Length; i++)
            {
                var l = lights[i];
                if (l == null || !l.enabled) continue;
                on++; sumI += l.intensity;
                float d = Vector3.Distance(l.transform.position, cam.transform.position);
                for (int k = 0; k < 5; k++)
                    if (d < d5[k])
                    {
                        for (int m = 4; m > k; m--) { d5[m] = d5[m - 1]; n5[m] = n5[m - 1]; }
                        d5[k] = d; n5[k] = l.name + " " + l.type + " int " + l.intensity.ToString("F2") + " range " + l.range.ToString("F0");
                        break;
                    }
            }
            string near = "";
            for (int k = 0; k < 5; k++) if (d5[k] < 1e8f) near += " | " + n5[k] + " @ " + d5[k].ToString("F1") + " m";
            Debug.Log("CUTCAP: probe " + frame + " lights total " + lights.Length + " enabled " + on + " intensity sum " + sumI.ToString("F1") + near);

            // what the camera is actually pointing at
            RaycastHit fh;
            bool hitF = Physics.Raycast(cam.transform.position, cam.transform.forward, out fh, 400f, ~0, QueryTriggerInteraction.Ignore);
            Debug.Log("CUTCAP: probe " + frame + " forward hit " + (hitF ? (fh.distance.ToString("F1") + " m " + fh.collider.name) : "nothing within 400 m")
                + " at " + cam.transform.position.ToString("F1") + " facing " + cam.transform.forward.ToString("F2"));

            float[] a = Shot(cam, 128);
            var beh = cam.GetComponent("PostProcessLayer") as Behaviour;
            bool layerWas = beh != null && beh.enabled;
            if (beh != null) beh.enabled = false;
            if (post != null) post.enabled = false;
            float[] b = Shot(cam, 128);
            // and with the rig turned up, to see whether the street answers a light at all
            float sunWas = sun != null ? sun.intensity : 0f;
            Color sk = RenderSettings.ambientSkyColor, eq = RenderSettings.ambientEquatorColor, gd = RenderSettings.ambientGroundColor;
            if (sun != null) sun.intensity = 3f;
            RenderSettings.ambientSkyColor = new Color(0.7f, 0.7f, 0.7f);
            RenderSettings.ambientEquatorColor = new Color(0.7f, 0.7f, 0.7f);
            RenderSettings.ambientGroundColor = new Color(0.7f, 0.7f, 0.7f);
            float[] c = Shot(cam, 128);
            if (sun != null) sun.intensity = sunWas;
            RenderSettings.ambientSkyColor = sk;
            RenderSettings.ambientEquatorColor = eq;
            RenderSettings.ambientGroundColor = gd;
            if (post != null) post.enabled = true;
            if (beh != null) beh.enabled = layerWas;
            Debug.Log("CUTCAP: probe " + frame + " picture as-is mean " + a[0].ToString("F3") + " max " + a[1].ToString("F3")
                + " | post off mean " + b[0].ToString("F3") + " max " + b[1].ToString("F3")
                + " | rig up mean " + c[0].ToString("F3") + " max " + c[1].ToString("F3"));
        }
        catch (Exception e)
        {
            Debug.LogWarning("CUTCAP: probe failed " + One(e));
        }
    }

    static object Member(object o, string name)
    {
        if (o == null) return null;
        var t = o.GetType();
        var p = t.GetProperty(name);
        if (p != null) return p.GetValue(o, null);
        var f = t.GetField(name);
        return f != null ? f.GetValue(o) : null;
    }

    static void SetActive(object settings, bool on)
    {
        if (settings == null) return;
        var f = settings.GetType().GetField("active");
        if (f != null) f.SetValue(settings, on);
    }

    // WHICH EFFECT EATS THE PICTURE. The volume and its effects are the package's own types, which this
    // editor assembly need not reference, so they are walked by name and by reflection: every effect in
    // every volume is switched off, the frame is measured, then one effect at a time is switched back on.
    // The number that moves is the one that is turning a visible street into black.
    static void EffectProbe(Camera cam)
    {
        try
        {
            var all = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None);
            var vols = new System.Collections.Generic.List<MonoBehaviour>();
            for (int i = 0; i < all.Length; i++)
                if (all[i] != null && all[i].GetType().Name == "PostProcessVolume") vols.Add(all[i]);
            if (vols.Count == 0) { Debug.Log("CUTCAP: effect probe: no PostProcessVolume found"); return; }

            var sets = new System.Collections.Generic.List<object>();
            var names = new System.Collections.Generic.List<string>();
            for (int v = 0; v < vols.Count; v++)
            {
                var prof = Member(vols[v], "sharedProfile");
                var list = Member(prof, "settings") as System.Collections.IEnumerable;
                if (list == null) continue;
                foreach (var st in list)
                {
                    if (st == null) continue;
                    sets.Add(st);
                    names.Add(vols[v].name + "/" + st.GetType().Name);
                }
            }
            Debug.Log("CUTCAP: effect probe: " + vols.Count + " volume(s), " + sets.Count + " effect(s): " + string.Join(", ", names.ToArray()));

            float[] baseShot = Shot(cam, 128);
            var post = cam.GetComponent<PostFX>();
            bool postWas = post != null && post.enabled;
            if (post != null) post.enabled = false;

            for (int i = 0; i < sets.Count; i++) SetActive(sets[i], false);
            float[] none = Shot(cam, 128);

            string report = "CUTCAP: effect probe | volume effects off mean " + none[0].ToString("F3") + " max " + none[1].ToString("F3")
                + " | as the game draws it mean " + baseShot[0].ToString("F3") + " max " + baseShot[1].ToString("F3");
            for (int i = 0; i < sets.Count; i++)
            {
                SetActive(sets[i], true);
                float[] one = Shot(cam, 128);
                report += " | " + names[i] + " alone mean " + one[0].ToString("F3") + " max " + one[1].ToString("F3");
                SetActive(sets[i], false);
            }
            for (int i = 0; i < sets.Count; i++) SetActive(sets[i], true);
            if (post != null) post.enabled = postWas;
            Debug.Log(report);
        }
        catch (Exception e)
        {
            Debug.LogWarning("CUTCAP: effect probe failed " + One(e));
        }
    }

    // WHAT PART OF THE GRADING PASS IS ZERO. The effect probe showed ColorGrading alone turning a 0.051
    // frame into 0.000 while every other effect is innocent, so this asks the grading pass two questions
    // on the same frame: with the LUT's contribution at zero (the pass's own curve and wheels only), and
    // with it at the value the grade set. Lit at zero and black at the set value means the table is the
    // fault; black at both means the pass itself is.
    static void GradeProbe(Camera cam)
    {
        try
        {
            var all = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None);
            object cg = null;
            string where = "-";
            for (int i = 0; i < all.Length && cg == null; i++)
            {
                if (all[i] == null || all[i].GetType().Name != "PostProcessVolume") continue;
                var prof = Member(all[i], "sharedProfile");
                var list = Member(prof, "settings") as System.Collections.IEnumerable;
                if (list == null) continue;
                foreach (var st in list)
                {
                    if (st == null || st.GetType().Name != "ColorGrading") continue;
                    cg = st; where = all[i].name;
                    break;
                }
            }
            if (cg == null) { Debug.Log("CUTCAP: grade probe: no ColorGrading in any volume"); return; }
            var contrib = Member(cg, "ldrLutContribution");
            var mode = Member(cg, "gradingMode");
            float was = 0.85f;
            bool hasWas = false;
            if (contrib != null)
            {
                object v = Member(contrib, "value");
                if (v is float) { was = (float)v; hasWas = true; }
            }
            Debug.Log("CUTCAP: grade probe: ColorGrading on '" + where + "' contribution " + was.ToString("F2")
                + " mode " + (mode != null ? ("" + Member(mode, "value")) : "?"));

            var post = cam.GetComponent<PostFX>();
            bool postWas = post != null && post.enabled;
            if (post != null) post.enabled = false;
            float[] on = Shot(cam, 128);
            bool ok = contrib != null && SetMember(contrib, "value", 0f);
            float[] off = ok ? Shot(cam, 128) : on;
            if (ok) SetMember(contrib, "value", was);
            if (post != null) post.enabled = postWas;
            Debug.Log("CUTCAP: grade probe | lut contribution as set (" + (hasWas ? was.ToString("F2") : "?") + ") mean "
                + on[0].ToString("F3") + " max " + on[1].ToString("F3")
                + " | contribution 0 mean " + off[0].ToString("F3") + " max " + off[1].ToString("F3")
                + (ok ? "" : " (could not set the contribution)"));
        }
        catch (Exception e)
        {
            Debug.LogWarning("CUTCAP: grade probe failed " + One(e));
        }
    }

    static bool SetMember(object o, string name, float v)
    {
        if (o == null) return false;
        var f = o.GetType().GetField(name);
        if (f == null) return false;
        f.SetValue(o, v);
        return true;
    }

    static Renderer[] nearOnes;

    // THE WORLD IS THERE IN THE FIRST FRAME AND GONE BY TWO AND A HALF SECONDS. That is a different
    // fault from a dark route: something comes between the lens and the street. This remembers the
    // renderers that are within a few metres of the camera at the first second - the hands, the weapon,
    // the player's own body - and then every second prints how far each one is, so the frame the picture
    // dies has a name against it.
    static void CacheNearRenderers(Camera cam)
    {
        try
        {
            var all = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None);
            var best = new System.Collections.Generic.List<Renderer>();
            var dist = new System.Collections.Generic.List<float>();
            for (int i = 0; i < all.Length; i++)
            {
                var r = all[i];
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                float d = Vector3.Distance(r.bounds.center, cam.transform.position);
                if (d > 4f) continue;
                best.Add(r); dist.Add(d);
            }
            // keep the twelve nearest, by simple insertion
            for (int i = 0; i < best.Count; i++)
                for (int j = i + 1; j < best.Count; j++)
                    if (dist[j] < dist[i]) { var tr = best[i]; best[i] = best[j]; best[j] = tr; var td = dist[i]; dist[i] = dist[j]; dist[j] = td; }
            int n = Mathf.Min(12, best.Count);
            nearOnes = new Renderer[n];
            string names = "";
            for (int i = 0; i < n; i++) { nearOnes[i] = best[i]; names += (i > 0 ? ", " : "") + best[i].name + " " + dist[i].ToString("F2"); }
            Debug.Log("CUTCAP: lens: " + n + " renderer(s) within 4 m of the camera at frame 30: " + names);
        }
        catch (Exception e) { Debug.LogWarning("CUTCAP: lens cache failed " + One(e)); }
    }

    static void LogLens(Camera cam, int frame)
    {
        try
        {
            RaycastHit h;
            bool hit = Physics.Raycast(cam.transform.position, cam.transform.forward, out h, 6f, ~0, QueryTriggerInteraction.Ignore);
            string near = "-";
            float nd = 1e9f;
            string nearName = "-";
            if (nearOnes != null)
                for (int i = 0; i < nearOnes.Length; i++)
                {
                    var r = nearOnes[i];
                    if (r == null) continue;
                    float d = Vector3.Distance(r.bounds.center, cam.transform.position);
                    if (d < nd) { nd = d; nearName = r.name; }
                }
            if (nearOnes != null && nd < 1e8f) near = nearName + " " + nd.ToString("F2") + " m";
            Debug.Log("CUTCAP: lens " + frame + " cam " + cam.transform.position.ToString("F2")
                + " fwd " + cam.transform.forward.ToString("F2")
                + " | 6 m ray " + (hit ? (h.distance.ToString("F2") + " m " + h.collider.name) : "nothing")
                + " | nearest of the near set " + near
                + " | body " + (bodyRoot != null ? ("scale " + bodyRoot.lossyScale.ToString("F2") + " y " + bodyRoot.position.y.ToString("F2")) : "-")
                + " head " + (headBone != null ? headBone.position.y.ToString("F2") : "-")
                + " chest " + (chestBone != null ? chestBone.position.y.ToString("F2") : "-")
                + " camY " + cam.transform.position.y.ToString("F2"));
        }
        catch (Exception e) { Debug.LogWarning("CUTCAP: lens log failed " + One(e)); }
    }

    static int routeIdx;

    // THE MAP HAS A ROUTE AND THE FILM WAS NOT WALKING IT. Ostervik is a station, not a street: the
    // pavilion at z = 88, the stairs down at z = 47, the ticket hall, the platform, the service level.
    // StoryMaps.CaptureRoute() is that path, written by the map itself, and a body walking
    // straight down -Z from the spawn hits the stairwell and stops there - which is the seven second
    // stall and the teleport to x = -47 the last take shows. So the capture steers: each frame the body
    // is turned to face the next route point, the game walks him forward at the pace the sequence asks
    // for, and the camera keeps his eyes. FpsGame.CapLook is the game's own capture-only look setter.
    static void SteerRoute(FpsGame game, int frame)
    {
        try
        {
            var route = StoryMaps.CaptureRoute();
            if (route == null || route.Count == 0) return;
            Vector3 p = game.CapPlayerPos;
            while (routeIdx < route.Count - 1)
            {
                Vector3 a = route[routeIdx];
                float flat = Mathf.Sqrt((a.x - p.x) * (a.x - p.x) + (a.z - p.z) * (a.z - p.z));
                if (flat > 2.5f) break;
                routeIdx++;
            }
            Vector3 t = route[Mathf.Min(routeIdx, route.Count - 1)];
            float dx = t.x - p.x, dz = t.z - p.z;
            if (Mathf.Abs(dx) + Mathf.Abs(dz) > 0.05f)
                game.CapLook(Mathf.Atan2(dx, dz) * Mathf.Rad2Deg, 0f);
            if (frame % 60 == 0)
                Debug.Log("CUTCAP: route " + routeIdx + " of " + route.Count + " target " + t.ToString("F1")
                    + " body " + p.ToString("F1") + " yaw " + game.CapYaw.ToString("F0"));
        }
        catch (Exception e) { Debug.LogWarning("CUTCAP: steer failed " + One(e)); }
    }

    static Transform bodyRoot, headBone, chestBone;

    // IS THE MAN THE RIGHT SIZE. The body's own log says its bounds are (3.24, 2.89, 0.83) m against a
    // man's 1.8, and a SkinnedMeshRenderer's bounds are computed from the bind pose, so that number is
    // evidence and not proof. This asks the transform itself: the world scale of the player root, and
    // the world height of the head and chest bones next to the camera's. A body at scale one has its
    // head at about 1.7 m and the camera at 1.62; a body at the wrong scale says so in both numbers.
    static void CacheBody(Camera cam)
    {
        try
        {
            Transform t = cam.transform;
            while (t.parent != null) t = t.parent;
            bodyRoot = t;
            var all = bodyRoot.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                var c = all[i];
                if (c == null) continue;
                string n = c.name.ToLowerInvariant();
                if (headBone == null && (n == "head" || n.EndsWith("_head") || n.EndsWith("head"))) headBone = c;
                if (chestBone == null && (n == "chest" || n == "upperchest" || n == "spine01" || n == "spine1")) chestBone = c;
            }
            Debug.Log("CUTCAP: body root '" + bodyRoot.name + "' world scale " + bodyRoot.lossyScale.ToString("F3")
                + " at " + bodyRoot.position.ToString("F2") + " camY " + cam.transform.position.y.ToString("F2")
                + " | head bone " + (headBone != null ? (headBone.name + " y " + headBone.position.y.ToString("F2")) : "none")
                + " | chest bone " + (chestBone != null ? (chestBone.name + " y " + chestBone.position.y.ToString("F2")) : "none")
                + " | bones under the player " + all.Length);
        }
        catch (Exception e) { Debug.LogWarning("CUTCAP: body cache failed " + One(e)); }
    }
}
