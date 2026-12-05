using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

// Minimal Unity startup diagnostic. Its only job is to prove whether the Unity
// player starts on this device and to make any failure readable on screen and
// retrievable off the device. It draws a solid background, one cube and a text
// panel with the startup log, and it tries to upload that log to a paste service.
public class DiagnosticBoot : MonoBehaviour
{
    const string TAG = "DIAG-V1";
    static readonly List<string> lines = new List<string>();
    static string logPath = "";
    static string pasteUrl = "";
    static bool uploadStarted;
    static int frames;
    static GameObject cube;
    static string lastError = "";

    static void L(string s)
    {
        string line = DateTime.Now.ToString("HH:mm:ss.fff") + "  " + s;
        lines.Add(line);
        if (lines.Count > 200) lines.RemoveAt(0);
        Debug.Log("[DIAG] " + s);
        try
        {
            if (logPath.Length > 0) File.AppendAllText(logPath, line + "\n");
        }
        catch { }
    }

    // Earliest point managed code runs in a player: before the splash screen and
    // before any scene loads. Reaching this proves the managed runtime started.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSplashScreen)]
    static void Earliest()
    {
        try
        {
            logPath = Path.Combine(Application.persistentDataPath, "diag.log");
            try { File.WriteAllText(logPath, TAG + " start\n"); } catch { logPath = ""; }
            Application.logMessageReceived += (cond, stack, type) =>
            {
                if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert)
                {
                    lastError = type + ": " + cond;
                    L("LOG " + type + ": " + cond);
                }
            };
            L("BeforeSplashScreen reached");
            L("unity=" + Application.unityVersion);
            L("pkg=" + Application.identifier + " ver=" + Application.version);
            L("device=" + SystemInfo.deviceModel + " / " + SystemInfo.deviceType);
            L("os=" + SystemInfo.operatingSystem);
            L("graphics=" + SystemInfo.graphicsDeviceType + " gpu=" + SystemInfo.graphicsDeviceName);
            L("gl=" + SystemInfo.graphicsDeviceVersion + " shaderLvl=" + SystemInfo.graphicsShaderLevel);
            L("cpu=" + SystemInfo.processorType + " cores=" + SystemInfo.processorCount);
            L("ram=" + SystemInfo.systemMemorySize + "MB");
            L("screen=" + Screen.width + "x" + Screen.height + " dpi=" + Screen.dpi);
            L("persistent=" + Application.persistentDataPath);
        }
        catch (Exception e)
        {
            L("EARLIEST EXCEPTION " + e.GetType().Name + ": " + e.Message);
        }
    }

    // Safety net: build the visible scene even if the scene's own Awake throws.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AfterScene()
    {
        try { MakeScene(); }
        catch (Exception e) { L("AFTERSCENE EXCEPTION " + e.GetType().Name + ": " + e.Message); }
    }

    void Awake()
    {
        try
        {
            L("Awake reached");
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            MakeScene();
            L("Awake done");
        }
        catch (Exception e)
        {
            lastError = "Awake exception: " + e.Message;
            L("AWAKE EXCEPTION " + e.GetType().Name + ": " + e.Message);
        }
    }

    void Start()
    {
        L("Start reached");
    }

    static void MakeScene()
    {
        if (Camera.main == null)
        {
            var go = new GameObject("DiagCamera");
            var cam = go.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.10f, 0.35f, 0.85f, 1f);
            go.transform.position = new Vector3(0f, 1.2f, -3.2f);
            go.transform.rotation = Quaternion.Euler(8f, 0f, 0f);
            L("camera created");
        }
        if (GameObject.Find("DiagLight") == null)
        {
            var lightGo = new GameObject("DiagLight");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.2f;
            lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        }
        if (cube == null)
        {
            cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = "DiagCube";
            cube.transform.position = new Vector3(1.9f, 0.7f, 0f);
            cube.transform.localScale = new Vector3(1.1f, 1.1f, 1.1f);
            Shader s = Shader.Find("Standard");
            if (s == null) s = Shader.Find("Legacy Shaders/Diffuse");
            if (s == null) s = Shader.Find("Sprites/Default");
            if (s != null)
            {
                var mat = new Material(s);
                mat.color = new Color(0.9f, 0.15f, 0.15f, 1f);
                cube.GetComponent<Renderer>().material = mat;
            }
            L("cube created, shader=" + (s == null ? "NONE" : s.name));
        }
    }

    void Update()
    {
        frames++;
        if (cube != null) cube.transform.Rotate(0f, 90f * Time.deltaTime, 0f);
        if (!uploadStarted && frames == 5) StartCoroutine(UploadLog());
    }

    IEnumerator UploadLog()
    {
        uploadStarted = true;
        yield return new WaitForSeconds(2f);
        for (int attempt = 0; attempt < 2; attempt++)
        {
            var body = new StringBuilder();
            body.AppendLine(TAG + " startup log");
            for (int i = 0; i < lines.Count; i++) body.AppendLine(lines[i]);
            body.AppendLine("frames=" + frames + " time=" + Time.realtimeSinceStartup.ToString("F1"));
            using (var req = new UnityWebRequest("https://paste.rs/", "POST"))
            {
                req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body.ToString()));
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "text/plain");
                req.timeout = 15;
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success)
                {
                    pasteUrl = req.downloadHandler.text.Trim();
                    L("UPLOAD OK " + pasteUrl);
                    yield break;
                }
                L("UPLOAD FAIL " + req.responseCode + " " + req.error);
            }
            yield return new WaitForSeconds(3f);
        }
    }

    void OnGUI()
    {
        int fs = Mathf.Max(14, Mathf.RoundToInt(Screen.height / 36f));
        var style = new GUIStyle(GUI.skin.label);
        style.fontSize = fs;
        style.alignment = TextAnchor.UpperLeft;
        style.wordWrap = true;
        style.normal.textColor = Color.white;

        var r = new Rect(4, 4, Screen.width * 0.70f, Screen.height - 8);
        GUI.color = new Color(0f, 0f, 0f, 0.80f);
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = Color.white;

        var sb = new StringBuilder();
        sb.AppendLine(TAG + "  frames=" + frames + "  upload=" + (pasteUrl.Length > 0 ? pasteUrl : (uploadStarted ? "trying" : "waiting")));
        int show = Mathf.Min(lines.Count, 24);
        for (int i = lines.Count - show; i < lines.Count; i++) sb.AppendLine(lines[i]);
        if (lastError.Length > 0) sb.AppendLine("LAST ERROR: " + lastError);
        GUI.Label(new Rect(r.x + 10, r.y + 6, r.width - 20, r.height - 12), sb.ToString(), style);
    }
}
