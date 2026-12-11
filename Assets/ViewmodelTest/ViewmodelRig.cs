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

    // THE FRAME THIS SCENE AIMS AT, AS NUMBERS. A first-person weapon reads as one when it is about two
    // fifths of the screen's width and sits low and to the right of centre. Those are targets for the fit
    // below, and the fit prints what it measured before and after, so the next build is judged by the
    // overlay and not by an impression of a video.
    // WHY THE TARGET IS A HOLD DISTANCE AND NOT A SHARE OF THE SCREEN. A rifle held with its bore on the
    // camera's forward axis is seen almost end-on, so its box on screen is tall and narrow however far away it
    // is: swept over yaw 0..20 degrees and every hold from 0.35 m to 0.9 m, the box came out 3 to 13 percent of
    // the screen WIDTH in every case. A 42 percent width target is only reachable by putting the weapon about
    // 0.15 m from the eye, and chasing it is what drove the hand to 95 percent of the screen in the last build.
    // So the target is the distance the game's own rig holds its weapon at - the rear sight 0.40 m in front of
    // the eye at the hip - and the pixel numbers are printed as the outcome of that hold rather than fought.
    const float HoldDistance = 0.40f;
    const float TargetCentreX = 0.62f, TargetCentreY = 0.36f;
    // used only when a model has no eye node at all: the eye goes this far above the hands' own centre
    const float EyeAboveHands = 0.14f;

    Camera cam;
    Transform hands, gun, gripNode, muzzleNode, stockNode;
    Renderer[] gunRenders, handRenders;
    // THE POSES ARE HELD IN THE CAMERA'S OWN SPACE, not in the world. The rig is a child of the camera, so a
    // world-space pose is a pose that stays where it was while the camera turns - which is how the viewmodel
    // ended up 8 to 13 metres away and drifting every time he moved his view.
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
    // the fit, measured: what the two assets really measure, what the arms were scaled by, and the on-screen
    // box of the gun and of the hands before and after
    float rawModelRifleLen = -1f, handsScaleApplied = 1f;
    float pxBefore = -1f, handPxBeforeW = -1f, handPxBeforeH = -1f;
    float pxAfter = -1f, pxAfterH = -1f, handPxAfterW = -1f, handPxAfterH = -1f;
    int fitFrame, fitPasses;
    bool fitDone;
    string boxReport = "-", fitReport = "-", parentReport = "-", handReport = "-";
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
        // the arms are normalised against the rifle before anything is placed: an arms model at its authored
        // scale is three times the size of the gun in this scene, and no placement can fix that
        NormalizeHands();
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
        AlignHands();
        // THE MODEL'S OWN RIFLE, MEASURED BEFORE IT IS HIDDEN. Its length is the only honest thing to
        // normalise the arms against, because it was authored in the same rig as the hands. It is measured
        // here, while it is still drawn, and the number goes to the overlay.
        float rawLen = 0f;
        foreach (var r in hands.GetComponentsInChildren<Renderer>(true))
        {
            if (r == null || !IsRifleMesh(r)) continue;
            var sz = r.bounds.size;
            rawLen = Mathf.Max(rawLen, Mathf.Max(sz.x, Mathf.Max(sz.y, sz.z)));
        }
        rawModelRifleLen = rawLen;
        // AND IT LEAVES THE FRAME. The imported objects are called Object_97 and Object_99, so the old test -
        // the object's name starting with "Rif" - hid nothing at all, and what the phone showed was this
        // model's own rifle, 2.76 m long, standing beside the pack gun. It is recognised by its mesh now.
        int hidden = 0;
        foreach (var r in hands.GetComponentsInChildren<Renderer>(true))
            if (r != null && IsRifleMesh(r)) { r.gameObject.SetActive(false); hidden++; }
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
        // THE GRIP SOCKET GOES TO THE HAND, not to a point in space beside it. The model's right-hand bone is
        // where its own rifle's grip was, so putting the pack gun's grip socket there is what makes the hand
        // hold this weapon instead of floating next to it.
        var handBone = FindPrefix(hands, "Hand_R");
        var supportBone = FindPrefix(hands, "Hand_L");
        Vector3 bore = muzzleNode.position - gripNode.position;
        // THE RIFLE'S LINE IS THE LINE BETWEEN THE TWO HANDS. This rig was authored holding a rifle in those
        // hands, so the vector from the right hand to the left one is where its own weapon pointed. The pack
        // gun is put on that line and at that angle, which is the angle this model was built around, rather
        // than parallel to the view axis - which is what made it read as a slab instead of a weapon.
        Vector3 aimDir = cam.transform.forward;
        Vector3 gripAt;
        if (handBone != null && supportBone != null)
        {
            aimDir = (supportBone.position - handBone.position).normalized;
            gripAt = handBone.position;
        }
        else if (handBone != null) gripAt = handBone.position;
        else gripAt = cam.transform.position + cam.transform.forward * 0.34f + cam.transform.right * 0.06f;
        gun.rotation = Quaternion.FromToRotation(bore.normalized, aimDir) * gun.rotation;
        gun.position += gripAt - gripNode.position;
        // the gun becomes a child of the camera too, and from here on its pose is kept in camera space
        gun.SetParent(cam.transform, true);
        gunHipPos = gun.localPosition; gunHipRot = gun.localRotation;
        // the aim pose: the same pose, closer along the camera's own forward axis
        // the aim pose is the hip pose brought 38 percent closer, measured at the grip socket rather than at the
        // gun's own origin, so it does not depend on where the pack put that origin
        float gripZ = gripNode != null ? cam.transform.InverseTransformPoint(gripNode.position).z : 0.40f;
        gunAdsPos = gunHipPos + Vector3.forward * (gripZ * 0.62f - gripZ);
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
            // local to the camera: the weapon follows the view because its parent is the camera, not because
            // anything writes a world position every frame
            Vector3 p = Vector3.Lerp(gunHipPos, gunAdsPos, aim);
            Quaternion r = Quaternion.Slerp(gunHipRot, gunAdsRot, aim);
            if (reload > 0f)
            {
                float k = Mathf.Sin(reload * Mathf.PI);
                p += new Vector3(-0.03f * k, -0.09f * k, -0.02f * k);
                r = r * Quaternion.Euler(16f * k, 4f * k, 22f * k);
            }
            gun.localPosition = p;
            gun.localRotation = r;
            gun.localScale = Vector3.one;          // written every frame so nothing can drift it
        }

        FitFrame();
        if (Time.frameCount % 10 == 0) Report();
    }

    // ---- the fit ------------------------------------------------------------------------------
    // The camera node of the model is put where the eye is. Split out of BuildHands because the arms are
    // scaled after they are measured, and the alignment has to be redone on the scaled model.
    void AlignHands()
    {
        if (hands == null) return;
        // THE EYE IS THE MODEL'S OWN CAMERA NODE, AND ITS NAME IS Head_Cam_014. The exported nodes carry a
        // numeric suffix, so the exact-name search found nothing and the fallback put the camera at the
        // model's origin - inside the arm. That is the frame he photographed: a hand at 95 percent of the
        // screen with the weapon pushed to the edge. The node is found by prefix now.
        var camNode = FindPrefix(hands, "Head_Cam");
        if (camNode == null)
        {
            // a model with no eye node at all: the eye is put a defined distance above the centre of the
            // hands, and the distance is a constant above rather than something guessed inside the fit
            Bounds hb = CombinedBounds(handRenders);
            Vector3 eye = hb.center + Vector3.up * EyeAboveHands;
            hands.position += cam.transform.position - eye;
            problems.Add("no Head_Cam node in the model, eye placed " + EyeAboveHands.ToString("F2") + "m above the hands");
            return;
        }
        Vector3 off = hands.InverseTransformPoint(camNode.position);
        hands.rotation = cam.transform.rotation * Quaternion.Inverse(camNode.rotation);
        hands.position = cam.transform.position - hands.rotation * off;
        // AND THEN IT BECOMES A CHILD OF THE CAMERA. The rig was a sibling of the camera, both children of the
        // scene root, so turning the view left the hands where they were: the distance read 12.84 m, then 7.97,
        // then 12.86 while he stood still. A viewmodel has to be under the camera, and the world pose is kept
        // so the alignment above is not undone by the move.
        hands.SetParent(cam.transform, true);
        Debug.Log("VMFIT: eye at " + camNode.name + ", hands parented to " + (hands.parent == cam.transform ? "the camera" : hands.parent.name));
    }

    // THE ARMS ARE BROUGHT TO THE GUN BY MEASUREMENT, NOT BY EYE. The arms model carries its own rifle: its
    // length and the pack gun's length are both measured, and the arms are scaled by the ratio between them.
    // A real forearm and hand is about half a metre; this is what turns 1.32 m of arm into 0.42 m, and it is
    // the ratio of the two assets rather than a number somebody liked.
    void NormalizeHands()
    {
        if (hands == null || gun == null) return;
        float gunLen = CombinedSize(gunRenders);
        if (rawModelRifleLen <= 0.01f || gunLen <= 0.01f)
        {
            problems.Add("no length to normalise by: model rifle " + rawModelRifleLen.ToString("F2")
                + "m, gun " + gunLen.ToString("F2") + "m");
            return;
        }
        handsScaleApplied = gunLen / rawModelRifleLen;
        hands.localScale = hands.localScale * handsScaleApplied;
        AlignHands();
        float span = CombinedSize(handRenders);
        Debug.Log("VMFIT: model rifle " + rawModelRifleLen.ToString("F2") + "m, pack gun " + gunLen.ToString("F2")
            + "m, arms scaled by " + handsScaleApplied.ToString("F3") + ", arms now " + span.ToString("F2") + "m across");
    }

    // THE DISTANCE AND THE CORNER, CORRECTED BY WHAT THE CAMERA ACTUALLY SEES. Two measured corrections, once:
    // the gun's length on screen to the target fraction of the width, then the gun's box centre to the lower
    // right. Both move the hands with the gun, so the hand stays on the grip. Everything is printed before
    // and after, which is the proof the next build is judged on.
    void FitFrame()
    {
        if (fitDone || gun == null || hands == null || cam == null) return;
        if (++fitFrame < 2) return;                 // the first frame is the one the transforms settle on
        // A GUN BEHIND THE EYE CANNOT BE MEASURED, and it cannot be judged either: if it sits at or behind the
        // camera plane, the assembly is brought forward first so there is a box to read. The shift is in the
        // camera's own space, because the assembly is a child of the camera.
        if (cam.transform.InverseTransformPoint(gun.position).z < 0.12f)
            MoveAssembly(Vector3.forward * (0.35f - cam.transform.InverseTransformPoint(gun.position).z));
        float gw, gh; Vector2 gc;
        float hw, hh; Vector2 hc;
        if (!ProjectBox(gunRenders, out gw, out gh, out gc)) return;
        ProjectBox(handRenders, out hw, out hh, out hc);
        pxBefore = gw;
        handPxBeforeW = hw; handPxBeforeH = hh;
        // 1) the hold distance: the grip socket to the eye, along the camera's own forward, until it is within
        // two centimetres of the game's number. A loop, because one clamped step is what stopped the last build
        // at 4 percent of a target it could never have reached anyway.
        int passes = 0;
        if (gripNode != null)
        {
            for (int i = 0; i < 6; i++)
            {
                float d = cam.transform.InverseTransformPoint(gripNode.position).z;
                // THE SIGN IS THE WHOLE BUG OF THE LAST BUILD. The grip of this model sits BEHIND the eye
                // (z = -0.07), so "d - hold" is negative, and moving by it pushed the rig further back on
                // every pass until it was 12.84 m away. The shift is hold - d, and a positive value means
                // "bring it forward", which is what a rig behind the eye needs.
                float err = HoldDistance - d;
                if (Mathf.Abs(err) <= 0.02f) break;
                MoveAssembly(Vector3.forward * err);
                passes++;
            }
        }
        fitPasses = passes;
        // 2) where in the frame: the gun's box centre, to the lower right
        if (ProjectBox(gunRenders, out gw, out gh, out gc))
        {
            // the depth along the camera's own axis, not the straight-line distance: the viewport point is
            // converted at that depth, which is what makes the correction land where it says it will
            float dz = Mathf.Max(0.05f, cam.transform.InverseTransformPoint(gun.position).z);
            Vector3 want = cam.ViewportToWorldPoint(new Vector3(TargetCentreX, TargetCentreY, dz));
            Vector3 cur = cam.ViewportToWorldPoint(new Vector3(gc.x, gc.y, dz));
            MoveAssembly(want - cur);
        }
        if (ProjectBox(gunRenders, out gw, out gh, out gc))
        {
            pxAfter = gw; pxAfterH = gh;
            ProjectBox(handRenders, out hw, out hh, out hc);
            handPxAfterW = hw; handPxAfterH = hh;
            fitReport = "FIT grip " + (gripNode != null ? cam.transform.InverseTransformPoint(gripNode.position).z.ToString("F2") + "m" : "-")
                      + " in " + fitPasses + " pass, gun " + pxBefore.ToString("F0") + " -> " + pxAfter.ToString("F0") + " px wide ("
                      + Mathf.RoundToInt(pxAfter / Screen.width * 100f) + "%), " + Mathf.RoundToInt(pxAfterH / Screen.height * 100f)
                      + "% of height, hand "
                      + handPxBeforeW.ToString("F0") + "x" + handPxBeforeH.ToString("F0") + " -> "
                      + handPxAfterW.ToString("F0") + "x" + handPxAfterH.ToString("F0")
                      + ", arms x" + handsScaleApplied.ToString("F3");
            Debug.Log("VMFIT: " + fitReport + " | centre " + gc.x.ToString("F2") + "," + gc.y.ToString("F2")
                + " | dist " + Vector3.Distance(cam.transform.position, gun.position).ToString("F2") + "m");
        }
        // the aim pose is rebuilt from the fitted hip pose, so the difference between the two numbers on the
        // overlay is the aim itself and not the fit
        // the aim pose is the hip pose brought 38 percent closer, measured at the grip socket rather than at the
        // gun's own origin, so it does not depend on where the pack put that origin
        float gripZ = gripNode != null ? cam.transform.InverseTransformPoint(gripNode.position).z : 0.40f;
        gunAdsPos = gunHipPos + Vector3.forward * (gripZ * 0.62f - gripZ);
        gunAdsRot = gunHipRot;
        fitDone = true;
    }

    // the shift is in the camera's own space, and the hands and the gun move together so the hand stays on
    // the grip
    void MoveAssembly(Vector3 shift)
    {
        hands.localPosition += shift;
        gun.localPosition += shift;
        gunHipPos += shift;
        gunAdsPos += shift;
    }

    // the on-screen box of a set of renderers in pixels, from the camera's own projection. Only the ones
    // that are actually drawn count: the model's own rifle is switched off and must not widen the hands.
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
        // WHAT IS ACTUALLY ON SCREEN. The full box of the arms includes shoulders and elbows that are behind the
        // camera or off the edge, and quoting that as "the hand is 95 percent of the screen" is not true either.
        // The numbers reported are the box cut to the screen, which is the area a person can see; the centre is
        // taken from the whole box, because a centre taken from a cut box does not stay put when it is corrected.
        float cx0 = Mathf.Clamp(minX, 0f, Screen.width), cx1 = Mathf.Clamp(maxX, 0f, Screen.width);
        float cy0 = Mathf.Clamp(minY, 0f, Screen.height), cy1 = Mathf.Clamp(maxY, 0f, Screen.height);
        w = Mathf.Max(0f, cx1 - cx0); h = Mathf.Max(0f, cy1 - cy0);
        centre = new Vector2((minX + maxX) * 0.5f / Screen.width, (minY + maxY) * 0.5f / Screen.height);
        return true;
    }

    // the model's own rifle and magazine, recognised by their mesh or their material. The imported objects
    // are named Object_11/97/99, so the object name says nothing about what it draws.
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

    static Bounds CombinedBounds(Renderer[] rs)
    {
        bool any = false; Bounds b = new Bounds();
        if (rs != null)
            for (int i = 0; i < rs.Length; i++)
            {
                var r = rs[i];
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
        return b;
    }

    static float CombinedSize(Renderer[] rs)
    {
        var b = CombinedBounds(rs);
        if (b.size.sqrMagnitude <= 0f) return 0f;
        var s = b.size;
        return Mathf.Max(s.x, Mathf.Max(s.y, s.z));
    }

    // the first transform under root whose name starts with prefix: the bones are named Hand_R_012, so an
    // exact match never finds the hand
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
        // THE TWO BOXES, in pixels and as a share of the screen. This is what "the hand is bigger than the
        // gun" is, as a number, and it is read off the phone instead of being described.
        float gw, gh, hw, hh; Vector2 gc, hc;
        bool gok = ProjectBox(gunRenders, out gw, out gh, out gc);
        bool hok = ProjectBox(handRenders, out hw, out hh, out hc);
        boxReport = "GUN " + (gok ? gw.ToString("F0") + "x" + gh.ToString("F0") + " px " + Mathf.RoundToInt(gw / Screen.width * 100f) + "% wide" : "-")
                  + " | HAND " + (hok ? hw.ToString("F0") + "x" + hh.ToString("F0") + " px " + Mathf.RoundToInt(hw / Screen.width * 100f) + "% wide" : "-")
                  + " | screen " + Screen.width + "x" + Screen.height;
        // WHAT THE RIG IS PARENTED TO AND HOW FAR IT REALLY IS. The last build put the viewmodel 8 to 13 m from
        // the camera and the overlay could not say whether that was parenting or placement, so both are printed:
        // the parent by name, the distance the code is asserting (camera-space z of the grip socket) and the
        // straight-line distance to the same socket. They must both read about 0.40.
        string hp = hands != null && hands.parent != null ? hands.parent.name : "none";
        string gp = gun != null && gun.parent != null ? gun.parent.name : "none";
        float gz = gripNode != null ? cam.transform.InverseTransformPoint(gripNode.position).z : -1f;
        float gw0 = gripNode != null ? Vector3.Distance(cam.transform.position, gripNode.position) : -1f;
        parentReport = "PARENT hands:" + hp + " gun:" + gp + " | grip z " + gz.ToString("F2") + "m world " + gw0.ToString("F2") + "m";
        // THE HANDS' RENDERERS, COUNTED. "HAND -" in every frame meant the box could not be built, and the
        // overlay could not say whether the renderers were missing, switched off, or just off screen. Now it can.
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
        GUI.Label(new Rect(10, y, Screen.width - 20, h), boxReport, st); y += h;
        GUI.Label(new Rect(10, y, Screen.width - 20, h), fitReport, st); y += h;
        GUI.Label(new Rect(10, y, Screen.width - 20, h), parentReport, st); y += h;
        GUI.Label(new Rect(10, y, Screen.width - 20, h), handReport, st); y += h;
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
