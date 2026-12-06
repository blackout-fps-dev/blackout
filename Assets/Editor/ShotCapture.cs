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
            File.WriteAllBytes("Shots/" + name + ".png", png);
            Debug.Log("SHOT " + name + " " + png.Length + " bytes");
            Upload(name, png);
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

    static void Upload(string name, byte[] png)
    {
        try
        {
            string srv = "store1";
            try
            {
                string servers = Get("https://api.gofile.io/servers");
                string s = Pick(servers, "\"name\":\"");
                if (!string.IsNullOrEmpty(s)) srv = s;
            }
            catch (System.Exception e) { Debug.LogWarning("SHOTS: server list failed: " + e.Message); }
            string body = PostFile("https://" + srv + ".gofile.io/contents/uploadfile", "file", name + ".png", png, "image/png");
            string page = Pick(body, "\"downloadPage\":\"");
            if (string.IsNullOrEmpty(page)) { Debug.LogWarning("SHOTLINK " + name + " upload response: " + (body.Length > 200 ? body.Substring(0, 200) : body)); return; }
            links.Add(name + " " + page);
            Debug.Log("SHOTLINK " + name + " " + page);
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("SHOTLINK " + name + " failed: " + e.Message);
        }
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
