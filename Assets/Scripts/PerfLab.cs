using System.Collections.Generic;
using UnityEngine;

// PERF LAB: the four effects we called impossible, in one room, as switches, with a counter.
//
// This is not the game. It is its own package (com.sostawy.perflab), its own scene and its own room: the
// same floor, the same camera, the same six soldiers, and four things that can each be turned on and off.
// The point is not that it looks good. The point is that "wet ground" or "twelve pedestrians" becomes two
// numbers - the average and the worst frame with it on, next to the same two with it off - and a decision
// that is made on evidence instead of on a guess.
//
// The four, exactly as he described them:
//   1 WET GROUND   a flipped, blurred, faded copy of the signs and the lamp pools under the floor. Not a
//                  reflection probe, not a real reflection: a picture of the light under the stone.
//   2 BAKED LIGHT  every lamp but two off, ambient and probe light carrying the room, so the map pays for
//                  no dynamic light and the men are lit from probes.
//   3 SHAFTS       additive cone cards under the lamps, using the project's own Blackout/ShaftCard shader.
//                  No volumetric pass, no raymarch.
//   4 CROWD        twelve pedestrians: six full skinned bodies near, six instanced billboards far.
//
// MEASURE runs them one at a time and prints a table: baseline, each effect alone, and the end state.
public class PerfLab : MonoBehaviour
{
    const int Effects = 4;
    static readonly string[] EffectName = { "WET GROUND", "BAKED LIGHT", "LIGHT SHAFTS", "CROWD 12" };
    readonly bool[] on = new bool[Effects];

    // the room
    readonly List<Light> lamps = new List<Light>();
    readonly List<Transform> mirrors = new List<Transform>();
    readonly List<Transform> shafts = new List<Transform>();
    readonly List<Transform> pools = new List<Transform>();
    readonly List<Transform> signs = new List<Transform>();
    readonly List<Transform> crates = new List<Transform>();
    Transform floor;
    Material floorMat, stoneMat, signMat, poolMat, mirrorMat, shaftMat;

    // the men
    readonly List<Human> men = new List<Human>();
    readonly List<Transform> menRoots = new List<Transform>();
    readonly List<Transform> crowdNear = new List<Transform>();
    Mesh billboardMesh;
    Material billboardMat;
    readonly List<Matrix4x4> billboardMats = new List<Matrix4x4>();

    Camera cam;
    Transform camRoot;
    float spin;

    // the counter
    float fpsAvg = 60f, fpsWorst = 0f, windowTime, windowSum, windowFrames, windowWorst;
    readonly List<string> report = new List<string>();
    bool measuring;
    int measureStep = -1;
    float measureUntil;

    void Start()
    {
        Application.targetFrameRate = 60;
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
        Screen.autorotateToPortrait = false;
        Screen.autorotateToLandscapeLeft = true;
        Screen.autorotateToLandscapeRight = true;
        Screen.orientation = ScreenOrientation.LandscapeLeft;
        QualitySettings.vSyncCount = 0;

        BuildRoom();
        BuildMen();
        BuildCrowd();
        ApplyAll();

        Debug.Log("PERFLAB: room " + Screen.width + "x" + Screen.height + " men " + men.Count
                  + " lamps " + lamps.Count + " effects " + Effects);
        // the run starts itself: a first warm-up, then each effect measured on its own
        measuring = true;
        measureStep = -1;
        measureUntil = Time.realtimeSinceStartup + 4f;
        report.Add("warm-up, 4 s");
    }

    // ---------------------------------------------------------------- the room
    void BuildRoom()
    {
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.12f, 0.13f, 0.16f);
        RenderSettings.fog = false;

        stoneMat = Mat(new Color(0.16f, 0.16f, 0.17f), 0.1f, 0.15f);
        floorMat = Mat(new Color(0.13f, 0.13f, 0.14f), 0.25f, 0.72f);   // wet stone: darker and glossier
        signMat = Emissive(new Color(0.95f, 0.42f, 0.18f), 2.4f);
        poolMat = Emissive(new Color(1f, 0.86f, 0.62f), 1.6f);
        mirrorMat = Fade(new Color(0.55f, 0.5f, 0.46f), 0.30f);
        shaftMat = Shaft();

        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 0.55f;
        sun.color = new Color(0.72f, 0.78f, 0.95f);
        sun.transform.rotation = Quaternion.Euler(48f, 35f, 0f);
        sun.shadows = LightShadows.Soft;

        // the camera stands still: the same camera for every measurement, which is the only way two
        // numbers can be compared
        camRoot = new GameObject("Cam").transform;
        camRoot.position = new Vector3(0f, 1.7f, -9f);
        camRoot.rotation = Quaternion.Euler(6f, 0f, 0f);
        cam = camRoot.gameObject.AddComponent<Camera>();
        cam.fieldOfView = 65f;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 140f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.03f, 0.035f, 0.05f);
        camRoot.gameObject.tag = "MainCamera";
        camRoot.gameObject.AddComponent<AudioListener>();

        // floor and walls: one box each, so the room is the same shape in every build
        floor = Floor("Floor", new Vector3(0f, 0f, 0f), new Vector3(30f, 0.4f, 34f), stoneMat);
        Wall(new Vector3(0f, 3f, 17f), new Vector3(30f, 6f, 0.4f));
        Wall(new Vector3(-15f, 3f, 0f), new Vector3(0.4f, 6f, 34f));
        Wall(new Vector3(15f, 3f, 0f), new Vector3(0.4f, 6f, 34f));
        Wall(new Vector3(0f, 3f, -17f), new Vector3(30f, 6f, 0.4f));

        // crates: the silhouette the room is read by, and something for the shadows to land on
        var rng = new System.Random(7);
        for (int i = 0; i < 10; i++)
        {
            float x = (float)(rng.NextDouble() * 22.0 - 11.0);
            float z = (float)(rng.NextDouble() * 22.0 - 4.0);
            float h = 0.8f + (float)rng.NextDouble() * 1.6f;
            var c = Box("Crate" + i, new Vector3(x, h * 0.5f, z), new Vector3(1.6f, h, 1.6f), stoneMat);
            crates.Add(c);
        }

        // four lamps over the floor, each with a pool of light painted on the stone and a sign on a wall
        for (int i = 0; i < 4; i++)
        {
            var p = new Vector3(-9f + i * 6f, 0f, 2f + (i % 2) * 6f);
            var l = new GameObject("Lamp" + i).AddComponent<Light>();
            l.type = LightType.Point;
            l.range = 14f;
            l.intensity = 2.6f;
            l.color = new Color(1f, 0.88f, 0.7f);
            l.shadows = LightShadows.Soft;
            l.transform.position = p + new Vector3(0f, 4.2f, 0f);
            lamps.Add(l);

            var pool = Quad("Pool" + i, p + new Vector3(0f, 0.22f, 0f), Quaternion.Euler(90f, 0f, 0f), new Vector3(7f, 7f, 1f), poolMat);
            pools.Add(pool);
        }
        for (int i = 0; i < 3; i++)
        {
            var s = Quad("Sign" + i, new Vector3(-6f + i * 6f, 3.2f, 16.6f), Quaternion.identity, new Vector3(3.2f, 1.2f, 1f), signMat);
            signs.Add(s);
        }

        // THE PROBES: with the lamps baked away the men have to be lit by something, and a probe grid is
        // that something. Three by three by two, at head height and at chest height.
        var probeGo = new GameObject("Probes");
        var group = probeGo.AddComponent<LightProbeGroup>();
        var positions = new List<Vector3>();
        for (int x = -1; x <= 1; x++)
            for (int z = -1; z <= 1; z++)
                for (int y = 0; y < 2; y++)
                    positions.Add(new Vector3(x * 8f, 1.2f + y * 1.4f, z * 10f + 2f));
        group.probePositions = positions.ToArray();

        BuildMirrors();
        BuildShafts();
    }

    // 1 WET GROUND: the light, mirrored under the stone. A copy of each sign and each pool, flipped
    // through the floor plane, made bigger and fainter so it reads as a blur rather than as a second
    // sign, and drawn under the floor. Nothing is reflected: it is a picture of the light on the ground.
    void BuildMirrors()
    {
        var root = new GameObject("WetMirrors").transform;
        mirrors.Add(root);
        foreach (var src in signs) MirrorOne(root, src, 1.35f);
        foreach (var src in pools) MirrorOne(root, src, 1.5f);
        root.gameObject.SetActive(false);
    }

    void MirrorOne(Transform root, Transform src, float spread)
    {
        var go = Instantiate(src.gameObject, root);
        go.name = src.name + "_Mirror";
        var p = src.position; p.y = -p.y;
        go.transform.position = p;
        // a flip through the floor, then a stretch: a stretched copy is a cheap blur
        go.transform.rotation = src.rotation;
        go.transform.localScale = new Vector3(src.localScale.x * spread, src.localScale.y * spread, src.localScale.z);
        var r = go.GetComponent<Renderer>();
        if (r != null) { r.sharedMaterial = mirrorMat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; }
    }

    // 3 SHAFTS: an additive cone of light under each lamp, the project's own shaft shader, no volumetrics.
    void BuildShafts()
    {
        var root = new GameObject("Shafts").transform;
        shafts.Add(root);
        foreach (var l in lamps)
        {
            var go = new GameObject("ShaftCard");
            go.transform.SetParent(root, false);
            go.transform.position = l.transform.position + new Vector3(0f, -1.9f, 0f);
            go.transform.rotation = Quaternion.identity;
            go.transform.localScale = new Vector3(5.5f, 4.6f, 1f);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = QuadMesh();
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = shaftMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }
        root.gameObject.SetActive(false);
    }

    // ---------------------------------------------------------------- the men
    void BuildMen()
    {
        var body = Resources.Load<Material>("FpsMats/CharBody");
        var eyes = Resources.Load<Material>("FpsMats/CharEyes");
        var brow = Resources.Load<Material>("FpsMats/CharBrow");
        var gun = Resources.Load<GameObject>("Models/Guns/M4A1");
        var tint = new Color(0.42f, 0.40f, 0.33f);
        for (int i = 0; i < 6; i++)
        {
            var root = new GameObject("Man" + i).transform;
            float a = i / 6f * Mathf.PI * 2f;
            root.position = new Vector3(Mathf.Sin(a) * 4.5f, 0f, 2f + Mathf.Cos(a) * 4.5f);
            root.rotation = Quaternion.Euler(0f, a * Mathf.Rad2Deg, 0f);
            Human h = null;
            try { h = Human.Create(root, body, eyes, brow, tint, gun, 6); }
            catch (System.Exception e) { Debug.LogWarning("PERFLAB: no body " + e.Message); }
            if (h == null || !h.ok) { Debug.LogWarning("PERFLAB: man " + i + " has no body in this build"); continue; }
            h.speedBlend = true;
            h.dirBlend = true;
            h.faceVelocity = true;
            men.Add(h);
            menRoots.Add(root);
        }
        Debug.Log("PERFLAB: men " + men.Count + " of 6");
    }

    // 4 CROWD: six full bodies near the camera and six billboards far off. The far ones are drawn with
    // Graphics.DrawMeshInstanced, one call for all six: that is the whole point of the toggle.
    void BuildCrowd()
    {
        var body = Resources.Load<Material>("FpsMats/CharBody");
        var eyes = Resources.Load<Material>("FpsMats/CharEyes");
        var brow = Resources.Load<Material>("FpsMats/CharBrow");
        var gun = Resources.Load<GameObject>("Models/Guns/M4A1");
        var tint = new Color(0.36f, 0.34f, 0.30f);
        var nearRoot = new GameObject("CrowdNear").transform;
        for (int i = 0; i < 6; i++)
        {
            var root = new GameObject("Ped" + i).transform;
            root.SetParent(nearRoot, false);
            root.position = new Vector3(-7f + i * 2.6f, 0f, 10f);
            Human h = null;
            try { h = Human.Create(root, body, eyes, brow, tint, null, 6); }
            catch (System.Exception) { }
            if (h == null || !h.ok) continue;
            h.speedBlend = true;
            h.dirBlend = true;
            crowdNear.Add(root);
            men.Add(h);              // the same tick drives them, so the crowd costs what it costs
            menRoots.Add(root);
        }
        billboardMesh = QuadMesh();
        billboardMat = Billboard();
        nearRoot.gameObject.SetActive(false);
        Debug.Log("PERFLAB: crowd near " + crowdNear.Count + " full, 6 instanced far");
    }

    // ---------------------------------------------------------------- toggles
    void ApplyAll()
    {
        // 1 wet ground: the mirrors come on and the stone itself turns glossy, which is half of the look
        // and costs nothing: one material swap, not a reflection
        if (mirrors.Count > 0) mirrors[0].gameObject.SetActive(on[0]);
        if (floor != null)
        {
            var fr = floor.GetComponent<Renderer>();
            if (fr != null) fr.sharedMaterial = on[0] ? floorMat : stoneMat;
        }
        // 2 baked light: two lamps left burning, ambient carrying the room, the men on probes
        for (int i = 0; i < lamps.Count; i++) lamps[i].enabled = on[1] ? (i < 2) : true;
        RenderSettings.ambientLight = on[1] ? new Color(0.26f, 0.27f, 0.31f) : new Color(0.12f, 0.13f, 0.16f);
        // 3 shafts
        if (shafts.Count > 0) shafts[0].gameObject.SetActive(on[2]);
        // 4 crowd
        if (crowdNear.Count > 0) crowdNear[0].parent.gameObject.SetActive(on[3]);
    }

    void Toggle(int i)
    {
        on[i] = !on[i];
        ApplyAll();
        Debug.Log("PERFLAB: " + EffectName[i] + (on[i] ? " on" : " off"));
        // a manual flip starts its own measurement window, so a number is never read off a state that
        // had a second to settle
        windowSum = 0f; windowFrames = 0f; windowWorst = 0f; windowTime = 0f;
    }

    // ---------------------------------------------------------------- the counter
    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        if (dt <= 0f) return;
        float ms = dt * 1000f;
        windowTime += dt; windowSum += ms; windowFrames++;
        if (ms > windowWorst) windowWorst = ms;
        if (windowTime >= 1f)
        {
            fpsAvg = windowFrames > 0f ? (1000f / (windowSum / windowFrames)) : 0f;
            fpsWorst = windowWorst > 0f ? (1000f / windowWorst) : 0f;
            windowTime = 0f; windowSum = 0f; windowFrames = 0f; windowWorst = 0f;
        }

        // the men walk a circle, so the animation cost is the same in every state
        spin += dt;
        for (int i = 0; i < menRoots.Count; i++)
        {
            var r = menRoots[i];
            if (r == null) continue;
            float a = spin * 0.5f + i * 1.1f;
            var p = r.position;
            p.x = Mathf.Sin(a) * 4.5f + (i >= 6 ? -1f : 0f);
            p.z = 2f + Mathf.Cos(a) * 4.5f;
            r.position = p;
            r.rotation = Quaternion.Euler(0f, a * Mathf.Rad2Deg + 90f, 0f);
        }
        for (int i = 0; i < men.Count; i++)
        {
            try { men[i].Tick(dt); } catch (System.Exception) { }
        }

        // the far crowd, one instanced call
        if (on[3] && billboardMesh != null && billboardMat != null)
        {
            billboardMats.Clear();
            for (int i = 0; i < 6; i++)
            {
                float a = spin * 0.35f + i * 1.05f;
                var p = new Vector3(Mathf.Sin(a) * 9f, 1.0f, 12f + Mathf.Cos(a) * 3f);
                billboardMats.Add(Matrix4x4.TRS(p, Quaternion.Euler(0f, -camRoot.eulerAngles.y, 0f), new Vector3(0.9f, 2.0f, 1f)));
            }
            Graphics.DrawMeshInstanced(billboardMesh, 0, billboardMat, billboardMats);
        }

        // the automatic run: warm-up, then each effect measured alone for eight seconds
        if (!measuring) return;
        if (Time.realtimeSinceStartup < measureUntil) return;
        if (measureStep >= 0)
        {
            report.Add(EffectName[measureStep] + " " + (on[measureStep] ? "ON " : "OFF") + "  avg "
                       + fpsAvg.ToString("F1") + "  worst " + fpsWorst.ToString("F1"));
            Debug.Log("PERFLAB RESULT " + report[report.Count - 1]);
            on[measureStep] = false;                 // back to the baseline before the next one
            ApplyAll();
        }
        measureStep++;
        if (measureStep >= Effects)
        {
            measuring = false;
            Debug.Log("PERFLAB DONE\n" + string.Join("\n", report.ToArray()));
            return;
        }
        on[measureStep] = true;                      // each effect alone, on top of the baseline
        ApplyAll();
        measureUntil = Time.realtimeSinceStartup + 8f;
        report.Add("baseline before " + EffectName[measureStep] + "  avg " + fpsAvg.ToString("F1")
                   + "  worst " + fpsWorst.ToString("F1"));
        Debug.Log("PERFLAB RESULT " + report[report.Count - 1]);
    }

    // ---------------------------------------------------------------- the screen
    void OnGUI()
    {
        float W = Screen.width, H = Screen.height;
        var style = new GUIStyle(GUI.skin.label);
        style.fontSize = Mathf.RoundToInt(H * 0.030f);
        style.normal.textColor = Color.white;
        GUI.color = new Color(0f, 0f, 0f, 0.62f);
        GUI.DrawTexture(new Rect(0f, 0f, W, H * 0.30f), Texture2D.whiteTexture);
        GUI.color = Color.white;

        GUI.Label(new Rect(H * 0.02f, H * 0.012f, W * 0.6f, H * 0.05f),
                  "PERF LAB   " + Mathf.RoundToInt(fpsAvg) + " avg   " + Mathf.RoundToInt(fpsWorst) + " worst", style);

        float y = H * 0.062f;
        for (int i = 0; i < Effects; i++)
        {
            var r = new Rect(H * 0.02f, y, W * 0.30f, H * 0.052f);
            var old = GUI.color;
            GUI.color = on[i] ? new Color(0.2f, 0.75f, 0.35f) : new Color(0.28f, 0.28f, 0.32f);
            if (GUI.Button(r, "")) Toggle(i);
            GUI.color = old;
            GUI.Label(new Rect(r.x + H * 0.012f, r.y + H * 0.008f, r.width, r.height),
                      EffectName[i] + "  " + (on[i] ? "ON" : "OFF"), style);
            y += H * 0.058f;
        }

        float ry = H * 0.012f;
        for (int i = Mathf.Max(0, report.Count - 10); i < report.Count; i++)
        {
            GUI.Label(new Rect(W * 0.44f, ry, W * 0.54f, H * 0.034f), report[i], style);
            ry += H * 0.034f;
        }
    }

    // ---------------------------------------------------------------- bits
    static Material Mat(Color c, float metallic, float smooth)
    {
        var sh = Shader.Find("Standard");
        if (sh == null) sh = Shader.Find("Legacy Shaders/Diffuse");
        var m = new Material(sh);
        m.color = c;
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smooth);
        return m;
    }

    static Material Emissive(Color c, float power)
    {
        var m = Mat(c, 0f, 0.2f);
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", c * power);
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        return m;
    }

    static Material Fade(Color c, float alpha)
    {
        var sh = Shader.Find("Sprites/Default");
        var m = sh != null ? new Material(sh) : Mat(c, 0f, 0.1f);
        m.color = new Color(c.r, c.g, c.b, alpha);
        return m;
    }

    static Material Shaft()
    {
        var sh = Shader.Find("Blackout/ShaftCard");
        if (sh == null) sh = Shader.Find("Sprites/Default");
        var m = new Material(sh);
        m.color = new Color(0.85f, 0.78f, 0.6f, 0.35f);
        if (m.HasProperty("_Tint")) m.SetColor("_Tint", new Color(0.85f, 0.78f, 0.6f, 1f));
        return m;
    }

    // a silhouette for the far crowd: a body shape on a transparent card, so the billboards read as men
    static Material Billboard()
    {
        var tex = new Texture2D(32, 64, TextureFormat.RGBA32, false);
        for (int y = 0; y < 64; y++)
            for (int x = 0; x < 32; x++)
            {
                float nx = (x - 15.5f) / 8f, ny = (y - 20f) / 22f;
                bool body = nx * nx + ny * ny * 0.55f < 1f;
                bool head = (x - 15.5f) * (x - 15.5f) + (y - 52f) * (y - 52f) < 26f;
                tex.SetPixel(x, y, (body || head) ? new Color(0.13f, 0.13f, 0.14f, 1f) : new Color(0f, 0f, 0f, 0f));
            }
        tex.Apply();
        // Standard in transparent mode, with instancing on: Sprites/Default cannot be instanced, and a
        // DrawMeshInstanced call against a shader that cannot instance draws nothing at all
        var sh = Shader.Find("Standard");
        if (sh == null) sh = Shader.Find("Sprites/Default");
        var m = new Material(sh);
        if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
        m.color = Color.white;
        if (m.HasProperty("_Mode"))
        {
            m.SetFloat("_Mode", 3f);
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.DisableKeyword("_ALPHATEST_ON");
            m.EnableKeyword("_ALPHABLEND_ON");
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.renderQueue = 3000;
        }
        m.enableInstancing = true;
        return m;
    }

    static Mesh QuadMesh()
    {
        var m = new Mesh();
        m.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(0.5f, 0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f) };
        m.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
        m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    static Transform Floor(string name, Vector3 p, Vector3 size, Material mat) { return Box(name, p, size, mat); }

    static Transform Wall(Vector3 p, Vector3 size) { return Box("Wall", p, size, null); }

    static Transform Box(string name, Vector3 p, Vector3 size, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.position = p;
        go.transform.localScale = size;
        var r = go.GetComponent<Renderer>();
        if (r != null && mat != null) r.sharedMaterial = mat;
        return go.transform;
    }

    static Transform Quad(string name, Vector3 p, Quaternion rot, Vector3 scale, Material mat)
    {
        var go = new GameObject(name);
        go.transform.position = p;
        go.transform.rotation = rot;
        go.transform.localScale = scale;
        go.AddComponent<MeshFilter>().sharedMesh = QuadMesh();
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go.transform;
    }
}
