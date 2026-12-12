using System.Collections.Generic;
using UnityEngine;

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
    // how far the whole viewmodel is pushed away from the eye. See step 2b in WireRig.
    public float ViewmodelBack = 0.45f;

    Camera cam;
    BlackoutViewmodelRig rig;
    float modelRifleLen = -1f, weaponLen = -1f, handsScale = 1f, handToGrip = -1f;
    string eyeNode = "none";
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
    Vector3 placedAxis = Vector3.zero;
    readonly List<string> problems = new List<string>();

    void Start()
    {
        Application.targetFrameRate = 60;

        // THE CAMERA AND THE RIG COME FROM THE SCENE. BlackoutViewmodelRig owns FP_Rig, Hands, GripPoint and the
        // weapon, and nothing here writes any of those transforms: this scene drives look, aim and reload and
        // prints the numbers.
        cam = GetComponentInChildren<Camera>(true);
        if (cam == null) { problems.Add("no camera in the scene"); return; }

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

        WireRig();
    }

    // the two corrections this scene makes, both read off the assets, neither of them a change to the rig script
    void WireRig()
    {
        rig = cam.GetComponent<BlackoutViewmodelRig>();
        if (rig == null) { problems.Add("BlackoutViewmodelRig not on the camera"); return; }
        if (!rig.Ready) { problems.Add("BlackoutViewmodelRig is not initialised (its DebugCheck line says why)"); return; }

        hands = rig.Rig;
        gripNode = rig.GripPoint;
        var holder = hands != null ? hands.Find("Hands") : null;
        var model = holder != null ? holder.Find("HandsModel") : null;
        gun = gripNode != null && gripNode.childCount > 0 ? gripNode.GetChild(0) : null;
        if (model == null) { problems.Add("no HandsModel under FP_Rig/Hands"); return; }
        if (gun == null) { problems.Add("no weapon under GripPoint"); return; }

        // 1. THE MODEL IS BROUGHT TO THE WEAPON'S SIZE. Its own rifle measures 2.76 m and the pack gun 0.88 m: the
        // ratio between them is the only honest scale, and at 1.0 the arms are 1.3 m across and fill the frame.
        float rawRifle = 0f;
        foreach (var r in model.GetComponentsInChildren<Renderer>(true))
        {
            if (r == null || !IsRifleMesh(r)) continue;
            var sz = r.bounds.size;
            rawRifle = Mathf.Max(rawRifle, Mathf.Max(sz.x, Mathf.Max(sz.y, sz.z)));
        }
        float gunLen = CombinedSize(gun);
        modelRifleLen = rawRifle; weaponLen = gunLen;
        if (rawRifle > 0.01f && gunLen > 0.01f)
        {
            handsScale = gunLen / rawRifle;
            model.localScale = model.localScale * handsScale;
            Debug.Log("VMFIT: model rifle " + rawRifle.ToString("F2") + "m, pack gun " + gunLen.ToString("F2")
                + "m, hands scaled by " + handsScale.ToString("F3"));
        }
        else problems.Add("no length to normalise by: model rifle " + rawRifle.ToString("F2") + "m, gun " + gunLen.ToString("F2") + "m");

        // 2. THE MODEL IS MOVED SO ITS OWN CAMERA NODE SITS AT THE EYE. Without this the camera is at the model's
        // origin, which is inside the arms: that is the frame with one hand across the whole screen.
        AlignHandsToEye(model);

        // 2b. AND THEN THE WHOLE MODEL IS PUSHED BACK. The asset holds its rifle with the eye 0.42 m behind
        // the grip, and at this camera's field of view that draws the gun across 68% of the screen and the
        // arms across 74%: a life-size rifle at a life-size distance fills the frame, which is exactly why no
        // game draws one there. 0.45 m back is the whole of the fix for both numbers - 0.40 m becomes 0.85 m
        // and both read about a third of the screen - and the hands and the gun keep their proportions
        // because the whole model moves together, not the gun alone.
        model.localPosition += Vector3.forward * ViewmodelBack;

        // the model's own rifle leaves the frame, matched on the mesh: the imported objects are Object_97/99
        int hidden = 0;
        foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            if (r != null && IsRifleMesh(r)) { r.gameObject.SetActive(false); hidden++; }
        if (hidden == 0) problems.Add("model's own rifle not found to hide");

        var skin = Resources.Load<Material>("ViewmodelTest/ViewmodelHands");
        handRenders = model.GetComponentsInChildren<Renderer>(true);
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

        muzzleNode = Find(gun, "Socket_Muzzle");
        stockNode = Find(gun, "Socket_Handguard");
        if (muzzleNode == null) problems.Add("gun has no Socket_Muzzle");
        PlaceWeaponInHand(model);
        rig.DebugCheck();   // the rig's own line, printed after the two corrections
        Report();
    }

    void AlignHandsToEye(Transform model)
    {
        var eye = FindPrefix(model, "Head_Cam");
        if (eye == null) { problems.Add("hands model has no Head_Cam node"); return; }
        eyeNode = eye.name;
        Quaternion eyeInInstance = eye.rotation * Quaternion.Inverse(model.rotation);
        model.localRotation = Quaternion.Inverse(eyeInInstance);
        // THE SCALE COUNTS. InverseTransformPoint hands back the eye in the model's own units, and the model is
        // scaled by 0.319, so placing it at -(rotation * off) leaves the eye short by off * (1 - scale) - a
        // quarter of a metre on this model, which is enough to put the arms out of the frame entirely.
        Vector3 off = model.InverseTransformPoint(eye.position);
        Vector3 scaled = Vector3.Scale(off, model.localScale);
        model.localPosition = -(model.localRotation * scaled);
        // and a skinned mesh whose bounds were not updated after the model was moved is culled by Unity, which
        // draws the weapon (a plain mesh) and not the arms. The game's own rig sets this for the same reason.
        foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            if (smr != null) smr.updateWhenOffscreen = true;
    }

    // 3. THE WEAPON GOES INTO THE HAND BY MEASUREMENT. The hands are placed by measuring where the model's
    // own Head_Cam node really is, which is why they land right; the weapon used to be placed by numbers
    // copied out of the glTF file, which are correct in the file and wrong in the scene because the prefab
    // carries a root rotation of its own. So the gun is not moved by typed numbers any more: its grip socket
    // is put on the right hand bone, its barrel takes the direction of the model's own authored rifle, and
    // its roll is taken from the same rifle. handToGrip is then zero because the grip IS the hand, not
    // because a number was typed to make it so.
    void PlaceWeaponInHand(Transform model)
    {
        var hand = FindPrefix(model, "Hand_R");
        var rifle = FindRifleBody(model);
        var tip = FindPrefix(model, "Rif_end");
        var gunGrip = Find(gun, "Socket_Grip");
        if (hand == null) { problems.Add("hands model has no Hand_R bone"); return; }
        if (gunGrip == null) { problems.Add("gun has no Socket_Grip"); return; }
        if (muzzleNode == null) { problems.Add("gun has no Socket_Muzzle"); return; }

        Vector3 axis = rifle != null && tip != null ? tip.position - rifle.position : Vector3.zero;
        if (axis.sqrMagnitude < 1e-6f)
        {
            problems.Add("no authored rifle axis to align to (Rif_ or Rif_end missing)");
            handToGrip = Vector3.Distance(hand.position, gunGrip.position);
            return;
        }
        axis.Normalize();

        // the gun's own barrel, in whatever frame it arrived in
        Vector3 gunAxis = muzzleNode.position - gunGrip.position;
        if (gunAxis.sqrMagnitude < 1e-6f) { problems.Add("gun muzzle and grip are the same point"); return; }
        gun.rotation = Quaternion.FromToRotation(gunAxis.normalized, axis) * gun.rotation;

        // and the roll, which FromToRotation leaves arbitrary: the gun's up is turned until it agrees with
        // the rifle's up, about the barrel axis, so a correctly aimed gun is not lying on its side
        Vector3 gunUp = Vector3.ProjectOnPlane(gun.up, axis);
        Vector3 wantUp = Vector3.ProjectOnPlane(rifle.up, axis);
        if (gunUp.sqrMagnitude > 1e-6f && wantUp.sqrMagnitude > 1e-6f)
            gun.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(gunUp, wantUp, axis), axis) * gun.rotation;

        // the grip socket lands on the hand bone. Read after the rotations, which moved it.
        gun.position += hand.position - gunGrip.position;

        handToGrip = Vector3.Distance(hand.position, gunGrip.position);
        placedAxis = axis;
        Debug.Log("VMHAND: grip on " + hand.name + ", barrel along " + axis.ToString("F2")
            + ", handToGrip " + handToGrip.ToString("F3") + "m, gun scale " + gun.localScale.x.ToString("F3")
            + ", model pushed back " + ViewmodelBack.ToString("F2") + "m");
    }

    // the model's own rifle body, the node its muzzle tip belongs to: "Rif_059", and NOT "Rif_end_079"
    static Transform FindRifleBody(Transform root)
    {
        if (root == null) return null;
        if (root.name.StartsWith("Rif_") && !root.name.StartsWith("Rif_end")) return root;
        for (int i = 0; i < root.childCount; i++)
        {
            var r = FindRifleBody(root.GetChild(i));
            if (r != null) return r;
        }
        return null;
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
        float dist = gripNode != null ? Vector3.Distance(cam.transform.position, gripNode.position) : -1f;
        rigReport = "RIG parent " + parent + " dist " + dist.ToString("F2") + "m"
                  + " gripLocal " + (gripNode != null ? gripNode.localPosition.ToString("F2") : "-")
                  + " eye " + eyeNode
                  + " handToGrip " + (handToGrip >= 0f ? handToGrip.ToString("F2") + "m" : "na");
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
        fitReport = "ARMSSET model rifle " + modelRifleLen.ToString("F2") + "m gun " + weaponLen.ToString("F2")
                  + "m scale " + handsScale.ToString("F3")
                  + " | gun scale " + (gun != null ? gun.localScale.x.ToString("F2") : "-")
                  + " back " + ViewmodelBack.ToString("F2") + "m"
                  + " axis " + placedAxis.ToString("F2");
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

    static float CombinedSize(Transform root)
    {
        var rs = root.GetComponentsInChildren<Renderer>(true);
        bool any = false; Bounds b = new Bounds();
        for (int i = 0; i < rs.Length; i++)
        {
            var r = rs[i];
            if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
            if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
        }
        if (!any) return -1f;
        return Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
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

    // the bones and nodes carry numeric suffixes (Hand_R_037, Head_Cam_014), so an exact match never finds them
    static Transform FindPrefix(Transform root, string prefix)
    {
        if (root == null) return null;
        if (root.name.StartsWith(prefix)) return root;
        for (int i = 0; i < root.childCount; i++)
        {
            var r = FindPrefix(root.GetChild(i), prefix);
            if (r != null) return r;
        }
        return null;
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
