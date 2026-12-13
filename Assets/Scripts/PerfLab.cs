using System.Collections.Generic;
using UnityEngine;

// PERF LAB: the effects we called impossible, in one room, as switches, with a counter.
//
// This is not the game. It is its own package (com.sostawy.perflab), its own scene and its own room: the
// same floor, the same camera, the same six soldiers, and six things that can each be turned on and off.
// The point is not that it looks good. The point is that "wet ground" or "twelve pedestrians" becomes two
// numbers - the average and the worst frame with it on, next to the same two with it off - and a decision
// made on evidence instead of on a guess.
//
//   1 WET GROUND   flipped, stretched, faded copies of the signs and the lamp pools under the floor, and
//                  the stone turned glossy. The cheap fallback, not a reflection.
//   2 BAKED LIGHT  every lamp but two off and ambient carrying the room, which is what a baked map costs at
//                  runtime: two dynamic lights and no more.
//   3 SHAFTS       additive cone cards under the lamps. No volumetric pass, no raymarch.
//   4 CROWD        six full skinned pedestrians near, six instanced billboards far, one draw call for those.
//   5 MIRROR       the real one: the scene rendered a second time into a half-resolution texture, reflected
//                  about the floor, refreshed every other frame, characters left out of it.
//   6 DOF          quarter-resolution depth blur, meant to be on while the camera is still and off while
//                  it moves, so both states are measured.
//
// MEASURE runs itself and prints a table: a baseline, then each effect alone, then the two depth-of-field
// states. Average and worst frame, and the draw calls, for every one.
public class PerfLab : MonoBehaviour
{
    const int Effects = 6;
    static readonly string[] EffectName = { "WET GROUND", "BAKED LIGHT", "LIGHT SHAFTS", "CROWD 12", "MIRROR", "DOF" };
    readonly bool[] on = new bool[Effects];

    // the room
    readonly List<Light> lamps = new List<Light>();
    readonly List<Transform> mirrors = new List<Transform>();
    readonly List<Transform> shafts = new List<Transform>();
    readonly List<Transform> pools = new List<Transform>();
    readonly List<Transform> signs = new List<Transform>();
    readonly List<Transform> crates = new List<Transform>();
    Material floorMat, stoneMat, signMat, poolMat, mirrorMat, shaftMat;
    Transform floor;

    // the men
    readonly List<Human> men = new List<Human>();
    readonly List<Transform> menRoots = new List<Transform>();
    readonly List<Transform> crowdNear = new List<Transform>();
    Mesh billboardMesh;
    Material billboardMat;
    readonly List<Matrix4x4> billboardMats = new List<Matrix4x4>();
    const int CharacterLayer = 8;
    // the floor and the reflection plane are invisible to the mirror camera: from under the floor it would
    // otherwise be looking at the underside of the floor and nothing else
    const int MirrorExcludeLayer = 9;

    Camera cam;
    Transform camRoot;
    float spin;

    // the true mirror
    Camera mirrorCam;
    RenderTexture mirrorRT;
    Material mirrorPlaneMat;
    Transform mirrorPlane;
    int mirrorFrames;

    // depth of field
    Material blurMat, dofMat;
    RenderTexture blurRT;
    bool moving;

    // the counter
    float fpsAvg = 60f, fpsWorst = 0f, windowTime, windowSum, windowFrames, windowWorst;
    int drawCalls = -1;
    Unity.Profiling.ProfilerRecorder dcRecorder;
    readonly List<string> report = new List<string>();
    bool measuring;
    int measureStep = -1;
    float measureUntil;
    readonly List<string> planName = new List<string>();
    readonly List<System.Action> planApply = new List<System.Action>();

    void Start()
    {
        Application.targetFrameRate = 60;
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
        Screen.autorotateToPortrait = false;
        Screen.autorotateToLandscapeLeft = true;
        Screen.autorotateToLandscapeRight = true;
        Screen.orientation = ScreenOrientation.LandscapeLeft;
        QualitySettings.vSyncCount = 0;
        try { dcRecorder = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "Draw Calls Count"); }
        catch (System.Exception) { }

        BuildRoom();
        BuildMen();
        BuildCrowd();
        BuildMirror();
        BuildDof();
        ApplyAll();
        BuildPlan();

        Debug.Log("PERFLAB: room " + Screen.width + "x" + Screen.height + " men " + men.Count
                  + " lamps " + lamps.Count + " effects " + Effects + " plan " + planName.Count);
        measuring = true;
        measureStep = -1;
        measureUntil = Time.realtimeSinceStartup + 4f;
        report.Add("warm-up 4 s");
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

        // the camera stands still unless the plan says otherwise: the same camera for every measurement is
        // the only way two numbers can be compared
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

        floor = Box("Floor", new Vector3(0f, 0f, 0f), new Vector3(30f, 0.4f, 34f), stoneMat);
        floor.gameObject.layer = MirrorExcludeLayer;
        Box("WallN", new Vector3(0f, 3f, 17f), new Vector3(30f, 6f, 0.4f), stoneMat);
        Box("WallW", new Vector3(-15f, 3f, 0f), new Vector3(0.4f, 6f, 34f), stoneMat);
        Box("WallE", new Vector3(15f, 3f, 0f), new Vector3(0.4f, 6f, 34f), stoneMat);
        Box("WallS", new Vector3(0f, 3f, -17f), new Vector3(30f, 6f, 0.4f), stoneMat);

        var rng = new System.Random(7);
        for (int i = 0; i < 10; i++)
        {
            float x = (float)(rng.NextDouble() * 22.0 - 11.0);
            float z = (float)(rng.NextDouble() * 22.0 - 4.0);
            float h = 0.8f + (float)rng.NextDouble() * 1.6f;
            crates.Add(Box("Crate" + i, new Vector3(x, h * 0.5f, z), new Vector3(1.6f, h, 1.6f), stoneMat));
        }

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
            pools.Add(Quad("Pool" + i, p + new Vector3(0f, 0.22f, 0f), Quaternion.Euler(90f, 0f, 0f), new Vector3(7f, 7f, 1f), poolMat));
        }
        for (int i = 0; i < 3; i++)
            signs.Add(Quad("Sign" + i, new Vector3(-6f + i * 6f, 3.2f, 16.6f), Quaternion.identity, new Vector3(3.2f, 1.2f, 1f), signMat));

        // NO PROBE GROUP. A LightProbeGroup only lights anything after a light bake, and this room is built at
        // runtime by a build that never bakes: adding one would have been a component that changes no pixel
        // and would have made the "baked light" toggle look like it did something it did not. With the lamps
        // off the room is carried by ambient light, and that is what the toggle measures. (It also does not
        // compile: probePositions is read only in this version, which is what broke the first lab build.)

        BuildMirrors();
        BuildShafts();
    }

    // 1 WET GROUND: the light, mirrored under the stone. A copy of each sign and each pool, flipped through
    // the floor plane, made bigger and fainter so it reads as a blur rather than as a second sign.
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
        go.transform.rotation = src.rotation;
        go.transform.localScale = new Vector3(src.localScale.x * spread, src.localScale.y * spread, src.localScale.z);
        var r = go.GetComponent<Renderer>();
        if (r != null) { r.sharedMaterial = mirrorMat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; }
    }

    // 3 SHAFTS: an additive cone card under each lamp, no volumetrics
    void BuildShafts()
    {
        var root = new GameObject("Shafts").transform;
        shafts.Add(root);
        foreach (var l in lamps)
        {
            var go = new GameObject("ShaftCard");
            go.transform.SetParent(root, false);
            go.transform.position = l.transform.position + new Vector3(0f, -1.9f, 0f);
            go.transform.localScale = new Vector3(5.5f, 4.6f, 1f);
            go.AddComponent<MeshFilter>().sharedMesh = QuadMesh();
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = shaftMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }
        root.gameObject.SetActive(false);
    }

    // 5 MIRROR: a second camera under the floor, half resolution, refreshed every other frame, characters
    // left out of its mask. The texture it renders is drawn on a plane just above the stone.
    void BuildMirror()
    {
        int w = Mathf.Max(320, Screen.width / 2), h = Mathf.Max(180, Screen.height / 2);
        mirrorRT = new RenderTexture(w, h, 16, RenderTextureFormat.Default);
        mirrorRT.name = "PerfLabMirror";
        mirrorRT.Create();

        var go = new GameObject("MirrorCam");
        mirrorCam = go.AddComponent<Camera>();
        mirrorCam.enabled = false;                     // rendered by hand, on its own schedule
        mirrorCam.clearFlags = CameraClearFlags.SolidColor;
        mirrorCam.backgroundColor = new Color(0.03f, 0.035f, 0.05f);
        mirrorCam.fieldOfView = cam.fieldOfView;
        mirrorCam.nearClipPlane = 0.05f;
        mirrorCam.farClipPlane = 140f;
        mirrorCam.targetTexture = mirrorRT;
        // large structures, signs and lights only: the men are the expensive part and a reflection of a
        // man in wet stone is not what sells the effect
        mirrorCam.cullingMask = ~((1 << CharacterLayer) | (1 << MirrorExcludeLayer));
        mirrorCam.depthTextureMode = DepthTextureMode.None;
        mirrorCam.allowHDR = false;
        mirrorCam.allowMSAA = false;

        var sh = Shader.Find("Blackout/PerfLabMirrorPlane");
        if (sh == null) sh = Shader.Find("Unlit/Texture");
        if (sh == null) sh = Shader.Find("Sprites/Default");
        mirrorPlaneMat = new Material(sh);
        if (mirrorPlaneMat.HasProperty("_MainTex")) mirrorPlaneMat.SetTexture("_MainTex", mirrorRT);
        if (mirrorPlaneMat.HasProperty("_Fade")) mirrorPlaneMat.SetFloat("_Fade", 0.42f);
        if (mirrorPlaneMat.HasProperty("_Color")) mirrorPlaneMat.color = new Color(1f, 1f, 1f, 0.42f);
        mirrorPlane = Quad("MirrorPlane", new Vector3(0f, 0.24f, 0f), Quaternion.Euler(90f, 0f, 0f), new Vector3(30f, 34f, 1f), mirrorPlaneMat);
        mirrorPlane.gameObject.layer = MirrorExcludeLayer;
        mirrorPlane.gameObject.SetActive(false);
        Debug.Log("PERFLAB: mirror texture " + w + "x" + h + " (half of " + Screen.width + "x" + Screen.height + "), every other frame");
    }

    // 6 DOF
    void BuildDof()
    {
        var b = Shader.Find("Blackout/PerfLabBlur");
        var d = Shader.Find("Blackout/PerfLabDof");
        if (b == null || d == null)
        {
            Debug.LogWarning("PERFLAB: depth of field shaders missing, the toggle will do nothing");
            return;
        }
        blurMat = new Material(b);
        dofMat = new Material(d);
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
            SetLayer(root, CharacterLayer);
            men.Add(h);
            menRoots.Add(root);
        }
        Debug.Log("PERFLAB: men " + men.Count + " of 6 on layer " + CharacterLayer);
    }

    // 4 CROWD: six full bodies near and six instanced billboards far, one draw call for the far ones
    void BuildCrowd()
    {
        var body = Resources.Load<Material>("FpsMats/CharBody");
        var eyes = Resources.Load<Material>("FpsMats/CharEyes");
        var brow = Resources.Load<Material>("FpsMats/CharBrow");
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
            SetLayer(root, CharacterLayer);
            crowdNear.Add(root);
            men.Add(h);
            menRoots.Add(root);
        }
        billboardMesh = QuadMesh();
        billboardMat = Billboard();
        nearRoot.gameObject.SetActive(false);
        Debug.Log("PERFLAB: crowd near " + crowdNear.Count + " full, 6 instanced far");
    }

    static void SetLayer(Transform t, int layer)
    {
        foreach (var x in t.GetComponentsInChildren<Transform>(true)) x.gameObject.layer = layer;
    }

    // ---------------------------------------------------------------- toggles
    void ApplyAll()
    {
        // 1 wet ground
        if (mirrors.Count > 0) mirrors[0].gameObject.SetActive(on[0]);
        if (floor != null)
        {
            var fr = floor.GetComponent<Renderer>();
            if (fr != null) fr.sharedMaterial = on[0] ? floorMat : stoneMat;
        }
        // 2 baked light
        for (int i = 0; i < lamps.Count; i++) lamps[i].enabled = on[1] ? (i < 2) : true;
        RenderSettings.ambientLight = on[1] ? new Color(0.26f, 0.27f, 0.31f) : new Color(0.12f, 0.13f, 0.16f);
        // 3 shafts
        if (shafts.Count > 0) shafts[0].gameObject.SetActive(on[2]);
        // 4 crowd
        if (crowdNear.Count > 0) crowdNear[0].parent.gameObject.SetActive(on[3]);
        // 5 mirror
        if (mirrorPlane != null) mirrorPlane.gameObject.SetActive(on[4]);
        // 6 depth of field: the depth buffer is only paid for while it is on
        if (cam != null) cam.depthTextureMode = on[5] ? DepthTextureMode.Depth : DepthTextureMode.None;
    }

    void Toggle(int i)
    {
        on[i] = !on[i];
        ApplyAll();
        Debug.Log("PERFLAB: " + EffectName[i] + (on[i] ? " on" : " off"));
        ResetWindow();
    }

    void ResetWindow()
    {
        windowSum = 0f; windowFrames = 0f; windowWorst = 0f; windowTime = 0f;
    }

    // ---------------------------------------------------------------- the plan
    void BuildPlan()
    {
        planName.Clear(); planApply.Clear();
        Plan("baseline", () => All(false));
        for (int i = 0; i < 4; i++)
        {
            int k = i;
            Plan(EffectName[i], () => { All(false); on[k] = true; });
        }
        Plan("MIRROR half, every 2nd", () => { All(false); on[4] = true; });
        Plan("MIRROR + WET together", () => { All(false); on[0] = true; on[4] = true; });
        Plan("DOF still", () => { All(false); moving = false; on[5] = true; });
        Plan("camera MOVING, no dof", () => { All(false); moving = true; });
        Plan("camera MOVING, dof on", () => { All(false); moving = true; on[5] = true; });
        Plan("all six on", () => { All(true); moving = true; });
    }

    void Plan(string name, System.Action apply)
    {
        planName.Add(name);
        planApply.Add(apply);
    }

    void All(bool v)
    {
        for (int i = 0; i < Effects; i++) on[i] = v;
        if (!v) moving = false;
        ApplyAll();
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
            try { if (dcRecorder.Valid) drawCalls = (int)dcRecorder.LastValue; } catch (System.Exception) { }
            ResetWindow();
        }

        spin += dt;
        if (moving)
        {
            // the same walk for the moving state, so "still" and "running" differ by the camera alone
            camRoot.position = new Vector3(Mathf.Sin(spin * 0.9f) * 3.5f, 1.7f + Mathf.Sin(spin * 2.1f) * 0.05f, -9f + Mathf.Cos(spin * 0.9f) * 1.2f);
            camRoot.rotation = Quaternion.Euler(6f + Mathf.Sin(spin * 1.7f) * 2f, Mathf.Sin(spin * 0.6f) * 18f, 0f);
        }
        else
        {
            camRoot.position = new Vector3(0f, 1.7f, -9f);
            camRoot.rotation = Quaternion.Euler(6f, 0f, 0f);
        }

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

        if (on[4] && mirrorCam != null) RenderMirror();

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

        if (!measuring) return;
        if (Time.realtimeSinceStartup < measureUntil) return;
        if (measureStep >= 0 && measureStep < planName.Count)
        {
            report.Add(planName[measureStep] + "  avg " + fpsAvg.ToString("F1") + "  worst " + fpsWorst.ToString("F1")
                       + "  dc " + drawCalls);
            Debug.Log("PERFLAB RESULT " + report[report.Count - 1]);
        }
        measureStep++;
        if (measureStep >= planName.Count)
        {
            measuring = false;
            All(false);
            Debug.Log("PERFLAB DONE\n" + string.Join("\n", report.ToArray()));
            return;
        }
        planApply[measureStep]();
        ResetWindow();
        measureUntil = Time.realtimeSinceStartup + 8f;
    }

    // the reflection: mirrored camera, mirrored view, half resolution, every other frame
    void RenderMirror()
    {
        mirrorFrames++;
        if ((mirrorFrames & 1) == 1) return;          // every other frame, as asked
        var p = camRoot.position;
        var f = camRoot.forward;
        var u = camRoot.up;
        mirrorCam.transform.position = new Vector3(p.x, -p.y, p.z);
        mirrorCam.transform.rotation = Quaternion.LookRotation(new Vector3(f.x, -f.y, f.z), new Vector3(u.x, -u.y, u.z));
        mirrorCam.fieldOfView = cam.fieldOfView;
        mirrorCam.Render();
    }

    // 6 DOF: quarter-resolution blur, mixed by depth
    void OnRenderImage(RenderTexture src, RenderTexture dst)
    {
        if (!on[5] || blurMat == null || dofMat == null) { Graphics.Blit(src, dst); return; }
        int w = Mathf.Max(64, src.width / 4), h = Mathf.Max(36, src.height / 4);
        if (blurRT == null || blurRT.width != w || blurRT.height != h)
        {
            if (blurRT != null) { blurRT.Release(); Destroy(blurRT); }
            blurRT = new RenderTexture(w, h, 0, RenderTextureFormat.Default);
            blurRT.Create();
        }
        Graphics.Blit(src, blurRT, blurMat);
        dofMat.SetTexture("_BlurTex", blurRT);
        dofMat.SetFloat("_Focus", 6f);
        dofMat.SetFloat("_Range", 45f);
        Graphics.Blit(src, dst, dofMat);
    }

    // ---------------------------------------------------------------- the screen
    void OnGUI()
    {
        float W = Screen.width, H = Screen.height;
        var style = new GUIStyle(GUI.skin.label);
        style.fontSize = Mathf.RoundToInt(H * 0.028f);
        style.normal.textColor = Color.white;
        GUI.color = new Color(0f, 0f, 0f, 0.62f);
        GUI.DrawTexture(new Rect(0f, 0f, W, H * 0.42f), Texture2D.whiteTexture);
        GUI.color = Color.white;

        GUI.Label(new Rect(H * 0.02f, H * 0.010f, W * 0.62f, H * 0.045f),
                  "PERF LAB   " + Mathf.RoundToInt(fpsAvg) + " avg   " + Mathf.RoundToInt(fpsWorst) + " worst   dc " + drawCalls, style);

        float y = H * 0.056f;
        for (int i = 0; i < Effects; i++)
        {
            var r = new Rect(H * 0.02f, y, W * 0.31f, H * 0.048f);
            var old = GUI.color;
            GUI.color = on[i] ? new Color(0.2f, 0.75f, 0.35f) : new Color(0.28f, 0.28f, 0.32f);
            if (GUI.Button(r, "")) Toggle(i);
            GUI.color = old;
            GUI.Label(new Rect(r.x + H * 0.012f, r.y + H * 0.006f, r.width, r.height),
                      EffectName[i] + "  " + (on[i] ? "ON" : "OFF"), style);
            y += H * 0.052f;
        }

        float ry = H * 0.010f;
        for (int i = Mathf.Max(0, report.Count - 12); i < report.Count; i++)
        {
            GUI.Label(new Rect(W * 0.40f, ry, W * 0.59f, H * 0.030f), report[i], style);
            ry += H * 0.030f;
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
        var sh = Shader.Find("Blackout/PerfLabShaft");
        if (sh == null) sh = Shader.Find("Blackout/ShaftCard");
        if (sh == null) sh = Shader.Find("Sprites/Default");
        var m = new Material(sh);
        m.color = new Color(0.85f, 0.78f, 0.6f, 0.35f);
        if (m.HasProperty("_Tint")) m.SetColor("_Tint", new Color(0.85f, 0.78f, 0.6f, 1f));
        return m;
    }

    // a silhouette for the far crowd: a body shape on a card, instanced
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
