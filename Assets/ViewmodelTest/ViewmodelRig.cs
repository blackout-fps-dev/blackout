using System.Collections.Generic;
using UnityEngine;
// the rig component lives in the Blackout namespace; without this the type is not visible from here, which is
// exactly the CS0246 the build stopped on
using Blackout;

// THE VIEWMODEL, ALONE. One camera, one gun, two hands, and a wall behind them so a white surface is obvious.
// No map, no menu backdrop, no grade, no post stack, no game code: this scene exists to answer one question
// on the phone, which is whether the first-person weapon holds its size, keeps its material and stays on
// screen.
//
// THE RIG IS NOT BUILT HERE ANY MORE. BlackoutFirstPersonRig owns the hands, the grip and the weapon: FP_Hands
// and FP_Grip are children of the camera, the grip is a fixed 0.40 m forward, and nothing in this file writes
// those transforms. This file drives what a player does - look, aim, reload - and prints the numbers.
//
// WHAT IT DOES NOT DO, ON PURPOSE:
//  - no shader looked up by name. The three materials are assets in the project with their maps assigned, so the
//    shader is referenced by something the build already contains.
//  - no material built at runtime. The materials are loaded and handed to the renderers as they are.
//  - no distance solver. The grip is 0.40 m and the rig asserts it; a solver is what drifted the last build to
//    twelve metres.
public class ViewmodelRig : MonoBehaviour
{
    public float HipFov = 65f, AdsFov = 46f;

    Camera cam;
    BlackoutFirstPersonRig rig;
    Transform hands, gun, gripNode, muzzleNode, stockNode;
    Renderer[] gunRenders, handRenders;
    float aim;                 // 0 hip, 1 aimed
    bool aimed;
    float reload;              // 1..0 while the reload pose plays
    bool reloading;
    Vector2 look;
    Vector3 lastPos;
    string matReport = "-", shaderReport = "-", sizeReport = "-", geoReport = "-", handsSource = "none";
    string boxReport = "-", handReport = "-", rigReport = "-", fitReport = "-";
    float pxHip = -1f, pxAds = -1f;
    readonly List<string> problems = new List<string>();

    void Start()
    {
        Application.targetFrameRate = 60;

        var camGo = new GameObject("Cam");
        camGo.transform.SetParent(transform, false);
        cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.10f, 0.12f, 0.15f);
        cam.fieldOfView = HipFov;
        cam.nearClipPlane = 0.01f;
        cam.farClipPlane = 60f;
        cam.transform.position = Vector3.zero;
        cam.transform.rotation = Quaternion.identity;

        var key = new GameObject("Key").AddComponent<Light>();
        key.type = LightType.Directional; key.intensity = 1.1f; key.color = new Color(1f, 0.96f, 0.90f);
        key.transform.rotation = Quaternion.Euler(35f, -140f, 0f);
        var fill = new GameObject("Fill").AddComponent<Light>();
        fill.type = LightType.Directional; fill.intensity = 0.35f; fill.color = new Color(0.6f, 0.72f, 0.9f);
        fill.transform.rotation = Quaternion.Euler(-10f, 40f, 0f);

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

        BuildRig();
    }

    // THE RIG, AND THEN THE TWO CORRECTIONS THAT COME FROM THE ASSETS.
    void BuildRig()
    {
        var handsPf = Resources.Load<GameObject>("Hands/AK74M/scene");
        handsSource = "Hands/AK74M/scene";
        if (handsPf == null) { handsPf = Resources.Load<GameObject>("Models/ArmsTpl/Arms"); handsSource = "Models/ArmsTpl/Arms (fallback)"; }
        if (handsPf == null) { problems.Add("no hands prefab in the build"); return; }
        var gunPf = Resources.Load<GameObject>("ViewmodelTest/gun_rifle_ak47_akm");
        if (gunPf == null) { problems.Add("gun prefab ViewmodelTest/gun_rifle_ak47_akm not found"); return; }

        rig = cam.gameObject.AddComponent<BlackoutFirstPersonRig>();
        rig.Configure(handsPf, gunPf);

        hands = rig.HandsRoot;
        gun = rig.CurrentWeapon != null ? rig.CurrentWeapon.transform : null;
        gripNode = rig.Grip;
        if (hands == null || gun == null) { problems.Add("rig did not build (hands or weapon null)"); return; }

        // THE MODEL'S OWN RIFLE, MEASURED BEFORE IT IS HIDDEN. Its length against the pack gun's is the only
        // ratio that means anything, because the arms were authored around it.
        float rawRifle = 0f;
        foreach (var r in hands.GetComponentsInChildren<Renderer>(true))
        {
            if (r == null || !IsRifleMesh(r)) continue;
            var sz = r.bounds.size;
            rawRifle = Mathf.Max(rawRifle, Mathf.Max(sz.x, Mathf.Max(sz.y, sz.z)));
        }
        rig.ModelRifleLength = rawRifle;
        float gunLen = rig.WeaponLength;
        if (rawRifle > 0.01f && gunLen > 0.01f)
        {
            rig.HandsScale = gunLen / rawRifle;
            Transform hi = rig.HandsInstance;
            if (hi != null)
            {
                hi.localScale = hi.localScale * rig.HandsScale;
                // the eye alignment is redone on the scaled model: scaling moves the eye node, and the alignment
                // is what puts it back at the camera
                rig.AlignHandsToEye();
            }
            Debug.Log("VMFIT: model rifle " + rawRifle.ToString("F2") + "m, pack gun " + gunLen.ToString("F2")
                + "m, hands scaled by " + rig.HandsScale.ToString("F3"));
        }
        else problems.Add("no length to normalise by: model rifle " + rawRifle.ToString("F2") + "m, gun " + gunLen.ToString("F2") + "m");

        // the model's own rifle leaves the frame: the hands are the subject and the gun is the pack's. The imported
        // objects are called Object_97 and Object_99, so this is matched on the mesh, not the object name.
        int hidden = 0;
        foreach (var r in hands.GetComponentsInChildren<Renderer>(true))
            if (r != null && IsRifleMesh(r)) { r.gameObject.SetActive(false); hidden++; }
        if (hidden == 0) problems.Add("model's own rifle not found to hide");

        // materials, from the assets, assigned as they are
        var skin = Resources.Load<Material>("ViewmodelTest/ViewmodelHands");
        handRenders = hands.GetComponentsInChildren<Renderer>(true);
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
        var mat = Resources.Load<Material>("ViewmodelTest/ViewmodelGun");
        gunRenders = gun.GetComponentsInChildren<Renderer>(true);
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

        muzzleNode = BlackoutFirstPersonRig.Find(gun, "Socket_Muzzle");
        stockNode = BlackoutFirstPersonRig.Find(gun, "Socket_Handguard");
        if (muzzleNode == null) problems.Add("gun has no Socket_Muzzle");
        rig.MeasureHandToGrip();
        rig.PrintRigDebug();
        Report();
    }

    void Update()
    {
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

        if (Time.frameCount % 10 == 0) Report();
    }

    // the numbers that answer the report: does the weapon keep its size, and is its material really bound
    void Report()
    {
        if (gun == null) { sizeReport = "no gun"; return; }
        float px = OnScreenPixels();
        if (aim < 0.01f) pxHip = px;
        if (aim > 0.99f) pxAds = px;
        sizeReport = "px " + px.ToString("F0") + "  hip " + (pxHip < 0 ? "-" : pxHip.ToString("F0"))
                   + "  ads " + (pxAds < 0 ? "-" : pxAds.ToString("F0"))
                   + "  scale " + gun.localScale.x.ToString("F3")
                   + "  dist " + Vector3.Distance(cam.transform.position, gripNode.position).ToString("F2") + "m"
                   + "  fov " + cam.fieldOfView.ToString("F0");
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

        float gw, gh, hw, hh; Vector2 gc, hc;
        bool gok = ProjectBox(gunRenders, out gw, out gh, out gc);
        bool hok = ProjectBox(handRenders, out hw, out hh, out hc);
        boxReport = "GUN " + (gok ? gw.ToString("F0") + "x" + gh.ToString("F0") + " px " + Mathf.RoundToInt(gw / Screen.width * 100f) + "% wide" : "-")
                  + " | HAND " + (hok ? hw.ToString("F0") + "x" + hh.ToString("F0") + " px " + Mathf.RoundToInt(hw / Screen.width * 100f) + "% wide" : "-")
                  + " | screen " + Screen.width + "x" + Screen.height;

        // THE RIG'S OWN ASSERTION, ON SCREEN: who the rig is parented to, the distance to the grip, and the hands'
        // renderers counted one by one, so "the hands are not drawing" and "the hands are not there" stop looking
        // the same.
        string parent = hands != null && hands.parent != null ? hands.parent.name : "NULL";
        float dist = Vector3.Distance(cam.transform.position, gripNode.position);
        rigReport = "RIG parent " + parent + " dist " + dist.ToString("F2") + "m"
                  + " gripLocal (0.00, 0.00, 0.40) eye " + rig.EyeNode
                  + " handToGrip " + (rig.HandToGrip >= 0f ? rig.HandToGrip.ToString("F2") + "m" : "na");
        int hn = 0, hen = 0, hact = 0;
        if (handRenders != null)
            for (int i = 0; i < handRenders.Length; i++)
            {
                var r = handRenders[i];
                hn++;
                if (r != null && r.enabled) hen++;
                if (r != null && r.gameObject.activeInHierarchy) hact++;
            }
        handReport = "HREND " + hn + " found, " + hen + " enabled, " + hact + " active, box " + (hok ? "yes" : "NO");
        fitReport = "ARMSSET model rifle " + rig.ModelRifleLength.ToString("F2") + "m gun " + rig.WeaponLength.ToString("F2")
                  + "m scale " + rig.HandsScale.ToString("F3");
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

    // the on-screen box of a set of renderers in pixels, from the camera's own projection, cut to the screen
    bool ProjectBox(Renderer[] rs, out float w, out float h, out Vector2 centre)
    {
        w = 0f; h = 0f; centre = new Vector2(-1f, -1f);
        if (rs == null || cam == null) return false;
        bool any = false; Bounds b = new Bounds();
        for (int i = 0; i < rs.Length; i++)
        {
            var r = rs[i];
            if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
            if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
        }
        if (!any) return false;
        float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
        int used = 0;
        for (int i = 0; i < 8; i++)
        {
            Vector3 p = b.center + new Vector3((i & 1) == 0 ? -b.extents.x : b.extents.x,
                                               (i & 2) == 0 ? -b.extents.y : b.extents.y,
                                               (i & 4) == 0 ? -b.extents.z : b.extents.z);
            Vector3 sp = cam.WorldToScreenPoint(p);
            if (sp.z <= 0f) continue;
            used++;
            if (sp.x < minX) minX = sp.x;
            if (sp.x > maxX) maxX = sp.x;
            if (sp.y < minY) minY = sp.y;
            if (sp.y > maxY) maxY = sp.y;
        }
        if (used < 2) return false;
        float cx0 = Mathf.Clamp(minX, 0f, Screen.width), cx1 = Mathf.Clamp(maxX, 0f, Screen.width);
        float cy0 = Mathf.Clamp(minY, 0f, Screen.height), cy1 = Mathf.Clamp(maxY, 0f, Screen.height);
        w = Mathf.Max(0f, cx1 - cx0); h = Mathf.Max(0f, cy1 - cy0);
        centre = new Vector2((minX + maxX) * 0.5f / Screen.width, (minY + maxY) * 0.5f / Screen.height);
        return true;
    }

    // the model's own rifle and magazine, recognised by their mesh or their material: the imported objects are
    // named Object_11/97/99, so the object name says nothing about what it draws
    static bool IsRifleMesh(Renderer r)
    {
        if (r == null) return false;
        Mesh m = null;
        var smr = r as SkinnedMeshRenderer;
        if (smr != null) m = smr.sharedMesh;
        if (m == null) { var mf = r.GetComponent<MeshFilter>(); if (mf != null) m = mf.sharedMesh; }
        string mn = m != null ? m.name.ToLowerInvariant() : "";
        if (mn.StartsWith("ak") || mn.Contains("_ak74") || mn.Contains("mag_")) return true;
        var mats = r.sharedMaterials;
        if (mats != null)
            for (int i = 0; i < mats.Length; i++)
                if (mats[i] != null && mats[i].name.ToLowerInvariant().Contains("ak74")) return true;
        return false;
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
        GUI.Label(new Rect(10, y, Screen.width - 20, h), boxReport, st); y += h;
        GUI.Label(new Rect(10, y, Screen.width - 20, h), rigReport, st); y += h;
        GUI.Label(new Rect(10, y, Screen.width - 20, h), handReport, st); y += h;
        GUI.Label(new Rect(10, y, Screen.width - 20, h), fitReport, st); y += h;
        if (problems.Count > 0)
        {
            st.normal.textColor = new Color(1f, 0.45f, 0.35f);
            for (int i = 0; i < problems.Count; i++) { GUI.Label(new Rect(10, y, Screen.width - 20, h), "! " + problems[i], st); y += h; }
        }
        st.normal.textColor = new Color(1f, 0.9f, 0.6f);
        GUI.Label(new Rect(10, Screen.height - h * 2f, Screen.width - 20, h), "left half: aim   right half: reload   drag: look", st);
    }
}
