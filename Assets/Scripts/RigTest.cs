using System;
using UnityEngine;

// THE RIG TEST IS NOT BLACKOUT. It is the smallest thing that answers one question: does a ready-made,
// already-rigged model with its own weapon work inside this engine, with none of our rigging in the way.
//
// One flat floor, a few boxes for scale, a first-person camera, the model exactly as the pack shipped it,
// and nothing else. No HUD, no menus, no enemies, no sound, no map, no weapon of ours. If the model and
// its weapon draw and animate here, the engine and the import path are fine and any problem in BLACKOUT
// is our own rigging. If they do not, this is where it shows with nothing else in the frame to blame.
public class RigTest : MonoBehaviour
{
    // the two ways the hands model exists in this project: the .gltf the editor imports, and the
    // self-contained .glb. Both are tried, and the log says which one answered.
    static readonly string[] ModelPaths = { "Hands/AK74M/scene", "Hands/AK74M/AK74M_mobile" };
    const string ControllerPath = "Hands/AK74M/AK";

    Camera cam;
    Transform player;
    float yaw, pitch;
    Vector3 move;
    int moveFinger = -1, lookFinger = -1;
    Vector2 moveOrigin, lookLast;

    void Start()
    {
        Application.targetFrameRate = 60;
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
        Screen.autorotateToPortrait = false;
        Screen.autorotateToLandscapeLeft = true;
        Screen.autorotateToLandscapeRight = true;
        Screen.orientation = ScreenOrientation.LandscapeLeft;

        BuildWorld();
        LoadModel();
        SpawnEnemies();
        Debug.Log("RIGTEST: screen " + Screen.width + "x" + Screen.height + " orientation " + Screen.orientation);
    }

    void BuildWorld()
    {
        player = new GameObject("Player").transform;
        player.position = new Vector3(0f, 0f, 0f);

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
        yaw = 0f; pitch = 0f;

        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 1.15f;
        sun.color = new Color(1f, 0.96f, 0.9f);
        sun.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.42f, 0.44f, 0.5f);
        RenderSettings.fog = false;

        var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
        floor.name = "Floor";
        floor.transform.localScale = new Vector3(4f, 1f, 4f);
        Paint(floor, new Color(0.34f, 0.33f, 0.31f));

        // boxes for scale: a 1.6 m eye height reads against something with a known size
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
        Debug.Log("RIGTEST: world built, floor and " + spots.Length + " boxes");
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

    void LoadModel()
    {
        GameObject pf = null;
        string used = null;
        for (int i = 0; i < ModelPaths.Length && pf == null; i++)
        {
            pf = Resources.Load<GameObject>(ModelPaths[i]);
            if (pf != null) used = ModelPaths[i];
        }
        if (pf == null)
        {
            Debug.LogError("RIGTEST: model NOT FOUND at any of " + string.Join(", ", ModelPaths));
            return;
        }

        var inst = Instantiate(pf);
        inst.name = "ReadyMadeModel";
        var holder = new GameObject("Holder").transform;
        holder.SetParent(cam.transform, false);
        inst.transform.SetParent(holder, false);

        var rs = inst.GetComponentsInChildren<Renderer>(true);
        Debug.Log("RIGTEST: model " + used + " renderers " + rs.Length + " clips " +
                  (inst.GetComponentInChildren<Animation>(true) != null ? "legacy" : "mecanim"));

        // the model ships with its own camera node; put that node exactly where our camera is, so the
        // model sits in the frame the way its author framed it instead of at a guessed offset
        var headCam = FindDeep(inst.transform, "Head_Cam_014");
        if (headCam == null) headCam = FindDeep(inst.transform, "Camera");
        if (headCam != null)
        {
            Quaternion d = cam.transform.rotation * Quaternion.Inverse(headCam.rotation);
            holder.rotation = d * holder.rotation;
            holder.position += cam.transform.position - headCam.position;
            Debug.Log("RIGTEST: aligned on " + headCam.name);
        }
        else
        {
            holder.localPosition = new Vector3(0f, -0.1f, 0.1f);
            Debug.LogWarning("RIGTEST: no camera node in the model, using a guessed offset");
        }

        // report what the renderers are actually drawing with: a white hand is a material or a texture
        // answer, and the name of the shader is the difference between "no material" and "no texture"
        for (int i = 0; i < rs.Length && i < 6; i++)
        {
            var mat = rs[i].sharedMaterial;
            Debug.Log("RIGTEST: renderer " + rs[i].name + " enabled " + rs[i].enabled
                      + " shader " + (mat != null && mat.shader != null ? mat.shader.name : "NO MATERIAL")
                      + " tex " + (mat != null && mat.HasProperty("_MainTex") && mat.GetTexture("_MainTex") != null
                          ? mat.GetTexture("_MainTex").name : "none")
                      + " color " + (mat != null ? mat.color.ToString() : "-"));
        }

        PlayClips(inst);
    }

    void PlayClips(GameObject inst)
    {
        var ctrl = Resources.Load<RuntimeAnimatorController>(ControllerPath);
        var an = inst.GetComponentInChildren<Animator>(true);
        if (an == null) an = inst.AddComponent<Animator>();
        if (ctrl != null)
        {
            an.runtimeAnimatorController = ctrl;
            an.applyRootMotion = false;
            an.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            Debug.Log("RIGTEST: animator with controller " + ctrl.name + ", clips " + ctrl.animationClips.Length);
            return;
        }
        var leg = inst.GetComponentInChildren<Animation>(true);
        if (leg != null)
        {
            int n = 0;
            foreach (AnimationState st in leg) { if (st == null || st.clip == null) continue; n++; if (n == 1) leg.Play(st.clip.name); }
            Debug.Log("RIGTEST: legacy animation, " + n + " states");
            return;
        }
        Debug.LogWarning("RIGTEST: no animation at all in the model");
    }

    // READY-MADE ENEMY MODELS, STANDING STILL. No AI, no movement, no weapon logic, no spawner: three
    // of the pack's own soldiers placed on the floor facing the camera, so the only question they can
    // answer is whether a ready-made character model renders correctly in this engine. If one of them is
    // white, untextured or inside-out, the log names its shader and its texture.
    static readonly string[] EnemyPaths =
    {
        "Models/Quantum/SoldierB_Enemy",
        "Models/Tactical/Soldier_Tactical_LOD0",
        "Models/Soldier/soldier"
    };

    void SpawnEnemies()
    {
        var spots = new[] { new Vector3(-1.6f, 0f, 4.5f), new Vector3(0.4f, 0f, 5.4f), new Vector3(2.2f, 0f, 6.2f) };
        int made = 0;
        for (int i = 0; i < EnemyPaths.Length; i++)
        {
            var pf = Resources.Load<GameObject>(EnemyPaths[i]);
            if (pf == null) { Debug.LogWarning("RIGTEST: enemy model missing at " + EnemyPaths[i]); continue; }
            var go = Instantiate(pf);
            go.name = "Enemy_" + pf.name;
            go.transform.position = spots[i];
            // face the camera, so the front of the model is what he sees first
            go.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            var rs = go.GetComponentsInChildren<Renderer>(true);
            var mat = rs.Length > 0 ? rs[0].sharedMaterial : null;
            Debug.Log("RIGTEST: enemy " + EnemyPaths[i] + " renderers " + rs.Length
                      + " shader " + (mat != null && mat.shader != null ? mat.shader.name : "NO MATERIAL")
                      + " tex " + (mat != null && mat.HasProperty("_MainTex") && mat.GetTexture("_MainTex") != null
                          ? mat.GetTexture("_MainTex").name : "none")
                      + " bounds " + (rs.Length > 0 ? rs[0].bounds.size.ToString("F2") : "-"));
            made++;
        }
        Debug.Log("RIGTEST: " + made + " enemy models standing");
    }

    static Transform FindDeep(Transform t, string name)
    {
        if (t == null) return null;
        if (t.name == name) return t;
        for (int i = 0; i < t.childCount; i++)
        {
            var r = FindDeep(t.GetChild(i), name);
            if (r != null) return r;
        }
        return null;
    }

    void Update()
    {
        if (cam == null) return;
        // touch only: he plays this on a phone. Right half drags the look, left half walks.
        for (int i = 0; i < Input.touchCount; i++)
        {
            var t = Input.GetTouch(i);
            bool right = t.position.x > Screen.width * 0.5f;
            if (t.phase == TouchPhase.Began)
            {
                if (right && lookFinger == -1) { lookFinger = t.fingerId; lookLast = t.position; }
                else if (!right && moveFinger == -1) { moveFinger = t.fingerId; moveOrigin = t.position; move = Vector3.zero; }
            }
            else if (t.phase == TouchPhase.Moved || t.phase == TouchPhase.Stationary)
            {
                if (t.fingerId == lookFinger)
                {
                    Vector2 d = t.position - lookLast; lookLast = t.position;
                    // the yaw belongs to the body and the pitch to the head: writing both on the camera
                    // and the yaw on the body again doubles it, and the view turns twice as fast as the finger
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
        // keyboard, so the same apk can be checked on a desktop player
        if (Input.GetKey(KeyCode.W)) move.z += 1f;
        if (Input.GetKey(KeyCode.S)) move.z -= 1f;
        if (Input.GetKey(KeyCode.A)) move.x -= 1f;
        if (Input.GetKey(KeyCode.D)) move.x += 1f;

        Vector3 step = player.right * move.x + player.forward * move.z;
        if (step.sqrMagnitude > 1f) step.Normalize();
        player.position += step * (3.2f * Time.deltaTime);
        player.rotation = Quaternion.Euler(0f, yaw, 0f);
    }
}
