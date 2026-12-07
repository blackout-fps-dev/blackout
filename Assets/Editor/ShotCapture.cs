using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Renders real screenshots from inside the game in a headless editor, then uploads each PNG so the
// links can be read from the build log. This never runs in the player build: it is a second editor
// process, started by BuildScript.CaptureShots, with a virtual display and software OpenGL.
public static class ShotCapture
{
    const int W = 1280, H = 720;
    static FpsGame game;
    static readonly List<string> links = new List<string>();

    class Shot { public string name; public Vector3 pos; public float yaw, pitch, ads; public int weapon = -1, lookEnemy = -1; public bool lookMid; }

    public static void Run()
    {
        try
        {
            Directory.CreateDirectory("Shots");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var go = new GameObject("Game");
            game = go.AddComponent<FpsGame>();
            Debug.Log("SHOTS: entering play mode");
            EditorApplication.EnterPlaymode();
            float t0 = Time.realtimeSinceStartup;
            int pumps = 0;
            while (!FpsGame.Ready && pumps < 4000 && Time.realtimeSinceStartup - t0 < 240f)
            {
                EditorApplication.QueuePlayerLoopUpdate();
                System.Threading.Thread.Sleep(10);
                pumps++;
            }
            Debug.Log("SHOTS: ready=" + FpsGame.Ready + " pumps=" + pumps);
            if (!FpsGame.Ready) { Debug.LogWarning("SHOTS: the game never finished booting"); EditorApplication.Exit(1); return; }
            Pump(40);
            game.CapPlay();
            Pump(40);
            // is the soldier's animation actually running? two pose samples a few frames apart
            float p0 = game.CapAnimPose();
            Pump(40);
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
                if (s.weapon >= 0) { game.CapWeapon(s.weapon); Pump(20); }
                float yaw = s.yaw, pitch = s.pitch;
                // an enemy keeps walking while the shots are taken, so aim at where it is now
                if (s.lookEnemy >= 0) { yaw = YawTo(s.pos + Vector3.up * 1.62f, game.CapEnemy(s.lookEnemy) + Vector3.up * 1.05f); pitch = -6f; }
                else if (s.lookMid) { yaw = YawTo(s.pos + Vector3.up * 1.62f, game.CapMid() + Vector3.up * 1.0f); pitch = -4f; }
                game.CapPose(s.pos, yaw, pitch, s.ads);
                Pump(6);
                ShotPng(s.name);
            }
            // first person arms: one frame per candidate hand pose, so a single run answers the
            // question "which way round does the palm go" instead of costing a build per guess
            if (game.CapArmsReady)
            {
                game.CapWeapon(0);
                for (int v = 0; v < 6; v++)
                {
                    game.CapArms(v);
                    game.CapPose(st, yaw0, 0f, 0f);
                    Pump(8);
                    ShotPng("20_arms_v" + v);
                }
                game.CapArms(0);
                game.CapPose(st, yaw0, 0f, 0f); Pump(8); ShotPng("30_arms_hip");
                game.CapPose(st, yaw0, 0f, 1f); Pump(8); ShotPng("31_arms_ads");
                game.CapPose(st, yaw0, -38f, 0f); Pump(8); ShotPng("32_arms_down");
                game.CapPose(st, yaw0 + 70f, 0f, 0f); Pump(8); ShotPng("33_arms_turn");
                game.CapPose(st, yaw0, 0f, 0.4f); Pump(8); ShotPng("34_arms_mid");
            }
            else Debug.Log("SHOTS: the arms rig did not load, no arm frames");

            Debug.Log("SHOTS: done, " + links.Count + " uploaded");
            foreach (var l in links) Debug.Log("SHOTLINK " + l);
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("SHOTS: failed: " + e);
        }
        try { EditorApplication.Exit(0); } catch { }
    }

    static void Pump(int frames)
    {
        for (int i = 0; i < frames; i++)
        {
            EditorApplication.QueuePlayerLoopUpdate();
            System.Threading.Thread.Sleep(12);
        }
    }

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
            bool armShot = name.Length > 0 && (name[0] == '0' || name[0] == '2' || name[0] == '3');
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

    static string Pick(string json, string key)
    {
        int i = json.IndexOf(key);
        if (i < 0) return null;
        i += key.Length;
        int j = json.IndexOf('"', i);
        return j < 0 ? null : json.Substring(i, j - i);
    }

    static string Get(string url)
    {
        var req = (System.Net.HttpWebRequest)System.Net.WebRequest.Create(url);
        req.Timeout = 30000;
        req.ReadWriteTimeout = 30000;
        using (var r = req.GetResponse())
        using (var s = r.GetResponseStream())
        using (var sr = new StreamReader(s))
            return sr.ReadToEnd();
    }

    static string PostFile(string url, string field, string filename, byte[] data, string contentType)
    {
        string boundary = "----fps" + System.Guid.NewGuid().ToString("N");
        var req = (System.Net.HttpWebRequest)System.Net.WebRequest.Create(url);
        req.Method = "POST";
        req.Timeout = 120000;
        req.ReadWriteTimeout = 120000;
        req.ContentType = "multipart/form-data; boundary=" + boundary;
        string head = "--" + boundary + "\r\nContent-Disposition: form-data; name=\"" + field + "\"; filename=\"" + filename + "\"\r\nContent-Type: " + contentType + "\r\n\r\n";
        string tail = "\r\n--" + boundary + "--\r\n";
        byte[] hb = System.Text.Encoding.UTF8.GetBytes(head);
        byte[] tb = System.Text.Encoding.UTF8.GetBytes(tail);
        req.ContentLength = hb.Length + data.Length + tb.Length;
        using (var s = req.GetRequestStream())
        {
            s.Write(hb, 0, hb.Length);
            s.Write(data, 0, data.Length);
            s.Write(tb, 0, tb.Length);
        }
        using (var r = req.GetResponse())
        using (var s = r.GetResponseStream())
        using (var sr = new StreamReader(s))
            return sr.ReadToEnd();
    }
}
