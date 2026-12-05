using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

// Football 3D - full match bootstrap. Builds the entire scene in code:
// pitch, goals, ball, 22 players (Barca vs Real), camera, touch UI, AI.
public class FootballBootstrap : MonoBehaviour
{
    const float PL = 52.5f;   // half pitch length (x)
    const float PW = 34f;     // half pitch width  (z)
    const float MATCH_SECS = 240f;

    Camera cam;
    GameObject ball;
    Vector3 ballVel;
    Player ballOwner;
    int lastTouchTeam;
    float ballSpin;

    List<Player> players = new List<Player>();
    Player controlled;

    int score0, score1;
    float clock;
    string state = "kickoff"; // kickoff, play, goal, out
    float stateT;
    string outKind; Vector3 outPos; int outTeam;

    // UI
    Text scoreText, clockText, bannerText;
    Rect joyBase = new Rect(40, 40, 220, 220);
    Vector2 joyVec; int joyTouch = -1; Vector2 joyStart;
    Dictionary<string, Rect> btnRects = new Dictionary<string, Rect>();
    bool sprintHeld; float shootHold; bool shootHeld;
    Sprite circleSpr;
    Font uiFont;

    class Player
    {
        public GameObject root, body, shorts, head;
        public int team, idx;
        public string role; // GK DF MF FW
        public Vector3 home;      // formation spot
        public Vector3 pos, vel;
        public float speed = 7.2f;
        public float stam = 1f;
    }

    // The bootstrap object lives in Football.unity. It is deliberately NOT created by a
    // RuntimeInitializeOnLoadMethod: that hook fires for every scene in the build, including
    // diagnostic scenes, which made it impossible to ship a minimal startup build.
    [System.Obsolete("Bootstrap is placed in the scene; kept only so the Football scene keeps its reference.")]
    static void BootIfMissing()
    {
        if (Object.FindFirstObjectByType<FootballBootstrap>() == null)
        {
            var go = new GameObject("FootballBootstrap");
            go.AddComponent<FootballBootstrap>();
        }
    }

    string bootErr = "";

    void Awake()
    {
        Application.logMessageReceived += (cond, stack, type) =>
        {
            if (type == LogType.Exception || type == LogType.Error)
                bootErr = (bootErr + "\n" + cond + "\n" + stack).Trim();
        };
        try
        {
            Screen.orientation = ScreenOrientation.LandscapeLeft;
            QualitySettings.shadows = ShadowQuality.All;
            Application.targetFrameRate = 60;
            BuildLighting();
            BuildPitch();
            BuildGoals();
            BuildBall();
            BuildTeams();
            BuildCamera();
            BuildUI();
            Kickoff(0);
        }
        catch (System.Exception e)
        {
            bootErr = "BOOT EXCEPTION: " + e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace;
        }
    }

    // On-device diagnostics: anything that goes wrong is printed over the game
    // so a black screen becomes readable text instead of a mystery.
    void OnGUI()
    {
        if (string.IsNullOrEmpty(bootErr)) return;
        var st = new GUIStyle(GUI.skin.label);
        st.fontSize = Mathf.Max(18, Screen.height / 30);
        st.wordWrap = true;
        st.normal.textColor = Color.white;
        var r = new Rect(8, 8, Screen.width - 16, Screen.height - 16);
        GUI.color = new Color(0.45f, 0f, 0f, 0.88f);
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(16, 16, r.width - 16, r.height - 16), bootErr, st);
    }

    static Shader StdShader()
    {
        var s = Shader.Find("Standard");
        if (!s) s = Shader.Find("Universal Render Pipeline/Lit");
        if (!s) s = Shader.Find("Legacy Shaders/Diffuse");
        if (!s) s = Shader.Find("Sprites/Default");
        return s;
    }

    // ---------- scene ----------
    void BuildLighting()
    {
        RenderSettings.ambientLight = new Color(0.55f, 0.6f, 0.65f);
        var go = new GameObject("Sun");
        var l = go.AddComponent<Light>();
        l.type = LightType.Directional;
        l.intensity = 1.25f;
        l.shadows = LightShadows.Soft;
        go.transform.rotation = Quaternion.Euler(55, -30, 0);
    }

    Texture2D PitchTexture()
    {
        int W = 1024, H = 672;
        var t = new Texture2D(W, H, TextureFormat.RGBA32, false);
        var px = new Color32[W * H];
        Color32 g1 = new Color32(46, 122, 52, 255), g2 = new Color32(38, 105, 44, 255);
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                int stripe = (x * 14 / W) % 2;
                Color32 c = stripe == 0 ? g1 : g2;
                // subtle noise
                int n = ((x * 73 + y * 151) % 11) - 5;
                c.r = (byte)Mathf.Clamp(c.r + n, 0, 255);
                c.g = (byte)Mathf.Clamp(c.g + n, 0, 255);
                c.b = (byte)Mathf.Clamp(c.b + n, 0, 255);
                px[y * W + x] = c;
            }
        // lines in texture-space: u = (x+PL)/(2PL) -> px, v = (z+PW)/(2PW)
        System.Func<float, float, Vector2> uv = (wx, wz) => new Vector2((wx + PL) / (2 * PL) * W, (wz + PW) / (2 * PW) * H);
        Color32 wh = new Color32(240, 240, 240, 255);
        System.Action<float, float, float, float> rect = (x0, z0, x1, z1) =>
        {
            var a = uv(x0, z0); var b = uv(x1, z1);
            int xa = Mathf.RoundToInt(Mathf.Min(a.x, b.x)), xb = Mathf.RoundToInt(Mathf.Max(a.x, b.x));
            int ya = Mathf.RoundToInt(Mathf.Min(a.y, b.y)), yb = Mathf.RoundToInt(Mathf.Max(a.y, b.y));
            for (int yy = Mathf.Max(0, ya); yy <= Mathf.Min(H - 1, yb); yy++)
                for (int xx = Mathf.Max(0, xa); xx <= Mathf.Min(W - 1, xb); xx++) px[yy * W + xx] = wh;
        };
        float lw = 0.12f;
        rect(-PL, -PW, PL, -PW + lw); rect(-PL, PW - lw, PL, PW); rect(-PL, -PW, -PL + lw, PW); rect(PL - lw, -PW, PL, PW);
        rect(-lw / 2, -PW, lw / 2, PW); // halfway
        rect(-PL, -20.16f, -PL + 16.5f, 20.16f); rect(-PL + 16.5f - lw, -20.16f, -PL + 16.5f, 20.16f); // left box (approx outline)
        rect(PL - 16.5f, -20.16f, PL, 20.16f);
        rect(-PL, -9.16f, -PL + 5.5f, 9.16f); rect(PL - 5.5f, -9.16f, PL, 9.16f);
        // center circle
        int cr = Mathf.RoundToInt(9.15f / (2 * PL) * W);
        int cx0 = W / 2, cy0 = H / 2;
        for (int a = 0; a < 360; a++)
        {
            float rad = a * Mathf.Deg2Rad;
            int cxx = cx0 + Mathf.RoundToInt(Mathf.Cos(rad) * cr);
            int cyy = cy0 + Mathf.RoundToInt(Mathf.Sin(rad) * cr * (W / (float)H) * (PW / PL));
            for (int dx = -2; dx <= 2; dx++) for (int dy = -2; dy <= 2; dy++)
                {
                    int fx = Mathf.Clamp(cxx + dx, 0, W - 1), fy = Mathf.Clamp(cyy + dy, 0, H - 1);
                    px[fy * W + fx] = wh;
                }
        }
        t.SetPixels32(px); t.Apply();
        t.wrapMode = TextureWrapMode.Clamp;
        return t;
    }

    void BuildPitch()
    {
        var p = GameObject.CreatePrimitive(PrimitiveType.Cube);
        p.name = "Pitch";
        p.transform.localScale = new Vector3(2 * PL + 8, 0.2f, 2 * PW + 8);
        p.transform.position = new Vector3(0, -0.1f, 0);
        var m = new Material(StdShader());
        m.mainTexture = PitchTexture();
        m.mainTextureScale = new Vector2((2 * PL) / (2 * PL + 8), (2 * PW) / (2 * PW + 8));
        m.mainTextureOffset = new Vector2(4f / (2 * PL + 8), 4f / (2 * PW + 8));
        p.GetComponent<Renderer>().material = m;
        // surrounding apron
        var ap = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ap.transform.localScale = new Vector3(2 * PL + 60, 0.1f, 2 * PW + 60);
        ap.transform.position = new Vector3(0, -0.16f, 0);
        ap.GetComponent<Renderer>().material = Mat(new Color(0.16f, 0.3f, 0.18f));
    }

    Material Mat(Color c)
    {
        var m = new Material(StdShader());
        m.color = c;
        return m;
    }

    void BuildGoals()
    {
        for (int s = -1; s <= 1; s += 2)
        {
            var g = new GameObject("Goal" + s);
            float gx = s * PL;
            var post1 = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            post1.transform.position = new Vector3(gx, 1.22f, -3.66f);
            post1.transform.localScale = new Vector3(0.12f, 1.22f, 0.12f);
            post1.GetComponent<Renderer>().material = Mat(Color.white);
            post1.transform.SetParent(g.transform);
            var post2 = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            post2.transform.position = new Vector3(gx, 1.22f, 3.66f);
            post2.transform.localScale = new Vector3(0.12f, 1.22f, 0.12f);
            post2.GetComponent<Renderer>().material = Mat(Color.white);
            post2.transform.SetParent(g.transform);
            var bar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            bar.transform.position = new Vector3(gx, 2.44f, 0);
            bar.transform.rotation = Quaternion.Euler(90, 0, 0);
            bar.transform.localScale = new Vector3(0.12f, 3.66f, 0.12f);
            bar.GetComponent<Renderer>().material = Mat(Color.white);
            bar.transform.SetParent(g.transform);
        }
    }

    void BuildBall()
    {
        ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        ball.name = "Ball";
        ball.transform.localScale = Vector3.one * 0.44f;
        ball.GetComponent<Renderer>().material = Mat(Color.white);
        ballVel = Vector3.zero;
    }

    Color KitColor(int team, bool shorts)
    {
        if (team == 0) return shorts ? new Color(0.1f, 0.15f, 0.55f) : new Color(0.65f, 0.1f, 0.2f); // Barca
        return shorts ? new Color(0.92f, 0.92f, 0.95f) : Color.white; // Real
    }

    Player MakePlayer(int team, int idx, string role, Vector3 home)
    {
        var p = new Player { team = team, idx = idx, role = role, home = home, pos = home };
        p.root = new GameObject((team == 0 ? "BAR" : "RMA") + idx);
        p.body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        p.body.transform.SetParent(p.root.transform);
        p.body.transform.localPosition = new Vector3(0, 1.05f, 0);
        p.body.transform.localScale = new Vector3(0.55f, 0.55f, 0.55f);
        p.body.GetComponent<Renderer>().material = Mat(KitColor(team, false));
        p.shorts = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        p.shorts.transform.SetParent(p.root.transform);
        p.shorts.transform.localPosition = new Vector3(0, 0.45f, 0);
        p.shorts.transform.localScale = new Vector3(0.45f, 0.3f, 0.45f);
        p.shorts.GetComponent<Renderer>().material = Mat(KitColor(team, true));
        p.head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        p.head.transform.SetParent(p.root.transform);
        p.head.transform.localPosition = new Vector3(0, 1.75f, 0);
        p.head.transform.localScale = Vector3.one * 0.34f;
        p.head.GetComponent<Renderer>().material = Mat(new Color(0.85f, 0.65f, 0.5f));
        if (role == "GK") p.body.GetComponent<Renderer>().material = Mat(team == 0 ? new Color(0.9f, 0.7f, 0.1f) : new Color(0.1f, 0.6f, 0.2f));
        players.Add(p);
        return p;
    }

    void BuildTeams()
    {
        // 4-3-3 for both, mirrored. Team0 (Barca) attacks +x.
        Vector3[] shape = {
            new Vector3(-48,0,0),
            new Vector3(-36,0,-14), new Vector3(-38,0,-5), new Vector3(-38,0,5), new Vector3(-36,0,14),
            new Vector3(-22,0,-10), new Vector3(-25,0,0), new Vector3(-22,0,10),
            new Vector3(-8,0,-12), new Vector3(-10,0,0), new Vector3(-8,0,12) };
        string[] roles = { "GK", "DF", "DF", "DF", "DF", "MF", "MF", "MF", "FW", "FW", "FW" };
        for (int t = 0; t < 2; t++)
            for (int i = 0; i < 11; i++)
            {
                Vector3 h = shape[i];
                if (t == 1) h = new Vector3(-h.x, 0, -h.z);
                MakePlayer(t, i, roles[i], h);
            }
    }

    void BuildCamera()
    {
        var go = new GameObject("Main Camera");
        cam = go.AddComponent<Camera>();
        go.tag = "MainCamera";
        cam.fieldOfView = 45;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.35f, 0.5f, 0.7f);
        go.transform.position = new Vector3(0, 30, -38);
        go.transform.rotation = Quaternion.Euler(38, 0, 0);
    }

    Sprite CircleSprite()
    {
        int S = 64;
        var t = new Texture2D(S, S, TextureFormat.RGBA32, false);
        var px = new Color32[S * S];
        for (int y = 0; y < S; y++) for (int x = 0; x < S; x++)
        {
            float d = Vector2.Distance(new Vector2(x, y), new Vector2(S / 2, S / 2)) / (S / 2);
            byte a = d <= 1 ? (byte)255 : (byte)0;
            px[y * S + x] = new Color32(255, 255, 255, a);
        }
        t.SetPixels32(px); t.Apply();
        return Sprite.Create(t, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f));
    }

    Image UIRect(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 offMin, Vector2 offMax, Color c, bool circle)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var img = go.AddComponent<Image>();
        img.color = c;
        if (circle) img.sprite = circleSpr;
        var r = go.GetComponent<RectTransform>();
        r.anchorMin = anchorMin; r.anchorMax = anchorMax;
        r.offsetMin = offMin; r.offsetMax = offMax;
        return img;
    }

    Text UIText(Transform parent, string name, string s, int size, TextAnchor align)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<Text>();
        t.text = s; t.fontSize = size; t.alignment = align;
        t.color = Color.white; t.fontStyle = FontStyle.Bold;
        t.font = uiFont;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        var r = go.GetComponent<RectTransform>();
        r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
        r.offsetMin = Vector2.zero; r.offsetMax = Vector2.zero;
        var sh = go.AddComponent<Shadow>();
        sh.effectColor = new Color(0, 0, 0, 0.8f);
        return t;
    }

    void BuildUI()
    {
        circleSpr = CircleSprite();
        try { uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); }
        catch { uiFont = Font.CreateDynamicFontFromOSFont("Arial", 16); }
        if (uiFont == null) uiFont = Font.CreateDynamicFontFromOSFont("Arial", 16);

        var cgo = new GameObject("Canvas");
        var cv = cgo.AddComponent<Canvas>();
        cv.renderMode = RenderMode.ScreenSpaceOverlay;
        var sc = cgo.AddComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        sc.referenceResolution = new Vector2(1280, 720);
        sc.matchWidthOrHeight = 0.5f;

        // scoreboard
        var sb = UIRect(cgo.transform, "Scoreboard", new Vector2(0, 1), new Vector2(0, 1), new Vector2(12, -58), new Vector2(280, -10), new Color(0, 0, 0, 0.45f), false);
        scoreText = UIText(sb.transform, "Score", "BAR 0 - 0 RMA", 24, TextAnchor.MiddleLeft);
        var clk = UIRect(cgo.transform, "Clock", new Vector2(0, 1), new Vector2(0, 1), new Vector2(288, -58), new Vector2(380, -10), new Color(0.95f, 0.8f, 0.2f, 0.9f), false);
        clockText = UIText(clk.transform, "ClockT", "00:00", 24, TextAnchor.MiddleCenter);
        clockText.color = Color.black;

        bannerText = UIText(cgo.transform, "Banner", "", 64, TextAnchor.MiddleCenter);
        bannerText.color = new Color(1, 0.9f, 0.2f);

        // joystick (visual only; input tracked manually in pixel space)
        var jb = UIRect(cgo.transform, "JoyBase", new Vector2(0, 0), new Vector2(0, 0), new Vector2(50, 50), new Vector2(210, 210), new Color(1, 1, 1, 0.12f), true);
        UIRect(jb.transform, "Knob", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-30, -30), new Vector2(30, 30), new Color(1, 1, 1, 0.35f), true);

        // buttons: label -> pixel rect (from bottom-left)
        btnRects["shoot"] = new Rect(Screen.width - 190, 30, 150, 110);
        btnRects["pass"] = new Rect(Screen.width - 330, 110, 120, 90);
        btnRects["through"] = new Rect(Screen.width - 360, 15, 110, 80);
        btnRects["sprint"] = new Rect(Screen.width - 180, 160, 120, 90);
        btnRects["switch"] = new Rect(Screen.width - 500, 40, 110, 80);
        MakeBtn(cgo.transform, "shoot", "SHOOT", new Vector2(1, 0), new Vector2(-200, 30), new Vector2(-60, 130));
        MakeBtn(cgo.transform, "pass", "PASS", new Vector2(1, 0), new Vector2(-330, 120), new Vector2(-220, 200));
        MakeBtn(cgo.transform, "through", "THRU", new Vector2(1, 0), new Vector2(-360, 20), new Vector2(-260, 90));
        MakeBtn(cgo.transform, "sprint", "RUN", new Vector2(1, 0), new Vector2(-190, 160), new Vector2(-80, 240));
        MakeBtn(cgo.transform, "switch", "SWAP", new Vector2(1, 0), new Vector2(-500, 40), new Vector2(-400, 110));
    }

    void MakeBtn(Transform parent, string key, string label, Vector2 anchor, Vector2 min, Vector2 max)
    {
        var img = UIRect(parent, "btn_" + key, anchor, anchor, min, max, new Color(1, 1, 1, 0.16f), true);
        UIText(img.transform, "lbl", label, 22, TextAnchor.MiddleCenter);
    }

    // ---------- match flow ----------
    void Kickoff(int team)
    {
        foreach (var p in players) { p.pos = p.home; p.vel = Vector3.zero; p.stam = 1f; }
        ball.transform.position = Vector3.zero;
        ballVel = Vector3.zero;
        ballOwner = null;
        controlled = players[9]; // Barca striker
        state = "kickoff"; stateT = 1.2f;
        bannerText.text = "";
    }

    void Goal(int team)
    {
        if (team == 0) score0++; else score1++;
        scoreText.text = "BAR " + score0 + " - " + score1 + " RMA";
        bannerText.text = "GOAL!";
        state = "goal"; stateT = 3f;
        ballOwner = null;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (state == "kickoff") { stateT -= dt; if (stateT <= 0) state = "play"; }
        else if (state == "goal") { stateT -= dt; if (stateT <= 0) Kickoff(1); }
        else if (state == "out") { stateT -= dt; if (stateT <= 0) DoRestart(); }

        if (state == "play") clock += dt;
        float disp = clock / MATCH_SECS * 90f;
        int mm = Mathf.FloorToInt(disp), ss = Mathf.FloorToInt((disp - mm) * 60);
        clockText.text = string.Format("{0:00}:{1:00}", mm, ss);

        ReadInput();
        if (state == "play")
        {
            Simulate(dt);
        }
        UpdateVisuals(dt);
        UpdateCamera(dt);
    }

    // ---------- input ----------
    void ReadInput()
    {
        joyVec = Vector2.zero; sprintHeld = false;
        bool shootNow = false, passNow = false, throughNow = false, switchNow = false;
        // touches
        for (int i = 0; i < Input.touchCount; i++)
        {
            var t = Input.GetTouch(i);
            Vector2 pos = t.position; // pixels, origin bottom-left
            HandlePointer(pos, t.phase == TouchPhase.Began, t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled, i,
                ref shootNow, ref passNow, ref throughNow, ref switchNow);
        }
        // mouse fallback
        if (Input.GetMouseButton(0))
            HandlePointer(Input.mousePosition, Input.GetMouseButtonDown(0), false, 99,
                ref shootNow, ref passNow, ref throughNow, ref switchNow);
        if (Input.GetMouseButtonUp(0) && shootHeld) { shootNow = true; }

        if (passNow) DoPass(false);
        if (throughNow) DoPass(true);
        if (switchNow) SwitchPlayer();
        if (shootNow) DoShoot();
    }

    void HandlePointer(Vector2 pos, bool began, bool ended, int id,
        ref bool shootNow, ref bool passNow, ref bool throughNow, ref bool switchNow)
    {
        if (began)
        {
            if (pos.x < Screen.width * 0.4f && pos.y < Screen.height * 0.6f && joyTouch == -1)
            { joyTouch = id; joyStart = pos; return; }
            if (btnRects["shoot"].Contains(pos)) { shootHeld = true; shootHold = 0; return; }
            if (btnRects["pass"].Contains(pos)) { passNow = true; return; }
            if (btnRects["through"].Contains(pos)) { throughNow = true; return; }
            if (btnRects["sprint"].Contains(pos)) { sprintHeld = true; return; }
            if (btnRects["switch"].Contains(pos)) { switchNow = true; return; }
        }
        if (id == joyTouch)
        {
            if (ended) { joyTouch = -1; joyVec = Vector2.zero; }
            else
            {
                Vector2 d = (pos - joyStart) / 80f;
                joyVec = Vector2.ClampMagnitude(d, 1f);
            }
            return;
        }
        if (ended && shootHeld) { shootNow = true; shootHeld = false; }
        if (btnRects["sprint"].Contains(pos) && !ended) sprintHeld = true;
    }

    void SwitchPlayer()
    {
        Player best = null; float bd = 1e9f;
        foreach (var p in players)
        {
            if (p.team != 0 || p.role == "GK") continue;
            float d = (p.pos - ball.transform.position).sqrMagnitude;
            if (d < bd) { bd = d; best = p; }
        }
        if (best != null) controlled = best;
    }

    Vector3 AimDir()
    {
        if (joyVec.sqrMagnitude > 0.04f) return new Vector3(joyVec.x, 0, joyVec.y).normalized;
        // default: toward opponent goal
        return new Vector3(controlled.team == 0 ? 1 : -1, 0, 0);
    }

    void DoPass(bool through)
    {
        if (ballOwner == null || ballOwner.team != 0) return;
        Player best = null; float bs = -1e9f;
        Vector3 dir = AimDir();
        foreach (var p in players)
        {
            if (p.team != 0 || p == ballOwner) continue;
            Vector3 to = p.pos - ballOwner.pos;
            float dist = to.magnitude;
            float align = Vector3.Dot(to.normalized, dir);
            float forward = (p.pos.x - ballOwner.pos.x) * (ballOwner.team == 0 ? 1 : -1);
            float s = align * 2 + forward * 0.06f - dist * 0.02f + (through ? forward * 0.08f : 0);
            if (s > bs) { bs = s; best = p; }
        }
        if (best == null) return;
        Vector3 target = best.pos + (through ? AimDir() * 6f : best.vel * 0.4f);
        Vector3 d = target - ball.transform.position; d.y = 0;
        float power = Mathf.Clamp(d.magnitude * 1.1f, 8f, 26f);
        ballVel = d.normalized * power;
        ballVel.y = through ? 1.5f : 0.5f;
        ballOwner = null; lastTouchTeam = 0;
    }

    void DoShoot()
    {
        if (ballOwner == null || ballOwner.team != 0) return;
        float gx = ballOwner.team == 0 ? PL : -PL;
        Vector3 goalM = new Vector3(gx, 0, Random.Range(-2.5f, 2.5f));
        Vector3 d = goalM - ball.transform.position;
        float dist = new Vector2(d.x, d.z).magnitude;
        float power = Mathf.Clamp(16 + dist * 0.5f, 16, 30f);
        ballVel = new Vector3(d.x, 0, d.z).normalized * power;
        ballVel.y = Mathf.Clamp(2.5f + dist * 0.14f, 3, 9);
        ballOwner = null; lastTouchTeam = 0;
    }

    // ---------- simulation ----------
    void Simulate(float dt)
    {
        // ball physics
        if (ballOwner != null)
        {
            Vector3 lead = new Vector3(ballOwner.vel.x, 0, ballOwner.vel.z);
            Vector3 ahead = ballOwner.pos + (lead.magnitude > 0.5f ? lead.normalized * 0.7f : FacingDir(ballOwner) * 0.6f);
            ball.transform.position = Vector3.Lerp(ball.transform.position, new Vector3(ahead.x, 0.22f, ahead.z), dt * 10);
            ballVel = Vector3.zero;
        }
        else
        {
            ballVel.y -= 22f * dt;
            ball.transform.position += ballVel * dt;
            var bp = ball.transform.position;
            if (bp.y < 0.22f)
            {
                bp.y = 0.22f;
                if (ballVel.y < -1f) ballVel.y = -ballVel.y * 0.45f; else ballVel.y = 0;
                Vector3 flat = new Vector3(ballVel.x, 0, ballVel.z) * 0.75f;
                ballVel.x = flat.x; ballVel.z = flat.z;
            }
            Vector3 f = new Vector3(ballVel.x, 0, ballVel.z);
            float fr = 1 - Mathf.Min(1, 2.2f * dt);
            ballVel.x = f.x * fr; ballVel.z = f.z * fr;
            ball.transform.position = bp;

            // pickup
            foreach (var p in players)
            {
                if ((p.pos - bp).magnitude < 0.85f && ballVel.magnitude < 14f)
                { ballOwner = p; lastTouchTeam = p.team; if (p.team == 0) controlled = p; break; }
            }
            // goals / out
            if (bp.x > PL)
            {
                if (Mathf.Abs(bp.z) < 3.55f && bp.y < 2.35f) Goal(0);
                else Out(1, bp.x > PL + 1 ? "goalkick" : "corner");
            }
            else if (bp.x < -PL)
            {
                if (Mathf.Abs(bp.z) < 3.55f && bp.y < 2.35f) Goal(1);
                else Out(0, bp.x < -PL - 1 ? "goalkick" : "corner");
            }
            else if (Mathf.Abs(bp.z) > PW) Out(lastTouchTeam == 0 ? 1 : 0, "throw");
        }

        foreach (var p in players) StepPlayer(p, dt);
    }

    Vector3 FacingDir(Player p)
    {
        return new Vector3(p.team == 0 ? 1 : -1, 0, 0);
    }

    void Out(int defTeam, string kind)
    {
        // defTeam = team whose goal line it crossed (for corners/goalkicks); for throws: team NOT getting it
        outKind = kind; outPos = ball.transform.position; state = "out"; stateT = 1.4f;
        if (kind == "throw") outTeam = defTeam == 0 ? 1 : 0;
        else if (kind == "corner") outTeam = defTeam == 0 ? 1 : 0;
        else outTeam = defTeam; // goalkick: defending team restarts
    }

    void DoRestart()
    {
        state = "play";
        if (outKind == "goalkick")
        {
            float gx = outTeam == 0 ? -PL + 5.5f : PL - 5.5f;
            ball.transform.position = new Vector3(gx, 0.22f, 0);
            ballOwner = players[outTeam * 11 + 0];
        }
        else if (outKind == "corner")
        {
            float gx = outTeam == 0 ? PL : -PL;
            float gz = outPos.z > 0 ? PW - 0.5f : -PW + 0.5f;
            ball.transform.position = new Vector3(gx - (outTeam == 0 ? 0.5f : -0.5f), 0.22f, gz);
            ballOwner = null;
            ballVel = new Vector3(outTeam == 0 ? -8 : 8, 6, -Mathf.Sign(gz) * 9);
            lastTouchTeam = outTeam;
        }
        else
        {
            Vector3 p0 = ball.transform.position; p0.z = Mathf.Clamp(p0.z, -PW + 0.5f, PW - 0.5f); p0.y = 0.22f;
            ball.transform.position = p0;
            ballVel = Vector3.zero;
            Player best = null; float bd = 1e9f;
            foreach (var p in players) { if (p.team != outTeam) continue; float d = (p.pos - p0).sqrMagnitude; if (d < bd) { bd = d; best = p; } }
            ballOwner = best;
            if (best != null && best.team == 0) controlled = best;
        }
    }

    void StepPlayer(Player p, float dt)
    {
        Vector3 want = Vector3.zero; float spd = p.speed;
        bool mine = ballOwner == p;
        int attackSign = p.team == 0 ? 1 : -1;

        if (p == controlled && p.team == 0 && state == "play")
        {
            want = new Vector3(joyVec.x, 0, joyVec.y);
            if (sprintHeld && p.stam > 0.05f) { spd *= 1.45f; p.stam -= dt * 0.16f; }
            p.stam = Mathf.Min(1, p.stam + dt * 0.08f);
        }
        else if (p.role == "GK")
        {
            float gx = p.team == 0 ? -PL + 1.2f : PL - 1.2f;
            float tz = Mathf.Clamp(ball.transform.position.z * 0.35f, -4f, 4f);
            want = (new Vector3(gx, 0, tz) - p.pos);
            if (want.magnitude > 0.3f) want.Normalize(); else want = Vector3.zero;
            // rush a loose close ball
            if (ballOwner == null && Mathf.Abs(ball.transform.position.x - gx) < 7 && ballVel.magnitude < 8)
                want = (ball.transform.position - p.pos).normalized;
        }
        else
        {
            bool myBall = ballOwner != null && ballOwner.team == p.team;
            if (mine)
            {
                // dribble toward goal, pass/shoot decisions (AI teams and non-controlled owner)
                Vector3 goal = new Vector3(attackSign * PL, 0, 0);
                Vector3 to = goal - p.pos;
                want = to.normalized * 0.8f;
                float dist = new Vector2(to.x, to.z).magnitude;
                // nearest opponent
                float od = 1e9f; Player opp = null;
                foreach (var q in players) { if (q.team == p.team) continue; float d = (q.pos - p.pos).sqrMagnitude; if (d < od) { od = d; opp = q; } }
                if (p.team == 1) // AI owner actions
                {
                    if (dist < 19f && Random.value < dt * 2.2f) AiShoot(p);
                    else if (opp != null && od < 5f && Random.value < dt * 3f) AiPass(p);
                }
            }
            else if (myBall)
            {
                // support: hold a spot shifted toward attack
                Vector3 sup = p.home + new Vector3(attackSign * 12f, 0, 0);
                want = (sup - p.pos);
                if (want.magnitude > 1f) want.Normalize(); else want = Vector3.zero;
                if (want != Vector3.zero) want *= 0.6f;
            }
            else
            {
                // defend: nearest presses ball, others recover
                Player nearest = null; float nd = 1e9f;
                foreach (var q in players) { if (q.team != p.team || q.role == "GK") continue; float d = (q.pos - ball.transform.position).sqrMagnitude; if (d < nd) { nd = d; nearest = q; } }
                if (p == nearest && (ballOwner == null || ballOwner.team != p.team))
                {
                    want = (ball.transform.position - p.pos).normalized;
                    // tackle: steal if close
                    if (ballOwner != null && ballOwner.team != p.team && (ballOwner.pos - p.pos).magnitude < 1.1f)
                    {
                        if (Random.value < dt * 3.5f) { ballOwner = p; lastTouchTeam = p.team; if (p.team == 0) controlled = p; }
                    }
                }
                else
                {
                    Vector3 def = p.home * 0.7f + new Vector3(ball.transform.position.x * 0.3f, 0, ball.transform.position.z * 0.3f);
                    want = (def - p.pos);
                    if (want.magnitude > 1f) want.Normalize(); else want = Vector3.zero;
                    if (want != Vector3.zero) want *= 0.5f;
                }
            }
        }

        Vector3 target = want * spd;
        p.vel = Vector3.Lerp(p.vel, target, dt * 6f);
        p.pos += p.vel * dt;
        p.pos.x = Mathf.Clamp(p.pos.x, -PL - 2, PL + 2);
        p.pos.z = Mathf.Clamp(p.pos.z, -PW - 2, PW + 2);
    }

    void AiPass(Player p)
    {
        Player best = null; float bs = -1e9f;
        int sgn = p.team == 0 ? 1 : -1;
        foreach (var q in players)
        {
            if (q.team != p.team || q == p) continue;
            float fwd = (q.pos.x - p.pos.x) * sgn;
            float dist = (q.pos - p.pos).magnitude;
            float s = fwd * 0.1f - Mathf.Abs(dist - 12f) * 0.05f;
            if (s > bs) { bs = s; best = q; }
        }
        if (best == null) return;
        Vector3 d = best.pos - ball.transform.position; d.y = 0;
        ballVel = d.normalized * Mathf.Clamp(d.magnitude * 1.1f, 8, 24f);
        ballVel.y = 0.6f;
        ballOwner = null; lastTouchTeam = p.team;
    }

    void AiShoot(Player p)
    {
        float gx = p.team == 0 ? PL : -PL;
        Vector3 goalM = new Vector3(gx, 0, Random.Range(-2.8f, 2.8f));
        Vector3 d = goalM - ball.transform.position;
        float dist = new Vector2(d.x, d.z).magnitude;
        ballVel = new Vector3(d.x, 0, d.z).normalized * Mathf.Clamp(15 + dist * 0.55f, 15, 28f);
        ballVel.y = Mathf.Clamp(2.2f + dist * 0.15f, 2.5f, 8.5f);
        ballOwner = null; lastTouchTeam = p.team;
    }

    // ---------- visuals ----------
    void UpdateVisuals(float dt)
    {
        foreach (var p in players)
        {
            p.root.transform.position = p.pos;
            if (p.vel.sqrMagnitude > 0.2f)
            {
                var q = Quaternion.LookRotation(new Vector3(p.vel.x, 0, p.vel.z));
                p.root.transform.rotation = Quaternion.Slerp(p.root.transform.rotation, q, dt * 8);
            }
        }
        if (ballOwner == null && ballVel.magnitude > 0.5f)
            ball.transform.Rotate(Vector3.right * ballVel.magnitude * dt * 90f);
    }

    void UpdateCamera(float dt)
    {
        Vector3 focus = ball.transform.position;
        if (ballOwner != null) focus = Vector3.Lerp(focus, ballOwner.pos, 0.3f);
        Vector3 target = new Vector3(
            Mathf.Clamp(focus.x * 0.55f, -30, 30),
            26,
            Mathf.Clamp(focus.z * 0.5f - 30, -44, -18));
        cam.transform.position = Vector3.Lerp(cam.transform.position, target, dt * 2.5f);
        Vector3 look = new Vector3(focus.x * 0.7f, 0, focus.z * 0.6f);
        var rot = Quaternion.LookRotation(look - cam.transform.position);
        cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation, rot, dt * 3);
    }
}
