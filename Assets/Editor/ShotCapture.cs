using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Renders real screenshots from inside the game in a headless editor, then prints each frame as
// chunked base64 in the job log so it can be looked at without any public upload. This never runs in
// the player build: it is a second editor process, started by BuildScript.CaptureShots, with a
// virtual display and software OpenGL.
//
// Two things this has to survive, both learned the hard way:
//  - it is driven by EditorApplication.update, not by a loop. A blocking loop on the main thread
//    stops the editor from ticking, play mode never enters, and the game never boots.
//  - entering play mode reloads the script domain, which wipes every static field here. SessionState
//    survives that, so the sequence picks itself back up, and the game reference is looked up again
//    instead of trusted.
[InitializeOnLoad]
public static class ShotCapture
{
    const int W = 2400, H = 1080;
    const string ACTIVE = "SHOTS_ACTIVE";
    static FpsGame game;
    static IEnumerator seq;
    static double t0;

    static ShotCapture()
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
        // THE PLAY LOOP HAS TO KEEP TICKING WHEN THE WINDOW IS NOT THE FOCUSED ONE. The capture launch
        // runs without -batchmode so the loadout screen has a real backbuffer to read, and that means
        // the editor has a window. A window that loses focus pauses play mode unless this is on, and a
        // paused play loop never advances the frames the sequence is waiting for: the pass then sits
        // there until the job timeout, which is exactly what happened on the first two attempts.
        Application.runInBackground = true;
        // THE NUMBERS GO INTO THE ARTIFACT, NOT ONLY INTO THE CONSOLE. Builds/shots/arm_report.txt is
        // already in the upload list, so every SHOTS line is written there the moment it is logged and the
        // artifact carries the numbers the frame is judged by. walk.log came back 0 bytes on every run
        // tonight while the container was reading 23 SHOTS lines out of that same file, and a log nobody
        // can quote is not evidence.
        try
        {
            Directory.CreateDirectory("Builds/shots");
            string report = "Builds/shots/arm_report.txt";
            File.WriteAllText(report, "SHOTS report " + System.DateTime.UtcNow.ToString("u")
                                     + " isBatchMode=" + UnityEngine.Application.isBatchMode + "\n");
            Application.logMessageReceived += delegate(string cond, string stack, LogType type)
            {
                if (cond == null || !cond.StartsWith("SHOTS")) return;
                try { File.AppendAllText(report, cond + "\n"); } catch { }
            };
            Debug.Log("SHOTS: report file " + Path.GetFullPath(report));
        }
        catch (System.Exception e) { Debug.LogWarning("SHOTS: report file failed " + One(e)); }
        Debug.Log("SHOTS: runInBackground set, batchmode=" + UnityEngine.Application.isBatchMode);
        if (System.Environment.GetEnvironmentVariable("BLACKOUT_CITY") == "1") { CityRun(); return; }
        // THE LEAN IMPORT SETTINGS, WHEN THE PASS IS ASKED FOR THEM. They have to land before play mode, or
        // the scene is built from the full-size textures and the frame proves nothing about the lean build.
        // the map sheets have to be imported as a normal map and an sRGB texture before the scene builds
        try { AtlasImport.Run(); } catch (System.Exception e) { Debug.LogWarning("SHOTS: atlas import " + One(e)); }
        if (LeanPrep.Enabled)
        {
            try { LeanPrep.Run(); Debug.Log("SHOTS: lean import settings applied"); }
            catch (System.Exception e) { Debug.LogWarning("SHOTS: lean prep failed " + One(e)); }
        }
        ApplyMapEnv();
        try
        {
            Directory.CreateDirectory("Shots");
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var go = new GameObject("Game");
            game = go.AddComponent<FpsGame>();
            SessionState.SetBool(ACTIVE, true);
            bool probe = System.Environment.GetEnvironmentVariable("FPS_PROBE") == "1";
            bool trailer = System.Environment.GetEnvironmentVariable("BLACKOUT_TRAILER") == "1";
            bool walk = System.Environment.GetEnvironmentVariable("BLACKOUT_WALK") == "1";
            bool arms = System.Environment.GetEnvironmentVariable("BLACKOUT_ARMSWAP") == "1";
            bool envshot = !string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("BLACKOUT_ENVSHOT"));
            bool soundtest = System.Environment.GetEnvironmentVariable("BLACKOUT_SOUNDTEST") == "1";
            // THE SKETCHFAB PAIR HAS ITS OWN PASS. The envshot input is a free string, so the word skvm
            // runs the new arms and AKM instead of a camera frame, and nothing in the workflow has to change.
            bool skvm = System.Environment.GetEnvironmentVariable("BLACKOUT_ENVSHOT") == "skvm";
            // THE PAIR ON ITS OWN. One camera, one pair, nothing else in the scene, so the question the picture
            // answers is about BuildRig itself and not about the game around it.
            bool pair = System.Environment.GetEnvironmentVariable("BLACKOUT_ENVSHOT") == "pair";
            // THE FRONT END NEEDS A REAL WINDOW: those screens are IMGUI and batchmode has no backbuffer.
            // This pass therefore runs in its own workflow step, windowed, with its own short timeout, so a
            // hang there can never take the capture down with it.
            bool front = System.Environment.GetEnvironmentVariable("BLACKOUT_FRONT") == "1";
            // THE ONE FRAME THE MAP TEAM ASKS FOR COMES FIRST. It is a camera given as six numbers and a field
            // of view, shot in the real map, and they compare it to their own render pixel by pixel, so
            // nothing else in the pass may move that camera.
            // ONE RUN CAN DO BOTH, so a lean build's frame and the hands' stills come out of the same pass
            // instead of two jobs competing for the same runner.
            seq = pair ? PairPass() : front ? FrontPass() : skvm ? SkVmPass() : soundtest && arms ? SoundThenArms() : soundtest ? SoundPass()
                : envshot && arms ? EnvThenArms() : envshot && walk ? EnvThenWalk() : envshot ? EnvPass() : arms ? ArmSwapPass() : walk ? WalkPass() : (trailer ? ShotsThenTrailer() : (probe ? ProbePass() : Sequence()));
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
            if (EditorApplication.timeSinceStartup - t0 > 1800.0) { Debug.LogWarning("SHOTS: timed out after 30 min"); Finish(1); return; }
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

    static IEnumerable<int> Frames(int n)
    {
        for (int i = 0; i < n; i++) yield return i;
    }

    static string One(System.Exception e)
    {
        string st = e.StackTrace ?? "";
        int nl = st.IndexOf('\n');
        if (nl > 0) st = st.Substring(0, nl);
        return e.GetType().Name + ": " + e.Message + " @ " + st.Trim();
    }

    class Shot { public string name; public Vector3 pos; public float yaw, pitch, ads; public int weapon = -1, lookEnemy = -1; public int grip = -1, off = -1, size = -1; public bool lookMid, fire, noView, reload, walk; public float follow, frame, waitSec; }

    static IEnumerator Sequence()
    {
        int n = 0;
        while (!Application.isPlaying)
        {
            n++;
            if (n > 1200) { Debug.LogWarning("SHOTS: play mode never started"); yield break; }
            yield return null;
        }
        Debug.Log("SHOTS: play mode is running");
        n = 0;
        while (!FpsGame.Ready)
        {
            n++;
            if (n > 6000) { Debug.LogWarning("SHOTS: the game never finished booting, frames=" + Time.frameCount); yield break; }
            yield return null;
        }
        // a domain reload on the way into play mode empties the static above; the game object itself
        // is still in the scene, so ask the scene for it rather than trusting the field
        if (game == null) game = Object.FindFirstObjectByType<FpsGame>();
        Debug.Log("SHOTS: ready after " + n + " frames, game=" + (game != null));
        if (game == null) yield break;

        // ---- the boot screen, one frame. It is uGUI, and a camera render does not see a screen-space
        // overlay canvas, so for this shot it is put on the capture camera and taken off it after.
        {
            LoadingScreen ls = null;
            string lerr = "";
            try
            {
                string mapN = Level.Name, tag = "";
                try { tag = Maps.All[Level.Index].tagline; } catch { }
                ls = LoadingScreen.Show("CAMPAIGN", mapN, "BUILD " + Application.version, tag, null);
                ls.transform.SetParent(game.transform, false);
                ls.FitForCapture(W, H);
                // part way through, so the cube is visibly filling instead of empty or full
                ls.SetProgress(0.62f);
                var lcam = game.CapCam != null ? game.CapCam.GetComponent<Camera>() : null;
                ls.SetCamera(lcam);
                if (lcam == null) lerr = "no capture camera";
            }
            catch (System.Exception e) { lerr = One(e); }
            if (ls == null) Debug.LogWarning("SHOTS: 05_loading could not be built " + lerr);
            else
            {
                foreach (var f in Frames(8)) yield return null;
                string le = SafeShot("05_loading");
                if (le != null) Debug.LogWarning("SHOTS: 05_loading failed " + le);
                else Debug.Log("SHOTS: 05_loading rendered");
                ls.Hide();
            }
        }

        foreach (var f in Frames(40)) yield return null;
        string err = TryPlay();
        if (err != null) { Debug.LogWarning("SHOTS: start game failed " + err); yield break; }
        foreach (var f in Frames(40)) yield return null;

        // is the soldier's animation actually running? two pose samples a few frames apart
        float p0 = SafePose();
        foreach (var f in Frames(40)) yield return null;
        float p1 = SafePose();
        Debug.Log("ANIMCHECK " + SafeAnimInfo() + " poseA=" + p0.ToString("F2") + " poseB=" + p1.ToString("F2")
            + " delta=" + Mathf.Abs(p1 - p0).ToString("F2"));

        // the player's real position and heading in the map that is actually loaded, not a static
        // from a map class that may not be the one playing
        Vector3 st = game.CapPlayerPos;
        float yaw0 = game.CapYaw;
        Debug.Log("SHOTS: player start " + st.ToString("F1") + " yaw " + yaw0.ToString("F0"));
        var shots = new List<Shot>();
        shots.Add(new Shot { name = "01_street_high", pos = st + new Vector3(-10f, 9f, -16f), yaw = yaw0, pitch = -16f, ads = 0f });
        shots.Add(new Shot { name = "02_platform", pos = st, yaw = yaw0, pitch = 0f, ads = 0f });
        shots.Add(new Shot { name = "03_entrance", pos = st + new Vector3(16f, 0f, 0f), yaw = yaw0, pitch = 0f, ads = 0f });
        Vector3 e0 = game.CapEnemy(0);
        if (e0 != Vector3.zero)
        {
            Vector3 cp = e0 + new Vector3(2.4f, 0f, 2.4f);
            shots.Add(new Shot { name = "04_soldier", pos = cp, ads = 0f, lookEnemy = 0 });
        }
        // one soldier, close, with the player's weapon out of the frame: the model itself has to be
        // judged on the face, the hands, the gear and the stance, not on a dot five metres away
        if (e0 != Vector3.zero)
        {
            Vector3 c47 = e0 + new Vector3(1.15f, 0f, 1.25f); c47.y = e0.y + 1.30f;
            shots.Add(new Shot { name = "46_soldier_close", pos = c47, ads = 0f, lookEnemy = 0, noView = true, frame = 1.9f });
        }
        // a frame named for the enemy has to contain one: stand five metres off a live soldier at
        // his own height and look at his chest. If there is no soldier to frame, say so in the log
        // instead of taking a frame with nobody in it and giving it that name
        Vector3 mid = game.CapMid();
        Vector3 ne = game.CapEnemy(0);
        if (ne != Vector3.zero)
        {
            Vector3 dir5 = new Vector3(-0.45f, 0f, 0.89f).normalized;
            Vector3 cp = ne + dir5 * 5f; cp.y = ne.y + 1.55f;
            float d5 = Mathf.Max(1f, Vector3.Distance(cp, ne));
            Debug.Log("SHOTS: 05_enemies frames a soldier at " + ne.ToString("F1") + " from " + cp.ToString("F1") + ", " + d5.ToString("F1") + " m away");
            shots.Add(new Shot { name = "05_enemies", pos = cp, yaw = YawTo(cp, ne), pitch = Mathf.Atan2((ne.y + 1.0f) - cp.y, d5) * Mathf.Rad2Deg, ads = 0f });
        }
        else Debug.LogWarning("SHOTS: no enemy to frame, 05_enemies skipped");
        if (mid != Vector3.zero)
        {
            Vector3 cp = mid + new Vector3(0f, 0f, 9f); cp.y = mid.y + 1.7f;
            shots.Add(new Shot { name = "05b_group", pos = cp, yaw = YawTo(cp, mid), pitch = -3f, ads = 0f });
        }
        // his oldest complaint is soldiers sunk into the floor or sliding, so these are framed low
        // and level enough that the boots and the ground they stand on are both in the picture
        Vector3 eb = game.CapEnemy(0);
        if (eb != Vector3.zero)
        {
            Vector3 dir = new Vector3(0.6f, 0f, 0.8f).normalized;
            Vector3 c6 = eb + dir * 6f; c6.y = eb.y + 1.30f;
            shots.Add(new Shot { name = "15_soldier_feet", pos = c6, yaw = YawTo(c6, eb), pitch = Mathf.Atan2((eb.y + 0.05f) - c6.y, 6f) * Mathf.Rad2Deg, ads = 0f });
            Vector3 c3 = eb + dir * 3f; c3.y = eb.y + 0.95f;
            shots.Add(new Shot { name = "16_soldier_low", pos = c3, yaw = YawTo(c3, eb), pitch = Mathf.Atan2((eb.y + 0.95f) - c3.y, 3f) * Mathf.Rad2Deg, ads = 0f });
        }
        Vector3 mb = game.CapMid();
        if (mb != Vector3.zero)
        {
            Vector3 c8 = mb + new Vector3(0f, 2.2f, 8f);
            shots.Add(new Shot { name = "17_squad_slow", pos = c8, yaw = YawTo(c8, mb), pitch = -9f, ads = 0f });
        }
        shots.Add(new Shot { name = "06_viewmodel", pos = st, yaw = yaw0, pitch = 0f, ads = 0f, weapon = 0 });
        shots.Add(new Shot { name = "07_viewmodel_ads", pos = st, yaw = yaw0, pitch = 0f, ads = 1f, weapon = 0 });
        // one frame per grip state, so the whole unified rig can be judged from the build itself
        shots.Add(new Shot { name = "41_hands_hip", pos = st, yaw = yaw0, pitch = 0f, ads = 0f, weapon = 0, grip = 0 });
        shots.Add(new Shot { name = "42_hands_ads", pos = st, yaw = yaw0, pitch = 0f, ads = 1f, weapon = 0, grip = 0 });
        // the same hip pose in four placements: one build then decides where the rig belongs instead of
        // one build per guess
        shots.Add(new Shot { name = "h1_hands_off0", pos = st, yaw = yaw0, pitch = 0f, ads = 0f, weapon = 0, grip = 0, off = 0 });
        shots.Add(new Shot { name = "h2_hands_off1", pos = st, yaw = yaw0, pitch = 0f, ads = 0f, weapon = 0, grip = 0, off = 1 });
        shots.Add(new Shot { name = "h3_hands_off2", pos = st, yaw = yaw0, pitch = 0f, ads = 0f, weapon = 0, grip = 0, off = 2 });
        shots.Add(new Shot { name = "h4_hands_off3", pos = st, yaw = yaw0, pitch = 0f, ads = 0f, weapon = 0, grip = 0, off = 3 });
        // the size question, judged in one build: two scales and one rig pushed back from the eye
        shots.Add(new Shot { name = "h5_hip_s35", pos = st, yaw = yaw0, pitch = 0f, ads = 0f, weapon = 0, grip = 0, size = 0 });
        shots.Add(new Shot { name = "h6_hip_s28", pos = st, yaw = yaw0, pitch = 0f, ads = 0f, weapon = 0, grip = 0, size = 1 });
        shots.Add(new Shot { name = "h7_hip_back", pos = st, yaw = yaw0, pitch = 0f, ads = 0f, weapon = 0, grip = 0, size = 2 });
        shots.Add(new Shot { name = "43_hands_pistol", pos = st, yaw = yaw0, pitch = 0f, ads = 0f, weapon = 1, grip = 1 });
        shots.Add(new Shot { name = "44_hands_knife", pos = st, yaw = yaw0, pitch = 0f, ads = 0f, weapon = 4, grip = 2 });
        shots.Add(new Shot { name = "45_hands_grenade", pos = st, yaw = yaw0, pitch = 0f, ads = 0f, weapon = 0, grip = 3, noView = false });
        shots.Add(new Shot { name = "47_hands_empty", pos = st, yaw = yaw0, pitch = 0f, ads = 0f, weapon = 0, grip = 4 });
        // back to a rifle grip so the weapon is in frame for every shot after these
        shots.Add(new Shot { name = "48_hands_restore", pos = st, yaw = yaw0, pitch = 0f, ads = 0f, weapon = 0, grip = 0 });
        // his complaint is a floating rifle, so one frame has to catch the hands with the weapon
        // actually going off rather than sitting still
        shots.Add(new Shot { name = "09_viewmodel_fire", pos = st, yaw = yaw0, pitch = 0f, ads = 0f, weapon = 0, fire = true });
        // the other half of the same complaint: the rifle has to stay in the hands while they reload it,
        // so one frame is taken 0.7 s into a reload, which is past the magazine coming out
        shots.Add(new Shot { name = "10_viewmodel_reload", pos = st, yaw = yaw0, pitch = 0f, ads = 0f, weapon = 0, reload = true, waitSec = 0.7f });
        // the body he plays: three frames taken from his own eyes, at 1.62 m inside the body, so
        // looking down shows his chest, legs and boots, the walk frame catches the legs mid-stride and
        // the turn frame catches them halfway round. The viewmodel stays in the picture because that is
        // what he actually sees.
        shots.Add(new Shot { name = "60_body_down", pos = st, yaw = yaw0, pitch = -62f, ads = 0f, waitSec = 0.5f });
        shots.Add(new Shot { name = "61_body_walk", pos = st, yaw = yaw0, pitch = -38f, ads = 0f, walk = true, waitSec = 1.2f });
        shots.Add(new Shot { name = "62_body_turn", pos = st, yaw = yaw0 + 60f, pitch = -42f, ads = 0f, waitSec = 0.35f });
        for (int w = 0; w < FpsGame.GunModel.Length; w++)
            shots.Add(new Shot { name = "08_weapon_" + w + "_" + (w == 4 ? "knife" : FpsGame.GunModel[w]), pos = st, yaw = yaw0, pitch = 0f, ads = 0.35f, weapon = w });

        foreach (var s in shots)
        {
            int wait = 6;
            err = PrepShot(s, ref wait);
            if (err != null) { Debug.LogWarning("SHOTS: prep " + s.name + " failed " + err); continue; }
            // a shot that needs time to reach its moment (halfway through a reload, say) waits in
            // seconds; the rest count frames, which is what the pose solver needs to settle
            if (s.waitSec > 0f) yield return WaitSec(s.waitSec);
            else foreach (var f in Frames(wait)) yield return null;
            // the game puts the weapon back in the hands every frame it draws, so the rifle has to be
            // taken out of the picture again right before the frame is rendered
            if (s.noView) { try { game.CapView(false); } catch { } }
            err = SafeShot(s.name);
            if (err != null) Debug.LogWarning("SHOTS: shot " + s.name + " failed " + err);
        }

        // weapon pose probe: the same camera and four candidate poses, hip and aiming, so the rifle
        // lying across the screen at the hip and the black block in the aiming pose are chosen from
        // frames instead of guessed
        for (int v = 0; v < 4; v++)
        {
            try { game.CapWeaponPose(v); } catch (System.Exception e) { Debug.LogWarning("SHOTS: weapon pose " + One(e)); }
            var wp = new List<Shot>();
            wp.Add(new Shot { name = "60_wpose_v" + v + "_hip", pos = st, yaw = yaw0, pitch = 0f, ads = 0f, weapon = 0 });
            wp.Add(new Shot { name = "61_wpose_v" + v + "_ads", pos = st, yaw = yaw0, pitch = 0f, ads = 1f, weapon = 0 });
            foreach (var pose in wp)
            {
                int w3 = 8;
                err = PrepShot(pose, ref w3);
                if (err != null) { Debug.LogWarning("SHOTS: prep " + pose.name + " failed " + err); continue; }
                foreach (var f in Frames(w3)) yield return null;
                err = SafeShot(pose.name);
                if (err != null) Debug.LogWarning("SHOTS: shot " + pose.name + " failed " + err);
            }
        }
        try { game.CapWeaponPose(-1); } catch { }

        // ---- the graphics pass: the same camera and the same frame twice, enhancement off then on,
        // with the frame time of each, so "better looking" and "cheaper" are both measured numbers
        Vector3 enhSoldier = e0 + new Vector3(2.4f, 0f, 2.4f);
        for (int pass = 0; pass < 2; pass++)
        {
            bool enhOn = pass == 1;
            try { game.CapEnhance(enhOn); } catch (System.Exception e) { Debug.LogWarning("SHOTS: enhance " + One(e)); }
            string tag = enhOn ? "on" : "off";
            var pair = new List<Shot>();
            pair.Add(new Shot { name = "4" + (enhOn ? "8" : "7") + "_enh_" + tag + "_street", pos = st, yaw = yaw0, pitch = 0f, ads = 0f, weapon = 0 });
            if (e0 != Vector3.zero)
                pair.Add(new Shot { name = "4" + (enhOn ? "a" : "9") + "_enh_" + tag + "_soldier", pos = enhSoldier, ads = 0f, lookEnemy = 0, noView = true, frame = 2.6f });
            foreach (var enh in pair)
            {
                int w2 = 10;
                err = PrepShot(enh, ref w2);
                if (err != null) { Debug.LogWarning("SHOTS: prep " + enh.name + " failed " + err); continue; }
                foreach (var f in Frames(w2)) yield return null;
                if (enh.noView) { try { game.CapView(false); } catch { } }
                float t0f = Time.realtimeSinceStartup;
                foreach (var f in Frames(60)) yield return null;
                float ms = (Time.realtimeSinceStartup - t0f) * 1000f / 60f;
                Debug.Log("ENHTIME " + enh.name + " " + ms.ToString("F2") + " ms/frame");
                err = SafeShot(enh.name);
                if (err != null) Debug.LogWarning("SHOTS: shot " + enh.name + " failed " + err);
            }
        }
        try { game.CapEnhance(true); } catch { }

        // first person arms: one frame per candidate hand pose, so a single run answers the question
        // "which way round does the palm go" instead of costing a build per guess
        bool arms = false;
        try { arms = game.CapArmsReady; } catch { }
        if (arms)
        {
            // template arms: one placement per frame, so a single pass shows which offset actually
            // puts the hands on the weapon instead of costing a build per guess
            for (int t = 0; t < 9; t++)
            {
                try { game.CapArmsAnim(t); } catch { }
                err = PrepArms(0, st, yaw0, 0f, 0f, 0f);
                if (err != null) { Debug.LogWarning("SHOTS: armsa prep failed " + err); break; }
                foreach (var f in Frames(8)) yield return null;
                err = SafeShot("28_armsa" + t);
                if (err != null) Debug.LogWarning("SHOTS: armsa " + t + " failed " + err);
            }
            int[] adsV = { 0, 1, 6 };
            for (int i = 0; i < adsV.Length; i++)
            {
                try { game.CapArmsAnim(adsV[i]); } catch { }
                err = PrepArms(0, st, yaw0, 0f, 0f, 1f);
                if (err != null) { Debug.LogWarning("SHOTS: armsa ads prep failed " + err); break; }
                foreach (var f in Frames(8)) yield return null;
                err = SafeShot("29_armsaads" + i);
                if (err != null) Debug.LogWarning("SHOTS: armsa ads " + i + " failed " + err);
            }
            try { game.CapArmsAnim(0); } catch { }
            // raw probes first: the model parked in front of the camera with no pose and no IK, so the
            // render shows whether the mesh draws at all and what its bind pose actually looks like
            for (int rm = 0; rm < 2; rm++)
            {
                try { game.CapArmsRaw(rm); } catch { }
                err = PrepArms(0, st, yaw0, 0f, 0f, 0f);
                if (err != null) { Debug.LogWarning("SHOTS: raw prep failed " + err); break; }
                foreach (var f in Frames(6)) yield return null;
                err = SafeShot("25_armsraw" + rm);
                if (err != null) Debug.LogWarning("SHOTS: raw " + rm + " failed " + err);
            }
            try { game.CapArmsRaw(-1); } catch { }
            string[] armNames = { "30_arms_hip", "31_arms_ads", "32_arms_down", "33_arms_turn", "34_arms_mid" };
            float[] armPitch = { 0f, 0f, -38f, 0f, 0f };
            float[] armYawAdd = { 0f, 0f, 0f, 70f, 0f };
            float[] armAds = { 0f, 1f, 0f, 0f, 0.4f };
            game.CapWeapon(0);
            for (int v = 0; v < 6; v++)
            {
                err = PrepArms(v, st, yaw0, 0f, 0f, 0f);
                if (err != null) { Debug.LogWarning("SHOTS: arms v" + v + " failed " + err); continue; }
                foreach (var f in Frames(8)) yield return null;
                err = SafeShot("20_arms_v" + v);
                if (err != null) Debug.LogWarning("SHOTS: shot v" + v + " failed " + err);
            }
            err = PrepArms(0, st, yaw0, 0f, 0f, 0f);
            for (int i = 0; i < armNames.Length && err == null; i++)
            {
                err = PrepArms(0, st, yaw0, armPitch[i], armYawAdd[i], armAds[i]);
                if (err != null) { Debug.LogWarning("SHOTS: " + armNames[i] + " failed " + err); break; }
                foreach (var f in Frames(8)) yield return null;
                err = SafeShot(armNames[i]);
                if (err != null) Debug.LogWarning("SHOTS: shot " + armNames[i] + " failed " + err);
            }
            // the hold has to survive every weapon, not just the rifle
            for (int w = 0; w < FpsGame.GunModel.Length; w++)
            {
                string wn = (w == 4 ? "knife" : FpsGame.GunModel[w]);
                err = PrepHold(w, st, yaw0, 0f);
                if (err != null) { Debug.LogWarning("SHOTS: hold " + wn + " failed " + err); continue; }
                foreach (var f in Frames(12)) yield return null;
                err = SafeShot("4" + w + "_hold_" + wn);
                if (err != null) Debug.LogWarning("SHOTS: shot hold " + wn + " failed " + err);
                err = PrepHold(w, st, yaw0, 1f);
                if (err != null) continue;
                foreach (var f in Frames(8)) yield return null;
                err = SafeShot("4" + w + "_holdads_" + wn);
                if (err != null) Debug.LogWarning("SHOTS: shot holdads " + wn + " failed " + err);
            }
            try { game.CapWeapon(0); } catch { }
        }
        else Debug.Log("SHOTS: the arms rig did not load, no arm frames");

        // grenade: the throw, then the frame that has to show the flash, the fireball, the shockwave
        // ring and the shrapnel at the same time. Waited out in seconds, not frames, because the
        // capture editor does not run at 60 fps.
        {
            int wg = 6;
            var gs = new Shot { name = "40_grenade_throw", pos = st, yaw = yaw0, pitch = -4f, ads = 0f, weapon = 0 };
            err = PrepShot(gs, ref wg);
            if (err != null) Debug.LogWarning("SHOTS: prep 40_grenade_throw failed " + err);
            else
            {
                foreach (var f in Frames(wg)) yield return null;
                try { game.CapGrenade(); } catch (System.Exception e) { Debug.LogWarning("SHOTS: grenade " + One(e)); }
                foreach (var f in Frames(12)) yield return null;
                err = SafeShot("40_grenade_throw");
                if (err != null) Debug.LogWarning("SHOTS: shot 40_grenade_throw failed " + err);
                float tg = Time.time + 2.95f;
                while (Time.time < tg) yield return null;
                err = SafeShot("41_grenade_blast");
                if (err != null) Debug.LogWarning("SHOTS: shot 41_grenade_blast failed " + err);
                float tg2 = Time.time + 0.55f;
                while (Time.time < tg2) yield return null;
                err = SafeShot("42_grenade_smoke");
                if (err != null) Debug.LogWarning("SHOTS: shot 42_grenade_smoke failed " + err);
                Debug.Log("GRENADE: blast frames taken at the fuse");
            }
        }

        // ---- enemy pass: the two things he called out. Boots on the road, close enough to see the
        // gap between sole and tarmac, and a soldier who has actually noticed the player standing in
        // front of him with nothing in between.
        string erep = "";
        try { erep = game.CapEnemyReport(); } catch { }
        if (!string.IsNullOrEmpty(erep)) Debug.Log("ENEMYREPORT\n" + erep);
        int rival = -1;
        try { rival = game.CapRival(); } catch { }
        if (rival >= 0 && game.CapFaceEnemy(rival, 3.2f))
        {
            foreach (var f in Frames(20)) yield return null;
            Vector3 ep2 = game.CapEnemy(rival);
            Vector3 cp2 = game.CapPlayerPos + Vector3.up * 1.62f;
            float dxz = Mathf.Max(0.6f, Vector2.Distance(new Vector2(cp2.x, cp2.z), new Vector2(ep2.x, ep2.z)));
            // boots: the camera low and the pitch on his soles, so the ground under them is in frame
            game.CapLook(game.CapYaw, Mathf.Atan2((ep2.y + 0.05f) - cp2.y, dxz) * Mathf.Rad2Deg);
            foreach (var f in Frames(4)) yield return null;
            err = SafeShot("50_enemy_feet");
            if (err != null) Debug.LogWarning("SHOTS: 50 failed " + err);
            // the same pose a third of a second later: if these two frames match, he is sliding
            foreach (var f in Frames(10)) yield return null;
            err = SafeShot("51_enemy_feet_later");
            if (err != null) Debug.LogWarning("SHOTS: 51 failed " + err);
            // and at a man's eye height, so his size against the wall behind him is readable
            game.CapLook(game.CapYaw, Mathf.Atan2((ep2.y + 1.05f) - cp2.y, dxz) * Mathf.Rad2Deg);
            foreach (var f in Frames(3)) yield return null;
            err = SafeShot("52_enemy_body");
            if (err != null) Debug.LogWarning("SHOTS: 52 failed " + err);
            game.CapLook(game.CapYaw, Mathf.Atan2((ep2.y + 0.95f) - cp2.y, dxz) * Mathf.Rad2Deg);
            foreach (var f in Frames(4)) yield return null;
            err = SafeShot("45_enemy_full");
            if (err != null) Debug.LogWarning("SHOTS: 45 failed " + err);
            foreach (var f in Frames(10)) yield return null;
            err = SafeShot("46_enemy_full_later");
            if (err != null) Debug.LogWarning("SHOTS: 46 failed " + err);
            bool near = false;
            try { near = game.CapFaceEnemy(rival, 3.2f); } catch { }
            if (near)
            {
                foreach (var f in Frames(6)) yield return null;
                Vector3 ep4 = game.CapEnemy(rival);
                Vector3 cp4 = game.CapPlayerPos + Vector3.up * 1.62f;
                float d4 = Mathf.Max(0.6f, Vector2.Distance(new Vector2(cp4.x, cp4.z), new Vector2(ep4.x, ep4.z)));
                game.CapLook(game.CapYaw, Mathf.Atan2((ep4.y + 0.95f) - cp4.y, d4) * Mathf.Rad2Deg);
                foreach (var f in Frames(3)) yield return null;
                err = SafeShot("47_enemy_near");
                if (err != null) Debug.LogWarning("SHOTS: 47 failed " + err);
            }
        }
        // the whole squad at 12 m: one soldier can be a bad frame, twelve cannot
        {
            Vector3 m2 = game.CapMid();
            if (m2 != Vector3.zero)
            {
                Vector3 c2 = m2 + new Vector3(0f, 1.75f, 12f);
                game.CapPose(c2, YawTo(c2, m2), -4f, 0f);
                foreach (var f in Frames(12)) yield return null;
                err = SafeShot("48_enemy_squad");
                if (err != null) Debug.LogWarning("SHOTS: 48 failed " + err);
            }
        }

        // perception: stand 11 m in front of a live soldier with nothing between, wait three seconds,
        // then say in the log whether he noticed, whether the squad went on alert and whether anyone
        // put a round into the player
        if (rival >= 0 && game.CapFaceEnemy(rival, 11f))
        {
            foreach (var f in Frames(95)) yield return null;
            string pc = "";
            try { pc = game.CapPerception(); } catch { }
            Debug.Log("PERCEPTIONCHECK " + pc);
            Vector3 ep3 = game.CapEnemy(rival);
            Vector3 cp3 = game.CapPlayerPos + Vector3.up * 1.62f;
            float d3 = Mathf.Max(0.6f, Vector2.Distance(new Vector2(cp3.x, cp3.z), new Vector2(ep3.x, ep3.z)));
            game.CapLook(game.CapYaw, Mathf.Atan2((ep3.y + 1.1f) - cp3.y, d3) * Mathf.Rad2Deg);
            foreach (var f in Frames(3)) yield return null;
            err = SafeShot("53_perception");
            if (err != null) Debug.LogWarning("SHOTS: 53 failed " + err);
        }

        // perception: stand 11 m in front of a live soldier with nothing between, wait three seconds,
        // then say in the log whether he noticed, whether the squad went on alert and whether anyone
        // put a round into the player
        bool faced2 = false;
        try { faced2 = rival >= 0 && game.CapFaceEnemy(rival, 11f); } catch { }
        if (faced2)
        {
            foreach (var f in Frames(95)) yield return null;
            string pc = "";
            try { pc = game.CapPerception(); } catch { }
            Debug.Log("SOLDIER " + pc);
            Vector3 ep3 = game.CapEnemy(rival);
            Vector3 cp3 = game.CapPlayerPos + Vector3.up * 1.62f;
            float d3 = Mathf.Max(0.6f, Vector2.Distance(new Vector2(cp3.x, cp3.z), new Vector2(ep3.x, ep3.z)));
            game.CapLook(game.CapYaw, Mathf.Atan2((ep3.y + 1.0f) - cp3.y, d3) * Mathf.Rad2Deg);
            foreach (var f in Frames(3)) yield return null;
            err = SafeShot("49_enemy_perception");
            if (err != null) Debug.LogWarning("SHOTS: 49 failed " + err);
        }

        // ---- staged fight: four moments of a firefight, one frame each, with the numbers in the
        // log beside the frame so the still and the line that explains it are the same moment.
        try { game.CapView(false); } catch { }
        string s0 = "";
        try { s0 = game.CapStage(0); } catch (System.Exception e5) { s0 = "SOLDIER STAGE 0 failed " + One(e5); }
        Debug.Log(s0);
        float t0 = Time.time;
        int w0 = 0;
        while (Time.time - t0 < 5f && SafeAngle() > 28f) { yield return null; w0++; }
        Debug.Log("SOLDIER " + SafeInfo(0) + " waited=" + w0);
        err = SafeShot("60_enemy_hear_turn");
        if (err != null) Debug.LogWarning("SHOTS: 60 failed " + err);

        string s1 = "";
        try { s1 = game.CapStage(1); } catch (System.Exception e6) { s1 = "SOLDIER STAGE 1 failed " + One(e6); }
        Debug.Log(s1);
        float t1 = Time.time;
        int w1 = 0; bool tracer = false;
        while (Time.time - t1 < 9f) { yield return null; w1++; if (SafeFired()) { tracer = true; break; } }
        Debug.Log("SOLDIER " + SafeInfo(1) + " waited=" + w1 + " roundInAir=" + (tracer ? 1 : 0));
        err = SafeShot("61_enemy_fire");
        if (err != null) Debug.LogWarning("SHOTS: 61 failed " + err);

        // the seven clips on the same man, one frame each, named in the log beside the frame: a
        // pose that is wrong is then a clip that is wrong, not a guess about which one was up
        for (int ci = 0; ci < 7; ci++)
        {
            string cs = "";
            try { cs = game.CapClipStrip(ci); } catch (System.Exception ec) { cs = "SOLDIER CLIP " + ci + " failed " + One(ec); }
            Debug.Log(cs);
            foreach (var f in Frames(9)) yield return null;
            err = SafeShot("70_clip_" + ci);
            if (err != null) Debug.LogWarning("SHOTS: 70_clip_" + ci + " failed " + err);
        }
        try { game.CapClipReset(); } catch { }

        string s2 = "";
        try { s2 = game.CapStage(2); } catch (System.Exception e7) { s2 = "SOLDIER STAGE 2 failed " + One(e7); }
        Debug.Log(s2);
        yield return WaitSec(1.6f);
        Debug.Log("SOLDIER " + SafeInfo(2));
        err = SafeShot("62_enemy_cover");
        if (err != null) Debug.LogWarning("SHOTS: 62 failed " + err);
        // and again three seconds later, once he has had time to reach the spot and settle into
        // it: the frame that answers "is he in cover, and is he facing me" rather than "is he
        // halfway there"
        yield return WaitSec(3f);
        Debug.Log("SOLDIER " + SafeInfo(2) + " settled=1");
        err = SafeShot("62b_enemy_cover_settled");
        if (err != null) Debug.LogWarning("SHOTS: 62b failed " + err);

        string s3 = "";
        try { s3 = game.CapStage(3); } catch (System.Exception e8) { s3 = "SOLDIER STAGE 3 failed " + One(e8); }
        Debug.Log(s3);
        yield return WaitSec(0.9f);
        Debug.Log("SOLDIER " + SafeInfo(3));
        err = SafeShot("63_enemy_mate_down");
        if (err != null) Debug.LogWarning("SHOTS: 63 failed " + err);
        yield return WaitSec(2.2f);
        Debug.Log("SOLDIER " + SafeInfo(3) + " later=1");
        err = SafeShot("64_enemy_mate_later");
        if (err != null) Debug.LogWarning("SHOTS: 64 failed " + err);

        // ---- continuous pass: a short clip of the game playing, driven by scripted input, so the
        // motion (walk, bob, ADS, recoil) can be judged rather than guessed from stills
        try { game.CapView(true); } catch { }
        var vid = VideoPass(st, yaw0);
        while (vid.MoveNext()) yield return vid.Current;

        Debug.Log("SHOTS: done");
    }

    static string TryPlay()
    {
        try { game.CapPlay(); return null; }
        catch (System.Exception e) { return One(e); }
    }

    static float SafePose()
    {
        try { return game.CapAnimPose(); } catch { return -1f; }
    }

    static string SafeAnimInfo()
    {
        try { return game.CapAnimInfo(); } catch (System.Exception e) { return "no anim info: " + One(e); }
    }

    static string SafeShot(string name)
    {
        try { ShotPng(name); return null; }
        catch (System.Exception e) { return One(e); }
    }

    static string PrepShot(Shot s, ref int wait)
    {
        try
        {
            // a portrait of a soldier should not have the player's rifle in the corner of it
            game.CapView(!s.noView);
            if (s.weapon >= 0) { game.CapWeapon(s.weapon); wait = 20; }
            if (s.grip >= 0) { game.CapHandsGrip(s.grip); wait = 20; }
            if (s.off >= 0) { game.CapHandsBias(s.off); wait = 20; }
            if (s.size >= 0) { game.CapHandsSize(s.size); wait = 20; }
            float yaw = s.yaw, pitch = s.pitch;
            // an enemy keeps walking while the shots are taken, so aim at where it is now
            if (s.lookEnemy >= 0) { yaw = YawTo(s.pos + Vector3.up * 1.62f, game.CapEnemy(s.lookEnemy) + Vector3.up * 1.05f); pitch = -6f; }
            else if (s.lookMid) { yaw = YawTo(s.pos + Vector3.up * 1.62f, game.CapMid() + Vector3.up * 1.0f); pitch = -4f; }
            // a portrait taken from a fixed point frames wherever the soldier was when the list was
            // built, and he walks away in the meantime: stand him up again at the moment of the shot
            // and aim at the chest with a computed pitch instead of a guessed one
            if (s.follow > 0f && s.lookEnemy >= 0)
            {
                Vector3 en = game.CapEnemy(s.lookEnemy);
                if (en != Vector3.zero)
                {
                    Vector3 dir = new Vector3(0.72f, 0f, 0.69f).normalized;
                    s.pos = en + dir * s.follow; s.pos.y = en.y + 1.35f;
                    float dd = Mathf.Max(0.6f, Vector3.Distance(s.pos, en));
                    yaw = YawTo(s.pos, en);
                    pitch = Mathf.Atan2((en.y + 1.15f) - s.pos.y, dd) * Mathf.Rad2Deg;
                }
            }
            // the pose solver that already frames a live soldier is the reliable one: stand the camera
            // off the man who is actually there now instead of aiming from a point picked earlier
            if (s.frame > 0f && s.lookEnemy >= 0)
            {
                bool framed = false;
                try { framed = game.CapFrameSoldier(s.lookEnemy, s.frame); } catch { }
                if (framed) { game.CapInput(s.fire, false, s.ads, s.fire); return null; }
            }
            game.CapPose(s.pos, yaw, pitch, s.ads);
            // a frame taken while the weapon is firing, so the hands can be judged with the recoil on.
            // a walk frame holds the forward input so the legs are caught moving instead of standing still
            game.CapInput(s.fire || s.walk, s.walk, s.ads, s.fire);
            if (s.name != null && s.name.Length > 0 && s.name[0] == '6')
                Debug.Log("BODY " + s.name + " " + game.CapBodyReport());
            // a frame taken partway through a reload, so the hands can be judged while they work
            if (s.reload) { try { game.CapReload(); } catch (System.Exception e) { return One(e); } }
            return null;
        }
        catch (System.Exception e) { return One(e); }
    }

    static string PrepArms(int v, Vector3 pos, float yaw, float pitch, float yawAdd, float ads)
    {
        try { game.CapView(true); game.CapArms(v); game.CapPose(pos, yaw + yawAdd, pitch, ads); return null; }
        catch (System.Exception e) { return One(e); }
    }

    static string PrepHold(int w, Vector3 pos, float yaw, float ads)
    {
        try { game.CapView(true); game.CapWeapon(w); game.CapPose(pos, yaw, 0f, ads); return null; }
        catch (System.Exception e) { return One(e); }
    }


    static IEnumerator WaitSec(float s)
    {
        float t = Time.time;
        while (Time.time - t < s) yield return null;
    }

    static float SafeAngle() { try { return game.CapStageAngle(); } catch { return 999f; } }
    static bool SafeFired() { try { return game.CapFiredWindow(0.05f, 0.20f); } catch { return false; } }
    static string SafeInfo(int i) { try { return game.CapStageInfo(i); } catch (System.Exception e) { return "STAGE " + i + " info failed " + One(e); } }
    static float YawTo(Vector3 from, Vector3 to)
    {
        Vector3 d = to - from;
        return Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
    }

    static void ShotPng(string name)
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
            RenderOverlayCameras(cam, rt);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            cam.targetTexture = null;
            RenderTexture.active = null;
            byte[] png = tex.EncodeToPNG();
            try { File.WriteAllBytes("Shots/" + name + ".png", png); } catch { }
            Debug.Log("SHOT " + name + " " + png.Length + " bytes");
            // the whole frame and the corner of it that holds the weapon: a hand is a small part of
            // a 1280 wide frame, and the crop is what actually shows the fingers
            bool armShot = name.Length > 0 && (name[0] == '0' || name[0] == '2' || name[0] == '3' || name[0] == '4' || name[0] == 'h');
            if (armShot)
            {
                Emit(name, Scale(tex, 640, 360), 76);
                Emit(name + "_hand", Crop(tex, 0.30f, 0f, 1f, 0.66f), 84);
            }
            // a screen of type is judged from its type: the loading frame leaves at 1600 wide, not as a
            // 640 thumbnail where every word is a smudge
            if (name.StartsWith("05_loading")) Emit(name, Scale(tex, 1600, 900), 88);
        }
        finally
        {
            cam.targetTexture = null;
            RenderTexture.active = null;
            Object.DestroyImmediate(tex);
            rt.Release();
        }
    }

    // The job log is the one channel that needs no public upload and no extra token scope, so each
    // frame leaves as chunked base64 in a JPEG. The chunks are numbered so they can be rejoined.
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

    // The street block is its own scene and has no gameplay camera yet, so this renders it from a camera
    // at eye height with the game's field of view, three angles down the street. Post effects are not
    // part of this pass: it answers one question, whether the street reads as a street.
    static void CityRun()
    {
        try
        {
            Directory.CreateDirectory("Shots");
            BlackoutEgyptBlockBuilder.Build();
            EditorSceneManager.OpenScene("Assets/BlackoutCity/Scenes/BlackoutEgyptBlock.unity", OpenSceneMode.Single);
            // the game builds its own daylight at runtime and a fresh scene keeps Unity's default blue
            // sky, so the night has to be set here or every frame of the street reads as noon
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.05f, 0.063f, 0.10f);
            QualitySettings.pixelLightCount = 8;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.022f, 0.029f, 0.048f);
            RenderSettings.fogDensity = 0.03f;
            var camGo = new GameObject("CityCam");
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 65f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 300f;
            cam.allowHDR = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.055f, 0.07f, 0.095f);
            // the street runs along x and is 9 m wide: the old frames stood behind the buildings
            CityShot(cam, camGo, "city_street_a", new Vector3(-30f, 1.65f, -1f), 90f);
            CityShot(cam, camGo, "city_street_b", new Vector3(0f, 1.65f, 0f), 0f);
            CityShot(cam, camGo, "city_side", new Vector3(8f, 1.65f, 1f), 90f);
            CityShot(cam, camGo, "city_far", new Vector3(40f, 1.65f, 1f), 270f);
            Debug.Log("CITY: shots done");
        }
        catch (System.Exception e) { Debug.LogWarning("CITY: failed " + One(e)); }
    }

    // WHAT THE VIEWMODEL IS, IN METRES, AT THIS INSTANT. The camera's field of view, then every renderer
    // under the hands rig and under the pistol rig with its drawn size, distance and whether the camera can
    // see it. His report is that the weapon is missing and that it grows when he aims; this is the number
    // that answers both without anyone judging a picture by eye.
    static void MeasureViewmodel(string tag, Camera cam)
    {
        try
        {
            var planes = GeometryUtility.CalculateFrustumPlanes(cam);
            Debug.Log("VM " + tag + " fov=" + cam.fieldOfView.ToString("F1"));
            string[] rigs = { "HandsRig", "Tt33Rig" };
            for (int i = 0; i < rigs.Length; i++)
            {
                var rig = cam.transform.Find(rigs[i]);
                if (rig == null) { Debug.Log("VM " + tag + " no " + rigs[i]); continue; }
                Debug.Log("VM " + tag + " " + rigs[i] + " active=" + rig.gameObject.activeInHierarchy
                    + " scale=" + rig.lossyScale.ToString("F3"));
                foreach (var r in rig.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null) continue;
                    var b = r.bounds;
                    if (b.size.sqrMagnitude < 1e-8f) continue;
                    Debug.Log("VM " + tag + " " + r.name + " on=" + r.enabled
                        + " live=" + r.gameObject.activeInHierarchy
                        + " size=" + b.size.ToString("F3")
                        + " dist=" + Vector3.Distance(cam.transform.position, b.center).ToString("F3")
                        + " inView=" + GeometryUtility.TestPlanesAABB(planes, b));
                }
            }
        }
        catch (System.Exception e) { Debug.LogWarning("VM " + tag + " failed " + e.Message); }
    }

    static void CityShot(Camera cam, GameObject camGo, string name, Vector3 pos, float yaw)
    {
        camGo.transform.position = pos;
        camGo.transform.rotation = Quaternion.Euler(2f, yaw, 0f);
        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        RenderOverlayCameras(cam, rt);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        tex.Apply();
        cam.targetTexture = null;
        RenderTexture.active = null;
        Emit(name, Scale(tex, 640, 360), 84);
        Object.DestroyImmediate(tex);
        rt.Release();
        Object.DestroyImmediate(rt);
    }

    static Texture2D Scale(Texture2D src, int w, int h)
    {
        var dst = new Texture2D(w, h, TextureFormat.RGB24, false);
        for (int y = 0; y < h; y++)
        {
            int sy = Mathf.Clamp(y * src.height / h, 0, src.height - 1);
            for (int x = 0; x < w; x++)
            {
                int sx = Mathf.Clamp(x * src.width / w, 0, src.width - 1);
                dst.SetPixel(x, y, src.GetPixel(sx, sy));
            }
        }
        dst.Apply();
        return dst;
    }

    static Texture2D Crop(Texture2D src, float x0, float y0, float x1, float y1)
    {
        int ax = Mathf.Clamp(Mathf.RoundToInt(src.width * x0), 0, src.width - 1);
        int ay = Mathf.Clamp(Mathf.RoundToInt(src.height * y0), 0, src.height - 1);
        int bx = Mathf.Clamp(Mathf.RoundToInt(src.width * x1), ax + 1, src.width);
        int by = Mathf.Clamp(Mathf.RoundToInt(src.height * y1), ay + 1, src.height);
        int w = bx - ax, h = by - ay;
        var dst = new Texture2D(w, h, TextureFormat.RGB24, false);
        dst.SetPixels(src.GetPixels(ax, ay, w, h));
        dst.Apply();
        return dst;
    }

    // THE WALKTHROUGH: a few seconds of the built scene from the player's own camera, walking, then one
    // still with that same camera pointed down at the hands. The still is not chosen for how it looks: it
    // is the view a player has when he looks at his own arms, which is the view he has been reporting.
    // ONE STILL PER ARM PACK, ON THE SAME WEAPON, FROM THE SAME CAMERA. Each free arm pack is mounted on the
    // ACR through AcrViewmodel.SwapArms, which lines the pack's two hands up with the weapon's own hand
    // bones, and then the same hip and aimed frames are written for every pack. The weapon, the map, the
    // light and the camera are identical across the set, so the only thing that changes between pictures is
    // the arms.
    static IEnumerator ArmSwapPass()
    {
        int n = 0;
        while (!Application.isPlaying)
        {
            n++;
            if (n > 1200) { Debug.LogWarning("SHOTS: play mode never started"); yield break; }
            yield return null;
        }
        double bootStart = EditorApplication.timeSinceStartup;
        while (!FpsGame.Ready)
        {
            n++;
            if (EditorApplication.timeSinceStartup - bootStart > 900.0)
            { Debug.LogWarning("SHOTS: the game never finished booting (900 s)"); yield break; }
            yield return null;
        }
        if (game == null) game = Object.FindFirstObjectByType<FpsGame>();
        if (game == null) { Debug.LogWarning("SHOTS: no game"); yield break; }
        try { if (!FpsGame.NightFxOn) FpsGame.ToggleNightFx(); } catch (System.Exception e) { Debug.LogWarning("SHOTS: night " + One(e)); }
        try { game.CapPlay(); } catch (System.Exception e) { Debug.LogWarning("SHOTS: play " + One(e)); }
        foreach (var f in Frames(75)) yield return null;

        var cam = game.CapCam != null ? game.CapCam.GetComponent<Camera>() : null;
        if (cam == null) { Debug.LogWarning("SHOTS: no capture camera"); yield break; }
        var vm = game.CapCam.GetComponent<AcrViewmodel>();
        if (vm == null) { Debug.LogWarning("SHOTS: no ACR viewmodel on the capture camera"); yield break; }

        // SHADOW ACNE OFF. The frames came back with thin dark stripes running across the whole ground plane,
        // which is the directional light's shadow map fighting itself at a grazing angle, not geometry. The
        // bias is raised for the capture; the same fix belongs in the build.
        try
        {
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (l.type != LightType.Directional) continue;
                l.shadowBias = 0.06f;
                l.shadowNormalBias = 0.6f;
            }
        }
        catch (System.Exception e) { Debug.LogWarning("SHOTS: shadow bias " + One(e)); }

        Light fill = null;
        Color ambientWas = RenderSettings.ambientLight;
        try
        {
            var fillGo = new GameObject("CaptureFill");
            fillGo.transform.SetParent(cam.transform, false);
            fillGo.transform.localPosition = new Vector3(0.5f, -0.3f, 0.4f);
            fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Point; fill.range = 45f; fill.intensity = 0.55f;
            fill.color = new Color(0.86f, 0.89f, 1f); fill.shadows = LightShadows.None;
            RenderSettings.ambientLight = new Color(0.17f, 0.18f, 0.22f);
        }
        catch (System.Exception e) { Debug.LogWarning("SHOTS: capture fill failed " + One(e)); }

        // THE PACKS' GRIP TAKES HAVE TO EXIST AS ASSETS FIRST. They live inside the fbx, Resources does not
        // hand out a model's sub-assets, so without this step every pack is drawn in bind pose.
        try { BuildScript.ExtractArmsClips(); Debug.Log("SHOTS: arm clips extracted"); }
        catch (System.Exception e) { Debug.LogWarning("SHOTS: arm clip extraction failed " + One(e)); }

        const int CW = 1920, CH = 1080;
        Directory.CreateDirectory("Shots/arms");
        var rt = new RenderTexture(CW, CH, 24, RenderTextureFormat.ARGB32);
        var tex = new Texture2D(CW, CH, TextureFormat.RGB24, false);
        float yaw0 = game.CapYaw;
        string[] packs = { "", "Models/Arms/arms_rig", "Models/ArmsCand/oga_arms", "Models/ArmsTpl/Arms" };
        string[] names = { "shipped", "psx_drillimpact", "oga_rigged", "unity_template" };
        // ---- THE WHOLE VIEWMODEL FROM ONE ASSET, FIRST. Both arms, both hands and the AKM are already in
        // this one rigged file, so nothing has to be fitted onto our rifle. The clips are sub-assets of the
        // glb and Resources does not hand out a model's sub-assets, so they are read from the AssetDatabase
        // here and passed in.
        // FOUR YAWS, ONE RUN. Which way a file faces when it lands in Unity cannot be known from the file,
        // and each guess costs a twelve minute run, so every pack is shot from all four and the right one is
        // picked from the pictures.
        // WHAT ELSE IS DRAWN IN THE FRAME. The glove that survived the switch-off was never named in any
        // report, so every renderer the capture camera can see is listed with its layer and its state before
        // the stills are taken. That list is what names the thing to remove, instead of guessing again.
        try
        {
            var sb = new System.Text.StringBuilder();
            foreach (var rr in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (rr == null) continue;
                if (rr.gameObject.layer != AcrViewmodel.VMLayer) continue;
                sb.Append(rr.name).Append("(on=").Append(rr.enabled ? 1 : 0).Append(") ");
            }
            Debug.Log("SHOTS: viewmodel layer renderers " + sb.ToString());
            try { File.AppendAllText("Shots/arms/report.txt", "VMLAYER " + sb.ToString() + "\n"); } catch { }
        }
        catch (System.Exception e) { Debug.LogWarning("SHOTS: vmlayer list failed " + One(e)); }

        // NOTHING FROM THE ARMS LAB. The FPArmsRig component builds a lab room and its own pair of hands
        // unless TestScene is off, and it was the burnt white surface and the stray glove in the frames. This
        // walks up from every enabled renderer and names any that still belong to that rig, so the report
        // says whether the lab is gone instead of it being assumed.
        try
        {
            var lab = new System.Text.StringBuilder();
            foreach (var rr in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (rr == null || !rr.enabled) continue;
                Transform tt = rr.transform;
                bool hit = false;
                for (int lvl = 0; lvl < 8 && tt != null; lvl++)
                {
                    if (tt.name.ToLowerInvariant().Contains("fparms")) { hit = true; break; }
                    tt = tt.parent;
                }
                if (hit) lab.Append(rr.name).Append(' ');
            }
            string line = lab.Length == 0 ? "none enabled" : lab.ToString().Trim();
            Debug.Log("SHOTS: arms-lab renderers " + line);
            try { File.AppendAllText("Shots/arms/report.txt", "LAB " + line + "\n"); } catch { }
        }
        catch (System.Exception e) { Debug.LogWarning("SHOTS: lab check failed " + One(e)); }

        // EVERYTHING NEAR THE LENS, BY NAME. The question that keeps coming back is "what is that hand in the
        // frame", and the only honest answer is a list of the enabled renderers close enough to the camera to
        // be in it, with the mesh each one draws. Anything in a still has to be on this list.
        System.Action<string> dumpNear = (tag) =>
        {
            try
            {
                var sb = new System.Text.StringBuilder();
                Vector3 cp = cam.transform.position;
                foreach (var rr in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                {
                    if (rr == null || !rr.enabled) continue;
                    if (Vector3.Distance(rr.bounds.center, cp) > 2.0f) continue;
                    string mesh = rr is SkinnedMeshRenderer sk && sk.sharedMesh != null ? sk.sharedMesh.name : rr.name;
                    sb.Append(rr.name).Append('/').Append(mesh).Append("(L").Append(rr.gameObject.layer).Append(") ");
                }
                string line = sb.Length == 0 ? "nothing within 2 m" : sb.ToString().Trim();
                Debug.Log("SHOTS: near " + tag + " " + line);
                try { File.AppendAllText("Shots/arms/report.txt", "NEAR " + tag + " " + line + "\n"); } catch { }
            }
            catch (System.Exception e) { Debug.LogWarning("SHOTS: near dump failed " + One(e)); }
        };
        dumpNear("before");

        try
        {
            string gp = "GAMEPATH rig mounted before the capture touched it: " + (vm.RigMounted ? "True" : "False");
            Debug.Log("SHOTS: " + gp);
            try { File.AppendAllText("Shots/arms/report.txt", gp + "\n"); } catch { }
        }
        catch (System.Exception e) { Debug.LogWarning("SHOTS: gamepath check failed " + One(e)); }

        // THE MOUNT IS THE GAME'S JOB WHEN THE GAME HAS ALREADY DONE IT. The frames Mohamed judges have to come
        // from the game's own path, not from a mount the capture did, so if the game already put the rig in
        // the frame this block is skipped and the stills show exactly what a player sees.
        if (!vm.RigMounted)
        try
        {
            var subAssets = AssetDatabase.LoadAllAssetsAtPath("Assets/Resources/Hands/AkmRig/akm.glb");
            var list = new System.Collections.Generic.List<AnimationClip>();
            if (subAssets != null)
                foreach (var o in subAssets) { var c = o as AnimationClip; if (c != null) list.Add(c); }
            AcrViewmodel.PendingAkmClips = list.ToArray();
            string ar = vm.UseAkmViewmodel("Hands/AkmRig/akm");
            Debug.Log("SHOTS: akm rig -> " + ar);
            try { File.AppendAllText("Shots/arms/report.txt", "akm -> " + ar + "\n"); } catch { }
        }
        catch (System.Exception e) { Debug.LogWarning("SHOTS: akm rig failed " + One(e)); }
        // THREE DISTANCES, SIX FRAMES, ONE RUN. The note on the last frames was that the weapon reads far
        // away and the arm reads stretched out in front, so the rig is pinned closer to the lens at three
        // spacings and a little larger each time, hip and aiming, and the number is picked from the pictures
        // instead of another twelve minute guess.
        // THE THREE SETTINGS, THROUGH THE GAME. The slider goes from 55 to 75 with 65 as the default, so the
        // three stills are those three values, each set through the game's own settings object and drawn by
        // the game's own viewmodel code. Nothing here places the rig; that is the point of the frames.
        float[] fovs = { 55f, 65f, 75f };
        for (int fi = 0; fi < fovs.Length; fi++)
        {
            FpsSettings.fov = fovs[fi];
            game.CapInput(true, false, 0f, false);
            game.CapPose(game.CapPlayerPos, yaw0, -4f, 0f);
            foreach (var fv1 in Frames(24)) yield return null;
            try { File.AppendAllText("Shots/arms/report.txt", "fov " + fovs[fi].ToString("F0") + " gamepath " + (vm.RigMounted ? "True" : "False") + " " + vm.AkmStatus() + "\n"); } catch { }
            dumpNear("fov" + fovs[fi].ToString("F0"));
            foreach (var fv2 in Frames(8)) yield return null;
            try
            {
                cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt; RenderOverlayCameras(cam, rt);
                tex.ReadPixels(new Rect(0, 0, CW, CH), 0, 0); tex.Apply();
                cam.targetTexture = null; RenderTexture.active = null;
                File.WriteAllBytes("Shots/arms/arm_game_fov" + fovs[fi].ToString("F0") + ".png", tex.EncodeToPNG());
                Debug.Log("SHOTS: game fov " + fovs[fi].ToString("F0") + " written");
            }
            catch (System.Exception e) { Debug.LogWarning("SHOTS: fov still failed " + e.Message); }

            // THE SAME FIELD OF VIEW, AIMING. The sight has to keep its own distance from the walk frame at
            // every value, so each one is captured twice: once hip, once down the sights.
            game.CapInput(true, false, 1f, false);
            foreach (var fv3 in Frames(24)) yield return null;
            try { File.AppendAllText("Shots/arms/report.txt", "fov " + fovs[fi].ToString("F0") + " ads 1 gamepath " + (vm.RigMounted ? "True" : "False") + " " + vm.AkmStatus() + "\n"); } catch { }
            try
            {
                cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt; RenderOverlayCameras(cam, rt);
                tex.ReadPixels(new Rect(0, 0, CW, CH), 0, 0); tex.Apply();
                cam.targetTexture = null; RenderTexture.active = null;
                File.WriteAllBytes("Shots/arms/arm_game_fov" + fovs[fi].ToString("F0") + "_ads.png", tex.EncodeToPNG());
                Debug.Log("SHOTS: game fov " + fovs[fi].ToString("F0") + " ads written");
            }
            catch (System.Exception e) { Debug.LogWarning("SHOTS: fov ads still failed " + e.Message); }
            game.CapInput(true, false, 0f, false);
            foreach (var fv4 in Frames(8)) yield return null;
        }

        // ---- BEFORE AND AFTER THE MATERIAL, SAME FRAME. The rifle read as a toy because the pack ships flat
        // colours with no texture at all; the pair of stills is the only honest way to show what the new
        // materials do, so the same camera, the same distance and the same pose are used for both.
        vm.HipFov = 65f; vm.AdsFov = 50f;
        vm.SetAkmPlacement(new Vector3(0.06f, -0.17f, 0.28f), new Vector3(0.00f, -0.09f, 0.31f));
        // THE REFLECTION AND THE AMBIENT BELONG TO BOTH FRAMES. The material step sets the reflection cube and
        // a three colour ambient, so calling it after the before-still made the before/after pair two
        // different lighting setups as well as two different materials. It is set first now, so the only
        // difference between the two stills is the materials themselves.
        AcrViewmodel.EnsureReflection();
        game.CapInput(true, false, 0f, false);
        game.CapPose(game.CapPlayerPos, yaw0, -4f, 0f);
        foreach (var f9 in Frames(20)) yield return null;
        try { File.AppendAllText("Shots/arms/report.txt", "mat before " + vm.AkmFit(0.86f) + "\n"); } catch { }
        foreach (var f10 in Frames(6)) yield return null;
        try
        {
            cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt; RenderOverlayCameras(cam, rt);
            tex.ReadPixels(new Rect(0, 0, CW, CH), 0, 0); tex.Apply();
            cam.targetTexture = null; RenderTexture.active = null;
            File.WriteAllBytes("Shots/arms/arm_mat_before.png", tex.EncodeToPNG());
            Debug.Log("SHOTS: mat before written");
        }
        catch (System.Exception e) { Debug.LogWarning("SHOTS: mat before failed " + e.Message); }
        try { File.AppendAllText("Shots/arms/report.txt", "mat after " + vm.ApplyRigMaterials() + "\n"); } catch { }
        foreach (var f11 in Frames(8)) yield return null;
        try
        {
            cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt; RenderOverlayCameras(cam, rt);
            tex.ReadPixels(new Rect(0, 0, CW, CH), 0, 0); tex.Apply();
            cam.targetTexture = null; RenderTexture.active = null;
            File.WriteAllBytes("Shots/arms/arm_mat_after.png", tex.EncodeToPNG());
            Debug.Log("SHOTS: mat after written");
        }
        catch (System.Exception e) { Debug.LogWarning("SHOTS: mat after failed " + e.Message); }

        // THE NEW MODEL FIRST. The weapon's own arms could not be made to show a left hand, so the free CC0
        // arm rig is mounted on the same weapon and shot before anything touches the shipped arms.
        // NO yield INSIDE A try WITH A catch. That is CS1626, and it killed the whole capture last time.
        // The mount is wrapped on its own, the frame waits live outside every try, and only the render and
        // the file write are guarded.
        try
        {
            string wr = vm.UseWradArms();
            Debug.Log("SHOTS: arm pack wrad -> " + wr);
            try { File.AppendAllText("Shots/arms/report.txt", "wrad -> " + wr + "\n"); } catch { }
        }
        catch (System.Exception e) { Debug.LogWarning("SHOTS: wrad arms failed " + One(e)); }
        for (int a1 = 0; a1 < 2; a1++)
        {
            float ads1 = a1 == 0 ? 0f : 1f;
            game.CapInput(true, false, ads1, false);
            game.CapPose(game.CapPlayerPos, yaw0, -4f, ads1);
            foreach (var f1 in Frames(40)) yield return null;
            try { File.AppendAllText("Shots/arms/report.txt", "wrad " + (ads1 > 0.5f ? "ads" : "hip") + " " + vm.WradStatus() + "\n"); } catch { }
            try
            {
                cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt; RenderOverlayCameras(cam, rt);
                tex.ReadPixels(new Rect(0, 0, CW, CH), 0, 0); tex.Apply();
                cam.targetTexture = null; RenderTexture.active = null;
                File.WriteAllBytes("Shots/arms/arm_wrad" + (a1 == 0 ? "_hip" : "_ads") + ".png", tex.EncodeToPNG());
                Debug.Log("SHOTS: wrad still written");
            }
            catch (System.Exception e) { Debug.LogWarning("SHOTS: wrad still failed " + e.Message); }
        }

        // the shipped grip comes next: it is the one that has to look right
        try
        {
            string sg = vm.UseShippedGrip();
            string bones = vm.ArmBoneNames();
            Debug.Log("SHOTS: arm pack shipped_grip -> " + sg);
            try { File.AppendAllText("Shots/arms/report.txt", "shipped_grip -> " + sg + "\nBONES " + bones + "\n"); } catch { }
        }
        catch (System.Exception e) { Debug.LogWarning("SHOTS: shipped grip failed " + One(e)); }
        for (int a0 = 0; a0 < 2; a0++)
        {
            float ads0 = a0 == 0 ? 0f : 1f;
            game.CapInput(true, false, ads0, false);
            game.CapPose(game.CapPlayerPos, yaw0, -4f, ads0);
            foreach (var f in Frames(40)) yield return null;
            try
            {
                cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt; RenderOverlayCameras(cam, rt);
                tex.ReadPixels(new Rect(0, 0, CW, CH), 0, 0); tex.Apply();
                cam.targetTexture = null; RenderTexture.active = null;
                File.WriteAllBytes("Shots/arms/arm_shippedgrip" + (a0 == 0 ? "_hip" : "_ads") + ".png", tex.EncodeToPNG());
                Debug.Log("SHOTS: shipped grip still written");
            }
            catch (System.Exception e) { Debug.LogWarning("SHOTS: shipped grip still failed " + e.Message); }
        }
        for (int i = 0; i < packs.Length; i++)
        {
            string res = vm.SwapArms(packs[i]);
            Debug.Log("SHOTS: arm pack " + names[i] + " -> " + res);
            // THE REPORT GOES IN THE ARTIFACT. The job console shows only SHOTS lines and the log is
            // buffered, so what the swap actually measured has to travel with the pictures or the next
            // attempt is another guess.
            try { File.AppendAllText("Shots/arms/report.txt", names[i] + " -> " + res + "\n"); } catch { }
            for (int a = 0; a < 2; a++)
            {
                float ads = a == 0 ? 0f : 1f;
                game.CapInput(true, false, ads, false);
                game.CapPose(game.CapPlayerPos, yaw0, -4f, ads);
                foreach (var f in Frames(40)) yield return null;
                try
                {
                    cam.targetTexture = rt;
                    cam.Render();
                    RenderTexture.active = rt;
                    RenderOverlayCameras(cam, rt);
                    tex.ReadPixels(new Rect(0, 0, CW, CH), 0, 0);
                    tex.Apply();
                    cam.targetTexture = null;
                    RenderTexture.active = null;
                    File.WriteAllBytes("Shots/arms/arm_" + names[i] + (a == 0 ? "_hip" : "_ads") + ".png", tex.EncodeToPNG());
                    Debug.Log("SHOTS: arm still written " + names[i] + (a == 0 ? " hip" : " ads"));
                }
                catch (System.Exception e) { Debug.LogWarning("SHOTS: arm still failed " + e.Message); }
            }
        }
        // ---- THE ACCEPTANCE TEST. One more still with the pack's right-hand bone pushed 0.25 m to the
        // side. If the drawn hand moves with it, that bone is what deforms the hand and the remaining error
        // is a placement/bind problem. If the picture is identical, the bone is not driving the mesh at all
        // and no alignment of it can work.
        // NO yield INSIDE A try/catch: an iterator cannot yield from inside a try that has a catch clause
        // (CS1626), and that one rule cost a whole run. The yields are outside, the guarded work is not.
        try { vm.SwapArms("Models/Arms/arms_rig"); } catch (System.Exception e) { Debug.LogWarning("SHOTS: bone test swap failed " + One(e)); }
        var rh = vm.SwappedRightHand;
        if (rh != null)
        {
            game.CapInput(true, false, 0f, false);
            game.CapPose(game.CapPlayerPos, yaw0, -4f, 0f);
            foreach (var f in Frames(30)) yield return null;
            rh.position += new Vector3(0.25f, 0f, 0f);
            foreach (var f in Frames(4)) yield return null;
            try
            {
                cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt; RenderOverlayCameras(cam, rt);
                tex.ReadPixels(new Rect(0, 0, CW, CH), 0, 0); tex.Apply();
                cam.targetTexture = null; RenderTexture.active = null;
                File.WriteAllBytes("Shots/arms/arm_bonetest_hip.png", tex.EncodeToPNG());
                Debug.Log("SHOTS: bone test still written");
            }
            catch (System.Exception e) { Debug.LogWarning("SHOTS: bone test still failed " + e.Message); }
        }

        game.CapInput(false, false, 0f, false);
        try { if (fill != null) Object.DestroyImmediate(fill.gameObject); RenderSettings.ambientLight = ambientWas; } catch { }
        Object.DestroyImmediate(tex);
        rt.Release();
        Debug.Log("SHOTS: arm swap done");
    }

    // ONE FRAME FROM A CAMERA GIVEN AS NUMBERS. Position, look-at target and field of view, on the real
    // gameplay camera in the real map, written as a PNG with no HUD so it can be compared against another
    // renderer's frame pixel by pixel. The format is px,py,pz,tx,ty,tz,fov in BLACKOUT_ENVSHOT.
    // THREE SHOTS ON VIDEO, so the mix can be heard instead of described. Five seconds at 30 fps with the
    // rifle fired at 0.2, 1.8 and 3.6 s: the same spacing a player would produce, and far enough apart that
    // the tail of one shot is audible under the next.
    static IEnumerator SoundThenArms()
    {
        var a = SoundPass();
        while (a.MoveNext()) yield return a.Current;
        var b = ArmSwapPass();
        while (b.MoveNext()) yield return b.Current;
    }

    static IEnumerator SoundPass()
    {
        int n = 0;
        while (!Application.isPlaying)
        {
            n++;
            if (n > 1200) { Debug.LogWarning("SHOTS: play mode never started"); yield break; }
            yield return null;
        }
        double bootStart = EditorApplication.timeSinceStartup;
        while (!FpsGame.Ready)
        {
            n++;
            if (EditorApplication.timeSinceStartup - bootStart > 900.0)
            { Debug.LogWarning("SHOTS: the game never finished booting (900 s)"); yield break; }
            yield return null;
        }
        if (game == null) game = Object.FindFirstObjectByType<FpsGame>();
        if (game == null) { Debug.LogWarning("SHOTS: no game"); yield break; }
        try { game.CapPlay(); } catch (System.Exception e) { Debug.LogWarning("SHOTS: play " + One(e)); }
        foreach (var f in Frames(90)) yield return null;

        var cam = game.CapCam != null ? game.CapCam.GetComponent<Camera>() : null;
        if (cam == null) { Debug.LogWarning("SHOTS: no capture camera"); yield break; }

        const int FPS = 30, CW = 1280, CH = 720;
        const float SECONDS = 5f;
        int frames = (int)(FPS * SECONDS);
        int[] fireAt = { 6, 54, 108 };
        Directory.CreateDirectory("Shots/walk");
        int saved = Time.captureFramerate;
        Time.captureFramerate = FPS;
        var rt = new RenderTexture(CW, CH, 24, RenderTextureFormat.ARGB32);
        var tex = new Texture2D(CW, CH, TextureFormat.RGB24, false);
        game.CapPose(game.CapPlayerPos, game.CapYaw, -2f, 0f);
        Debug.Log("SHOTS: sound test, shots at frames " + fireAt[0] + "," + fireAt[1] + "," + fireAt[2]
                  + " of " + frames + " at " + FPS + " fps on " + Level.Name);
        for (int i = 0; i < frames; i++)
        {
            bool fire = System.Array.IndexOf(fireAt, i) >= 0;
            game.CapInput(true, false, 0f, fire);
            yield return null;
            try
            {
                cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt; RenderOverlayCameras(cam, rt);
                tex.ReadPixels(new Rect(0, 0, CW, CH), 0, 0); tex.Apply();
                cam.targetTexture = null; RenderTexture.active = null;
                File.WriteAllBytes("Shots/walk/f" + i.ToString("D4") + ".png", tex.EncodeToPNG());
            }
            catch (System.Exception e) { Debug.LogWarning("SHOTS: sound frame failed " + e.Message); }
        }
        game.CapInput(false, false, 0f, false);
        Time.captureFramerate = saved;
        Object.DestroyImmediate(tex);
        rt.Release();
        Debug.Log("SHOTS: sound test done, " + frames + " frames");
    }

    static IEnumerator EnvThenWalk()
    {
        var a = EnvPass();
        while (a.MoveNext()) yield return a.Current;
        var b = WalkPass();
        while (b.MoveNext()) yield return b.Current;
    }

    static IEnumerator EnvThenArms()
    {
        var a = EnvPass();
        while (a.MoveNext()) yield return a.Current;
        var b = ArmSwapPass();
        while (b.MoveNext()) yield return b.Current;
    }

    // the engine's own frame counter, read through the overlay the HUD uses
    static int DrawCallsNow
    {
        get
        {
            try
            {
                var t = typeof(PerfOverlay);
                var p = t.GetProperty("DrawCalls", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                if (p != null) return System.Convert.ToInt32(p.GetValue(null));
            }
            catch { }
            return -1;
        }
    }

    static IEnumerator EnvPass()
    {
        int n = 0;
        while (!Application.isPlaying)
        {
            n++;
            if (n > 1200) { Debug.LogWarning("SHOTS: play mode never started"); yield break; }
            yield return null;
        }
        double bootStart = EditorApplication.timeSinceStartup;
        while (!FpsGame.Ready)
        {
            n++;
            if (EditorApplication.timeSinceStartup - bootStart > 900.0)
            { Debug.LogWarning("SHOTS: the game never finished booting (900 s)"); yield break; }
            yield return null;
        }
        if (game == null) game = Object.FindFirstObjectByType<FpsGame>();
        if (game == null) { Debug.LogWarning("SHOTS: no game"); yield break; }

        string spec = Env("BLACKOUT_ENVSHOT", "");
        var parts = spec.Split(',');
        if (parts.Length < 7) { Debug.LogWarning("SHOTS: BLACKOUT_ENVSHOT needs px,py,pz,tx,ty,tz,fov, got '" + spec + "'"); yield break; }
        float[] v = new float[7];
        for (int i = 0; i < 7; i++)
        {
            if (!float.TryParse(parts[i].Trim(), System.Globalization.NumberStyles.Float,
                                System.Globalization.CultureInfo.InvariantCulture, out v[i]))
            { Debug.LogWarning("SHOTS: BLACKOUT_ENVSHOT field " + i + " is not a number: '" + parts[i] + "'"); yield break; }
        }
        Vector3 pos = new Vector3(v[0], v[1], v[2]);
        Vector3 target = new Vector3(v[3], v[4], v[5]);
        FpsSettings.fov = v[6];

        try { game.CapPlay(); } catch (System.Exception e) { Debug.LogWarning("SHOTS: play " + One(e)); }
        // THE MAP'S DETAIL LIVES IN ONE SHEET, AND THE QUALITY PRESET CAN HALVE IT. The low preset drops a
        // texture mip level (FpsSettings.texLimit), which turns a 2048 atlas into 1024 before a single wall
        // samples it - the frame then shows a quarter of the detail the sheet holds. A frame being judged
        // for its material is shot at the sheet's own size, and the change is logged so it cannot be silent.
        int mipBefore = QualitySettings.globalTextureMipmapLimit;
        QualitySettings.globalTextureMipmapLimit = 0;
        Debug.Log("SHOTS: env texture mip limit " + mipBefore + " -> 0");

        // THE GRAPHICS THE PLAYER ACTUALLY GETS. The enhance path is what builds the sky, the fog and the
        // post stack; with it off the frame is a black sky over flat lit walls, which is exactly what the
        // last two looked like.
        try { game.CapEnhance(true); } catch (System.Exception e) { Debug.LogWarning("SHOTS: enhance " + One(e)); }
        foreach (var f in Frames(90)) yield return null;

        var cam = game.CapCam != null ? game.CapCam.GetComponent<Camera>() : null;
        if (cam == null) { Debug.LogWarning("SHOTS: no capture camera"); yield break; }

        Vector3 d = target - pos;
        float flat = new Vector2(d.x, d.z).magnitude;
        float yawDeg = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        float pitchDeg = -Mathf.Atan2(d.y, Mathf.Max(0.0001f, flat)) * Mathf.Rad2Deg;

        game.CapInput(false, false, 0f, false);
        game.CapPose(pos, yawDeg, pitchDeg, 0f);
        // the field of view is applied by the game's own camera step, so it needs frames to land
        foreach (var f in Frames(45)) yield return null;

        // THE HEIGHT HAS TO BE THE ONE THAT WAS ASKED FOR. The body puts the eye a head above the floor,
        // so a pose dropped at y=1.7 came out at 3.32: the frame was shot from above a wall. The offset is
        // measured and taken back out of the body, twice, because the correction moves the floor under it.
        for (int hi = 0; hi < 3; hi++)
        {
            float dy = pos.y - cam.transform.position.y;
            if (Mathf.Abs(dy) < 0.02f) break;
            game.CapPose(new Vector3(pos.x, pos.y + dy, pos.z), yawDeg, pitchDeg, 0f);
            foreach (var fh in Frames(20)) yield return null;
            Debug.Log("SHOTS: env height pass " + hi + " wanted " + pos.y.ToString("F2") + " got " + cam.transform.position.y.ToString("F2"));
        }

        // NIGHT OFF AFTER PLAY, NOT BEFORE: the game sets its own night when it starts, so the toggle has to
        // happen once the world is running or it is simply overwritten.
        for (int ni = 0; ni < 3 && FpsGame.NightFxOn; ni++)
        {
            try { FpsGame.ToggleNightFx(); } catch (System.Exception e) { Debug.LogWarning("SHOTS: night toggle " + One(e)); }
            foreach (var fn in Frames(20)) yield return null;
        }
        Debug.Log("SHOTS: env night after toggles " + FpsGame.NightFxOn);

        // A MAP FRAME IS THE MAP. Anything closer than a metre and a half to the lens is the player's own
        // body or the weapon in his hands, and either one covers the street the map team wants to compare.
        // Whatever gets hidden is named in the log, so the frame cannot quietly lose something that matters.
        var hidden = new List<Renderer>();
        var hiddenNames = new List<string>();
        try
        {
            foreach (var r0 in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (r0 == null || !r0.enabled) continue;
                // five metres, not one and a half: the rifle sits 1.7 m from the lens and stayed in frame
                if (Vector3.Distance(r0.bounds.center, cam.transform.position) > 5f) continue;
                hidden.Add(r0); hiddenNames.Add(r0.name);
                r0.enabled = false;
            }
        }
        catch (System.Exception e) { Debug.LogWarning("SHOTS: env hide failed " + One(e)); }

        // WHAT IS ACTUALLY IN FRONT OF THE LENS. A frame that is one flat colour can come from a surface the
        // map drew on purpose, from a fallback material, or from something that is not the map at all, and
        // the picture cannot tell them apart. This names the renderers and materials within twelve metres,
        // so the next frame comes with the answer instead of another guess.
        try
        {
            var nearList = new List<KeyValuePair<float, Renderer>>();
            foreach (var r4 in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (r4 == null || !r4.enabled) continue;
                float dd = Vector3.Distance(r4.bounds.ClosestPoint(cam.transform.position), cam.transform.position);
                if (dd <= 12f) nearList.Add(new KeyValuePair<float, Renderer>(dd, r4));
            }
            nearList.Sort((a, b) => a.Key.CompareTo(b.Key));
            for (int i = 0; i < nearList.Count && i < 8; i++)
            {
                var rr = nearList[i].Value;
                var mm = rr.sharedMaterial;
                Debug.Log("SHOTS: env surf " + i + " " + rr.name + " " + nearList[i].Key.ToString("F2") + "m mat "
                          + (mm != null ? mm.name : "NULL") + " shader " + (mm != null && mm.shader != null ? mm.shader.name : "NULL")
                          + " inside " + (rr.bounds.Contains(cam.transform.position) ? "yes" : "no"));
            }
        }
        catch (System.Exception e) { Debug.LogWarning("SHOTS: env surf failed " + One(e)); }

        Vector3 real = game.CapPlayerPos;
        Debug.Log("SHOTS: env hid " + hidden.Count + " near renderer(s): " + string.Join(",", hiddenNames.ToArray()));

        // WHAT IS ACTUALLY IN FRONT OF THE LENS. Two frames in a row came back with a black mass across the
        // middle and no way to say what it was, so the pass now names the first thing the ray hits and the
        // nearest geometry, and prints the light the frame is being lit by.
        try
        {
            RaycastHit hit;
            if (Physics.Raycast(new Ray(cam.transform.position, cam.transform.forward), out hit, 200f))
                Debug.Log("SHOTS: env ray hit " + hit.collider.name + " at " + hit.distance.ToString("F2") + " m");
            else Debug.Log("SHOTS: env ray hit nothing in 200 m");
            var near = new List<string>();
            foreach (var r0 in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (r0 == null || !r0.enabled) continue;
                float d0 = Vector3.Distance(r0.bounds.center, cam.transform.position);
                if (d0 > 8f) continue;
                near.Add(r0.name + "@" + d0.ToString("F1"));
            }
            near.Sort();
            Debug.Log("SHOTS: env near " + near.Count + ": " + string.Join(",", near.ToArray()));
            Light sun = null;
            foreach (var l0 in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l0.type == LightType.Directional) { sun = l0; break; }
            Debug.Log("SHOTS: env light sun " + (sun != null ? sun.intensity.ToString("F2") + " shadow " + sun.shadows.ToString() : "none")
                      + " ambient " + RenderSettings.ambientLight.ToString() + " night " + FpsGame.NightFxOn
                      + " camY " + cam.transform.position.y.ToString("F2"));
            // THE DRAW CALLS THE ENGINE ACTUALLY ISSUED for this camera, which is the number the atlas has
            // to move: the preview renderer's count is not evidence about the game.
            try
            {
                int total = 0;
                foreach (var rr2 in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None)) if (rr2 != null && rr2.enabled) total++;
                Debug.Log("SHOTS: env draw census renderers " + total + " tris " + PerfOverlay.Triangles
                          + " drawcalls " + DrawCallsNow + " shadow " + QualitySettings.shadowDistance.ToString("F0"));
            }
            catch (System.Exception e) { Debug.LogWarning("SHOTS: env census " + One(e)); }
            // THE CLOSEST SURFACE BY ITS OWN BOUNDS, not by the centre of a 32 m batch group: a wall a metre
            // away can belong to a group whose centre is fifteen metres off, which is why the near list came
            // back empty on a frame that was clearly looking at a wall.
            try
            {
                var best = new List<string>();
                var scored = new List<KeyValuePair<float, Renderer>>();
                foreach (var r3 in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                {
                    if (r3 == null || !r3.enabled) continue;
                    scored.Add(new KeyValuePair<float, Renderer>(Vector3.Distance(r3.bounds.ClosestPoint(cam.transform.position), cam.transform.position), r3));
                }
                scored.Sort((a, b) => a.Key.CompareTo(b.Key));
                for (int i = 0; i < scored.Count && i < 5; i++)
                {
                    var r4 = scored[i].Value;
                    var m4 = r4.sharedMaterial;
                    string uv2 = "no uv2";
                    var mf4 = r4.GetComponent<MeshFilter>();
                    if (mf4 != null && mf4.sharedMesh != null && mf4.sharedMesh.uv2 != null && mf4.sharedMesh.uv2.Length > 0) uv2 = "uv2 " + mf4.sharedMesh.uv2.Length;
                    best.Add(r4.name + "@" + scored[i].Key.ToString("F1") + "[" + (m4 != null ? m4.shader.name : "no mat") + " " + uv2 + "]");
                }
                Debug.Log("SHOTS: env closest " + string.Join(", ", best.ToArray()));
                // WHAT THE SHADER WILL ACTUALLY SAMPLE. A uniform colour over a whole street is either the
                // wrong rectangle in UV2 or no rectangle at all, and this says which.
                for (int i5 = 0; i5 < scored.Count && i5 < 1; i5++)
                {
                    var mf5 = scored[i5].Value.GetComponent<MeshFilter>();
                    if (mf5 == null || mf5.sharedMesh == null) continue;
                    var me5 = mf5.sharedMesh;
                    string uv25 = (me5.uv2 != null && me5.uv2.Length > 0) ? me5.uv2[0].ToString() : "none";
                    string col5 = (me5.colors != null && me5.colors.Length > 0) ? me5.colors[0].ToString() : "none";
                    string uv5 = (me5.uv != null && me5.uv.Length > 0) ? me5.uv[0].ToString() : "none";
                    Debug.Log("SHOTS: env mesh verts " + me5.vertexCount + " uv " + uv5 + " uv2 " + uv25
                              + " color " + col5 + " submeshes " + me5.subMeshCount);
                }
                Debug.Log("SHOTS: env atlas active " + MapKit.AtlasActive + " groups " + MapKit.AtlasGroups);
                Debug.Log("SHOTS: env " + MapKit.AtlasReport());
            }
            catch (System.Exception e) { Debug.LogWarning("SHOTS: env closest probe " + One(e)); }
            Debug.Log("SHOTS: env sky " + (RenderSettings.skybox != null ? RenderSettings.skybox.name : "NONE")
                      + " clear " + cam.clearFlags.ToString() + " fog " + RenderSettings.fog
                      + " enhance " + FpsGame.EnhanceOn);
            // WHAT THE WALL IS ACTUALLY MADE OF. A flat white wall is either a placeholder material or a
            // texture that never loaded, and the two need different fixes.
            RaycastHit hitM;
            if (Physics.Raycast(new Ray(cam.transform.position, cam.transform.forward), out hitM, 200f))
            {
                var rr = hitM.collider.GetComponent<Renderer>();
                if (rr != null && rr.sharedMaterial != null)
                {
                    var mm = rr.sharedMaterial;
                    // named texName: `tex` is the capture's own texture, declared further down
                    string texName = "none";
                    if (mm.HasProperty("_MainTex") && mm.mainTexture != null) texName = mm.mainTexture.name + " " + mm.mainTexture.width + "x" + mm.mainTexture.height;
                    if (mm.HasProperty("_BaseMap") && mm.GetTexture("_BaseMap") != null) texName = mm.GetTexture("_BaseMap").name;
                    Debug.Log("SHOTS: env wall " + rr.name + " mat " + mm.name + " shader " + mm.shader.name
                              + " tex " + texName + " color " + (mm.HasProperty("_Color") ? mm.color.ToString() : "?"));
                }
            }
        }
        catch (System.Exception e) { Debug.LogWarning("SHOTS: env probe failed " + One(e)); }
        Debug.Log("SHOTS: env frame map " + Level.Name + " asked " + pos.ToString("F2") + " -> " + target.ToString("F2")
                  + " fov " + FpsSettings.fov.ToString("F0") + " | real " + real.ToString("F2")
                  + " camfov " + (cam != null ? cam.fieldOfView.ToString("F1") : "?")
                  + " yaw " + yawDeg.ToString("F2") + " pitch " + pitchDeg.ToString("F2"));

        const int CW = 1920, CH = 1080;
        Directory.CreateDirectory("Shots/arms");
        var rt = new RenderTexture(CW, CH, 24, RenderTextureFormat.ARGB32);
        var tex = new Texture2D(CW, CH, TextureFormat.RGB24, false);
        string name = "env_" + (Level.Name ?? "map").ToLowerInvariant().Replace(" ", "_");
        // TWICE, DAY FIRST. The map team compares against their own renderer and I do not know which lighting
        // theirs uses, so both come out of the same camera in the same run. The day frame is the engine's own
        // and nothing is added to it, because that is the frame whose colours can be compared; the night frame
        // gets the same fill light the arm pass uses, or it is a black rectangle.
        if (FpsGame.NightFxOn) { try { FpsGame.ToggleNightFx(); } catch (System.Exception e) { Debug.LogWarning("SHOTS: night toggle " + One(e)); } }
        foreach (var f0 in Frames(30)) yield return null;
        try
        {
            // THE WORLD CAMERA ONLY. RenderOverlayCameras draws the viewmodel camera on top, and that is
            // the black mass that sat across the middle of the last two frames: the rifle and the hands.
            cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, CW, CH), 0, 0); tex.Apply();
            cam.targetTexture = null; RenderTexture.active = null;
            File.WriteAllBytes("Shots/arms/" + name + "_day.png", tex.EncodeToPNG());
            Debug.Log("SHOTS: env frame written " + name + "_day.png");
        }
        catch (System.Exception e) { Debug.LogWarning("SHOTS: env frame failed " + e.Message); }

        Light fill2 = null;
        Color amb2 = RenderSettings.ambientLight;
        try
        {
            FpsGame.ToggleNightFx();
            var fillGo2 = new GameObject("EnvFill");
            fillGo2.transform.SetParent(cam.transform, false);
            fillGo2.transform.localPosition = new Vector3(0.5f, -0.3f, 0.4f);
            fill2 = fillGo2.AddComponent<Light>();
            fill2.type = LightType.Point; fill2.range = 45f; fill2.intensity = 0.55f;
            fill2.color = new Color(0.86f, 0.89f, 1f); fill2.shadows = LightShadows.None;
            RenderSettings.ambientLight = new Color(0.17f, 0.18f, 0.22f);
        }
        catch (System.Exception e) { Debug.LogWarning("SHOTS: env fill " + One(e)); }
        foreach (var f1 in Frames(30)) yield return null;
        try
        {
            cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, CW, CH), 0, 0); tex.Apply();
            cam.targetTexture = null; RenderTexture.active = null;
            File.WriteAllBytes("Shots/arms/" + name + "_night.png", tex.EncodeToPNG());
            Debug.Log("SHOTS: env frame written " + name + "_night.png");
        }
        catch (System.Exception e) { Debug.LogWarning("SHOTS: env night frame failed " + e.Message); }
        try { if (fill2 != null) Object.DestroyImmediate(fill2.gameObject); RenderSettings.ambientLight = amb2; } catch { }
        foreach (var r1 in hidden) if (r1 != null) r1.enabled = true;
        Object.DestroyImmediate(tex);
        rt.Release();
        game.CapInput(false, false, 0f, false);
        Debug.Log("SHOTS: env pass done");
    }

    static IEnumerator WalkPass()
    {
        int n = 0;
        while (!Application.isPlaying)
        {
            n++;
            if (n > 1200) { Debug.LogWarning("SHOTS: play mode never started"); yield break; }
            yield return null;
        }
        // THE BOOT IS WAITED ON BY THE CLOCK, NOT BY A FRAME COUNT. Software GL spends its time in the city
        // shader stage, where a "frame" can be a second long and a count of them says nothing about how long
        // the boot still needs: the first capture after the hands model started importing sat in that stage
        // and the frame limit expired while the game was still working.
        double bootStart = EditorApplication.timeSinceStartup;
        while (!FpsGame.Ready)
        {
            n++;
            if (EditorApplication.timeSinceStartup - bootStart > 900.0)
            {
                Debug.LogWarning("SHOTS: the game never finished booting (900 s, frames=" + n + ")");
                yield break;
            }
            yield return null;
        }
        if (game == null) game = Object.FindFirstObjectByType<FpsGame>();
        if (game == null) { Debug.LogWarning("SHOTS: no game"); yield break; }

        // night, as the story has it: the map's own lights, the night pass on
        try { if (!FpsGame.NightFxOn) FpsGame.ToggleNightFx(); } catch (System.Exception e) { Debug.LogWarning("SHOTS: night " + One(e)); }
        try { game.CapPlay(); } catch (System.Exception e) { Debug.LogWarning("SHOTS: play " + One(e)); }
        foreach (var f in Frames(75)) yield return null;

        var cam = game.CapCam != null ? game.CapCam.GetComponent<Camera>() : null;
        if (cam == null) { Debug.LogWarning("SHOTS: no capture camera"); yield break; }

        // THE PICTURE HAS TO BE LEGIBLE. Night in this game is dark on purpose, but a frame nobody can read
        // is not evidence of anything: a fill light rides on the capture camera and the ambient is raised
        // for the length of this pass only, then both are put back. None of it is in the game.
        Light fill = null, fillBack = null;
        Color ambientWas = RenderSettings.ambientLight;
        try
        {
            var fillGo = new GameObject("CaptureFill");
            fillGo.transform.SetParent(cam.transform, false);
            fillGo.transform.localPosition = new Vector3(0.5f, -0.3f, 0.4f);
            fill = fillGo.AddComponent<Light>();
            // A gentle fill, not a floodlight: at 3.4 the first attempt blew the whole frame white, including
            // the viewmodel, which is the thing the still exists to show.
            fill.type = LightType.Point;
            fill.range = 60f;
            // RAISED. At 0.55 the last four runs came back at a mean of 9 to 11 out of 255 - a black frame
            // with a rifle in it, which cannot answer "is the world still readable around the weapon". This
            // is a capture-only lamp on the capture camera, it never ships, and the frame is described as
            // capture-lit when it is shown.
            fill.intensity = 0.9f;
            fill.color = new Color(0.86f, 0.89f, 1f);
            fill.shadows = LightShadows.None;
            // a second, warmer lamp from behind and above so the street wall behind the weapon is not a
            // silhouette: the point of these frames is what the player sees around the gun, not the gun alone
            var backGo = new GameObject("CaptureFillBack");
            backGo.transform.SetParent(cam.transform, false);
            backGo.transform.localPosition = new Vector3(-0.4f, 0.5f, -0.6f);
            var back = backGo.AddComponent<Light>();
            fillBack = back;
            back.type = LightType.Point;
            back.range = 70f;
            back.intensity = 0.55f;
            back.color = new Color(1f, 0.93f, 0.84f);
            back.shadows = LightShadows.None;
            RenderSettings.ambientLight = new Color(0.19f, 0.20f, 0.23f);
            Debug.Log("SHOTS: capture fill on, ambient raised for the capture only");
        }
        catch (System.Exception e) { Debug.LogWarning("SHOTS: capture fill failed " + One(e)); }

        // THE WALK PASS RUNS AT THE FOV THE PHONE SHIPS WITH. An earlier capture pass leaves FpsSettings.fov
        // at 55, which puts the viewmodel camera at 40 degrees; the game's default setting is 65, which puts
        // it at 50. PinAkm scales the rig's distance by tan(32.5)/tan(fov/2) to hold its size steady, so the
        // same placement lands 0.96 m from the eye at 40 and 0.75 m at 50 - the weapon is about 28 per cent
        // bigger on his phone than in any frame this pass has produced. A still that does not match the
        // phone cannot be used to judge placement.
        // THE FILL OFF FOR THE WHOLE PASS. Every frame this morning was lit by a lamp the player never has,
        // which is why the arms came out white and the walls came out pale. From here the pass records what
        // the game gives the player, and the grade comparison below is only honest because of it.
        if (fill != null) fill.enabled = false;
        if (fillBack != null) fillBack.enabled = false;
        // THE GRADE, THREE WAYS, FROM THE SAME CAMERA. One frame with the LUT at full strength, one with it
        // off entirely so the map shows its own colour, one with the same warm lean at a third so the mood
        // stays and the hue survives. Same pose, same time of day, same frame size, one after the other.
        // NO try BLOCK ANYWHERE NEAR A yield. An iterator cannot yield inside a try that has a catch, and
        // that rule has now cost this project three runs - so the three frames are taken with no yields at
        // all, straight after the grade is set, because Still renders on the spot.
        MetroGrade.SetGrade(1.0f, -12f);
        Still(cam, 1920, 1080, "Builds/shots/grade_asis.png");
        MetroGrade.SetGrade(0f, 0f);
        Still(cam, 1920, 1080, "Builds/shots/grade_off.png");
        MetroGrade.SetGrade(0.35f, -2f);
        Still(cam, 1920, 1080, "Builds/shots/grade_lean.png");
        // AND THE WHOLE POST STACK OFF, because the map carries real tints at draw time and none of them
        // reach the frame. If colour appears here, post is eating it. If it does not, the colour never
        // reaches the pixel and the fault is in the material or the light.
        MetroGrade.SetPost(false);
        Still(cam, 1920, 1080, "Builds/shots/post_off.png");
        MetroGrade.SetPost(true);
        // AND WITH POST ON BUT THE LUT NEVER HANDED OVER. The contribution switch did nothing, so this is
        // the same question asked in the only way the package cannot ignore.
        MetroGrade.LutOn = false;
        MetroGrade.SetGrade(1.0f, -12f);
        Still(cam, 1920, 1080, "Builds/shots/lut_none.png");
        MetroGrade.LutOn = true;
        // AND WITH THE GRADE ON BUT CONTRAST FLAT. The LUT was not it - the frame with the LUT never handed
        // over has the same zero coloured pixels as the one with it at zero contribution - so the next
        // suspect is the one number in this grade that is not a modest adjustment.
        MetroGrade.SetContrast(0f);
        Still(cam, 1920, 1080, "Builds/shots/contrast_flat.png");
        MetroGrade.SetContrast(16f);
        // AND WITH THE THREE WHEELS NEUTRAL. Contrast was not it either, so the next suspect is the lift -
        // a warm colour added to every pixel, blacks included, which is what turns a coloured wall into a
        // brown-grey one.
        MetroGrade.SetWheelsNeutral(true);
        Still(cam, 1920, 1080, "Builds/shots/wheels_neutral.png");
        MetroGrade.SetWheelsNeutral(false);
        Debug.Log("SHOTS: grade frames written asis off lean postoff");
        // the wet street, before the first frame of the clip is recorded
        try { game.CapWetNight(); }
        catch (System.Exception e) { Debug.LogWarning("SHOTS: wet night failed " + One(e)); }
        int fovWas = Mathf.RoundToInt(FpsSettings.fov);
        FpsSettings.fov = 65f;
        Debug.Log("SHOTS: walk pass at the shipped fov " + FpsSettings.fov.ToString("F0") + " (viewmodel "
                  + Mathf.Clamp(FpsSettings.fov - 15f, 40f, 100f).ToString("F0") + "), capture had it at "
                  + fovWas.ToString("F0"));
        // SIX SECONDS AT 1080P, because that is what the trailer asked for. Under software GL a frame costs
        // about a second, so this is roughly three minutes of wall clock in the clip alone - affordable once,
        // which is why the resolution and the length move together rather than in two runs.
        const int FPS = 30, SECONDS = 6, CW = 1920, CH = 1080;
        Directory.CreateDirectory("Shots/walk");
        int saved = Time.captureFramerate;
        Time.captureFramerate = FPS;
        var rt = new RenderTexture(CW, CH, 24, RenderTextureFormat.ARGB32);
        var tex = new Texture2D(CW, CH, TextureFormat.RGB24, false);
        float yaw0 = game.CapYaw;
        int written = 0;

        for (int i = 0; i < FPS * SECONDS; i++)
        {
            float t = i / (float)FPS;
            // walking forward with a slow look across the room, which is what a player does in a station
            game.CapInput(true, true, 0f, false);
            game.CapLook(yaw0 + Mathf.Sin(t * 0.55f) * 14f, 2f - t * 1.2f);
            yield return null;
            try
            {
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                RenderOverlayCameras(cam, rt);
                tex.ReadPixels(new Rect(0, 0, CW, CH), 0, 0);
                tex.Apply();
                cam.targetTexture = null;
                RenderTexture.active = null;
                File.WriteAllBytes("Shots/walk/f" + written.ToString("D4") + ".png", tex.EncodeToPNG());
                written++;
            }
            catch (System.Exception e) { Debug.LogWarning("SHOTS: walk frame failed " + e.Message); }
        }
        game.CapInput(false, false, 0f, false);
        Debug.Log("SHOTS: walk wrote " + written + " frames at " + FPS + " fps on " + Level.Name);

        // FOUR STILLS OF THE RIFLE IN THE STREET, because that is how he wants to see it: the weapon and
        // the grip inside the map, from the gameplay camera, not against the lab's grey wall. Hip, aimed,
        // the moment of firing with the kick in it, and the weapon back at centre afterwards.
        string[] tags = { "rifle hip", "rifle ads", "rifle fire", "rifle return" };
        float[] adsAt = { 0f, 1f, 1f, 1f };
        int[] waitFrames = { 40, 40, 3, 24 };
        bool[] fireAt = { false, false, true, false };
        for (int pi = 0; pi < tags.Length; pi++)
        {
            game.CapInput(true, false, adsAt[pi], fireAt[pi]);
            game.CapPose(game.CapPlayerPos, yaw0, -4f, adsAt[pi]);
            // long enough for the field of view to settle; the firing frame is deliberately short, because
            // the point of it is the kick and the kick is gone in a third of a second
            foreach (var f in Frames(waitFrames[pi])) yield return null;
            MeasureViewmodel(tags[pi], cam);
            try
            {
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                RenderOverlayCameras(cam, rt);
                tex.ReadPixels(new Rect(0, 0, CW, CH), 0, 0);
                tex.Apply();
                cam.targetTexture = null;
                RenderTexture.active = null;
                File.WriteAllBytes("Shots/walk/" + (pi == 0 ? "rifle_hip" : pi == 1 ? "rifle_ads" : pi == 2 ? "rifle_fire" : "rifle_return") + ".png", tex.EncodeToPNG());
                Debug.Log("SHOTS: " + tags[pi] + " still written on " + Level.Name);
            }
            catch (System.Exception e) { Debug.LogWarning("SHOTS: " + tags[pi] + " still failed " + e.Message); }
            if (fireAt[pi]) game.CapInput(true, false, adsAt[pi], false);
        }
        game.CapInput(false, false, 0f, false);

        // THE FOUR CANDIDATE FRAMINGS, photographed in the same street from the same camera, hip and aimed,
        // so the placement is chosen from pictures instead of guessed. CapWeaponPose is the one switch that
        // moves the rig, turns it and scales it; -1 puts it back. This lives in the walk pass because that
        // is the pass this workflow actually runs - the same block in the long sequence never executes here.
        // AND AT A PHONE'S SHAPE, not sixteen by nine: Unity keeps the vertical fov, so on a tall screen the
        // horizontal field narrows and a weapon at a fixed angle off the axis sits further out and fills more
        // of the width. One extra hip still per candidate at 1080x2400 is the frame he actually sees.
        const int PW = 1080, PH = 2400;
        var rtPhone = new RenderTexture(PW, PH, 24, RenderTextureFormat.ARGB32);
        var texPhone = new Texture2D(PW, PH, TextureFormat.RGB24, false);
        for (int v = 0; v < 4; v++)
        {
            try { game.CapWeaponPose(v); } catch (System.Exception e) { Debug.LogWarning("SHOTS: weapon pose " + One(e)); }
            for (int a = 0; a < 2; a++)
            {
                float adsV = a == 0 ? 0f : 1f;
                game.CapInput(true, false, adsV, false);
                game.CapPose(game.CapPlayerPos, yaw0, -4f, adsV);
                foreach (var f in Frames(10)) yield return null;
                try
                {
                    cam.targetTexture = rt;
                    cam.Render();
                    RenderTexture.active = rt;
                    RenderOverlayCameras(cam, rt);
                    tex.ReadPixels(new Rect(0, 0, CW, CH), 0, 0);
                    tex.Apply();
                    cam.targetTexture = null;
                    RenderTexture.active = null;
                    File.WriteAllBytes("Shots/walk/" + (a == 0 ? "60_wpose_v" : "61_wpose_v") + v + (a == 0 ? "_hip" : "_ads") + ".png", tex.EncodeToPNG());
                    Debug.Log("SHOTS: wpose v" + v + (a == 0 ? " hip" : " ads") + " written on " + Level.Name);
                }
                catch (System.Exception e) { Debug.LogWarning("SHOTS: wpose v" + v + " failed " + e.Message); }
                if (a == 0)
                {
                    try
                    {
                        cam.targetTexture = rtPhone;
                        cam.Render();
                        RenderTexture.active = rtPhone;
                        RenderOverlayCameras(cam, rtPhone);
                        texPhone.ReadPixels(new Rect(0, 0, PW, PH), 0, 0);
                        texPhone.Apply();
                        cam.targetTexture = null;
                        RenderTexture.active = null;
                        File.WriteAllBytes("Shots/walk/60_wpose_v" + v + "_hip_phone.png", texPhone.EncodeToPNG());
                        Debug.Log("SHOTS: wpose v" + v + " hip phone " + PW + "x" + PH + " written on " + Level.Name);
                    }
                    catch (System.Exception e) { Debug.LogWarning("SHOTS: wpose v" + v + " phone failed " + e.Message); }
                }
            }
        }
        // ONE FRAME WITH THE CAPTURE FILL OFF. The fill raises the ambient for its own stills, which is why
        // the arms come out white and the weapon disappears into them - and the white is a property of the
        // capture, not of the game. This is the frame the player actually sees, so it is the frame the
        // viewmodel has to be judged in.
        try
        {
            if (fill != null) Object.DestroyImmediate(fill.gameObject);
            if (fillBack != null) Object.DestroyImmediate(fillBack.gameObject);
            RenderSettings.ambientLight = ambientWas;
            Still(cam, 1080, 2400, "Builds/shots/game_fill_off.png");
            Debug.Log("SHOTS: game fill off still written, the weapon as the player sees it");
        }
        catch (System.Exception e) { Debug.LogWarning("SHOTS: game fill off still failed " + One(e)); }
        FpsSettings.fov = fovWas;
        try { game.CapWeaponPose(-1); } catch { }
        game.CapInput(false, false, 0f, false);

        Time.captureFramerate = saved;
        try
        {
            if (fill != null) Object.DestroyImmediate(fill.gameObject);
            if (fillBack != null) Object.DestroyImmediate(fillBack.gameObject);
            RenderSettings.ambientLight = ambientWas;
        }
        catch (System.Exception) { }
        Object.DestroyImmediate(tex);
        rt.Release();
        Debug.Log("SHOTS: walkthrough done");

        // ---- THE LOADOUT SCREEN, FROM THE ENGINE. It is IMGUI, so no camera renders it and a RenderTexture
        // cannot hold it: this grabs the backbuffer the frame actually drew.
        // IT IS NOT GATED ON AN ENV VAR ANY MORE. The first attempt gated it on BLACKOUT_LOADOUT=1, the
        // workflow passed that variable through, and the run still wrote no file and printed no line from
        // this block - so the variable was not reaching the editor and the gate was silently skipping the
        // shot. The pass is now unconditional: it runs after every other frame is already on disk, and it
        // cannot disturb them.
        Debug.Log("SHOTS: loadout block reached, BLACKOUT_LOADOUT=" +
            (System.Environment.GetEnvironmentVariable("BLACKOUT_LOADOUT") ?? "<unset>"));
        // THE PASS IS DRIVEN BY HAND, ONE MoveNext PER EDITOR UPDATE. `yield return <IEnumerator>` means
        // "run this coroutine" to Unity's own scheduler, but nothing here is a Unity coroutine: Tick calls
        // MoveNext on this enumerator itself, so a nested enumerator handed back that way is never stepped
        // and the shot silently never happened. The nested sequence has to be walked here, by hand.
        var loadoutSteps = LoadoutStill();
        while (loadoutSteps.MoveNext()) yield return loadoutSteps.Current;
    }


    // Open the loadout screen on the running game and take one frame of the real backbuffer.
    // THE SKETCHFAB PAIR, SHOT ON ITS OWN. Two separate files - the arms with a real two-bone chain per side
    // (Arm_1, Arm_2, Hand_1) and the AKM as its own object - wired with his WeaponGrip and HandWeaponLinker
    // as written. The weapon sits on a holder under the camera and the arms are pulled onto its two grips by
    // Animation Rigging, which is the arrangement his scripts expect.
    // THE CUSTOMISATION SCREEN, SHOT IN A WINDOW. IMGUI only exists in the window's backbuffer, so this
    // pass runs windowed in its own step with its own timeout, and the two frames it writes are the ones the
    // front-end line is blocked on: the swatch row, and the same screen with a different swatch selected so
    // the picture proves the row repaints the soldier and not just the ring.
    static IEnumerator FrontPass()
    {
        int n = 0;
        while (!Application.isPlaying)
        {
            n++;
            if (n > 1200) { Debug.LogWarning("SHOTS: front play mode never started"); yield break; }
            yield return null;
        }
        double boot = EditorApplication.timeSinceStartup;
        while (!FpsGame.Ready)
        {
            n++;
            if (EditorApplication.timeSinceStartup - boot > 420.0)
            { Debug.LogWarning("SHOTS: front the game never finished booting"); yield break; }
            yield return null;
        }
        if (game == null) game = Object.FindFirstObjectByType<FpsGame>();
        if (game == null) { Debug.LogWarning("SHOTS: front no game"); yield break; }
        Directory.CreateDirectory("Builds/shots");
        Debug.Log("SHOTS: front window " + Screen.width + "x" + Screen.height);

        try { game.CapFront(3); } catch (System.Exception e) { Debug.LogWarning("SHOTS: front CapFront " + One(e)); }
        foreach (var f in Frames(40)) yield return null;
        FrontShot("Builds/shots/front_customize.png");

        // THE SECOND SWATCH. The colour index is a private field on the front end, so it is moved by
        // reflection rather than by editing a file another line owns.
        try
        {
            var t = game.GetType();
            var fld = t.GetField("lookColor", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
            var colors = t.GetField("LookColors", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
            int count = 0;
            try { var arr = colors != null ? colors.GetValue(null) as System.Array : null; count = arr != null ? arr.Length : 0; } catch { }
            if (fld != null)
            {
                int cur = System.Convert.ToInt32(fld.GetValue(game));
                int next = count > 1 ? (cur + 1) % count : cur + 1;
                fld.SetValue(game, next);
                try { PlayerPrefs.SetInt("bl_look_color", next); } catch { }
                Debug.Log("SHOTS: front swatch " + cur + " -> " + next + " of " + count);
            }
            else Debug.LogWarning("SHOTS: front no lookColor field to move");
        }
        catch (System.Exception e) { Debug.LogWarning("SHOTS: front swatch failed " + One(e)); }
        foreach (var f in Frames(50)) yield return null;
        FrontShot("Builds/shots/front_customize_swatch2.png");
        Debug.Log("SHOTS: front pass done");
    }

    static void FrontShot(string path)
    {
        try
        {
            var shot = ScreenCapture.CaptureScreenshotAsTexture();
            if (shot != null)
            {
                File.WriteAllBytes(path, shot.EncodeToPNG());
                Debug.Log("SHOTS: front still " + path + " " + shot.width + "x" + shot.height);
                Object.DestroyImmediate(shot);
                return;
            }
            Debug.LogWarning("SHOTS: front still " + path + " returned nothing");
        }
        catch (System.Exception e) { Debug.LogWarning("SHOTS: front still " + path + " failed " + One(e)); }
    }

    // THE PAIR WITH NOTHING ELSE IN THE ROOM. Every still so far was judged inside the game, with a body, a
    // second weapon, a fill light and a rig owner in the same frame, and each of those was blamed in turn.
    // This pass takes them all away: it switches the game off, hides every renderer that is not part of the
    // pair, builds the pair on a plain camera at the origin, and shoots it twice - once as it is built and
    // once turned round - so the question of which end of the rifle faces the camera is answered by two
    // pictures of the same object in the same light instead of by an argument about a frame full of things.
    static IEnumerator PairPass()
    {
        int n = 0;
        while (!Application.isPlaying)
        {
            n++;
            if (n > 1200) { Debug.LogWarning("SHOTS: pair play mode never started"); yield break; }
            yield return null;
        }
        foreach (var f in Frames(30)) yield return null;

        // the game is switched off, not merely hidden: its Update poses weapons and lights
        int off = 0;
        foreach (var g in Object.FindObjectsByType<FpsGame>(FindObjectsSortMode.None))
        {
            if (g == null) continue;
            // A DISABLED COMPONENT STILL RUNS THE COROUTINE IT ALREADY STARTED. The game boot is a coroutine,
            // and it was still building its own viewmodel while this pass built another - which is how the
            // pair here got switched off three frames after it was made. Stopping the coroutines is what
            // actually stops the game.
            if (g.enabled) { g.enabled = false; off++; }
            g.StopAllCoroutines();
        }
        Debug.Log("SHOTS: pair game components switched off " + off + " and their coroutines stopped");

        var camGo = new GameObject("PairCam");
        camGo.transform.position = new Vector3(0f, 1.6f, 0f);
        camGo.transform.rotation = Quaternion.identity;
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.22f, 0.22f, 0.24f);
        cam.fieldOfView = 65f;
        cam.nearClipPlane = 0.01f;
        cam.farClipPlane = 100f;
        cam.cullingMask = ~0;

        SkFpsViewmodel vm = null;
        try
        {
            var go = new GameObject("PairViewmodel");
            vm = go.AddComponent<SkFpsViewmodel>();
            vm.AnimatorController = SkVmController();
            bool built = vm.Build(cam);
            Debug.Log("SHOTS: pair build " + built + " :: " + vm.Report);
        }
        catch (System.Exception e) { Debug.LogWarning("SHOTS: pair build failed " + One(e)); }
        // AND IT STAYS ON. Whatever is left of the game must not be able to switch this off mid-pass; the
        // root is asserted every frame of the settle, and the log says if it ever had to be put back.
        int restored = 0;
        for (int i = 0; i < 90; i++)
        {
            if (vm != null && vm.Root != null && !vm.Root.gameObject.activeSelf)
            { vm.Root.gameObject.SetActive(true); restored++; }
            yield return null;
        }
        Debug.Log("SHOTS: pair settle done, root put back " + restored + " times");

        // everything that is not the pair goes dark, so nothing else can be in the picture
        int hidden = 0;
        Transform pairRoot = vm != null && vm.Root != null ? vm.Root : null;
        if (pairRoot != null)
        {
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (r == null) continue;
                if (r.transform.IsChildOf(pairRoot)) continue;
                if (r.enabled) { r.enabled = false; hidden++; }
            }
        }
        Debug.Log("SHOTS: pair hid " + hidden + " renderers that are not part of it");

        if (vm != null && vm.Weapon != null)
        {
            // the pose is computed here, not left to the frame loop: in batchmode the loop barely ticks
            var solver = vm.Root != null ? vm.Root.GetComponent<SkTwoBoneSolve>() : null;
            if (solver != null)
            {
                for (int i = 0; i < 3; i++) { solver.Pose(); }
                Debug.Log("SHOTS: pair pose forced " + (solver != null));
            }
            else Debug.LogWarning("SHOTS: pair no solver on the root");
            // THE POSE MAY ALREADY EXIST IN THE ASSET. This arms model ships with an animation take; if that
            // take holds the hands on a weapon, then the grip does not need to be solved at all, it needs to
            // be played. The clips are sampled straight onto the hierarchy, no controller needed, and a still
            // is taken of each so the answer is a picture. No try block anywhere near a yield: an iterator
            // cannot yield inside a try that has a catch, which stopped two runs compiling today.
            var clips = Resources.LoadAll<AnimationClip>("Sketchfab/AkmViewmodel/arms");
            string clipNames = "";
            foreach (var c in clips) clipNames += c.name + " ";
            Debug.Log("SHOTS: pair arms clips " + clips.Length + " :: " + clipNames);
            for (int ci = 0; ci < clips.Length && ci < 4; ci++)
            {
                clips[ci].SampleAnimation(vm.Root.GetChild(0).gameObject, 0f);
                foreach (var f in Frames(2)) yield return null;
                Still(cam, 1080, 2400, "Builds/shots/pair_clip" + ci + ".png");
            }
            Debug.Log("SHOTS: pair as built weapon fwd in cam "
                      + (cam.transform.InverseTransformDirection(vm.Weapon.forward)).ToString("F3"));
            Still(cam, 1080, 2400, "Builds/shots/pair_phone.png");
            Still(cam, 1920, 1080, "Builds/shots/pair_wide.png");
            // AND THE SAME PAIR WITH THE ANIMATOR SWITCHED OFF. If the fingers close the moment the Animator
            // stops, the Animator was writing those bones after the curl every frame - which would explain
            // three attempts at the angle and the axis that all changed nothing on screen.
            // no try block around the wait: an iterator cannot yield inside a try that has a catch, which is
            // what stopped run 158 compiling
            var anims = vm.Root.GetComponentsInChildren<Animator>(true);
            int offA = 0;
            foreach (var a in anims) if (a != null && a.enabled) { a.enabled = false; offA++; }
            Debug.Log("SHOTS: pair animators switched off " + offA);
            foreach (var f in Frames(15)) yield return null;
            Still(cam, 1080, 2400, "Builds/shots/pair_noanim.png");
            foreach (var a in anims) if (a != null) a.enabled = true;
            // WHERE THE TWO HANDS ARE ALONG THE VIEW AXIS, which settles which end of the rifle is forward
            // without anyone having to read a silhouette: the left hand holds the handguard, which is in front
            // of the trigger hand, so if the left hand is further from the lens the muzzle is too.
            if (vm.Grip != null && vm.Grip.gripRight != null && vm.Grip.gripLeft != null)
                Debug.Log("SHOTS: pair grips in cam R " + cam.transform.InverseTransformPoint(vm.Grip.gripRight.position).ToString("F3")
                          + " L " + cam.transform.InverseTransformPoint(vm.Grip.gripLeft.position).ToString("F3"));
            // AND A SIDE VIEW, where which way the rifle faces is not a matter of reading foreshortening
            var sideGo = new GameObject("PairSideCam");
            sideGo.transform.position = cam.transform.position + cam.transform.right * 1.15f - cam.transform.up * 0.12f;
            sideGo.transform.LookAt(vm.Weapon.position);
            var sideCam = sideGo.AddComponent<Camera>();
            sideCam.clearFlags = CameraClearFlags.SolidColor;
            sideCam.backgroundColor = cam.backgroundColor;
            sideCam.fieldOfView = 50f;
            sideCam.nearClipPlane = 0.01f;
            Still(sideCam, 1080, 1080, "Builds/shots/pair_side.png");
            // AND THE OTHER SIDE, because the one question a single side view cannot answer is whether the
            // mesh is mirrored: an AK ejects and charges on its RIGHT, so the right side must show the port
            // and the lever and the left side must not. Two pictures, same distance, and the mirroring is
            // either there or it is not.
            var sideGoL = new GameObject("PairSideCamL");
            sideGoL.transform.position = cam.transform.position - cam.transform.right * 1.15f - cam.transform.up * 0.12f;
            sideGoL.transform.LookAt(vm.Weapon.position);
            var sideCamL = sideGoL.AddComponent<Camera>();
            sideCamL.clearFlags = CameraClearFlags.SolidColor;
            sideCamL.backgroundColor = cam.backgroundColor;
            sideCamL.fieldOfView = 50f;
            sideCamL.nearClipPlane = 0.01f;
            Still(sideCamL, 1080, 1080, "Builds/shots/pair_side_left.png");
            // AND THE HANDS CLOSE UP, from the same side, because the question the report has to answer is
            // whether the fingers curl around the grip and that cannot be read from a frame three metres of
            // arm away. One still per hand, framed on the grip the hand is supposed to be holding.
            if (vm.Grip != null && vm.Grip.gripRight != null && vm.Grip.gripLeft != null)
            {
                HandShot(cam, vm.Grip.gripRight.position, "Builds/shots/pair_handR.png");
                HandShot(cam, vm.Grip.gripLeft.position, "Builds/shots/pair_handL.png");
            }
            // MARKED ENDS. Reading a silhouette has now been wrong three times in one day, so the ends get
            // labelled: a red ball on the muzzle end and a blue ball on the stock end, placed from the same
            // barrel direction the grips are placed from. After this a frame cannot be misread - if the red
            // ball is nearer the arms than the blue one, the rifle is pointing at the shooter, and there is
            // nothing left to interpret.
            var markRed = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            var markBlue = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            markRed.transform.SetParent(vm.Weapon, false);
            markBlue.transform.SetParent(vm.Weapon, false);
            var b = new Bounds(vm.Weapon.position, Vector3.zero);
            foreach (var r in vm.Weapon.GetComponentsInChildren<Renderer>(true))
                if (r.enabled && r.gameObject != markRed && r.gameObject != markBlue) b.Encapsulate(r.bounds);
            Vector3 axisW = vm.Weapon.TransformDirection(vm.BarrelDir).normalized;
            float half = Vector3.Dot(b.extents, new Vector3(Mathf.Abs(axisW.x), Mathf.Abs(axisW.y), Mathf.Abs(axisW.z)));
            markRed.transform.position = b.center + axisW * half;
            markBlue.transform.position = b.center - axisW * half;
            markRed.transform.localScale = Vector3.one * 0.035f;
            markBlue.transform.localScale = Vector3.one * 0.035f;
            var mr = markRed.GetComponent<Renderer>(); var mb = markBlue.GetComponent<Renderer>();
            var shR = new Material(Shader.Find("Unlit/Color")); shR.color = Color.red; mr.sharedMaterial = shR;
            var shB = new Material(Shader.Find("Unlit/Color")); shB.color = Color.blue; mb.sharedMaterial = shB;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mb.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Debug.Log("SHOTS: pair marked muzzle red at " + cam.transform.InverseTransformPoint(markRed.transform.position).ToString("F3")
                      + " stock blue at " + cam.transform.InverseTransformPoint(markBlue.transform.position).ToString("F3")
                      + " barrel dir " + vm.BarrelDir.ToString("F3"));
            foreach (var f in Frames(2)) yield return null;
            Still(sideCam, 1080, 1080, "Builds/shots/pair_marked_side.png");
            Still(cam, 1080, 2400, "Builds/shots/pair_marked_phone.png");
            markRed.SetActive(false);
            markBlue.SetActive(false);
            // AND THE SAME PAIR TURNED ROUND, so the two pictures settle which end belongs at the camera.
            // The pin that holds the pose is switched off first, or it re-asserts the built rotation every
            // frame and the turned still comes out identical to the one before it - which is what happened
            // in the first pair run.
            vm.HoldLock = false;
            vm.Weapon.rotation = Quaternion.AngleAxis(180f, cam.transform.up) * vm.Weapon.rotation;
            foreach (var f in Frames(20)) yield return null;
            Debug.Log("SHOTS: pair turned weapon fwd in cam "
                      + (cam.transform.InverseTransformDirection(vm.Weapon.forward)).ToString("F3"));
            Still(cam, 1080, 2400, "Builds/shots/pair_turned_phone.png");
            Still(cam, 1920, 1080, "Builds/shots/pair_turned_wide.png");
        }
        Debug.Log("SHOTS: pair pass done");
    }

    // A CLOSE SIDE VIEW OF ONE HAND ON ITS GRIP. The camera sits to the side of the hand and looks at it,
    // so the fingers are seen across the grip rather than end on.
    static void HandShot(Camera cam, Vector3 target, string path)
    {
        try
        {
            var go = new GameObject("PairHandCam");
            go.transform.position = target + cam.transform.right * 0.40f + cam.transform.up * 0.04f
                                    - cam.transform.forward * 0.05f;
            go.transform.LookAt(target);
            var hc = go.AddComponent<Camera>();
            hc.clearFlags = CameraClearFlags.SolidColor;
            hc.backgroundColor = new Color(0.22f, 0.22f, 0.24f);
            hc.fieldOfView = 32f;
            hc.nearClipPlane = 0.01f;
            hc.farClipPlane = 20f;
            Still(hc, 1080, 1080, path);
        }
        catch (System.Exception e) { Debug.LogWarning("SHOTS: pair hand shot failed " + One(e)); }
    }

    static IEnumerator SkVmPass()
    {
        int n = 0;
        while (!Application.isPlaying)
        {
            n++;
            if (n > 1200) { Debug.LogWarning("SHOTS: skvm play mode never started"); yield break; }
            yield return null;
        }
        double boot = EditorApplication.timeSinceStartup;
        while (!FpsGame.Ready)
        {
            n++;
            if (EditorApplication.timeSinceStartup - boot > 900.0)
            { Debug.LogWarning("SHOTS: skvm the game never finished booting"); yield break; }
            yield return null;
        }
        if (game == null) game = Object.FindFirstObjectByType<FpsGame>();
        if (game == null) { Debug.LogWarning("SHOTS: skvm no game"); yield break; }

        Camera cam = null;
        try { cam = game.CapCam != null ? game.CapCam.GetComponent<Camera>() : null; } catch { }
        if (cam == null) { Debug.LogWarning("SHOTS: skvm no capture camera"); yield break; }

        try { game.CapPlay(); } catch (System.Exception e) { Debug.LogWarning("SHOTS: skvm CapPlay " + One(e)); }
        foreach (var f in Frames(90)) yield return null;

        Directory.CreateDirectory("Builds/shots");
        SkFpsViewmodel vm = null;
        try
        {
            var go = new GameObject("SkViewmodel");
            vm = go.AddComponent<SkFpsViewmodel>();
            // HIS COMPONENT READS THE ANIMATOR'S PARAMETER LIST IN AWAKE, AND THAT THROWS WHEN THE ARMS
            // HAVE NO CONTROLLER AT ALL. The controller is made here, in the editor, where an
            // AnimatorController can be built; the runtime class only assigns it.
            vm.AnimatorController = SkVmController();
            bool built = vm.Build(cam);
            Debug.Log("SHOTS: skvm build " + built + " :: " + vm.Report);
        }
        catch (System.Exception e) { Debug.LogWarning("SHOTS: skvm build failed " + One(e)); }
        // enough ticks for his weight blend to reach one before the still is taken
        foreach (var f in Frames(120)) yield return null;

        if (vm != null)
        {
            Debug.Log("SHOTS: skvm ready " + vm.Ready + " report " + vm.Report);
            // THE SAME FIVE NUMBERS THE GAME PRINTS, from the capture camera, in the same format, so the two
            // lines can be read side by side instead of compared through two different pictures.
            try { vm.FiveNumbers("capture"); }
            catch (System.Exception e) { Debug.LogWarning("SHOTS: skvm five capture failed " + One(e)); }
            // the numbers the frame is judged by, measured in the frame that is about to be taken
            try { vm.Measure(); } catch (System.Exception e) { Debug.LogWarning("SHOTS: skvm measure failed " + One(e)); }
            Still(cam, 1080, 2400, "Builds/shots/skvm_phone.png");
            Still(cam, 2400, 1080, "Builds/shots/skvm_wide.png");
        }
        // THE CUSTOMISATION SCREEN, FROM THE SAME RUN. Those screens are IMGUI and this launch is batchmode,
        // so the screenshot may come back empty; the log says which it was and nothing else is affected.
        try { game.CapFront(3); } catch (System.Exception e) { Debug.LogWarning("SHOTS: skvm CapFront " + One(e)); }
        foreach (var f in Frames(30)) yield return null;
        try
        {
            var shot = ScreenCapture.CaptureScreenshotAsTexture();
            if (shot != null)
            {
                File.WriteAllBytes("Builds/shots/front_customize.png", shot.EncodeToPNG());
                Debug.Log("SHOTS: customize " + shot.width + "x" + shot.height);
                Object.DestroyImmediate(shot);
            }
            else Debug.LogWarning("SHOTS: customize screenshot returned nothing, batchmode has no backbuffer");
        }
        catch (System.Exception e) { Debug.LogWarning("SHOTS: customize failed " + One(e)); }
        foreach (var f in Frames(20)) yield return null;
        Debug.Log("SHOTS: skvm pass done");
    }

    static RuntimeAnimatorController skVmController;
    static RuntimeAnimatorController SkVmController()
    {
        if (skVmController != null) return skVmController;
        try
        {
            const string path = "Assets/SkVmDummy.controller";
            skVmController = AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>(path);
            if (skVmController == null)
                skVmController = UnityEditor.Animations.AnimatorController.CreateAnimatorControllerAtPath(path);
            Debug.Log("SHOTS: skvm animator controller " + (skVmController != null ? "ready" : "NULL"));
        }
        catch (System.Exception e) { Debug.LogWarning("SHOTS: skvm animator controller failed " + One(e)); }
        return skVmController;
    }

    static void Still(Camera cam, int w, int h, string path)
    {
        try
        {
            // THE SAME PLACEMENT LANDS IN A DIFFERENT PART OF THE PICTURE WHEN THE ASPECT CHANGES. The
            // horizontal half angle at 16:9 is much wider than at 9:16, so an offset fixed in camera space
            // covers a different share of the frame in each still. The aspect, the field of view and the
            // projection's horizontal scale are printed for both, so the difference is measured instead of
            // argued about.
            // THE STILL IS TAKEN AT THE SHAPE IT CLAIMS. The camera kept the game aspect for both stills -
            // both logged aspect 1.333 - so a 1080x2400 still was a 4:3 projection squeezed into a tall
            // frame, and the wide still was the same picture stretched the other way. That is why the
            // weapon pointed two different ways in two stills of one frame, and why the framing was judged
            // against a distorted picture all night. The aspect is set for the render and restored after.
            float oldAspect = cam.aspect;
            cam.aspect = (float)w / h;
            Matrix4x4 pm = cam.projectionMatrix;
            Debug.Log("SHOTS: still " + path + " aspect " + cam.aspect.ToString("F3")
                      + " fov " + cam.fieldOfView.ToString("F2")
                      + " proj00 " + pm.m00.ToString("F3") + " proj11 " + pm.m11.ToString("F3")
                      + " cam euler " + cam.transform.eulerAngles.ToString("F1"));
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            RenderOverlayCameras(cam, rt);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            cam.targetTexture = null;
            RenderTexture.active = null;
            cam.aspect = oldAspect;
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Debug.Log("SHOTS: still " + path + " " + w + "x" + h);
            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(rt);
        }
        catch (System.Exception e) { Debug.LogWarning("SHOTS: still " + path + " failed " + One(e)); }
    }

    static IEnumerator LoadoutStill()
    {
        Directory.CreateDirectory("Builds/shots");
        try
        {
            var setState = typeof(FpsGame).GetMethod("SetState",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var stType = typeof(FpsGame).GetNestedType("St", System.Reflection.BindingFlags.NonPublic);
            if (setState == null || stType == null) { Debug.LogWarning("SHOTS: loadout - no SetState/St"); yield break; }
            var loadout = System.Enum.Parse(stType, "Loadout");
            setState.Invoke(game, new object[] { loadout });
            Debug.Log("SHOTS: loadout state set");
        }
        catch (System.Exception e) { Debug.LogWarning("SHOTS: loadout state failed " + One(e)); yield break; }
        for (int i = 0; i < 8; i++) yield return null;
        // THE SCREENSHOT HAS TO BE TAKEN TWO WAYS. ScreenCapture.CaptureScreenshot is an asynchronous
        // "write this at the end of the frame" request, and in a batchmode editor that request is dropped:
        // the last run logged "loadout state set" and then "MISSING". CaptureScreenshotAsTexture reads the
        // backbuffer there and then and hands back the pixels, which is the part that survives batchmode.
        string path = "Builds/shots/loadout.png";
        bool wrote = false;
        try
        {
            var shot = ScreenCapture.CaptureScreenshotAsTexture();
            if (shot != null)
            {
                var png = shot.EncodeToPNG();
                if (png != null && png.Length > 0) { File.WriteAllBytes(path, png); wrote = true; }
                Object.DestroyImmediate(shot);
            }
        }
        catch (System.Exception e) { Debug.LogWarning("SHOTS: loadout texture read failed " + One(e)); }
        Debug.Log("SHOTS: loadout texture path " + (wrote ? "wrote " + new FileInfo(path).Length + " bytes" : "wrote nothing"));
        if (!wrote)
        {
            ScreenCapture.CaptureScreenshot(path);
            for (int i = 0; i < 6; i++) yield return null;
        }
        Debug.Log("SHOTS: loadout still written " + (File.Exists(path) ? new FileInfo(path).Length + " bytes" : "MISSING"));
    }

    static IEnumerator VideoPass(Vector3 st, float yaw0)
    {
        const int FPS = 30;
        // HOW LONG THE CONTINUOUS PASS RUNS. Sixty seconds is 1800 frames and, with the editor now
        // opening a real window under xvfb, that is what pushed the capture past the job timeout.
        // BLACKOUT_WALK_SECONDS trims it for the passes that do not need motion (the loadout still is
        // one frame): 0 skips the pass entirely, and the loadout still at the end of the run still
        // happens. Anything the caller asks for is clamped to 0..60.
        int SECONDS = 60;
        var secEnv = System.Environment.GetEnvironmentVariable("BLACKOUT_WALK_SECONDS");
        if (!string.IsNullOrEmpty(secEnv) && int.TryParse(secEnv, out var secWanted))
            SECONDS = Mathf.Clamp(secWanted, 0, 60);
        if (SECONDS == 0)
        {
            Debug.Log("SHOTS: video pass skipped, BLACKOUT_WALK_SECONDS=0");
            yield break;
        }
        Directory.CreateDirectory("Shots/vid");
        game.CapWeapon(0);
        game.CapPose(st, yaw0, 0f, 0f);
        foreach (var f in Frames(10)) yield return null;
        var cam = game.CapCam != null ? game.CapCam.GetComponent<Camera>() : null;
        if (cam == null) { Debug.LogWarning("SHOTS: no camera for the video pass"); yield break; }
        int saved = Time.captureFramerate;
        Time.captureFramerate = FPS;
        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        int total = FPS * SECONDS, written = 0;
        int grenFrame = Mathf.RoundToInt(3.2f * FPS);
        int swapFrame = Mathf.RoundToInt(9.5f * FPS);
        int boomFrame = Mathf.RoundToInt(11.5f * FPS);
        float yawNow = yaw0, turnBase = 0f;
        bool turning = false, carFramed = false, boomed = false;
        for (int i = 0; i < total; i++)
        {
            float t = i / (float)FPS;
            bool ads = t >= 2.0f && t < 9.5f;
            bool fire = t >= 7.2f && t < 7.8f;
            bool forward = t < 11.0f;
            Vector3 midNow = game.CapMid();
            Vector3 cp = cam.transform.position;

            if (t >= 2.0f && t < 5.2f && midNow != Vector3.zero)
                yawNow = Mathf.MoveTowardsAngle(yawNow, YawTo(cp, midNow), 150f / FPS);
            else if (t >= 5.2f && t < 7.2f)
            {
                if (!turning) { turning = true; turnBase = yawNow; }
                yawNow = turnBase + 180f * (t - 5.2f) / 2f;
            }
            else if (t >= 11.0f && !carFramed)
            {
                Vector3 carPos = game.CapNearestCar(400f);
                if (carPos == Vector3.zero && game.CapSpawnCar()) carPos = game.CapNearestCar(400f);
                if (carPos != Vector3.zero)
                {
                    Vector3 off = new Vector3(0.72f, 0f, 0.69f).normalized * 6f + new Vector3(0.5f, 0f, -0.85f).normalized * 2.5f;
                    Vector3 camPos = carPos + off; camPos.y = carPos.y + 1.75f;
                    game.CapPose(camPos, YawTo(camPos, carPos), -7f, 0f);
                    yawNow = YawTo(camPos, carPos);
                    carFramed = true;
                    Debug.Log("SHOTS: framed a car at " + carPos.ToString("F1") + " from " + camPos.ToString("F1"));
                }
                else Debug.LogWarning("SHOTS: no car found to blow up");
            }

            if (i == grenFrame) { game.CapGrenade(); Debug.Log("SHOTS: grenade thrown"); }
            if (i == swapFrame) game.CapWeapon(1);
            if (i == boomFrame && carFramed && !boomed)
            {
                boomed = game.CapBoomNearestCar(400f);
                Debug.Log("SHOTS: car boom " + boomed);
            }

            game.CapInput(true, forward, ads ? 1f : 0f, fire);
            game.CapLook(yawNow, t >= 11.0f ? -7f : 0f);
            yield return null;
            try
            {
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                RenderOverlayCameras(cam, rt);
                tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                tex.Apply();
                cam.targetTexture = null;
                RenderTexture.active = null;
                File.WriteAllBytes("Shots/vid/f" + written.ToString("D4") + ".png", tex.EncodeToPNG());
                written++;
            }
            catch (System.Exception e) { Debug.LogWarning("SHOTS: video frame failed " + e.Message); }
        }
        game.CapInput(false, false, 0f, false);
        Time.captureFramerate = saved;
        Object.DestroyImmediate(tex);
        rt.Release();
        Debug.Log("SHOTS: video wrote " + written + " frames at " + FPS + " fps");
    }

    // One editor process, two passes: the stills that prove the hands and the weapon, then the
    // trailer. They share the cost of starting the game and building the map, which is most of what
    // a second process would pay for again.
    static IEnumerator ShotsThenTrailer()
    {
        var stills = Sequence();
        while (stills.MoveNext()) yield return stills.Current;
        var clip = TrailerPass();
        while (clip.MoveNext()) yield return clip.Current;
    }

    // ---------------------------------------------------------------- capture parameters
    // The job runs one editor process per pass, so everything a pass needs arrives in the environment:
    // which map, which route through it, how long, and which folder its frames go to.

    // THE VIEWMODEL HAS ITS OWN CAMERA NOW, AND A RENDERTEXTURE NEVER SEES IT. The ACR draws itself from a
    // second camera parented to the player camera at depth+1 with clear-flags Depth, which lands on the
    // screen - but every still here renders the player camera into a RenderTexture, and a RenderTexture
    // only holds the frames of the camera it is attached to. That is why the stills showed a street with
    // no weapon in it: not a broken viewmodel, a capture that could not photograph it. Every capture site
    // now renders the overlay cameras into the same texture, in depth order, before it reads the pixels.
    static void RenderOverlayCameras(Camera main, RenderTexture rt)
    {
        if (main == null || rt == null) return;
        try
        {
            var cams = main.GetComponentsInChildren<Camera>(true);
            System.Array.Sort(cams, (a, b) => a.depth.CompareTo(b.depth));
            foreach (var c in cams)
            {
                if (c == null || c == main || c.depth <= main.depth) continue;
                if (!c.enabled || !c.gameObject.activeInHierarchy) continue;
                var prev = c.targetTexture;
                c.targetTexture = rt;
                c.Render();
                c.targetTexture = prev;
            }
        }
        catch (System.Exception e) { Debug.LogWarning("SHOTS: overlay cameras " + One(e)); }
    }

    static string Env(string k, string dflt)
    {
        string v = System.Environment.GetEnvironmentVariable(k);
        return string.IsNullOrEmpty(v) ? dflt : v;
    }

    // Which map this pass films. An index or the name in Maps.All; a name that is not there leaves the
    // build's own choice alone and says so, instead of silently filming the wrong place.
    static void ApplyMapEnv()
    {
        string m = Env("BLACKOUT_CAPTURE_MAP", "");
        if (m.Length == 0) return;
        int idx = -1, n;
        if (int.TryParse(m, out n)) idx = n;
        else
            for (int i = 0; i < Maps.Count; i++)
                if (string.Equals(Maps.All[i].name, m, System.StringComparison.OrdinalIgnoreCase)) idx = i;
        if (idx < 0 || idx >= Maps.Count)
        {
            Debug.LogWarning("SHOTS: unknown map '" + m + "' in BLACKOUT_CAPTURE_MAP, staying on " + Level.Name);
            return;
        }
        Level.Index = idx;
        Debug.Log("SHOTS: map forced to " + Level.Name + " (" + idx + ") by BLACKOUT_CAPTURE_MAP");
    }

    // A route is a filter over the map's own navigation points, never a coordinate guessed from outside
    // the map: waypoints and spawn points are inside the playable space by construction, so a camera
    // following them cannot end up inside a wall. A route may override the camera height and pitch.
    static List<Vector3> RoutePath(string route, ref float height, out float pitch)
    {
        pitch = 0f;
        var wp = new List<Vector3>();
        var sp = new List<Vector3>();
        try { wp.AddRange(MapKit.Waypoints); } catch { }
        try { sp.AddRange(MapKit.Spawns); } catch { }
        var path = new List<Vector3>();
        switch ((route == null ? "all" : route.ToLowerInvariant()))
        {
            case "ground":
                foreach (var p in wp) if (p.y < 1.2f) path.Add(p);
                if (path.Count < 3) path.AddRange(wp);
                break;
            case "upper":
                foreach (var p in wp) if (p.y >= 2.5f) path.Add(p);
                if (path.Count < 3) foreach (var p in sp) if (p.y >= 2.5f) path.Add(p);
                if (path.Count < 3) path.AddRange(wp);
                break;
            case "inside":
                foreach (var p in sp) if (p.y >= 2.5f) path.Add(p);
                if (path.Count < 3) foreach (var p in wp) if (p.y >= 2.5f) path.Add(p);
                if (path.Count < 3) path.AddRange(sp);
                break;
            case "roof":
                float top = -1000f;
                foreach (var p in wp) top = Mathf.Max(top, p.y);
                foreach (var p in sp) top = Mathf.Max(top, p.y);
                foreach (var p in wp) if (p.y >= top - 1.5f) path.Add(p);
                foreach (var p in sp) if (p.y >= top - 1.5f) path.Add(p);
                break;
            case "above":
                path.AddRange(wp);
                height = 18f; pitch = -52f;
                break;
            case "start":
                try { path.Add(game.CapPlayerPos); } catch { }
                for (int i = 0; i < wp.Count && path.Count < 8; i++) path.Add(wp[i]);
                break;
            default:
                path.AddRange(wp);
                break;
        }
        var clean = new List<Vector3>();
        foreach (var p in path)
            if (clean.Count == 0 || Vector3.Distance(clean[clean.Count - 1], p) > 0.6f) clean.Add(p);
        return clean;
    }

    // The trailer: one continuous camera move through the map the build actually loaded, rendered at
    // 30 fps and written as numbered JPEGs the job turns into an MP4. No stills, no weapon in frame.
    // The route is the map's own waypoint list in the order the map built it, so nothing here is a
    // coordinate guessed from outside the map; if the list is empty the spawn points are used instead.
    static IEnumerator TrailerPass()
    {
        const int FPS = 30;
        int secs = 60;
        string es = Env("BLACKOUT_CAPTURE_SECS", Env("BLACKOUT_TRAILER_SECS", ""));
        int parsed;
        if (!string.IsNullOrEmpty(es) && int.TryParse(es, out parsed) && parsed >= 5) secs = parsed;
        string route = Env("BLACKOUT_CAPTURE_ROUTE", "all");
        string tag = Env("BLACKOUT_CAPTURE_PASS", "");
        string outDir = tag.Length > 0 ? "Shots/vid/" + tag : "Shots/vid";
        float camH = 0f, camPitch = 0f;
        var path = new List<Vector3>();
        try { path = RoutePath(route, ref camH, out camPitch); }
        catch (System.Exception e) { Debug.LogWarning("TRAILER: route failed " + One(e)); }
        bool openAir = route == "all" || route == "ground" || route == "above";
        Debug.Log("TRAILER: pass '" + (tag.Length > 0 ? tag : "default") + "', map " + Level.Name + ", route '" + route + "', "
            + path.Count + " points, " + secs + "s, camera " + (camH > 0f ? camH.ToString("F0") + " m up" : "eye height"));
        if (path.Count < 2) { Debug.LogWarning("TRAILER: not enough route points to move a camera along"); yield break; }
        var cum = new float[path.Count];
        for (int i = 1; i < path.Count; i++) cum[i] = cum[i - 1] + Vector3.Distance(path[i - 1], path[i]);
        float total = cum[cum.Length - 1];
        Debug.Log("TRAILER: route " + path.Count + " points, " + total.ToString("F1") + " m, " + secs + "s at " + FPS + " fps = " + (secs * FPS) + " frames");
        if (total < 5f) { Debug.LogWarning("TRAILER: route is only " + total.ToString("F1") + " m long, no move to film"); yield break; }

        try { game.CapWeapon(0); game.CapView(false); } catch (System.Exception e) { Debug.LogWarning("TRAILER: hide view " + One(e)); }
        Directory.CreateDirectory(outDir);
        var cam = game.CapCam != null ? game.CapCam.GetComponent<Camera>() : null;
        if (cam == null) { Debug.LogWarning("TRAILER: no camera"); yield break; }
        int saved = Time.captureFramerate;
        Time.captureFramerate = FPS;
        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        int frames = secs * FPS, written = 0;
        int grenFrame = Mathf.RoundToInt(secs * 0.35f * FPS);
        int boomFrame = Mathf.RoundToInt(secs * 0.72f * FPS);
        float walkEnd = secs * 0.66f;
        float yawNow = game.CapYaw, pitchNow = 0f;
        bool boomed = false, framed = false;
        for (int i = 0; i < frames; i++)
        {
            float t = i / (float)FPS;
            float d = Mathf.Clamp01(t / walkEnd) * total;
            Vector3 pos = TrailerAt(path, cum, d);
            Vector3 ahead = TrailerAt(path, cum, Mathf.Min(total, d + 6f));
            if ((ahead - pos).sqrMagnitude < 0.01f) ahead = pos + Vector3.forward;
            float dd = Mathf.Max(1f, Vector3.Distance(pos, ahead));
            float wantYaw = YawTo(pos, ahead);
            float wantPitch = Mathf.Atan2(ahead.y - pos.y, dd) * Mathf.Rad2Deg;
            if (i == grenFrame && openAir) { game.CapGrenade(); Debug.Log("TRAILER: grenade at " + t.ToString("F1") + "s"); }
            if (i == boomFrame && !boomed && openAir)
            {
                Vector3 carPos = game.CapNearestCar(400f);
                if (carPos == Vector3.zero && game.CapSpawnCar()) carPos = game.CapNearestCar(400f);
                if (carPos != Vector3.zero)
                {
                    Vector3 off = new Vector3(0.72f, 0f, 0.69f).normalized * 7f;
                    Vector3 cp = carPos + off; cp.y = carPos.y + 2.2f;
                    game.CapPose(cp, YawTo(cp, carPos), -8f, 0f);
                    yawNow = YawTo(cp, carPos); pitchNow = -8f; framed = true;
                    boomed = game.CapBoomNearestCar(400f);
                    Debug.Log("TRAILER: car framed at " + carPos.ToString("F1") + ", boom " + boomed);
                }
                else Debug.LogWarning("TRAILER: no car to blow up");
            }
            if (!framed)
            {
                yawNow = Mathf.MoveTowardsAngle(yawNow, wantYaw, 60f / FPS);
                pitchNow = Mathf.MoveTowards(pitchNow, camPitch != 0f ? camPitch : Mathf.Clamp(wantPitch, -20f, 20f), 30f / FPS);
                pos.y = camH > 0f ? pos.y + camH : Mathf.Max(pos.y + 1.62f, 1.7f);
                game.CapPose(pos, yawNow, pitchNow, 0f);
            }
            else
            {
                pitchNow = Mathf.MoveTowards(pitchNow, -10f, 6f / FPS);
                game.CapLook(yawNow, pitchNow);
            }
            game.CapInput(false, false, 0f, false);
            yield return null;
            try
            {
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                RenderOverlayCameras(cam, rt);
                tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                tex.Apply();
                cam.targetTexture = null;
                RenderTexture.active = null;
                File.WriteAllBytes(outDir + "/f" + written.ToString("D4") + ".png", tex.EncodeToPNG());
                written++;
            }
            catch (System.Exception e) { Debug.LogWarning("TRAILER: frame failed " + e.Message); }
        }
        Time.captureFramerate = saved;
        Object.DestroyImmediate(tex);
        rt.Release();
        Debug.Log("TRAILER: wrote " + written + " of " + frames + " frames at " + FPS + " fps");
    }

    // Position along the route at a distance, so the camera moves at a steady speed instead of
    // jumping from point to point wherever the map happened to space them.
    static Vector3 TrailerAt(List<Vector3> p, float[] cum, float d)
    {
        if (d <= 0f) return p[0];
        if (d >= cum[cum.Length - 1]) return p[p.Count - 1];
        int i = 1;
        while (i < cum.Length - 1 && cum[i] < d) i++;
        float seg = cum[i] - cum[i - 1];
        float k = seg > 0.0001f ? (d - cum[i - 1]) / seg : 0f;
        return Vector3.Lerp(p[i - 1], p[i], k);
    }

    // A few seconds of proof, no APK: find or spawn a car, frame it, blow it up, write frames the
    // workflow can encode. This exists so a car or encoder problem shows up in minutes instead of
    // after a forty minute build.
    static IEnumerator ProbePass()
    {
        foreach (var f in Frames(90)) yield return null;
        game.CapWeapon(0);
        game.CapPose(game.CapPlayerPos, game.CapYaw, 0f, 0f);
        foreach (var f in Frames(25)) yield return null;
        // the hands as they will actually be seen: hip and aiming, same camera as the game uses
        ShotPng("probe_hands_hip");
        game.CapPose(game.CapPlayerPos, game.CapYaw, 0f, 1f);
        foreach (var f in Frames(12)) yield return null;
        ShotPng("probe_hands_ads");
        game.CapPose(game.CapPlayerPos, game.CapYaw, 0f, 0f);
        foreach (var f in Frames(12)) yield return null;
        Vector3 carPos = game.CapNearestCar(400f);
        Debug.Log("PROBE: nearest car " + carPos.ToString("F1"));
        if (carPos == Vector3.zero) { game.CapSpawnCar(); carPos = game.CapNearestCar(400f); }
        if (carPos == Vector3.zero) { Debug.Log("PROBE: FAIL no car found or spawned"); Finish(2); yield break; }
        Vector3 off = new Vector3(0.72f, 0f, 0.69f).normalized * 6f + new Vector3(0.5f, 0f, -0.85f).normalized * 2.5f;
        Vector3 camPos = carPos + off; camPos.y = carPos.y + 1.75f;
        float yaw = YawTo(camPos, carPos);
        game.CapPose(camPos, yaw, -7f, 0f);
        foreach (var f in Frames(20)) yield return null;
        Debug.Log("PROBE: framed a car at " + carPos.ToString("F1") + " from " + camPos.ToString("F1"));
        Directory.CreateDirectory("Shots/vid");
        var cam = game.CapCam != null ? game.CapCam.GetComponent<Camera>() : null;
        if (cam == null) { Debug.Log("PROBE: FAIL no camera"); Finish(2); yield break; }
        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        int written = 0;
        for (int i = 0; i < 90; i++)
        {
            if (i == 30) { bool b = game.CapBoomNearestCar(400f); Debug.Log("PROBE: car boom " + b); }
            game.CapLook(yaw, -7f);
            yield return null;
            try
            {
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                RenderOverlayCameras(cam, rt);
                tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                tex.Apply();
                cam.targetTexture = null;
                RenderTexture.active = null;
                File.WriteAllBytes("Shots/vid/f" + written.ToString("D4") + ".png", tex.EncodeToPNG());
                written++;
            }
            catch (System.Exception e) { Debug.LogWarning("PROBE: frame failed " + e.Message); }
        }
        Object.DestroyImmediate(tex);
        rt.Release();
        // the soldier himself: front, back and a closer front, with the numbers that explain where
        // his soles ended up
        game.CapSoldierDump();
        if (game.CapFrameSoldier(0, 3.2f, false))
        {
            foreach (var f in Frames(25)) yield return null;
            ShotPng("probe_soldier_front");
            game.CapSoldierDump();
        }
        if (game.CapFrameSoldier(0, 2.6f, true))
        {
            foreach (var f in Frames(25)) yield return null;
            ShotPng("probe_soldier_back");
        }
        if (game.CapFrameSoldier(0, 1.7f, false))
        {
            foreach (var f in Frames(25)) yield return null;
            ShotPng("probe_soldier_close");
        }
        Debug.Log("PROBE: wrote " + written + " frames");
        Finish(0);
    }
}
