using System.Collections;
using UnityEngine;

// Instinct Unity slice: pitch, one player, a ball, and eFootball-style touch controls.
// Everything is generated at runtime, so the project needs no imported assets or scene setup.
public class SliceGame : MonoBehaviour
{
    const float PITCH_W = 60f;
    const float PITCH_H = 38f;
    const float BALL_R = 0.22f;

    Transform player;
    Transform body;
    Transform legL, legR, armL, armR;
    Transform ball;
    Transform cam;

    Vector3 ballVel;
    float heading;
    Vector2 moveVec;
    Vector2 joyKnob;
    bool sprinting;
    float runPhase;
    int joyId = -1;
    Vector2 joyOrigin;
    bool[] btnDown = new bool[5];

    Texture2D texCircle, texRing, texBallIcon, texArrow, texArrowDiag, texChevron, texSwitch;

    static readonly string[] BTN_NAMES = { "shoot", "pass", "through", "sprint", "switch" };
    // offsets from the bottom-right corner, in GUI pixels (negative = left / up)
    static readonly Vector2[] BTN_OFF = {
        new Vector2(-92f, -92f), new Vector2(-206f, -104f), new Vector2(-196f, -218f),
        new Vector2(-96f, -226f), new Vector2(-306f, -110f)
    };
    static readonly float[] BTN_R = { 64f, 46f, 46f, 46f, 34f };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        var go = new GameObject("SliceGame");
        go.AddComponent<SliceGame>();
        DontDestroyOnLoad(go);
    }

    void Awake()
    {
        Application.targetFrameRate = 60;
        Screen.orientation = ScreenOrientation.LandscapeLeft;
        MakeTextures();
        BuildWorld();
    }

    // ---------- textures ----------
    Texture2D MakeDisc(int size, Color inner, Color rim, float rimWidth)
    {
        var t = new Texture2D(size, size, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        float c = size * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Mathf.Sqrt((x - c + 0.5f) * (x - c + 0.5f) + (y - c + 0.5f) * (y - c + 0.5f));
                Color col = new Color(0, 0, 0, 0);
                if (d < c - rimWidth) col = inner;
                if (d < c && d >= c - rimWidth) col = rim;
                if (d < c) col.a *= Mathf.Clamp01((c - d) * 1.5f);
                t.SetPixel(x, y, col);
            }
        }
        t.Apply();
        return t;
    }

    Texture2D MakeShape(int size, System.Func<float, float, bool> inside, Color col)
    {
        var t = new Texture2D(size, size, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                t.SetPixel(x, y, inside(x / (float)size, y / (float)size) ? col : new Color(0, 0, 0, 0));
        t.Apply();
        return t;
    }

    void MakeTextures()
    {
        Color fill = new Color(1f, 1f, 1f, 0.11f);
        Color rim = new Color(1f, 1f, 1f, 0.34f);
        texCircle = MakeDisc(128, fill, rim, 4f);
        texRing = MakeDisc(128, new Color(1f, 1f, 1f, 0.16f), new Color(1f, 1f, 1f, 0.42f), 3f);
        Color w = new Color(1f, 1f, 1f, 0.88f);
        texBallIcon = MakeShape(64, (u, v) =>
        {
            float dx = u - 0.5f, dy = v - 0.5f;
            float d = Mathf.Sqrt(dx * dx + dy * dy);
            return d < 0.36f && d > 0.10f;
        }, w);
        texArrow = MakeShape(64, (u, v) =>
        {
            float dx = u - 0.5f, dy = v - 0.5f;
            bool shaft = Mathf.Abs(dy) < 0.07f && dx > -0.38f && dx < 0.2f;
            bool head = dx >= 0.16f && dx < 0.42f && Mathf.Abs(dy) < (0.42f - dx) * 1.1f;
            return shaft || head;
        }, w);
        texArrowDiag = MakeShape(64, (u, v) =>
        {
            float dx = u - 0.5f, dy = v - 0.5f;
            float a = (dx - dy) * 0.7071f;
            float b = (dx + dy) * 0.7071f;
            bool shaft = Mathf.Abs(b) < 0.07f && a > -0.38f && a < 0.14f;
            bool head = a >= 0.10f && a < 0.40f && Mathf.Abs(b) < (0.40f - a) * 1.05f;
            return shaft || head;
        }, w);
        texChevron = MakeShape(64, (u, v) =>
        {
            float dx = u - 0.5f, dy = v - 0.5f;
            float ax = Mathf.Abs(dx);
            bool one = Mathf.Abs(ax - Mathf.Abs(dy) * 0.9f + 0.06f) < 0.07f && ax < 0.34f;
            bool two = Mathf.Abs(ax - 0.16f - Mathf.Abs(dy) * 0.9f + 0.06f) < 0.07f && ax > 0.12f && ax < 0.4f;
            return one || two;
        }, w);
        texSwitch = MakeShape(64, (u, v) =>
        {
            float dx = u - 0.5f, dy = v - 0.5f;
            bool top = Mathf.Abs(dy - 0.16f) < 0.06f && Mathf.Abs(dx) < 0.34f;
            bool bot = Mathf.Abs(dy + 0.16f) < 0.06f && Mathf.Abs(dx) < 0.34f;
            bool t2 = dx > 0.18f && dx < 0.42f && dy < 0.16f && dy > 0.0f && (dx - 0.18f) < (0.16f - dy);
            bool b2 = dx < -0.18f && dx > -0.42f && dy > -0.16f && dy < 0.0f && (-dx - 0.18f) < (dy + 0.16f);
            return top || bot || t2 || b2;
        }, w);
    }

    // ---------- world ----------
    Shader LitShader()
    {
        Shader s = Shader.Find("Standard");
        if (s == null) s = Shader.Find("Universal Render Pipeline/Lit");
        if (s == null) s = Shader.Find("Sprites/Default");
        return s;
    }

    Material Mat(Color c)
    {
        var m = new Material(LitShader());
        m.color = c;
        return m;
    }

    void BuildWorld()
    {
        var sunGo = new GameObject("Sun");
        var sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 1.25f;
        sun.shadows = LightShadows.Soft;
        sunGo.transform.rotation = Quaternion.Euler(52f, -30f, 0f);

        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.42f, 0.5f, 0.62f);
        RenderSettings.ambientEquatorColor = new Color(0.28f, 0.34f, 0.4f);
        RenderSettings.ambientGroundColor = new Color(0.12f, 0.14f, 0.12f);
        RenderSettings.fog = false;

        // outer ground
        var outer = GameObject.CreatePrimitive(PrimitiveType.Plane);
        outer.name = "Outer";
        outer.transform.localScale = new Vector3(40f, 1f, 40f);
        outer.transform.position = new Vector3(0f, -0.03f, 0f);
        Destroy(outer.GetComponent<Collider>());
        outer.GetComponent<MeshRenderer>().sharedMaterial = Mat(new Color(0.07f, 0.14f, 0.08f));

        // pitch with fine mowing stripes and markings baked into one texture
        var pitch = GameObject.CreatePrimitive(PrimitiveType.Plane);
        pitch.name = "Pitch";
        pitch.transform.localScale = new Vector3(PITCH_W / 10f, 1f, PITCH_H / 10f);
        Destroy(pitch.GetComponent<Collider>());
        var pmat = Mat(Color.white);
        pmat.mainTexture = PitchTexture(512);
        pitch.GetComponent<MeshRenderer>().sharedMaterial = pmat;

        // player: capsule body, sphere head, swinging limbs
        player = new GameObject("Player").transform;
        player.position = new Vector3(0f, 0f, 1.6f);
        var kit = Mat(new Color(0.05f, 0.22f, 0.55f));
        var skin = Mat(new Color(0.72f, 0.55f, 0.42f));
        body = Part(PrimitiveType.Capsule, player, new Vector3(0f, 0.95f, 0f), new Vector3(0.55f, 0.62f, 0.55f), kit);
        Part(PrimitiveType.Sphere, player, new Vector3(0f, 1.62f, 0f), new Vector3(0.34f, 0.36f, 0.34f), skin);
        legL = Part(PrimitiveType.Capsule, player, new Vector3(-0.16f, 0.34f, 0f), new Vector3(0.22f, 0.34f, 0.22f), Mat(new Color(0.12f, 0.12f, 0.14f)));
        legR = Part(PrimitiveType.Capsule, player, new Vector3(0.16f, 0.34f, 0f), new Vector3(0.22f, 0.34f, 0.22f), Mat(new Color(0.12f, 0.12f, 0.14f)));
        armL = Part(PrimitiveType.Capsule, player, new Vector3(-0.36f, 1.05f, 0f), new Vector3(0.16f, 0.3f, 0.16f), skin);
        armR = Part(PrimitiveType.Capsule, player, new Vector3(0.36f, 1.05f, 0f), new Vector3(0.16f, 0.3f, 0.16f), skin);

        // ball
        var b = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        b.name = "Ball";
        b.transform.localScale = Vector3.one * BALL_R * 2f;
        b.transform.position = new Vector3(0.9f, BALL_R, -2.6f);
        Destroy(b.GetComponent<Collider>());
        b.GetComponent<MeshRenderer>().sharedMaterial = Mat(new Color(0.96f, 0.96f, 0.96f));
        ball = b.transform;

        var camGo = new GameObject("Cam");
        cam = camGo.transform;
        var c = camGo.AddComponent<Camera>();
        c.fieldOfView = 42f;
        c.clearFlags = CameraClearFlags.SolidColor;
        c.backgroundColor = new Color(0.06f, 0.1f, 0.18f);
        cam.position = new Vector3(0f, 7f, 13.6f);
        cam.LookAt(new Vector3(0f, 0.9f, 1.6f));
    }

    Transform Part(PrimitiveType t, Transform parent, Vector3 localPos, Vector3 scale, Material m)
    {
        var g = GameObject.CreatePrimitive(t);
        g.transform.SetParent(parent, false);
        g.transform.localPosition = localPos;
        g.transform.localScale = scale;
        Destroy(g.GetComponent<Collider>());
        g.GetComponent<MeshRenderer>().sharedMaterial = m;
        return g.transform;
    }

    Texture2D PitchTexture(int N)
    {
        var t = new Texture2D(N, N, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        for (int py = 0; py < N; py++)
        {
            for (int px = 0; px < N; px++)
            {
                float mx = (px / (float)N - 0.5f) * PITCH_W;
                float mz = (py / (float)N - 0.5f) * PITCH_H;
                int stripe = Mathf.FloorToInt((mx + PITCH_W * 0.5f) / 3f) % 2;
                Color c = stripe == 0 ? new Color(0.12f, 0.34f, 0.16f) : new Color(0.15f, 0.40f, 0.19f);
                float ax = Mathf.Abs(mx), az = Mathf.Abs(mz);
                bool line = (ax > 29.45f && ax < 29.72f) || (az > 18.45f && az < 18.72f);
                if (ax < 0.14f && az < 18.5f) line = true;
                float d = Mathf.Sqrt(mx * mx + mz * mz);
                if (Mathf.Abs(d - 5f) < 0.13f || d < 0.22f) line = true;
                if (line) c = new Color(0.88f, 0.9f, 0.88f);
                t.SetPixel(px, py, c);
            }
        }
        t.Apply();
        return t;
    }

    // ---------- input ----------
    Vector2 BtnPos(int i)
    {
        return new Vector2(Screen.width + BTN_OFF[i].x, Screen.height + BTN_OFF[i].y);
    }

    void Update()
    {
        HandleTouches();
        HandleKeyboard();
        Step(Time.deltaTime);
    }

    void HandleTouches()
    {
        bool anyTouch = false;
        for (int i = 0; i < Input.touchCount; i++)
        {
            Touch t = Input.GetTouch(i);
            anyTouch = true;
            Vector2 p = new Vector2(t.position.x, Screen.height - t.position.y);
            if (t.phase == TouchPhase.Began)
            {
                if (p.x < Screen.width * 0.5f && joyId == -1)
                {
                    joyId = t.fingerId;
                    joyOrigin = p;
                    joyKnob = Vector2.zero;
                    moveVec = Vector2.zero;
                }
                else
                {
                    for (int b = 0; b < BTN_OFF.Length; b++)
                        if (Vector2.Distance(p, BtnPos(b)) < BTN_R[b]) Press(b);
                }
            }
            else if (t.phase == TouchPhase.Moved || t.phase == TouchPhase.Stationary)
            {
                if (t.fingerId == joyId)
                {
                    Vector2 d = p - joyOrigin;
                    if (d.magnitude > 70f) d = d.normalized * 70f;
                    joyKnob = d;
                    moveVec = d / 70f;
                }
            }
            else if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled)
            {
                if (t.fingerId == joyId)
                {
                    joyId = -1;
                    joyKnob = Vector2.zero;
                    moveVec = Vector2.zero;
                }
                for (int b = 0; b < btnDown.Length; b++) btnDown[b] = false;
                sprinting = false;
            }
        }
        if (!anyTouch && Input.GetMouseButton(0))
        {
            Vector2 p = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
            if (p.x < Screen.width * 0.5f)
            {
                if (joyId == -1) { joyId = 0; joyOrigin = p; }
                Vector2 d = p - joyOrigin;
                if (d.magnitude > 70f) d = d.normalized * 70f;
                joyKnob = d;
                moveVec = d / 70f;
            }
        }
        else if (!anyTouch && Input.GetMouseButtonUp(0) && joyId == 0)
        {
            joyId = -1; joyKnob = Vector2.zero; moveVec = Vector2.zero;
        }
    }

    void HandleKeyboard()
    {
        if (Input.GetKeyDown(KeyCode.Space)) Press(0);
        if (Input.GetKeyDown(KeyCode.P)) Press(1);
        if (Input.GetKeyDown(KeyCode.T)) Press(2);
        if (Input.GetKeyDown(KeyCode.LeftShift)) sprinting = !sprinting;
        if (Input.GetKeyDown(KeyCode.X)) Press(4);
        if (Input.GetKey(KeyCode.UpArrow)) moveVec = new Vector2(0f, 1f);
        else if (Input.GetKey(KeyCode.DownArrow)) moveVec = new Vector2(0f, -1f);
        else if (Input.GetKey(KeyCode.LeftArrow)) moveVec = new Vector2(-1f, 0f);
        else if (Input.GetKey(KeyCode.RightArrow)) moveVec = new Vector2(1f, 0f);
    }

    void Press(int i)
    {
        switch (BTN_NAMES[i])
        {
            case "shoot": Kick(15.5f, 2.6f); break;
            case "pass": Kick(9.5f, 0.5f); break;
            case "through": Kick(12f, 4.2f); break;
            case "sprint": sprinting = true; break;
            case "switch":
                ball.position = player.position + new Vector3(Mathf.Sin(heading), 0f, Mathf.Cos(heading)) * 1.2f + Vector3.up * BALL_R;
                ballVel = Vector3.zero;
                break;
        }
    }

    void Kick(float power, float lift)
    {
        Vector3 toBall = ball.position - player.position;
        toBall.y = 0f;
        if (toBall.magnitude > 2.2f) return;
        Vector3 dir = toBall.magnitude > 0.2f ? toBall.normalized : new Vector3(Mathf.Sin(heading), 0f, Mathf.Cos(heading));
        ballVel = dir * power + Vector3.up * lift;
    }

    void Step(float dt)
    {
        Vector3 dir = new Vector3(moveVec.x, 0f, moveVec.y);
        float spd = sprinting ? 9f : 6.4f;
        float mag = Mathf.Clamp01(dir.magnitude);
        if (mag > 0.08f)
        {
            dir = dir.normalized;
            player.position += dir * spd * mag * dt;
            heading = Mathf.Atan2(dir.x, dir.z);
            player.rotation = Quaternion.Euler(0f, heading * Mathf.Rad2Deg, 0f);
            runPhase += dt * (6f + spd * mag);
        }
        else
        {
            runPhase += dt * 1.2f;
        }
        player.position.x = Mathf.Clamp(player.position.x, -PITCH_W * 0.5f + 1f, PITCH_W * 0.5f - 1f);
        player.position.z = Mathf.Clamp(player.position.z, -PITCH_H * 0.5f + 1f, PITCH_H * 0.5f - 1f);
        player.position.y = 0f;

        // procedural run cycle
        float swing = Mathf.Sin(runPhase) * (mag > 0.08f ? 38f : 0f);
        if (legL) legL.localRotation = Quaternion.Euler(swing, 0f, 0f);
        if (legR) legR.localRotation = Quaternion.Euler(-swing, 0f, 0f);
        if (armL) armL.localRotation = Quaternion.Euler(-swing * 0.8f, 0f, 0f);
        if (armR) armR.localRotation = Quaternion.Euler(swing * 0.8f, 0f, 0f);
        if (body) body.localPosition = new Vector3(0f, 0.95f + Mathf.Abs(Mathf.Sin(runPhase)) * 0.05f * mag, 0f);

        ballVel.y -= 19f * dt;
        ball.position += ballVel * dt;
        if (ball.position.y < BALL_R)
        {
            ball.position = new Vector3(ball.position.x, BALL_R, ball.position.z);
            ballVel.y = -ballVel.y * 0.48f;
            ballVel.x *= 0.86f;
            ballVel.z *= 0.86f;
        }
        if (ball.position.y <= BALL_R + 0.02f)
        {
            float damp = Mathf.Clamp01(1f - 1.6f * dt);
            ballVel.x *= damp;
            ballVel.z *= damp;
        }
        if (Mathf.Abs(ball.position.x) > PITCH_W * 0.5f - 0.3f)
        {
            ball.position = new Vector3(Mathf.Sign(ball.position.x) * (PITCH_W * 0.5f - 0.3f), ball.position.y, ball.position.z);
            ballVel.x = -ballVel.x * 0.6f;
        }
        if (Mathf.Abs(ball.position.z) > PITCH_H * 0.5f - 0.3f)
        {
            ball.position = new Vector3(ball.position.x, ball.position.y, Mathf.Sign(ball.position.z) * (PITCH_H * 0.5f - 0.3f));
            ballVel.z = -ballVel.z * 0.6f;
        }

        Vector3 want = player.position + new Vector3(0f, 7f, 12f);
        cam.position = Vector3.Lerp(cam.position, want, Mathf.Clamp01(dt * 3f));
        cam.LookAt(player.position + new Vector3(0f, 0.9f, 0f));
    }

    // ---------- hud ----------
    void OnGUI()
    {
        GUI.depth = 0;
        GUIStyle title = new GUIStyle(GUI.skin.label);
        title.fontSize = Mathf.RoundToInt(Screen.height * 0.045f);
        title.normal.textColor = new Color(1f, 1f, 1f, 0.92f);
        GUI.Label(new Rect(24, 12, 400, 60), "Instinct", title);
        GUIStyle sub = new GUIStyle(GUI.skin.label);
        sub.fontSize = Mathf.RoundToInt(Screen.height * 0.026f);
        sub.normal.textColor = new Color(1f, 1f, 1f, 0.55f);
        GUI.Label(new Rect(24, 12 + Screen.height * 0.05f, 400, 40), "Unity slice", sub);

        Vector2 jc = joyId >= 0 ? joyOrigin : new Vector2(160f, Screen.height - 160f);
        DrawTex(texCircle, jc, 172f);
        DrawTex(texRing, jc + joyKnob, 68f);

        for (int i = 0; i < BTN_OFF.Length; i++)
        {
            Vector2 p = BtnPos(i);
            float d = BTN_R[i] * 2f;
            DrawTex(texCircle, p, d);
            Texture2D icon = texArrow;
            if (i == 0) icon = texBallIcon;
            if (i == 2) icon = texArrowDiag;
            if (i == 3) icon = texChevron;
            if (i == 4) icon = texSwitch;
            DrawTex(icon, p, BTN_R[i] * 1.25f);
        }
    }

    void DrawTex(Texture2D t, Vector2 center, float size)
    {
        GUI.DrawTexture(new Rect(center.x - size * 0.5f, center.y - size * 0.5f, size, size), t, ScaleMode.StretchToFill, true);
    }
}
