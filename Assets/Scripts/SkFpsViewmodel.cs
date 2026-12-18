using UnityEngine;
using UnityEngine.Animations.Rigging;

// THE NEW FIRST-PERSON PAIR. Two separate files from Sketchfab: the arms (a real two-bone chain per
// side: Arm_1 = upper, Arm_2 = forearm, Hand_1 = hand) and the AKM as its own object. That split is
// exactly what his WeaponGrip and HandWeaponLinker assume, so the weapon sits under the camera on a
// holder of its own and the hands are pulled onto the weapon's two grip points.
//
// Nothing here measures a mount the way the ACR code did. There is no axis diagnostic, no sight anchor
// and no pose fixup: the weapon is placed once, in the camera's own frame, and the hands go where the
// grips are. If a number in here turns out wrong it is a camera-relative offset, not a correction
// stacked on a correction.
//
// THE SOLVE IS OURS, NOT THE PACKAGE'S. Three runs were spent on Animation Rigging's own machinery:
// 1.3.0 has no Rig.AddConstraint (reflection got past that) and no RigBuilder.RigLayer (reflection got
// past that too), and the rig only ever evaluates behind an Animator component that these arms do not
// have. So the TwoBoneIKConstraint objects stay only because HandWeaponLinker's fields are typed as
// them: his component writes the target and the weight, and SkTwoBoneSolve below does the arithmetic
// the package would have done. No Animator, no Rig, no RigBuilder, nothing that can silently not run.
public class SkFpsViewmodel : MonoBehaviour
{
    public string ArmsPath = "Sketchfab/AkmViewmodel/arms";
    // an empty controller, built by the editor pass: his component reads the Animator's parameter list
    public RuntimeAnimatorController AnimatorController;
    public string RiflePath = "Sketchfab/AkmViewmodel/akm_rifle";

    // the weapon's place in the camera's frame, in metres, before the game-feel layer moves it
    public Vector3 HipOffset = new Vector3(0.09f, -0.13f, 0.42f);
    public float RifleLength = 0.88f;          // a real AKM, muzzle to stock
    public float RightGripFromRear = 0.30f;    // fraction of the rifle's length, trigger hand
    public float LeftGripFromRear = 0.62f;     // fraction, support hand on the handguard
    public float GripDrop = 0.055f;            // metres below the bore line

    // THE ARMS ARE SCALED TO A PERSON, NOT TRUSTED AS EXPORTED. The Sketchfab file arrives at whatever
    // scale its author used, and the arm chain is the one length in the frame that has a known truth:
    // shoulder to hand on an adult is about 0.62 m. The reach is measured, the root scaled to it, and
    // both numbers are logged so the next frame is checked against a measurement.
    public float ArmReach = 0.62f;
    // how far the fingers close on the grip, 0 keeps the exported pose, 1 closes them onto the palm
    public float FingerCurl = 1f;
    // WHERE THE ARMS COME FROM. A first person arm rig enters the frame from below, not from the sides:
    // the two shoulders are placed by their midpoint, 42 cm under the eye and a little behind it, so both
    // arms sweep up into the picture. Placing only the right shoulder left the left one 40 cm off to the
    // right of the camera, which is why the left arm was never in a frame.
    // A SHOULDER IS NOT HALF A METRE UNDER THE EYE. The first placement put the pair 42 cm down, which is
    // where the arms ENTER the picture, not where they attach; the joint is about 20 cm below the eye and
    // 10 cm behind it, and the arms then rise into the bottom of the frame from further down.
    public Vector3 ShoulderCentre = new Vector3(0f, -0.22f, -0.10f);
    // THE PAIR SITS WHERE THE ARMS OF A PERSON ACTUALLY SIT. Measured at 0.207 m from the lens the drawn arms
    // are 0.451 m tall and 0.879 m wide while a 65 degree lens shows 0.264 m of height at that distance,
    // so the arm crosses the whole near field and the forearm fills the frame. Nothing is scaled wrongly -
    // the arms root is 1.167, every ancestor is 1.000, and the centimetre mesh is compensated by the 116.7
    // on the armature. The fault is distance. This one number pushes the arms and the weapon out together,
    // so the hands stay on the grips, and at 0.40 m the same arms cover about 60 percent of the frame
    // height instead of 180. It is applied in exactly two places and the log prints both.
    public float PairForward = 0.40f;
    // where each elbow is asked to point (right, down, forward), in the camera's frame
    public Vector3 RightElbowHint = new Vector3(0.30f, -0.58f, 0.03f);
    public Vector3 LeftElbowHint = new Vector3(-0.33f, -0.58f, 0.08f);

    // THE HOLD, NOT A MOUNT. The first frame read as the weapon sitting at eye level, dead centre, stock
    // left and muzzle off the right edge. A first-person hold tucks the stock toward the bottom right,
    // keeps the receiver low, and runs the barrel up and slightly left, with about a third of the weapon
    // in frame. That is a rotation on the holder plus a placement measured in the camera's own frame.
    // Main read the wide still as the muzzle leaving the right edge, while the portrait still read
    // correctly: the same placement looks different because the wide frame crops the top and bottom and
    // squeezes the horizontal. The weapon is brought nearer the centre line, yawed further toward it and
    // pushed a little further forward, which is what the landscape frame needs.
    // THE HOLD CONVERGES. With the weapon yawed away from the centre line the muzzle drifts right as it
    // goes forward, which is fine in a narrow portrait frame and puts the barrel across the corner in a
    // wide one. Main read that difference as a placement problem, and the honest fix is to make the barrel
    // come back toward the centre as it goes forward, so the same placement reads in both frames.
    // THE HOLD IS NOW SET FOR A TRUE 9:16 FRAME. Until this run every still was the game projection
    // squeezed into the file shape, so the weapon looked reasonable in a picture that was not the phone
    // frame. At the real portrait aspect a 65 degree vertical field of view leaves about 30 degrees
    // across, and the weapon that filled a sixth of the distorted frame fills most of the honest one. It
    // is pushed forward so the whole rifle sits in front of the lens instead of beside it.
    public Vector3 HoldEuler = new Vector3(-4f, 7f, 7f);
    public float StockBehind = -0.02f;  // how far behind the camera plane the stock sits (negative: in front)
    public float BoreBelowEye = 0.20f;  // how far below the camera axis the bore line sits
    public float BoreRight = 0.09f;     // how far right of the camera axis the weapon sits

    // THE HAND'S OWN ORIENTATION. A bone at the right place with its exported rotation still reads as a
    // floating open hand, so the hand bone is turned to the weapon's own frame plus a per-side offset.
    // These two are the knobs the next frame is tuned with, and both are logged.
    public Vector3 HandOffsetR = new Vector3(0f, 0f, 0f);
    public Vector3 HandOffsetL = new Vector3(0f, 0f, 0f);

    public Transform Root { get; private set; }
    public Transform Weapon { get; private set; }
    public WeaponGrip Grip { get; private set; }
    public HandWeaponLinker Linker { get; private set; }
    public string Report { get; private set; } = "sk vm: not built";
    public bool Ready { get; private set; }

    Camera cam;
    public bool MuzzleForward { get; private set; } = true;
    // set by the game when it builds this itself, so the probe below runs only in a real game boot and
    // never in the capture pass, which takes its own measurements
    public bool GameProbe;
    // THE PAIR IS PINNED TO THE CAMERA. The game and the capture pass disagreed: same field of view (65 in
    // both), same scales (arms 1.167, weapon 0.767), but in the game the rifle's own box came back rotated
    // in the camera's frame - x span 0.52 against the capture's 0.16, z span 0.77 against 0.885 - which is
    // a rotation applied to the pair after it was built, not a scale or a field of view difference. The
    // pose this class computed is therefore re-asserted every frame, so whoever else turns the viewmodel
    // cannot leave the hold somewhere else.
    public bool HoldLock = true;
    Vector3 holdPos;
    Quaternion holdRot = Quaternion.identity;
    Quaternion weaponLocalRot = Quaternion.identity;
    Vector3 BarrelDir = Vector3.forward;
    Vector3 buildLocalBox;
    int buildRenderers, buildChildren;
    Transform armsRoot;
    Transform handR, handL;
    TwoBoneIKConstraint rightIK, leftIK;
    Transform rightTarget, leftTarget;

    public bool Build(Camera camera)
    {
        cam = camera;
        if (cam == null) { Report = "sk vm: no camera"; Debug.Log("SHOTS: " + Report); return false; }

        var armsPrefab = Resources.Load<GameObject>(ArmsPath);
        var riflePrefab = Resources.Load<GameObject>(RiflePath);
        if (armsPrefab == null) { Report = "sk vm: arms missing at Resources/" + ArmsPath; Debug.Log("SHOTS: " + Report); return false; }
        if (riflePrefab == null) { Report = "sk vm: rifle missing at Resources/" + RiflePath; Debug.Log("SHOTS: " + Report); return false; }

        Root = new GameObject("SkViewmodel").transform;
        Root.SetParent(cam.transform, false);
        Root.localPosition = Vector3.zero;
        Root.localRotation = Quaternion.identity;

        // the weapon, on its own holder under the camera, which is what his linker documents
        var holder = new GameObject("WeaponHolder").transform;
        holder.SetParent(Root, false);
        holder.localPosition = HipOffset;
        holder.localRotation = Quaternion.identity;

        var rifle = Instantiate(riflePrefab, holder, false);
        rifle.name = "AKM";
        Weapon = rifle.transform;
        FitAndOrient(Weapon, RifleLength);
        BuildGrips(Weapon);
        // THE MUZZLE GOES DOWN THE CAMERA, NOT THE STOCK. The fit aligns the longest axis, and the box
        // cannot say which end is which; the stock node can. If the model came in backwards the weapon is
        // turned round here, once, and the log says which happened.
        if (!MuzzleForward)
        {
            Weapon.rotation = Quaternion.AngleAxis(180f, cam.transform.up) * Weapon.rotation;
            Debug.Log("SHOTS: sk vm rifle was backwards, turned round to put the muzzle forward");
        }
        PlaceInView(holder);
        holdPos = holder.localPosition;
        holdRot = holder.localRotation;
        weaponLocalRot = Weapon.localRotation;
        // THE RIFLE AS BUILT, RECORDED SO THE GAME CAN BE COMPARED WITH IT LATER. The local box cannot be
        // changed by any rotation of the root, so if the game shows a different local box then something
        // inside the rifle moved, and the count says whether something was added to it.
        buildLocalBox = LocalBounds(Weapon).size;
        buildRenderers = Weapon.GetComponentsInChildren<Renderer>(true).Length;
        buildChildren = Weapon.GetComponentsInChildren<Transform>(true).Length;
        Debug.Log("SHOTS: sk vm rifle as built local " + buildLocalBox.ToString("F3")
                  + " renderers " + buildRenderers + " transforms " + buildChildren);
        // and the staged probe on the same object, so the frame that shows it wrong also says which writer
        // moved it: after Update, after the Animator, or at the end of LateUpdate
        try { ViewmodelStages.Attach(Weapon, 120); }
        catch (System.Exception e) { Debug.LogWarning("SHOTS: stages attach failed " + e.Message); }

        // the arms, beside it under the camera
        var arms = Instantiate(armsPrefab, Root, false);
        arms.name = "Arms";
        // THE ARMS ARE NOT CULLED FOR BEING OFF SCREEN. A skinned mesh is culled against the bounds it was
        // imported with, and those bounds belong to the pose the model was exported in, not to the pose the
        // solve puts it in. With the hands on the grips at residual 0.000 and no arm anywhere in the frame,
        // a culled renderer is the first thing to rule out, and this rules it out in one line.
        int skinned = 0;
        foreach (var r in arms.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (r == null) continue;
            r.updateWhenOffscreen = true;
            skinned++;
        }
        Debug.Log("SHOTS: sk vm arms skinned renderers " + skinned + " set to draw when off screen");
        armsRoot = arms.transform;
        armsRoot.localPosition = Vector3.zero;
        armsRoot.localRotation = Quaternion.identity;

        bool rig = BuildRig(arms);
        Ready = rig;
        if (!rig) { Report = "sk vm: " + (Report.StartsWith("sk vm:") ? Report.Substring(7) : Report); return false; }

        HideTheOldViewmodel(cam);

        Report = "sk vm: built rifle " + RifleLength.ToString("F2") + "m"
               + " grips R" + Grip.gripRight.localPosition.ToString("F3")
               + " L" + Grip.gripLeft.localPosition.ToString("F3");
        Debug.Log("SHOTS: " + Report);
        return true;
    }

    // ONE PLACEMENT, MEASURED OFF THE MESH. The rifle's longest local axis is its barrel; it is rotated
    // so that axis points down the camera's forward, then scaled so the whole thing is a real AKM's
    // length. Both numbers are logged, so the next frame is checked against them and not against a guess.
    void FitAndOrient(Transform t, float targetLength)
    {
        // THE AXIS IS CHOSEN IN THE OBJECT'S OWN FRAME, NOT IN THE WORLD. The last run measured the world
        // box, picked the longest world axis and then transformed the matching LOCAL axis - two different
        // frames, and on an FBX whose importer has already rotated the root they are not the same axis.
        // The rifle came out lying across the camera instead of pointing down it, and the numbers said so:
        // x -0.355..0.535, z -0.160..0.025 for a weapon that should be long in z.
        Bounds b = LocalBounds(t);
        Vector3 size = b.size;
        int longest = 0;
        if (size.y > size[longest]) longest = 1;
        if (size.z > size[longest]) longest = 2;
        Vector3 axis = Vector3.zero;
        axis[longest] = 1f;
        float measured = size[longest];
        float k = measured > 1e-4f ? targetLength / measured : 1f;
        Vector3 eulerWas = t.localEulerAngles;
        t.localScale *= k;

        // point that axis down the barrel line the camera looks along
        Vector3 worldAxis = t.TransformDirection(axis);
        Vector3 want = cam.transform.forward;
        Quaternion fix = Quaternion.FromToRotation(worldAxis, want);
        t.rotation = fix * t.rotation;

        Debug.Log("SHOTS: sk vm rifle local axis " + axis + " measured " + measured.ToString("F3")
                  + " scale " + k.ToString("F3") + " local bounds " + size.ToString("F3")
                  + " root euler was " + eulerWas.ToString("F1")
                  + " now " + t.localEulerAngles.ToString("F1"));
    }

    void BuildGrips(Transform weapon)
    {
        Bounds b = LocalBounds(weapon);
        Vector3 localMin = b.min;
        Vector3 localMax = b.max;
        Vector3 ext = localMax - localMin;
        float len = Mathf.Max(ext.x, Mathf.Max(ext.y, ext.z));
        // the barrel runs along whichever local axis the fit chose; work in that axis
        int axis = 0;
        if (ext.y > ext[axis]) axis = 1;
        if (ext.z > ext[axis]) axis = 2;

        Grip = weapon.GetComponent<WeaponGrip>();
        if (Grip == null) Grip = weapon.gameObject.AddComponent<WeaponGrip>();

        // THE FILE NAMES ITS OWN PARTS, SO THE GRIPS COME FROM THE MODEL. The last log printed the AKM
        // children: Base_body, Base_stok_details, Bolt, Fire switch, Trigger. A trigger node is the exact
        // place a trigger hand belongs, and the stock node gives the direction the barrel runs, which is
        // also the only honest way to know which end of the box is the muzzle.
        Transform trigger = FindIn(weapon, "Trigger");
        Transform stock = FindIn(weapon, "Base_stok_details");
        Debug.Log("SHOTS: sk vm nodes trigger " + (trigger != null ? trigger.localPosition.ToString("F4") : "not found")
                  + " stock " + (stock != null ? stock.localPosition.ToString("F4") : "not found")
                  + " axis " + axis + " ext " + ext.ToString("F4"));
        int up = 0;
        for (int i = 1; i < 3; i++) if (i != axis && ext[i] < ext[up]) up = i;
        if (up == axis) up = (axis + 1) % 3;
        Vector3 dir = Vector3.zero; dir[axis] = 1f;
        bool fromNodes = false;
        if (trigger != null)
        {
            // THE TRIGGER SAYS WHICH END IS THE MUZZLE, AND IT DOES NOT NEED THE STOCK TO DO IT. The trigger
            // sits near the stock end of a rifle, so the barrel runs away from it along the long axis. The
            // first attempt asked for the stock node as well and gave up when the two positions were nearly
            // the same point; one node and a fraction along the box is enough.
            float frac = ext[axis] > 1e-5f ? (trigger.localPosition[axis] - localMin[axis]) / ext[axis] : 0.5f;
            bool muzzleAtMax = frac < 0.5f;
            dir = Vector3.zero;
            dir[axis] = muzzleAtMax ? 1f : -1f;
            fromNodes = true;
            Debug.Log("SHOTS: sk vm trigger at " + frac.ToString("F3") + " of the length, muzzle at "
                      + (muzzleAtMax ? "the max end" : "the min end"));
        }
        // which end is the muzzle, in the weapon's own frame
        Vector3 dirWorld = weapon.TransformDirection(dir);
        MuzzleForward = Vector3.Dot(dirWorld, cam.transform.forward) >= 0f;
        if (!MuzzleForward) { dir = -dir; dirWorld = -dirWorld; }
        BarrelDir = dir;

        if (fromNodes)
        {
            // DOWN IS DOWN ON SCREEN. The weapon's local axes are the model author's, so the few centimetres
            // that put the hand under the trigger are taken from the camera's own down, brought into the
            // weapon's frame.
            Vector3 downLocal = weapon.InverseTransformDirection(-cam.transform.up);
            Grip.gripRight = NodeGrip(weapon, "GripRight", trigger.localPosition + downLocal * 0.045f);
            // the support hand goes up the handguard from the trigger, toward the muzzle
            Vector3 rear = Vector3.zero;
            for (int i = 0; i < 3; i++) rear[i] = dir[i] > 0f ? localMin[i] : localMax[i];
            // THE SUPPORT HAND IS NOT AT ARM STRETCH. 34 percent of the length ahead of the trigger put it
            // 0.79 m from the eye, which a 0.62 m arm cannot reach from a shoulder behind the lens - that was
            // the 0.087 residual. 22 percent puts it where a hand actually goes on a handguard.
            Vector3 left = trigger.localPosition + dir * (len * 0.22f);
            left += downLocal * 0.035f;
            Grip.gripLeft = NodeGrip(weapon, "GripLeft", left);
            Debug.Log("SHOTS: sk vm grips from the model trigger " + trigger.localPosition.ToString("F3")
                      + " barrel dir " + dir.ToString("F3") + " muzzle forward " + MuzzleForward
                      + " right " + Grip.gripRight.localPosition.ToString("F3")
                      + " left " + Grip.gripLeft.localPosition.ToString("F3"));
        }
        else
        {
            Grip.gripRight = GripPoint(weapon, "GripRight", axis, localMin, ext, len, RightGripFromRear);
            Grip.gripLeft = GripPoint(weapon, "GripLeft", axis, localMin, ext, len, LeftGripFromRear);
            Debug.Log("SHOTS: sk vm grips from the box, no Trigger or stock node found");
        }
        Grip.gripPose = 0;
        // IF THE FILE CARRIES A GRIP OR MAGAZINE NODE, IT BEATS ANY MEASUREMENT. The names are printed so
        // the next run can use one instead of a fraction of a box.
        string names = "";
        foreach (var t in weapon.GetComponentsInChildren<Transform>(true))
            if (t != weapon && names.Length < 220) names += t.name + " ";
        Debug.Log("SHOTS: sk vm akm children " + names);
    }

    static Vector3 LocalAxis(int i, float v)
    {
        Vector3 a = Vector3.zero; a[i] = v; return a;
    }

    Transform[] Fingers(bool right)
    {
        var list = new System.Collections.Generic.List<Transform>();
        string suffix = right ? ".r" : ".l";
        foreach (var t in armsRoot.GetComponentsInChildren<Transform>(true))
        {
            string n = t.name.ToLowerInvariant();
            if (!n.StartsWith("finger")) continue;
            if (!n.EndsWith(suffix) && !n.EndsWith(suffix.Replace(".", "_"))) continue;
            list.Add(t);
        }
        return list.ToArray();
    }

    static Transform FindIn(Transform root, string name)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t != root && t.name.ToLowerInvariant() == name.ToLowerInvariant()) return t;
        return null;
    }

    Transform NodeGrip(Transform weapon, string name, Vector3 localPos)
    {
        var t = new GameObject(name).transform;
        t.SetParent(weapon, false);
        t.localPosition = localPos;
        t.localRotation = Quaternion.identity;
        return t;
    }

    Transform GripPoint(Transform weapon, string name, int axis, Vector3 localMin, Vector3 ext, float len, float fromRear)
    {
        var t = new GameObject(name).transform;
        t.SetParent(weapon, false);
        Vector3 p = Vector3.zero;
        p[axis] = localMin[axis] + ext[axis] * fromRear;
        // A HAND WRAPS THE WEAPON FROM UNDERNEATH, IT DOES NOT SIT INSIDE IT. The first grips were a third
        // of the way down the box, which put the hand bones inside the receiver; the left hand was behind
        // the weapon geometry and never appeared in the frame at all. The point is now just below the
        // lowest surface, so the hand closes around the underside.
        int up = 0;
        for (int i = 1; i < 3; i++) if (i != axis && ext[i] < ext[up]) up = i;
        if (up == axis) up = (axis + 1) % 3;
        p[up] = localMin[up] - ext[up] * 0.12f;
        t.localPosition = p;
        t.localRotation = Quaternion.identity;
        return t;
    }

    // The holder is rotated into the hold, then slid in the camera's own frame until the stock is behind
    // the eye, the bore is below it and the weapon sits right of centre. Both the shift and the result are
    // logged, so the next frame is compared to numbers rather than to an opinion about a picture.
    void PlaceInView(Transform holder)
    {
        holder.localRotation = Quaternion.Euler(HoldEuler);
        Bounds b = WorldBounds(Weapon);
        Vector3 lo = Root.InverseTransformPoint(b.min);
        Vector3 hi = Root.InverseTransformPoint(b.max);
        Vector3 center = (lo + hi) * 0.5f;
        float zMin = Mathf.Min(lo.z, hi.z);
        Vector3 shift = new Vector3(BoreRight - center.x, -BoreBelowEye - center.y,
                                     -StockBehind - zMin + PairForward);
        holder.localPosition += shift;
        Bounds b2 = WorldBounds(Weapon);
        Vector3 lo2 = Root.InverseTransformPoint(b2.min);
        Vector3 hi2 = Root.InverseTransformPoint(b2.max);
        Debug.Log("SHOTS: sk vm hold shift " + shift.ToString("F3") + " holder " + holder.localPosition.ToString("F3")
                  + " euler " + HoldEuler.ToString("F1")
                  + " rifle now x " + F(Mathf.Min(lo2.x, hi2.x)) + ".." + F(Mathf.Max(lo2.x, hi2.x))
                  + " y " + F(Mathf.Min(lo2.y, hi2.y)) + ".." + F(Mathf.Max(lo2.y, hi2.y))
                  + " z " + F(Mathf.Min(lo2.z, hi2.z)) + ".." + F(Mathf.Max(lo2.z, hi2.z)));
    }

    // HIS RIG, ON THE ARMS. Arm_1 is the upper arm, Arm_2 the forearm, Hand_1 the hand, on each side.
    // The fields on his component are private and serialized, so they are filled by reflection and his
    // file stays as he wrote it. He is added while inactive for the same reason his Awake needs: it
    // switches the component off when a field is empty, and Awake runs the moment it is added.
    bool BuildRig(GameObject arms)
    {
        Transform upR = FindBone("arm_1.r"), midR = FindBone("arm_2.r");
        Transform upL = FindBone("arm_1.l"), midL = FindBone("arm_2.l");
        handR = FindBone("hand_1.r");
        handL = FindBone("hand_1.l");
        if (upR == null || midR == null || handR == null || upL == null || midL == null || handL == null)
        {
            Report = "sk vm bones missing R(" + (upR != null) + (midR != null) + (handR != null)
                   + ") L(" + (upL != null) + (midL != null) + (handL != null) + ")";
            Debug.Log("SHOTS: " + Report);
            return false;
        }

        // scale the chain to a person, then put the right shoulder where a shoulder belongs
        float reach = Vector3.Distance(upR.position, handR.position);
        if (reach > 1e-4f) armsRoot.localScale *= ArmReach / reach;
        // the pair is placed by the middle of the two shoulders, not by one of them
        Vector3 mid = (upR.position + upL.position) * 0.5f;
        Vector3 want = cam.transform.TransformPoint(ShoulderCentre + Vector3.forward * PairForward);
        armsRoot.position += want - mid;
        float reachNow = Vector3.Distance(upR.position, handR.position);
        Debug.Log("SHOTS: sk vm arms reach " + reach.ToString("F3") + " scaled to " + reachNow.ToString("F3")
                  + " shoulders R " + Cam(upR.position) + " L " + Cam(upL.position));

        bool wasActive = arms.activeSelf;
        if (wasActive) arms.SetActive(false);
        try
        {
            // AN ANIMATOR WITH A CONTROLLER, AND NOTHING DRIVING IT. His component is declared as requiring
            // an Animator and its Awake reads animator.parameters, which throws when there is no controller
            // at all. The controller is built by the editor pass and handed in; it has no states, so it
            // animates nothing, and the bones are moved only by the solve below.
            var anim = arms.GetComponent<Animator>();
            if (anim == null) anim = arms.AddComponent<Animator>();
            if (AnimatorController != null) anim.runtimeAnimatorController = AnimatorController;
            else Debug.Log("SHOTS: sk vm: no animator controller handed in, his Awake will throw on parameters");

            rightTarget = Child(Root, "RightTarget");
            leftTarget = Child(Root, "LeftTarget");
            var rightHint = Child(Root, "RightHint");
            var leftHint = Child(Root, "LeftHint");
            rightHint.position = cam.transform.TransformPoint(RightElbowHint);
            leftHint.position = cam.transform.TransformPoint(LeftElbowHint);
            rightTarget.position = Grip.gripRight.position;
            rightTarget.rotation = Grip.gripRight.rotation;
            leftTarget.position = Grip.gripLeft.position;
            leftTarget.rotation = Grip.gripLeft.rotation;

            // ONE CONSTRAINT PER OBJECT. TwoBoneIKConstraint does not allow two on the same object, so the
            // second AddComponent returned null, the next line dereferenced it and the whole build died
            // with a NullReferenceException. That is what killed the last run, and it is why the log has
            // "ikL none" and no line after the arms reach.
            var rightGo = new GameObject("SkIkRight");
            rightGo.transform.SetParent(Root, false);
            rightIK = rightGo.AddComponent<TwoBoneIKConstraint>();
            var leftGo = new GameObject("SkIkLeft");
            leftGo.transform.SetParent(Root, false);
            leftIK = leftGo.AddComponent<TwoBoneIKConstraint>();
            SetupIK(rightIK, upR, midR, handR, rightTarget, rightHint);
            SetupIK(leftIK, upL, midL, handL, leftTarget, leftHint);

            var solve = Root.gameObject.GetComponent<SkTwoBoneSolve>();
            if (solve == null) solve = Root.gameObject.AddComponent<SkTwoBoneSolve>();
            solve.rightIK = rightIK;
            solve.leftIK = leftIK;
            solve.rightRoot = upR; solve.rightMid = midR; solve.rightTip = handR;
            solve.rightTarget = rightTarget; solve.rightHint = rightHint;
            solve.leftRoot = upL; solve.leftMid = midL; solve.leftTip = handL;
            solve.leftTarget = leftTarget; solve.leftHint = leftHint;
            solve.weapon = Weapon;
            solve.handOffsetR = HandOffsetR;
            solve.handOffsetL = HandOffsetL;
            solve.fingersR = Fingers(true);
            solve.fingersL = Fingers(false);
            solve.fingerCurl = FingerCurl;
            Debug.Log("SHOTS: sk vm finger bones R " + (solve.fingersR != null ? solve.fingersR.Length : 0)
                      + " L " + (solve.fingersL != null ? solve.fingersL.Length : 0));
            // THE CHAIN MATTERS AS MUCH AS THE BONES. Rotating the upper arm only moves the hand if the
            // hand hangs under the forearm, so the parent chain is printed once and the next run can be
            // read instead of argued about.
            Debug.Log("SHOTS: sk vm chain R " + Chain(handR) + " | L " + Chain(handL));

            Linker = arms.GetComponent<HandWeaponLinker>();
            if (Linker == null) Linker = arms.AddComponent<HandWeaponLinker>();
            SetPrivate(Linker, "rightIK", rightIK);
            SetPrivate(Linker, "leftIK", leftIK);
            SetPrivate(Linker, "rightTarget", rightTarget);
            SetPrivate(Linker, "leftTarget", leftTarget);
            SetPrivate(Linker, "weaponHolder", Grip.gripRight);
            SetPrivate(Linker, "weapon", Grip);
            // HIS BLEND SPEED, RAISED FOR THE CAPTURE. The pass shoots after a fixed number of editor
            // ticks, and at 8 the weight was still 0.75 when the still was taken, so the pose in the frame
            // was three quarters of the way there. At 60 the weight is at one well before the still.
            SetPrivate(Linker, "blendSpeed", 60f);
            Linker.enabled = true;

            if (wasActive) arms.SetActive(true);
            Debug.Log("SHOTS: sk vm linker on " + arms.name + " weapon " + Grip.name
                      + " targets R " + Cam(rightTarget.position) + " L " + Cam(leftTarget.position));
            return true;
        }
        catch (System.Exception e)
        {
            if (wasActive) arms.SetActive(true);
            Report = "sk vm rig failed " + e.GetType().Name + " " + e.Message;
            Debug.Log("SHOTS: " + Report);
            return false;
        }
    }

    // ONLY THE PAIR RENDERS IN THIS PASS. The old ACR/AKM viewmodel is still mounted on the camera and
    // it is what filled the last frames with an oversized rifle and a body with no hands. It is switched
    // off, not deleted, and every renderer under the camera that is not part of this root is disabled,
    // so a frame from this pass can only contain what this class built.
    void HideTheOldViewmodel(Camera camera)
    {
        int hidden = 0;
        string names = "";
        foreach (var r in camera.GetComponentsInChildren<Renderer>(true))
        {
            if (r == null || !r.enabled) continue;
            if (Root != null && r.transform.IsChildOf(Root)) continue;
            r.enabled = false;
            hidden++;
            if (names.Length < 200) names += r.name + " ";
        }
        Debug.Log("SHOTS: sk vm hid by name " + names);
        foreach (var vm in camera.GetComponents<AcrViewmodel>()) if (vm != null) vm.enabled = false;
        Debug.Log("SHOTS: sk vm hid " + hidden + " renderers that were not part of the pair");
    }

    // THE NUMBERS THE NEXT FRAME IS JUDGED BY, written right before the still is taken. The hand residual
    // is the whole question: if it is near zero the solve reached the grips, and anything wrong after
    // that is the mesh, the scale or the camera offset, not the IK.
    public void Measure()
    {
        if (Root == null || Weapon == null) { Debug.Log("SHOTS: sk vm measure: not built"); return; }
        var camT = cam.transform;
        Bounds b = WorldBounds(Weapon);
        Vector3 lo = camT.InverseTransformPoint(b.min);
        Vector3 hi = camT.InverseTransformPoint(b.max);
        Debug.Log("SHOTS: sk vm rifle in camera space x " + F(Mathf.Min(lo.x, hi.x)) + ".." + F(Mathf.Max(lo.x, hi.x))
                  + " y " + F(Mathf.Min(lo.y, hi.y)) + ".." + F(Mathf.Max(lo.y, hi.y))
                  + " z " + F(Mathf.Min(lo.z, hi.z)) + ".." + F(Mathf.Max(lo.z, hi.z)));

        float xmin = 1f, xmax = 0f;
        for (int i = 0; i < 8; i++)
        {
            Vector3 c = new Vector3((i & 1) == 0 ? b.min.x : b.max.x,
                                    (i & 2) == 0 ? b.min.y : b.max.y,
                                    (i & 4) == 0 ? b.min.z : b.max.z);
            Vector3 v = cam.WorldToViewportPoint(c);
            if (v.z < 0f) continue;
            xmin = Mathf.Min(xmin, v.x);
            xmax = Mathf.Max(xmax, v.x);
        }
        Debug.Log("SHOTS: sk vm rifle on screen " + F(xmin) + ".." + F(xmax) + " of the frame width");

        // THE HONEST WIDTH, IN THE FRAME THE PHONE ACTUALLY SHOWS. The viewport fraction above is measured
        // at the game aspect; the still is 9:16. The horizontal half angle for that shape is computed here
        // from the field of view, and the weapon is reported as a share of that width, so the number
        // cannot flatter a weapon that is off the side of the real frame.
        float halfV = cam.fieldOfView * 0.5f * Mathf.Deg2Rad;
        float halfH = Mathf.Atan(Mathf.Tan(halfV) * (9f / 16f));
        // THE BOX CORNERS ARE NOT THE WEAPON. The first version of this took the angular width of the
        // bounding box corners and reported 139 percent for a rifle that takes a quarter of the frame,
        // because the corner nearest the lens subtends 55 degrees by itself. The width is now the weapon's
        // own size divided by its own distance, which is the number a person reading the frame would guess.
        Vector3 wc = camT.InverseTransformPoint(b.center);
        if (wc.z > 0.05f)
        {
            float wAng = 2f * Mathf.Atan((b.size.x * 0.5f) / wc.z);
            Debug.Log("SHOTS: sk vm rifle width " + F(wAng / (2f * halfH) * 100f)
                      + " percent of a 9:16 frame width (half angle " + F(halfH * Mathf.Rad2Deg)
                      + " deg, at " + F(wc.z) + " m)");
        }

        if (handR != null && Grip != null && Grip.gripRight != null)
            Debug.Log("SHOTS: sk vm hand R " + Cam(handR.position) + " grip R " + Cam(Grip.gripRight.position)
                      + " residual " + Vector3.Distance(handR.position, Grip.gripRight.position).ToString("F3")
                      + " ikR " + (rightIK != null ? rightIK.weight.ToString("F2") : "none"));
        if (handL != null && Grip != null && Grip.gripLeft != null)
            Debug.Log("SHOTS: sk vm hand L " + Cam(handL.position) + " grip L " + Cam(Grip.gripLeft.position)
                      + " residual " + Vector3.Distance(handL.position, Grip.gripLeft.position).ToString("F3")
                      + " ikL " + (leftIK != null ? leftIK.weight.ToString("F2") : "none"));

        Debug.Log("SHOTS: sk vm hand offsets R " + HandOffsetR.ToString("F1") + " L " + HandOffsetL.ToString("F1")
                  + " hold euler " + HoldEuler.ToString("F1") + " stock behind " + StockBehind.ToString("F2")
                  + " bore right " + BoreRight.ToString("F2"));
        int on = 0;
        string mine = "";
        foreach (var r in Root.GetComponentsInChildren<Renderer>(true))
        {
            if (!r.enabled) continue;
            on++;
            if (mine.Length < 240)
                mine += r.name + "(on," + (r is SkinnedMeshRenderer ? "skinned" : "mesh") + ","
                      + (r.bounds.size.ToString("F2")) + ") ";
        }
        Debug.Log("SHOTS: sk vm pair renderers " + mine);
        Debug.Log("SHOTS: sk vm renderers visible " + on);
    }

    // THE SAME NUMBERS, MEASURED INSIDE THE GAME. The capture camera and the game camera are not the same
    // camera: different field of view, and the game may put its own transform on the viewmodel after boot.
    // Rather than guess which, this prints the field of view, the aspect, the scale of the root and of the
    // arms, the parent chain, and where the rifle actually sits in the camera's frame, at two moments after
    // the game has settled. Whatever differs from the capture run is the answer.
    int probeFrames;

    void LateUpdate()
    {
        if (!HoldLock || Root == null) return;
        Root.localPosition = Vector3.zero;
        Root.localRotation = Quaternion.identity;
        var holder = Weapon != null ? Weapon.parent : null;
        if (holder != null)
        {
            holder.localPosition = holdPos;
            holder.localRotation = holdRot;
            Weapon.localRotation = weaponLocalRot;
        }
    }

    void Update()
    {
        if (!GameProbe) return;
        probeFrames++;
        if (probeFrames != 120 && probeFrames != 240) return;
        try
        {
            var camT = cam.transform;
            string chain = Root != null ? Root.name : "none";
            for (var t = Root != null ? Root.parent : null; t != null; t = t.parent)
            { chain += " < " + t.name; if (chain.Length > 120) break; }
            Bounds b = Weapon != null ? WorldBounds(Weapon) : new Bounds();
            Vector3 lo = camT.InverseTransformPoint(b.min), hi = camT.InverseTransformPoint(b.max);
            Debug.Log("SHOTS: sk vm game probe frame " + probeFrames
                      + " fov " + cam.fieldOfView.ToString("F1") + " aspect " + cam.aspect.ToString("F3")
                      + " rootScale " + (Root != null ? Root.lossyScale.ToString("F3") : "none")
                      + " armsScale " + (armsRoot != null ? armsRoot.lossyScale.ToString("F3") : "none")
                      + " weaponScale " + (Weapon != null ? Weapon.lossyScale.ToString("F3") : "none")
                      + " rifle z " + F(Mathf.Min(lo.z, hi.z)) + ".." + F(Mathf.Max(lo.z, hi.z))
                      + " x " + F(Mathf.Min(lo.x, hi.x)) + ".." + F(Mathf.Max(lo.x, hi.x))
                      + " root localPos " + (Root != null ? Root.localPosition.ToString("F3") : "none"));
            Debug.Log("SHOTS: sk vm game probe chain " + chain);
            FiveNumbers("game f" + probeFrames);
            if (handR != null && Grip != null && Grip.gripRight != null)
                Debug.Log("SHOTS: sk vm game probe hand R residual "
                          + Vector3.Distance(handR.position, Grip.gripRight.position).ToString("F3")
                          + " ikR " + (rightIK != null ? rightIK.weight.ToString("F2") : "none"));
        }
        catch (System.Exception e) { Debug.LogWarning("SHOTS: sk vm game probe failed " + e.Message); }
    }

    // THE FIVE NUMBERS, MEASURED THE SAME WAY IN BOTH PLACES. Main asked for these side by side: the arms
    // skinned renderer runtime world bounds, the lossy scale of the arms root, the local scale of every
    // ancestor,
    // the field of view and near clip of the camera, and the local pose of the arms root once the pose
    // is applied.
    // The same method prints in the game and in the capture pass, so the difference is a diff of two log
    // lines instead of an argument about which picture looks right. The bind poses and the imported
    // bounds of the mesh itself
    // imported bounds come along, because a model authored in centimetres shows up as a bind pose scale
    // or an imported bound that is a hundred times the skeleton, with every pose number unchanged.
    public string FiveNumbers(string tag)
    {
        var sb = new System.Text.StringBuilder();
        sb.Append("SHOTS: sk vm five ").Append(tag);
        if (cam == null) { sb.Append(" NO CAMERA"); Debug.Log(sb.ToString()); return sb.ToString(); }
        var camT = cam.transform;
        sb.Append(" fov ").Append(cam.fieldOfView.ToString("F2"))
          .Append(" near ").Append(cam.nearClipPlane.ToString("F3"))
          .Append(" far ").Append(cam.farClipPlane.ToString("F1"))
          .Append(" aspect ").Append(cam.aspect.ToString("F3"))
          .Append(" camLossy ").Append(camT.lossyScale.ToString("F4"))
          .Append(" camLocal ").Append(camT.localScale.ToString("F4"))
          .Append(" camPos ").Append(camT.position.ToString("F3"));
        Debug.Log(sb.ToString());

        if (armsRoot != null)
        {
            Debug.Log("SHOTS: sk vm five " + tag + " armsRoot " + armsRoot.name
                      + " lossyScale " + armsRoot.lossyScale.ToString("F4")
                      + " localScale " + armsRoot.localScale.ToString("F4")
                      + " localPos " + armsRoot.localPosition.ToString("F3")
                      + " localEuler " + armsRoot.localRotation.eulerAngles.ToString("F2")
                      + " inCam " + Cam(armsRoot.position)
                      + " fwdInCam " + Dir(camT.InverseTransformDirection(armsRoot.forward)));
            string up = "";
            for (var t = armsRoot.parent; t != null; t = t.parent)
            {
                up += " < " + t.name + " ls " + t.localScale.ToString("F4") + " lossy " + t.lossyScale.ToString("F3");
                if (up.Length > 300) break;
            }
            Debug.Log("SHOTS: sk vm five " + tag + " ancestors" + up);
            foreach (var r in armsRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var m = r.sharedMesh;
                string bind = "none";
                if (m != null && m.bindposes != null && m.bindposes.Length > 0)
                    bind = m.bindposes.Length + " first " + m.bindposes[0].lossyScale.ToString("F4");
                string mat = "none";
                if (r.sharedMaterial != null)
                {
                    var mm = r.sharedMaterial;
                    mat = mm.name + " shader " + (mm.shader != null ? mm.shader.name : "none")
                        + " tex " + (mm.HasProperty("_MainTex") && mm.GetTexture("_MainTex") != null)
                        + " color " + mm.color.ToString("F2");
                }
                int nb = (r.bones != null ? r.bones.Length : -1);
                string b0 = (r.bones != null && r.bones.Length > 0 && r.bones[0] != null) ? r.bones[0].name : "none";
                var an = r.GetComponent<Animator>();
                Debug.Log("SHOTS: sk vm five " + tag + " armMat " + mat
                          + " bones " + nb + " bones0 " + b0
                          + " animator " + (an == null ? "none" : (an.enabled ? "on" : "off")
                              + " ctrl " + (an.runtimeAnimatorController != null ? an.runtimeAnimatorController.name : "none")
                              + " speed " + an.speed.ToString("F2")));
                Debug.Log("SHOTS: sk vm five " + tag + " skin " + r.name
                          + " worldBounds " + r.bounds.size.ToString("F4") + " centreInCam " + Cam(r.bounds.center)
                          + " localBounds " + r.localBounds.size.ToString("F4")
                          + " meshBounds " + (m != null ? m.bounds.size.ToString("F4") : "none")
                          + " rootBone " + (r.rootBone != null ? r.rootBone.name + " lossy " + r.rootBone.lossyScale.ToString("F4") : "none")
                          + " bind " + bind
                          + " on " + r.enabled + " offscreen " + r.updateWhenOffscreen);
            }
        }
        // EVERY OTHER SKINNED MESH UNDER THE CAMERA. The five numbers above measure this pair and this pair
        // only, so a second viewmodel drawn into the same frame is invisible to them - and that is exactly
        // how a correct pair and a wrong picture can both be true at once. This names every other skinned
        // renderer that is on under the camera, with its layer and its size, so the log says how many
        // viewmodels the frame holds instead of leaving it to be guessed from the picture.
        try
        {
            var all = cam.transform.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            string oth = "";
            int oc = 0;
            foreach (var r in all)
            {
                if (r == null || !r.enabled) continue;
                if (armsRoot != null && r.transform.IsChildOf(armsRoot)) continue;
                oc++;
                if (oth.Length < 500)
                {
                    Transform top = r.transform;
                    while (top.parent != null && top.parent != cam.transform) top = top.parent;
                    oth += r.name + "(layer " + r.gameObject.layer + ", " + r.bounds.size.ToString("F2")
                         + ", under " + top.name + ") ";
                }
            }
            Debug.Log("SHOTS: sk vm five " + tag + " otherSkinned " + oc + " " + oth);
        }
        catch (System.Exception e) { Debug.LogWarning("SHOTS: sk vm five census failed " + e.Message); }
        if (Weapon != null)
        {
            Debug.Log("SHOTS: sk vm five " + tag + " weapon " + Weapon.name
                      + " lossyScale " + Weapon.lossyScale.ToString("F4")
                      + " localEuler " + Weapon.localRotation.eulerAngles.ToString("F2")
                      + " fwdInCam " + Dir(camT.InverseTransformDirection(Weapon.forward))
                      + " holderLocalEuler " + (Weapon.parent != null ? Weapon.parent.localRotation.eulerAngles.ToString("F2") : "none")
                      + " holderLocalPos " + (Weapon.parent != null ? Weapon.parent.localPosition.ToString("F3") : "none"));
            // THE CONTENT OF THE RIFLE, NOT ITS ROOT. The root points down the camera axis to within seven
            // degrees and the box does not, so the thing that is turned is inside the root. The local box
            // cannot be changed by any rotation of the root, and the child list names whichever part moved
            // between the build and this frame instead of leaving it to be guessed.
            Bounds lb = LocalBounds(Weapon);
            Debug.Log("SHOTS: sk vm five " + tag + " rifleLocal " + lb.size.ToString("F4")
                      + " rootToCam " + Vector3.Angle(Weapon.forward, camT.forward).ToString("F2"));
            string kids = "";
            foreach (var r in Weapon.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                kids += r.name + (r.enabled ? "+" : "-") + "(" + r.bounds.size.ToString("F2") + ") ";
                if (kids.Length > 600) break;
            }
            Debug.Log("SHOTS: sk vm five " + tag + " rifleParts " + kids);
            Debug.Log("SHOTS: sk vm five " + tag + " rifleVsBuild localWas " + buildLocalBox.ToString("F3")
                      + " localNow " + lb.size.ToString("F3")
                      + " renderersWas " + buildRenderers
                      + " renderersNow " + Weapon.GetComponentsInChildren<Renderer>(true).Length
                      + " transformsWas " + buildChildren
                      + " transformsNow " + Weapon.GetComponentsInChildren<Transform>(true).Length);
        }
        return sb.ToString();
    }

    string Cam(Vector3 world)
    {
        Vector3 p = cam.transform.InverseTransformPoint(world);
        return "(" + F(p.x) + ", " + F(p.y) + ", " + F(p.z) + ")";
    }

    static string F(float v) { return v.ToString("F3"); }
    static string Dir(Vector3 v) { return "(" + F(v.x) + ", " + F(v.y) + ", " + F(v.z) + ")"; }

    Transform FindBone(string name)
    {
        foreach (var t in armsRoot.GetComponentsInChildren<Transform>(true))
            if (t.name.ToLowerInvariant() == name) return t;
        // the importer keeps the dots, but some paths hand back the underscore form
        string alt = name.Replace('.', '_');
        foreach (var t in armsRoot.GetComponentsInChildren<Transform>(true))
            if (t.name.ToLowerInvariant() == alt) return t;
        return null;
    }

    static string Chain(Transform t)
    {
        string s = t != null ? t.name : "none";
        Transform p = t != null ? t.parent : null;
        for (int i = 0; i < 4 && p != null; i++) { s += " < " + p.name; p = p.parent; }
        return s;
    }

    static Transform Child(Transform parent, string name)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        return t;
    }

    static void SetupIK(TwoBoneIKConstraint ik, Transform root, Transform mid, Transform tip,
                        Transform target, Transform hint)
    {
        var d = ik.data;
        d.root = root; d.mid = mid; d.tip = tip;
        d.target = target; d.hint = hint;
        d.targetPositionWeight = 1f;
        d.targetRotationWeight = 1f;
        d.hintWeight = 1f;
        d.maintainTargetRotationOffset = false;
        var prop = typeof(TwoBoneIKConstraint).GetProperty("data");
        if (prop != null && prop.CanWrite) prop.SetValue(ik, d, null);
        ik.weight = 0f;
    }

    static void SetPrivate(object o, string field, object value)
    {
        var f = o.GetType().GetField(field, System.Reflection.BindingFlags.Instance
                                          | System.Reflection.BindingFlags.NonPublic
                                          | System.Reflection.BindingFlags.Public);
        if (f != null) f.SetValue(o, value);
        else Debug.Log("SHOTS: sk vm: no field " + field + " on " + o.GetType().Name);
    }

    // THE BOX IN THE OBJECT'S OWN FRAME. Every renderer's world box is brought into t's space corner by
    // corner, so a rotation anywhere above the mesh cannot make the measurement disagree with the axis it
    // is used to choose.
    static Bounds LocalBounds(Transform t)
    {
        bool any = false;
        Bounds local = new Bounds(Vector3.zero, Vector3.one * 0.01f);
        foreach (var r in t.GetComponentsInChildren<Renderer>(true))
        {
            if (r == null) continue;
            Bounds w = r.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = new Vector3((i & 1) == 0 ? w.min.x : w.max.x,
                                             (i & 2) == 0 ? w.min.y : w.max.y,
                                             (i & 4) == 0 ? w.min.z : w.max.z);
                Vector3 p = t.InverseTransformPoint(corner);
                if (!any) { local = new Bounds(p, Vector3.zero); any = true; }
                else local.Encapsulate(p);
            }
        }
        return local;
    }

    static Bounds WorldBounds(Transform t)
    {
        var rs = t.GetComponentsInChildren<Renderer>(true);
        if (rs.Length == 0) return new Bounds(t.position, Vector3.one * 0.01f);
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) if (rs[i] != null) b.Encapsulate(rs[i].bounds);
        return b;
    }
}

// THE TWO-BONE SOLVE, IN PLAIN ARITHMETIC. Reads the constraint his component drives - root, mid, tip,
// target, hint and the weight he blends - and rotates the two bones so the tip reaches the target with
// the elbow pushed toward the hint. The weight is respected exactly the way the package would: at zero
// nothing moves, at one the tip lands on the grip, and in between the pose is slerped.
public class SkTwoBoneSolve : MonoBehaviour
{
    // THE BONES ARE HELD HERE, NOT READ OUT OF THE CONSTRAINT. The last run set them on the constraint
    // through its data property and nothing moved: the hands sat exactly where they were, which is what a
    // silently unwritten property looks like. His component still drives the weight and the targets, so
    // the constraint object is kept for exactly those two things and nothing else.
    public TwoBoneIKConstraint rightIK, leftIK;
    public Transform rightRoot, rightMid, rightTip, rightTarget, rightHint;
    public Transform leftRoot, leftMid, leftTip, leftTarget, leftHint;
    public Transform weapon;
    public Vector3 handOffsetR, handOffsetL;
    // THE FINGERS CLOSE. A wrist at the right place still reads as an open hand in the air, because the
    // fingers are exactly as they were exported. Each finger bone is turned so it points at the middle of
    // its own palm, which closes the hand without needing to know which axis this rig bends on.
    public Transform[] fingersR, fingersL;
    Quaternion[] restFingerR, restFingerL;
    Quaternion[] restWorldR, restWorldL;
    public float fingerCurl = 1f;

    int frames;

    void LateUpdate()
    {
        frames++;
        Solve(rightIK, rightRoot, rightMid, rightTip, rightTarget, rightHint, frames, "R", handOffsetR);
        Solve(leftIK, leftRoot, leftMid, leftTip, leftTarget, leftHint, frames, "L", handOffsetL);
        Curl(rightTip, fingersR, frames, "R");
        Curl(leftTip, fingersL, frames, "L");
    }

    void Curl(Transform hand, Transform[] fingers, int frame, string side)
    {
        if (hand == null || fingers == null || fingers.Length == 0 || fingerCurl <= 0.001f) return;
        Vector3 palm = hand.position;
        int n = 0;
        for (int i = 0; i < fingers.Length; i++) if (fingers[i] != null) { palm += fingers[i].position; n++; }
        if (n == 0) return;
        palm /= (n + 1);
        if (frame == 30) Debug.Log("SHOTS: sk vm curl " + side + " fingers " + n + " palm " + palm.ToString("F3"));
        // THE FINGERS CLOSE AROUND THE GRIP, THEY DO NOT POINT AT THE PALM. The first version turned each
        // finger so it aimed at the middle of the palm, which reads as a claw: every finger straight and
        // splayed, none of them wrapped. It also applied the turn to the finger CURRENT rotation every
        // frame, so the pose depended on how many frames had passed. This one bends each finger about the
        // bone own bend axis, from the rest rotation captured once after the hand is posed, by an angle
        // that grows down the finger, so the proximal segment lays over the grip and the next two close
        // around it. Same pose on frame 1 and frame 600.
        bool first = false;
        if (restWorldR == null || restWorldR.Length != fingersR.Length) { restWorldR = new Quaternion[fingersR.Length]; first = true; }
        if (restWorldL == null || restWorldL.Length != fingersL.Length) { restWorldL = new Quaternion[fingersL.Length]; first = true; }
        if (restFingerR == null || restFingerR.Length != fingersR.Length) restFingerR = new Quaternion[fingersR.Length];
        if (restFingerL == null || restFingerL.Length != fingersL.Length) restFingerL = new Quaternion[fingersL.Length];
        Quaternion[] rest = side == "R" ? restWorldR : restWorldL;
        if (first)
            for (int i = 0; i < fingers.Length; i++)
                if (fingers[i] != null) rest[i] = fingers[i].rotation;
        // THE BEND AXIS IS THE ONE PERPENDICULAR TO THE FINGER AND TO THE PALM. Turning about the bone own
        // right axis did nothing but twist it, because on this rig that axis runs along the finger - which is
        // why the fingers stayed splayed. This bends each segment about the axis that actually closes it,
        // by a fixed angle from the rest pose, growing down the finger so the proximal lays over the grip
        // and the next two close around it.
        for (int i = 0; i < fingers.Length; i++)
        {
            Transform f = fingers[i];
            if (f == null) continue;
            int depth = 0;
            for (Transform p2 = f.parent; p2 != null && depth < 3; p2 = p2.parent)
                for (int k = 0; k < fingers.Length; k++) if (fingers[k] == p2) { depth++; break; }
            Vector3 tip = f.childCount > 0 ? f.GetChild(0).position : f.position + f.forward * 0.02f;
            Vector3 dir = tip - f.position;
            Vector3 toPalm = palm - f.position;
            if (dir.sqrMagnitude < 1e-8f || toPalm.sqrMagnitude < 1e-8f) continue;
            Vector3 axis = Vector3.Cross(dir, toPalm);
            if (axis.sqrMagnitude < 1e-8f) continue;
            float angle = fingerCurl * (55f + 12f * depth);
            Quaternion was = f.rotation;
            f.rotation = Quaternion.AngleAxis(angle, axis.normalized) * rest[i];
            // DID THE BONE ACTUALLY MOVE. Two runs were spent changing the angle and the axis on a hand that
            // looked identical, and neither run could say whether the bone had turned at all. This says it,
            // once per hand, with the chain the bone hangs from, so a finger that does not follow the mesh
            // can be told apart from a finger that is not being turned.
            if (i == 0 && frame == 30)
            {
                string ch = f.name;
                for (Transform pp = f.parent; pp != null && ch.Length < 90; pp = pp.parent) ch += " < " + pp.name;
                Debug.Log("SHOTS: sk vm finger " + side + " " + f.name + " restWorld "
                          + rest[i].eulerAngles.ToString("F1") + " was " + was.eulerAngles.ToString("F1")
                          + " now " + f.rotation.eulerAngles.ToString("F1")
                          + " turned " + Quaternion.Angle(was, f.rotation).ToString("F1")
                          + " axis " + axis.normalized.ToString("F2") + " angle " + angle.ToString("F1")
                          + " chain " + ch);
            }
        }
    }

    void Solve(TwoBoneIKConstraint ik, Transform a, Transform b, Transform c, Transform t, Transform hint,
               int frame, string side, Vector3 handOffset)
    {
        float w = ik != null ? Mathf.Clamp01(ik.weight) : 0f;
        if (frame == 30 || frame == 60)
            Debug.Log("SHOTS: sk vm solve " + side + " frame " + frame + " weight " + w.ToString("F2")
                      + " bones " + (a != null) + (b != null) + (c != null) + " target " + (t != null)
                      + " tip " + (c != null ? c.position.ToString("F3") : "none"));
        if (w <= 0.0001f) return;
        if (a == null || b == null || c == null || t == null) return;

        Vector3 pa = a.position, pb = b.position, pc = c.position, pt = t.position;
        float l1 = Vector3.Distance(pa, pb);
        float l2 = Vector3.Distance(pb, pc);
        if (l1 < 1e-5f || l2 < 1e-5f) return;

        Vector3 toT = pt - pa;
        float dist = toT.magnitude;
        if (dist < 1e-5f) return;
        Vector3 dir = toT / dist;
        dist = Mathf.Clamp(dist, Mathf.Abs(l1 - l2) + 1e-3f, l1 + l2 - 1e-3f);

        // the elbow angle from the law of cosines, then the elbow placed in the plane the hint defines
        float cosA = Mathf.Clamp((l1 * l1 + dist * dist - l2 * l2) / (2f * l1 * dist), -1f, 1f);
        float angA = Mathf.Acos(cosA);
        Vector3 pole = hint != null ? hint.position - pa : pa + Vector3.down;
        Vector3 perp = Vector3.ProjectOnPlane(pole, dir);
        if (perp.sqrMagnitude < 1e-8f) perp = Vector3.ProjectOnPlane(Vector3.up, dir);
        if (perp.sqrMagnitude < 1e-8f) perp = Vector3.ProjectOnPlane(Vector3.right, dir);
        perp.Normalize();
        Vector3 elbow = pa + (dir * Mathf.Cos(angA) + perp * Mathf.Sin(angA)) * l1;

        // upper arm first
        Vector3 upper = pb - pa;
        Vector3 upperWant = elbow - pa;
        if (upper.sqrMagnitude > 1e-10f && upperWant.sqrMagnitude > 1e-10f)
        {
            Quaternion want = Quaternion.FromToRotation(upper, upperWant) * a.rotation;
            a.rotation = Quaternion.Slerp(a.rotation, want, w);
        }

        // the forearm moved with the upper arm, so read both ends again before aiming it
        Vector3 fore = c.position - b.position;
        Vector3 foreWant = pt - b.position;
        if (fore.sqrMagnitude > 1e-10f && foreWant.sqrMagnitude > 1e-10f)
        {
            Quaternion want = Quaternion.FromToRotation(fore, foreWant) * b.rotation;
            b.rotation = Quaternion.Slerp(b.rotation, want, w);
        }

        // AND THE HAND IS TURNED TO THE WEAPON. Position alone leaves the exported bind rotation, which is
        // an open hand pointing at nothing. The offset is per side and is logged with the rest.
        if (weapon != null)
        {
            Quaternion want = weapon.rotation * Quaternion.Euler(handOffset);
            c.rotation = Quaternion.Slerp(c.rotation, want, w);
        }
    }
}
