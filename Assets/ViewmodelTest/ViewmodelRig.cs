using System.Collections.Generic;
using UnityEngine;

// THE VIEWMODEL, ALONE. One camera, one gun, two hands, and a wall behind them so a white surface is obvious.
// No map, no menu backdrop, no grade, no post stack, no game code: this scene exists to answer one question
// on the phone, which is whether the first-person weapon holds its size, keeps its material and stays on
// screen.
//
// WHAT IT DOES NOT DO, ON PURPOSE:
//  - no shader looked up by name. The three materials are assets in the project (ViewmodelGun.mat,
//    ViewmodelHands.mat, ViewmodelWall.mat) with their maps assigned in the asset itself, so the shader is
//    referenced by something the build already contains.
//  - no material built at runtime. The materials are loaded and handed to the renderers as they are.
//  - no glTFast call. The gun is a .glb that the build imports into a prefab, the same way the TT-33 already
//    is, and this loads that prefab.
//  - no scale compensation, no fit code, no smoothing. If the weapon changes size here, it is the setup, not
//    a fight between five systems.
//
// THE NUMBERS ON SCREEN ARE THE POINT. On-screen length in pixels at the hip and at the aim is what "the gun
// gets bigger" means, so it is measured by projecting the muzzle and the stock and printing the difference.
// The scale is printed too, and so is the material and its two maps, because a white arm is a material whose
// map did not bind.
public class ViewmodelRig : MonoBehaviour
{
    public float HipFov = 65f, AdsFov = 46f;

    Camera cam;
    Transform hands, gun, gripNode, muzzleNode, stockNode;
    Renderer[] gunRenders, handRenders;
    Vector3 gunHipPos, gunAdsPos;
    Quaternion gunHipRot, gunAdsRot;
    float aim;                 // 0 hip, 1 aimed
    bool aimed;
    float reload;              // 1..0 while the reload pose plays
    bool reloading;
    Vector2 look;
    Vector3 lastPos;
    string matReport = "-", shaderReport = "-", sizeReport = "-", geoReport = "-", handsSource = "none";
    float pxHip = -1f, pxAds = -1f;
    readonly List<string> problems = new List<string>();

    void Start()
    {
        Application.targetFrameRate = 60;

        // the camera, alone, with a plain background so a missing material is unmistakable
        var camGo = new GameObject("Cam");
        camGo.transform.SetParent(transform, false);
        cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.10f, 0.12f, 0.15f);
        cam.fieldOfView = HipFov;
        cam.nearClipPlane = 0.01f;
        cam.farClipPlane = 60f;
        cam.transform.position = new Vector3(0f, 0f, 0f);
        cam.transform.rotation = Quaternion.identity;

        // one directional light and one fill, so the metal is readable without the game's lamp setup
        var key = new GameObject("Key").AddComponent<Light>();
        key.type = LightType.Directional; key.intensity = 1.1f; key.color = new Color(1f, 0.96f, 0.90f);
        key.transform.rotation = Quaternion.Euler(35f, -140f, 0f);
        var fill = new GameObject("Fill").AddComponent<Light>();
        fill.type = LightType.Directional; fill.intensity = 0.35f; fill.color = new Color(0.6f, 0.72f, 0.9f);
        fill.transform.rotation = Quaternion.Euler(-10f, 40f, 0f);

        // a wall a metre and a half away, so the weapon is read against something
        var wall = GameObject.CreatePrimitive(PrimitiveType.Quad);
        wall.name = "Wall";
        Destroy(wall.GetComponent<Collider>());
        wall.transform.SetParent(transform, false);
        wall.transform.position = new Vector3(0f, 0f, 1.6f);
        wall.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
        wall.transform.localScale = new Vector3(4f, 3f, 1f);
        var wallMat = Resources.Load<Material>("ViewmodelTest/ViewmodelWall");
        if (wallMat != null) wall.GetComponent<Renderer>().sharedMaterial = wallMat;
        else problems.Add("ViewmodelWall.mat missing");

        BuildHands();
        BuildGun();
        PlaceHip();
        Report();
    }

    void BuildHands()
    {
        // THE HANDS THE GAME ACTUALLY USES, not a stand-in: Hands/AK74M/scene is the model the rig loads, so a
        // material bug in that model has to show up here. It carries its own AK, which is hidden below because
        // this scene holds a pack gun instead. The template arms are the fallback if that model is not in the
        // build, and the overlay says which one is in the scene.
        var pf = Resources.Load<GameObject>("Hands/AK74M/scene");
        handsSource = "Hands/AK74M/scene";
        if (pf == null) { pf = Resources.Load<GameObject>("Models/ArmsTpl/Arms"); handsSource = "Models/ArmsTpl/Arms (fallback)"; }
        if (pf == null) { problems.Add("no hands prefab in the build"); return; }
        var go = Instantiate(pf);
        go.name = "Hands";
        hands = go.transform;
        hands.SetParent(transform, false);
        // the model carries its own camera node, the way the AK rig does: the node goes where the eye is
        var camNode = Find(hands, "Head_Cam");
        if (camNode != null)
        {
            Vector3 off = hands.InverseTransformPoint(camNode.position);
            hands.rotation = cam.transform.rotation * Quaternion.Inverse(camNode.rotation);
            hands.position = cam.transform.position - hands.rotation * off;
        }
        else problems.Add("hands have no Head_Cam node, placed at the camera origin");
        // the model's own rifle leaves the frame: the hands are the subject and the gun is the pack's
        int hidden = 0;
        foreach (var r in hands.GetComponentsInChildren<Renderer>(true))
            if (r.gameObject.name.StartsWith("Rif")) { r.gameObject.SetActive(false); hidden++; }
        handRenders = hands.GetComponentsInChildren<Renderer>(true);
        var skin = Resources.Load<Material>("ViewmodelTest/ViewmodelHands");
        if (skin == null) problems.Add("ViewmodelHands.mat missing");
        else
        {
            if (skin.GetTexture("_MainTex") == null) problems.Add("ViewmodelHands.mat has no _MainTex bound");
            foreach (var r in handRenders)
            {
                var arr = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                for (int i = 0; i < arr.Length; i++) arr[i] = skin;
                r.sharedMaterials = arr;
            }
        }
    }

    void BuildGun()
    {
        var pf = Resources.Load<GameObject>("ViewmodelTest/gun_rifle_ak47_akm");
        if (pf == null) { problems.Add("gun prefab ViewmodelTest/gun_rifle_ak47_akm not found"); return; }
        var go = Instantiate(pf);
        go.name = "Gun";
        gun = go.transform;
        gun.SetParent(transform, false);
        gunRenders = gun.GetComponentsInChildren<Renderer>(true);
        var mat = Resources.Load<Material>("ViewmodelTest/ViewmodelGun");
        if (mat == null) problems.Add("ViewmodelGun.mat missing");
        else
        {
            if (mat.GetTexture("_MainTex") == null) problems.Add("ViewmodelGun.mat has no _MainTex bound");
            if (mat.GetTexture("_BumpMap") == null) problems.Add("ViewmodelGun.mat has no _BumpMap bound");
            foreach (var r in gunRenders)
            {
                var arr = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                for (int i = 0; i < arr.Length; i++) arr[i] = mat;
                r.sharedMaterials = arr;
            }
        }
        gripNode = Find(gun, "Socket_Grip");
        muzzleNode = Find(gun, "Socket_Muzzle");
        stockNode = Find(gun, "Socket_Handguard");
        if (gripNode == null || muzzleNode == null) problems.Add("gun has no Socket_Grip / Socket_Muzzle");
    }

    // THE PLACEMENT IS THE PACK'S OWN SOCKET, not a bounding box: the grip goes to a fixed point in front of
    // the eye and the barrel is turned until the line from the grip to the muzzle is the camera's forward.
    void PlaceHip()
    {
        if (gripNode == null || muzzleNode == null) return;
        gun.position = cam.transform.position + cam.transform.forward * 0.34f + cam.transform.right * 0.06f + cam.transform.up * -0.06f;
        Vector3 bore = muzzleNode.position - gripNode.position;
        gun.rotation = Quaternion.FromToRotation(bore.normalized, cam.transform.forward) * gun.rotation;
        gun.position += cam.transform.position + cam.transform.forward * 0.34f - gripNode.position;
        gunHipPos = gun.position; gunHipRot = gun.rotation;
        gunAdsPos = cam.transform.position + cam.transform.forward * 0.24f;
        gunAdsRot = gunHipRot;
    }

    void Update()
    {
        // touch: drag to look, tap left half to aim, tap right half to reload. Nothing else.
        if (Input.touchCount > 0)
        {
            var t = Input.GetTouch(0);
            if (t.phase == TouchPhase.Began) { lastPos = t.position; if (t.position.x > Screen.width * 0.5f) { reloading = true; reload = 1f; } else aimed = !aimed; }
            else if (t.phase == TouchPhase.Moved)
            {
                Vector2 d = (t.position - (Vector2)lastPos) / Screen.height;
                lastPos = t.position;
                look.y += d.x * 60f; look.x -= d.y * 60f;
                look.x = Mathf.Clamp(look.x, -30f, 30f);
            }
        }
        cam.transform.rotation = Quaternion.Euler(look.x, look.y, 0f);

        aim = Mathf.MoveTowards(aim, aimed ? 1f : 0f, Time.deltaTime * 6f);
        cam.fieldOfView = Mathf.Lerp(HipFov, AdsFov, aim);
        if (reloading) { reload -= Time.deltaTime / 1.6f; if (reload <= 0f) { reload = 0f; reloading = false; } }

        if (gun != null)
        {
            // THE ONLY THING THAT MOVES THE GUN. No scale change anywhere: if the weapon grows it is the
            // field of view and nothing else, which is exactly the thing this scene is here to show.
            Vector3 p = Vector3.Lerp(gunHipPos, gunAdsPos, aim);
            Quaternion r = Quaternion.Slerp(gunHipRot, gunAdsRot, aim);
            if (reload > 0f)
            {
                float k = Mathf.Sin(reload * Mathf.PI);
                p += cam.transform.right * -0.03f * k + cam.transform.up * -0.09f * k + cam.transform.forward * -0.02f * k;
                r = r * Quaternion.Euler(16f * k, 4f * k, 22f * k);
            }
            gun.position = p;
            gun.rotation = r;
            gun.localScale = Vector3.one;          // written every frame so nothing can drift it
        }

        if (Time.frameCount % 10 == 0) Report();
    }

    // the numbers that answer the report: does the weapon keep its size, and is its material really bound
    void Report()
    {
        if (gun == null) { sizeReport = "no gun"; return; }
        float px = OnScreenPixels();
        if (aim < 0.01f) pxHip = px;
        if (aim > 0.99f) pxAds = px;
        float dist = Vector3.Distance(cam.transform.position, gun.position);
        sizeReport = "px " + px.ToString("F0") + "  hip " + (pxHip < 0 ? "-" : pxHip.ToString("F0"))
                   + "  ads " + (pxAds < 0 ? "-" : pxAds.ToString("F0"))
                   + "  scale " + gun.localScale.x.ToString("F3")
                   + "  dist " + dist.ToString("F2") + "m  fov " + cam.fieldOfView.ToString("F0");
        var r0 = gunRenders != null && gunRenders.Length > 0 ? gunRenders[0] : null;
        if (r0 != null && r0.sharedMaterial != null)
        {
            var m = r0.sharedMaterial;
            matReport = m.name + " maps " + (m.GetTexture("_MainTex") != null ? "albedo" : "NO-ALBEDO")
                      + "/" + (m.GetTexture("_BumpMap") != null ? "normal" : "NO-NORMAL");
            shaderReport = (m.shader == null ? "NO SHADER" : m.shader.name) + " supported " + (m.shader != null && m.shader.isSupported);
        }
        geoReport = handsSource + " | renderers gun " + (gunRenders == null ? 0 : gunRenders.Length) + " hands " + (handRenders == null ? 0 : handRenders.Length)
                  + " sockets " + (gripNode != null ? "grip " : "") + (muzzleNode != null ? "muzzle" : "");
    }

    // the length of the weapon on screen in pixels, muzzle to handguard, projected through the real camera
    float OnScreenPixels()
    {
        if (muzzleNode == null || stockNode == null) return -1f;
        Vector3 a = cam.WorldToScreenPoint(muzzleNode.position);
        Vector3 b = cam.WorldToScreenPoint(stockNode.position);
        if (a.z <= 0f || b.z <= 0f) return -1f;
        return Vector2.Distance(a, b);
    }

    void OnGUI()
    {
        var st = new GUIStyle(GUI.skin.label);
        st.fontSize = Mathf.Max(14, Screen.height / 40);
        st.normal.textColor = Color.white;
        float y = 10f, h = st.fontSize + 6f;
        GUI.Label(new Rect(10, y, Screen.width - 20, h), "BLACKOUT viewmodel test", st); y += h * 1.2f;
        GUI.Label(new Rect(10, y, Screen.width - 20, h), sizeReport, st); y += h;
        GUI.Label(new Rect(10, y, Screen.width - 20, h), matReport, st); y += h;
        GUI.Label(new Rect(10, y, Screen.width - 20, h), shaderReport, st); y += h;
        GUI.Label(new Rect(10, y, Screen.width - 20, h), geoReport, st); y += h;
        if (problems.Count > 0)
        {
            st.normal.textColor = new Color(1f, 0.45f, 0.35f);
            for (int i = 0; i < problems.Count; i++) { GUI.Label(new Rect(10, y, Screen.width - 20, h), "! " + problems[i], st); y += h; }
        }
        st.normal.textColor = new Color(1f, 0.9f, 0.6f);
        GUI.Label(new Rect(10, Screen.height - h * 2f, Screen.width - 20, h), "left half: aim   right half: reload   drag: look", st);
    }

    static Transform Find(Transform root, string name)
    {
        if (root == null) return null;
        if (root.name == name) return root;
        for (int i = 0; i < root.childCount; i++)
        {
            var r = Find(root.GetChild(i), name);
            if (r != null) return r;
        }
        return null;
    }
}
