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
// It is driven by EditorApplication.update, not by a loop. A blocking loop on the main thread stops
// the editor from ticking, so play mode never actually enters and the game never boots - which is
// exactly what the first attempt at this did.
[InitializeOnLoad]
public static class ShotCapture
{
    const int W = 1280, H = 720;
    const string ACTIVE = "SHOTS_ACTIVE";
    static FpsGame game;
    static IEnumerator seq;
    static double t0;

    // after a domain reload the static fields are gone; SessionState survives it, so the sequence
    // can be picked back up instead of the editor sitting there doing nothing
    static ShotCapture()
    {
        if (SessionState.GetBool(ACTIVE, false))
        {
            if (seq == null) seq = Sequence();
            EditorApplication.update += Tick;
        }
    }

    public static void Run()
    {
        try
        {
            Directory.CreateDirectory("Shots");
            // play mode without a domain reload keeps the references above alive and skips a rebuild
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var go = new GameObject("Game");
            game = go.AddComponent<FpsGame>();
            SessionState.SetBool(ACTIVE, true);
            seq = Sequence();
            t0 = EditorApplication.timeSinceStartup;
            EditorApplication.update += Tick;
            Debug.Log("SHOTS: entering play mode");
            EditorApplication.EnterPlaymode();
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("SHOTS: failed: " + e);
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
            Debug.LogWarning("SHOTS: failed: " + e);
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

    class Shot { public string name; public Vector3 pos; public float yaw, pitch, ads; public int weapon = -1, lookEnemy = -1; public bool lookMid; }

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
        Debug.Log("SHOTS: ready after " + n + " frames");

        foreach (var f in Frames(40)) yield return null;
        game.CapPlay();
        foreach (var f in Frames(40)) yield return null;

        // is the soldier's animation actually running? two pose samples a few frames apart
        float p0 = game.CapAnimPose();
        foreach (var f in Frames(40)) yield return null;
        float p1 = game.CapAnimPose();
        Debug.Log("ANIMCHECK " + game.CapAnimInfo() + " poseA=" + p0.ToString("F2") + " poseB=" + p1.ToString("F2")
            + " delta=" + Mathf.Abs(p1 - p0).ToString("F2"));

        Vector3 st = MetroMap.PlayerStart;
        float yaw0 = MetroMap.PlayerYaw;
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
        Vector3 mid = game.CapMid();
        if (mid != Vector3.zero)
        {
            Vector3 cp = mid + new Vector3(0f, 0f, 7f);
            shots.Add(new Shot { name = "05_enemies", pos = cp, ads = 0f, lookMid = true });
        }
        shots.Add(new Shot { name = "06_viewmodel", pos = st, yaw = yaw0, pitch = 0f, ads = 0f, weapon = 0 });
        shots.Add(new Shot { name = "07_viewmodel_ads", pos = st, yaw = yaw0, pitch = 0f, ads = 1f, weapon = 0 });
        for (int w = 0; w < FpsGame.GunModel.Length; w++)
            shots.Add(new Shot { name = "08_weapon_" + w + "_" + (w == 4 ? "knife" : FpsGame.GunModel[w]), pos = st, yaw = yaw0, pitch = 0f, ads = 0.35f, weapon = w });

        foreach (var s in shots)
        {
            if (s.weapon >= 0) { game.CapWeapon(s.weapon); foreach (var f in Frames(20)) yield return null; }
            float yaw = s.yaw, pitch = s.pitch;
            // an enemy keeps walking while the shots are taken, so aim at where it is now
            if (s.lookEnemy >= 0) { yaw = YawTo(s.pos + Vector3.up * 1.62f, game.CapEnemy(s.lookEnemy) + Vector3.up * 1.05f); pitch = -6f; }
            else if (s.lookMid) { yaw = YawTo(s.pos + Vector3.up * 1.62f, game.CapMid() + Vector3.up * 1.0f); pitch = -4f; }
            game.CapPose(s.pos, yaw, pitch, s.ads);
            foreach (var f in Frames(6)) yield return null;
            ShotPng(s.name);
        }

        // first person arms: one frame per candidate hand pose, so a single run answers the question
        // "which way round does the palm go" instead of costing a build per guess
        if (game.CapArmsReady)
        {
            game.CapWeapon(0);
            for (int v = 0; v < 6; v++)
            {
                game.CapArms(v);
                game.CapPose(st, yaw0, 0f, 0f);
                foreach (var f in Frames(8)) yield return null;
                ShotPng("20_arms_v" + v);
            }
            game.CapArms(0);
            game.CapPose(st, yaw0, 0f, 0f); foreach (var f in Frames(8)) yield return null; ShotPng("30_arms_hip");
            game.CapPose(st, yaw0, 0f, 1f); foreach (var f in Frames(8)) yield return null; ShotPng("31_arms_ads");
            game.CapPose(st, yaw0, -38f, 0f); foreach (var f in Frames(8)) yield return null; ShotPng("32_arms_down");
            game.CapPose(st, yaw0 + 70f, 0f, 0f); foreach (var f in Frames(8)) yield return null; ShotPng("33_arms_turn");
            game.CapPose(st, yaw0, 0f, 0.4f); foreach (var f in Frames(8)) yield return null; ShotPng("34_arms_mid");
            // the hold has to survive every weapon, not just the rifle
            for (int w = 0; w < FpsGame.GunModel.Length; w++)
            {
                game.CapWeapon(w);
                game.CapPose(st, yaw0, 0f, 0f);
                foreach (var f in Frames(10)) yield return null;
                ShotPng("4" + w + "_hold_" + (w == 4 ? "knife" : FpsGame.GunModel[w]));
                game.CapPose(st, yaw0, 0f, 1f);
                foreach (var f in Frames(8)) yield return null;
                ShotPng("4" + w + "_holdads_" + (w == 4 ? "knife" : FpsGame.GunModel[w]));
            }
            game.CapWeapon(0);
        }
        else Debug.Log("SHOTS: the arms rig did not load, no arm frames");

        Debug.Log("SHOTS: done, " + links.Count + " uploaded");
    }

    static float YawTo(Vector3 from, Vector3 to)
    {
        Vector3 d = to - from;
        return Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
    }

    static readonly List<string> links = new List<string>();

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
            bool armShot = name.Length > 0 && (name[0] == '0' || name[0] == '2' || name[0] == '3' || name[0] == '4');
            if (armShot)
            {
                Emit(name, Scale(tex, 640, 360), 76);
                Emit(name + "_hand", Crop(tex, 0.30f, 0f, 1f, 0.66f), 84);
            }
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("SHOT " + name + " failed: " + e.Message);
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
}
