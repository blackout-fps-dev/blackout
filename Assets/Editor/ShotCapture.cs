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
        if (System.Environment.GetEnvironmentVariable("BLACKOUT_CITY") == "1") { CityRun(); return; }
        ApplyMapEnv();
        // THE HOUR FOR A CAPTURE. It is a persisted setting now, so a capture sets it the same way the
        // settings row does, before the scene is built: BLACKOUT_TIME=day|night.
        string todEnv = System.Environment.GetEnvironmentVariable("BLACKOUT_TIME");
        if (!string.IsNullOrEmpty(todEnv))
        {
            bool night = todEnv.Trim().ToLowerInvariant().StartsWith("n");
            FpsSettings.nightLook = night;
            PlayerPrefs.SetInt("night", night ? 1 : 0);
            Debug.Log("SHOTS: time of day forced to " + (night ? "night" : "day") + " by BLACKOUT_TIME");
        }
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
            seq = walk ? WalkPass() : (trailer ? ShotsThenTrailer() : (probe ? ProbePass() : Sequence()));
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
        Light fill = null;
        Color ambientWas = RenderSettings.ambientLight;
        // A look comparison needs the frame the player sees, not the frame that is easiest to read: with
        // BLACKOUT_CAPTURE_LIT=1 the fill light and the raised ambient are skipped entirely, so a before and
        // an after are both the game's own night, and a lighting change is the only difference between them.
        bool keepLight = System.Environment.GetEnvironmentVariable("BLACKOUT_CAPTURE_LIT") == "1";
        if (keepLight) Debug.Log("SHOTS: capture fill OFF (BLACKOUT_CAPTURE_LIT=1), the frame is the game's own light");
        // A still has to show the look the player gets, so the quality adaptation stands down for the
        // capture (its emergency path was switching the shadows off in CI, where the renderer is software
        // GL and always slow) and the shadow level is fixed at BLACKOUT_CAPTURE_SHADOWS, the cheapest one
        // that still casts. Neither is in the game.
        FpsGame.AdaptOff = true;
        string shEnv = System.Environment.GetEnvironmentVariable("BLACKOUT_CAPTURE_SHADOWS");
        int shLevel;
        if (int.TryParse(shEnv, out shLevel))
        {
            FpsSettings.shadows = Mathf.Clamp(shLevel, 0, 3);
            FpsSettings.Apply();
            Debug.Log("SHOTS: adaptation off, shadows fixed at " + FpsSettings.shadows
                      + " (" + QualitySettings.shadows + ", " + QualitySettings.shadowCascades + " cascade, "
                      + QualitySettings.shadowDistance.ToString("F0") + " m)");
        }
        try
        {
            if (keepLight) throw new System.OperationCanceledException();
            var fillGo = new GameObject("CaptureFill");
            fillGo.transform.SetParent(cam.transform, false);
            fillGo.transform.localPosition = new Vector3(0.5f, -0.3f, 0.4f);
            fill = fillGo.AddComponent<Light>();
            // A gentle fill, not a floodlight: at 3.4 the first attempt blew the whole frame white, including
            // the viewmodel, which is the thing the still exists to show.
            fill.type = LightType.Point;
            fill.range = 45f;
            fill.intensity = 0.55f;
            fill.color = new Color(0.86f, 0.89f, 1f);
            fill.shadows = LightShadows.None;
            RenderSettings.ambientLight = new Color(0.17f, 0.18f, 0.22f);
            Debug.Log("SHOTS: capture fill on, ambient raised for the capture only");
        }
        catch (System.OperationCanceledException) { }
        catch (System.Exception e) { Debug.LogWarning("SHOTS: capture fill failed " + One(e)); }

        // four seconds, not six: under software GL every frame costs about a second to render, and the whole
        // capture has a wall-clock budget
        const int FPS = 30, SECONDS = 4, CW = 1280, CH = 720;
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
        WhoIsDrawn(cam);
        ChromaReport(cam);

        // THE COLOUR, MEASURED IN THE ENGINE SO THE RUN REPORTS IT ITSELF. A run costs CI minutes, and a
    // number read from the frame afterwards costs another turn; this reads the frame it just drew and
    // prints how much colour is in it, which is the one thing every colour change so far had to be
    // judged on from outside.
    // THE HOUR, TWICE, FROM THE SAME CAMERA AND THE SAME SPOT. The time of day is a setting now and the
    // grade no longer overwrites it, so this pair is the evidence: same map, same position, same yaw and
    // pitch, same build - only the switch differs. Each frame prints its own measurement, so the log
    // carries the numbers beside the picture.
    static IEnumerator TimeOfDayPair(Camera cam, Vector3 pos, float yaw, float pitch)
    {
        if (game == null || cam == null) { Debug.LogWarning("SHOTS: no camera for the time of day pair"); yield break; }
        const int CW = 1280, CH = 720;
        var rt = new RenderTexture(CW, CH, 24, RenderTextureFormat.ARGB32);
        var tex = new Texture2D(CW, CH, TextureFormat.RGB24, false);
        bool wasNight = FpsSettings.nightLook;
        bool[] hours = { true, false };
        for (int i = 0; i < hours.Length; i++)
        {
            FpsSettings.nightLook = hours[i];
            try { game.Relight(); }
            catch (System.Exception e) { Debug.LogWarning("SHOTS: relight failed " + One(e)); }
            foreach (var f in Frames(10)) yield return null;
            game.CapInput(false, false, 0f, false);
            game.CapPose(pos, yaw, pitch, 0f);
            foreach (var f in Frames(6)) yield return null;
            Debug.Log("SHOTS: time of day " + (hours[i] ? "NIGHT" : "DAY") + " from " + pos.ToString("F1")
                      + " yaw " + yaw.ToString("F0") + " pitch " + pitch.ToString("F0") + ", map " + Level.Name);
            // what is under the crosshair in each hour, with its material and its texture: the frame that
            // looked like a white wedge has to be answered with the face that is drawn there, not a guess
            WhoIsDrawn(cam);
            ChromaReport(cam);
            try
            {
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, CW, CH), 0, 0);
                tex.Apply();
                cam.targetTexture = null;
                RenderTexture.active = null;
                File.WriteAllBytes("Shots/walk/" + (hours[i] ? "tod_night" : "tod_day") + ".png", tex.EncodeToPNG());
            }
            catch (System.Exception e) { Debug.LogWarning("SHOTS: time of day still failed " + e.Message); }
        }
        FpsSettings.nightLook = wasNight;
        try { game.Relight(); } catch (System.Exception) { }
        Object.DestroyImmediate(tex);
        rt.Release();
        Debug.Log("SHOTS: time of day pair done, hour put back to " + (wasNight ? "night" : "day"));
    }

    static void ChromaReport(Camera cam)
    {
        if (cam == null) return;
        int w = 640, h = 360;
        var rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var was = cam.targetTexture;
        cam.targetTexture = rt;
        cam.Render();
        cam.targetTexture = was;
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        RenderTexture.active = prev;
        RenderTexture.ReleaseTemporary(rt);

        var px = tex.GetPixels();
        double sum = 0, chroma = 0, lum = 0; int n = px.Length;
        double bandSum = 0; int bandN = 0;
        // the brightness half of the same frame: how much of it is blown out, and how bright the right
        // quarter is. He judges by sight, and these two are what the sight reads first.
        double over = 0, rq = 0; int rqN = 0;
        for (int i = 0; i < n; i++)
        {
            Color c = px[i];
            float mx = Mathf.Max(c.r, Mathf.Max(c.g, c.b)), mn = Mathf.Min(c.r, Mathf.Min(c.g, c.b));
            float l = (c.r + c.g + c.b) / 3f;
            sum += mx - mn; lum += l;
            if (l > 0.35f && l < 0.75f) { bandSum += mx - mn; bandN++; }
            if (l * 255f > 200f) over++;
            if ((i % w) >= w * 3 / 4) { rq += l; rqN++; }
        }
        chroma = sum / n * 255.0; lum = lum / n * 255.0;
        double band = bandN > 0 ? bandSum / bandN * 255.0 : -1;
        Debug.Log("CHROMA: mean " + chroma.ToString("F1") + " of 255, luminance " + lum.ToString("F1")
                  + ", mid-band chroma " + band.ToString("F1") + " (" + bandN + " px of " + n + ")"
                  + ", " + (over / n * 100.0).ToString("F1") + "% above 200"
                  + ", right quarter mean " + (rqN > 0 ? (rq / rqN * 255.0).ToString("F1") : "-"));
        UnityEngine.Object.DestroyImmediate(tex);
    }

    // WHAT IS ACTUALLY IN FRONT OF THE CAMERA. The walls were being given a colour and a texture that
    // never reached the frame, so instead of another attempt at colouring, this prints the material, its
    // texture and its colour for the face at the centre of the shot, and the materials that cover the most
    // renderers in the scene. One line per fact, in the log, at the moment the frame is taken.
    static void WhoIsDrawn(Camera cam)
    {
        if (cam == null) return;
        // the map's colliders are separate objects from its renderers, so a raycast lands on 'c' and tells
        // nothing. The nearest renderer whose bounds the centre ray passes through is the face that is
        // actually drawn there.
        // the face at the centre of the shot is the weapon at ten centimetres, so the picture is sampled on
        // a grid instead: five points across the frame, each answered with the renderer whose bounds the
        // ray through that point enters first. That names the wall, the road and the sky line in one pass.
        float[,] pts = { { 0.20f, 0.35f }, { 0.85f, 0.35f }, { 0.50f, 0.40f }, { 0.50f, 0.80f }, { 0.08f, 0.55f } };
        for (int i = 0; i < pts.GetLength(0); i++)
        {
            var r2 = cam.ViewportPointToRay(new Vector3(pts[i, 0], 1f - pts[i, 1], 0f));
            Renderer hit2 = null; float hd = float.MaxValue;
            foreach (var rr in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (rr == null || !rr.enabled || rr is ParticleSystemRenderer || rr is SpriteRenderer) continue;
                if (!rr.bounds.IntersectRay(r2, out float d2) || d2 < 0.4f || d2 > 400f) continue;
                if (d2 < hd) { hd = d2; hit2 = rr; }
            }
            if (hit2 == null) { Debug.Log("WHODRAWN: sample " + i + " (" + pts[i, 0] + "," + pts[i, 1] + ") nothing"); continue; }
            var mm2 = hit2.sharedMaterial;
            string ch2 = hit2.name;
            for (var t = hit2.transform.parent; t != null && ch2.Length < 90; t = t.parent) ch2 = t.name + "/" + ch2;
            string texInfo = "none";
            var t2 = mm2 != null ? mm2.mainTexture as Texture2D : null;
            if (t2 != null)
            {
                texInfo = t2.name + " " + t2.width + "x" + t2.height + " " + t2.format + " readable=" + t2.isReadable;
                try { var px2 = t2.GetPixel(t2.width / 2, t2.height / 2); texInfo += " centrePx " + px2.ToString(); }
                catch (System.Exception e2) { texInfo += " centrePx unreadable (" + e2.GetType().Name + ")"; }
            }
            Debug.Log("WHODRAWN: sample " + i + " (" + pts[i, 0] + "," + pts[i, 1] + ") " + hd.ToString("F1") + " m '"
                      + ch2 + "' material '" + (mm2 != null ? mm2.name : "none") + "' shader '"
                      + (mm2 != null && mm2.shader != null ? mm2.shader.name : "none") + "' tex [" + texInfo + "] colour "
                      + (mm2 != null ? mm2.color.ToString() : "none")
                      + " keywords " + (mm2 != null ? string.Join(",", mm2.shaderKeywords) : "none"));
        }

        Ray ray = new Ray(cam.transform.position, cam.transform.forward);
        Renderer best = null; float bestD = float.MaxValue;
        foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if (r == null || !r.enabled || r is ParticleSystemRenderer || r is SpriteRenderer) continue;
            if (!r.bounds.IntersectRay(ray, out float d) || d < 0.05f || d > 400f) continue;
            if (d < bestD) { bestD = d; best = r; }
        }
        if (best != null)
        {
            var m = best.sharedMaterial;
            string chain = best.name;
            for (var t = best.transform.parent; t != null && chain.Length < 120; t = t.parent) chain = t.name + "/" + chain;
            Debug.Log("WHODRAWN: centre face '" + chain + "' at " + bestD.ToString("F1") + " m material '"
                      + (m != null ? m.name : "none") + "' texture '" + (m != null && m.mainTexture != null ? m.mainTexture.name : "none")
                      + "' colour " + (m != null ? m.color.ToString() : "none")
                      + " shader '" + (m != null && m.shader != null ? m.shader.name : "none")
                      + "' instanceID " + (m != null ? m.GetInstanceID().ToString() : "-"));
        }
        else Debug.Log("WHODRAWN: no renderer under the centre ray");

        var tally = new System.Collections.Generic.Dictionary<string, int>();
        foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            var m = r.sharedMaterial;
            if (m == null) continue;
            string k = "'" + m.name + "' tex '" + (m.mainTexture != null ? m.mainTexture.name : "none") + "'";
            int n;
            tally.TryGetValue(k, out n);
            tally[k] = n + 1;
        }
        var list = new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<string, int>>(tally);
        list.Sort((a, b) => b.Value.CompareTo(a.Value));
        for (int i = 0; i < Mathf.Min(10, list.Count); i++)
            Debug.Log("WHODRAWN: " + list[i].Value + " renderers use " + list[i].Key);
    }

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

        // THE HOUR, TWICE, FROM THE SAME CAMERA AND THE SAME SPOT: the evidence that one switch now decides
        // the light, taken at the pose the rifle stills were just shot from. Driven by hand, because this
        // sequence is stepped by ShotCapture.Tick and not by Unity: a bare `yield return <IEnumerator>`
        // hands the nested routine to a scheduler that is not running, and it silently never executes.
        var pair = TimeOfDayPair(cam, game.CapPlayerPos, yaw0, -4f);
        while (pair.MoveNext()) yield return pair.Current;

        Time.captureFramerate = saved;
        try
        {
            if (fill != null) Object.DestroyImmediate(fill.gameObject);
            RenderSettings.ambientLight = ambientWas;
        }
        catch (System.Exception) { }
        Object.DestroyImmediate(tex);
        rt.Release();
        Debug.Log("SHOTS: walkthrough done");
    }

    static IEnumerator VideoPass(Vector3 st, float yaw0)
    {
        const int FPS = 30;
        const int SECONDS = 60;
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
