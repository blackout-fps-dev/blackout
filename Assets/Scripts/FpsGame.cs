using System;
using System.Collections.Generic;
using UnityEngine;

// First-person shooter skeleton. Everything is built from code at startup so the
// scene only needs this one component. Touch controls for a phone:
//   left side  : move stick
//   right side : drag to look
//   buttons    : FIRE, JUMP, RELOAD
public class FpsGame : MonoBehaviour
{
    public const string Version = "FPS v2 | metro reference prototype | NOT FOR DISTRIBUTION";

    // ---- player ----
    CharacterController cc;
    Transform cam, camRig, weapon, muzzle;
    Light muzzleLight;
    float yaw, pitch, velY, recoil, recoilVis, flashT, fireCd, reloadT;
    int ammo = 30, mag = 30, reserve = 120;
    float health = 100f, hurtT, damageCd;
    int kills;
    bool dead; float deadT;

    // ---- touch ----
    int moveFinger = -1, lookFinger = -1, fireFinger = -1;
    Vector2 moveOrigin, moveVec, lookLast;
    bool fireHeld, jumpPressed, reloadPressed;

    // ---- enemies ----
    class Enemy { public Transform t; public float hp; public float cd; public Renderer[] rs; public float flash; public Vector3 home; public bool alert; public float repath, shootCd = 1.5f; public int target = -1; public float gy; }
    readonly List<Enemy> enemies = new List<Enemy>();
    const int EnemyCount = 6;

    // ---- fx ----
    class Tracer { public LineRenderer lr; public float life; }
    readonly List<Tracer> tracers = new List<Tracer>();
    readonly List<GameObject> sparks = new List<GameObject>();
    readonly List<float> sparkLife = new List<float>();

    Material matGrey, matDark, matCrate, matRed, matSkin, matGun, matFx;
    Texture2D white;
    string error;
    float fpsSmooth = 60f;
    GUIStyle sBig, sMid, sSmall;

    void Awake()
    {
        try { Boot(); }
        catch (Exception e) { error = e.ToString(); Debug.LogError("FPSBOOT: " + e); }
    }

    // ---------------------------------------------------------------- boot
    void Boot()
    {
        Screen.orientation = ScreenOrientation.LandscapeLeft;
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
        Application.targetFrameRate = 120;
        QualitySettings.vSyncCount = 0;
        QualitySettings.antiAliasing = 4;
        QualitySettings.shadows = ShadowQuality.All;
        QualitySettings.shadowResolution = ShadowResolution.VeryHigh;
        QualitySettings.shadowDistance = 60f;
        QualitySettings.shadowCascades = 4;
        QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
        QualitySettings.pixelLightCount = 6;

        white = new Texture2D(1, 1); white.SetPixel(0, 0, Color.white); white.Apply();

        matGrey = LoadMat("Grey", new Color(0.55f, 0.56f, 0.58f), 0.1f);
        matDark = LoadMat("Dark", new Color(0.22f, 0.23f, 0.25f), 0.1f);
        matCrate = LoadMat("Crate", new Color(0.62f, 0.47f, 0.30f), 0.05f);
        matRed = LoadMat("Red", new Color(0.78f, 0.12f, 0.10f), 0.2f);
        matSkin = LoadMat("Skin", new Color(0.85f, 0.70f, 0.58f), 0.1f);
        matGun = LoadMat("Gun", new Color(0.10f, 0.10f, 0.11f), 0.6f);
        matFx = LoadMat("Fx", new Color(1f, 0.85f, 0.4f), 0f);

        BuildLighting();
        MetroMap.Build();
        BuildNav();
        BuildPlayer();
        yaw = MetroMap.PlayerYaw;
        for (int i = 0; i < EnemyCount; i++) SpawnEnemy(i);
    }

    static Shader FindShader()
    {
        var s = Shader.Find("Standard");
        if (!s) s = Shader.Find("Legacy Shaders/Diffuse");
        if (!s) s = Shader.Find("Sprites/Default");
        return s;
    }

    // Materials saved by the build script live in Resources so their shader is
    // packed into the player. If one is missing, make it from whatever shader exists.
    Material LoadMat(string name, Color c, float gloss)
    {
        var m = Resources.Load<Material>("FpsMats/" + name);
        if (m == null)
        {
            m = new Material(FindShader());
            m.color = c;
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", gloss);
        }
        return m;
    }

    void BuildLighting()
    {
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight = new Color(0.30f, 0.32f, 0.36f);
        RenderSettings.ambientSkyColor = new Color(0.60f, 0.68f, 0.80f);
        RenderSettings.ambientEquatorColor = new Color(0.45f, 0.47f, 0.50f);
        RenderSettings.ambientGroundColor = new Color(0.22f, 0.22f, 0.24f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.62f, 0.72f, 0.85f);
        RenderSettings.fogStartDistance = 45f;
        RenderSettings.fogEndDistance = 110f;

        var sunGo = new GameObject("Sun");
        var sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = new Color(1f, 0.96f, 0.88f);
        sun.intensity = 1.25f;
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = 0.9f;
        sunGo.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
    }

    GameObject Box(string n, Vector3 pos, Vector3 size, Material m, bool collide = true)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = n;
        g.transform.position = pos;
        g.transform.localScale = size;
        g.GetComponent<Renderer>().sharedMaterial = m;
        if (!collide) { var c = g.GetComponent<Collider>(); if (c) Destroy(c); }
        return g;
    }

    void BuildLevel()
    {
        const float S = 50f, H = 5f;
        Box("Floor", new Vector3(0, -0.5f, 0), new Vector3(S * 2, 1, S * 2), matGrey);
        // outer walls
        Box("WallN", new Vector3(0, H / 2, S), new Vector3(S * 2, H, 1), matDark);
        Box("WallS", new Vector3(0, H / 2, -S), new Vector3(S * 2, H, 1), matDark);
        Box("WallE", new Vector3(S, H / 2, 0), new Vector3(1, H, S * 2), matDark);
        Box("WallW", new Vector3(-S, H / 2, 0), new Vector3(1, H, S * 2), matDark);

        // central two-level block with ramps
        Box("Plat1", new Vector3(0, 0.75f, 0), new Vector3(16, 1.5f, 16), matDark);
        Box("Plat2", new Vector3(0, 2.25f, 0), new Vector3(8, 1.5f, 8), matGrey);
        var r1 = Box("Ramp1", new Vector3(0, 0.7f, -13f), new Vector3(6, 0.4f, 12f), matCrate);
        r1.transform.rotation = Quaternion.Euler(-7.2f, 0, 0);
        var r2 = Box("Ramp2", new Vector3(11f, 1.5f, 0), new Vector3(10f, 0.4f, 5), matCrate);
        r2.transform.rotation = Quaternion.Euler(0, 0, 8.5f);
        Box("Step1", new Vector3(-9.5f, 0.375f, 0), new Vector3(3, 0.75f, 5), matGrey);
        Box("Step2", new Vector3(-8f, 0.75f, 0), new Vector3(3, 1.5f, 5), matGrey);

        // cover: crates and pillars on a fixed seed so every run is the same level
        var rng = new System.Random(7);
        for (int i = 0; i < 26; i++)
        {
            float x = (float)(rng.NextDouble() * 80 - 40);
            float z = (float)(rng.NextDouble() * 80 - 40);
            if (Mathf.Abs(x) < 15 && Mathf.Abs(z) < 15) { x += Mathf.Sign(x == 0 ? 1 : x) * 18; }
            float sz = 1.2f + (float)rng.NextDouble() * 1.6f;
            var b = Box("Crate" + i, new Vector3(x, sz / 2, z), new Vector3(sz, sz, sz), matCrate);
            b.transform.rotation = Quaternion.Euler(0, (float)rng.NextDouble() * 90, 0);
        }
        for (int i = 0; i < 8; i++)
        {
            float a = i * Mathf.PI * 2 / 8;
            Box("Pillar" + i, new Vector3(Mathf.Cos(a) * 30, 2.5f, Mathf.Sin(a) * 30), new Vector3(1.6f, 5, 1.6f), matDark);
        }
        // long low walls make lanes
        Box("Lane1", new Vector3(-24, 0.8f, 18), new Vector3(14, 1.6f, 0.8f), matGrey);
        Box("Lane2", new Vector3(24, 0.8f, -18), new Vector3(14, 1.6f, 0.8f), matGrey);
        Box("Lane3", new Vector3(22, 0.8f, 24), new Vector3(0.8f, 1.6f, 12), matGrey);
        Box("Lane4", new Vector3(-22, 0.8f, -24), new Vector3(0.8f, 1.6f, 12), matGrey);
    }

    void BuildPlayer()
    {
        var go = new GameObject("Player");
        go.transform.position = MetroMap.PlayerStart;
        cc = go.AddComponent<CharacterController>();
        cc.height = 1.8f; cc.radius = 0.35f; cc.center = new Vector3(0, 0.9f, 0);
        cc.stepOffset = 0.45f; cc.slopeLimit = 50f; cc.skinWidth = 0.05f;

        camRig = new GameObject("CamRig").transform;
        camRig.SetParent(go.transform, false);
        camRig.localPosition = new Vector3(0, 1.62f, 0);

        var camGo = new GameObject("Camera");
        camGo.tag = "MainCamera";
        camGo.transform.SetParent(camRig, false);
        var c = camGo.AddComponent<Camera>();
        c.clearFlags = CameraClearFlags.SolidColor;
        c.backgroundColor = new Color(0.62f, 0.72f, 0.85f);
        c.fieldOfView = 72f;
        c.nearClipPlane = 0.05f;
        c.farClipPlane = 150f;
        c.allowMSAA = true;
        camGo.AddComponent<AudioListener>();
        cam = camGo.transform;

        // weapon model from boxes, parented to the camera
        weapon = new GameObject("Weapon").transform;
        weapon.SetParent(cam, false);
        weapon.localPosition = new Vector3(0.22f, -0.22f, 0.45f);
        Part(weapon, new Vector3(0, 0, 0), new Vector3(0.07f, 0.11f, 0.5f));
        Part(weapon, new Vector3(0, -0.10f, -0.12f), new Vector3(0.06f, 0.16f, 0.09f)).localRotation = Quaternion.Euler(12, 0, 0);
        Part(weapon, new Vector3(0, -0.05f, 0.30f), new Vector3(0.03f, 0.03f, 0.22f));
        Part(weapon, new Vector3(0, 0.07f, 0.05f), new Vector3(0.03f, 0.04f, 0.2f));
        muzzle = new GameObject("Muzzle").transform;
        muzzle.SetParent(weapon, false);
        muzzle.localPosition = new Vector3(0, -0.05f, 0.45f);
        muzzleLight = muzzle.gameObject.AddComponent<Light>();
        muzzleLight.type = LightType.Point; muzzleLight.range = 7f; muzzleLight.intensity = 0f;
        muzzleLight.color = new Color(1f, 0.8f, 0.45f); muzzleLight.shadows = LightShadows.None;
    }

    Transform Part(Transform parent, Vector3 lp, Vector3 size)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        var col = g.GetComponent<Collider>(); if (col) Destroy(col);
        g.transform.SetParent(parent, false);
        g.transform.localPosition = lp; g.transform.localScale = size;
        var r = g.GetComponent<Renderer>(); r.sharedMaterial = matGun;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return g.transform;
    }

    // ---------------------------------------------------------------- enemies
    void SpawnEnemy(int i)
    {
        var e = new Enemy();
        var root = new GameObject("Enemy" + i).transform;
        e.home = MetroMap.Spawns[i % MetroMap.Spawns.Count];
        root.position = e.home;
        var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        body.transform.SetParent(root, false);
        body.transform.localPosition = new Vector3(0, 0.9f, 0);
        body.transform.localScale = new Vector3(0.7f, 0.9f, 0.7f);
        body.GetComponent<Renderer>().sharedMaterial = matRed;
        body.name = "Body";
        var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        head.transform.SetParent(root, false);
        head.transform.localPosition = new Vector3(0, 1.85f, 0);
        head.transform.localScale = Vector3.one * 0.38f;
        head.GetComponent<Renderer>().sharedMaterial = matSkin;
        head.name = "Head";
        e.t = root; e.hp = 100f; e.gy = e.home.y; e.repath = i * 0.13f;
        foreach (var tr in root.GetComponentsInChildren<Transform>()) tr.gameObject.layer = 8;
        e.rs = root.GetComponentsInChildren<Renderer>();
        enemies.Add(e);
    }

    static Enemy EnemyFrom(Transform hit, List<Enemy> list)
    {
        var root = hit;
        while (root != null && !root.name.StartsWith("Enemy")) root = root.parent;
        if (root == null) return null;
        foreach (var e in list) if (e.t == root) return e;
        return null;
    }

    // ---------------------------------------------------------------- navigation
    List<Vector3> wp; List<int>[] adj; int[,] nxt; float[,] pd;
    static readonly int NavMask = ~((1 << 8) | (1 << 2));
    float lastShotT = -99f;

    void BuildNav()
    {
        wp = MetroMap.Waypoints;
        int n = wp.Count;
        adj = new List<int>[n]; for (int i = 0; i < n; i++) adj[i] = new List<int>();
        pd = new float[n, n]; nxt = new int[n, n];
        for (int i = 0; i < n; i++) for (int j = 0; j < n; j++) { pd[i, j] = i == j ? 0 : 1e9f; nxt[i, j] = -1; }
        Vector3 up = Vector3.up * 0.9f;
        for (int i = 0; i < n; i++)
            for (int j = i + 1; j < n; j++)
            {
                float d = Vector3.Distance(wp[i], wp[j]);
                if (d > 26f) continue;
                if (Physics.Linecast(wp[i] + up, wp[j] + up, NavMask)) continue;
                adj[i].Add(j); adj[j].Add(i);
                pd[i, j] = pd[j, i] = d; nxt[i, j] = j; nxt[j, i] = i;
            }
        for (int k = 0; k < n; k++) for (int i = 0; i < n; i++) { if (pd[i, k] > 1e8f) continue; for (int j = 0; j < n; j++) { float v = pd[i, k] + pd[k, j]; if (v < pd[i, j]) { pd[i, j] = v; nxt[i, j] = nxt[i, k]; } } }
    }

    int NearestVisible(Vector3 p, Vector3 goalPos, int goalNode)
    {
        int best = -1; float bc = 1e9f; Vector3 eye = p + Vector3.up * 0.9f;
        for (int i = 0; i < wp.Count; i++)
        {
            float d = Vector3.Distance(p, wp[i]);
            if (d > 28f) continue;
            if (goalNode >= 0 && pd[i, goalNode] > 1e8f) continue;
            float c = d + (goalNode >= 0 ? pd[i, goalNode] : 0f);
            if (c >= bc) continue;
            if (Physics.Linecast(eye, wp[i] + Vector3.up * 0.9f, NavMask)) continue;
            bc = c; best = i;
        }
        return best;
    }

    void Ground(Enemy e, float dt)
    {
        RaycastHit h;
        var p = e.t.position;
        if (Physics.Raycast(p + Vector3.up * 1.2f, Vector3.down, out h, 3.5f, NavMask)) e.gy = Mathf.Lerp(e.gy, h.point.y, Mathf.Clamp01(dt * 14f));
        p.y = e.gy; e.t.position = p;
    }

    void UpdateEnemies(float dt)
    {
        var pp = cc.transform.position;
        var chest = pp + Vector3.up * 1.2f;
        foreach (var e in enemies)
        {
            if (e.hp <= 0) continue;
            var ep = e.t.position;
            var eye = ep + Vector3.up * 1.5f;
            var to = pp - ep; var flat = to; flat.y = 0;
            float d = to.magnitude;
            bool los = d < 60f && !Physics.Linecast(eye, chest - to.normalized * 0.4f, NavMask);
            if (!e.alert && ((los && d < 38f) || (Time.time - lastShotT < 3f && d < 70f))) e.alert = true;
            if (e.alert && !dead)
            {
                Vector3 goal = Vector3.zero; bool move = false;
                if (los)
                {
                    if (d > 8.5f) { goal = pp; move = true; }
                    e.repath = 0;
                    var look = flat.normalized; if (look.sqrMagnitude > 0.1f) e.t.rotation = Quaternion.Slerp(e.t.rotation, Quaternion.LookRotation(look), dt * 10f);
                    e.shootCd -= dt;
                    if (d < 40f && e.shootCd <= 0f)
                    {
                        e.shootCd = UnityEngine.Random.Range(0.9f, 1.6f);
                        var tgt = chest + new Vector3(UnityEngine.Random.Range(-0.4f, 0.4f), UnityEngine.Random.Range(-0.5f, 0.4f), UnityEngine.Random.Range(-0.4f, 0.4f));
                        AddTracer(eye + e.t.forward * 0.6f, tgt);
                        float hitP = Mathf.Clamp(0.55f - d * 0.01f, 0.15f, 0.5f);
                        if (UnityEngine.Random.value < hitP) Damage(7f);
                    }
                }
                else
                {
                    e.repath -= dt;
                    if (e.repath <= 0f || e.target < 0 || Vector3.Distance(ep, wp[e.target]) < 1.0f)
                    {
                        e.repath = 0.5f;
                        int goalN = NearestVisible(pp, pp, -1);
                        int from = goalN >= 0 ? NearestVisible(ep, pp, goalN) : -1;
                        if (from >= 0 && goalN >= 0) e.target = from == goalN ? goalN : (Vector3.Distance(ep, wp[from]) < 1.2f ? nxt[from, goalN] : from);
                    }
                    if (e.target >= 0) { goal = wp[e.target]; move = true; }
                }
                if (move)
                {
                    var dir = goal - ep; dir.y = 0;
                    if (dir.sqrMagnitude > 0.04f)
                    {
                        dir.Normalize();
                        if (!Physics.Raycast(ep + Vector3.up * 0.6f, dir, 0.7f, NavMask))
                            e.t.position += dir * 3.4f * dt;
                        if (!los) e.t.rotation = Quaternion.Slerp(e.t.rotation, Quaternion.LookRotation(dir), dt * 8f);
                    }
                }
                Ground(e, dt);
            }
            if (e.flash > 0)
            {
                e.flash -= dt;
                foreach (var r in e.rs) r.enabled = ((int)(Time.time * 40) % 2) == 0 || e.flash <= 0.02f;
                if (e.flash <= 0) foreach (var r in e.rs) r.enabled = true;
            }
        }
    }

    void Damage(float a)
    {
        health -= a; hurtT = 0.35f;
        if (health <= 0 && !dead) { health = 0; dead = true; deadT = 0; }
    }

    void Respawn()
    {
        dead = false; health = 100; ammo = mag; reserve = 120; reloadT = 0; kills = 0;
        cc.enabled = false; cc.transform.position = MetroMap.PlayerStart; cc.enabled = true;
        yaw = MetroMap.PlayerYaw; pitch = 0; velY = 0;
        for (int i = 0; i < enemies.Count; i++) { enemies[i].hp = 100; enemies[i].t.position = enemies[i].home; foreach (var r in enemies[i].rs) r.enabled = true; enemies[i].t.gameObject.SetActive(true); }
    }

    // ---------------------------------------------------------------- input
    Rect MoveZone() { return new Rect(0, 0, Screen.width * 0.40f, Screen.height * 0.65f); }
    Rect FireBtn() { float s = Screen.height * 0.22f; return new Rect(Screen.width - s * 1.35f, Screen.height * 0.08f, s, s); }
    Rect JumpBtn() { float s = Screen.height * 0.16f; return new Rect(Screen.width - s * 1.2f - Screen.height * 0.25f, Screen.height * 0.34f, s, s); }
    Rect ReloadBtn() { float s = Screen.height * 0.14f; return new Rect(Screen.width - s * 1.2f - Screen.height * 0.30f, Screen.height * 0.12f, s, s); }

    // touch y is bottom-up; the Rect helpers above are bottom-up too (converted when drawing)
    void ReadInput()
    {
        jumpPressed = false; reloadPressed = false;
        bool fireTouch = false;
        for (int i = 0; i < Input.touchCount; i++)
        {
            var t = Input.GetTouch(i);
            Vector2 p = t.position;
            if (t.phase == TouchPhase.Began)
            {
                if (FireBtn().Contains(p)) { fireFinger = t.fingerId; }
                else if (JumpBtn().Contains(p)) { jumpPressed = true; }
                else if (ReloadBtn().Contains(p)) { reloadPressed = true; }
                else if (MoveZone().Contains(p) && moveFinger == -1) { moveFinger = t.fingerId; moveOrigin = p; moveVec = Vector2.zero; }
                else if (lookFinger == -1) { lookFinger = t.fingerId; lookLast = p; }
            }
            else if (t.phase == TouchPhase.Moved || t.phase == TouchPhase.Stationary)
            {
                if (t.fingerId == moveFinger)
                {
                    var d = (p - moveOrigin) / (Screen.height * 0.12f);
                    moveVec = Vector2.ClampMagnitude(d, 1f);
                }
                else if (t.fingerId == lookFinger)
                {
                    var d = p - lookLast; lookLast = p;
                    float k = 0.12f * (Screen.dpi > 0 ? 400f / Screen.dpi : 1f);
                    yaw += d.x * k; pitch -= d.y * k;
                }
            }
            else if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled)
            {
                if (t.fingerId == moveFinger) { moveFinger = -1; moveVec = Vector2.zero; }
                if (t.fingerId == lookFinger) lookFinger = -1;
                if (t.fingerId == fireFinger) fireFinger = -1;
            }
            if (t.fingerId == fireFinger && t.phase != TouchPhase.Ended && t.phase != TouchPhase.Canceled) fireTouch = true;
        }
        fireHeld = fireTouch;

        // keyboard and mouse so it can also be tried in the editor
        if (Input.touchCount == 0)
        {
            float h = Input.GetAxisRaw("Horizontal"), v = Input.GetAxisRaw("Vertical");
            if (Mathf.Abs(h) + Mathf.Abs(v) > 0) moveVec = new Vector2(h, v).normalized;
            yaw += Input.GetAxis("Mouse X") * 2f; pitch -= Input.GetAxis("Mouse Y") * 2f;
            fireHeld = Input.GetMouseButton(0);
            if (Input.GetKeyDown(KeyCode.Space)) jumpPressed = true;
            if (Input.GetKeyDown(KeyCode.R)) reloadPressed = true;
        }
        pitch = Mathf.Clamp(pitch, -85f, 85f);
    }

    // ---------------------------------------------------------------- loop
    void Update()
    {
        if (error != null || cc == null) return;
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        fpsSmooth = Mathf.Lerp(fpsSmooth, 1f / Mathf.Max(Time.unscaledDeltaTime, 0.0001f), 0.05f);

        if (dead)
        {
            deadT += dt;
            if (deadT > 2.5f) Respawn();
            return;
        }

        ReadInput();

        // look
        cc.transform.rotation = Quaternion.Euler(0, yaw, 0);
        camRig.localRotation = Quaternion.Euler(pitch - recoilVis, 0, 0);

        // move
        Vector3 wish = cc.transform.right * moveVec.x + cc.transform.forward * moveVec.y;
        float speed = 5.2f * Mathf.Clamp01(moveVec.magnitude + 0.001f) * (moveVec.y > 0.95f ? 1.2f : 1f);
        Vector3 vel = wish.normalized * (wish.sqrMagnitude > 0.0001f ? speed : 0f);
        if (cc.isGrounded) { velY = -1f; if (jumpPressed) velY = 6.2f; }
        else velY -= 18f * dt;
        vel.y = velY;
        cc.Move(vel * dt);

        // weapon sway and bob
        float bob = cc.isGrounded ? moveVec.magnitude : 0f;
        weapon.localPosition = Vector3.Lerp(weapon.localPosition,
            new Vector3(0.22f, -0.22f + Mathf.Sin(Time.time * 9f) * 0.008f * bob, 0.45f - recoil * 0.06f), 0.4f);
        recoilVis = Mathf.Lerp(recoilVis, 0f, dt * 9f);
        recoil = Mathf.Lerp(recoil, 0f, dt * 12f);

        // weapon logic
        fireCd -= dt;
        if (reloadT > 0)
        {
            reloadT -= dt;
            weapon.localRotation = Quaternion.Euler(Mathf.Sin((1.6f - reloadT) / 1.6f * Mathf.PI) * 35f, 0, 0);
            if (reloadT <= 0)
            {
                int need = mag - ammo, take = Mathf.Min(need, reserve);
                ammo += take; reserve -= take; weapon.localRotation = Quaternion.identity;
            }
        }
        else
        {
            if (reloadPressed && ammo < mag && reserve > 0) reloadT = 1.6f;
            if (fireHeld && fireCd <= 0f)
            {
                if (ammo > 0) Shoot();
                else if (reserve > 0) reloadT = 1.6f;
            }
        }
        if (flashT > 0) { flashT -= dt; if (flashT <= 0) muzzleLight.intensity = 0f; }

        UpdateEnemies(dt);
        UpdateFx(dt);
        if (hurtT > 0) hurtT -= dt;
    }

    void Shoot()
    {
        fireCd = 0.095f; ammo--;
        recoil = 1f; recoilVis += 0.7f; yaw += UnityEngine.Random.Range(-0.15f, 0.15f);
        pitch -= 0.12f;
        muzzleLight.intensity = 2.5f; flashT = 0.04f;

        Vector3 spread = UnityEngine.Random.insideUnitSphere * 0.012f;
        var ray = new Ray(cam.position, cam.forward + cam.TransformDirection(spread));
        Vector3 end = ray.origin + ray.direction * 80f;
        RaycastHit hit;
        if (Physics.Raycast(ray, out hit, 80f, ~0, QueryTriggerInteraction.Ignore))
        {
            end = hit.point;
            var e = EnemyFrom(hit.collider.transform, enemies);
            if (e != null && e.hp > 0)
            {
                bool head = hit.collider.gameObject.name == "Head";
                e.hp -= head ? 100f : 34f; e.flash = 0.08f;
                if (e.hp <= 0) { kills++; e.t.gameObject.SetActive(false); Invoke("RespawnEnemies", 3f); }
            }
            Spark(hit.point + hit.normal * 0.02f);
        }
        AddTracer(muzzle.position, end);
    }

    void RespawnEnemies()
    {
        foreach (var e in enemies)
            if (e.hp <= 0) { e.hp = 100; e.t.position = e.home; e.t.gameObject.SetActive(true); break; }
    }

    // ---------------------------------------------------------------- fx
    void AddTracer(Vector3 a, Vector3 b)
    {
        var go = new GameObject("Tracer");
        var lr = go.AddComponent<LineRenderer>();
        lr.positionCount = 2; lr.SetPosition(0, a); lr.SetPosition(1, b);
        lr.startWidth = 0.02f; lr.endWidth = 0.005f;
        lr.sharedMaterial = matFx;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        tracers.Add(new Tracer { lr = lr, life = 0.05f });
    }

    void Spark(Vector3 p)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        var c = g.GetComponent<Collider>(); if (c) Destroy(c);
        g.transform.position = p; g.transform.localScale = Vector3.one * 0.12f;
        var r = g.GetComponent<Renderer>(); r.sharedMaterial = matFx;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        sparks.Add(g); sparkLife.Add(0.12f);
    }

    void UpdateFx(float dt)
    {
        for (int i = tracers.Count - 1; i >= 0; i--)
        {
            tracers[i].life -= dt;
            if (tracers[i].life <= 0) { Destroy(tracers[i].lr.gameObject); tracers.RemoveAt(i); }
        }
        for (int i = sparks.Count - 1; i >= 0; i--)
        {
            sparkLife[i] -= dt;
            if (sparkLife[i] <= 0) { Destroy(sparks[i]); sparks.RemoveAt(i); sparkLife.RemoveAt(i); }
        }
    }

    // ---------------------------------------------------------------- HUD
    void Styles()
    {
        if (sBig != null) return;
        sBig = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(Screen.height * 0.07f), fontStyle = FontStyle.Bold };
        sMid = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(Screen.height * 0.04f), fontStyle = FontStyle.Bold };
        sSmall = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(Screen.height * 0.028f) };
        sBig.normal.textColor = sMid.normal.textColor = sSmall.normal.textColor = Color.white;
    }

    void Fill(Rect r, Color c) { var o = GUI.color; GUI.color = c; GUI.DrawTexture(r, white); GUI.color = o; }

    // convert a bottom-up rect (touch space) to GUI space
    Rect G(Rect r) { return new Rect(r.x, Screen.height - r.y - r.height, r.width, r.height); }

    void OnGUI()
    {
        Styles();
        if (error != null)
        {
            Fill(new Rect(0, 0, Screen.width, Screen.height), Color.black);
            sSmall.normal.textColor = new Color(1, 0.3f, 0.3f);
            GUI.Label(new Rect(20, 20, Screen.width - 40, Screen.height - 40), Version + " BOOT ERROR\n" + error, sSmall);
            return;
        }
        float W = Screen.width, H = Screen.height;

        // crosshair
        float cx = W / 2, cy = H / 2, gap = H * 0.012f, len = H * 0.022f, th = Mathf.Max(2, H * 0.003f);
        Color ch = new Color(1, 1, 1, 0.9f);
        Fill(new Rect(cx - gap - len, cy - th / 2, len, th), ch);
        Fill(new Rect(cx + gap, cy - th / 2, len, th), ch);
        Fill(new Rect(cx - th / 2, cy - gap - len, th, len), ch);
        Fill(new Rect(cx - th / 2, cy + gap, th, len), ch);

        // damage vignette
        if (hurtT > 0) Fill(new Rect(0, 0, W, H), new Color(0.8f, 0, 0, hurtT * 0.8f));

        // health bar
        float bw = W * 0.22f, bh = H * 0.035f, bx = W * 0.04f, by = H * 0.06f;
        Fill(new Rect(bx, by, bw, bh), new Color(0, 0, 0, 0.5f));
        Fill(new Rect(bx, by, bw * Mathf.Clamp01(health / 100f), bh), new Color(0.2f, 0.85f, 0.3f));
        GUI.Label(new Rect(bx, by + bh, bw, H * 0.05f), Mathf.CeilToInt(health) + " HP", sMid);

        // ammo and kills
        GUI.Label(new Rect(W - W * 0.30f, H * 0.04f, W * 0.28f, H * 0.1f),
            reloadT > 0 ? "RELOADING" : ammo + " / " + reserve, sBig);
        GUI.Label(new Rect(W * 0.04f, H * 0.14f + bh, W * 0.3f, H * 0.06f), "KILLS " + kills, sMid);
        GUI.Label(new Rect(W * 0.40f, 4, W * 0.3f, H * 0.04f), Version + "  " + Mathf.RoundToInt(fpsSmooth) + " fps", sSmall);

        // touch controls
        DrawStick(); DrawBtn(FireBtn(), "FIRE", fireHeld); DrawBtn(JumpBtn(), "JUMP", false); DrawBtn(ReloadBtn(), "R", reloadT > 0);

        if (dead)
        {
            Fill(new Rect(0, 0, W, H), new Color(0, 0, 0, 0.6f));
            GUI.Label(new Rect(W * 0.35f, H * 0.4f, W * 0.4f, H * 0.2f), "YOU DIED", sBig);
        }
    }

    void DrawStick()
    {
        var z = MoveZone();
        Vector2 o = moveFinger >= 0 ? moveOrigin : new Vector2(Screen.height * 0.25f, Screen.height * 0.25f);
        float r = Screen.height * 0.12f;
        Fill(new Rect(o.x - r, Screen.height - o.y - r, r * 2, r * 2), new Color(1, 1, 1, 0.10f));
        Vector2 k = o + moveVec * r;
        float kr = r * 0.45f;
        Fill(new Rect(k.x - kr, Screen.height - k.y - kr, kr * 2, kr * 2), new Color(1, 1, 1, moveFinger >= 0 ? 0.5f : 0.25f));
    }

    void DrawBtn(Rect touchRect, string label, bool on)
    {
        var r = G(touchRect);
        Fill(r, new Color(1, 1, 1, on ? 0.45f : 0.18f));
        var s = new GUIStyle(sMid) { alignment = TextAnchor.MiddleCenter };
        GUI.Label(r, label, s);
    }
}
