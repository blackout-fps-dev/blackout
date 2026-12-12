using System.Collections.Generic;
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
    public float NearClip = 0.30f;
    public float BodyHeight = 1.80f;   // the soldier is normalised to this, measured from its own renderers
    // where in the hand the grip sits. 0 is the wrist bone, 1 is the knuckles of the middle finger: a rifle
    // grip is in the palm, nearer the knuckles than the wrist. The two points are both read off the rig, so
    // this is the one number in the file and it says what it means.
    public float PalmBlend = 0.65f;
    // WHERE THE HAND HAS TO BE, IN CAMERA SPACE. The first build of this scene put the head on the camera
    // and stopped there; a Mixamo pose hangs the arms about 1.4 m below the head, so the hand, and the
    // weapon in it, sat under the bottom edge of the screen and the phone showed an empty frame with the
    // report drawn on top of it (measured in that apk: GUN 2400x0 px, HAND y -1.41). What has to be in
    // front of the eye is the hand, so the soldier is slid until the hand lands here.
    public float HandForward = 0.50f, HandBelow = 0.25f, HandRight = 0.16f;

    Camera cam;
    GameObject soldier;
    Animator anim;
    Transform weapon, gunGrip, gunMuzzle, rightHand, head;
    Renderer[] soldierRenders;
    Renderer[] gunRenders;

    float aim, handToGrip = -1f, wristToGrip = -1f, modelHeight = -1f, modelScale = 1f;
    Vector3 handToEye = new Vector3(0f, 0f, -1f);
    string gripSource = "-";
    bool aimed, reloading, ready;
    float reloadT;
    Vector2 look, lastPos;
    string stateReport = "-", sizeReport = "-", rigReport = "-", animReport = "-", handReport = "-";
    readonly List<string> problems = new List<string>();

    void Start()
    {
        Application.targetFrameRate = 60;
        cam = GetComponentInChildren<Camera>(true);
        if (cam == null) { problems.Add("no camera in the scene"); return; }
        cam.nearClipPlane = NearClip;
        cam.fieldOfView = HipFov;

        var key = new GameObject("Key").AddComponent<Light>();
        key.type = LightType.Directional; key.intensity = 1.1f; key.color = new Color(1f, 0.96f, 0.90f);
        key.transform.rotation = Quaternion.Euler(35f, -140f, 0f);
        var fill = new GameObject("Fill").AddComponent<Light>();
        fill.type = LightType.Directional; fill.intensity = 0.4f; fill.color = new Color(0.6f, 0.72f, 0.9f);
        fill.transform.rotation = Quaternion.Euler(-10f, 40f, 0f);

        // A BOX, NOT A QUAD. The quad was rotated 180 degrees about Y, which turns its one face away from
        // the camera, and a single-sided quad then draws nothing at all: the wall that was supposed to be
        // behind the arms was simply not there in the apk. A box has a face on every side, so the wall
        // cannot depend on which way a plane's normal happens to point.
        var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.name = "Wall";
        // DestroyImmediate in the editor: the smoke check and the capture both run the rig from edit mode,
        // where Destroy() is refused with "Destroy may not be called from edit mode" and the wall keeps a
        // collider. In a player the two are the same thing to the caller.
        var wallCol = wall.GetComponent<Collider>();
        if (wallCol != null) { if (Application.isPlaying) Destroy(wallCol); else DestroyImmediate(wallCol); }
        wall.transform.SetParent(transform, false);
        wall.transform.position = new Vector3(0f, 0f, 1.6f);
        wall.transform.localRotation = Quaternion.identity;
        wall.transform.localScale = new Vector3(4f, 3f, 0.05f);

        BuildArms();
        if (ready) BuildWeapon();
        Report();
    }

    // 1 and 2: the soldier, its animator, and the arms-only controller
    void BuildArms()
    {
        var prefab = Resources.Load<GameObject>("Models/Soldier/swat_guy_clean");
        if (prefab == null) { problems.Add("Models/Soldier/swat_guy_clean is not in Resources"); return; }
        soldier = Instantiate(prefab);
        soldier.name = "FP_Soldier";
        soldier.transform.SetParent(cam.transform, false);
        soldier.transform.localPosition = Vector3.zero;
        soldier.transform.localRotation = Quaternion.identity;

        anim = soldier.GetComponentInChildren<Animator>();
        if (anim == null) { problems.Add("the soldier has no Animator"); return; }
        if (anim.avatar == null || !anim.avatar.isValid || !anim.avatar.isHuman)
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
        if (ctrl != null) anim.runtimeAnimatorController = ctrl;
        anim.applyRootMotion = false;
        anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        rightHand = anim.GetBoneTransform(HumanBodyBones.RightHand);
        head = anim.GetBoneTransform(HumanBodyBones.Head);
        if (rightHand == null) { problems.Add("the avatar resolved no RightHand bone"); return; }
        if (head == null) { problems.Add("the avatar resolved no Head bone"); return; }

        // the soldier is normalised to a human height, measured from its own renderers. Mixamo files arrive
        // at whatever unit their author used, and an arm that is 100x too big is the same picture as an arm
        // that is missing.
        soldierRenders = soldier.GetComponentsInChildren<Renderer>(true);
        float tall = 0f;
        foreach (var r in soldierRenders) if (r != null) tall = Mathf.Max(tall, r.bounds.size.y);
        modelHeight = tall;
        if (tall > 0.05f)
        {
            modelScale = BodyHeight / tall;
            soldier.transform.localScale = Vector3.one * modelScale;
        }
        else problems.Add("the soldier measured " + tall.ToString("F2") + " m tall, too small to normalise");

        // the head goes to the eye first, the same way the old rig placed its Head_Cam: measured, not typed
        Vector3 headLocal = soldier.transform.InverseTransformPoint(head.position);
        soldier.transform.localPosition = -(Vector3.Scale(headLocal, soldier.transform.localScale));

        // the legs and the head are collapsed rather than hidden: one skinned mesh cannot be cut, and a
        // shin drawn at the bottom of the frame reads as a second person in the shot
        foreach (var b in new[] { HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot, HumanBodyBones.Head })
        {
            var t = anim.GetBoneTransform(b);
            if (t != null) t.localScale = Vector3.one * 0.001f;
        }

        // THE POSE HAS TO BE APPLIED BEFORE THE HAND CAN BE PLACED. anim.Play alone only queues the state;
        // anim.Update(0) applies the first frame of the clip so rightHand.position is the posed hand and not
        // the rest pose the model was imported in.
        // with no controller there is nothing to play, and Animator.Play on an empty animator only logs
        if (anim.runtimeAnimatorController != null) { anim.Play("idle", 0, 0f); anim.Update(0f); }
        PlaceHand();
        ready = true;
        Debug.Log("FPARMS: soldier up, scale " + modelScale.ToString("F3") + " (measured " + modelHeight.ToString("F2")
            + " m tall), right hand " + rightHand.name + ", head " + head.name + ", near " + NearClip.ToString("F2") + " m");
    }

    // the soldier slides until the right hand sits where a viewmodel's hand belongs: in front of the eye,
    // a little below it, a little to the right. Camera space, so +z is forward and -y is down.
    void PlaceHand()
    {
        if (rightHand == null || cam == null) return;
        Vector3 want = new Vector3(HandRight, -HandBelow, HandForward);
        Vector3 have = cam.transform.InverseTransformPoint(rightHand.position);
        soldier.transform.localPosition += want - have;
        handToEye = cam.transform.InverseTransformPoint(rightHand.position);
        Debug.Log("FPARMS: hand in camera space " + handToEye.ToString("F3") + " (wanted " + want.ToString("F3") + ")");
    }

    // 3: the weapon is a child of the right hand bone, and its grip socket is put on that bone
    void BuildWeapon()
    {
        var prefab = Resources.Load<GameObject>("ViewmodelTest/gun_rifle_ak47_akm");
        if (prefab == null) { problems.Add("ViewmodelTest/gun_rifle_ak47_akm is not in Resources"); return; }
        var go = Instantiate(prefab, rightHand, false);
        go.name = "FP_Weapon";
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
        var palmBone = anim.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
        Vector3 palmPoint = palmBone != null
            ? Vector3.Lerp(rightHand.position, palmBone.position, PalmBlend)
            : rightHand.position + rightHand.forward * 0.07f;

        // the barrel points where the camera looks, and the grip socket sits on the palm. Both are measured
        // against the camera and the bones at this moment; neither is a number copied out of the model file.
        Vector3 axis = cam.transform.forward;
        Vector3 gunAxis = gunMuzzle.position - gunGrip.position;
        if (gunAxis.sqrMagnitude < 1e-6f) { problems.Add("the weapon's muzzle and grip are the same point"); return; }
        weapon.rotation = Quaternion.FromToRotation(gunAxis.normalized, axis) * weapon.rotation;

        Vector3 gunUp = Vector3.ProjectOnPlane(weapon.up, axis);
        Vector3 wantUp = Vector3.ProjectOnPlane(cam.transform.up, axis);
        if (gunUp.sqrMagnitude > 1e-6f && wantUp.sqrMagnitude > 1e-6f)
            weapon.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(gunUp, wantUp, axis), axis) * weapon.rotation;

        weapon.position += palmPoint - gunGrip.position;
        handToGrip = Vector3.Distance(palmPoint, gunGrip.position);
        wristToGrip = Vector3.Distance(rightHand.position, gunGrip.position);
        gripSource = palmBone != null ? "palm " + palmBone.name + " blend " + PalmBlend.ToString("F2") : "wrist + forward 0.07 m";
        Debug.Log("FPARMS: weapon is a child of " + rightHand.name + ", grip on " + gripSource
            + ", palm to grip " + handToGrip.ToString("F3") + " m, wrist to grip " + wristToGrip.ToString("F3") + " m");
    }

    void Update()
    {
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
}
