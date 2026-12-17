using UnityEngine;
using UnityEngine.Animations.Rigging;

// THE NEW FIRST-PERSON PAIR. Two separate files from Sketchfab: the arms (a real two-bone chain per
// side: Arm_1 = upper, Arm_2 = forearm, Hand_1 = hand) and the AKM as its own object. That split is
// exactly what his WeaponGrip and HandWeaponLinker assume, so the weapon sits under the camera on a
// holder of its own and the arms are pulled onto the weapon's two grip points by Animation Rigging.
//
// Nothing here measures a mount the way the ACR code did. There is no axis diagnostic, no sight anchor
// and no pose fixup: the weapon is placed once, in the camera's own frame, and the hands go where the
// grips are. If a number in here turns out wrong it is a camera-relative offset, not a correction
// stacked on a correction.
//
// This class is written but not yet wired into FpsGame. It is the replacement half of the commit that
// deletes AcrViewmodel's ACR path; see docs/VIEWMODEL-REPLACEMENT.md.
public class SkFpsViewmodel : MonoBehaviour
{
    public string ArmsPath = "Sketchfab/AkmViewmodel/arms";
    public string RiflePath = "Sketchfab/AkmViewmodel/akm_rifle";

    // the weapon's place in the camera's frame, in metres, before the game-feel layer moves it
    public Vector3 HipOffset = new Vector3(0.09f, -0.13f, 0.42f);
    public float RifleLength = 0.88f;          // a real AKM, muzzle to stock
    public float RightGripFromRear = 0.30f;    // fraction of the rifle's length, trigger hand
    public float LeftGripFromRear = 0.62f;     // fraction, support hand on the handguard
    public float GripDrop = 0.055f;            // metres below the bore line

    public Transform Root { get; private set; }
    public Transform Weapon { get; private set; }
    public WeaponGrip Grip { get; private set; }
    public HandWeaponLinker Linker { get; private set; }
    public string Report { get; private set; } = "sk vm: not built";
    public bool Ready { get; private set; }

    Camera cam;
    Transform armsRoot;
    Animator armsAnimator;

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

        // the arms, beside it under the camera
        var arms = Instantiate(armsPrefab, Root, false);
        arms.name = "Arms";
        armsRoot = arms.transform;
        armsRoot.localPosition = Vector3.zero;
        armsRoot.localRotation = Quaternion.identity;
        armsAnimator = arms.GetComponentInChildren<Animator>();
        if (armsAnimator == null) { Report = "sk vm: arms have no Animator"; Debug.Log("SHOTS: " + Report); return false; }

        bool rig = BuildRig();
        Ready = rig;
        Report = "sk vm: " + (rig ? "built" : "rig failed")
               + " rifle length " + RifleLength.ToString("F2") + "m"
               + " grips R" + Grip.gripRight.localPosition.ToString("F3")
               + " L" + Grip.gripLeft.localPosition.ToString("F3");
        Debug.Log("SHOTS: " + Report);
        return Ready;
    }

    // ONE PLACEMENT, MEASURED OFF THE MESH. The rifle's longest local axis is its barrel; it is rotated
    // so that axis points down the camera's forward, then scaled so the whole thing is a real AKM's
    // length. Both numbers are logged, so the next frame is checked against them and not against a guess.
    void FitAndOrient(Transform t, float targetLength)
    {
        Bounds b = WorldBounds(t);
        Vector3 size = b.size;
        int longest = 0;
        if (size.y > size[longest]) longest = 1;
        if (size.z > size[longest]) longest = 2;
        Vector3 axis = Vector3.zero;
        axis[longest] = 1f;
        float measured = size[longest];
        float k = measured > 1e-4f ? targetLength / measured : 1f;
        t.localScale *= k;

        // point that axis down the barrel line the camera looks along
        Vector3 worldAxis = t.TransformDirection(axis);
        Vector3 want = cam.transform.forward;
        Quaternion fix = Quaternion.FromToRotation(worldAxis, want);
        t.rotation = fix * t.rotation;

        Debug.Log("SHOTS: sk vm rifle axis " + axis + " measured " + measured.ToString("F3")
                  + " scale " + k.ToString("F3") + " bounds " + size.ToString("F3"));
    }

    void BuildGrips(Transform weapon)
    {
        Bounds b = WorldBounds(weapon);
        Vector3 localMin = weapon.InverseTransformPoint(b.min);
        Vector3 localMax = weapon.InverseTransformPoint(b.max);
        Vector3 ext = localMax - localMin;
        float len = Mathf.Max(ext.x, Mathf.Max(ext.y, ext.z));
        // the barrel runs along whichever local axis the fit chose; work in that axis
        int axis = 0;
        if (ext.y > ext[axis]) axis = 1;
        if (ext.z > ext[axis]) axis = 2;

        Grip = weapon.GetComponent<WeaponGrip>();
        if (Grip == null) Grip = weapon.gameObject.AddComponent<WeaponGrip>();
        Grip.gripRight = GripPoint(weapon, "GripRight", axis, localMin, ext, len, RightGripFromRear);
        Grip.gripLeft = GripPoint(weapon, "GripLeft", axis, localMin, ext, len, LeftGripFromRear);
        Grip.gripPose = 0;
    }

    Transform GripPoint(Transform weapon, string name, int axis, Vector3 localMin, Vector3 ext, float len, float fromRear)
    {
        var t = new GameObject(name).transform;
        t.SetParent(weapon, false);
        Vector3 p = Vector3.zero;
        p[axis] = localMin[axis] + ext[axis] * fromRear;
        // drop below the bore line: the vertical local axis is the smallest one
        int up = 0;
        for (int i = 1; i < 3; i++) if (i != axis && ext[i] < ext[up]) up = i;
        if (up == axis) up = (axis + 1) % 3;
        p[up] = localMin[up] + ext[up] * 0.35f;
        t.localPosition = p;
        t.localRotation = Quaternion.identity;
        return t;
    }

    // HIS RIG, BUILT ON THE ARMS. Arm_1 is the upper arm, Arm_2 the forearm, Hand_1 the hand, on each
    // side. The fields on his component are private and serialized, so they are filled by reflection and
    // his file stays as he wrote it. He adds himself while inactive for the same reason his Awake needs:
    // it switches the component off when a field is empty, and Awake runs the moment it is added.
    bool BuildRig()
    {
        Transform upR = FindBone("arm_1.r"), midR = FindBone("arm_2.r"), handR = FindBone("hand_1.r");
        Transform upL = FindBone("arm_1.l"), midL = FindBone("arm_2.l"), handL = FindBone("hand_1.l");
        if (upR == null || midR == null || handR == null || upL == null || midL == null || handL == null)
        {
            Debug.Log("SHOTS: sk vm bones missing R(" + (upR != null) + (midR != null) + (handR != null)
                      + ") L(" + (upL != null) + (midL != null) + (handL != null) + ")");
            return false;
        }

        var go = armsAnimator.gameObject;
        bool wasActive = go.activeSelf;
        if (wasActive) go.SetActive(false);
        try
        {
            var rigGo = new GameObject("SkIkRig");
            rigGo.transform.SetParent(go.transform, false);
            var rig = rigGo.AddComponent<Rig>();

            var rightTarget = Child(rigGo.transform, "RightTarget");
            var leftTarget = Child(rigGo.transform, "LeftTarget");
            var rightHint = Child(rigGo.transform, "RightHint");
            var leftHint = Child(rigGo.transform, "LeftHint");

            var rightIK = rigGo.AddComponent<TwoBoneIKConstraint>();
            var leftIK = rigGo.AddComponent<TwoBoneIKConstraint>();
            SetupIK(rightIK, upR, midR, handR, rightTarget, rightHint);
            SetupIK(leftIK, upL, midL, handL, leftTarget, leftHint);
            // THE CONSTRAINT LIST IS FILLED BY REFLECTION. Rig.AddConstraint does not exist in Animation
            // Rigging 1.3.0 (the compiler said so), and the field behind it is private, so the two
            // constraints go into that list directly rather than through an API this version does not have.
            AddToRig(rig, rightIK);
            AddToRig(rig, leftIK);

            float armLen = (handR.position - upR.position).magnitude;
            if (armLen < 1e-4f) armLen = 0.3f;
            Vector3 side = armsRoot.right * (armLen * 0.9f);
            Vector3 down = -armsRoot.up * (armLen * 0.55f);
            rightHint.position = midR.position + side + down;
            leftHint.position = midL.position - side + down;
            rightTarget.position = Grip.gripRight.position;
            rightTarget.rotation = Grip.gripRight.rotation;
            leftTarget.position = Grip.gripLeft.position;
            leftTarget.rotation = Grip.gripLeft.rotation;

            Linker = go.GetComponent<HandWeaponLinker>();
            if (Linker == null) Linker = go.AddComponent<HandWeaponLinker>();
            SetPrivate(Linker, "rightIK", rightIK);
            SetPrivate(Linker, "leftIK", leftIK);
            SetPrivate(Linker, "rightTarget", rightTarget);
            SetPrivate(Linker, "leftTarget", leftTarget);
            SetPrivate(Linker, "weaponHolder", Grip.gripRight);
            SetPrivate(Linker, "weapon", Grip);
            SetPrivate(Linker, "blendSpeed", 8f);
            Linker.enabled = true;

            var rb = go.GetComponent<RigBuilder>();
            if (rb == null) rb = go.AddComponent<RigBuilder>();
            rb.layers.Clear();
            // RigBuilder.RigLayer is not a nested type in 1.3.0 either, so the layer is built from whatever
            // element type the list actually holds.
            var elem = rb.layers.GetType().GetGenericArguments()[0];
            var layer = System.Activator.CreateInstance(elem, new object[] { rig, true });
            ((System.Collections.IList)rb.layers).Add(layer);
            if (wasActive) go.SetActive(true);
            rb.Build();
            Debug.Log("SHOTS: sk vm rigbuilder built, layers " + rb.layers.Count);

            Debug.Log("SHOTS: sk vm rig armLen " + armLen.ToString("F3")
                      + " bones " + upR.name + "/" + midR.name + "/" + handR.name);
            return true;
        }
        catch (System.Exception e)
        {
            if (wasActive) go.SetActive(true);
            Debug.Log("SHOTS: sk vm rig failed " + e.GetType().Name + " " + e.Message);
            return false;
        }
    }

    static void AddToRig(Rig rig, IRigConstraint constraint)
    {
        try
        {
            var add = typeof(Rig).GetMethod("AddConstraint");
            if (add != null) { add.Invoke(rig, new object[] { constraint }); return; }
            var fld = typeof(Rig).GetField("m_Constraints", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var list = fld != null ? fld.GetValue(rig) as System.Collections.IList : null;
            if (list != null) { list.Add(constraint); return; }
            Debug.LogWarning("SHOTS: sk vm could not add a constraint to the rig");
        }
        catch (System.Exception e) { Debug.LogWarning("SHOTS: sk vm AddToRig failed " + e.Message); }
    }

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

    static Bounds WorldBounds(Transform t)
    {
        var rs = t.GetComponentsInChildren<Renderer>(true);
        if (rs.Length == 0) return new Bounds(t.position, Vector3.one * 0.01f);
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) if (rs[i] != null) b.Encapsulate(rs[i].bounds);
        return b;
    }
}
