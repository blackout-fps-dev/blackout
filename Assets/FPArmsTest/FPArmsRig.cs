using System.Collections.Generic;
using System.Text;
using UnityEngine;

// THE MIXAMO VIEWMODEL, ALONE.
//
// The hand-built rig is gone from this scene on purpose. Nothing here poses an arm: the arms are the
// game's own soldier, the animation is a Mixamo clip played by an Animator, and the weapon is a child of
// the right hand bone. If the hand moves, the weapon moves, because it is inside the hand.
//
// Four things this file does, and nothing else:
//   1. instantiate Models/Soldier/swat_guy_clean, which carries a valid human avatar (Models.cs checks the
//      same three things before it uses it),
//   2. drive it with a controller whose only layer is masked to the arms,
//   3. put the weapon under the right hand bone and line its grip socket up with that bone,
//   4. print the numbers that say whether any of that worked.
//
// THE NEAR PLANE IS THE ARM-ONLY TRICK. The soldier is one skinned mesh: an avatar mask decides which
// BONES the clip drives, it cannot decide which part of the mesh is drawn. What keeps the chest and legs
// out of the frame is the camera's near plane: the camera sits at the head, the torso is behind it, and at
// 0.30 m only the forearms and hands reach into view. That is why NearClip is a number on this component
// and not 0.01.
public class FPArmsRig : MonoBehaviour
{
    public float HipFov = 65f, AdsFov = 46f;
    // A VIEWMODEL'S NEAR PLANE IS SMALL. 0.40 m was set when the frame was a full body that had to be cut away;
    // with arms only there is nothing to cut, and a near plane that close just deletes the forearm and leaves a
    // hand floating with no arm behind it. 0.12 m keeps the forearm in the picture and still drops anything the
    // arm mesh does not contain.
    public float NearClip = 0.12f;
    public float HumanReach = 0.55f;   // shoulder to knuckle on an adult arm
    public float BodyHeight = 1.80f;   // the soldier is normalised to this, measured from its own renderers
    // where in the hand the grip sits. 0 is the wrist bone, 1 is the knuckles of the middle finger: a rifle
    // grip is in the palm, nearer the knuckles than the wrist. The two points are both read off the rig, so
    // this is the one number in the file and it says what it means.
    public float PalmBlend = 0.65f;
    // WHERE THE HAND HAS TO BE, IN THE PHONE'S FRAME. Two earlier versions of this line were wrong in the
    // same way: they named a distance in metres of camera space, so the hand sat at a fixed offset from the
    // eye and the shape of the frame was ignored. In the 4:3 window the check runs in, 0.16 m to the right
    // is comfortably inside the picture; on the 1080x2400 phone that ships, the frame is 0.29 m wide half a
    // metre out, and the same 0.16 m puts the hand, and the weapon in it, past the right edge. The player saw
    // a sliver of front sight at the edge and called the sleeve enormous, and those are the same fact: the
    // pose was tuned against a frame nobody plays in.
    //
    // So the hand is placed by where it sits in the picture - 0.62 across, 0.30 up - at a depth in metres,
    // and the metres come from the camera's own projection and the phone's aspect. Same composition in any
    // window, and the number that gets checked is the one the player's frame is made of.
    public float HandForward = 0.60f;
    public float HandAtX = 0.62f, HandAtY = 0.30f;   // 0..1, y measured up from the bottom
    public float TargetAspect = 1080f / 2400f;       // the frame the player actually gets
    // WHERE THE HAND GOES WHEN AIMING. The sights come to the middle of the picture, so the hand does too. This
    // was missing and it is why the aiming frame had no weapon in it: the fov narrowed, which magnifies the
    // picture around its centre, and a weapon sitting low and right simply left the frame.
    // THE AIMING HAND SITS LOW AND RIGHT, NOT IN THE MIDDLE. With the hand on the centre line the forearm points
    // almost straight away from the lens, so the player sees it end-on: a fat tube down the middle of the frame
    // with a small rifle at the end of it. Measured on the aiming frame, the weapon was 10.6% of the width and the
    // sleeves filled half the picture. From lower right the forearm comes in diagonally and the weapon is what
    // sits in the middle - the bore is put on the crosshair afterwards, by AimSight, wherever the hand is.
    public float AdsForward = 0.24f, AdsAtX = 0.56f, AdsAtY = 0.30f;
    // THE VIEWMODEL CAMERA WIDENS WHEN AIMING, IT DOES NOT NARROW.
    // Narrowing it magnified the arm by 1.41x on top of moving it, and the aiming frame was two sleeves with a
    // small rifle between them. Widening shrinks everything in the frame by 1/tan(fov/2) without touching the
    // arm or the weapon's proportions, and the hand target comes nearer to keep the rifle the same size in the
    // picture. 66.5 -> 88 degrees is 0.655/0.966 = 0.68, so the arm reads a third smaller at the same distance.
    // 88 WAS TOO FAR. At 88 the weapon measured 5.5% of the frame width and 0.0% of the pixels in the aiming
    // shot: widening shrinks everything in the picture, and it shrank the rifle out of sight behind the hand.
    // 74 keeps the arm from filling the frame (tan(88/2)/tan(74/2) = 1.28, so the rifle reads 28% bigger than
    // it did at 88) without going back to the 66.5 that made the arm a wall.
    public float VmFovAds = 74f;
    // THE ARM IS POSED IN CODE, NOT BY A CLIP.
    //
    // Everything tonight went through a Mixamo clip, an avatar and an AnimatorController, and every one of those
    // links failed in a different place - the clip would not import, the controller would not be written, the
    // check session and the phone were not even running the same asset. A viewmodel does not need any of it for a
    // still weapon hold: two bone lengths, a hand target and a pole direction solve the shoulder and the elbow
    // exactly, and the same arithmetic runs in the check session and on the phone because it reads nothing but
    // the bones. What is lost is animation - no breathing, no recoil, no reload - until a clip works.
    //
    // Set this false to go back to the clip path; the controller is still built either way.
    public bool PoseInCode = true;

    // THE VIEWMODEL HAS ITS OWN CAMERA. A world camera and a weapon cannot share one projection: the world needs
    // a wide field of view and a near plane far enough out to keep walls from clipping, and the weapon needs a
    // narrow one with its near plane almost at the lens. Rendering the arms through the world camera is what made
    // a 0.88 m rifle at 0.40 m read as a slab across the screen. So a second camera hangs off the first: its own
    // fov, its own near plane, depth-only clear, and a culling mask of the viewmodel layer and nothing else.
    // THE FOV IS THE LEVER ON COVERAGE, NOT THE DISTANCE. Coverage goes as 1/(tan(fov/2) * distance), and the
    // distance is clamped to the arm's reach (about 0.6 m) - the weapon cannot be pushed further from the eye
    // than the hand can hold it. At fov 50 the rifle covered 49.6% of the frame width; the same weapon at 66.5
    // degrees covers about 35%, with the arm where the clip puts it. If 66.5 warps the rifle at the edges the
    // answer is to narrow this and accept a little more coverage, not to go back to 50.
    // BACK TO 0.01: 0.18 was tried to clip the arm mesh's open cut end and bought nothing, because the arms
    // sit at 0.33 m in the aimed pose and their cut boundary is around 0.25 m away - a near plane can only
    // clip what is nearer than itself, and raising it further starts eating the arm.
    public float VmFov = 66.5f, VmNear = 0.01f, VmFar = 10f;
    public float WeaponFrameFraction = 0.35f;
    public float LastCoverage = -1f;   // the frame-width share the gate measured on the last run, if it was known
    public float CoverageDistanceScale = 1.42f;   // measured: 49.6% of the frame width at the old distance, wanted 35%
    public const int VMLayer = 30;

    // A READY-MADE VIEWMODEL, DROPPED IN AS AUTHORED. Arms and weapon in one asset, parented to the viewmodel
    // camera with its own transform untouched: no re-posing, no re-scaling, no material work. Our own rig stays
    // in the file behind this flag so nothing is lost. If the asset arrives at a sane real-world scale it will
    // simply look right, and that is also what tells us what was wrong with ours.
    // THE KIT IS OFF, NOT DELETED. It was the last experiment and it drew nothing in the frame (its FBX arrives
    // 100x too big, 10.2 m across, and it ships no clips), so the branch now builds the civilian hero instead.
    // Flip this to true to go back to it.
    public bool UseKit = false;

    // THE HERO IS A SOLDIER. Mohammed chose the tactical soldier for the hero of a Cairo-set action game, so
    // that is what the branch builds: CC0, 1.80 m, 24 bones with Mixamo bone names, imported humanoid, wearing
    // modern tactical gear. The civilian (a middle-aged man in a t-shirt) stays behind this flag with Karim
    // behind it - one line to swap, nothing deleted, because he may change his mind.
    public bool UseCivilian = false;
    public bool UseKarim = false;
    public bool UseCharacterBody = false;
    // how far the palm sits behind and below the grip point, along the weapon's own axes (metres)
    public float PalmBehindGrip = 0.045f;
    public float PalmBelowGrip = 0.012f;   // the whole character as the viewmodel: not viable while the camera sits in his chest
    GameObject kit;

    Camera cam, vmCam;
    public Camera ViewCamera { get { return vmCam != null ? vmCam : cam; } }
    GameObject soldier;
    Animator anim;
    Transform weapon, gunGrip, gunMuzzle, rightHand, head;
    Renderer[] soldierRenders;
    Renderer[] gunRenders;

    float aim, handToGrip = -1f, wristToGrip = -1f, modelHeight = -1f, modelScale = 1f;
    Vector3 basePos;
    Vector3 handToEye = new Vector3(0f, 0f, -1f);
    string gripSource = "-";
    bool aimed, reloading, ready;
    bool characterArms;   // the mesh is the player character's own arms, not the stock template
    float reloadT;
    Vector2 look, lastPos;
    string stateReport = "-", sizeReport = "-", rigReport = "-", animReport = "-", handReport = "-";
    readonly List<string> problems = new List<string>();

    // THE TEST SCENE'S OWN FURNITURE, OFF WHEN THIS RIG IS THE GAME'S VIEWMODEL. The little street of
    // primitives and the two lights exist so a still can be read against known sizes; in the game the map
    // is behind it and the game lights it.
    public bool TestScene = true;

    // the camera the viewmodel is drawn with, and the root the measurements are taken on
    public Camera ViewmodelCamera { get { return vmCam; } }
    public Transform Root { get { return soldier != null ? soldier.transform : transform; } }

    void Start() { BuildNow(); }

    // THE SAME BUILD, CALLABLE. Start does not run outside play mode, and the lab that renders the frames
    // is an editor script, so the build has to be a method the lab can call itself.
    public void BuildNow()
    {
        Application.targetFrameRate = 60;
        cam = GetComponentInChildren<Camera>(true);
        if (cam == null) { problems.Add("no camera in the scene"); return; }
        cam.nearClipPlane = NearClip;
        cam.fieldOfView = HipFov;

        var vmGo = new GameObject("VM Cam");
        vmGo.transform.SetParent(cam.transform, false);
        vmCam = vmGo.AddComponent<Camera>();
        vmCam.clearFlags = CameraClearFlags.Depth;
        vmCam.cullingMask = 1 << VMLayer;
        vmCam.fieldOfView = VmFov;
        vmCam.nearClipPlane = VmNear;
        vmCam.farClipPlane = VmFar;
        vmCam.depth = cam.depth + 1;
        vmCam.allowHDR = false;
        vmCam.allowMSAA = false;
        cam.cullingMask &= ~(1 << VMLayer);
        Debug.Log("FPARMS: viewmodel camera fov " + VmFov.ToString("F0") + ", near " + VmNear.ToString("F2")
                + " m, layer " + VMLayer + "; the world camera no longer draws that layer");

        if (!TestScene) { BuildArmsAndWeapon(); return; }

        var key = new GameObject("Key").AddComponent<Light>();
        key.type = LightType.Directional; key.intensity = 1.1f; key.color = new Color(1f, 0.96f, 0.90f);
        key.transform.rotation = Quaternion.Euler(35f, -140f, 0f);
        var fill = new GameObject("Fill").AddComponent<Light>();
        fill.type = LightType.Directional; fill.intensity = 0.4f; fill.color = new Color(0.6f, 0.72f, 0.9f);
        fill.transform.rotation = Quaternion.Euler(-10f, 40f, 0f);

        BuildMap();
        BuildArmsAndWeapon();
    }

    void BuildArmsAndWeapon()
    {
        if (UseKit) { BuildKit(); Report(); return; }

        BuildArms();
        if (ready) BuildWeapon();
        if (soldier != null && ViewmodelScale > 0.01f)
        {
            // already applied inside BuildArms, before the shoulder anchor and the arm pose; this only says so
            Debug.Log("FPARMS: viewmodel scaled to " + ViewmodelScale.ToString("F2") + " of true size (applied before the pose), scale now "
                      + soldier.transform.localScale.ToString("F3") + ", offset "
                      + ViewmodelOffset.ToString("F2") + " in camera space, yaw " + ViewmodelYaw.ToString("F0") + " deg");
        }
        BuildSway();   // LAST: the sway moves the viewmodel root, and the root and the weapon exist only now
        Report();
    }

    void BuildKit()
    {
        var prefab = Resources.Load<GameObject>("VMKit/arms_rifle");
        if (prefab == null) { problems.Add("VMKit/arms_rifle is not in Resources"); return; }
        kit = Instantiate(prefab, vmCam != null ? vmCam.transform : cam.transform, false);
        kit.name = "VM_Kit";
        kit.transform.localPosition = Vector3.zero;
        kit.transform.localRotation = Quaternion.identity;
        kit.transform.localScale = Vector3.one;          // as authored, on purpose
        SetLayer(kit, VMLayer);
        ready = true;

        var rs = kit.GetComponentsInChildren<Renderer>(true);
        bool any = false; Bounds b = new Bounds();
        foreach (var r in rs)
        {
            if (r == null) continue;
            if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
        }
        float d = cam != null ? Vector3.Distance(cam.transform.position, b.center) : -1f;
        Debug.Log("FPARMS: kit loaded as authored - " + rs.Length + " renderers" + (any
                ? ", bounds " + b.size.ToString("F3") + " m, centre " + b.center.ToString("F2") + ", " + d.ToString("F2") + " m from the eye"
                : ", no renderers"));
    }

    // A SMALL STREET, WITH SIZES A PERSON CAN CHECK.
    //
    // A weapon measured against empty sky has no reference: a rifle and a hand cannot be judged big or small
    // when there is nothing else in the frame. Everything here is a primitive with a real dimension - the eye is
    // 1.6 m above the ground, the car is 4.4 m long and 1.5 m tall, the doorway is 2.05 m, the crates are 0.6 m
    // - so a frame can be read against them instead of guessed at. Nothing here comes from the game's maps.
    void BuildMap()
    {
        var root = new GameObject("Map");
        root.transform.SetParent(transform, false);

        Box(root.transform, "Ground", new Vector3(0f, -1.60f, 8f), new Vector3(40f, 0.20f, 40f), new Color(0.24f, 0.23f, 0.22f));
        Box(root.transform, "Road", new Vector3(0f, -1.49f, 8f), new Vector3(7f, 0.02f, 40f), new Color(0.16f, 0.16f, 0.17f));
        // two building faces 5 m apart, 6 m tall, and an end wall so the street closes
        Box(root.transform, "WallL", new Vector3(-5.0f, 1.40f, 8f), new Vector3(0.40f, 6f, 26f), new Color(0.55f, 0.50f, 0.44f));
        Box(root.transform, "WallR", new Vector3(5.0f, 1.40f, 8f), new Vector3(0.40f, 6f, 26f), new Color(0.50f, 0.47f, 0.42f));
        Box(root.transform, "WallEnd", new Vector3(0f, 1.40f, 20f), new Vector3(10.4f, 6f, 0.40f), new Color(0.48f, 0.45f, 0.40f));
        // a doorway in the left wall: 0.95 m wide, 2.05 m tall, its base on the ground
        Box(root.transform, "Doorway", new Vector3(-4.78f, -0.575f, 5f), new Vector3(0.06f, 2.05f, 0.95f), new Color(0.10f, 0.09f, 0.08f));
        // a car: 4.4 m long, 1.8 m wide, 1.5 m tall
        Box(root.transform, "CarBody", new Vector3(2.0f, -0.85f, 8.5f), new Vector3(1.8f, 0.90f, 4.40f), new Color(0.30f, 0.33f, 0.40f));
        Box(root.transform, "CarCabin", new Vector3(2.0f, -0.10f, 8.9f), new Vector3(1.6f, 0.60f, 2.20f), new Color(0.20f, 0.22f, 0.27f));
        // crates: 0.6 m cubes, one stacked
        Box(root.transform, "Crate1", new Vector3(-2.6f, -1.30f, 3.4f), Vector3.one * 0.60f, new Color(0.45f, 0.36f, 0.24f));
        Box(root.transform, "Crate2", new Vector3(-1.95f, -1.30f, 3.7f), Vector3.one * 0.60f, new Color(0.42f, 0.34f, 0.23f));
        Box(root.transform, "Crate3", new Vector3(-2.6f, -0.70f, 3.4f), Vector3.one * 0.60f, new Color(0.40f, 0.32f, 0.22f));
        // MARKED DISTANCES. A stripe across the road at 10, 25 and 50 m from the eye, and a torso-sized plate
        // on a post at each: 0.50 m wide, 0.70 m tall, its centre 1.20 m above the ground. That is something to
        // judge both the distance and the size of what is in his hands against.
        float[] marks = { 10f, 25f, 50f };
        for (int i = 0; i < marks.Length; i++)
        {
            float z = marks[i];
            Box(root.transform, "Mark" + marks[i], new Vector3(0f, -1.485f, z), new Vector3(7f, 0.02f, 0.20f), new Color(0.85f, 0.80f, 0.35f));
            Box(root.transform, "Post" + marks[i], new Vector3(0f, -1.00f, z), new Vector3(0.08f, 1.20f, 0.08f), new Color(0.30f, 0.30f, 0.32f));
            Box(root.transform, "Target" + marks[i], new Vector3(0f, -0.40f, z), new Vector3(0.50f, 0.70f, 0.05f), new Color(0.75f, 0.25f, 0.22f));
        }
        // THE MOVING TARGET: 1.80 m tall, 0.50 m wide, walking across the street at 12 m, with a barrier to duck
        // behind. Not the game's enemy - see FPArmsDummy - but something a distance and a weapon can be read
        // against.
        var dummyRoot = new GameObject("Dummy");
        dummyRoot.transform.SetParent(root.transform, false);
        dummyRoot.transform.localPosition = new Vector3(0f, -1.60f, 12f);

        var cap = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        cap.name = "DummyBody";
        var capCol = cap.GetComponent<Collider>();
        if (capCol != null) { if (Application.isPlaying) Destroy(capCol); else DestroyImmediate(capCol); }
        cap.transform.SetParent(dummyRoot.transform, false);
        cap.transform.localPosition = new Vector3(0f, 0.90f, 0f);
        cap.transform.localScale = new Vector3(0.50f, 0.90f, 0.50f);   // the capsule is 2 m at scale 1: 1.80 m tall
        var capR = cap.GetComponent<Renderer>();
        if (capR != null) { var cm = new Material(Shader.Find("Standard")); if (cm != null && cm.shader != null) { cm.color = new Color(0.32f, 0.34f, 0.30f); capR.sharedMaterial = cm; } }

        Box(dummyRoot.transform, "DummyRifle", new Vector3(0.22f, 1.28f, 0.22f), new Vector3(0.06f, 0.08f, 0.60f), new Color(0.10f, 0.10f, 0.10f));
        var flashGo = Box(dummyRoot.transform, "DummyFlash", new Vector3(0.22f, 1.28f, 0.52f), Vector3.one * 0.14f, new Color(1f, 0.85f, 0.35f));

        var dummy = dummyRoot.AddComponent<FPArmsDummy>();
        dummy.Build(cap.transform, flashGo.transform);
        Box(root.transform, "Barrier", new Vector3(0.95f, -1.10f, 12.45f), new Vector3(1.70f, 1.00f, 0.35f), new Color(0.55f, 0.52f, 0.45f));
        Debug.Log("FPARMS: dummy 1.80 m tall, 0.50 m wide at the 12 m line, barrier in front of it");

        // a kerb, 0.15 m high, to read the ground line against
        Box(root.transform, "KerbL", new Vector3(-3.6f, -1.45f, 8f), new Vector3(0.20f, 0.15f, 26f), new Color(0.60f, 0.60f, 0.58f));
        Box(root.transform, "KerbR", new Vector3(3.6f, -1.45f, 8f), new Vector3(0.20f, 0.15f, 26f), new Color(0.60f, 0.60f, 0.58f));
        Debug.Log("FPARMS: map built, eye 1.60 m above the ground, car 4.40 m, doorway 2.05 m, crates 0.60 m");
    }

    // a box, not a quad: a quad whose normal faces away draws nothing, which is how the first wall went missing
    GameObject Box(Transform parent, string name, Vector3 pos, Vector3 size, Color colour)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        var col = go.GetComponent<Collider>();
        // DestroyImmediate in the editor: both checks run the rig from edit mode, where Destroy() is refused
        if (col != null) { if (Application.isPlaying) Destroy(col); else DestroyImmediate(col); }
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = size;
        var r = go.GetComponent<Renderer>();
        if (r != null)
        {
            var m = new Material(Shader.Find("Standard"));
            if (m != null && m.shader != null) { m.color = colour; r.sharedMaterial = m; }
        }
        return go;
    }

    // 1 and 2: the arms, their animator, and the arms-only controller
    //
    // AN ARMS MESH, NOT A SOLDIER. A whole skinned soldier cannot be a first-person view. Measured in the run
    // that exposed it: 80.1% of the soldier's vertices were inside the near plane and the nearest was 0.000 m
    // from the eye, because the camera sits inside its chest - and a near plane can only cut a hole in a body
    // that surrounds the lens, it cannot remove the body. The game already ships an arms-only rig, so the
    // check now runs on the same kind of asset the game uses. The soldier is kept as a last resort so a
    // missing arms asset is a visible failure rather than a silent one.
    public bool ArmsOnly;
    void BuildArms()
    {
        GameObject prefab = null;
        string source = "Models/ArmsTpl/Arms";
        if (UseKarim)
        {
            prefab = Resources.Load<GameObject>("Models/Karim/josh_final");
            source = "Models/Karim/josh_final";
        }
        else if (UseCivilian)
        {
            prefab = Resources.Load<GameObject>("Models/Civilian/Civilian_LOD0");
            source = "Models/Civilian/Civilian_LOD0";
        }
        else if (UseCharacterBody)
        {
            prefab = Resources.Load<GameObject>("Models/Tactical/Soldier_Tactical_LOD0");
            source = "Models/Tactical/Soldier_Tactical_LOD0";
        }
        // A WHOLE CHARACTER CANNOT BE A FIRST-PERSON VIEW, SO THE ARMS ARE THE VIEWMODEL. A camera parented
        // to a head inside a chest has the chest around it - measured, 56.3% of the body inside the near plane
        // - and a near plane can only cut a hole in what surrounds the lens, it cannot remove it. Moving the
        // body back to escape it would break every pose the clips were authored for. So the frame is built
        // from the arms rig the game already ships, and the character body is the next job: the same importer
        // that splits his mesh by dominant bone weight will give his own arms AND measure the forearm properly.
        // HIS OWN ARMS FIRST. The split mesh is the character's own forearms and hands, cut by bone weight;
        // the stock arms rig is the fallback if the split produced nothing.
        if (prefab == null)
        {
            // IN THE EDITOR, ASK THE ASSET DATABASE FIRST. The cut arms are written by ArmMeshSplit in the same
            // session that then asks for them, and Resources.Load is not obliged to see an asset created a
            // moment ago - the same trap the controller below already works around. Without this the rig fell
            // back to the stock template in the editor while the asset was sitting on disk, which is how a bare
            // arm with a torn elbow ended up in a frame that was supposed to show the character's sleeve.
#if UNITY_EDITOR
            prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/FPArms/GasMaskArms.prefab");
#endif
            if (prefab == null) prefab = Resources.Load<GameObject>("FPArms/GasMaskArms");
            if (prefab != null) { source = "FPArms/GasMaskArms (cut from the gas-mask character)"; characterArms = true; }
            // SAY IT OUT LOUD WHEN THE FALLBACK HAPPENS. The stock arms are a different person: bare skin where
            // the character has an olive sleeve. A silent fallback put that picture in front of Mohammed once.
            else problems.Add("the cut arms mesh FPArms/GasMaskArms is missing, so the STOCK arms are in the frame - these are not the character's arms");
        }
        // THE CUT ARMS ARE ARMS. This flag means "a whole body, not an arms mesh", and it was true for the
        // character's own cut arms too - so the rig demanded a Head bone from an arms-only mesh, returned early,
        // and the weapon was never built: the frame had no FP_Weapon in it at all.
        bool civilian = prefab != null && !characterArms;
        if (prefab == null) prefab = Resources.Load<GameObject>("Models/ArmsTpl/Arms");
        if (prefab == null) { prefab = Resources.Load<GameObject>("Models/Arms/arms_rig"); source = "Models/Arms/arms_rig"; }
        // A whole body is not an arms-only mesh. Arms-only skips the head-to-eye placement, the height
        // normalisation and the near-field gate, which are exactly the checks a full character needs.
        ArmsOnly = prefab != null && !civilian;
        if (prefab == null)
        {
            prefab = Resources.Load<GameObject>("Models/Soldier/swat_guy_clean");
            source = "Models/Soldier/swat_guy_clean";
            problems.Add("no arms mesh in Resources: the whole soldier is being used as the viewmodel and the frame will be a wall of it");
        }
        if (prefab == null) { problems.Add("no viewmodel mesh in Resources at all"); return; }
        soldier = Instantiate(prefab);
        soldier.name = "FP_Soldier";
        SetLayer(soldier, VMLayer);
        soldier.transform.SetParent(cam.transform, false);
        soldier.transform.localPosition = Vector3.zero;
        soldier.transform.localRotation = Quaternion.identity;
        Debug.Log("FPARMS: viewmodel mesh " + source + ", arms only " + ArmsOnly);

        anim = soldier.GetComponentInChildren<Animator>();
        if (anim == null) { problems.Add("the viewmodel mesh has no Animator"); return; }
        bool human = anim.avatar != null && anim.avatar.isValid && anim.avatar.isHuman;
        if (!human && !ArmsOnly)
        {
            problems.Add("the soldier's avatar is not a valid human avatar, so no humanoid clip can drive it");
            return;
        }

        // In a player this is Resources.Load, which is the only way a player has. In the editor it is the
        // asset database, because Resources.Load does not reliably see an asset created in the same
        // session: the smoke run reported the controller missing while it was on disk and just written,
        // and a static handover did not survive either. The asset database always sees the file.
#if UNITY_EDITOR
        var ctrl = UnityEditor.AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Resources/FPArms/FPArms.controller");
        if (ctrl == null) ctrl = Resources.Load<RuntimeAnimatorController>("FPArms/FPArms");
#else
        var ctrl = Resources.Load<RuntimeAnimatorController>("FPArms/FPArms");
#endif
        // A MISSING CONTROLLER IS NOT A REASON TO SHOW NOTHING. It means the arms will not animate, which is a
        // real defect and stays in the problem list, but the weapon still has to be placed and measured: the
        // frame is empty either way if the rig gives up here, and an empty frame tells nobody which part is
        // missing. So the rig carries on without a controller and says so.
        if (ctrl == null) problems.Add("Resources/FPArms/FPArms.controller is missing, the arms will not animate");
        if (ctrl != null && !PoseInCode) anim.runtimeAnimatorController = ctrl;
        anim.applyRootMotion = false;
        anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        // THE BONES ARE FOUND BY NAME WHEN THE RIG IS NOT HUMANOID. The arms asset in this project is imported
        // generic, so GetBoneTransform returns nothing and a name lookup is the only thing that works. The
        // names are normalised (dots, underscores and case ignored) because UpperArm.R and UpArm_R are the
        // same bone written by two different exporters.
        rightHand = HandBone(anim, "R");
        head = Bone(anim, HumanBodyBones.Head, "Head");
        if (rightHand == null) { problems.Add("no right hand bone on the viewmodel mesh (looked for Hand.R, RightHand, Hand_R)"); return; }
        if (head == null && !ArmsOnly) { problems.Add("the avatar resolved no Head bone"); return; }

        // the soldier is normalised to a human height, measured from its own renderers. Mixamo files arrive
        // at whatever unit their author used, and an arm that is 100x too big is the same picture as an arm
        // that is missing.
        soldierRenders = soldier.GetComponentsInChildren<Renderer>(true);
        float tall = 0f;
        foreach (var r in soldierRenders) if (r != null) tall = Mathf.Max(tall, r.bounds.size.y);
        modelHeight = tall;
        modelScale = soldier.transform.localScale.x;
        if (!ArmsOnly)
        {
            if (tall > 0.05f)
            {
                modelScale = BodyHeight / tall;
                soldier.transform.localScale = Vector3.one * modelScale;
            }
            else problems.Add("the soldier measured " + tall.ToString("F2") + " m tall, too small to normalise");

            // the head goes to the eye first, the same way the old rig placed its Head_Cam: measured, not typed
            if (head != null)
            {
                Vector3 headLocal = soldier.transform.InverseTransformPoint(head.position);
                soldier.transform.localPosition = -(Vector3.Scale(headLocal, soldier.transform.localScale));
            }
        }


        // the legs and the head are collapsed rather than hidden: one skinned mesh cannot be cut, and a
        // shin drawn at the bottom of the frame reads as a second person in the shot
        if (!ArmsOnly)
        {
            foreach (var b in new[] { HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot, HumanBodyBones.Head })
            {
                var t = Bone(anim, b, b.ToString());
                if (t != null) t.localScale = Vector3.one * 0.001f;
            }
        }

        // THE POSE HAS TO BE APPLIED BEFORE THE HAND CAN BE PLACED. anim.Play alone only queues the state;
        // anim.Update(0) applies the first frame of the clip so rightHand.position is the posed hand and not
        // the rest pose the model was imported in.
        // with no controller there is nothing to play, and Animator.Play on an empty animator only logs
        if (anim.runtimeAnimatorController != null) { anim.Play("idle", 0, 0f); anim.Update(0f); }
        // THE "GLOVE" IS A TEXTURE, NOT A MESH. The arms asset is one skinned mesh imported with a material
        // description, so it draws with whatever texture it is given, and the one it came with reads as an
        // oversized white glove. There is no glove geometry to delete; the material's texture is the thing to
        // change, and the bare-hand sheet ships beside the gloved one in Models/Arms.
        // THE CHARACTER'S OWN ARMS KEEP THE CLOTH MATERIAL THE SPLIT GAVE THEM. This block used to run for every
        // arms mesh, so the bare-hand skin sheet was stamped onto the character's sleeves as well - which is why
        // the frame showed skin no matter which character was loaded.
        if (ArmsOnly && characterArms)
        {
            int n = 0; string col = "?";
            foreach (var r in soldier.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                var m = r.sharedMaterial;
                if (m != null && m.HasProperty("_Color")) { col = m.color.ToString("F2"); n++; }
            }
            Debug.Log("FPARMS: character arms keep the cloth material on " + n + " renderer(s), colour " + col + " (no skin sheet)");
        }
        else if (ArmsOnly)
        {
            // THE UNIFORM SHEET, NOT THE BARE-HAND ONE. The bare-hand skin was stamped on so a glove would not
            // read as oversized; what it produces is bare skin on a mesh cut for a sleeve, with the cut sheets
            // at the elbows showing. The gloved sheet ships for this same mesh and reads as one material with
            // the weapon in front of it.
            var tex = Resources.Load<Texture2D>("Models/Arms/arms_gloves_01");
            if (tex == null) tex = Resources.Load<Texture2D>("Models/Arms/arms_01");
            if (tex != null)
            {
                int n = 0;
                foreach (var r in soldier.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null) continue;
                    var m = r.material;                       // an instance, so the asset is not edited
                    if (m != null && m.HasProperty("_MainTex")) { m.mainTexture = tex; n++; }
                }
                Debug.Log("FPARMS: arms textured with " + tex.name + " on " + n + " renderer(s)");
            }
            else problems.Add("Models/Arms/arms_gloves_01 is not in Resources, the arms keep the sheet they came with");
        }

        // THE VIEWMODEL IS SIZED TO A HUMAN ARM. The arms asset reaches 0.444 m from shoulder to knuckle where a
        // person reaches about 0.55, so at the asset's own size the hand cannot get far enough from the eye and
        // the weapon ends up against the lens: measured, the receiver filled the whole frame height at 0.40 m.
        // Scaling the arms to a human reach pushes the hand out and takes the weapon with it.
        // THE ARMS ARE SIZED BY THE THICKNESS OF THE FOREARM, NOT BY THEIR REACH.
        //
        // A reach can be short or long without the mesh looking wrong, but a forearm has a thickness a person can
        // see: 0.08 to 0.10 m across. The frame that showed a forearm covering half the screen is what says the
        // asset is oversized, and the glove being bigger than the receiver is the same fact seen from the other
        // side - one error, not two. So the mesh is measured around the forearm's midpoint and scaled once,
        // uniformly, until that thickness is 0.09 m; the palm is measured the same way and printed beside it.
        if (ArmsOnly)
        {
            var lo = Bone(anim, HumanBodyBones.RightLowerArm, "LowerArm.R");
            var hd = HandBone(anim, "R");
            float fore = LimbDiameter(lo, hd, 0.35f, 0.65f);
            float palm = LimbDiameter(hd, hd, 0f, 0f);
            float reach0 = ArmReach();
            float k = 1f;
            if (fore > 0.005f)
            {
                k = Mathf.Clamp(0.09f / fore, 0.2f, 5f);
                soldier.transform.localScale = Vector3.one * k;
                modelScale = k;
            }
            Debug.Log("FPARMS: arms measured forearm " + (fore < 0f ? "?" : fore.ToString("F3") + " m") + ", palm "
                    + (palm < 0f ? "?" : palm.ToString("F3") + " m") + ", scaled by " + k.ToString("F3")
                    + " -> forearm " + (fore < 0f ? "?" : (fore * k).ToString("F3") + " m") + ", palm "
                    + (palm < 0f ? "?" : (palm * k).ToString("F3") + " m") + ", reach " + (reach0 * k).ToString("F3") + " m (palm is an upper bound: measured in a 0.12 m blob around the hand bone)");
        }

        // SCALE, THEN ANCHOR, THEN POSE - IN THAT ORDER, AND IN ONE PLACE.
        // Every scale has been decided by now (the height normalisation, the forearm normalisation). Applying
        // ViewmodelScale in Start, after all of this, shrank the hierarchy around a root that did not move and
        // dropped the shoulder 1 m below the eye with the frame empty; applying it before the forearm
        // normalisation was overwritten by it. So it is applied here, once, and the shoulder is anchored after it.
        // THE CHARACTER'S OWN ARM IS ALREADY THE RIGHT SIZE. 0.36 was tuned for the stock arms template, which is
        // authored around the origin and has to be shrunk to read as a viewmodel. This arm is a human arm: shrunk
        // to 0.36 its reach is 0.14 m, so the hand could not get further than 14 cm from the eye and a 0.32 m
        // rifle at that distance is a wall. At 1.0 the hand sits 0.36 m out and the rifle reads 28% of the frame.
        // THE SCALE IS THE ONE THE TEST BUILD USED, ON EVERY ARM. 0.36 was tuned for the stock arms template
        // and the character's own arm is a human arm, so this used to force 1.0 for it - which put the weapon
        // at its true 0.88 m and the forearm across the lower third of the frame. He was told to reproduce the
        // test app, and the test app was 0.36: the weapon and the arms small together, reading as one unit.
        // So the field wins, and the log says which value it took and what the arm's reach is at it, because
        // at 0.36 a human forearm reaches 0.36 of 0.6 m and the hand cannot sit further from the eye than that.
        float reach = ForearmReach();
        Debug.Log("FPARMS: scale " + ViewmodelScale.ToString("F2") + " on " + (characterArms ? "the character's own arms" : "the stock arms")
            + ", shoulder-to-wrist " + (reach > 0f ? (reach * ViewmodelScale).ToString("F3") + " m at this scale" : "not bound yet"));
        if (ViewmodelScale > 0.01f) soldier.transform.localScale *= ViewmodelScale;
        AnchorShoulder();

        if (PoseInCode) PoseArms();
        PlaceHand();
        ready = true;
        Debug.Log("FPARMS: soldier up, scale " + modelScale.ToString("F3") + " (measured " + modelHeight.ToString("F2")
            + " m tall), right hand " + rightHand.name + ", head " + (head != null ? head.name : "none")
            + ", near " + NearClip.ToString("F2") + " m");
    }

    static void SetLayer(GameObject go, int layer)
    {
        if (go == null) return;
        go.layer = layer;
        foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
    }

    // A BONE BY HUMAN NAME, OR BY ITS OWN NAME WHEN THE RIG IS GENERIC. Humanoid first because that is the
    // precise mapping; the name list second because a generic arms rig has no human mapping at all.
    public static Transform Bone(Animator a, HumanBodyBones b, params string[] names)
    {
        if (a == null) return null;
        if (a.avatar != null && a.avatar.isValid && a.avatar.isHuman)
        {
            var t = a.GetBoneTransform(b);
            if (t != null) return t;
        }
        if (names != null && names.Length > 0)
        {
            var all = a.GetComponentsInChildren<Transform>(true);
            for (int n = 0; n < names.Length; n++)
            {
                string want = Norm(names[n]);
                for (int i = 0; i < all.Length; i++) if (Norm(all[i].name) == want) return all[i];
            }
            // last: the Mixamo spelling of the same bone
            string mix = MixamoName(b);
            if (!string.IsNullOrEmpty(mix))
            {
                string want = Norm(mix);
                for (int i = 0; i < all.Length; i++) if (Norm(all[i].name) == want) return all[i];
            }
        }
        return null;
    }

    // "mixamorig:RightHand" and "RightHand" are the same bone. The namespace prefix is dropped here, because an
    // exact name match against a caller's list can never find a prefixed bone - and the Mixamo rig prefixes
    // every bone it has.
    public static string Norm(string s)
    {
        if (s == null) return "";
        int colon = s.LastIndexOf(':');
        if (colon >= 0) s = s.Substring(colon + 1);
        return s.Replace(".", "").Replace("_", "").Replace(" ", "").Replace("|", "").ToLowerInvariant();
    }

    // THE MIXAMO SPELLING OF EACH BONE THE RIG ASKS FOR. Mixamo calls the upper arm "RightArm" and the forearm
    // "RightForeArm"; the callers here ask for "UpperArm.R" and "LowerArm.R" because the stock arms template is
    // spelled that way. One table, tried last, so both rigs resolve without every call site listing both.
    public static string MixamoName(HumanBodyBones b)
    {
        switch (b)
        {
            case HumanBodyBones.Hips: return "Hips";
            case HumanBodyBones.Spine: return "Spine";
            case HumanBodyBones.Chest: return "Spine1";
            case HumanBodyBones.UpperChest: return "Spine2";
            case HumanBodyBones.Neck: return "Neck";
            case HumanBodyBones.Head: return "Head";
            case HumanBodyBones.LeftShoulder: return "LeftShoulder";
            case HumanBodyBones.RightShoulder: return "RightShoulder";
            case HumanBodyBones.LeftUpperArm: return "LeftArm";
            case HumanBodyBones.RightUpperArm: return "RightArm";
            case HumanBodyBones.LeftLowerArm: return "LeftForeArm";
            case HumanBodyBones.RightLowerArm: return "RightForeArm";
            case HumanBodyBones.LeftHand: return "LeftHand";
            case HumanBodyBones.RightHand: return "RightHand";
            case HumanBodyBones.LeftMiddleProximal: return "LeftHandMiddle1";
            case HumanBodyBones.RightMiddleProximal: return "RightHandMiddle1";
            case HumanBodyBones.LeftUpperLeg: return "LeftUpLeg";
            case HumanBodyBones.RightUpperLeg: return "RightUpLeg";
            default: return null;
        }
    }

    // SOME RIGS HAVE NO HAND BONE AT ALL. The arms asset in this project goes UpperArm.R -> LowerArm.R ->
    // Middle1.R: the wrist is the end of the forearm and the first finger bone is the nearest thing to a hand.
    // This is what the weapon hangs from and what the arm is aimed by, so it has to resolve on both shapes.
    public static Transform HandBone(Animator a, string side)
    {
        string s = side == "L" ? "L" : "R";
        var h = Bone(a, side == "L" ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand, "Hand." + s, "Hand_" + s, side + "Hand");
        if (h != null) return h;
        return Bone(a, side == "L" ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal,
                    "Middle1." + s, "Index1." + s, "Middle1_" + s, "HandMiddle." + s);
    }

    public static Transform PalmBone(Animator a, string side)
    {
        string s = side == "L" ? "L" : "R";
        return Bone(a, side == "L" ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal,
                    "Middle1." + s, "Index1." + s, "Middle1_" + s);
    }

    // the point in camera space that a picture fraction and a depth turn into. One place, so the rig, the
    // numeric check and the shots all agree about where the hand was asked to be.
    public Vector3 HandPoint(float depth) { return HandPoint(depth, HandAtX, HandAtY); }

    public Vector3 HandPoint(float depth, float atX, float atY)
    {
        if (cam == null) cam = GetComponentInChildren<Camera>(true);
        float fov = vmCam != null ? vmCam.fieldOfView : (cam != null ? cam.fieldOfView : HipFov);
        float halfH = depth * Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
        float halfW = halfH * TargetAspect;
        return new Vector3((atX - 0.5f) * 2f * halfW, (atY - 0.5f) * 2f * halfH, depth);
    }

    // TWO BONE IK, IN THE OPEN. Shoulder and hand are known, the two bone lengths are measured off the rig, and
    // the elbow is the third point of the triangle. Nothing here reads the rest pose or a bind matrix, which is
    // why it does not care what the model was imported as.
    void PoseArms()
    {
        // THE HAND CANNOT BE FURTHER THAN THE ARM REACHES. The arms mesh is shorter than the soldier's was, and a
        // target past the end of the arm is a pose that stops short and drags the weapon with it: measured, the
        // hand landed 0.217 m behind a 0.60 m target. The depth is cut to the arm's own reach, from the bones.
        var upR = Bone(anim, HumanBodyBones.RightUpperArm, "UpperArm.R");
        var loR = Bone(anim, HumanBodyBones.RightLowerArm, "LowerArm.R");
        var hdR = HandBone(anim, "R");
        float reach = 0f;
        if (upR != null && loR != null) reach += Vector3.Distance(upR.position, loR.position);
        if (loR != null && hdR != null) reach += Vector3.Distance(loR.position, hdR.position);
        // 0.75, NOT 0.9. The reach is measured shoulder to wrist, but the target is measured from the camera and
        // the shoulder sits 0.06 m below and 0.10 m to the right of it, so a target at 0.9 of the reach is
        // outside the sphere the arm can actually cover: measured, the hand stopped at (0.115, 0.251, 0.144)
        // against a target of (0.025, -0.094, 0.359) - 25 cm too high, and the weapon went to the top right
        // corner. The margin covers the shoulder offset.
        if (reach > 0.05f && HandForward > reach * 0.9f)
        {
            Debug.Log("FPARMS: the arm reaches " + reach.ToString("F3") + " m, so the hand target moves from "
                    + HandForward.ToString("F2") + " m to " + (reach * 0.9f).ToString("F3") + " m");
            HandForward = reach * 0.9f;
            if (AdsForward > HandForward) AdsForward = HandForward;
        }
        Vector3 want = cam.transform.TransformPoint(HandPoint(HandForward));
        // Keep the elbow below and just outside the wrist, in the rig's camera space.
        Vector3 rightElbow = cam.transform.TransformDirection(new Vector3(0.22f, -1f, 0f));
        if (!PoseArm("R", want, rightElbow))
            problems.Add("the right arm could not be posed, the shoulder or elbow bone is missing");
        PullWeaponBack(rightElbow, "hip");

        // Align the actual palm plane as well as the wrist-to-knuckle line. A single FromTo
        // leaves arbitrary roll from the FBX bind pose and can present the edge of the hand.
        var palm = PalmBone(anim, "R");
        if (palm != null && rightHand != null)
        {
            Vector3 g = palm.position - rightHand.position;
            if (g.sqrMagnitude > 1e-6f)
            {
                rightHand.rotation = Quaternion.FromToRotation(g, cam.transform.forward) * rightHand.rotation;
                if (characterArms)
                {
                    var index = RightFingerBone("Index", 1);
                    var pinky = RightFingerBone("Pinky", 1);
                    if (index != null && pinky != null)
                    {
                        Vector3 across = Vector3.ProjectOnPlane(index.position - pinky.position, cam.transform.forward);
                        if (across.sqrMagnitude > 1e-6f)
                            rightHand.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(across, cam.transform.up,
                                cam.transform.forward), cam.transform.forward) * rightHand.rotation;
                    }
                }
            }
        }
        Debug.Log("FPARMS: arms posed in code, no controller used; right hand "
                + cam.transform.InverseTransformPoint(rightHand.position).ToString("F3"));
    }

    // Resolve the character's actual Mixamo phalanges under the wrist. Joint 4 is only the
    // endpoint, so it is used as a direction marker and is never rotated.
    Transform RightFingerBone(string digit, int segment)
    {
        if (rightHand == null) return null;
        string name = Norm("RightHand" + digit + segment);
        foreach (var joint in rightHand.GetComponentsInChildren<Transform>(true))
            if (Norm(joint.name) == name) return joint;
        return null;
    }

    bool CurlRightDigit(string digit, Vector3 curlHingeLocal, Vector3 inwardLocal, Vector3 angles)
    {
        Transform first = RightFingerBone(digit, 1);
        Transform second = RightFingerBone(digit, 2);
        Transform third = RightFingerBone(digit, 3);
        if (first == null || second == null || third == null || second.parent != first || third.parent != second)
            return false;

        Vector3 start = rightHand.InverseTransformDirection(second.position - first.position).normalized;
        Vector3 hinge = curlHingeLocal;
        if (digit == "Thumb")
        {
            // The thumb starts diagonally across the palm, so it opposes the finger fan on its own hinge.
            var end = RightFingerBone(digit, 4);
            Vector3 thumbTip = rightHand.InverseTransformPoint(end != null ? end.position : third.position);
            Vector3 contact = rightHand.InverseTransformPoint(gunGrip.position);
            Vector3 toward = contact - thumbTip;
            // Preserve an inward component even if the socket lines up with the thumb's tip.
            if (Vector3.Dot(toward, inwardLocal) <= 0f) toward = inwardLocal;
            hinge = Vector3.Cross(start, toward.normalized);
        }
        if (hinge.sqrMagnitude < 1e-6f) return false;
        hinge.Normalize();
        if (Vector3.Dot(Vector3.Cross(hinge, start), inwardLocal) < 0f) hinge = -hinge;

        var chain = new[] { first, second, third };
        for (int i = 0; i < chain.Length; i++)
        {
            var joint = chain[i];
            Vector3 localHinge = joint.InverseTransformDirection(rightHand.TransformDirection(hinge));
            joint.localRotation *= Quaternion.AngleAxis(angles[i], localHinge);
        }
        return true;
    }

    void PoseRightGrip()
    {
        if (!characterArms || rightHand == null || weapon == null || gunGrip == null) return;
        var index = RightFingerBone("Index", 1);
        var middle = RightFingerBone("Middle", 1);
        var pinky = RightFingerBone("Pinky", 1);
        if (index == null || middle == null || pinky == null)
        {
            problems.Add("the character's right-hand Mixamo finger chain is missing");
            return;
        }

        Vector3 longAxis = rightHand.InverseTransformDirection(middle.position - rightHand.position).normalized;
        Vector3 hinge = Vector3.ProjectOnPlane(rightHand.InverseTransformDirection(index.position - pinky.position), longAxis).normalized;
        if (hinge.sqrMagnitude < 1e-6f || longAxis.sqrMagnitude < 1e-6f) return;
        Vector3 outward = rightHand.InverseTransformDirection(cam.transform.right);
        outward = Vector3.ProjectOnPlane(Vector3.ProjectOnPlane(outward, longAxis), hinge).normalized;
        if (outward.sqrMagnitude < 1e-6f) return;

        // Seat off the measured palm frame, not weapon.forward: the imported root's forward
        // points back toward the stock. The previous socket was 43 mm behind the palm and
        // the stock/grip hid the hand. Keep rotation and arm placement, but put the socket
        // slightly downrange of the palm, where the folded fingers can actually reach it.
        Vector3 palm = Vector3.Lerp(rightHand.position, middle.position, PalmBlend);
        Vector3 side = rightHand.TransformDirection(outward);
        Vector3 along = rightHand.TransformDirection(longAxis);
        Vector3 high = rightHand.TransformDirection(hinge);
        const float inset = 0.018f;
        const float downrange = 0.012f;
        const float lift = 0.008f;
        Vector3 gripTarget = palm + along * downrange + high * lift - side * inset;
        weapon.position += gripTarget - gunGrip.position;
        Vector3 offset = gunGrip.position - palm;
        Debug.Log("FPARMS: right grip seat in camera metres before root offset | wrist "
            + cam.transform.InverseTransformPoint(rightHand.position).ToString("F3") + " palm "
            + cam.transform.InverseTransformPoint(palm).ToString("F3") + " socket "
            + cam.transform.InverseTransformPoint(gunGrip.position).ToString("F3") + " | eye distance socket minus palm "
            + (Vector3.Distance(cam.transform.position, gunGrip.position) - Vector3.Distance(cam.transform.position, palm)).ToString("F3") + " m");

        Vector3 inward = -outward;
        int fingers = 0;
        if (CurlRightDigit("Thumb", hinge, inward, new Vector3(22f, 28f, 18f))) fingers++;
        if (CurlRightDigit("Index", hinge, inward, new Vector3(16f, 27f, 15f))) fingers++;
        if (CurlRightDigit("Middle", hinge, inward, new Vector3(34f, 56f, 30f))) fingers++;
        if (CurlRightDigit("Ring", hinge, inward, new Vector3(40f, 60f, 32f))) fingers++;
        if (CurlRightDigit("Pinky", hinge, inward, new Vector3(45f, 62f, 34f))) fingers++;
        if (fingers < 5) problems.Add("only " + fingers + " of 5 right fingers could be posed");
        Debug.Log("FPARMS: character grip " + fingers + "/5 fingers, finger deltas in degrees "
            + "T 22/28/18 I 16/27/15 M 34/56/30 R 40/60/32 P 45/62/34; grip from palm in wrist axes "
            + rightHand.InverseTransformDirection(offset).ToString("F3") + " m, inset "
            + (-Vector3.Dot(offset, side)).ToString("F3") + " m");
        // Log actual fingertip contact geometry for the frame review, as well as pose inputs.
        foreach (string digit in new[] { "Thumb", "Index", "Middle", "Ring", "Pinky" })
        {
            Transform tip = RightFingerBone(digit, 4);
            if (tip == null) continue;
            Debug.Log("FPARMS: right " + digit + " tip from grip in wrist axes "
                + rightHand.InverseTransformDirection(tip.position - gunGrip.position).ToString("F3") + " m");
        }
        handToGrip = offset.magnitude;
        wristToGrip = Vector3.Distance(rightHand.position, gunGrip.position);
    }

    // the support hand goes onto the weapon once the weapon exists, so this runs after BuildWeapon
    void PoseSupportArm()
    {
        if (weapon == null || gunGrip == null || gunMuzzle == null) return;

        // THE HANDGUARD IS A PLACE ON THE WEAPON, NOT A PLACE IN THE WORLD. The old target was 45% of the way
        // from the grip to the muzzle, dropped 0.02 m in WORLD down, and it was never checked against the
        // weapon at all: if the arm could not reach it, or the weapon sat at an angle, the support hand ended
        // up beside the stock with nothing in the log to say so. Mohammed read that in a thumbnail - the rifle
        // held by the grip alone - so the target is now taken from the weapon's own box and the palm's distance
        // to it is logged, which is the number that says whether the hand is on the handguard.
        Vector3 alongBore = Vector3.Lerp(gunGrip.position, gunMuzzle.position, 0.45f);
        var weaponRenderer = weapon.GetComponentInChildren<Renderer>(true);
        Bounds weaponBox = weaponRenderer != null ? weaponRenderer.bounds : new Bounds(alongBore, Vector3.one * 0.04f);
        Vector3 nearest = weaponBox.ClosestPoint(alongBore);
        Vector3 outDir = nearest - alongBore;
        outDir = outDir.sqrMagnitude > 1e-8f ? outDir.normalized : Vector3.down;
        Vector3 target = nearest + outDir * 0.015f;

        bool posed = PoseArm("L", target, Vector3.down + Vector3.left);
        Transform leftHand = HandBone(anim, "L");
        float palmToTarget = leftHand != null ? Vector3.Distance(leftHand.position, target) : -1f;
        float palmToBox = leftHand != null
            ? Vector3.Distance(leftHand.position, weaponBox.ClosestPoint(leftHand.position)) : -1f;
        Debug.Log("FPARMS: support hand " + (posed ? "posed" : "NOT POSED")
                  + ", left palm to the handguard point " + palmToTarget.ToString("F3")
                  + " m, to the weapon's own box " + palmToBox.ToString("F3") + " m, handguard point "
                  + cam.transform.InverseTransformPoint(target).ToString("F3") + " in camera space, weapon box "
                  + weaponBox.size.ToString("F3"));

        // THE ARM IS SHORTER THAN THE DISTANCE TO THE HANDGUARD, AND THAT IS THE WHOLE DEFECT.
        // Measured on this model: upper arm 0.062 m, forearm 0.081 m, hand 0.067 m - 0.210 m of reach from the
        // shoulder - while the handguard point sits further forward than that from the LEFT shoulder, because
        // the weapon is held on the centre line by the right hand. So the left palm stops short, which is what
        // he saw as a rifle held by the grip alone. Rather than move the weapon to suit the arm, the support
        // hand goes to the nearest point on the weapon the arm can actually reach, and the shortfall is logged.
        if (leftHand != null && palmToTarget > 0.03f)
        {
            Transform leftUpper = Bone(anim, HumanBodyBones.LeftUpperArm, "UpperArm.L");
            if (leftUpper != null)
            {
                Vector3 nearestToShoulder = weaponBox.ClosestPoint(leftUpper.position);
                float shoulderToHandguard = Vector3.Distance(leftUpper.position, target);
                float shoulderToWeapon = Vector3.Distance(leftUpper.position, nearestToShoulder);
                bool again = PoseArm("L", nearestToShoulder, Vector3.down + Vector3.left);
                float nowToBox = Vector3.Distance(leftHand.position, weaponBox.ClosestPoint(leftHand.position));
                Debug.Log("FPARMS: handguard out of reach by " + (shoulderToHandguard - shoulderToWeapon).ToString("F3")
                          + " m (left shoulder to handguard " + shoulderToHandguard.ToString("F3")
                          + " m, to the nearest point of the weapon " + shoulderToWeapon.ToString("F3")
                          + " m); support hand " + (again ? "re-posed" : "NOT re-posed")
                          + " on the nearest point, palm to the weapon box now " + nowToBox.ToString("F3") + " m");
            }
        }
    }

    // THE DISTANCE TO THE HANDGUARD MESH, NOT TO A POINT. The weapon carries no separate handguard object - its
    // named children are the bolt, the magazine, the selector, the trigger and the ammo - so the handguard is
    // taken as the band of the weapon's own mesh between 35% and 65% of the grip-to-muzzle span, and the number
    // reported is the distance from the left palm bone to the nearest vertex inside that band.
    // THE HANDGUARD IS A PLACE ON THE MESH, NOT ON THE SOCKET SPAN. The grip and muzzle sockets span 0.173 m of
    // a 0.264 m weapon, so half of that span lands at the receiver - which is where every frame so far put the
    // support hand, and what he complained about. This takes the fore-end off the weapon's own vertices: the
    // band between 55% and 75% of the mesh's own length along the bore, measured from the stock end, and returns
    // its centroid as the point the palm should meet.
    bool HandguardFromMesh(out Vector3 world, out int verts)
    {
        world = Vector3.zero; verts = 0;
        if (weapon == null || gunGrip == null || gunMuzzle == null) return false;
        Vector3[] vs = null; Transform space = null; Mesh baked = null;
        var smr = weapon.GetComponentInChildren<SkinnedMeshRenderer>(true);
        if (smr != null && smr.sharedMesh != null)
        {
            baked = new Mesh(); smr.BakeMesh(baked, true);
            vs = baked.vertices; space = smr.transform;
        }
        else
        {
            var mf = weapon.GetComponentInChildren<MeshFilter>(true);
            if (mf != null && mf.sharedMesh != null) { vs = mf.sharedMesh.vertices; space = mf.transform; }
        }
        if (vs == null || space == null) return false;
        try
        {
            Vector3 A = space.InverseTransformPoint(gunGrip.position);
            Vector3 B = space.InverseTransformPoint(gunMuzzle.position);
            Vector3 axis = B - A;
            if (axis.magnitude < 1e-4f) return false;
            axis.Normalize();
            float tmin = float.MaxValue, tmax = float.MinValue;
            for (int i = 0; i < vs.Length; i++)
            {
                float t = Vector3.Dot(vs[i] - A, axis);
                if (t < tmin) tmin = t;
                if (t > tmax) tmax = t;
            }
            float lo = tmin + 0.55f * (tmax - tmin), hi = tmin + 0.75f * (tmax - tmin);
            Vector3 sum = Vector3.zero;
            for (int i = 0; i < vs.Length; i++)
            {
                float t = Vector3.Dot(vs[i] - A, axis);
                if (t < lo || t > hi) continue;
                sum += vs[i]; verts++;
            }
            if (verts < 8) return false;
            world = space.TransformPoint(sum / verts);
            Debug.Log("FPARMS: handguard from the mesh at " + (0.65f).ToString("F2") + " of its own length, "
                      + verts + " vertices, bore span on the mesh " + (tmax - tmin).ToString("F3") + " m");
            return true;
        }
        finally { if (baked != null) UnityEngine.Object.DestroyImmediate(baked); }
    }

    float PalmToHandguardMesh(Transform hand, out int verts)
    {
        verts = 0;
        if (hand == null || weapon == null || gunGrip == null || gunMuzzle == null) return -1f;
        Vector3[] vs = null;
        Transform space = null;
        Mesh baked = null;
        var smr = weapon.GetComponentInChildren<SkinnedMeshRenderer>(true);
        if (smr != null && smr.sharedMesh != null)
        {
            baked = new Mesh();
            smr.BakeMesh(baked, true);
            vs = baked.vertices;
            space = smr.transform;
        }
        else
        {
            var mf = weapon.GetComponentInChildren<MeshFilter>(true);
            if (mf != null && mf.sharedMesh != null) { vs = mf.sharedMesh.vertices; space = mf.transform; }
        }
        if (vs == null || space == null) return -1f;
        try
        {
            Vector3 A = space.InverseTransformPoint(gunGrip.position);
            Vector3 B = space.InverseTransformPoint(gunMuzzle.position);
            Vector3 axis = B - A;
            float L = axis.magnitude;
            if (L < 1e-4f) return -1f;
            axis /= L;
            Vector3 palm = space.InverseTransformPoint(hand.position);
            float best = float.MaxValue;
            for (int i = 0; i < vs.Length; i++)
            {
                float t = Vector3.Dot(vs[i] - A, axis) / L;
                if (t < 0.35f || t > 0.65f) continue;
                verts++;
                float d = (vs[i] - palm).sqrMagnitude;
                if (d < best) best = d;
            }
            return verts > 0 ? Mathf.Sqrt(best) : -1f;
        }
        finally { if (baked != null) UnityEngine.Object.DestroyImmediate(baked); }
    }

    // RE-POSE THE SUPPORT HAND FOR THE POSE THAT IS SET NOW, AND SAY WHERE IT LANDED. The support arm was posed
    // once at build time, so the hand rode along with the weapon but never re-aimed at the handguard. This runs
    // per pose and reports the distance to the handguard mesh, which is the number that says whether the hand is
    // on the handguard or merely near the rifle.
    public void PoseSupportForPose(string tag)
    {
        var lh = HandBone(anim, "L");
        if (weapon == null || gunGrip == null || gunMuzzle == null || lh == null || cam == null) return;
        Vector3 alongBore = Vector3.Lerp(gunGrip.position, gunMuzzle.position, 0.5f);
        Vector3 target;
        Vector3 meshHandguard;
        int meshVerts;
        if (HandguardFromMesh(out meshHandguard, out meshVerts))
        {
            // stand the palm just outside the fore-end rather than inside it: push the point out from the bore
            // line toward the left shoulder, the side the support hand comes from
            var luT = Bone(anim, HumanBodyBones.LeftUpperArm, "UpperArm.L");
            Vector3 away = luT != null ? (meshHandguard - luT.position) : Vector3.down;
            away = away.sqrMagnitude > 1e-8f ? away.normalized : Vector3.down;
            target = meshHandguard + away * 0.02f;
        }
        else
        {
            var r = weapon.GetComponentInChildren<Renderer>(true);
            Bounds box = r != null ? r.bounds : new Bounds(alongBore, Vector3.one * 0.04f);
            Vector3 nearest = box.ClosestPoint(alongBore);
            Vector3 outDir = nearest - alongBore;
            outDir = outDir.sqrMagnitude > 1e-8f ? outDir.normalized : Vector3.down;
            target = nearest + outDir * 0.015f;
        }
        // AIM THE WRIST SO THE PALM LANDS ON THE HANDGUARD. The arm reaches 0.143 m to the wrist and the palm
        // carries another hand length past it, so aiming the wrist AT the handguard point leaves the hand
        // exactly one hand length short - measured 0.067 m, which is the hand - and that is what every frame so
        // far has shown as a hand beside the rifle. The wrist now aims at a point one hand length short of the
        // handguard along the shoulder-to-handguard line, so the palm arrives on it.
        var lu0 = Bone(anim, HumanBodyBones.LeftUpperArm, "UpperArm.L");
        Vector3 shoulder0 = lu0 != null ? lu0.position : lh.position;
        Transform palmL = null;
        foreach (var j in lh.GetComponentsInChildren<Transform>(true))
            if (Norm(j.name) == Norm("LeftHandMiddle1")) { palmL = j; break; }
        float handLen = palmL != null ? Vector3.Distance(lh.position, palmL.position) : 0.067f;
        Vector3 ray = target - shoulder0;
        Vector3 wristTarget = ray.sqrMagnitude > 1e-8f ? target - ray.normalized * handLen : target;
        // POINT THE HAND AT THE HANDGUARD, THEN WALK THE WRIST ONTO IT. A hand left in the rifle's own
        // orientation carries its palm off to the side: the wrist can be at the right distance and the palm still
        // 8 cm short, which is what the last run measured. Each pass turns the hand so the palm axis points at
        // the handguard, then moves the wrist by whatever the palm is still short by.
        bool posed = false;
        for (int it = 0; it < 4; it++)
        {
            posed = PoseArm("L", wristTarget, Vector3.down + Vector3.left);
            if (!posed || palmL == null) break;
            Vector3 want = target - lh.position;
            Vector3 cur = palmL.position - lh.position;
            if (cur.sqrMagnitude > 1e-8f && want.sqrMagnitude > 1e-8f)
                lh.rotation = Quaternion.FromToRotation(cur, want) * lh.rotation;
            Vector3 err = target - palmL.position;
            if (err.magnitude < 0.006f) break;
            wristTarget += err;
        }
        Vector3 palmNow = palmL != null ? palmL.position : lh.position;
        float toTarget = Vector3.Distance(palmNow, target);
        int verts;
        float toMesh = PalmToHandguardMesh(palmL != null ? palmL : lh, out verts);
        var lu = lu0;
        float shoulderToTarget = lu != null ? Vector3.Distance(lu.position, target) : -1f;
        Debug.Log("SUPPORT pose=" + tag + " " + (posed ? "posed" : "NOT POSED")
                  + " palm to handguard mesh " + (toMesh >= 0f ? toMesh.ToString("F3") + " m over " + verts + " vertices" : "not measurable")
                  + ", palm to handguard point " + toTarget.ToString("F3") + " m (hand length " + handLen.ToString("F3") + " m), left shoulder to handguard "
                  + (shoulderToTarget >= 0f ? shoulderToTarget.ToString("F3") : "-") + " m, handguard point "
                  + cam.transform.InverseTransformPoint(target).ToString("F3") + " in camera space");
    }

    // THE THICKNESS OF THE MESH AROUND A BONE, from the posed skin: bake the mesh, keep the vertices whose
    // projection falls in the band along the bone, and take twice the largest perpendicular distance. With a == b
    // it measures a blob around a single point instead, which is what the palm needs.
    // THE LIMB'S OWN VERTICES, CHOSEN BY THE MESH'S OWN WEIGHTS.
    //
    // Two distance-based attempts failed the same way: with the arm beside the hip, the band along the forearm
    // passes through the thigh and the pelvis, and a percentile cannot save a measurement that is half body. A
    // body wearing a chest rig makes it worse. The mesh already knows which vertices belong to which bone -
    // that is what skinning is - so the vertices whose dominant weight is this bone are the arm, whatever the
    // pose, whatever the gear. The distance to the bone's own axis is then the arm's radius, and the diameter
    // is twice it.
    //
    // band0/band1 still trim along the bone (a shoulder joint bulges at one end), and a vertex is only used
    // when it is skinned mainly to this bone, so a sleeve edge that also pulls on the chest does not count.
    public float LimbDiameter(Transform a, Transform b, float band0, float band1)
    {
        var smr = soldier != null ? soldier.GetComponentInChildren<SkinnedMeshRenderer>(true) : null;
        if (smr == null || a == null || b == null) return -1f;
        var mesh = smr.sharedMesh;
        var weights = mesh.boneWeights;
        var bones = smr.bones;
        if (weights == null || weights.Length == 0 || bones == null) return -1f;

        int boneIndex = System.Array.IndexOf(bones, a);
        if (boneIndex < 0)
        {
            // the forearm may be reached through a name rather than the exact transform; fall back to the
            // nearest bone whose name matches, so a renamed duplicate does not silently measure nothing
            string want = a.name.ToLowerInvariant();
            for (int i = 0; i < bones.Length; i++)
                if (bones[i] != null && bones[i].name.ToLowerInvariant() == want) { boneIndex = i; break; }
        }
        if (boneIndex < 0) { problems.Add("no bone in the skinned mesh matches " + a.name + ", so its thickness cannot be measured"); return -1f; }

        // BakeMesh gives the vertices in the renderer's local space at this pose, which is the space the bone
        // positions are in once they are brought through the same transform.
        var baked = new Mesh();
        try
        {
            smr.BakeMesh(baked, true);
            var verts = baked.vertices;
            Transform t = smr.transform;
            Vector3 A = t.InverseTransformPoint(a.position);
            Vector3 B = t.InverseTransformPoint(b.position);
            Vector3 axis = B - A;
            float L = axis.magnitude;
            bool blob = L < 1e-4f;
            if (!blob) axis /= L;

            var radii = new System.Collections.Generic.List<float>();
            for (int i = 0; i < verts.Length && i < weights.Length; i++)
            {
                BoneWeight w = weights[i];
                int dom = w.boneIndex0;
                float best = w.weight0;
                if (w.weight1 > best) { best = w.weight1; dom = w.boneIndex1; }
                if (w.weight2 > best) { best = w.weight2; dom = w.boneIndex2; }
                if (w.weight3 > best) { best = w.weight3; dom = w.boneIndex3; }
                if (dom != boneIndex || best < 0.4f) continue;

                Vector3 v = verts[i];
                if (!blob)
                {
                    float proj = Vector3.Dot(v - A, axis);
                    if (proj < band0 * L || proj > band1 * L) continue;
                }
                radii.Add(Vector3.ProjectOnPlane(v - A, axis).magnitude);
            }
            if (radii.Count < 8) return -1f;
            radii.Sort();
            float median = radii[radii.Count / 2];
            Debug.Log("FPARMS: " + a.name + " has " + radii.Count + " vertices skinned to it, radius median "
                      + median.ToString("F4") + " m, 90th " + radii[Mathf.Clamp(Mathf.RoundToInt(radii.Count * 0.9f) - 1, 0, radii.Count - 1)].ToString("F4") + " m");
            return median * 2f;
        }
        finally { UnityEngine.Object.DestroyImmediate(baked); }
    }

    // shoulder to knuckle, off the bones
    float ArmReach()
    {
        var up = Bone(anim, HumanBodyBones.RightUpperArm, "UpperArm.R");
        var lo = Bone(anim, HumanBodyBones.RightLowerArm, "LowerArm.R");
        var hd = HandBone(anim, "R");
        if (up == null || lo == null || hd == null) return 0f;
        return Vector3.Distance(up.position, lo.position) + Vector3.Distance(lo.position, hd.position);
    }

    bool PoseArm(string side, Vector3 target, Vector3 poleHint)
    {
        HumanBodyBones bu = side == "L" ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm;
        HumanBodyBones bl = side == "L" ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm;
        HumanBodyBones bh = side == "L" ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand;
        string s2 = side == "L" ? "L" : "R";
        var up = Bone(anim, bu, "UpperArm." + s2, "UpArm_" + s2, side + "UpperArm", "Arm." + s2);
        var lo = Bone(anim, bl, "LowerArm." + s2, "Forearm." + s2, "ForeArm_" + s2, side + "LowerArm");
        var hd = HandBone(anim, s2);
        if (up == null || lo == null || hd == null) return false;

        float l1 = Vector3.Distance(up.position, lo.position);
        float l2 = Vector3.Distance(lo.position, hd.position);
        Vector3 s = up.position;
        Vector3 dir = target - s;
        if (dir.sqrMagnitude < 1e-6f || l1 < 1e-4f || l2 < 1e-4f) return false;

        float d = Mathf.Clamp(dir.magnitude, Mathf.Abs(l1 - l2) + 0.001f, l1 + l2 - 0.001f);
        Vector3 axis = dir.normalized;
        float a = (l1 * l1 - l2 * l2 + d * d) / (2f * d);
        float hgt = Mathf.Sqrt(Mathf.Max(0f, l1 * l1 - a * a));
        Vector3 pole = Vector3.ProjectOnPlane(poleHint, axis);
        if (pole.sqrMagnitude < 1e-4f) pole = Vector3.ProjectOnPlane(Vector3.forward, axis);
        if (pole.sqrMagnitude < 1e-4f) return false;
        Vector3 elbow = s + axis * a + pole.normalized * hgt;

        AimBone(up, lo, elbow);
        // Use the same reachable endpoint that the elbow triangle used.
        AimBone(lo, hd, s + axis * d);
        return true;
    }

    // BRING THE WEAPON BACK, MEASURED OFF THE WRIST THAT WAS JUST POSED. The shoulder does not move and the arm
    // is not stretched: the wrist moves WeaponBack metres toward the camera along the camera axis and the arm is
    // re-posed to it, so the hand and the weapon come back together and the support hand gains the same 0.07 m
    // of the handguard it was short by. Logged with the depth before and after, because a composition change
    // nobody can read back is how the last four runs were lost.
    bool PullWeaponBack(Vector3 pole, string tag)
    {
        if (WeaponBack <= 0.001f || rightHand == null || cam == null) return false;
        Vector3 w = cam.transform.InverseTransformPoint(rightHand.position);
        float before = w.z;
        // NEVER PUSH THE HAND FORWARD. The build-time hip pose leaves the wrist nearer the eye than the minimum,
        // and clamping it up to the minimum moved the hand 0.124 m AWAY - the opposite of the change - which is
        // what the first run of this fix measured. If it is already inside, the weapon is as far back as it goes.
        if (before <= WeaponBackMinDepth + 1e-4f) return false;
        w.z = Mathf.Max(WeaponBackMinDepth, w.z - WeaponBack);
        if (!PoseArm("R", cam.transform.TransformPoint(w), pole)) return false;
        Debug.Log("FPARMS: " + tag + " weapon back " + WeaponBack.ToString("F3") + " m, wrist depth "
                  + before.ToString("F3") + " -> " + w.z.ToString("F3") + " m in camera space"
                  + (before - w.z < WeaponBack - 1e-4f ? " (held at the minimum depth)" : ""));
        return true;
    }

    // turn a bone so the line to its child points at the target. World space, so the rest orientation of the
    // bone is irrelevant - which is the whole reason this works on a rig nobody has checked.
    static void AimBone(Transform bone, Transform child, Vector3 target)
    {
        Vector3 cur = child.position - bone.position;
        Vector3 want = target - bone.position;
        if (cur.sqrMagnitude < 1e-8f || want.sqrMagnitude < 1e-8f) return;
        bone.rotation = Quaternion.FromToRotation(cur, want) * bone.rotation;
    }

    // the soldier slides until the right hand sits where a viewmodel's hand belongs: in front of the eye,
    // a little below it, a little to the right. Camera space, so +z is forward and -y is down.
    void PlaceHand()
    {
        if (rightHand == null || cam == null) return;
        Vector3 want = HandPoint(HandForward);
        Vector3 have = cam.transform.InverseTransformPoint(rightHand.position);
        Vector3 delta = want - have;
        // THE BODY IS NOT SLID TO HIDE A MISS. Sliding the whole soldier until the hand reaches the target is
        // what put the camera inside the chest: with the arm raised by a clip, the wrist sits well short of half
        // a metre, so the slide moved the body a long way forward and the torso closed over the lens. When the
        // arm is posed in code the hand is already at the target and this delta is zero; when it is not, a
        // centimetre of correction is allowed and the rest is reported, not hidden.
        if (PoseInCode && delta.magnitude > 0.03f)
        {
            Debug.Log("FPARMS: the arm is " + delta.magnitude.ToString("F3") + " m short of the hand target; the body stays where it is");
            delta = delta.normalized * 0.03f;
        }
        soldier.transform.localPosition += delta;
        basePos = soldier.transform.localPosition;
        handToEye = cam.transform.InverseTransformPoint(rightHand.position);
        Debug.Log("FPARMS: hand in camera space " + handToEye.ToString("F3") + " (wanted " + want.ToString("F3") + ")");
    }

    // THE AIM OFFSET IS A SLIDE, NOT A RE-PLACE. Re-measuring the hand every frame would cancel the clip: the
    // arm would stay still in the picture while the body slid under it. So the soldier's start position is kept
    // and aiming moves it by the difference between the two hand targets. The animation keeps the hand it was
    // given, and the whole arm travels with it.
    // A VIEWMODEL IS ITS OWN OBJECT, SMALLER AND OFF TO ONE SIDE. A 0.99 m rifle held 0.45 m from the eye -
    // which is as far as the arm reaches - covers half the frame at any sane field of view, because the
    // angular size is set by the distance and the distance is set by the arm. So the first-person copy is
    // scaled down and moved into the lower right, the way every first-person game does it, and the world
    // weapon stays at true size for pickups and for other people's hands.
    // THE WEAPON COMES BACK TO THE BODY; THE ARM IS NEVER STRETCHED. The handguard sat 0.243 m from the left
    // shoulder and the left arm reaches 0.210 m to the palm, so a two-handed hold was impossible while the rifle
    // stayed where it was. From the scale audit, a shouldered handguard sits 0.17-0.18 m from the left shoulder
    // at this rig's 0.300. 0.07 m took it to 0.193 m and left the palm 8 cm short, so it is 0.095 m: 0.025 m
    // more, still inside the audit's range, not a number fitted to a frame.
    public float WeaponBack = 0.095f;
    public float WeaponBackMinDepth = 0.20f;   // never pull the wrist nearer the eye than this
    public float ViewmodelScale = 0.36f;   // measured: 0.5 still covered 49.2% of the frame width
    public Vector3 ViewmodelOffset = new Vector3(0.28f, -0.26f, 0.62f);   // camera space, metres at scale 1
    public float ViewmodelYaw = -4f;    // degrees, muzzle toward the crosshair
    public float ViewmodelRoll = 2f;

    Transform[] aimPoseBones;
    Quaternion[] idlePoseRotations;
    bool aimPoseWasApplied;

    void CacheAimPose()
    {
        if (!characterArms || !PoseInCode) return;
        var bones = new[] {
            Bone(anim, HumanBodyBones.RightUpperArm, "UpperArm.R"),
            Bone(anim, HumanBodyBones.RightLowerArm, "LowerArm.R"), rightHand,
            Bone(anim, HumanBodyBones.LeftUpperArm, "UpperArm.L"),
            Bone(anim, HumanBodyBones.LeftLowerArm, "LowerArm.L"), HandBone(anim, "L")
        };
        foreach (var bone in bones) if (bone == null) return;
        aimPoseBones = bones;
        idlePoseRotations = new Quaternion[bones.Length];
        for (int i = 0; i < bones.Length; i++) idlePoseRotations[i] = bones[i].localRotation;
    }

    // Run before the sight constraint. No sight, camera or grip changes: this only provides a
    // bent pose to the existing constraint. Restore the exact hip rotations on release.
    void ApplyAimArmPose(float blend)
    {
        if (aimPoseBones == null || (!aimPoseWasApplied && blend <= 0f)) return;
        for (int i = 0; i < aimPoseBones.Length; i++) aimPoseBones[i].localRotation = idlePoseRotations[i];
        aimPoseWasApplied = blend > 0f;
        if (!aimPoseWasApplied) return;

        Transform eye = cam.transform;
        Transform rightWrist = aimPoseBones[2];
        Transform leftWrist = aimPoseBones[5];
        Vector3 hipWrist = eye.InverseTransformPoint(rightWrist.position);
        Quaternion wristRotation = rightWrist.rotation;
        Quaternion leftRotation = leftWrist.rotation;
        Vector3 leftContact = weapon.InverseTransformPoint(leftWrist.position);
        Vector3 shoulder = eye.InverseTransformPoint(aimPoseBones[0].position);
        Vector3 retracted = shoulder + (hipWrist - shoulder) * 0.65f;
        Vector3 wristTarget = Vector3.Lerp(hipWrist, retracted, blend);
        Vector3 elbowPole = Vector3.Lerp(new Vector3(0.22f, -1f, 0f), new Vector3(0.65f, -1f, 0f), blend);
        if (!PoseArm("R", eye.TransformPoint(wristTarget), eye.TransformDirection(elbowPole))) return;
        rightWrist.rotation = wristRotation; // keep the mesh grip and device child rigid to the wrist
        Vector3 leftPole = eye.TransformDirection(new Vector3(-0.65f, -1f, 0f));
        PoseArm("L", weapon.TransformPoint(leftContact), leftPole);
        leftWrist.rotation = leftRotation;

        // THE RIG DOES NOT SLIDE FORWARD TO AIM. Translating the whole model so the wrist lands on the
        // composition point is what dragged the shoulder - and the arm mesh's open cut boundary at it - into
        // the aimed frame, while the hip frame stayed clean because it never translates. The wrist reaches
        // the same point by bending the elbow instead, and the shoulder stays where the hip pose put it.
        // Use the measured palm-width upper bound from this viewmodel and the ADS camera projection.
        //
        // 0.235 PUT THE WRIST AT 0.935 m AND THE WEAPON AT 0.95 m, which is where every character-arm frame
        // since 11:22 today has measured - lab-18 and lab-26 agree to a millimetre. At that distance the hand
        // covers about a twelfth of the frame width, not the quarter the number was chosen for, because 0.149
        // is an upper bound measured in a 0.12 m blob around the hand bone rather than the hand itself. The
        // template-arm configuration, which is the one that measured 0.412 m, reached it through the socket
        // path instead of this one, so the two configurations were never at the same distance.
        //
        // 0.55 puts the wrist at 0.400 m and the weapon at about 0.412 m, which is the composition the earlier
        // frames had: the arm and the weapon in the lower third of the frame instead of a shape in the middle
        // of the street. 0.149 m at 74 degrees and portrait aspect: 0.149 / (0.678 x 0.55) = 0.400 m.
        const float referencePalmWidth = 0.149f;
        const float targetPalmFraction = 0.55f;
        float frameWidthAtOneMetre = 2f * Mathf.Tan(VmFovAds * 0.5f * Mathf.Deg2Rad) * TargetAspect;
        float aimedWristZ = referencePalmWidth / Mathf.Max(0.01f, frameWidthAtOneMetre * targetPalmFraction);
        Vector3 composition = new Vector3(hipWrist.x, hipWrist.y, Mathf.Lerp(hipWrist.z, aimedWristZ, blend));
        Vector3 composed = eye.TransformPoint(composition);
        if (PoseArm("R", composed, eye.TransformDirection(elbowPole)))
        {
            PullWeaponBack(eye.TransformDirection(elbowPole), "aimed");
            rightWrist.rotation = wristRotation;
            PoseArm("L", weapon.TransformPoint(leftContact), leftPole);
            leftWrist.rotation = leftRotation;
        }
        // THE SHOULDER'S DISTANCE FROM THE EYE IS THE NUMBER THAT DECIDES whether the cut can be in frame at
        // all. Behind the eye and the cut cannot be seen; in front of it and no near plane will save the frame.
        Vector3 shoulderNow = eye.InverseTransformPoint(aimPoseBones[0].position);
        Debug.Log("FPARMS: aim shoulder anchor in camera space (" + shoulderNow.x.ToString("F3") + ", "
                  + shoulderNow.y.ToString("F3") + ", " + shoulderNow.z.ToString("F3")
                  + ") m - x right, y up, z forward from the eye");
        Debug.Log("FPARMS: aim shoulder at z " + shoulderNow.z.ToString("F3") + " m from the eye (negative is "
                  + "behind it), wrist target z " + composition.z.ToString("F3") + " m, shoulder->wrist "
                  + (composed - aimPoseBones[0].position).magnitude.ToString("F3") + " m");
    }

    void ApplyAimOffset()
    {
        if (soldier == null || !ready) return;
        Vector3 hip = HandPoint(HandForward, HandAtX, HandAtY);
        Vector3 ads = HandPoint(AdsForward, AdsAtX, AdsAtY);
        // THE DISTANCE DOES NOT COLLAPSE WHEN AIMING, ONLY THE SIDEWAYS PLACEMENT.
        // The whole offset used to fade out with the aim, and 0.62 of it is forward: aiming pulled the rig 0.22 m
        // closer to the lens, which is why the aiming frame was a wall of forearm. Aiming moves the weapon to the
        // middle of the picture; it does not bring it to the eye.
        Vector3 offset = new Vector3(ViewmodelOffset.x * (1f - aim), ViewmodelOffset.y * (1f - aim), ViewmodelOffset.z)
                       * ViewmodelScale;
        soldier.transform.localPosition = basePos + (Vector3.Lerp(hip, ads, aim) - hip) + offset;
        soldier.transform.localRotation = Quaternion.Euler(0f, ViewmodelYaw * (1f - aim), ViewmodelRoll * (1f - aim));
        // THE AIMING ARM SOLVER, IN THE HOLE RESERVED FOR IT. It is called with aim 0 as well as 1, because
        // that is how it puts the hip rotations back when the player releases the aim; it returns at once when
        // there is nothing to restore. The sight constraint runs immediately after and owns the final x/y and
        // the roll, so whatever this does to the hand and the elbow is constrained by the sight, not the other
        // way round.
        ApplyAimArmPose(aim);
        if (aim > 0.001f) AimSight(aim);
    }

    // THE SIGHT GOES ON THE CROSSHAIR, NOT THE HAND.
    // Placing the hand at the middle of the frame left the weapon hanging to its right, because the hand is at the
    // back of the grip and the receiver is not centred on it - measured on the frame, the weapon box sat at
    // x 0.52..1.00 while the hand was asked for 0.50. So aiming turns the rig until the bore is parallel to the
    // view and then slides the whole rig - arm and weapon together, so the grip never leaves the palm - until the
    // point between grip and muzzle is on the view axis. Both steps are in world space and read only the bones
    // and sockets that already exist, so the check session and the phone run the same arithmetic.
    // THE BORE MIDPOINT ON THE CROSSHAIR PUTS THE HAND ON THE CROSSHAIR TOO. The pistol grip hangs 2.8 cm under
    // the bore, so with the bore centred the palm sits 1.7 degrees below the axis at 0.93 m - measured, the hand
    // was at y -0.028 and the aiming shot had the rifle at 0.0% of the pixels. A player looks OVER the receiver,
    // not down the bore: dropping the bore below the crosshair moves the hand out of the way and the top of the
    // weapon comes up to the middle of the picture. The projectile still leaves along the view axis, so the drop
    // changes what the picture shows, not where the shot goes.
    public float AdsSightY = -0.075f;   // metres below the view axis the sight point is put
    // WHERE ALONG THE BARREL THE SIGHT POINT IS, 0 at the grip and 1 at the muzzle. This was the middle of the
    // bore, and the middle of the bore is a point the player never aims with: the rear sight is the thing that
    // sits on the crosshair. 0.25 puts it just forward of the receiver, where an AK's rear sight is.
    public float AdsSightFrac = 0.25f;
    // THE RIFLE IS ROLLED ABOUT ITS OWN BORE WHEN AIMING. Pointed straight down the view axis a rifle shows the
    // camera nothing but its cross-section, and the hand sits inside that silhouette: measured on the aiming
    // shot the weapon was 8.0% of the width and 0.3% of the pixels, a sliver behind a glove. Rolling it swings
    // the magazine and the stock out from behind the hand so the weapon has a side to see, while the barrel
    // stays parallel to the view and the bore stays inside the 12 degree window.
    // NEGATIVE, because Unity is left handed about +z (forward): a positive angle carries the bottom of the
    // weapon toward +x, which is where the palm already is. Negative carries the magazine to the left, into
    // the open half of the frame.
    public float AdsRoll = -15f;

    // Visual anchors read from this viewmodel's GLB, in its imported root space. The rear
    // point is between the two notch ears; the front point is at the top of the centre post,
    // not the ring above it or the muzzle socket. Both are on the mesh's symmetry plane.
    static readonly Vector3 VmRearNotch = new Vector3(0f, 0.107f, -0.029f);
    static readonly Vector3 VmFrontPost = new Vector3(0f, 0.117f, -0.372f);
    // THE SIGHT ANCHORS WERE TYPED BY HAND AND EVERY AIMED FRAME WAS ALIGNED TO THEM. If they are above the real
    // sight line the eye ends up behind the buttstock with the sights over the top, which is exactly what the
    // aimed frames show. They are measured off the weapon's own vertices here instead: the highest point on the
    // symmetry plane in the rear quarter of the weapon and in the front quarter, along the bore.
    Vector3 rearNotchAt, frontPostAt;
    bool sightsMeasured;

    void MeasureSights()
    {
        if (sightsMeasured || weapon == null || gunGrip == null || gunMuzzle == null) return;
        sightsMeasured = true;
        rearNotchAt = VmRearNotch; frontPostAt = VmFrontPost;
        Vector3[] vs = null; Transform space = null; Mesh baked = null;
        var smr = weapon.GetComponentInChildren<SkinnedMeshRenderer>(true);
        if (smr != null && smr.sharedMesh != null) { baked = new Mesh(); smr.BakeMesh(baked, true); vs = baked.vertices; space = smr.transform; }
        else { var mf = weapon.GetComponentInChildren<MeshFilter>(true); if (mf != null && mf.sharedMesh != null) { vs = mf.sharedMesh.vertices; space = mf.transform; } }
        if (vs == null || space == null) return;
        try
        {
            Vector3 A = space.InverseTransformPoint(gunGrip.position);
            Vector3 B = space.InverseTransformPoint(gunMuzzle.position);
            Vector3 axis = B - A; float L = axis.magnitude;
            if (L < 1e-4f) return;
            axis /= L;
            float tmin = float.MaxValue, tmax = float.MinValue;
            for (int i = 0; i < vs.Length; i++) { float t = Vector3.Dot(vs[i] - A, axis); if (t < tmin) tmin = t; if (t > tmax) tmax = t; }
            Vector3 bestRear = Vector3.zero, bestFront = Vector3.zero;
            float rearY = float.MinValue, frontY = float.MinValue;
            int rearN = 0, frontN = 0;
            for (int i = 0; i < vs.Length; i++)
            {
                float t = Vector3.Dot(vs[i] - A, axis);
                float u = (t - tmin) / Mathf.Max(1e-4f, tmax - tmin);
                if (u > 0.22f && u < 0.78f) continue;                 // the sights are at the two ends
                Vector3 w = space.TransformPoint(vs[i]);
                Vector3 l = weapon.InverseTransformPoint(w);
                if (Mathf.Abs(l.x) > 0.012f) continue;                // symmetry plane only
                if (u <= 0.22f) { rearN++; if (l.y > rearY) { rearY = l.y; bestRear = l; } }
                else { frontN++; if (l.y > frontY) { frontY = l.y; bestFront = l; } }
            }
            if (rearN < 4 || frontN < 4) return;
            rearNotchAt = bestRear; frontPostAt = bestFront;
            Debug.Log("SIGHTS: typed rear " + VmRearNotch.ToString("F3") + " front " + VmFrontPost.ToString("F3")
                      + " | measured rear " + rearNotchAt.ToString("F3") + " (" + rearN + " vertices) front "
                      + frontPostAt.ToString("F3") + " (" + frontN + " vertices) | typed->measured rear "
                      + Vector3.Distance(VmRearNotch, rearNotchAt).ToString("F3") + " m, front "
                      + Vector3.Distance(VmFrontPost, frontPostAt).ToString("F3") + " m");
        }
        finally { if (baked != null) UnityEngine.Object.DestroyImmediate(baked); }
    }
    const float VmSightTargetY = 0f;

    void AimSight(float aim)
    {
        if (soldier == null || weapon == null || gunGrip == null || gunMuzzle == null || cam == null) return;
        if (aimPoseBones != null)
        {
            Transform eye = cam.transform;
            MeasureSights();
            Vector3 rear = weapon.TransformPoint(rearNotchAt);
            Vector3 front = weapon.TransformPoint(frontPostAt);
            Vector3 line = front - rear;
            if (line.sqrMagnitude > 1e-6f)
            {
                // Resolve pitch, yaw and up from the model, then keep the existing 15-degree
                // presentation roll about the screen axis. The two points stay aligned.
                Quaternion have = Quaternion.LookRotation(line, weapon.up);
                Quaternion wantSight = Quaternion.LookRotation(eye.forward, eye.up);
                Quaternion rollSight = Quaternion.AngleAxis(AdsRoll, eye.forward);
                Quaternion rotation = rollSight * wantSight * Quaternion.Inverse(have);
                soldier.transform.rotation = Quaternion.Slerp(soldier.transform.rotation,
                    rotation * soldier.transform.rotation, aim);
                Vector3 p = eye.InverseTransformPoint(weapon.TransformPoint(rearNotchAt));
                soldier.transform.position += eye.TransformVector(new Vector3(-p.x, VmSightTargetY - p.y, 0f)) * aim;
                // HOW FAR THE SIGHT IS FROM THE EYE IS WHAT DECIDES THE SIGHT PICTURE, not the angle. Aligned but
                // close and the buttstock sits between the eye and the notch and fills the frame, which is what
                // the aimed frame shows. Printed every aim so the number is never guessed again.
                if (aim > 0.5f)
                {
                    Vector3 q = eye.InverseTransformPoint(weapon.TransformPoint(rearNotchAt));
                    Vector3 butt = eye.InverseTransformPoint(weapon.TransformPoint(rearNotchAt + new Vector3(0f, 0f, 0.09f)));
                    Debug.Log("FPARMS: rear notch " + q.z.ToString("F3") + " m from the eye at (" + q.x.ToString("F3")
                              + ", " + q.y.ToString("F3") + "), buttstock " + butt.z.ToString("F3")
                              + " m from the eye - a sight closer than about 0.20 m puts the stock in the picture");
                }
                return;
            }
        }
        // Other rig variants retain their original socket-based behavior.
        Vector3 barrel = gunMuzzle.position - gunGrip.position;
        if (barrel.sqrMagnitude > 1e-6f)
        {
            Quaternion fix = Quaternion.FromToRotation(barrel.normalized, cam.transform.forward);
            // the roll goes on AFTER the barrel is on the view axis, so it turns the weapon about the line it
            // is already pointing down instead of tipping the muzzle off the axis
            Quaternion roll = Quaternion.AngleAxis(AdsRoll, cam.transform.forward);
            soldier.transform.rotation = Quaternion.Slerp(soldier.transform.rotation, roll * fix * soldier.transform.rotation, aim);
        }
        Vector3 sight = Vector3.Lerp(gunGrip.position, gunMuzzle.position, Mathf.Clamp01(AdsSightFrac));
        Vector3 e = cam.transform.InverseTransformPoint(sight);
        Vector3 want = new Vector3(0f, AdsSightY, e.z);
        soldier.transform.position += cam.transform.TransformVector(want - e) * aim;
    }

    // the shots run without a frame loop, so the pose has to be settable in one call: set the aim, set the fov
    // that aim gives, and move the arm where that aim puts it.
    public void PoseForShot(bool ads)
    {
        aim = ads ? 1f : 0f;
        if (cam != null) cam.fieldOfView = Mathf.Lerp(HipFov, AdsFov, aim);
        // THE VIEWMODEL WIDENS WHEN AIMING, AND COMES BACK ON RELEASE. The world camera narrows; this one opens,
        // so the arm and the weapon read smaller in the frame at the same distance instead of filling it.
        if (vmCam != null) vmCam.fieldOfView = Mathf.Lerp(VmFov, VmFovAds, aim);
        ApplyAimOffset();
    }

    // ACCESSORS FOR THE LAB, so the IK test can place its grip on the fore-end this rig already measures
    // rather than on a number typed into a scene.
    public Transform WeaponRoot { get { return weapon; } }
    public Transform ArmsRoot { get { return soldier != null ? soldier.transform : null; } }
    public float PalmToHandguardMeshForLab(Transform hand, out int verts) { return PalmToHandguardMesh(hand, out verts); }
    public bool HandguardPoint(out Vector3 world, out int verts)
    {
        verts = 0;
        return HandguardFromMesh(out world, out verts);
    }

    // PUT THE SHOULDER WHERE A SHOULDER ACTUALLY IS, THEN ASK THE SAME TWO QUESTIONS. The aimed pose leaves the
    // right shoulder anchor 0.226 m IN FRONT of the eye, which no shouldered rifle has. This moves the whole rig
    // so that anchor sits at the camera-space offset given, re-poses the right arm to the same wrist point and
    // re-aims, then reports the reach to the fore-end and how far the rear notch and the buttstock are from the
    // eye. If the hand still reaches the fore-end and the sight has nothing behind it, the shoulder placement was
    // the defect. If not, the two numbers say so.
    public void PoseForShotShoulderBehind(Vector3 camSpaceAnchor)
    {
        PoseForShot(true);
        if (cam == null || aimPoseBones == null || aimPoseBones.Length == 0 || rightHand == null) return;
        Transform eye = cam.transform;
        Vector3 wantWorld = eye.TransformPoint(camSpaceAnchor);
        Vector3 haveWorld = aimPoseBones[0].position;
        soldier.transform.position += wantWorld - haveWorld;
        Vector3 wristNow = eye.InverseTransformPoint(rightHand.position);
        Vector3 pole = eye.TransformDirection(new Vector3(0.65f, -1f, 0f));
        PoseArm("R", eye.TransformPoint(wristNow), pole);
        AimSight(1f);
        Vector3 shoulder = eye.InverseTransformPoint(aimPoseBones[0].position);
        Vector3 notch = eye.InverseTransformPoint(weapon.TransformPoint(rearNotchAt));
        Vector3 butt = eye.InverseTransformPoint(weapon.TransformPoint(rearNotchAt + new Vector3(0f, 0f, 0.09f)));
        var lu = Bone(anim, HumanBodyBones.LeftUpperArm, "UpperArm.L");
        Vector3 hg; int hv;
        float shoulderToHg = -1f;
        if (HandguardFromMesh(out hg, out hv) && lu != null) shoulderToHg = Vector3.Distance(lu.position, hg);
        Debug.Log("SHOULDER TEST: anchor now (" + shoulder.x.ToString("F3") + ", " + shoulder.y.ToString("F3")
                  + ", " + shoulder.z.ToString("F3") + ") m in camera space, rear notch " + notch.z.ToString("F3")
                  + " m from the eye, buttstock " + butt.z.ToString("F3") + " m, left shoulder to the mesh fore-end "
                  + shoulderToHg.ToString("F3") + " m");
        PoseSupportForPose("shoulder-behind");
    }

    // 3: the weapon is a child of the right hand bone, and its grip socket is put on that bone
    void BuildWeapon()
    {
        var prefab = Resources.Load<GameObject>("ViewmodelTest/gun_rifle_ak47_akm");
        if (prefab == null) { problems.Add("ViewmodelTest/gun_rifle_ak47_akm is not in Resources"); return; }
        var go = Instantiate(prefab, rightHand, false);
        go.name = "FP_Weapon";
        SetLayer(go, VMLayer);
        weapon = go.transform;
        gunRenders = weapon.GetComponentsInChildren<Renderer>(true);
        foreach (var c in weapon.GetComponentsInChildren<Collider>(true)) c.enabled = false;
        foreach (var rb in weapon.GetComponentsInChildren<Rigidbody>(true)) { rb.isKinematic = true; rb.detectCollisions = false; }

        gunGrip = Find(weapon, "Socket_Grip");
        gunMuzzle = Find(weapon, "Socket_Muzzle");
        if (gunGrip == null) { problems.Add("the weapon has no Socket_Grip"); return; }
        if (gunMuzzle == null) { problems.Add("the weapon has no Socket_Muzzle"); return; }

        // THE GRIP IS IN THE PALM, NOT ON THE WRIST BONE. RightHand is the wrist joint in every humanoid rig,
        // so putting the grip socket there leaves the gun sitting on the forearm side of the hand. The palm
        // point is measured between the wrist and the knuckles of the middle finger, both of which the avatar
        // resolves by name, so nothing here is a typed offset in model space.
        var palmBone = PalmBone(anim, "R");
        Vector3 palmPoint = palmBone != null
            ? Vector3.Lerp(rightHand.position, palmBone.position, PalmBlend)
            : rightHand.position + rightHand.forward * 0.07f;

        // THE BARREL IS THE SOCKET LINE AGAIN, AND THE WEAPON ONLY EVER SHRINKS.
        //
        // Two attempts at measuring the axis from the model's own geometry both came out wrong, and the reason is
        // plain: an axis-aligned box around a rotated gun has its longest side across the model, not along it, so
        // the "longest extent" is not the barrel. The socket line is a real authored direction on the model, so
        // it is what this uses.
        //
        // The scale is capped at 1: a gun that measures short is more likely a bounds artefact than a gun that
        // needs enlarging, and enlarging it produced a rifle that filled the whole frame. A gun that measures
        // long is real and gets cut down to 0.88 m.
        // THE BARREL RUNS FROM THE GUN'S OWN CENTRE TO ITS MUZZLE. Neither the grip-to-muzzle socket line nor
        // an axis-aligned box gave the barrel: the first is only a barrel if the grip socket sits on the axis
        // (it sits in the magazine well on this model), and the second is a box around a rotated gun, whose
        // longest side lies across the model. The muzzle socket is the one point that is certainly at the front,
        // so the direction from the weapon's centre to it is the barrel.
        Vector3 axis = cam.transform.forward;
        Bounds wb0 = WeaponBounds();
        Vector3 gunAxis = gunMuzzle.position - wb0.center;
        if (gunAxis.sqrMagnitude < 1e-6f) gunAxis = gunMuzzle.position - gunGrip.position;
        if (gunAxis.sqrMagnitude < 1e-6f) { problems.Add("the weapon's muzzle and centre are the same point"); return; }

        // THE MODEL'S OWN SCALE IS APPLIED HERE, NOT ON A PARENT. The rifle measured 79.56 m in the smoke run
        // because this code refused to shrink anything below a fifth of its size - the guard was there to stop
        // an enlarging bug, and it turned a 100x-too-big model into a weapon that stayed 100x too big. A rifle
        // is 0.6-1.0 m whatever the file says, so the scale is whatever makes this one 0.88 m and the result is
        // asserted rather than assumed.
        Bounds wb = WeaponBounds();
        float len = LongestExtent(wb, out int ax);
        if (len > 0.001f)
        {
            float k = 0.88f / len;
            if (Mathf.Abs(k - 1f) > 0.01f)
            {
                weapon.localScale *= k;
                Debug.Log("FPARMS: weapon measured " + len.ToString("F3") + " m long, scaled by " + k.ToString("F4") + " to a 0.88 m rifle");
                gunAxis = gunMuzzle.position - gunGrip.position;
            }
        }
        Bounds wbAfter = WeaponBounds();
        float lenAfter = LongestExtent(wbAfter, out int axAfter);
        Debug.Log("FPARMS: weapon longest axis after scaling " + lenAfter.ToString("F3") + " m on " + ((char)('X' + axAfter)) + ", world bounds " + wbAfter.size.ToString("F3") + " m");
        WeaponLength = lenAfter;
        if (lenAfter < 0.60f || lenAfter > 1.00f)
            problems.Add("the weapon's longest axis is " + lenAfter.ToString("F3") + " m after scaling, a rifle is 0.6-1.0 m");

        weapon.rotation = Quaternion.FromToRotation(gunAxis.normalized, axis) * weapon.rotation;
        Vector3 gunUp = Vector3.ProjectOnPlane(weapon.up, axis);
        Vector3 wantUp = Vector3.ProjectOnPlane(cam.transform.up, axis);
        if (gunUp.sqrMagnitude > 1e-6f && wantUp.sqrMagnitude > 1e-6f)
            weapon.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(gunUp, wantUp, axis), axis) * weapon.rotation;

        // THE PALM GOES BEHIND THE GRIP, NOT ON IT. Placing the grip socket exactly on the palm point put the
        // fingers inside the receiver - Mohammed's note, and the numbers agreed: palm to grip 0.000 m. The hand
        // now sits back along the weapon's own axes, so the fingers wrap the grip instead of passing through it.
        // The offset is a property and it is printed next to the palm-to-grip distance, so the next frame can be
        // judged on a number as well as on the picture.
        weapon.position += palmPoint - gunGrip.position;
        Vector3 gripBack = weapon.forward * PalmBehindGrip + weapon.up * PalmBelowGrip;
        weapon.position += gripBack;
        float palmToGrip = Vector3.Distance(palmPoint, gunGrip.position);
        Debug.Log("FPARMS: palm offset behind the grip " + PalmBehindGrip.ToString("F3") + " m along the weapon's forward, "
                  + PalmBelowGrip.ToString("F3") + " m down; palm to grip after the offset " + palmToGrip.ToString("F3") + " m");
        if (palmToGrip < 0.015f) problems.Add("the palm is " + palmToGrip.ToString("F3") + " m from the grip, which puts the fingers inside the weapon");

        // THE DISTANCE IS SOLVED FROM THE FRACTION, NOT PICKED. On-screen height = height / (2 d tan(fov/2)), so
        // with the viewmodel camera's fov fixed, the distance is whatever makes the weapon read at the fraction
        // we want. 0.35 of the frame height is a weapon that is unmistakably in the hands without covering the
        // street behind it. Both numbers are printed, so the arithmetic is visible rather than assumed.
        if (PoseInCode && vmCam != null)
        {
            float gunH = Mathf.Max(0.05f, WeaponBounds().size.y);
            float half = VmFov * 0.5f * Mathf.Deg2Rad;
            // THE SOLVE ASKS FOR A FRACTION OF THE FRAME HEIGHT; THE GATE MEASURES THE SHARE OF THE WIDTH. On
            // the phone's tall aspect those are not the same number, which is how a frame at 49.6% of the width
            // passed a 35% target.
            float d = gunH / (2f * Mathf.Tan(half) * WeaponFrameFraction);
            // MEASURED, NOT GUESSED: the gate read 49.6% of the frame width on the run before this one, and the
            // target is 35%. Coverage falls roughly as 1/distance, so the distance is multiplied by 49.6/35.
            d *= CoverageDistanceScale;
            Debug.Log("FPARMS: distance x" + CoverageDistanceScale.ToString("F2")
                      + " from the measured coverage (49.6% of the frame width -> wanted 35%)");
            HandForward = Mathf.Clamp(d, 0.25f, 5f);
            if (AdsForward > HandForward) AdsForward = HandForward;
            PoseArms();
            PlaceHand();
            // THE WEAPON IS SEATED AFTER THE ARM IS FINAL. Everything above put the grip on the palm of the arm as
            // it was BEFORE this re-pose; the hand then rotated and carried the weapon with it, and the bore
            // midpoint ended 1.07 m below the eye with the whole viewmodel outside the camera's frustum - the
            // frame was empty. World space, so the accumulated bone scale cannot stretch the offset either.
            palmPoint = palmBone != null
                ? Vector3.Lerp(rightHand.position, palmBone.position, PalmBlend)
                : rightHand.position + rightHand.forward * 0.07f;
            weapon.position += palmPoint - gunGrip.position;
            weapon.position += weapon.forward * PalmBehindGrip + weapon.up * PalmBelowGrip;

            // THE WEAPON'S SIZE IS A WORLD SIZE, NOT A LOCAL ONE. It was scaled to 0.88 m against whatever the
            // parent chain happened to be at that moment, and the chain changed afterwards: measured, the muzzle
            // sat 1.00 m in front of the eye and the weapon covered 53% of the aiming frame. The world length is
            // what the player sees, so the world length is what is set, and the grip is re-seated after the
            // scale because a local scale scales around the weapon's own pivot.
            {
                var wbox = WeaponBounds();
                float longest = Mathf.Max(wbox.size.x, Mathf.Max(wbox.size.y, wbox.size.z));
                // ONE SCALE FOR THE PAIR, TAKEN FROM THE ARM. The weapon used to be 0.88 * ViewmodelScale,
                // but the arm is not at ViewmodelScale: it is normalised to a 0.09 m forearm first and then
                // multiplied by the viewmodel scale, so the arm ends up at 0.405 of a human and the weapon at
                // 0.36 of a rifle - a rifle 11% smaller than the hand holding it, which is what reads as a toy
                // in giant hands. The weapon's length is now 0.88 m times the arm's own scale, so the two are
                // one size and the grip relationship the artist authored is preserved.
                float armScale = Mathf.Max(0.0001f, soldier.transform.lossyScale.x);
                float wantLong = 0.88f * armScale;
                if (longest > 0.01f && Mathf.Abs(longest - wantLong) > 0.004f)
                {
                    float k = wantLong / longest;
                    weapon.localScale *= k;
                    weapon.position += palmPoint - gunGrip.position;
                    weapon.position += weapon.forward * PalmBehindGrip + weapon.up * PalmBelowGrip;
                    Debug.Log("FPARMS: weapon world length " + longest.ToString("F3") + " m -> " + wantLong.ToString("F3")
                            + " m (x" + k.ToString("F3") + "), grip re-seated on the palm");
                }
            }
            float frac = gunH / (2f * Mathf.Max(0.01f, HandForward) * Mathf.Tan(half));
            Debug.Log("FPARMS: weapon height " + gunH.ToString("F3") + " m, fov " + VmFov.ToString("F0")
                    + " -> hand at " + HandForward.ToString("F3") + " m for a " + (frac * 100f).ToString("F1")
                    + "% frame height (wanted " + (WeaponFrameFraction * 100f).ToString("F0") + "%)");
        }
        handToGrip = Vector3.Distance(palmPoint, gunGrip.position);
        wristToGrip = Vector3.Distance(rightHand.position, gunGrip.position);
        gripSource = palmBone != null ? "palm " + palmBone.name + " blend " + PalmBlend.ToString("F2") : "wrist + forward 0.07 m";
        if (PoseInCode)
        {
            PoseRightGrip();
            PoseSupportArm();
            CacheAimPose();
        }
        Debug.Log("FPARMS: weapon is a child of " + rightHand.name + ", grip on " + gripSource
            + ", palm to grip " + handToGrip.ToString("F3") + " m, wrist to grip " + wristToGrip.ToString("F3") + " m");
    }

    // how far this arm reaches from the shoulder to the wrist, in the model's own metres, measured on the
    // bones the rig actually poses. -1 when they are not bound yet, so the log never claims a number it
    // does not have.
    float ForearmReach()
    {
        var bones = aimPoseBones;
        if (bones == null || bones.Length < 3 || bones[0] == null || bones[2] == null) return -1f;
        float k = Mathf.Max(0.0001f, soldier.transform.lossyScale.x);
        return Vector3.Distance(bones[0].position, bones[2].position) / k;
    }

    // THE GAME DRIVES IT, NOT THE TEST SCENE'S TOUCH INPUT. In the game the look, the aim, the shot and the
    // reload are already decided by FpsGame. This rig must not read Input and must not write the camera's
    // rotation, or it fights the player for the camera every frame; it keeps only its own timer.
    public bool DriveFromGame = false;

    // the aim the player has, 0 at the hip and 1 down the sights
    public void SetAim01(float a)
    {
        aimed = a > 0.5f;
        aim = Mathf.Clamp01(a);
        if (cam != null) cam.fieldOfView = Mathf.Lerp(HipFov, AdsFov, aim);
        if (vmCam != null && aimPoseBones != null) vmCam.fieldOfView = Mathf.Lerp(VmFov, VmFovAds, aim);
        ApplyAimOffset();
    }

    // the shot's kick, on the sway that is already carrying the bob
    public void AddKick(float amount)
    {
        var s = GetComponentInChildren<WeaponSway>();
        if (s != null) s.AddRecoil(amount);
    }

    public void PlayShoot()
    {
        if (anim != null && anim.runtimeAnimatorController != null && anim.HasState(0, Animator.StringToHash("shoot")))
            anim.Play("shoot", 0, 0f);
    }

    public void PlayReload() { StartReload(); }

    void Update()
    {
        if (DriveFromGame)
        {
            if (reloading)
            {
                reloadT -= Time.deltaTime;
                if (reloadT <= 0f) reloading = false;
            }
            return;
        }
        if (Input.touchCount > 0)
        {
            var t = Input.GetTouch(0);
            if (t.phase == TouchPhase.Began)
            {
                lastPos = t.position;
                if (t.position.x > Screen.width * 0.5f) StartReload();
                else aimed = !aimed;
            }
            else if (t.phase == TouchPhase.Moved)
            {
                Vector2 d = (t.position - lastPos) / Screen.height;
                lastPos = t.position;
                look.y += d.x * 60f; look.x -= d.y * 60f;
                look.x = Mathf.Clamp(look.x, -30f, 30f);
            }
        }
        cam.transform.localRotation = Quaternion.Euler(look.x, look.y, 0f);
        aim = Mathf.MoveTowards(aim, aimed ? 1f : 0f, Time.deltaTime * 6f);
        cam.fieldOfView = Mathf.Lerp(HipFov, AdsFov, aim);
        if (vmCam != null && aimPoseBones != null) vmCam.fieldOfView = Mathf.Lerp(VmFov, VmFovAds, aim);
        ApplyAimOffset();

        if (reloading)
        {
            reloadT -= Time.deltaTime;
            if (reloadT <= 0f) { reloading = false; if (ready) anim.Play("idle", 0, 0f); }
        }
        if (Time.frameCount % 15 == 0) Report();
    }

    void StartReload()
    {
        if (!ready) return;
        reloading = true; reloadT = 1.6f;
        if (anim != null && anim.runtimeAnimatorController != null && anim.HasState(0, Animator.StringToHash("reload")))
            anim.Play("reload", 0, 0f);
    }

    void Report()
    {
        stateReport = "fov " + cam.fieldOfView.ToString("F0") + "  near " + cam.nearClipPlane.ToString("F2")
                    + "m  screen " + Screen.width + "x" + Screen.height;
        float px = -1f;
        if (gunMuzzle != null && gunGrip != null)
        {
            Vector3 a = cam.WorldToScreenPoint(gunMuzzle.position), b = cam.WorldToScreenPoint(gunGrip.position);
            if (a.z > 0f && b.z > 0f) px = Vector2.Distance(a, b);
        }
        float gw, gh; bool gok = ProjectBox(gunRenders, out gw, out gh);
        float hw, hh; bool hok = ProjectBox(soldierRenders, out hw, out hh);
        sizeReport = "GUN " + (gok ? Mathf.RoundToInt(gw) + "x" + Mathf.RoundToInt(gh) + " px " + Mathf.RoundToInt(gw / Screen.width * 100f) + "% wide" : "-")
                   + " | BODY " + (hok ? Mathf.RoundToInt(hw) + " px " + Mathf.RoundToInt(hw / Screen.width * 100f) + "% wide" : "-")
                   + " | muzzle-grip " + (px < 0f ? "-" : Mathf.RoundToInt(px) + " px");

        string parent = weapon != null && weapon.parent != null ? weapon.parent.name : "NULL";
        rigReport = "RIG weapon parent " + parent + "  palm-to-grip " + (handToGrip < 0f ? "na" : handToGrip.ToString("F3") + "m")
                  + "  wrist-to-grip " + (wristToGrip < 0f ? "na" : wristToGrip.ToString("F3") + "m")
                  + "  grip " + gripSource
                  + "  model scale " + modelScale.ToString("F3") + "  height " + modelHeight.ToString("F2") + "m";

        string st = "-";
        if (anim != null && anim.runtimeAnimatorController != null)
        {
            var inf = anim.GetCurrentAnimatorStateInfo(0);
            st = (inf.IsName("idle") ? "idle" : inf.IsName("shoot") ? "shoot" : inf.IsName("reload") ? "reload" : "?") + " " + inf.normalizedTime.ToString("F2");
        }
        animReport = "ANIM " + (anim != null ? (anim.runtimeAnimatorController != null ? anim.runtimeAnimatorController.name : "NO CONTROLLER") : "no animator")
                   + "  state " + st + "  avatar human " + (anim != null && anim.avatar != null && anim.avatar.isHuman);

        handReport = "HAND " + (rightHand != null ? rightHand.name + " " + rightHand.position.ToString("F2")
                   + " eye-space " + handToEye.ToString("F2") : "none")
                   + "  renders " + (soldierRenders == null ? 0 : soldierRenders.Length)
                   + "  gun renders " + (gunRenders == null ? 0 : gunRenders.Length);
    }

    bool ProjectBox(Renderer[] rs, out float w, out float h)
    {
        w = 0f; h = 0f;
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
            minX = Mathf.Min(minX, sp.x); maxX = Mathf.Max(maxX, sp.x);
            minY = Mathf.Min(minY, sp.y); maxY = Mathf.Max(maxY, sp.y);
        }
        if (used < 2) return false;
        w = Mathf.Max(0f, Mathf.Clamp(maxX, 0f, Screen.width) - Mathf.Clamp(minX, 0f, Screen.width));
        h = Mathf.Max(0f, Mathf.Clamp(maxY, 0f, Screen.height) - Mathf.Clamp(minY, 0f, Screen.height));
        return true;
    }

    Bounds WeaponBounds()
    {
        bool any = false; Bounds b = new Bounds();
        if (gunRenders != null)
            for (int i = 0; i < gunRenders.Length; i++)
            {
                var r = gunRenders[i];
                if (r == null || !r.enabled) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
        if (!any) b = new Bounds(weapon != null ? weapon.position : Vector3.zero, Vector3.one * 0.01f);
        return b;
    }

    static float LongestExtent(Bounds b, out int axis)
    {
        Vector3 s = b.size;
        if (s.x >= s.y && s.x >= s.z) { axis = 0; return s.x; }
        if (s.y >= s.z) { axis = 1; return s.y; }
        axis = 2; return s.z;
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

    void OnGUI()
    {
        var st = new GUIStyle(GUI.skin.label);
        st.fontSize = Mathf.Max(14, Screen.height / 40);
        st.normal.textColor = Color.white;
        float y = 10f, h = st.fontSize + 6f;
        GUI.Label(new Rect(10, y, Screen.width - 20, h), "BLACKOUT mixamo viewmodel", st); y += h * 1.2f;
        foreach (var line in new[] { stateReport, sizeReport, rigReport, animReport, handReport })
        {
            GUI.Label(new Rect(10, y, Screen.width - 20, h), line, st); y += h;
        }
        if (problems.Count > 0)
        {
            st.normal.textColor = new Color(1f, 0.45f, 0.35f);
            for (int i = 0; i < problems.Count; i++) { GUI.Label(new Rect(10, y, Screen.width - 20, h), "! " + problems[i], st); y += h; }
        }
        st.normal.textColor = new Color(1f, 0.9f, 0.6f);
        GUI.Label(new Rect(10, Screen.height - h * 2f, Screen.width - 20, h), "left half: aim   right half: reload   drag: look", st);
    }

    // THE WEAPON IS HELD, NOT GLUED. The clip carries the weapon's own motion; the lag behind a turn of the
    // head, the bob of a step and the kick of a shot are driven from the player's look and movement and applied
    // to the viewmodel root, so the arms and the weapon move together. The probe below drives it with numbers
    // instead of waiting for a frame, because an edit-mode smoke run has no Update loop: it proves the model
    // moves the weapon by the amount the code claims, which a still frame cannot.
    public WeaponSway Sway;
    public float WeaponLength = -1f;   // metres, longest axis of the weapon after its own scale is applied

    // THE PROPORTIONS, PRINTED BEFORE ANY FRAME. The risk in taking the character from one source and the
    // clips from another is that the pose is authored for different bones: a longer forearm, a narrower
    // shoulder, a hand that sits elsewhere, and the hands land somewhere the clip never intended. Unity's
    // humanoid retarget maps by proportion rather than by bone length, so the numbers below are what decides
    // whether this character can wear a Mixamo clip - a human forearm is 0.22-0.28 m, an upper arm 0.28-0.34 m,
    // a hand 0.17-0.20 m, shoulders 0.36-0.46 m across.
    void ReportProportions()
    {
        if (anim == null) return;
        // A CUT MESH HAS NO AVATAR. The arms mesh is built from the character's own vertices, so it has bones
        // and weights but no humanoid avatar - and asking it for one throws InvalidOperationException, which is
        // what took down the smoke, the capture and the build in one go. A name lookup is the only interface an
        // arms mesh has, and it is the same one the rig already uses to find the hand.
        bool human = anim.avatar != null && anim.avatar.isValid && anim.avatar.isHuman;
        if (!human)
        {
            Debug.Log("PROPORTIONS: the viewmodel has no humanoid avatar (it is a cut arms mesh), so the human bone lengths are measured by name");
            var ua = Bone(anim, HumanBodyBones.LeftUpperArm, "LeftArm");
            var fa = Bone(anim, HumanBodyBones.LeftLowerArm, "LeftForeArm");
            var hn = Bone(anim, HumanBodyBones.LeftHand, "LeftHand");
            float up2 = (ua && fa) ? Vector3.Distance(ua.position, fa.position) : -1f;
            float fo2 = (fa && hn) ? Vector3.Distance(fa.position, hn.position) : -1f;
            Debug.Log("PROPORTIONS: by name - upper arm " + up2.ToString("F3") + " m, forearm " + fo2.ToString("F3")
                      + " m, height " + modelHeight.ToString("F2") + " m");
            if (up2 > 0f && (up2 < 0.24f || up2 > 0.38f)) problems.Add("the upper arm measures " + up2.ToString("F3") + " m, outside the human range 0.24-0.38 m");
            if (fo2 > 0f && (fo2 < 0.18f || fo2 > 0.32f)) problems.Add("the forearm measures " + fo2.ToString("F3") + " m, outside the human range 0.18-0.32 m");
            return;
        }
        var lua = anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
        var lla = anim.GetBoneTransform(HumanBodyBones.LeftLowerArm);
        var lh = anim.GetBoneTransform(HumanBodyBones.LeftHand);
        var rua = anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
        var lul = anim.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
        var lll = anim.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
        float upper = (lua && lla) ? Vector3.Distance(lua.position, lla.position) : -1f;
        float fore = (lla && lh) ? Vector3.Distance(lla.position, lh.position) : -1f;
        float hand = (lh && anim.GetBoneTransform(HumanBodyBones.LeftMiddleProximal))
            ? Vector3.Distance(lh.position, anim.GetBoneTransform(HumanBodyBones.LeftMiddleProximal).position) * 2f : -1f;
        float shoulder = (lua && rua) ? Vector3.Distance(lua.position, rua.position) : -1f;
        float thigh = (lul && lll) ? Vector3.Distance(lul.position, lll.position) : -1f;
        float eyeY = cam != null ? cam.transform.position.y : 0f;
        Debug.Log("PROPORTIONS: character height " + modelHeight.ToString("F2") + " m (scaled x" + modelScale.ToString("F3")
                  + "), upper arm " + upper.ToString("F3") + " m, forearm " + fore.ToString("F3") + " m, hand "
                  + hand.ToString("F3") + " m, shoulders " + shoulder.ToString("F3") + " m, thigh " + thigh.ToString("F3")
                  + " m, eye " + eyeY.ToString("F2") + " m above the ground");
        if (upper > 0f && (upper < 0.24f || upper > 0.38f)) problems.Add("the upper arm measures " + upper.ToString("F3") + " m, outside the human range 0.24-0.38 m");
        if (fore > 0f && (fore < 0.18f || fore > 0.32f)) problems.Add("the forearm measures " + fore.ToString("F3") + " m, outside the human range 0.18-0.32 m");
        if (shoulder > 0f && (shoulder < 0.30f || shoulder > 0.52f)) problems.Add("the shoulders measure " + shoulder.ToString("F3") + " m, outside the human range 0.30-0.52 m");
    }

    void BuildSway()
    {
        ReportProportions();
        if (soldier == null)
        {
            // This used to fire while the viewmodel itself had failed earlier, and read as a separate fault.
            // Naming the earlier failure is what makes it actionable.
            problems.Add("no viewmodel root to sway: the viewmodel did not build (" + (problems.Count > 0 ? problems[0] : "no earlier problem reported") + ")");
            return;
        }
        Sway = soldier.GetComponent<WeaponSway>();
        if (Sway == null) Sway = soldier.AddComponent<WeaponSway>();
        Sway.Eye = cam != null ? cam.transform : null;

        Vector3 p0 = Sway.PositionOffset;
        Sway.Simulate(0.25f, 0.35f, 0f, 0f, 0f);              // a quarter second of turning right at ~80 deg/s
        Vector3 p1 = Sway.PositionOffset;
        Sway.Simulate(0.5f, 0f, 0f, 1.6f, 0f);                // half a second of walking at 1.6 m/s
        Vector3 p2 = Sway.PositionOffset;
        float walked = Sway.DistanceWalked;
        Sway.Simulate(1f / 60f, 0f, 0f, 0f, 1f);              // one shot
        Vector3 p3 = Sway.PositionOffset;
        Debug.Log("SWAY: look lag " + p1.ToString("F4") + " m, walking bob " + (p2 - p1).ToString("F4")
                  + " m after " + walked.ToString("F2") + " m walked, recoil " + (p3 - p2).ToString("F4") + " m");
        if ((p1 - p0).magnitude < 1e-4f) problems.Add("the sway did not move the weapon when the look turned");
        if (Mathf.Abs(walked - 0.8f) > 0.05f) problems.Add("the bob walked " + walked.ToString("F2") + " m in half a second at 1.6 m/s");
    }


    // WHAT IS ACTUALLY IN THE SCENE, AT THE MOMENT OF THE SHOT. Three runs reported the same 49.2% and the
    // frames looked the same, so a number I set is being overwritten by something else and guessing which is
    // wasteful. This prints the values that decide the picture, and who could have written them last.
    public void DumpState(string when)
    {
        string pos = soldier != null ? soldier.transform.localPosition.ToString("F3") : "none";
        string scl = soldier != null ? soldier.transform.localScale.ToString("F3") : "none";
        string wp = weapon != null ? weapon.localPosition.ToString("F3") : "none";
        string wr = weapon != null ? weapon.localEulerAngles.ToString("F1") : "none";
        string fov = vmCam != null ? vmCam.fieldOfView.ToString("F1") : "none";
        string sight = "none";
        if (gunGrip != null && gunMuzzle != null && cam != null)
        {
            Vector3 barrel = gunMuzzle.position - gunGrip.position;
            float ang = barrel.sqrMagnitude > 1e-6f ? Vector3.Angle(barrel.normalized, cam.transform.forward) : -1f;
            Vector3 mid = Vector3.Lerp(gunGrip.position, gunMuzzle.position, 0.5f);
            // the frame position by the camera's own projection, done here so this file never references the
            // editor-only check script (a runtime class cannot, and the player build would fail).
            Vector3 me = cam.transform.InverseTransformPoint(mid);
            float halfH = Mathf.Max(0.001f, me.z) * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float halfW = halfH * TargetAspect;
            float vx = 0.5f + 0.5f * me.x / halfW, vy = 0.5f + 0.5f * me.y / halfH;
            sight = "barrel-vs-view " + ang.ToString("F1") + " deg, bore midpoint at " + vx.ToString("F2") + "," + vy.ToString("F2")
                  + " of the frame, depth " + me.z.ToString("F2") + " m";
            // WHERE EVERY PIECE ACTUALLY IS, in camera space, in metres. "The bore is 1 m below the eye" is a
            // symptom; these four points say which of them moved.
            if (rightHand != null && gunGrip != null && gunMuzzle != null && weapon != null)
            {
                Vector3 h = cam.transform.InverseTransformPoint(rightHand.position);
                Vector3 g = cam.transform.InverseTransformPoint(gunGrip.position);
                Vector3 mz = cam.transform.InverseTransformPoint(gunMuzzle.position);
                Vector3 w = cam.transform.InverseTransformPoint(weapon.position);
                sight += " | hand " + h.ToString("F3") + " grip " + g.ToString("F3") + " muzzle " + mz.ToString("F3")
                        + " weaponRoot " + w.ToString("F3") + " | handScale " + rightHand.lossyScale.ToString("F3")
                        + " weaponLocalScale " + weapon.localScale.ToString("F3")
                        + " weaponLocalPos " + weapon.localPosition.ToString("F3");
                if (aimPoseBones != null)
                {
                    Vector3 shoulder = cam.transform.InverseTransformPoint(aimPoseBones[0].position);
                    Vector3 elbow = cam.transform.InverseTransformPoint(aimPoseBones[1].position);
                    sight += " | right shoulder " + shoulder.ToString("F3") + " elbow " + elbow.ToString("F3")
                        + " | elbow angle " + Vector3.Angle(shoulder - elbow, h - elbow).ToString("F1") + " deg"
                        + " | forearm vs sight " + Vector3.Angle(h - elbow, Vector3.forward).ToString("F1") + " deg";
                    Vector3 rear = cam.transform.InverseTransformPoint(weapon.TransformPoint(VmRearNotch));
                    Vector3 front = cam.transform.InverseTransformPoint(weapon.TransformPoint(VmFrontPost));
                    sight += " | modeled rear sight " + rear.ToString("F3")
                        + " front sight " + front.ToString("F3") + " in camera metres"
                        + " | sight target Y " + VmSightTargetY.ToString("F3") + " m, configured roll "
                        + AdsRoll.ToString("F1") + " deg";
                }
                var midKnuckle = characterArms ? PalmBone(anim, "R") : null;
                if (midKnuckle != null)
                {
                    Vector3 palmWorld = Vector3.Lerp(rightHand.position, midKnuckle.position, PalmBlend);
                    Vector3 palm = cam.transform.InverseTransformPoint(palmWorld);
                    sight += " | palm " + palm.ToString("F3") + " socket minus palm " + (g - palm).ToString("F3")
                        + " | eye distance socket minus palm " + (g.magnitude - palm.magnitude).ToString("F3") + " m";
                }
            }
        }
        Debug.Log("STATE " + when + ": soldier scale " + scl + " pos " + pos + " | weapon localPos " + wp
                  + " localRot " + wr + " | vmCam fov " + fov + " | wanted scale " + ViewmodelScale.ToString("F2")
                  + " offset " + ViewmodelOffset.ToString("F2") + " | " + sight);
    }

    // WHO IS ACTUALLY DRAWN. Three frames came back byte-identical across three commits and I read that as a
    // stale file. It was not stale - none of those three commits changed a single geometry value - but the doubt
    // cost a run and an argument, so the shot now prints the object graph the renderer sees, by instance ID, at
    // the moment of the shot: which camera draws the viewmodel, whether each renderer is on a layer that camera
    // admits and inside its frustum, how far in front of it the renderer starts, and after the render whether it
    // was actually drawn.
    public void DumpScene(string when)
    {
        var log = new StringBuilder();
        var vc = ViewCamera;
        log.AppendLine("SCENE " + when + " ----");

        foreach (var c in SceneObjects<Camera>())
        {
            log.AppendLine("SCENE cam \"" + ObjPath(c.transform) + "\" id " + c.GetInstanceID()
                + (c == cam ? " WORLD" : "") + (c == vmCam ? " VIEWMODEL" : "")
                + " enabled=" + c.enabled + " active=" + c.gameObject.activeInHierarchy
                + " fov=" + c.fieldOfView.ToString("F1") + " near=" + c.nearClipPlane.ToString("F3")
                + " depth=" + c.depth + " mask=0x" + c.cullingMask.ToString("X8")
                + " rt=" + (c.targetTexture != null ? c.targetTexture.width + "x" + c.targetTexture.height : "SCREEN")
                + " pos=" + c.transform.position.ToString("F3"));
        }

        log.AppendLine("SCENE configured: soldier id " + (soldier != null ? soldier.GetInstanceID().ToString() : "none")
            + " | weapon id " + (weapon != null ? weapon.gameObject.GetInstanceID().ToString() : "none")
            + " | rightHand id " + (rightHand != null ? rightHand.gameObject.GetInstanceID().ToString() : "none"));
        log.AppendLine("SCENE configured renderers: soldier [" + Ids(soldierRenders) + "] weapon [" + Ids(gunRenders) + "]");

        if (vc == null) { Debug.Log(log.ToString()); return; }

        var planes = GeometryUtility.CalculateFrustumPlanes(vc);
        int total = 0, inMask = 0, drawn = 0;
        foreach (var r in SceneObjects<Renderer>())
        {
            total++;
            bool mask = (vc.cullingMask & (1 << r.gameObject.layer)) != 0;
            bool frustum = GeometryUtility.TestPlanesAABB(planes, r.bounds);
            bool vis = r.enabled && r.gameObject.activeInHierarchy && mask && frustum;
            if (mask) inMask++;
            if (vis) drawn++;
            // the street is on the world camera's layer and the viewmodel camera cannot see it: one line for the
            // lot, so the viewmodel lines are the ones a person reads.
            if (!mask) continue;
            Vector3 rel = r.bounds.center - vc.transform.position;
            float fwd = Vector3.Dot(rel, vc.transform.forward);
            log.AppendLine("SCENE  r \"" + ObjPath(r.transform) + "\" id " + r.GetInstanceID() + " " + r.GetType().Name
                + " layer=" + r.gameObject.layer + " inFrustum=" + frustum + " enabled=" + r.enabled
                + " active=" + r.gameObject.activeInHierarchy + " drawn=" + vis
                + " worldScale=" + r.transform.lossyScale.ToString("F3")
                + " centreFwd=" + fwd.ToString("F3") + " nearestEdge=" + (fwd - r.bounds.extents.magnitude).ToString("F3")
                + " size=" + r.bounds.size.ToString("F3"));
        }
        log.AppendLine("SCENE renderers in scene " + total + ", on the viewmodel layer " + inMask
            + ", drawn by the viewmodel camera " + drawn);
        Debug.Log(log.ToString());
    }

    // AFTER the render, the only question that matters: did the renderer draw anything. isVisible is set by the
    // renderer pass, so it is meaningless before one has run.
    public static void DumpVisible(string label)
    {
        foreach (var nm in new[] { "FP_Soldier", "FP_Weapon" })
        {
            var g = GameObject.Find(nm);
            if (g == null) { Debug.Log("SCENE after " + label + ": no object named " + nm); continue; }
            var rs = g.GetComponentsInChildren<Renderer>(true);
            int vis = 0;
            foreach (var r in rs) if (r != null && r.isVisible) vis++;
            Debug.Log("SCENE after " + label + ": " + nm + " id " + g.GetInstanceID() + " " + vis + "/" + rs.Length
                      + " renderers isVisible after the render");
        }
    }

    // Scene objects only: Resources.FindObjectsOfTypeAll also returns assets and prefabs, whose scene is invalid.
    static List<T> SceneObjects<T>() where T : Component
    {
        var list = new List<T>();
        foreach (var o in Resources.FindObjectsOfTypeAll<T>())
        {
            if (o == null || o.gameObject == null) continue;
            if (!o.gameObject.scene.IsValid()) continue;
            list.Add(o);
        }
        return list;
    }

    static string ObjPath(Transform t)
    {
        var names = new List<string>();
        for (var c = t; c != null; c = c.parent) names.Add(c.name);
        var sb = new StringBuilder();
        for (int i = names.Count - 1; i >= 0; i--) { sb.Append(names[i]); if (i > 0) sb.Append('/'); }
        return sb.ToString();
    }

    static string Ids(Renderer[] rs)
    {
        if (rs == null) return "none";
        var sb = new StringBuilder();
        foreach (var r in rs)
        {
            if (r == null) continue;
            if (sb.Length > 0) sb.Append(',');
            sb.Append(r.GetInstanceID());
        }
        return sb.Length == 0 ? "none" : sb.ToString();
    }

    // THE SHOULDER GOES NEXT TO THE LENS. A cut arm keeps the skeleton's positions, so it arrives with its
    // shoulder 1.2 m above the origin while the camera is at the origin: an IK target in front of the eye was
    // then further away than the arm can reach, the solve stopped short, and the weapon left the frame. Called
    // after every scale has been applied, because the shoulder's offset from the root is measured in the
    // hierarchy's own units and shrinks with it.
    void AnchorShoulder()
    {
        if (!ArmsOnly || !characterArms || soldier == null || anim == null) return;
        var shoulder = Bone(anim, HumanBodyBones.RightUpperArm, "UpperArm.R");
        if (shoulder == null) { problems.Add("the cut arms have no right upper arm bone, so the arm cannot be anchored at the shoulder"); return; }
        Vector3 shLocal = soldier.transform.InverseTransformPoint(shoulder.position);
        Vector3 scaled = Vector3.Scale(shLocal, soldier.transform.localScale);
        soldier.transform.localPosition = -scaled + new Vector3(0.10f, -0.06f, -0.05f);
        Debug.Log("FPARMS: arms anchored by the right shoulder, which was " + scaled.ToString("F3")
                + " m from the model origin at scale " + soldier.transform.localScale.x.ToString("F3")
                + "; shoulder now at " + cam.transform.InverseTransformPoint(shoulder.position).ToString("F3") + " in camera space");
    }
}
