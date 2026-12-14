using UnityEngine;

// THE FEEL TEST IS NOT BLACKOUT. It is the rig test's room with the new motion layer and nothing else: no
// map, no enemies, no HUD, no menus, no game. He holds the weapon and says whether it feels right, and the
// screen prints the numbers so the answer can be a figure instead of "heavy".
//
// Three intensities, and the value each one sets is printed: he taps one, walks, fires, and says which one.
public class FeelTest : MonoBehaviour
{
    static readonly string[] ModelPaths = { "Hands/AK74M/scene", "Hands/AK74M/AK74M_mobile" };
    const string ControllerPath = "Hands/AK74M/AK";

    // light / medium / heavy, as multipliers on the motion layer. Medium is what the game ships.
    // the same three numbers the game reads, from the one place they are defined
    static readonly float[] Feel = { HandsRig.FeelLight, HandsRig.FeelMedium, HandsRig.FeelHeavy };
    static readonly string[] FeelName = { "LIGHT", "MEDIUM", "HEAVY" };
    int feel = 1;

    Camera cam;
    Transform player;
    HandsRig rig;
    float yaw, pitch;
    Vector3 move;
    int moveFinger = -1, lookFinger = -1;
    Vector2 moveOrigin, lookLast;
    float walkBlend, stridePhase;
    float fps;

    void Start()
    {
        Application.targetFrameRate = 60;
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
        Screen.autorotateToPortrait = false;
        Screen.autorotateToLandscapeLeft = true;
        Screen.autorotateToLandscapeRight = true;
        Screen.orientation = ScreenOrientation.LandscapeLeft;

        BuildWorld();
        LoadRig();
        Debug.Log("FEELTEST: screen " + Screen.width + "x" + Screen.height + " feel " + FeelName[feel] + " x" + Feel[feel]);
    }

    void BuildWorld()
    {
        player = new GameObject("Player").transform;
        var camGo = new GameObject("Cam");
        camGo.transform.SetParent(player, false);
        camGo.transform.localPosition = new Vector3(0f, 1.6f, 0f);
        cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 65f;
        cam.nearClipPlane = 0.02f;
        cam.farClipPlane = 200f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.16f, 0.18f, 0.21f);
        camGo.tag = "MainCamera";

        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 1.15f;
        sun.color = new Color(1f, 0.96f, 0.9f);
        sun.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.42f, 0.44f, 0.5f);
        RenderSettings.fog = false;

        // the rig test's own floor and six boxes, the same places and sizes: the weapon is read against a
        // scale he already knows
        var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
        floor.name = "Floor";
        floor.transform.localScale = new Vector3(4f, 1f, 4f);
        Paint(floor, new Color(0.34f, 0.33f, 0.31f));
        var spots = new[]
        {
            new Vector3(0f, 0.5f, 4f), new Vector3(-2.2f, 0.5f, 5.5f), new Vector3(2.4f, 1f, 6.5f),
            new Vector3(-4f, 0.75f, 2f), new Vector3(4.5f, 0.4f, 1.5f), new Vector3(0f, 1.5f, 9f)
        };
        for (int i = 0; i < spots.Length; i++)
        {
            var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
            b.name = "Box" + i;
            b.transform.position = spots[i];
            b.transform.localScale = new Vector3(1f, spots[i].y * 2f, 1f);
            b.transform.rotation = Quaternion.Euler(0f, i * 37f, 0f);
            Paint(b, Color.Lerp(new Color(0.55f, 0.3f, 0.22f), new Color(0.2f, 0.28f, 0.4f), i / 5f));
        }
        Debug.Log("FEELTEST: world built, floor and " + spots.Length + " boxes");
    }

    static void Paint(GameObject go, Color c)
    {
        var r = go.GetComponent<Renderer>();
        if (r == null) return;
        var sh = Shader.Find("Standard");
        if (sh == null) sh = Shader.Find("Legacy Shaders/Diffuse");
        if (sh == null) return;
        var m = new Material(sh);
        m.color = c;
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.12f);
        r.sharedMaterial = m;
    }

    void LoadRig()
    {
        // the same attach path the game uses, in the same rig test mode: the model, its weapon and its clips
        rig = HandsRig.Attach(cam.transform);
        HandsRig.MotionScale = Feel[feel];
        Debug.Log("FEELTEST: rig " + (rig != null ? "ok" : "FAILED") + ", motion scale " + HandsRig.MotionScale.ToString("F2"));
    }

    void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        fps = Mathf.Lerp(fps <= 0f ? 60f : fps, 1f / Mathf.Max(0.0001f, Time.deltaTime), 0.08f);

        // left half walks, right half looks and fires: the rig test's own scheme, so his hands already know it
        for (int i = 0; i < Input.touchCount; i++)
        {
            var t = Input.GetTouch(i);
            bool right = t.position.x > Screen.width * 0.5f;
            if (t.phase == TouchPhase.Began)
            {
                if (right && lookFinger == -1) { lookFinger = t.fingerId; lookLast = t.position; if (rig != null) rig.Fire(); }
                else if (!right && moveFinger == -1) { moveFinger = t.fingerId; moveOrigin = t.position; move = Vector3.zero; }
            }
            else if (t.phase == TouchPhase.Moved || t.phase == TouchPhase.Stationary)
            {
                if (t.fingerId == lookFinger)
                {
                    Vector2 d = t.position - lookLast; lookLast = t.position;
                    yaw += d.x * 0.16f; pitch = Mathf.Clamp(pitch - d.y * 0.16f, -80f, 80f);
                    cam.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
                }
                else if (t.fingerId == moveFinger)
                {
                    Vector2 d = t.position - moveOrigin;
                    float R = Mathf.Min(Screen.width, Screen.height) * 0.14f;
                    Vector2 n = Vector2.ClampMagnitude(d / R, 1f);
                    move = new Vector3(n.x, 0f, n.y);
                }
            }
            else if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled)
            {
                if (t.fingerId == lookFinger) lookFinger = -1;
                if (t.fingerId == moveFinger) { moveFinger = -1; move = Vector3.zero; }
            }
        }
        if (Input.GetKey(KeyCode.W)) move.z += 1f;
        if (Input.GetKey(KeyCode.S)) move.z -= 1f;
        if (Input.GetKey(KeyCode.A)) move.x -= 1f;
        if (Input.GetKey(KeyCode.D)) move.x += 1f;
        if (Input.GetKeyDown(KeyCode.Space) && rig != null) rig.Fire();

        Vector3 step = player.right * move.x + player.forward * move.z;
        if (step.sqrMagnitude > 1f) step.Normalize();
        player.position += step * (3.2f * dt);
        player.rotation = Quaternion.Euler(0f, yaw, 0f);

        // the motion layer's own input: how fast he is walking and where he is in the stride
        float speed = Mathf.Clamp01(step.magnitude);
        walkBlend = Mathf.Lerp(walkBlend, speed, 1f - Mathf.Exp(-8f * dt));
        if (walkBlend > 0.02f) stridePhase = Mathf.Repeat(stridePhase + dt * 1.9f * (0.6f + 0.4f * walkBlend), 1f);
        if (rig != null) rig.DrivePose(dt, walkBlend, stridePhase, 0f, speed > 0.75f ? 1f : 0f);
    }

    void OnGUI()
    {
        // the numbers, small, top left: bob in millimetres, recoil as the spring's current value, fps
        var st = new GUIStyle(GUI.skin.label);
        st.fontSize = Mathf.RoundToInt(Screen.height * 0.022f);
        st.normal.textColor = new Color(0.95f, 0.95f, 0.9f);
        float w = Screen.width * 0.30f, h = st.fontSize * 1.6f, x = Screen.width * 0.03f, y = Screen.height * 0.05f;
        GUI.Label(new Rect(x, y, w, h), "BOB " + (rig != null ? (rig.BobNow * 1000f).ToString("F1") : "-") + " mm", st);
        GUI.Label(new Rect(x, y + h, w, h), "RECOIL " + (rig != null ? rig.RecoilNow.ToString("F2") : "-"), st);
        GUI.Label(new Rect(x, y + h * 2f, w, h), "WALK " + walkBlend.ToString("F2") + "   " + Mathf.RoundToInt(fps) + " FPS", st);
        GUI.Label(new Rect(x, y + h * 3f, w * 1.6f, h), "FEEL " + FeelName[feel] + " x" + Feel[feel].ToString("F2"), st);

        // three intensities, big enough for a thumb, bottom left
        float bw = Screen.width * 0.16f, bh = Screen.height * 0.11f, by = Screen.height - bh * 1.35f;
        for (int i = 0; i < Feel.Length; i++)
        {
            var r = new Rect(Screen.width * 0.03f + i * (bw + Screen.width * 0.015f), by, bw, bh);
            var col = GUI.color;
            GUI.color = i == feel ? new Color(1f, 0.62f, 0.25f) : new Color(0.85f, 0.85f, 0.85f);
            if (GUI.Button(r, FeelName[i] + "\nx" + Feel[i].ToString("F1")))
            {
                feel = i;
                HandsRig.MotionScale = Feel[feel];
                Debug.Log("FEELTEST: feel " + FeelName[feel] + " x" + Feel[feel].ToString("F2"));
            }
            GUI.color = col;
        }
    }
}
