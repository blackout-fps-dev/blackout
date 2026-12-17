using System.Collections.Generic;
using UnityEngine;

// THE ACR PAIR AS THE GAME'S VIEWMODEL.
//
// One skinned set on one 81-joint skeleton: the first-person arms and the rifle (plus silencer, scope and
// magazine) are rigged together, so the hands cannot come away from the weapon. The eight clips the model
// carries are Draw, OneShot, Walk, Run, Reload_Fast, rifle_inspect, Shoot and Idle - there is no aim idle
// and no aim in/out, so the aimed pose is made here, from the geometry, the way the AK rig did it.
//
// NOTHING IN THIS CLASS IS A TYPED CONSTANT TAKEN FROM ANOTHER WEAPON. The forward axis, the up axis and
// the sight line are measured off this model's own renderers on the frame it is built, and logged, so a
// wrong number shows up in the log instead of in a picture.

// EVERY NUMBER THE VIEWMODEL'S MOTION USES, IN ONE PLACE. The look is ours; the recoil numbers are the
// combat team's, so they stay separate: this class only says how far the weapon moves and how fast it
// comes back, never how hard the weapon hits.
[System.Serializable]
public class AcrFeel
{
    [Header("shot")]
    public float KickUp = 0.030f;      // metres the muzzle jumps on one shot
    public float KickPitch = 2.4f;     // degrees of muzzle rise on one shot
    public float KickBack = 0.012f;    // metres the weapon is pushed back into the shoulder
    public float KickReturn = 4.0f;    // per second - 4.0 settles in 0.25 s, the settle acr-5 sets
    public float CameraFollow = 0.25f; // the share of the kick the camera takes, 20-30% reads right
    public float ReferenceKickDeg = 0.798f; // top of the recoil table: that round is a full kick

    [Header("breath")]
    public float BreathAmp = 0.004f;   // metres, only while aiming
    public float BreathHz = 0.22f;
    public float BreathRollDeg = 0.35f;

    [Header("movement")]
    public float WalkBobAmp = 0.013f;  // metres
    public float WalkBobHz = 1.7f;
    public float RunBobMul = 1.6f;

    [Header("turn lag")]
    public float TurnLagDeg = 7f;      // how far the weapon trails a fast turn
    public float TurnLagDamp = 9f;     // how fast it catches up
}

public class AcrViewmodel : MonoBehaviour
{
    public const string ResourcePath = "ViewmodelTest/acr";
    public const int VMLayer = 30;

    public bool Ready { get; private set; }
    public string Failure { get; private set; } = "";
    // THE ANCHOR IS OURS; THE PREFAB IS THE CLIP'S. The glTF clips animate the imported prefab's own root -
    // its rotation and its scale - so a pose written on that object is overwritten the moment the animation
    // samples. That is why the barrel stayed vertical however the root was rotated. The prefab now hangs
    // under an empty anchor, the clips keep their root, and every pose is written on the anchor.
    public Transform Root { get; private set; }
    public Transform Model { get; private set; }
    public Camera VmCamera { get; private set; }
    public float HipFov = 66.5f, AdsFov = 50f;
    // THE PAIR IS SIZED BY THE FRAME, NOT BY THE FILE. At true scale the rifle is 1.34 m and the phone's
    // visible height at 0.6 m is about 0.8 m, so the weapon filled the frame and the arm filled the rest.
    public float PairScale = 1.0f;   // true scale: anchored by the shoulder, not shrunk to fit

    // THE CLIPS COME FROM THE ASSET AND HAVE TO BE IN PLACE BEFORE ANYTHING IS MEASURED. The Idle clip
    // animates the armature node's scale as well as the bones, so the model's size at rest is not its size
    // once posed - the pair measures 121 m at rest and about 1.2 m animated. Everything below is therefore
    // measured on the posed model, not the bind pose.
    public static AnimationClip[] PendingClips;
    Animation anim;
    Transform rifle, silencer, scope;
    Vector3 hipPos;
    Quaternion hipRot;
    Vector3 aimPos;
    Quaternion aimRot;
    float aim01;
    float aimLogged = -1f;

    public static GameObject LoadPrefab()
    {
        return Resources.Load<GameObject>(ResourcePath);
    }

    // ---- SWAPPING THE ARMS ONTO THE SAME WEAPON. The pair ships with its own arms, and those arms are not
    // the weapon's own: they are a separate first-person arm set, so the sleeve and the scale do not match
    // the rifle. This mounts another free arm pack on the same weapon instead of the shipped arms, by
    // lining the pack's two hands up with the weapon's own two hand bones. The weapon itself is untouched.
    Transform swapRoot;
    // The pack's right-hand bone, exposed for the acceptance test: move it and see whether the drawn hand
    // follows. If the picture does not change, that bone is not the one deforming the hand and no amount of
    // aligning it will put the hand on the grip.
    public Transform SwappedRightHand { get; private set; }
    // THE LEFT ARM, SOLVED BY TWO-BONE IK. Turning the whole pack as one rigid body can never put both hands
    // on the weapon: the left hand needs its own shoulder and elbow. The chain below is the pack's own left
    // arm, and the target is the weapon's own left-hand bone, so the hand is solved onto the weapon instead
    // of being dragged there by the wrist alone.
    Transform ikUpperL, ikMidL, ikEndL, ikTargetL;
    public string IkReport = "no ik";

    // ---- THE MODEL SWAP. The weapon's own arm set would not show a left hand, so the arms are replaced by a
    // free CC0 first-person arm rig (WRAD ARMS, 1200 tris, IK armature, no attribution required) mounted on
    // the same weapon. The weapon's own arm mesh is switched off and the rifle is left exactly as it is. The
    // pack is fitted by a two-point similarity: its right and left wrist bones are made to land on the
    // weapon's own right and left hand bones, which is where the weapon was modelled to be held, so both
    // hands are on the weapon by construction instead of by a solver.
    Transform wradRoot, wradWristR, wradWristL, wradHandR, wradHandL;
    // The swap path pins the grip to a fixed spot in front of the lens instead of trusting the pose the
    // weapon was authored in, which put the hands out of frame and out of the arms' reach. ApplyPose adds
    // this on top of the hip/aim pose.
    public Vector3 PoseOffset = Vector3.zero;
    // CAPTURE ONLY: metres added to the pair's place in the lens's own space, after the pose maths and
    // after the IK accumulator have had their say, so nothing can overwrite it. This is the knob that
    // moves the viewmodel in the frame: PoseOffset is an accumulator the hand solve keeps writing to.
    public Vector3 CapExtra = Vector3.zero;
    // CAPTURE ONLY: the euler PinAkm applies. PinAkm rewrites the rig's rotation every frame, so setting
    // akmRoot.localRotation from outside is overwritten within one frame - which is why the last run's four
    // rotations all photographed the same upright rifle.
    // THE BARREL IS THE MODEL'S LOCAL +Y, measured from the file rather than guessed: the silencer sits at
    // y 65.9 and the body centre at y 7.6, so the rifle runs along +Y, and the scope at z -18.7 against the
    // magazine at z +3.7 puts the model's up at -Z. A yaw of 90 turns a +Y barrel about its own axis, which
    // is why five runs of yaw and pitch sweeps barely moved it: the one rotation that points the barrel at
    // the view is a pitch of +90 about X, which sends +Y to +Z (the camera's forward) and -Z to +Y (up).
    // MEASURED, NOT ASSUMED. Run 108 printed the drawn rifle's own long axis against the camera forward for
    // each candidate: the shipped mount read angle 90.0 and 74 per cent of the frame width, which is the rifle
    // lying across the screen; (90, 90, 0) read angle 0.0 and 28 per cent, which is the barrel down the view;
    // (90, -90, 0) read 180, the muzzle pointing at the camera. So the quarter turn is needed and this is its
    // sign.
    Vector3 capAkmEuler = new Vector3(90f, 90f, 0f);
    // CAPTURE ONLY: a pitch about the camera's right axis, applied AFTER the yaw. The euler's own pitch is
    // applied before the yaw, so on a rig yawed 90 degrees it rolls the rifle about its own barrel instead of
    // lowering the muzzle - which is why -12 and +12 changed almost nothing. A world-space pitch after the
    // yaw is the one that tips the barrel down.
    float capPitchDeg;
    public void CapAkmEuler(Vector3 e) { capAkmEuler = e; Debug.Log("SHOTS: akm euler in use " + e.ToString("F0")); }
    public void CapAkmPitch(float deg) { capPitchDeg = deg; Debug.Log("SHOTS: akm world pitch " + deg.ToString("F1")); }
    // CAPTURE ONLY: the mounted rig's local rotation, so one build can photograph the rotation candidates.
    public void CapAkmRot(Vector3 euler)
    {
        if (akmRoot == null) return;
        akmRoot.localRotation = Quaternion.Euler(euler);
        Vector3 cf = VmCamera != null ? VmCamera.transform.forward : Vector3.forward;
        Debug.Log("SHOTS: akm rot set " + euler.ToString("F0") + " -> vs camForward right "
                  + Vector3.Angle(akmRoot.right, cf).ToString("F1") + " up "
                  + Vector3.Angle(akmRoot.up, cf).ToString("F1") + " fwd "
                  + Vector3.Angle(akmRoot.forward, cf).ToString("F1"));
    }
    // The pose code re-enables the old scope renderer every frame (HideScopeWhenAiming), which is why one
    // renderer of the old weapon kept coming back on in the aiming frames even after the rig switched it off.
    // While another viewmodel owns the frame, the old one is not touched at all.
    public bool SuppressOldViewmodel;

    // ---- THE WHOLE VIEWMODEL FROM ONE ASSET. Not arms glued onto our rifle: a single free rigged asset that
    // already carries both arms, both hands and the AKM, with Idle, Reload and Shoot clips. 7,679 triangles,
    // 28 joints, complete left and right chains. Our own weapon is switched off and this takes its place.
    Transform akmRoot;
    bool akmBarrelLogged;
    // THE BARREL, MEASURED ON THE THING THAT IS ACTUALLY DRAWN. The residual that was printed before was
    // built from an assumption about which local axis is the barrel, so it could read 0.0 while the rifle lay
    // across the screen. This measures the vector between two mesh centres that cannot be argued with - the
    // silencer minus the body - in world space, against the camera's forward, and projects the same pair onto
    // the screen so the number is pixels of frame width.
    Renderer akmRifleR;
    bool akmPartsFound;
    float akmDiagAt = -999f;
    // THE HANDS ARE BONES IN THE SAME RIG, SO THEY CAN BE MOVED. The pair is one skinned mesh on one
    // skeleton and the imported idle leaves the support hand at the magazine well and the trigger hand out
    // on the stock. These are the two chains and the two grip points, in the rig's own space, measured off
    // the rifle's own meshes: the handguard ahead of the receiver, the pistol grip behind the magazine.
    Transform akmUpL, akmMidL, akmHandL, akmUpR, akmMidR, akmHandR;
    Transform akmCtrlL, akmCtrlR;
    SkinnedMeshRenderer akmArmsSmr;
    bool akmArmsTrimmed;
    Vector3 akmGripL, akmGripR;
    bool akmHandsReady, akmHandsLogged;
    public string AkmHandsReport = "akm hands: not wired";
    float akmBaseLongest;   // longest side of the rig measured once at scale 1
    float akmScaleK;        // the scale the rig is currently drawn at
    // THE SIGHT ANCHOR IS THE AIM. An empty at the rear sight, with +Z down the barrel and +Y up: aiming
    // puts that point on the lens axis instead of sliding the rig to a number I typed, so it holds for any
    // weapon that carries the anchor.
    public Transform SightAnchor;
    public float SightDistance = 0.18f;   // eye to rear sight, metres
    // sway: the pair lags the camera instead of being welded to it
    public float SwayAmount = 0.6f, SwaySmooth = 10f, AdsSwayScale = 0.2f;
    Vector2 sway;
    Quaternion swayCamRot;
    bool swayReady;
    Vector3 akmHipPoint = new Vector3(0.06f, -0.18f, 0.55f);
    Vector3 akmAimPoint = new Vector3(0.00f, -0.10f, 0.42f);
    public static AnimationClip[] PendingAkmClips;
    // The rig's clips are sub-assets of the glb. In the editor the AssetDatabase hands them out; in a player
    // build Resources does not, so this tries Resources and the rig simply stands in its authored pose if
    // nothing comes back - the pose the approved frames were taken in.
    public static AnimationClip[] LoadRigClips(string dir)
    {
        var clips = Resources.LoadAll<AnimationClip>(dir);
        return clips != null && clips.Length > 0 ? clips : null;
    }

    public static bool RigAvailable(string path) { return Resources.Load<GameObject>(path) != null; }
    public string AkmReport = "no akm";
    Transform wradBicepR, wradForearmR, wradBicepL, wradForearmL;
    public string WradReport = "no wrad";
    // True when a rig is mounted. The capture pass reads it BEFORE it mounts anything itself, which is the
    // only way to tell whether the game's own code put the rig in the frame or the capture did.
    public bool RigMounted { get { return akmRoot != null; } }

    // What the rig is doing right now, for the capture report: the field of view the game asked for, the
    // distance the pin resolved to, and where the hands are in the lens's own space. A frame without these
    // numbers is a picture with no evidence attached to it.
    public string AkmStatus()
    {
        if (akmRoot == null) return "rig status: not mounted";
        float fovNow = VmCamera != null ? VmCamera.fieldOfView : 0f;
        float distScale = Mathf.Tan(65f * 0.5f * Mathf.Deg2Rad) / Mathf.Tan(Mathf.Clamp(fovNow, 20f, 110f) * 0.5f * Mathf.Deg2Rad);
        float eyeToRig = Vector3.Distance(VmCamera.transform.position, akmRoot.position);
        float eyeToSight = SightAnchor != null ? Vector3.Distance(VmCamera.transform.position, SightAnchor.position) : 0f;
        return "rig status: gun fov " + fovNow.ToString("F1") + " world " + FpsSettings.fov.ToString("F0")
             + " aim " + aim01.ToString("F2") + " sight " + (SightAnchor != null ? "yes" : "NO")
             + " rig " + eyeToRig.ToString("F3") + " eyeToSight " + eyeToSight.ToString("F3") + " scale " + akmScaleK.ToString("F5")
             + " near " + (VmCamera != null ? VmCamera.nearClipPlane.ToString("F3") : "?");
    }

    // THE RIG IS PINNED TO THE LENS, NOT TO THE POSE. Hung off Root it inherited the weapon pose, so in
    // aiming the pack sat off centre and canted. Every frame it is turned to face the view and its middle is
    // put on a fixed point in the lens's own space, hip and aiming points apart, which is what a viewmodel
    // needs: the weapon does not follow the world weapon's pose, it is the picture.
    void PinAkm()
    {
        if (akmRoot == null || VmCamera == null) return;
        // THE PLAYER'S FIELD OF VIEW DRIVES THE RIG. A viewmodel pinned at a fixed distance shrinks as the
        // view widens, which reads as the weapon walking away from the player. The distance is therefore
        // divided by tan(fov/2), the exact amount that keeps its size on screen the same at every setting:
        // wider view, closer rig. The near plane is small enough that closer never clips it.
        HipFov = Mathf.Clamp(FpsSettings.fov - 15f, 40f, 100f);
        // the aimed weapon field of view follows the same slider, so moving it mid-game keeps the pair
        // fifteen degrees under the world at the hip and twenty five under it aimed
        AdsFov = Mathf.Clamp(FpsSettings.fov - 25f, 30f, 70f);
        float fovNow = Mathf.Clamp(VmCamera.fieldOfView, 20f, 110f);
        float distScale = Mathf.Tan(65f * 0.5f * Mathf.Deg2Rad) / Mathf.Tan(fovNow * 0.5f * Mathf.Deg2Rad);
        var rs = akmRoot.GetComponentsInChildren<Renderer>(true);
        if (rs.Length == 0) return;

        // ---- THE HIP POSE, AS BEFORE: turned to face the lens with its middle on the hip point.
        Vector3 want = VmCamera.transform.TransformPoint(akmHipPoint * distScale);
        akmRoot.rotation = VmCamera.transform.rotation * Quaternion.Euler(capAkmEuler);
        // THE NUMBER THAT SAYS THE MOUNT IS RIGHT, PRINTED RATHER THAN ASSUMED. The barrel is the model's
        // local +Y; after the rotation it should lie along the lens's forward axis, and the model's -Z should
        // be the lens's up. Both angles are logged once per mount, so a run either shows 0.0 and 0.0 or
        // shows exactly how far off the mount is.
        if (!akmBarrelLogged)
        {
            akmBarrelLogged = true;
            Vector3 camF = VmCamera.transform.forward, camU = VmCamera.transform.up;
            Vector3 bWorld = akmRoot.rotation * Vector3.up;
            Vector3 uWorld = akmRoot.rotation * Vector3.back;
            Debug.Log("SHOTS: akm barrel local (0.000, 1.000, 0.000) world " + bWorld.ToString("F3")
                      + " residual " + Vector3.Angle(bWorld, camF).ToString("F1")
                      + " deg, up world " + uWorld.ToString("F3")
                      + " residual " + Vector3.Angle(uWorld, camU).ToString("F1") + " deg");
        }
        if (Mathf.Abs(capPitchDeg) > 0.01f)
            akmRoot.rotation = Quaternion.AngleAxis(capPitchDeg, VmCamera.transform.right) * akmRoot.rotation;
        if (Time.time - akmDiagAt > 1f) { akmDiagAt = Time.time; AkmBarrelReport(); }
        Bounds b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        akmRoot.position += want - b.center;
        Vector3 hipP = akmRoot.position; Quaternion hipR = akmRoot.rotation;

        // ---- THE AIMED POSE, FROM THE ANCHOR AND NOT FROM A NUMBER. Rotate the rig until the anchor's
        // forward matches the lens, then slide it until the anchor sits SightDistance in front of the eye on
        // the lens axis. That is the whole aiming model, and it is why it holds for any weapon: move the
        // anchor and the aim follows.
        Vector3 adsP = hipP; Quaternion adsR = hipR;
        if (SightAnchor != null)
        {
            var camT = VmCamera.transform;
            Quaternion q = camT.rotation * Quaternion.Inverse(SightAnchor.rotation);
            Vector3 target = camT.position + camT.forward * SightDistance;
            Vector3 anchorNow = hipP + q * (SightAnchor.position - hipP);
            adsR = q * hipR;
            adsP = hipP + (target - anchorNow);
            // the same screen-size correction the hip pose gets, applied about the eye so the sight stays
            // exactly on the axis while the pair comes closer at a wide field of view
            adsP = camT.position + (adsP - camT.position) * distScale;
        }

        akmRoot.rotation = Quaternion.Slerp(hipR, adsR, aim01);
        akmRoot.position = Vector3.Lerp(hipP, adsP, aim01);

        // ---- SWAY, AROUND THE EYE. The pair lags the camera by a few degrees instead of being welded to
        // it, and the lag shrinks to a fifth when aiming so the sight does not swim off the target.
        Quaternion camRotNow = VmCamera.transform.rotation;
        if (!swayReady) { swayCamRot = camRotNow; swayReady = true; }
        Vector3 d = (Quaternion.Inverse(swayCamRot) * camRotNow).eulerAngles;
        swayCamRot = camRotNow;
        Vector2 swayTarget = new Vector2(Mathf.Clamp(Mathf.DeltaAngle(0f, d.y), -5f, 5f),
                                         Mathf.Clamp(Mathf.DeltaAngle(0f, d.x), -5f, 5f)) * SwayAmount;
        sway = Vector2.Lerp(sway, swayTarget, 1f - Mathf.Exp(-SwaySmooth * Time.deltaTime));
        float sScale = Mathf.Lerp(1f, AdsSwayScale, aim01);
        Quaternion swayRot = Quaternion.Euler(-sway.y * sScale, -sway.x * sScale, 0f);
        akmRoot.position = VmCamera.transform.position + swayRot * (akmRoot.position - VmCamera.transform.position);
        akmRoot.rotation = swayRot * akmRoot.rotation;
    }

    void LateUpdate()
    {
        PinAkm();
        SolveAkmHands();
        AlignWrad();
        // AFTER the Animator has written its pose, or it simply overwrites this every frame.
        if (ikUpperL == null || ikMidL == null || ikEndL == null || ikTargetL == null) return;
        Vector3 a = ikUpperL.position, b = ikMidL.position, c = ikEndL.position, t = ikTargetL.position;
        float lab = Vector3.Distance(a, b), lcb = Vector3.Distance(b, c);
        if (lab < 1e-4f || lcb < 1e-4f) return;
        float lat = Mathf.Clamp(Vector3.Distance(a, t), Mathf.Abs(lab - lcb) + 1e-3f, lab + lcb - 1e-3f);
        // aim the whole chain at the target
        Vector3 ac = (c - a).normalized;
        Vector3 at = (t - a).normalized;
        if (ac.sqrMagnitude > 1e-6f && at.sqrMagnitude > 1e-6f)
            ikUpperL.rotation = Quaternion.FromToRotation(ac, at) * ikUpperL.rotation;
        // then open or close the elbow so the hand reaches the distance
        b = ikMidL.position; c = ikEndL.position;
        float cur = Vector3.Distance(a, c);
        float want = lat;
        if (cur > 1e-4f)
        {
            Vector3 axis = Vector3.Cross(c - a, b - a);
            if (axis.sqrMagnitude > 1e-8f)
            {
                float ang = Mathf.Acos(Mathf.Clamp((lab * lab + cur * cur - lcb * lcb) / (2f * lab * cur), -1f, 1f))
                          - Mathf.Acos(Mathf.Clamp((lab * lab + want * want - lcb * lcb) / (2f * lab * want), -1f, 1f));
                ikUpperL.rotation = Quaternion.AngleAxis(ang * Mathf.Rad2Deg, axis.normalized) * ikUpperL.rotation;
            }
        }
        IkReport = "left hand gap " + Vector3.Distance(ikEndL.position, t).ToString("F3");
    }
    // THE HANDS ONTO THE WEAPON, AFTER THE ANIMATION HAS WRITTEN ITS POSE. Two-bone solves on the rig's own
    // arms, elbows out and down so the arms do not read as sticks, and the hand position logged in the rig's
    // space so a frame can be checked by number against the rifle's own bounds.
    // OFF UNTIL IT IS PROVEN. Run 109 solved both arms onto the measured grips and the result was worse than
    // the imported idle: the right hand ended 32 cm from its grip and an arm filled the frame in front of the
    // lens. The grip points and the bone chains are measured and logged, but the solve stays off until it can
    // be shown to land the hands where the grips are.
    public bool AkmHandsSolve = false;

    // THE CONTROLS, NOT THE FOREARMS. The hand bones hang off IK_Hand_Cntrl_L and IK_Hand_Cntrl_R, so moving
    // the forearm chain never carried them: run 109 left the right hand 32 cm from its grip. Each frame the
    // control is nudged by exactly the gap between where the hand is and where the grip is, which lands the
    // hand on the grip in one step if the hand really follows the control. Both positions are logged against
    // the grips, so the run says whether it worked instead of a frame having to.
    void SolveAkmHands()
    {
        if (!AkmHandsSolve) return;
        if (!akmHandsReady || akmRoot == null) return;
        Vector3 tL = akmRoot.TransformPoint(akmGripL);
        Vector3 tR = akmRoot.TransformPoint(akmGripR);
        if (akmCtrlL != null && akmHandL != null) akmCtrlL.position += tL - akmHandL.position;
        if (akmCtrlR != null && akmHandR != null) akmCtrlR.position += tR - akmHandR.position;
        if (!akmHandsLogged)
        {
            akmHandsLogged = true;
            float dL = akmHandL != null ? Vector3.Distance(akmHandL.position, tL) : -1f;
            float dR = akmHandR != null ? Vector3.Distance(akmHandR.position, tR) : -1f;
            Debug.Log("SHOTS: akm hands landed L" + akmRoot.InverseTransformPoint(akmHandL.position).ToString("F2")
                      + " R" + akmRoot.InverseTransformPoint(akmHandR.position).ToString("F2")
                      + " for grips L" + akmGripL.ToString("F2") + " R" + akmGripR.ToString("F2")
                      + " gapL " + (dL * 100f).ToString("F1") + "cm gapR " + (dR * 100f).ToString("F1") + "cm"
                      + " ctrlL " + (akmCtrlL != null ? akmRoot.InverseTransformPoint(akmCtrlL.position).ToString("F2") : "none")
                      + " ctrlR " + (akmCtrlR != null ? akmRoot.InverseTransformPoint(akmCtrlR.position).ToString("F2") : "none"));
        }
    }

    // THE FALLBACK, AND WHAT MOST SHOOTERS SHIP ANYWAY: keep the forearms and the hands, drop the upper arms so
    // nothing reaches into the lens. The cut is on the dominant bone of each vertex, so the sleeve keeps its own
    // cross-section instead of being sliced by a plane.
    public void TrimAkmArms()
    {
        if (akmArmsTrimmed || akmArmsSmr == null || akmArmsSmr.sharedMesh == null) return;
        akmArmsTrimmed = true;
        var mesh = akmArmsSmr.sharedMesh;
        var bones = akmArmsSmr.bones;
        if (bones == null || bones.Length == 0) return;
        bool[] keepBone = new bool[bones.Length];
        var dropped = new System.Text.StringBuilder();
        for (int i = 0; i < bones.Length; i++)
        {
            string n = bones[i] != null ? Norm(bones[i].name) : "";
            // HANDS ONLY. Dropping the upper arms was not enough: the sleeve that crosses the frame is the
            // forearm, so what is kept is the hand and nothing else - no shoulder, no upper arm, no forearm,
            // no twist bones. That leaves the weapon with the two hands on it and nothing reaching in.
            bool keepIt = n.Contains("hand");
            keepBone[i] = keepIt;
            if (!keepIt && dropped.Length < 300) dropped.Append(n).Append(' ');
        }
        var bw = mesh.boneWeights;
        var tris = mesh.triangles;
        if (bw == null || bw.Length == 0) return;
        bool[] keepVert = new bool[bw.Length];
        for (int i = 0; i < bw.Length; i++)
        {
            int best = bw[i].boneIndex0; float w = bw[i].weight0;
            if (bw[i].weight1 > w) { w = bw[i].weight1; best = bw[i].boneIndex1; }
            if (bw[i].weight2 > w) { w = bw[i].weight2; best = bw[i].boneIndex2; }
            if (bw[i].weight3 > w) { w = bw[i].weight3; best = bw[i].boneIndex3; }
            keepVert[i] = best >= 0 && best < keepBone.Length && keepBone[best];
        }
        var keep = new System.Collections.Generic.List<int>(tris.Length);
        for (int i = 0; i < tris.Length; i += 3)
            if (keepVert[tris[i]] || keepVert[tris[i + 1]] || keepVert[tris[i + 2]])
            { keep.Add(tris[i]); keep.Add(tris[i + 1]); keep.Add(tris[i + 2]); }
        mesh.triangles = keep.ToArray();
        Debug.Log("SHOTS: akm arms trimmed, kept " + (keep.Count / 3) + " of " + (tris.Length / 3)
                  + " triangles, dropped bones [" + dropped.ToString().Trim() + "]");
    }

    static string Norm(string n)
    {
        var sb = new System.Text.StringBuilder();
        foreach (char c in n.ToLowerInvariant())
            if (char.IsLetterOrDigit(c)) sb.Append(c);
        return sb.ToString();
    }

    // THE RIFLE IS ONE DRAWN MESH. The rig has two renderers, AKM_model and ArmModel, so there is no separate
    // silencer object to read a centre from: the parts are submeshes of one mesh. What can be measured on the
    // thing that is actually drawn is the mesh's own long axis and its two ends, in world space, which is the
    // same vector the silencer minus the body would give.
    void FindAkmParts()
    {
        akmPartsFound = false;
        if (akmRoot == null) return;
        foreach (var r in akmRoot.GetComponentsInChildren<Renderer>(true))
        {
            string nm = Norm(r.name);
            var smr = r as SkinnedMeshRenderer;
            string meshName = smr != null && smr.sharedMesh != null ? Norm(smr.sharedMesh.name) : "";
            var mf = r.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null) meshName = Norm(mf.sharedMesh.name);
            bool arms = nm.Contains("arm") || meshName.Contains("arms");
            if (!arms && (nm.Contains("akm") || nm.Contains("rifle") || meshName.Contains("rifle")))
                akmRifleR = r;
        }
        akmPartsFound = akmRifleR != null;
        if (!akmPartsFound) Debug.Log("SHOTS: akm barrel diag: no rifle renderer under the rig");
    }

    // Ask for one report on the next frame, from a pose that has just been set.
    public void AkmDiagNow() { akmDiagAt = -999f; }

    public string AkmBarrelReport()
    {
        if (!akmPartsFound) FindAkmParts();
        if (!akmPartsFound || VmCamera == null) return "barrel diag: no rifle mesh";
        Bounds wb = akmRifleR.bounds;
        Vector3 size = wb.size;
        // the long axis, in the renderer's own space, so a rifle held at an angle is measured along itself
        var smr = akmRifleR as SkinnedMeshRenderer;
        Vector3 axisLocal = Vector3.up;
        float meshLen = 0f;
        if (smr != null && smr.sharedMesh != null)
        {
            Vector3 ms = smr.sharedMesh.bounds.size;
            int ax = ms.x >= ms.y && ms.x >= ms.z ? 0 : (ms.y >= ms.z ? 1 : 2);
            axisLocal = ax == 0 ? Vector3.right : (ax == 1 ? Vector3.up : Vector3.forward);
            meshLen = ms[ax];
        }
        else
        {
            int ax = size.x >= size.y && size.x >= size.z ? 0 : (size.y >= size.z ? 1 : 2);
            axisLocal = ax == 0 ? Vector3.right : (ax == 1 ? Vector3.up : Vector3.forward);
            meshLen = size[ax];
        }
        Vector3 axisW = akmRifleR.transform.TransformDirection(axisLocal).normalized;
        float len = meshLen * Mathf.Abs(Vector3.Dot(akmRifleR.transform.lossyScale, axisLocal));
        if (len < 1e-4f) len = Mathf.Max(size.x, Mathf.Max(size.y, size.z));
        Vector3 centre = wb.center;
        // WHICH END IS THE MUZZLE. The trigger hand holds the back of a rifle, so the muzzle is the end farther
        // from the right hand; with no hand bone found the mesh's own +axis is used and the line says which.
        float sign = 1f;
        string signBy = "axis";
        if (akmHandR != null)
        {
            float dPlus = Vector3.Distance(centre + axisW * (len * 0.5f), akmHandR.position);
            float dMinus = Vector3.Distance(centre - axisW * (len * 0.5f), akmHandR.position);
            sign = dPlus >= dMinus ? 1f : -1f;
            signBy = "right hand";
        }
        Vector3 muzzle = centre + axisW * (len * 0.5f) * sign;
        Vector3 stock = centre - axisW * (len * 0.5f) * sign;
        Vector3 vec = muzzle - stock;
        Vector3 dir = vec.normalized;
        var cam = VmCamera.transform;
        float ang = Vector3.Angle(dir, cam.forward);
        float sx = Vector3.Dot(dir, cam.right), sy = Vector3.Dot(dir, cam.up);
        float signed = Mathf.Atan2(sx, sy) * Mathf.Rad2Deg;
        Vector3 pm = VmCamera.WorldToScreenPoint(muzzle), pst = VmCamera.WorldToScreenPoint(stock);
        float px = Vector2.Distance(new Vector2(pm.x, pm.y), new Vector2(pst.x, pst.y));
        float w = Mathf.Max(1f, VmCamera.pixelWidth);
        Debug.Log("SHOTS: akm barrel diag muzzle " + muzzle.ToString("F2") + " stock " + stock.ToString("F2")
                  + " vec " + vec.ToString("F3") + " len " + len.ToString("F2") + " by " + signBy
                  + " camFwd " + cam.forward.ToString("F3")
                  + " angle " + ang.ToString("F1") + " signed " + signed.ToString("F1")
                  + " screen " + px.ToString("F0") + "px of " + w.ToString("F0")
                  + " = " + (px / w * 100f).ToString("F0") + "% width");
        return "barrel angle " + ang.ToString("F1") + " screen " + px.ToString("F0");
    }

    // ---- WEAPON ONLY -------------------------------------------------------------------------------
    // No arms, no skeleton, no IK: one rifle measured on its own and put down the lens. The pack's models
    // are plain FBX with no rig, so the mount has to come from the mesh itself - its longest axis is the
    // barrel, the end with the smaller cross-section is the muzzle, and the side the vertex mass sits on is
    // the bottom. All three are measured once and logged, so a wrong guess shows up as a number.
    Transform wpnRoot;
    public string WeaponOnlyReport = "weapon only: not mounted";

    public string UseWeaponOnly(string resourcePath)
    {
        var prefab = Resources.Load<GameObject>(resourcePath);
        if (prefab == null) { WeaponOnlyReport = "weapon only: " + resourcePath + " not found"; Debug.Log("SHOTS: " + WeaponOnlyReport); return WeaponOnlyReport; }
        if (wpnRoot != null) { Object.DestroyImmediate(wpnRoot.gameObject); wpnRoot = null; }
        var go = Object.Instantiate(prefab);
        go.name = "WeaponOnly";
        SetLayer(go, VMLayer);
        wpnRoot = go.transform;
        wpnRoot.SetParent(Root, false);
        wpnRoot.localPosition = Vector3.zero;
        wpnRoot.localRotation = Quaternion.identity;
        wpnRoot.localScale = Vector3.one;

        // the ACR pair goes away: one weapon in the frame, not two
        if (akmRoot != null) { akmRoot.gameObject.SetActive(false); }

        // ONE MESH, MEASURED. Bounds in the model's own space, then the vertices themselves for the two
        // questions bounds cannot answer: which end is the muzzle and which way is down.
        var rs = wpnRoot.GetComponentsInChildren<Renderer>(true);
        if (rs.Length == 0) { WeaponOnlyReport = "weapon only: no renderers"; return WeaponOnlyReport; }
        Bounds lb = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) lb.Encapsulate(rs[i].bounds);
        Vector3 size = lb.size;
        int ax = size.x >= size.y && size.x >= size.z ? 0 : (size.y >= size.z ? 1 : 2);
        Vector3 axis = ax == 0 ? Vector3.right : (ax == 1 ? Vector3.up : Vector3.forward);
        int upAx = -1; float best = 0f;
        for (int i = 0; i < 3; i++) if (i != ax && size[i] > best) { best = size[i]; upAx = i; }
        if (upAx < 0) upAx = (ax + 1) % 3;
        Vector3 upAxis = upAx == 0 ? Vector3.right : (upAx == 1 ? Vector3.up : Vector3.forward);

        // the vertices, in the model's space, for the muzzle end and the down side
        Vector3 sum = Vector3.zero; int n = 0;
        float farPlus = 0f, farMinus = 0f;
        var mf = wpnRoot.GetComponentInChildren<MeshFilter>();
        if (mf != null && mf.sharedMesh != null)
        {
            var v = mf.sharedMesh.vertices;
            Vector3 c = mf.sharedMesh.bounds.center;
            for (int i = 0; i < v.Length; i += Mathf.Max(1, v.Length / 4000))
            {
                Vector3 d = v[i] - c;
                sum += d; n++;
                float along = Vector3.Dot(d, axis);
                float radial = (d - axis * along).magnitude;
                if (along > 0f) farPlus = Mathf.Max(farPlus, radial); else farMinus = Mathf.Max(farMinus, radial);
            }
        }
        Vector3 centroid = n > 0 ? sum / n : Vector3.zero;
        // the muzzle is the thinner end
        float muzzleSign = farPlus <= farMinus ? 1f : -1f;
        // the mass hangs below the bore, so up is away from the centroid's offset on the up axis
        float upSign = Vector3.Dot(centroid, upAxis) <= 0f ? 1f : -1f;
        Vector3 barrelLocal = axis * muzzleSign;
        Vector3 upLocal = upAxis * upSign;
        upLocal = (upLocal - barrelLocal * Vector3.Dot(upLocal, barrelLocal)).normalized;

        // the rotation that puts the measured barrel down the lens and the measured up on the lens's up
        Quaternion basis = Quaternion.LookRotation(barrelLocal, upLocal);
        Quaternion target = Quaternion.LookRotation(Vector3.forward, Vector3.up);
        wpnRoot.localRotation = Quaternion.Inverse(basis) * target;

        // the same framing point the pair was proved with, scaled the same way
        if (VmCamera != null)
        {
            float fovNow = Mathf.Clamp(VmCamera.fieldOfView, 20f, 110f);
            float distScale = Mathf.Tan(65f * 0.5f * Mathf.Deg2Rad) / Mathf.Tan(fovNow * 0.5f * Mathf.Deg2Rad);
            Vector3 want = VmCamera.transform.TransformPoint(new Vector3(0.06f, -0.18f, 0.55f) * distScale);
            Bounds wb2 = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) wb2.Encapsulate(rs[i].bounds);
            wpnRoot.position += want - wb2.center;
        }
        WeaponOnlyReport = "weapon only: " + resourcePath + " axis " + axis.ToString("F0") + " size " + size.ToString("F2")
                         + " muzzleSign " + muzzleSign.ToString("F0") + " radial " + farPlus.ToString("F2") + "/" + farMinus.ToString("F2")
                         + " upAxis " + upAxis.ToString("F0") + " upSign " + upSign.ToString("F0")
                         + " centroid " + centroid.ToString("F2");
        Debug.Log("SHOTS: " + WeaponOnlyReport);
        return WeaponOnlyReport;
    }

    public Transform SwappedRoot { get { return swapRoot; } }

    static Transform FindNamed(Transform root, string a, string b)
    {
        Transform best = null;
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
        {
            string n = t.name.ToLowerInvariant();
            if (n.Contains(a) || n.Contains(b)) { best = t; break; }
        }
        return best;
    }

    // THE HAND IS FOUND BY NAME AND SIDE, AND THE SIDE IS READ OFF THE SUFFIX. The first attempt matched
    // only "hand_r"/"hand.r" and the packs name their bones every way there is: Hand.R, hand_R, wrist_r,
    // palm_l. A pack whose hand was not found was left unmounted and its still showed the shipped arms, so
    // the search now takes hand, wrist or palm, and accepts _r/.r/right or _l/.l/left as the side.
    // WHERE THE HAND IS ACTUALLY DRAWN. A bone's transform and the skin it deforms are not the same thing:
    // every alignment so far put the pack's hand bone exactly on the weapon's hand bone and the drawn hand
    // still sat somewhere else. BakeMesh gives the mesh as it is currently skinned, so the vertices that
    // the hand bone actually holds can be averaged into the point the hand really occupies on screen.
    static Vector3 HandCentroid(SkinnedMeshRenderer smr, Transform bone, out int count)
    {
        count = 0;
        if (smr == null || smr.sharedMesh == null || smr.bones == null || bone == null) return Vector3.zero;
        int bi = -1;
        for (int i = 0; i < smr.bones.Length; i++) if (ReferenceEquals(smr.bones[i], bone)) { bi = i; break; }
        if (bi < 0) return Vector3.zero;
        var baked = new Mesh();
        try { smr.BakeMesh(baked, true); } catch { try { smr.BakeMesh(baked); } catch { return Vector3.zero; } }
        var verts = baked.vertices;
        var bw = smr.sharedMesh.boneWeights;
        Vector3 sum = Vector3.zero;
        for (int i = 0; i < verts.Length && i < bw.Length; i++)
        {
            var w = bw[i];
            float mine = 0f;
            if (w.boneIndex0 == bi) mine += w.weight0;
            if (w.boneIndex1 == bi) mine += w.weight1;
            if (w.boneIndex2 == bi) mine += w.weight2;
            if (w.boneIndex3 == bi) mine += w.weight3;
            if (mine <= 0.3f) continue;
            sum += verts[i];
            count++;
        }
        Object.DestroyImmediate(baked);
        if (count == 0) return Vector3.zero;
        return smr.transform.TransformPoint(sum / count);
    }

    static Transform FindHand(Transform root, bool left)
    {
        Transform best = null;
        int bestScore = -1;
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
        {
            string n = t.name.ToLowerInvariant();
            int score = n.Contains("hand") ? 3 : n.Contains("wrist") ? 2 : n.Contains("palm") ? 1 : -1;
            if (score < 0) continue;
            // A CONTROL BONE IS NOT THE HAND. The first pass took handIK.R and hand.R.control as the hand
            // itself, and those sit wherever the rig's IK solver put them, so the arm was mounted at the
            // right size and in the wrong place. Anything named ik, control, ctrl, target or effector is
            // scored below every real bone.
            if (n.Contains("ik") || n.Contains("control") || n.Contains("ctrl") || n.Contains("target") || n.Contains("effector"))
                score -= 10;
            bool isLeft = n.Contains("_l") || n.Contains(".l") || n.Contains("left") || n.EndsWith("l");
            bool isRight = n.Contains("_r") || n.Contains(".r") || n.Contains("right") || n.EndsWith("r");
            if (left && !isLeft) continue;
            if (!left && !isRight) continue;
            if (score > bestScore) { best = t; bestScore = score; }
        }
        return best;
    }

    // ---- THE SHIPPED GRIP. The weapon's own arms were modelled holding this rifle, so the grip is already
    // correct in the mesh; the only things wrong with them were that they rendered with no material and
    // that nothing tied the weapon to the hand. This keeps those arms, gives them a glove material instead
    // of a white one, and hangs the weapon on a socket under the right hand bone, so the animation moves the
    // arm and the arm carries the weapon.
    public Transform WeaponSocket { get; private set; }
    // Every bone the arms mesh is skinned to, in order, so the question "is there a complete left arm chain
    // in this model at all" can be answered from the artifact instead of guessed at.
    public string ArmBoneNames()
    {
        var sb = new System.Text.StringBuilder();
        foreach (var r in Model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            string mn = r.sharedMesh != null ? r.sharedMesh.name.ToLowerInvariant() : "";
            bool weaponPart = mn.Contains("_rifle") || mn.Contains("rifle_0") || mn.Contains("silencer")
                              || mn.Contains("scope") || mn.Contains("mag");
            if (weaponPart || r.bones == null) continue;
            sb.Append("[").Append(r.sharedMesh != null ? r.sharedMesh.name : r.name).Append(" bones=").Append(r.bones.Length).Append("] ");
            foreach (var b in r.bones) if (b != null) sb.Append(b.name).Append(' ');
            break;
        }
        return sb.ToString();
    }


    // TWO-BONE IK, ONCE, FOR ANY CHAIN. Aim the upper bone at the target, bend the elbow until the end
    // reaches it, then roll the whole chain about the shoulder-to-target line so the elbow points at the
    // pole hint instead of wherever the rest pose left it.
    static void SolveTwoBone(Transform up, Transform mid, Transform end, Vector3 target, Vector3 pole)
    {
        if (up == null || mid == null || end == null) return;
        Vector3 a = up.position, b = mid.position, c = end.position;
        float lab = Vector3.Distance(a, b), lcb = Vector3.Distance(b, c);
        if (lab < 1e-4f || lcb < 1e-4f) return;
        float reach = Mathf.Clamp(Vector3.Distance(a, target), Mathf.Abs(lab - lcb) + 1e-3f, lab + lcb - 1e-3f);
        Vector3 ac = (c - a).normalized, at = (target - a).normalized;
        if (ac.sqrMagnitude > 1e-6f && at.sqrMagnitude > 1e-6f)
            up.rotation = Quaternion.FromToRotation(ac, at) * up.rotation;
        b = mid.position; c = end.position;
        float cur = Vector3.Distance(a, c);
        if (cur > 1e-4f)
        {
            Vector3 axis = Vector3.Cross(c - a, b - a);
            if (axis.sqrMagnitude > 1e-8f)
            {
                float ang = Mathf.Acos(Mathf.Clamp((lab * lab + cur * cur - lcb * lcb) / (2f * lab * cur), -1f, 1f))
                          - Mathf.Acos(Mathf.Clamp((lab * lab + reach * reach - lcb * lcb) / (2f * lab * reach), -1f, 1f));
                up.rotation = Quaternion.AngleAxis(ang * Mathf.Rad2Deg, axis.normalized) * up.rotation;
            }
        }
        Vector3 line = target - a;
        if (line.sqrMagnitude > 1e-6f)
        {
            line.Normalize();
            Vector3 e1 = Vector3.ProjectOnPlane(mid.position - a, line);
            Vector3 e2 = Vector3.ProjectOnPlane(pole - a, line);
            if (e1.sqrMagnitude > 1e-8f && e2.sqrMagnitude > 1e-8f)
                up.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(e1, e2, line), line) * up.rotation;
        }
    }

    // THE HANDS ARE SOLVED, NOT FITTED. A rigid fit cannot hold a rifle: the two hands on a weapon sit
    // closer together than the pack's rest pose, and the first attempt proved it - the right wrist landed
    // exactly on the weapon's own right hand bone and the left was still 1.49 m away, because the whole
    // pack was being turned as one body. So the pack is mounted once at body scale with its shoulders
    // behind the lens, and every frame each wrist is solved onto the weapon's own hand bone by two-bone IK.
    void AlignWrad()
    {
        if (wradRoot == null || wradHandR == null) return;
        // THE GRIP GOES WHERE A GRIP BELONGS. Left where the file authored it, the weapon sat low and close
        // enough that both hands fell below the bottom edge and the arms could not reach them. The grip is
        // pinned to a fixed point in the lens's own space instead, hip and aiming points apart, so whatever
        // the pose maths does the hands stay in frame and within the arms' reach.
        if (VmCamera != null && Root != null && Root.parent != null)
        {
            Vector3 hipPoint = new Vector3(0.09f, -0.20f, 0.36f);
            Vector3 aimPoint = new Vector3(0.02f, -0.13f, 0.30f);
            Vector3 want = VmCamera.transform.TransformPoint(Vector3.Lerp(hipPoint, aimPoint, aim01));
            PoseOffset += Root.parent.InverseTransformVector(want - wradHandR.position);
        }
        Vector3 up = VmCamera != null ? VmCamera.transform.up : Vector3.up;
        Vector3 right = VmCamera != null ? VmCamera.transform.right : Vector3.right;
        if (wradHandR != null)
            SolveTwoBone(wradBicepR, wradForearmR, wradWristR, wradHandR.position,
                         wradHandR.position - up * 0.35f + right * 0.25f);
        if (wradHandL != null)
            SolveTwoBone(wradBicepL, wradForearmL, wradWristL, wradHandL.position,
                         wradHandL.position - up * 0.35f - right * 0.25f);
    }

    public string UseWradArms()
    {
        if (swapRoot != null) { Object.DestroyImmediate(swapRoot.gameObject); swapRoot = null; }
        ikUpperL = ikMidL = ikEndL = ikTargetL = null;
        if (wradRoot != null) { Object.DestroyImmediate(wradRoot.gameObject); wradRoot = null; }
        wradWristR = wradWristL = wradHandR = wradHandL = null;
        wradBicepR = wradForearmR = wradBicepL = wradForearmL = null;

        var prefab = Resources.Load<GameObject>("Hands/WradArms/arms");
        if (prefab == null) { WradReport = "wrad: prefab not found"; return WradReport; }
        var go = Object.Instantiate(prefab);
        go.name = "WradArms";
        SetLayer(go, VMLayer);

        // THE WEAPON'S OWN ARMS GO OFF, THE RIFLE STAYS. They are separate meshes on the same skeleton, so
        // the switch is per renderer and by mesh name: anything whose mesh is the arm set is hidden, the
        // rifle, silencer, scope and magazine are left on.
        int kept = 0, hidden = 0;
        foreach (var r in Model.GetComponentsInChildren<Renderer>(true))
        {
            string mn = r is SkinnedMeshRenderer sk && sk.sharedMesh != null ? sk.sharedMesh.name.ToLowerInvariant()
                                                                           : r.name.ToLowerInvariant();
            bool armPart = mn.Contains("arms") || mn.Contains("arm_");
            r.enabled = !armPart;
            if (armPart) hidden++; else kept++;
        }

        wradRoot = go.transform;
        wradRoot.SetParent(Root, false);
        wradRoot.localPosition = new Vector3(0f, -0.22f, -0.15f);
        wradRoot.localRotation = Quaternion.identity;
        wradRoot.localScale = Vector3.one;
        foreach (var t in go.GetComponentsInChildren<Transform>(true))
        {
            switch (t.name.ToLowerInvariant())
            {
                case "wrist.r": wradWristR = t; break;
                case "wrist.l": wradWristL = t; break;
                case "forearm.r": wradForearmR = t; break;
                case "forearm.l": wradForearmL = t; break;
                case "bicep.r": wradBicepR = t; break;
                case "bicep.l": wradBicepL = t; break;
            }
        }
        wradHandR = FindHand(Model, false);
        wradHandL = FindHand(Model, true);
        if (wradWristR == null || wradWristL == null) { WradReport = "wrad: no wrist bones in the pack"; return WradReport; }
        if (wradHandR == null || wradHandL == null) { WradReport = "wrad: no hand bones on the weapon"; return WradReport; }

        // THE PACK IS NOT IN METRES. At scale 1 its upper arm measured 2.685 m, so the file was authored
        // about five and a half times life size; mounted as-is the wrists sat 3.5 m off the weapon and no
        // solver could close that. The scale is therefore calibrated from anatomy once, against a 0.30 m
        // upper arm, instead of being inferred from the distance between the two wrists - that ratio is
        // about the rest pose, not about the person.
        float rawUpper = wradBicepR != null && wradForearmR != null
            ? Vector3.Distance(wradBicepR.position, wradForearmR.position) : 0f;
        float k = rawUpper > 1e-4f ? Mathf.Clamp(0.30f / rawUpper, 0.02f, 1f) : 1f;
        wradRoot.localScale = Vector3.one * k;

        // THE BARREL POINTS WHERE THE PLAYER IS LOOKING. Authored, the weapon crossed the frame at about
        // forty degrees; the rifle's own long axis is measured, so it can be turned onto the lens's forward
        // once and left there.
        if (rifle != null && VmCamera != null)
        {
            Vector3 barrel = rifle.forward;
            Vector3 look = VmCamera.transform.forward;
            if (barrel.sqrMagnitude > 1e-6f && Vector3.Dot(barrel, look) < 0.999f)
                Model.rotation = Quaternion.FromToRotation(barrel, look) * Model.rotation;
        }
        PoseOffset = Vector3.zero;
        AlignWrad();
        float foreR = wradBicepR != null && wradForearmR != null ? Vector3.Distance(wradBicepR.position, wradForearmR.position) : 0f;
        float foreL = wradBicepL != null && wradForearmL != null ? Vector3.Distance(wradBicepL.position, wradForearmL.position) : 0f;
        Vector3 rCam = VmCamera != null ? VmCamera.transform.InverseTransformPoint(wradWristR.position) : Vector3.zero;
        Vector3 lCam = VmCamera != null ? VmCamera.transform.InverseTransformPoint(wradWristL.position) : Vector3.zero;
        WradReport = "wrad: " + kept + " weapon renderers kept, " + hidden + " arm renderers hidden"
                   + ", right wrist on " + wradHandR.name + " gap " + Vector3.Distance(wradWristR.position, wradHandR.position).ToString("F3")
                   + ", left wrist on " + wradHandL.name + " gap " + Vector3.Distance(wradWristL.position, wradHandL.position).ToString("F3")
                   + ", wristCamR " + rCam.ToString("F2") + " wristCamL " + lCam.ToString("F2")
                   + ", upper arm R " + foreR.ToString("F3") + " L " + foreL.ToString("F3") + " m"
                   + ", scale " + wradRoot.localScale.x.ToString("F3");
        return WradReport;
    }

    // The mount-time report cannot say where the hands ended up after the pose and the IK have run for a
    // few frames, and that is the state the picture is taken in. This is read at capture time.
    public string WradStatus()
    {
        if (wradRoot == null || wradHandR == null || wradHandL == null || wradWristR == null || wradWristL == null)
            return "wrad status: not mounted";
        Vector3 rCam = VmCamera != null ? VmCamera.transform.InverseTransformPoint(wradWristR.position) : Vector3.zero;
        Vector3 lCam = VmCamera != null ? VmCamera.transform.InverseTransformPoint(wradWristL.position) : Vector3.zero;
        return "wrad status: gapR " + Vector3.Distance(wradWristR.position, wradHandR.position).ToString("F3")
             + " gapL " + Vector3.Distance(wradWristL.position, wradHandL.position).ToString("F3")
             + " wristCamR " + rCam.ToString("F2") + " wristCamL " + lCam.ToString("F2")
             + " offset " + PoseOffset.ToString("F3");
    }

    public string UseAkmViewmodel(string resourcePath)
    {
        if (akmRoot != null) { Object.DestroyImmediate(akmRoot.gameObject); akmRoot = null; }
        var prefab = Resources.Load<GameObject>(resourcePath);
        if (prefab == null) { AkmReport = "akm: prefab not found"; return AkmReport; }
        var go = Object.Instantiate(prefab);
        go.name = "AkmRig";
        SetLayer(go, VMLayer);
        akmRoot = go.transform;
        akmRoot.SetParent(Root, false);
        akmRoot.localPosition = Vector3.zero;
        // THE MOUNT IS A PITCH, NOT A YAW. The barrel is the model's local +Y, so a yaw of 90 spun the rifle
        // about its own barrel and left it standing on end - the muzzle at the sky in every frame. A pitch
        // of +90 about X points +Y down the lens and stands the model's -Z up, which is the pose a first
        // person weapon needs. Measured from acr.glb: silencer y 65.9 against body centre y 7.6.
        akmRoot.localRotation = Quaternion.Euler(90f, 90f, 0f);
        akmRoot.localScale = Vector3.one;
        akmBaseLongest = 0f;
        akmBarrelLogged = false;

        // THE WEAPON WE HAD IS OFF. The asset carries its own AKM, so leaving ours on would draw two rifles.
        int off = 0;
        if (Model != null)
            foreach (var r in Model.GetComponentsInChildren<Renderer>(true)) { r.enabled = false; off++; }

        // AND SO IS EVERY OTHER PAIR OF HANDS IN THE SCENE. Turning off our weapon's own renderers was not
        // enough: a dark glove stayed in the middle of the frame, because something else in the scene draws
        // hands - the player body's arms, the old arms rig, or a leftover from another viewmodel path. The
        // frame must contain one pair of arms, so anything on the viewmodel layer, or anything named like a
        // hand or an arm, is switched off unless it belongs to the rig just mounted. What was switched off is
        // named in the report, so this cannot hide a mistake.
        SuppressOldViewmodel = true;
        var killed = new System.Text.StringBuilder();
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if (r == null || r.transform.IsChildOf(go.transform)) continue;
            string rn = r.name.ToLowerInvariant();
            // THE PLAYER'S OWN BODY IS IN THE FRAME. The near-camera list named it: Soldier_body and
            // Soldier_head sit within two metres of the lens and were the dark shape clipped by the bottom
            // edge. A first person viewmodel has no body in it.
            bool body = rn.Contains("soldier_body") || rn.Contains("soldier_head");
            bool named = rn.Contains("hand") || rn.Contains("arm") || rn.Contains("glove") || rn.Contains("sleeve") || body;
            bool onVm = r.gameObject.layer == VMLayer;
            if (!named && !onVm) continue;
            if (!r.enabled) continue;
            r.enabled = false;
            off++;
            if (killed.Length < 400) killed.Append(r.name).Append(' ');
        }

        // the clips are sub-assets of the glb, so they come from the caller, which can reach the AssetDatabase
        var an = go.GetComponentInChildren<Animation>();
        if (an == null) an = go.AddComponent<Animation>();
        an.playAutomatically = false;
        int clips = 0;
        if (PendingAkmClips != null && PendingAkmClips.Length > 0)
        {
            foreach (var c in PendingAkmClips)
            {
                if (c == null) continue;
                an.AddClip(c, c.name);
                clips++;
            }
            foreach (AnimationState st in an)
            {
                if (st == null || st.clip == null) continue;
                if (!st.clip.name.ToLowerInvariant().Contains("idle")) continue;
                st.weight = 1f; st.enabled = true; st.time = 0.2f;
                an.Play(st.clip.name);
                break;
            }
        }
        // THE FILE IS NOT IN METRES, AND NOTHING NORMALISED IT. Its nodes carry the 336x and 100x scales
        // the comment above warns about, so the rig mounts at a lossy scale of 53.70 and 33.76 m of world
        // bounds - a rifle thirty-four metres long, which is the black mass filling every frame. AkmFit
        // exists for exactly this and is never called, so the fit runs here, once, after the rig is mounted.
        FitAkmScale(0.88f);
        WireAkmHands();
        AkmReport = "akm hands " + (akmHandsReady ? "wired" : "NOT wired") + "; akm: " + off + " old renderers off [" + killed.ToString().Trim() + "], " + clips + " clips, meshes "
                  + go.GetComponentsInChildren<Renderer>(true).Length + ", idle " + (an.isPlaying ? an.clip.name : "none")
                  + ", scale " + akmRoot.localScale.x.ToString("F4");
        return AkmReport;
    }

    // THE TWO GRIP POINTS, MEASURED OFF THE RIFLE'S OWN MESHES. The rig's own skeleton names its arms:
    // UpArm_L_03, Forearm_L_04, Hand_L_016 and the same on the right, so the two chains can be solved onto
    // points on the weapon instead of trusting the imported idle. In the rig's space the barrel is +Y, up is
    // -Z, and the muzzle is the +Y end (the silencer), so every grip point is a fraction back from that end
    // and a fraction down the rifle's height. The numbers are logged, so the next frame is checked against
    // them rather than against an opinion.
    void WireAkmHands()
    {
        akmHandsReady = false;
        if (akmRoot == null) { AkmHandsReport = "akm hands: no rig"; return; }
        Transform upL = null, midL = null, handL = null, upR = null, midR = null, handR = null;
        var seen = new System.Text.StringBuilder();
        foreach (var t in akmRoot.GetComponentsInChildren<Transform>(true))
        {
            string n = Norm(t.name);
            // the rig's own skeleton names are UpArm_L_03, Forearm_L_04, Hand_L_016, so the side is the single
            // l or r that follows the bone's name once the separators are gone
            // the rig calls them UpperArm.L, LowerArm.L, Hand.L and UpperArm.R.001 and so on, so the side is
            // the letter that follows the bone word once the separators are stripped
            bool left = n.Contains("upperarml") || n.Contains("lowerarml") || n.Contains("forearml") || n.Contains("handl");
            bool right = n.Contains("upperarmr") || n.Contains("lowerarmr") || n.Contains("forearmr") || n.Contains("handr");
            if (!left && !right)
            {
                // ik_hand_cntrl_l_015 and friends: fall back on the separator form
                string raw = t.name.ToLowerInvariant();
                left = raw.Contains("_l_") || raw.Contains(".l.") || raw.EndsWith("_l");
                right = raw.Contains("_r_") || raw.Contains(".r.") || raw.EndsWith("_r");
            }
            bool ik = n.Contains("ik");
            if (n.Contains("upperarm")) { if (left && upL == null) upL = t; else if (right && upR == null) upR = t; }
            else if (n.Contains("lowerarm") || n.Contains("forearm")) { if (left && midL == null) midL = t; else if (right && midR == null) midR = t; }
            else if (n.Contains("hand") && !ik) { if (left && handL == null) handL = t; else if (right && handR == null) handR = t; }
            if ((n.Contains("arm") || n.Contains("hand")) && seen.Length < 300) seen.Append(t.name).Append(' ');
        }
        foreach (var t in akmRoot.GetComponentsInChildren<Transform>(true))
        {
            string n = Norm(t.name);
            if (n.Contains("ikhandcntrll")) akmCtrlL = t;
            if (n.Contains("ikhandcntrlr")) akmCtrlR = t;
        }
        foreach (var r in akmRoot.GetComponentsInChildren<Renderer>(true))
        {
            string nm = Norm(r.name);
            var sm = r as SkinnedMeshRenderer;
            string meshNm = sm != null && sm.sharedMesh != null ? Norm(sm.sharedMesh.name) : "";
            if (sm != null && (nm.Contains("arm") || meshNm.Contains("arms"))) akmArmsSmr = sm;
        }
        Debug.Log("SHOTS: akm rig bones [" + seen.ToString().Trim() + "]"
                  + " controls L=" + (akmCtrlL != null) + " R=" + (akmCtrlR != null)
                  + " armsMesh=" + (akmArmsSmr != null));
        if (upL == null || midL == null || handL == null || upR == null || midR == null || handR == null)
        {
            AkmHandsReport = "akm hands: bones missing L(" + (upL != null) + (midL != null) + (handL != null)
                           + ") R(" + (upR != null) + (midR != null) + (handR != null) + ")";
            Debug.Log("SHOTS: " + AkmHandsReport);
            return;
        }

        // the rifle without the arms, in the rig's own space
        var rs = akmRoot.GetComponentsInChildren<Renderer>(true);
        var rifleRs = new System.Collections.Generic.List<Renderer>();
        foreach (var r in rs)
        {
            bool hand = false;
            foreach (var m in r.sharedMaterials) if (IsHandMaterial(m)) hand = true;
            if (!hand) rifleRs.Add(r);
        }
        if (rifleRs.Count == 0) { AkmHandsReport = "akm hands: no rifle meshes"; return; }
        Bounds wb = rifleRs[0].bounds;
        for (int i = 1; i < rifleRs.Count; i++) wb.Encapsulate(rifleRs[i].bounds);
        Vector3 mn = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
        Vector3 mx = new Vector3(float.MinValue, float.MinValue, float.MinValue);
        for (int c = 0; c < 8; c++)
        {
            Vector3 corner = new Vector3((c & 1) == 0 ? wb.min.x : wb.max.x,
                                         (c & 2) == 0 ? wb.min.y : wb.max.y,
                                         (c & 4) == 0 ? wb.min.z : wb.max.z);
            Vector3 l = akmRoot.InverseTransformPoint(corner);
            mn = Vector3.Min(mn, l); mx = Vector3.Max(mx, l);
        }
        Vector3 ext = mx - mn;
        if (ext.y < 1e-4f) { AkmHandsReport = "akm hands: empty rifle bounds"; return; }
        float cx = (mn.x + mx.x) * 0.5f;
        // a rifle held at the shoulder: the support hand about a third of the way back from the muzzle, on
        // the underside of the handguard; the trigger hand about seven tenths back, on the pistol grip,
        // which hangs below the receiver
        akmGripL = new Vector3(cx, mx.y - ext.y * 0.34f, mn.z + ext.z * 0.44f);
        akmGripR = new Vector3(cx, mx.y - ext.y * 0.70f, mn.z + ext.z * 0.82f);
        akmUpL = upL; akmMidL = midL; akmHandL = handL;
        akmUpR = upR; akmMidR = midR; akmHandR = handR;
        akmHandsReady = true;
        AkmHandsReport = "akm hands: L grip " + akmGripL.ToString("F2") + " R grip " + akmGripR.ToString("F2")
                       + " rifle y " + mn.y.ToString("F1") + ".." + mx.y.ToString("F1")
                       + " z " + mn.z.ToString("F1") + ".." + mx.z.ToString("F1");
        Debug.Log("SHOTS: " + AkmHandsReport);
    }

    // ONE SCALE, MEASURED AFTER MOUNTING. A real AKM is 0.88 m; the longest thing in the rig is the rifle,
    // so that one number sizes the whole thing. Logged with the SHOTS prefix so the capture console carries
    // the before and after rather than a claim that it fitted.
    void FitAkmScale(float targetLength)
    {
        if (akmRoot == null) return;
        var rs = akmRoot.GetComponentsInChildren<Renderer>(true);
        if (rs.Length == 0) { Debug.Log("SHOTS: akm fit skipped, no renderers"); return; }
        Bounds b = rs[0].bounds;
        foreach (var r in rs) if (r != null) b.Encapsulate(r.bounds);
        float longest = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
        if (longest < 1e-4f) { Debug.Log("SHOTS: akm fit skipped, empty bounds"); return; }
        float k = targetLength / longest;
        akmRoot.localScale *= k;
        akmScaleK = akmRoot.localScale.x;
        b = rs[0].bounds;
        foreach (var r in rs) if (r != null) b.Encapsulate(r.bounds);
        // WHICH WAY IS THE RIFLE POINTING. He saw it standing upright in the middle of the screen with the
        // muzzle at the sky, so the model's own axes are suspect: a Z-up mesh mounted with a yaw-only
        // rotation stands on end. These three numbers say which of the rig's axes lines up with the
        // camera's forward, instead of another guess about a rotation offset.
        Vector3 cf = VmCamera != null ? VmCamera.transform.forward : Vector3.forward;
        Debug.Log("SHOTS: akm axes euler " + akmRoot.eulerAngles.ToString("F1")
                  + " vs camForward: right " + Vector3.Angle(akmRoot.right, cf).ToString("F1")
                  + " up " + Vector3.Angle(akmRoot.up, cf).ToString("F1")
                  + " fwd " + Vector3.Angle(akmRoot.forward, cf).ToString("F1"));
        Debug.Log("SHOTS: akm fit measured " + longest.ToString("F2") + " m, scaled by " + k.ToString("F5")
                  + " to " + Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)).ToString("F2") + " m, localScale now "
                  + akmRoot.localScale.x.ToString("F4"));
    }

    // Where the rig sits in the lens's own space, in metres: x right, y up, z forward.
    public void SetAkmPlacement(Vector3 hipPoint, Vector3 aimPoint)
    {
        akmHipPoint = hipPoint;
        akmAimPoint = aimPoint;
    }

    // ---- THE MATERIALS. The pack ships twelve flat colours and nothing else: no texture, no normal map,
    // metallic 0.4 on every one of them including the skin and the shirt, and roughness 0.23 on the wood and
    // the metal alike. That is why the rifle reads as a toy. Everything below is generated in code from noise,
    // so it costs nothing and needs no download: a brushed-steel normal for the metal, a grain normal and an
    // albedo for the wood, a cloth normal for the sleeve and the glove, and a reflection cube so the metal
    // has something to reflect instead of going black.
    static Texture2D MakeNormal(int n, System.Func<float, float, Vector3> f)
    {
        var t = new Texture2D(n, n, TextureFormat.RGBA32, true);
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                Vector3 v = f((float)x / n, (float)y / n);
                px[y * n + x] = new Color32(
                    (byte)(Mathf.Clamp01(v.x * 0.5f + 0.5f) * 255f),
                    (byte)(Mathf.Clamp01(v.y * 0.5f + 0.5f) * 255f),
                    (byte)(Mathf.Clamp01(v.z * 0.5f + 0.5f) * 255f), 255);
            }
        t.SetPixels32(px); t.Apply(true);
        t.wrapMode = TextureWrapMode.Repeat;
        return t;
    }

    static Texture2D MakeWoodAlbedo(int n)
    {
        var t = new Texture2D(n, n, TextureFormat.RGBA32, true);
        var px = new Color[n * n];
        Color dark = new Color(0.16f, 0.075f, 0.040f), light = new Color(0.36f, 0.20f, 0.10f);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (float)x / n, v = (float)y / n;
                // rings along the grain plus a fine fibre, both from noise so it does not tile visibly
                float rings = Mathf.PerlinNoise(u * 3.2f, v * 26f);
                float fibre = Mathf.PerlinNoise(u * 60f, v * 220f);
                float k = Mathf.Clamp01(rings * 0.75f + fibre * 0.25f);
                px[y * n + x] = Color.Lerp(dark, light, k);
            }
        t.SetPixels(px); t.Apply(true);
        t.wrapMode = TextureWrapMode.Repeat;
        return t;
    }

    static Material Pbr(Color c, float metallic, float smoothness, Texture2D albedo, Texture2D normal, float bumpScale)
    {
        var sh = Shader.Find("Standard");
        if (sh == null) sh = Shader.Find("Legacy Shaders/Diffuse");
        var m = new Material(sh);
        m.color = c;
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smoothness);
        if (albedo != null) m.SetTexture("_MainTex", albedo);
        if (normal != null)
        {
            m.SetTexture("_BumpMap", normal);
            m.EnableKeyword("_NORMALMAP");
            if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", bumpScale);
        }
        return m;
    }

    // Without a reflection source a metallic surface has nothing to mirror and renders as a flat dark shape.
    // The scene has no skybox in the capture, so a small gradient cube is made and set as the reflection.
    public static void EnsureReflection()
    {
        if (RenderSettings.customReflection != null) return;
        const int s = 32;
        var cb = new Cubemap(s, TextureFormat.RGBA32, true);
        Color top = new Color(0.035f, 0.045f, 0.070f), mid = new Color(0.16f, 0.16f, 0.17f), bot = new Color(0.32f, 0.31f, 0.29f);
        for (int f = 0; f < 6; f++)
        {
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
            {
                float t = (float)y / (s - 1);
                Color row = t < 0.5f ? Color.Lerp(bot, mid, t * 2f) : Color.Lerp(mid, top, (t - 0.5f) * 2f);
                for (int x = 0; x < s; x++) px[y * s + x] = row;
            }
            cb.SetPixels(px, (CubemapFace)f);
        }
        cb.Apply(true);
        RenderSettings.customReflection = cb;
        RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Custom;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.10f, 0.11f, 0.14f);
        RenderSettings.ambientEquatorColor = new Color(0.13f, 0.13f, 0.14f);
        RenderSettings.ambientGroundColor = new Color(0.07f, 0.07f, 0.07f);
    }

    public string ApplyRigMaterials()
    {
        if (akmRoot == null) return "rig materials: not mounted";
        EnsureReflection();
        var steelN = MakeNormal(256, (u, v) =>
        {
            float s = Mathf.Sin(v * Mathf.PI * 2f * 90f) * 0.10f + (Mathf.PerlinNoise(u * 30f, v * 500f) - 0.5f) * 0.16f;
            return new Vector3(0f, s, 1f);
        });
        var grainN = MakeNormal(256, (u, v) =>
        {
            float s = (Mathf.PerlinNoise(u * 8f, v * 120f) - 0.5f) * 0.5f;
            float s2 = (Mathf.PerlinNoise(u * 80f, v * 400f) - 0.5f) * 0.2f;
            return new Vector3(s * 0.35f, s + s2, 1f);
        });
        var clothN = MakeNormal(256, (u, v) =>
        {
            float s = (Mathf.PerlinNoise(u * 220f, v * 220f) - 0.5f) * 0.5f;
            return new Vector3(s, s, 1f);
        });
        var woodA = MakeWoodAlbedo(256);

        int changed = 0;
        var made = new System.Collections.Generic.Dictionary<string, Material>();
        foreach (var r in akmRoot.GetComponentsInChildren<Renderer>(true))
        {
            var mats = r.sharedMaterials;
            var next = new Material[mats.Length];
            for (int i = 0; i < mats.Length; i++)
            {
                var src = mats[i];
                string n = src != null ? src.name.ToLowerInvariant() : "unnamed";
                Material m;
                if (made.TryGetValue(n, out m)) { next[i] = m; continue; }
                if (n.Contains("wood"))
                    m = Pbr(new Color(0.30f, 0.155f, 0.075f), 0f, 0.32f, woodA, grainN, 0.6f);
                else if (n.Contains("bakelite") || n.Contains("bullet2"))
                    m = Pbr(new Color(0.42f, 0.16f, 0.06f), 0.15f, 0.38f, null, grainN, 0.35f);
                else if (n.Contains("bullet1"))
                    m = Pbr(new Color(0.55f, 0.40f, 0.13f), 0.85f, 0.62f, null, steelN, 0.25f);
                else if (n.Contains("metal3") || n.Contains("black"))
                    m = Pbr(new Color(0.085f, 0.088f, 0.095f), 0.92f, 0.78f, null, steelN, 0.30f);
                else if (n.Contains("metal2"))
                    m = Pbr(new Color(0.135f, 0.140f, 0.150f), 0.90f, 0.62f, null, steelN, 0.40f);
                else if (n.Contains("metal1"))
                    m = Pbr(new Color(0.120f, 0.125f, 0.132f), 0.88f, 0.55f, null, steelN, 0.45f);
                else if (n.Contains("plastic"))
                    m = Pbr(new Color(0.055f, 0.056f, 0.060f), 0.05f, 0.30f, null, clothN, 0.35f);
                else if (n.Contains("glove"))
                    m = Pbr(new Color(0.035f, 0.033f, 0.030f), 0.02f, 0.22f, null, clothN, 0.8f);
                else if (n.Contains("shirt"))
                    m = Pbr(new Color(0.105f, 0.135f, 0.080f), 0f, 0.14f, null, clothN, 0.9f);
                else if (n.Contains("skin"))
                    m = Pbr(new Color(0.58f, 0.41f, 0.29f), 0f, 0.34f, null, clothN, 0.25f);
                else
                    m = Pbr(src != null ? src.color : Color.grey, 0.4f, 0.4f, null, null, 0f);
                m.name = "PBR_" + n;
                made[n] = m;
                next[i] = m;
                changed++;
            }
            r.sharedMaterials = next;
        }
        return "rig materials: " + changed + " slots rebuilt from " + made.Count + " materials (steel/wood/cloth, generated maps) | " + SubdivideHands() + " | " + SmoothHands();
    }

    // THE SILHOUETTE, NOT JUST THE SHADING. Smooth normals fix how a hand catches light but not its outline,
    // and the outline is what reads as "low poly". The hands cannot be replaced: they are skinned to the same
    // skeleton as the rifle and Mohamed froze the rifle's shape. So each hand triangle is split into four,
    // with the new points carrying interpolated position, uv, normal and skin weights. Same skeleton, same
    // animation, same rifle, four times the hand detail. The rifle's own triangles are not touched.
    static bool IsHandMaterial(Material m)
    {
        if (m == null) return false;
        string n = m.name.ToLowerInvariant();
        return n.Contains("glove") || n.Contains("skin") || n.Contains("shirt");
    }

    public string SubdivideHands()
    {
        if (akmRoot == null) return "hands subdiv: not mounted";
        int meshes = 0, trisBefore = 0, trisAfter = 0;
        foreach (var r in akmRoot.GetComponentsInChildren<Renderer>(true))
        {
            bool hand = false;
            foreach (var m in r.sharedMaterials) if (IsHandMaterial(m)) hand = true;
            if (!hand) continue;
            var sk = r as SkinnedMeshRenderer;
            Mesh src = sk != null ? sk.sharedMesh : null;
            if (src == null)
            {
                var mf = r.GetComponent<MeshFilter>();
                if (mf != null) src = mf.sharedMesh;
            }
            if (src == null || src.vertexCount == 0 || src.vertexCount > 20000) continue;
            Mesh mesh = Object.Instantiate(src);
            mesh.name = src.name + "_hi";

            Vector3[] vs = mesh.vertices;
            Vector3[] ns = mesh.normals;
            Vector2[] uvs = mesh.uv;
            BoneWeight[] bw = mesh.boneWeights;
            var vList = new System.Collections.Generic.List<Vector3>(vs);
            var nList = new System.Collections.Generic.List<Vector3>(ns);
            var uvList = new System.Collections.Generic.List<Vector2>(uvs);
            var bwList = new System.Collections.Generic.List<BoneWeight>(bw);
            var mids = new System.Collections.Generic.Dictionary<long, int>();

            System.Func<int, int, int> mid = (a, b) =>
            {
                int lo = a < b ? a : b, hi = a < b ? b : a;
                long key = ((long)lo << 32) | (uint)hi;
                int idx;
                if (mids.TryGetValue(key, out idx)) return idx;
                idx = vList.Count;
                vList.Add((vList[lo] + vList[hi]) * 0.5f);
                Vector3 n = nList.Count > lo && nList.Count > hi ? (nList[lo] + nList[hi]) : Vector3.up;
                nList.Add(n.sqrMagnitude > 1e-10f ? n.normalized : Vector3.up);
                uvList.Add(uvList.Count > lo && uvList.Count > hi ? (uvList[lo] + uvList[hi]) * 0.5f : Vector2.zero);
                if (bwList.Count > lo && bwList.Count > hi)
                {
                    BoneWeight x = bwList[lo], y = bwList[hi];
                    var acc = new System.Collections.Generic.Dictionary<int, float>();
                    System.Action<int, float> add = (bone, w) =>
                    {
                        if (w <= 0f) return;
                        float cur;
                        acc.TryGetValue(bone, out cur);
                        acc[bone] = cur + w;
                    };
                    add(x.boneIndex0, x.weight0); add(x.boneIndex1, x.weight1);
                    add(x.boneIndex2, x.weight2); add(x.boneIndex3, x.weight3);
                    add(y.boneIndex0, y.weight0); add(y.boneIndex1, y.weight1);
                    add(y.boneIndex2, y.weight2); add(y.boneIndex3, y.weight3);
                    var bones = new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<int, float>>(acc);
                    bones.Sort((p1, p2) => p2.Value.CompareTo(p1.Value));
                    float total = 0f;
                    for (int i2 = 0; i2 < bones.Count && i2 < 4; i2++) total += bones[i2].Value;
                    var outW = new BoneWeight();
                    if (total > 0f)
                    {
                        int c0 = 0;
                        for (int i2 = 0; i2 < bones.Count && i2 < 4; i2++)
                        {
                            float w = bones[i2].Value / total;
                            if (c0 == 0) { outW.boneIndex0 = bones[i2].Key; outW.weight0 = w; }
                            else if (c0 == 1) { outW.boneIndex1 = bones[i2].Key; outW.weight1 = w; }
                            else if (c0 == 2) { outW.boneIndex2 = bones[i2].Key; outW.weight2 = w; }
                            else { outW.boneIndex3 = bones[i2].Key; outW.weight3 = w; }
                            c0++;
                        }
                    }
                    else { outW.boneIndex0 = x.boneIndex0; outW.weight0 = 1f; }
                    bwList.Add(outW);
                }
                mids[key] = idx;
                return idx;
            };

            var newSubs = new System.Collections.Generic.List<int[]>();
            int t0 = 0;
            var mats2 = r.sharedMaterials;
            for (int sm = 0; sm < mesh.subMeshCount; sm++)
            {
                int[] tri = mesh.GetTriangles(sm);
                // only the hand's own submeshes: the rifle shares this mesh and its shape is frozen
                if (sm < mats2.Length && !IsHandMaterial(mats2[sm])) { newSubs.Add(tri); continue; }
                t0 += tri.Length / 3;
                var outTri = new System.Collections.Generic.List<int>(tri.Length * 4);
                for (int i = 0; i + 2 < tri.Length; i += 3)
                {
                    int a = tri[i], b = tri[i + 1], c = tri[i + 2];
                    int ab = mid(a, b), bc = mid(b, c), ca = mid(c, a);
                    outTri.Add(a); outTri.Add(ab); outTri.Add(ca);
                    outTri.Add(ab); outTri.Add(b); outTri.Add(bc);
                    outTri.Add(ca); outTri.Add(bc); outTri.Add(c);
                    outTri.Add(ab); outTri.Add(bc); outTri.Add(ca);
                }
                newSubs.Add(outTri.ToArray());
            }

            mesh.SetVertices(vList);
            if (nList.Count == vList.Count) mesh.SetNormals(nList);
            if (uvList.Count == vList.Count) mesh.SetUVs(0, uvList);
            if (bwList.Count == vList.Count) mesh.boneWeights = bwList.ToArray();
            for (int sm = 0; sm < newSubs.Count && sm < mesh.subMeshCount; sm++) mesh.SetTriangles(newSubs[sm], sm, false);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();

            if (sk != null) sk.sharedMesh = mesh;
            else r.GetComponent<MeshFilter>().sharedMesh = mesh;
            meshes++; trisBefore += t0; trisAfter += mesh.triangles.Length / 3;
        }
        return "hands subdiv: " + meshes + " mesh(es) " + trisBefore + " -> " + trisAfter + " tris";
    }

    // THE HANDS ARE LOW POLY, AND SMOOTH SHADING IS THE ONE THING THAT FIXES IT WITHOUT TOUCHING THE RIFLE.
    // The pack ships the arms as a faceted mesh whose vertices are split at every face, so a low triangle
    // count reads as flat plates under any light. This welds vertices that sit on the same point, averages
    // their normals and writes them back, so the same triangles shade as a round hand. The rifle is left
    // alone on purpose: hard edges are correct on a receiver and wrong on a glove.
    public string SmoothHands()
    {
        if (akmRoot == null) return "hands: not mounted";
        int meshes = 0, welded = 0;
        foreach (var r in akmRoot.GetComponentsInChildren<Renderer>(true))
        {
            bool hand = false;
            foreach (var m in r.sharedMaterials)
            {
                if (m == null) continue;
                string mn = m.name.ToLowerInvariant();
                if (mn.Contains("glove") || mn.Contains("skin") || mn.Contains("shirt")) hand = true;
            }
            if (!hand) continue;
            var sk = r as SkinnedMeshRenderer;
            Mesh src = sk != null ? sk.sharedMesh : null;
            if (src == null)
            {
                var mf = r.GetComponent<MeshFilter>();
                if (mf != null) src = mf.sharedMesh;
            }
            if (src == null) continue;
            Mesh mesh = Object.Instantiate(src);
            mesh.name = src.name + "_smooth";
            Vector3[] vs = mesh.vertices;
            Vector3[] ns = mesh.normals;
            if (vs.Length == 0 || ns.Length != vs.Length) { Object.Destroy(mesh); continue; }
            var groups = new System.Collections.Generic.Dictionary<long, System.Collections.Generic.List<int>>();
            for (int i = 0; i < vs.Length; i++)
            {
                long qx = (long)System.Math.Round(vs[i].x * 10000f);
                long qy = (long)System.Math.Round(vs[i].y * 10000f);
                long qz = (long)System.Math.Round(vs[i].z * 10000f);
                long k = (qx * 73856093L) ^ (qy * 19349663L) ^ (qz * 83492791L);
                System.Collections.Generic.List<int> list;
                if (!groups.TryGetValue(k, out list)) { list = new System.Collections.Generic.List<int>(); groups[k] = list; }
                list.Add(i);
            }
            var outN = new Vector3[ns.Length];
            int changedHere = 0;
            foreach (var kv in groups)
            {
                var list = kv.Value;
                if (list.Count < 2) { outN[list[0]] = ns[list[0]]; continue; }
                Vector3 sum = Vector3.zero;
                for (int j = 0; j < list.Count; j++) sum += ns[list[j]];
                if (sum.sqrMagnitude < 1e-10f) { for (int j = 0; j < list.Count; j++) outN[list[j]] = ns[list[j]]; continue; }
                sum.Normalize();
                for (int j = 0; j < list.Count; j++) { outN[list[j]] = sum; changedHere++; }
            }
            mesh.normals = outN;
            mesh.RecalculateTangents();
            if (sk != null) sk.sharedMesh = mesh;
            else r.GetComponent<MeshFilter>().sharedMesh = mesh;
            meshes++; welded += changedHere;
        }
        return "hands: smooth normals on " + meshes + " mesh(es), " + welded + " verts welded";
    }

    // THE REAR SIGHT, MEASURED OFF THE RIFLE ITSELF. The bounds of the weapon meshes (the hands are left
    // out, or the top of the frame would be a knuckle) give the barrel axis and the top of the receiver.
    // The anchor sits a sixth of the way back from the muzzle end and just under the top surface, with +Z
    // down the barrel and +Y up, which is the convention the aim maths expects.
    public string BuildSightAnchor()
    {
        if (akmRoot == null) return "sight anchor: no rig";
        var rs = akmRoot.GetComponentsInChildren<Renderer>(true);
        var rifleRs = new System.Collections.Generic.List<Renderer>();
        foreach (var r in rs)
        {
            bool hand = false;
            foreach (var m in r.sharedMaterials) if (IsHandMaterial(m)) hand = true;
            if (!hand) rifleRs.Add(r);
        }
        if (rifleRs.Count == 0) return "sight anchor: no rifle meshes";
        Bounds wb = rifleRs[0].bounds;
        for (int i = 1; i < rifleRs.Count; i++) wb.Encapsulate(rifleRs[i].bounds);
        Vector3 mn = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
        Vector3 mx = new Vector3(float.MinValue, float.MinValue, float.MinValue);
        for (int c = 0; c < 8; c++)
        {
            Vector3 corner = new Vector3((c & 1) == 0 ? wb.min.x : wb.max.x,
                                         (c & 2) == 0 ? wb.min.y : wb.max.y,
                                         (c & 4) == 0 ? wb.min.z : wb.max.z);
            Vector3 l = akmRoot.InverseTransformPoint(corner);
            mn = Vector3.Min(mn, l); mx = Vector3.Max(mx, l);
        }
        Vector3 ext = mx - mn;
        Vector3 pos; Quaternion rot;
        if (ext.y >= ext.x && ext.y >= ext.z)
        {
            // THE BARREL RUNS ALONG +Y, WHICH IS THIS RIG. The file says so: the silencer is the far +Y end
            // and the scope is the -Z side, so the muzzle is at mx.y and the top of the receiver is mn.z.
            // The anchor sits a sixth of the way back from the muzzle and just under that top surface, with
            // +Z down the barrel and +Y up, which is the convention the aim maths expects.
            pos = new Vector3((mn.x + mx.x) * 0.5f, mx.y - ext.y * 0.16f, mn.z + ext.z * 0.06f);
            rot = Quaternion.Euler(-90f, 0f, 0f);
        }
        else if (ext.x >= ext.z)
        {
            // the barrel runs along -X in the rig's own space
            pos = new Vector3(mx.x - ext.x * 0.16f, mx.y - ext.y * 0.04f, (mn.z + mx.z) * 0.5f);
            rot = Quaternion.Euler(0f, -90f, 0f);
        }
        else
        {
            pos = new Vector3((mn.x + mx.x) * 0.5f, mx.y - ext.y * 0.04f, mx.z - ext.z * 0.16f);
            rot = Quaternion.identity;
        }
        if (SightAnchor == null)
        {
            var go = new GameObject("SightAnchor");
            go.transform.SetParent(akmRoot, false);
            SetLayer(go, VMLayer);
            SightAnchor = go.transform;
        }
        SightAnchor.localPosition = pos;
        SightAnchor.localRotation = rot;
        return "sight anchor: local " + pos.ToString("F3") + " rot " + rot.eulerAngles.ToString("F0")
             + " rifle " + ext.ToString("F3");
    }

    public void SetAkmYaw(float deg)
    {
        if (akmRoot != null) akmRoot.localRotation = Quaternion.Euler(0f, deg, 0f);
    }

    // SIZE AND PLACE IT FROM WHAT IT MEASURES. The file carries its own node scales (a 336x armature and a
    // 100x mesh node), so nothing about its imported size can be assumed; the rifle is the longest thing in
    // it, a real AKM is 0.88 m, and the whole rig is scaled by that one number. Then the rig is moved so its
    // middle sits at a fixed point in front of the lens.
    public string AkmFit(float targetLength)
    {
        if (akmRoot == null) return "akm fit: not mounted";
        var rs = akmRoot.GetComponentsInChildren<Renderer>(true);
        if (rs.Length == 0) return "akm fit: no renderers";
        Bounds b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        // THE SCALE IS SET, NOT MULTIPLIED. The first version multiplied a fresh ratio every call, so the
        // four yaws each rescaled the rig and the size drifted; the calibration is taken once at scale one
        // and the rig is then set to it absolutely.
        if (akmBaseLongest <= 0f)
        {
            akmBaseLongest = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            if (akmBaseLongest < 1e-6f) return "akm fit: empty bounds";
        }
        float k = targetLength / akmBaseLongest;
        akmScaleK = k;
        akmRoot.localScale = Vector3.one * k;
        b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        if (VmCamera != null)
        {
            Vector3 camTarget = VmCamera.transform.TransformPoint(new Vector3(0.05f, -0.18f, 0.55f));
            Vector3 wantLocal = Root.InverseTransformPoint(camTarget);
            Vector3 haveLocal = Root.InverseTransformPoint(b.center);
            akmRoot.localPosition += wantLocal - haveLocal;
        }
        b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        // THE CLOSED LOOP. AkmFit trusts the bounds it measures at scale one, and the capture proved those
        // bounds lie: the fit asked for a 0.88 m rifle and produced an AKM_model on layer 30 with a lossy
        // scale of 53.70 and world bounds 33.76 m, which is the black mass filling every frame. Whatever the
        // first measurement got wrong, the rifle's length is measurable AFTER the scale is applied, so it is
        // measured again here and corrected once if the answer is not a rifle.
        float after = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
        if (after > 0.001f && (after > 1.4f || after < 0.45f))
        {
            float k2 = targetLength / after;
            akmRoot.localScale *= k2;
            b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            Debug.Log("SHOTS: akm rescale was " + after.ToString("F2") + " m, corrected by " + k2.ToString("F4")
                      + " to " + Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)).ToString("F2") + " m, scale now "
                      + akmRoot.localScale.x.ToString("F3"));
        }
        Vector3 c = VmCamera != null ? VmCamera.transform.InverseTransformPoint(b.center) : Vector3.zero;
        BuildSightAnchor();
        AkmReport = "akm fit: target " + targetLength.ToString("F2") + " scale " + k.ToString("F5")
                  + " size " + b.size.ToString("F2") + " centreCam " + c.ToString("F2");
        return AkmReport;
    }

    public string UseShippedGrip()
    {
        if (swapRoot != null) { Object.DestroyImmediate(swapRoot.gameObject); swapRoot = null; }
        ikUpperL = ikMidL = ikEndL = ikTargetL = null;

        var arms = new System.Collections.Generic.List<Renderer>();
        foreach (var r in Model.GetComponentsInChildren<Renderer>(true))
        {
            string meshName = r is SkinnedMeshRenderer sk && sk.sharedMesh != null ? sk.sharedMesh.name.ToLowerInvariant()
                            : r.name.ToLowerInvariant();
            bool weaponPart = meshName.Contains("_rifle") || meshName.Contains("rifle_0")
                              || meshName.Contains("silencer") || meshName.Contains("scope") || meshName.Contains("mag");
            if (!weaponPart) arms.Add(r);
            r.enabled = true;
        }

        // a glove, not a blank surface
        var shader = Shader.Find("Standard");
        if (shader == null) shader = Shader.Find("Legacy Shaders/Diffuse");
        var mat = new Material(shader);
        var gloveTex = Resources.Load<Texture2D>("Models/Arms/arms_gloves_01");
        if (gloveTex != null) { mat.SetTexture("_MainTex", gloveTex); mat.color = new Color(0.45f, 0.42f, 0.40f); }
        else mat.color = new Color(0.13f, 0.12f, 0.11f);
        if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.15f);
        foreach (var r in arms) r.sharedMaterial = mat;

        var handR = FindHand(Model, false);
        if (handR == null) return "shipped grip: no right hand bone";
        var socketGo = new GameObject("WeaponSocket");
        WeaponSocket = socketGo.transform;
        WeaponSocket.SetParent(handR, false);
        WeaponSocket.localPosition = Vector3.zero;
        WeaponSocket.localRotation = Quaternion.identity;
        // the weapon keeps the pose it was authored in, and from now on it travels with the hand
        Model.SetParent(WeaponSocket, true);

        // THE LEFT HAND ONTO THE HANDGUARD. The weapon's own left arm exists in the mesh but points wherever
        // its idle pose leaves it, which is out of frame, so the rifle looks held one-handed. The left arm's
        // own shoulder, elbow and hand are solved onto a point on the handguard, after the Animator has
        // written its pose, and the right arm is left exactly as it is.
        var handL = FindHand(Model, true);
        ikMidL = null;
        foreach (var t3 in Model.GetComponentsInChildren<Transform>(true))
        {
            string n3 = t3.name.ToLowerInvariant();
            if (n3.Contains("forearm") && (n3.Contains("_l") || n3.Contains(".l"))) { ikMidL = t3; break; }
        }
        if (ikMidL != null && handL != null)
        {
            var p3 = ikMidL.parent;
            while (p3 != null && p3 != Model)
            {
                string pn3 = p3.name.ToLowerInvariant();
                if (pn3.Contains("uparm") || pn3.Contains("upperarm")) { ikUpperL = p3; break; }
                p3 = p3.parent;
            }
            if (ikUpperL != null)
            {
                // a point on the handguard: forward along the barrel from the rifle's own centre
                Vector3 guard = rifle != null ? rifle.position + rifle.forward * (RifleLength() * 0.22f) : handL.position;
                var tgt = new GameObject("LeftHandGripTarget");
                ikTargetL = tgt.transform;
                ikTargetL.SetParent(Root, true);
                ikTargetL.position = guard;
                ikEndL = handL;
            }
        }
        // WHERE THE LEFT HAND ACTUALLY IS, IN THE CAMERA'S OWN SPACE. A gap in metres says nothing about
        // whether the hand is in front of the lens at all; the viewmodel camera's local space does. z has to
        // be positive and inside the frame, or the arm is behind the camera however well the IK solves.
        string camNote = "no vm camera";
        if (VmCamera != null && handL != null)
        {
            Vector3 lc = VmCamera.transform.InverseTransformPoint(handL.position);
            Vector3 tc = ikTargetL != null ? VmCamera.transform.InverseTransformPoint(ikTargetL.position) : Vector3.zero;
            camNote = "leftHandCam " + lc.ToString("F2") + " targetCam " + tc.ToString("F2");
        }
        return "shipped grip: " + arms.Count + " arm renderers kept, " + camNote + ", material " + (gloveTex != null ? "gloves" : "plain glove colour")
               + ", socket on " + handR.name + ", left ik " + (ikTargetL != null ? "wired" : "not wired")
               + ", left gap " + (ikTargetL != null && ikEndL != null ? Vector3.Distance(ikEndL.position, ikTargetL.position).ToString("F3") : "n/a");
    }

    // Restores the shipped arms when path is null or empty.
    public string SwapArms(string resourcePath)
    {
        if (swapRoot != null) { Object.DestroyImmediate(swapRoot.gameObject); swapRoot = null; }
        // EVERY ARM RENDERER ON THE WEAPON IS SWITCHED OFF, NOT ONE BY NAME. The first attempts looked up
        // "arms_arms" and disabled that single renderer; the pictures came back with the pack's arm floating
        // in the frame AND the shipped hand still on the grip, which means that lookup found nothing. The
        // mesh names on this weapon are not the names the earlier model used.
        // BY BONES, NOT BY NAME. The hand that Mohamed still sees as a white lump at the grip belongs to a
        // renderer whose mesh is not called anything with "arm" in it, so a name match kept missing it. A
        // renderer is the weapon's own arm if its mesh name says so OR if the skeleton it is skinned to has
        // a hand, forearm, upper arm or wrist bone in it.
        var armRenderers = new System.Collections.Generic.List<Renderer>();
        var keptNames = new System.Text.StringBuilder();
        foreach (var r in Model.GetComponentsInChildren<Renderer>(true))
        {
            string meshName = r is SkinnedMeshRenderer sk && sk.sharedMesh != null ? sk.sharedMesh.name.ToLowerInvariant()
                            : r.name.ToLowerInvariant();
            // THE WEAPON AND THE ARMS ARE ONE SKINNED SET ON ONE SKELETON, so the skeleton cannot tell them
            // apart: every mesh on this model is skinned to bones that include the hands, and hiding by bone
            // took the rifle with the arms (the whole weapon disappeared from the frame). The mesh name is
            // the only thing that separates them, so the weapon's own parts are kept by name and everything
            // else on the model is the arm set.
            bool isWeaponPart = meshName.Contains("_rifle") || meshName.Contains("rifle_0")
                                || meshName.Contains("silencer") || meshName.Contains("scope")
                                || meshName.Contains("mag");
            bool isArm = !isWeaponPart;
            if (isArm) armRenderers.Add(r);
            else if (keptNames.Length < 200) keptNames.Append(meshName).Append(' ');
        }
        var smr = armRenderers.Count > 0 ? armRenderers[0] as SkinnedMeshRenderer : null;
        if (string.IsNullOrEmpty(resourcePath))
        {
            foreach (var r in armRenderers) r.enabled = true;
            return "shipped arms restored (" + armRenderers.Count + " arm renderers)";
        }
        var prefab = Resources.Load<GameObject>(resourcePath);
        if (prefab == null) return "no arm pack at Resources/" + resourcePath;

        // THE WEAPON'S OWN HANDS ARE FOUND THE SAME WAY, IK BONES EXCLUDED. A raw "contains hand_r" matched
        // whatever came first in the hierarchy - on this rig that is an IK helper, not the hand - and the
        // pack was then mounted at the helper's position, well away from the grip.
        Transform acrR = FindHand(Model, false);
        Transform acrL = FindHand(Model, true);
        if (acrR == null || acrL == null) return "the weapon has no hand bones to line up against";

        var go = Object.Instantiate(prefab);
        go.name = "ArmSwap";
        swapRoot = go.transform;
        SetLayer(go, VMLayer);
        foreach (var c in go.GetComponentsInChildren<Collider>(true)) c.enabled = false;
        foreach (var s2 in go.GetComponentsInChildren<SkinnedMeshRenderer>(true)) s2.updateWhenOffscreen = true;

        // THE GRIP CLIP FIRST, FROM RESOURCES. A pack's takes live inside its fbx and are not reachable at
        // run time, so every pack came up in bind pose with its arms straight out - the arm then points
        // wherever the bind pose points, no matter where the hand is placed. BuildScript.ExtractArmsClips
        // copies the takes out to Resources/Models/Arms/clips before this runs; if one of them is a grip or
        // idle take it is sampled here, so the hands are already on the weapon before anything is measured.
        string posed = "bind pose";
        var gripClips = Resources.LoadAll<AnimationClip>("Models/Arms/clips");
        AnimationClip grip = null;
        foreach (var c in gripClips)
        {
            string cn = c != null ? c.name.ToLowerInvariant() : "";
            if (cn.Contains("broken") || cn.Contains("fire") || cn.Contains("reload") || cn.Contains("run") || cn.Contains("walk")) continue;
            if (cn.Contains("idle") || cn.Contains("hold") || cn.Contains("aim")) { grip = c; break; }
            if (grip == null && cn.Contains("gun")) grip = c;
        }
        if (grip != null)
        {
            var gripAnim = go.GetComponent<Animation>();
            if (gripAnim == null) gripAnim = go.AddComponent<Animation>();
            gripAnim.AddClip(grip, grip.name);
            gripAnim.Play(grip.name);
            gripAnim.Sample();
            posed = "clip " + grip.name;
        }
        var an = posed == "bind pose" ? go.GetComponentInChildren<Animation>() : null;
        if (an != null && an.GetClipCount() > 0)
        {
            foreach (AnimationState st in an)
            {
                string n = st.name.ToLowerInvariant();
                if (n.Contains("rifle") && (n.Contains("idle") || n.Contains("hold") || n.Contains("gun")))
                {
                    an.Play(st.name); st.time = 0f; an.Sample(); posed = "clip " + st.name;
                    break;
                }
            }
        }
        var an2 = go.GetComponentInChildren<Animator>();
        if (an2 != null && an2.runtimeAnimatorController != null && posed == "bind pose")
        {
            an2.Play(0, 0, 0f); an2.Update(0f); posed = "animator " + an2.runtimeAnimatorController.name;
        }

        // THE PACK'S OWN TEXTURE, OR A GLOVE COLOUR - NEVER A MISSING MATERIAL. The packs import with their
        // textures unbound, so every one of them came out white or blank skin, which is the same complaint
        // the shipped arms earned. The PSX arms ship an albedo and a gloved variant in the project; the
        // other packs ship none, so they get a plain glove material instead of rendering as nothing.
        string texName = resourcePath.Contains("Models/Arms/") ? "Models/Arms/arms_gloves_01"
                       : resourcePath.Contains("ArmsTpl") ? "Models/ArmsTpl/Arms_tex"
                       : "Models/ArmsCand/oga_tex";
        var packTex = Resources.Load<Texture2D>(texName);
        var shader = Shader.Find("Standard");
        if (shader == null) shader = Shader.Find("Legacy Shaders/Diffuse");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        var mat = new Material(shader);
        if (packTex != null) { mat.SetTexture("_MainTex", packTex); mat.color = Color.white; }
        else mat.color = new Color(0.24f, 0.23f, 0.22f);
        if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.2f);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
        {
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        Transform packR = FindHand(swapRoot, false);
        Transform packL = FindHand(swapRoot, true);
        SwappedRightHand = packR;
        if (packR == null || packL == null)
            return "pack " + resourcePath + " has no hand bones (r=" + (packR != null) + " l=" + (packL != null) + "), " + posed;

        // SCALE FROM THE MESH, NOT FROM THE HANDS. The first attempt divided the weapon's hand span by the
        // pack's hand span, and a pack authored at a different scale or holding its hands wide came out
        // tiny or huge. The arms mesh's own height is a length that means the same thing on both sides, so
        // the pack is scaled to the height of the arms already on the weapon.
        var packSmr = go.GetComponentInChildren<SkinnedMeshRenderer>();
        float acrH = armRenderers.Count > 0 ? armRenderers[0].bounds.size.y : 0.6f;
        float packH = packSmr != null ? packSmr.bounds.size.y : 0f;
        float k = (acrH > 1e-4f && packH > 1e-4f) ? acrH / packH : 1f;
        k = Mathf.Clamp(k, 0.02f, 50f);
        swapRoot.localScale = swapRoot.localScale * k;
        foreach (var r in armRenderers) r.enabled = false;

        // LINE UP WHAT IS DRAWN, NOT WHAT IS NAMED. The pack's hand centroid and the weapon's hand centroid
        // are both averaged from baked, skinned vertices, so the move lands the visible hand on the visible
        // grip whatever the rig calls its bones or however its bind poses are laid out.
        int packCount = 0, weaponCount = 0;
        Vector3 packHandAt = HandCentroid(go.GetComponentInChildren<SkinnedMeshRenderer>(), packR, out packCount);
        Vector3 weaponHandAt = armRenderers.Count > 0 && armRenderers[0] is SkinnedMeshRenderer wsmr
            ? HandCentroid(wsmr, acrR, out weaponCount) : acrR.position;
        if (packCount == 0) packHandAt = packR.position;
        if (weaponCount == 0) weaponHandAt = acrR.position;

        Vector3 packDir = packL.position - packR.position;
        Vector3 acrDir = acrL.position - acrR.position;
        if (packDir.sqrMagnitude > 1e-8f && acrDir.sqrMagnitude > 1e-8f)
            swapRoot.rotation = Quaternion.FromToRotation(packDir.normalized, acrDir.normalized) * swapRoot.rotation;
        // recompute after the turn: the centroid moved with the rotation
        Vector3 packHandNow = HandCentroid(go.GetComponentInChildren<SkinnedMeshRenderer>(), packR, out packCount);
        if (packCount == 0) packHandNow = packR.position;
        swapRoot.position += weaponHandAt - packHandNow;

        // THE SECOND HAND. One rigid move can satisfy one hand; the other one then sits wherever the pack's
        // idle pose left it, which is what made the frame look like an arm floating beside the weapon. The
        // pack is turned about the hand that is already placed, and the turn that brings the other hand
        // closest to the weapon's other hand is kept. No rigging, no IK chain, one degree of freedom.
        Transform packHand2 = packL;
        Vector3 wantL = acrL.position;
        int wcount = 0;
        if (armRenderers.Count > 0 && armRenderers[0] is SkinnedMeshRenderer wsmr2)
        {
            var c2 = HandCentroid(wsmr2, acrL, out wcount);
            if (wcount > 0) wantL = c2;
        }
        float bestD = float.MaxValue;
        Quaternion bestRot = swapRoot.rotation;
        Vector3 pivot = packHandNow;
        for (int step = 0; step < 24; step++)
        {
            float ang = step * 15f;
            Quaternion q = Quaternion.AngleAxis(ang, Vector3.up) * swapRoot.rotation;
            Vector3 other = Quaternion.AngleAxis(ang, Vector3.up) * (packHand2.position - pivot) + pivot;
            float dd = Vector3.Distance(other, wantL);
            if (dd < bestD) { bestD = dd; bestRot = q; }
        }
        swapRoot.rotation = bestRot;
        // the pivot hand moved with the turn; put it back on the weapon
        Vector3 packHandAfter = HandCentroid(go.GetComponentInChildren<SkinnedMeshRenderer>(), packR, out packCount);
        if (packCount == 0) packHandAfter = packR.position;
        swapRoot.position += weaponHandAt - packHandAfter;
        packHandNow = packHandAfter;
        // ---- THE BONE AUDIT. Whether the bone we moved is the bone the mesh actually deforms with is a
        // question of identity and weights, not of names: a rig can carry a helper with the same name, and a
        // bone with no vertex weight moves nothing however far it travels. This walks the renderer's own
        // bone array, reports every hand/wrist/forearm bone with its instance id, says whether it is the one
        // we moved (by reference), and counts the vertices it actually holds.
        var audit = new System.Text.StringBuilder();
        var packRenderer = go.GetComponentInChildren<SkinnedMeshRenderer>();
        if (packRenderer != null && packRenderer.sharedMesh != null && packRenderer.bones != null)
        {
            var bw = packRenderer.sharedMesh.boneWeights;
            for (int bi = 0; bi < packRenderer.bones.Length; bi++)
            {
                var b = packRenderer.bones[bi];
                if (b == null) continue;
                string bn = b.name.ToLowerInvariant();
                if (!(bn.Contains("hand") || bn.Contains("wrist") || bn.Contains("forearm"))) continue;
                int held = 0;
                if (bw != null)
                    for (int vi = 0; vi < bw.Length; vi++)
                    {
                        var w = bw[vi];
                        if ((w.boneIndex0 == bi && w.weight0 > 0.1f) || (w.boneIndex1 == bi && w.weight1 > 0.1f)
                            || (w.boneIndex2 == bi && w.weight2 > 0.1f) || (w.boneIndex3 == bi && w.weight3 > 0.1f)) held++;
                    }
                bool isMoved = ReferenceEquals(b, packR);
                audit.Append(b.name).Append("#").Append(b.GetInstanceID()).Append(isMoved ? "(moved)" : "")
                     .Append(":verts").Append(held).Append(' ');
            }
            audit.Append("| bonesInMesh ").Append(packRenderer.bones.Length)
                 .Append(" rootBone ").Append(packRenderer.rootBone != null ? packRenderer.rootBone.name : "none")
                 .Append(" animator ").Append(go.GetComponentInChildren<Animator>() != null);
        }

        // THE NUMBERS, IN THE REPORT. Each pass so far could only say the hand was in the wrong place; the
        // world positions of both hands, before and after the move, are what the next pass needs.
        // wire the left arm: upper arm, forearm, hand of the pack, aimed at the weapon's own left hand
        Transform upL = null;
        foreach (var t2 in swapRoot.GetComponentsInChildren<Transform>(true))
        {
            string n2 = t2.name.ToLowerInvariant();
            if (n2.Contains("forearm") && (n2.Contains("_l") || n2.Contains(".l") || n2.EndsWith("l"))) { ikMidL = t2; break; }
        }
        if (ikMidL != null)
        {
            Transform p2 = ikMidL.parent;
            while (p2 != null && p2 != swapRoot)
            {
                string pn = p2.name.ToLowerInvariant();
                if (pn.Contains("uparm") || pn.Contains("upperarm") || pn.Contains("arm")) { upL = p2; break; }
                p2 = p2.parent;
            }
            ikUpperL = upL;
            ikEndL = packL;
            ikTargetL = acrL;
        }
        IkReport = ikUpperL != null ? "left ik wired" : "left ik not wired";

        string nums = " targetR " + acrR.position.ToString("F3") + " targetL " + acrL.position.ToString("F3")
                    + " packR " + packR.position.ToString("F3") + " packL " + packL.position.ToString("F3")
                    + " rootPos " + swapRoot.position.ToString("F3");
        return "pack " + resourcePath + " mounted, " + posed + ", scale " + k.ToString("F3")
               + ", heights weapon " + acrH.ToString("F3") + " pack " + packH.ToString("F3")
               + ", weapon hands " + acrR.name + "/" + acrL.name + ", hidden renderers " + armRenderers.Count + " still drawn: " + keptNames + ", bones r=" + packR.name + " l=" + packL.name + ", texture " + (packTex != null ? texName : "none, glove colour") + nums + ", secondHandGap " + bestD.ToString("F3") + ", " + IkReport + " | " + audit;
    }

    public bool BuildNow(Transform eye)
    {
        if (Ready) return true;
        var prefab = LoadPrefab();
        if (prefab == null)
        {
            Failure = "no prefab at Resources/" + ResourcePath;
            Debug.LogWarning("ACRVM: " + Failure);
            return false;
        }
        if (eye == null) { Failure = "no camera"; Debug.LogWarning("ACRVM: " + Failure); return false; }

        // THE VIEWMODEL GETS ITS OWN CAMERA, drawn after the world with the depth cleared, so the pair can
        // sit at 0.3 m from the eye without clipping into the street geometry.
        var vmGo = new GameObject("ACR VM Cam");
        vmGo.transform.SetParent(eye, false);
        VmCamera = vmGo.AddComponent<Camera>();

        VmCamera.clearFlags = CameraClearFlags.Depth;
        VmCamera.cullingMask = 1 << VMLayer;
        VmCamera.fieldOfView = HipFov;
        VmCamera.nearClipPlane = 0.01f;
        VmCamera.farClipPlane = 10f;
        VmCamera.depth = eye.GetComponent<Camera>() != null ? eye.GetComponent<Camera>().depth + 1 : 1;
        VmCamera.allowHDR = false;
        VmCamera.allowMSAA = false;

        var anchorGo = new GameObject("ACR Anchor");
        anchorGo.transform.SetParent(vmGo.transform, false);
        Root = anchorGo.transform;

        var go = Instantiate(prefab);
        go.name = "ACR";
        Model = go.transform;
        Model.SetParent(Root, false);
        Model.localPosition = Vector3.zero;
        Model.localRotation = Quaternion.identity;
        SetLayer(anchorGo, VMLayer);

        foreach (var c in go.GetComponentsInChildren<Collider>(true)) c.enabled = false;
        foreach (var r in go.GetComponentsInChildren<Rigidbody>(true)) { r.isKinematic = true; r.detectCollisions = false; }
        foreach (var s in go.GetComponentsInChildren<SkinnedMeshRenderer>(true)) s.updateWhenOffscreen = true;

        // THE MESH NAME, NOT THE OBJECT NAME. The first run matched "Rifle" against the empty "ACRRifle"
        // parent node, so every measurement came back zero and the pair was drawn with no pose at all. The
        // renderer's own mesh name is the one that says which part this is.
        rifle = FindByMeshName(go, "_rifle_0");
        silencer = FindByMeshName(go, "_silencer_0");
        scope = FindByMeshName(go, "_scope_0");
        var arms = FindByMeshName(go, "arms_arms");
        // THE CUT IS OFF. It drops every triangle whose dominant bone starts with arm_ or uparm, which takes
        // the LEFT forearm and hand out of the mesh along with the upper arms - so no IK could ever make a
        // left hand appear, because there was no left arm mesh left to move. The left arm is needed for the
        // grip, so the mesh stays whole.
        // CutArmsAtElbow(arms);
        Debug.Log("ACRVM: parts rifle " + (rifle != null) + " silencer " + (silencer != null)
                  + " scope " + (scope != null) + " arms " + (arms != null));
        Debug.Log("ACRVM: parts rifle " + (rifle != null) + " silencer " + (silencer != null) + " scope " + (scope != null));

        anim = go.GetComponentInChildren<Animation>();
        if (anim == null) anim = go.AddComponent<Animation>();
        anim.playAutomatically = false;
        if (PendingClips != null && PendingClips.Length > 0) AssignClips(PendingClips);
        Debug.Log("ACRVM: animation component " + (anim != null) + ", clips " + anim.GetClipCount());
        bool posed = PlayClip("Idle");
        if (posed) SampleAt(0.40f);
        Debug.Log("ACRVM: idle clip playing before measuring: " + posed);

        // ---- ORIENT FROM THE MODEL. The long axis of the rifle mesh is the barrel; the scope sits above
        // the bore, so the direction from the barrel axis to the scope is up. Both are measured on the posed
        // hierarchy in the root's own space, and the root is then rotated so the barrel runs down +Z.
        Vector3 fwd, up;
        if (!MeasureAxes(out fwd, out up))
        {
            Failure = "could not measure the rifle's own axes";
            Debug.LogWarning("ACRVM: " + Failure);
            return false;
        }
        Quaternion align = Quaternion.LookRotation(fwd, up);
        Root.localRotation = Quaternion.Inverse(align) * Root.localRotation;

        // ---- SCALE FROM THE MODEL. The file is authored in centimetres under a 100x armature node, so after
        // import the rifle should already be about a metre long. It is measured rather than assumed, and only
        // corrected when the answer is not a rifle's length at all.
        float len = RifleLength();
        Debug.Log("ACRVM: rifle measures " + len.ToString("F3") + " m along its barrel at the model's own scale");
        if (len > 0.001f && (len < 0.35f || len > 1.60f))
        {
            float k = 0.95f / len;
            Root.localScale *= k;
            Debug.Log("ACRVM: that is not a rifle's length, so the pair is scaled by " + k.ToString("F4") + " to 0.95 m");
            len = RifleLength();
            Debug.Log("ACRVM: rifle now " + len.ToString("F3") + " m");
        }

        if (PairScale > 0.01f && Mathf.Abs(PairScale - 1f) > 0.01f)
        {
            Root.localScale *= PairScale;
            Debug.Log("ACRVM: pair scaled by " + PairScale.ToString("F2") + " to sit in the lower-right quadrant, rifle now "
                      + RifleLength().ToString("F3") + " m");
        }

        // ---- THE TWO POSES, BOTH DERIVED FROM THE MEASURED GEOMETRY, IN THE VIEWMODEL CAMERA'S SPACE.
        // A point on the model is brought out with InverseTransformPoint (the root's own frame, unscaled),
        // scaled, and rotated by the root's local rotation - so "put the scope centre at (0,0,d)" is a
        // subtraction rather than a guess.
        hipRot = Root.localRotation;
        aimRot = hipRot;

        Vector3 rifleCentre = ToCameraSpace(rifle);
        Vector3 scopeCentre = scope != null ? ToCameraSpace(scope) : rifleCentre + Vector3.up * 0.06f;
        Debug.Log("ACRVM: rifle centre " + rifleCentre.ToString("F3") + ", scope centre " + scopeCentre.ToString("F3")
                  + " in the viewmodel camera's space");

        // THE CAMERA IS THE SHOULDER AND THE EYE. The pair is full length - shoulder to hand on a real-scale
        // rifle - so it is placed by the joint that would be the shoulder, at true scale, and the weapon falls
        // where it falls. Shrinking it was compensating for a camera that sat in the wrong place, and that is
        // why the arm kept growing into the frame.
        Vector3 shoulder = ShoulderOffset();
        Vector3 hipTarget = new Vector3(0f, -0.10f, -0.15f);
        hipPos = hipTarget - shoulder;
        Debug.Log("ACRVM: right shoulder sits at " + shoulder.ToString("F3") + " from the anchor, put at "
                  + hipTarget.ToString("F3") + " from the eye");

        // AIMING IS A NUDGE, NOT A MOVE INTO THE OPTIC. Aiming does not put the camera at the eyepiece: the
        // view stays the first-person view it was, the field of view narrows to AdsFov, and the pair slides by
        // AimOffset toward the centre of the frame. The shoulder anchor and the true scale are the idle frame's,
        // untouched, and nothing is rotated, so the player never ends up inside his own receiver.
        aimRot = hipRot;
        aimPos = hipPos + AimOffset;
        Debug.Log("ACRVM: aim is a nudge from the hip pose, offset " + AimOffset.ToString("F3")
                  + ", fov " + HipFov.ToString("F1") + " -> " + AdsFov.ToString("F1"));

        Root.localPosition = hipPos;
        Root.localRotation = hipRot;

        Ready = true;
        Debug.Log("ACRVM: built. hip pos " + hipPos.ToString("F3") + " aim pos " + aimPos.ToString("F3")
                  + ", rifle " + len.ToString("F3") + " m");
        return true;
    }

    // The barrel's direction and the pair's up, measured: longest axis of the rifle mesh, and the direction
    // from that axis towards the scope's centre.
    bool MeasureAxes(out Vector3 forward, out Vector3 up)
    {
        forward = Vector3.forward;
        up = Vector3.up;
        if (rifle == null) return false;

        // THE BARREL IS THE LINE FROM THE RIFLE TO THE SILENCER, not the longest side of an axis-aligned box.
        // A box around a rifle held at an angle has its longest side across the model, not along it, and the
        // silencer is the one part that is certainly at the muzzle. Up is the direction from the bore to the
        // scope with the barrel's component removed.
        Vector3 rC = LocalCentre(rifle);
        Vector3 fwd = Vector3.zero;
        if (silencer != null) fwd = LocalCentre(silencer) - rC;
        if (fwd.sqrMagnitude < 1e-6f)
        {
            Bounds b = PartBounds(rifle);
            Vector3 sz = b.size;
            int ax = 0;
            if (sz.y > sz[ax]) ax = 1;
            if (sz.z > sz[ax]) ax = 2;
            fwd = Vector3.zero;
            fwd[ax] = 1f;
        }
        forward = fwd.normalized;

        if (scope != null)
        {
            Vector3 toScope = LocalCentre(scope) - rC;
            Vector3 perp = toScope - Vector3.Project(toScope, forward);
            if (perp.sqrMagnitude > 1e-6f) up = perp.normalized;
        }
        Debug.Log("ACRVM: measured forward " + forward.ToString("F3") + " up " + up.ToString("F3")
                  + " from rifle " + rC.ToString("F3"));
        return true;
    }

    // A part's centre in the anchor's own frame, which is where the orientation is decided.
    Vector3 LocalCentre(Transform part)
    {
        if (part == null) return Vector3.zero;
        var r = part.GetComponent<Renderer>();
        if (r == null) return Vector3.zero;
        return Root.worldToLocalMatrix.MultiplyPoint3x4(r.bounds.center);
    }

    // IN WORLD METRES, so the number in the log is the length the player sees and the scale check below
    // is comparing like with like. Measuring in the root's own space reported 121 m both before and after
    // the correction, which made a working scale look broken.
    float RifleLength()
    {
        if (rifle == null) return 0f;
        var rr = rifle.GetComponent<Renderer>();
        if (rr == null) return 0f;
        Bounds b = rr.bounds.size.sqrMagnitude > 1e-8f ? rr.bounds : MeshBounds(rr);
        if (silencer != null)
        {
            var sr = silencer.GetComponent<Renderer>();
            if (sr != null) b.Encapsulate(sr.bounds.size.sqrMagnitude > 1e-8f ? sr.bounds : MeshBounds(sr));
        }
        Vector3 s = b.size;
        return Mathf.Max(s.x, Mathf.Max(s.y, s.z));
    }

    // A point on the model, in the viewmodel camera's space, for the pose the root has right now.
    Vector3 ToCameraSpace(Transform part)
    {
        if (part == null) return Vector3.zero;
        var r = part.GetComponent<Renderer>();
        if (r == null) r = part.GetComponentInChildren<Renderer>();
        Vector3 world = r != null ? (r.bounds.size.sqrMagnitude > 1e-8f ? r.bounds.center : MeshBounds(r).center) : part.position;
        return hipRot * Vector3.Scale(Root.InverseTransformPoint(world), Root.localScale);
    }

    Bounds PartBounds(Transform part)
    {
        if (part == null) return new Bounds(Vector3.zero, Vector3.zero);
        var r = part.GetComponent<Renderer>();
        if (r == null) r = part.GetComponentInChildren<Renderer>();
        if (r == null) return new Bounds(part.position, Vector3.zero);
        // the renderer's bounds are in world space; the root's inverse brings them into the root's own space
        Bounds b = MeshBounds(r);
        Matrix4x4 inv = Root.worldToLocalMatrix;
        Vector3 c = inv.MultiplyPoint3x4(b.center);
        Vector3 e = inv.MultiplyVector(b.extents);
        e = new Vector3(Mathf.Abs(e.x), Mathf.Abs(e.y), Mathf.Abs(e.z));
        return new Bounds(c, e * 2f);
    }

    // THE ARM IS CUT AT THE ELBOW, ON A BONE RATHER THAN A PLANE. The pair is one skinned mesh on one
    // 81-joint skeleton, so there is no upper-arm object to switch off; the triangles are sorted by the bone
    // that dominates each vertex and everything from the elbow back is dropped. Cutting on the bone keeps the
    // sleeve's own cross-section instead of slicing it with a plane, and the skeleton is untouched, so the
    // clips still drive what is left.
    void CutArmsAtElbow(Transform armsPart)
    {
        var smr = armsPart != null ? armsPart.GetComponent<SkinnedMeshRenderer>() : null;
        if (smr == null || smr.sharedMesh == null) { Debug.Log("ACRVM: arm cut skipped, no skinned renderer"); return; }
        var mesh = smr.sharedMesh;
        var bones = smr.bones;
        if (bones == null || bones.Length == 0) { Debug.Log("ACRVM: arm cut skipped, no bones"); return; }
        // WHICH ARM SURVIVES. The first version dropped every bone whose name began with "arm_", which took
        // the forearm with the upper arm and left a bare hand floating at the bottom of the frame - the exact
        // thing that reads as "the weapon is hanging in the air". What is dropped now is only the part that
        // would reach into the camera (clavicle, upper arm, root, the capture helpers) and the whole left
        // arm, because the left hand is not wanted on this weapon. Everything from the elbow forward - forearm,
        // sleeve and hand - is kept.
        bool[] keepBone = new bool[bones.Length];
        var dropped = new System.Text.StringBuilder();
        for (int i = 0; i < bones.Length; i++)
        {
            string n = bones[i] != null ? bones[i].name.ToLowerInvariant() : "";
            bool upper = n.Contains("uparm") || n.Contains("upperarm") || n.Contains("clavicle")
                         || n.Contains("shoulder") || n.Contains("root") || n.Contains("head_cam")
                         || n.Contains("ik_");
            bool left = n.EndsWith("_l") || n.Contains("_left") || n.StartsWith("left_") || n.Contains(".l")
                        || n.Contains("_l_");
            keepBone[i] = !upper && !left;
            if (!keepBone[i] && dropped.Length < 400) dropped.Append(n).Append(' ');
        }
        Debug.Log("ACRVM: arm bones dropped: " + dropped);
        var bw = mesh.boneWeights;
        var tris = mesh.triangles;
        if (bw == null || bw.Length == 0) { Debug.Log("ACRVM: arm cut skipped, no weights"); return; }
        bool[] keepVert = new bool[bw.Length];
        for (int i = 0; i < bw.Length; i++)
        {
            int best = bw[i].boneIndex0; float w = bw[i].weight0;
            if (bw[i].weight1 > w) { w = bw[i].weight1; best = bw[i].boneIndex1; }
            if (bw[i].weight2 > w) { w = bw[i].weight2; best = bw[i].boneIndex2; }
            if (bw[i].weight3 > w) { w = bw[i].weight3; best = bw[i].boneIndex3; }
            keepVert[i] = best >= 0 && best < keepBone.Length && keepBone[best];
        }
        var keep = new System.Collections.Generic.List<int>(tris.Length);
        for (int t = 0; t + 2 < tris.Length; t += 3)
            if (keepVert[tris[t]] && keepVert[tris[t + 1]] && keepVert[tris[t + 2]])
            {
                keep.Add(tris[t]); keep.Add(tris[t + 1]); keep.Add(tris[t + 2]);
            }
        var nm = Object.Instantiate(mesh);
        nm.name = mesh.name + "_elbowcut";
        nm.SetTriangles(keep, 0);
        nm.RecalculateBounds();
        smr.sharedMesh = nm;
        Debug.Log("ACRVM: arm cut at the elbow, " + (keep.Count / 3) + " of " + (tris.Length / 3)
                  + " triangles kept, bones " + bones.Length);
    }

    static Transform FindByMeshName(GameObject go, string part)
    {
        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
        {
            var smr = r as SkinnedMeshRenderer;
            string n = smr != null && smr.sharedMesh != null ? smr.sharedMesh.name : r.name;
            if (n.ToLowerInvariant().Contains(part.ToLowerInvariant())) return r.transform;
        }
        return null;
    }

    // THE BIND POSE, NOT THE SKINNED BOUNDS. A freshly instantiated skinned renderer reports a zero box
    // until it has been updated once, which is what the first run measured. The mesh's own bounds, taken
    // through the renderer's transform, are the geometry as authored and are there on the first frame.
    static Bounds MeshBounds(Renderer r)
    {
        var smr = r as SkinnedMeshRenderer;
        if (smr == null || smr.sharedMesh == null) return r.bounds;
        Bounds local = smr.sharedMesh.bounds;
        Matrix4x4 m = smr.transform.localToWorldMatrix;
        Vector3 c = local.center, e = local.extents;
        Bounds w = new Bounds(m.MultiplyPoint3x4(c), Vector3.zero);
        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = c + new Vector3(((i & 1) == 0 ? -e.x : e.x), ((i & 2) == 0 ? -e.y : e.y), ((i & 4) == 0 ? -e.z : e.z));
            w.Encapsulate(m.MultiplyPoint3x4(corner));
        }
        return w;
    }

    static void SetLayer(GameObject go, int layer)
    {
        go.layer = layer;
        foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
    }

    // THE CLIPS COME FROM THE ASSET, NOT FROM THE INSTANTIATED PREFAB. glTFast's import leaves an Animation
    // component on the prefab with an empty clip list; the eight clips are sub-assets of the .glb, so the
    // editor hands them over and this wires them up by name.
    public void AssignClips(AnimationClip[] clips)
    {
        if (anim == null) anim = GetComponentInChildren<Animation>();
        if (anim == null) { Debug.LogWarning("ACRVM: no Animation component to put the clips on"); return; }
        foreach (var c in clips)
        {
            if (c == null) continue;
            // LEGACY, OR AddClip REFUSES IT. The glTF clips are modern clips, and Animation.AddClip only
            // takes legacy ones - it failed silently and the clip list stayed empty.
            c.legacy = true;
            if (anim.GetClip(c.name) == null) anim.AddClip(c, c.name);
        }
        Debug.Log("ACRVM: clips assigned " + anim.GetClipCount() + " -> " + ClipList());
    }

    // WHERE A PART SITS RELATIVE TO THE ROOT ONCE THE CLIP HAS POSED IT. The bind-pose measurement is what
    // orients and scales the pair, but it is not where the geometry ends up after Idle has run - the clip
    // moves the skeleton, and the first posed run put the whole pair out of frame. This measures the posed
    // renderer instead, so the two poses are anchored to what is actually drawn.
    // The right upper-arm joint, the one the camera stands in for.
    Vector3 ShoulderOffset()
    {
        if (Model == null) return Vector3.zero;
        Transform shoulder = null;
        foreach (var t in Model.GetComponentsInChildren<Transform>(true))
        {
            string n = t.name.ToLowerInvariant();
            if (n.Contains("uparm_r") || n.Contains("arm_r_08") || n.Contains("uparmr")) { shoulder = t; break; }
        }
        if (shoulder == null)
        {
            foreach (var t in Model.GetComponentsInChildren<Transform>(true))
                if (t.name.ToLowerInvariant().Contains("forearm_r")) { shoulder = t; break; }
        }
        if (shoulder == null) { Debug.Log("ACRVM: no right upper-arm bone found"); return Vector3.zero; }
        Debug.Log("ACRVM: shoulder bone " + shoulder.name);
        Vector3 camSpace = Root.parent.InverseTransformPoint(shoulder.position);
        return camSpace - Root.localPosition;
    }

    Vector3 PosedOffset(Transform part)
    {
        if (part == null) return Vector3.zero;
        var r = part.GetComponent<Renderer>();
        if (r == null) return Vector3.zero;
        Vector3 camSpace = Root.parent != null ? Root.parent.InverseTransformPoint(r.bounds.center) : r.bounds.center;
        return camSpace - Root.localPosition;
    }

    public void Recalibrate()
    {
        if (!Ready) return;
        Vector3 cR = PosedOffset(rifle);
        Vector3 cS = scope != null ? PosedOffset(scope) : cR + Vector3.up * 0.06f;
        Vector3 shoulder = ShoulderOffset();
        Debug.Log("ACRVM: posed offsets, rifle " + cR.ToString("F3") + ", scope " + cS.ToString("F3")
                  + ", shoulder " + shoulder.ToString("F3"));
        hipPos = new Vector3(0f, -0.10f, -0.15f) - shoulder;
        // AIMING IS A NUDGE, NOT A MOVE INTO THE OPTIC. Aiming does not put the camera at the eyepiece: the
        // view stays the first-person view it was, the field of view narrows to AdsFov, and the pair slides by
        // AimOffset toward the centre of the frame. The shoulder anchor and the true scale are the idle frame's,
        // untouched, and nothing is rotated, so the player never ends up inside his own receiver.
        aimRot = hipRot;
        aimPos = hipPos + AimOffset;
        Debug.Log("ACRVM: aim is a nudge from the hip pose, offset " + AimOffset.ToString("F3")
                  + ", fov " + HipFov.ToString("F1") + " -> " + AdsFov.ToString("F1"));
        ApplyPose();
    }

    // THE SLIDE FROM THE HIP POSE TO THE AIMED ONE, AND IT IS SMALL. 3 cm left and 4 cm up: enough to pull the
    // pair off the right edge and onto the centre line without walking the camera into the receiver. A slide
    // that puts the muzzle on the centre of the screen is 23 cm up, which puts the eye inside the gun - measured
    // at 1055% of the frame height for the arm and the whole receiver filling the view. The pair keeps the hip
    // pose's rotation: no rotation, no new anchor, no eye relief.
    public Vector3 AimOffset = new Vector3(-0.03f, 0.04f, 0f);

    // ---- THE GAME'S SIDE OF THE VIEWMODEL, THE SAME THREE CALLS THE OLD RIG TAKES: SetAim01 every frame,
    // PlayShoot on a shot, PlayReload on a reload. Nothing else in the game has to know this rig exists.

    // The eight clips are sub-assets of the .glb. In the editor they come off AssetDatabase; at runtime they
    // are loaded off the same Resources path, which is why the model lives under Resources at all.
    public static AnimationClip[] LoadClipsFromResources()
    {
        var clips = Resources.LoadAll<AnimationClip>(ResourcePath);
        if (clips == null || clips.Length == 0)
        {
            Debug.LogWarning("ACRVM: no clips under Resources/" + ResourcePath);
            return null;
        }
        return clips;
    }

    string timedName;
    float timedT;

    // A clip timed to a window the game already owns: the shot to the fire cooldown, the reload to reloadT,
    // so the animation and the weapon state finish together instead of drifting apart.
    // THE KICK COMES FROM THE WEAPON'S OWN RECOIL, not from a constant here: the game hands over recoilVis
    // (1.2 x the vertical recoil of that round) and the jump is that against the top of the table, so a light
    // round barely moves it and the last round of a burst moves it fully. It settles in KickReturn, the same
    // 0.25 s the burst shape uses - if the two disagree the gun and the camera fight and it reads as a shake.
    public void PlayShoot(float window) { PlayTimed("Shoot", window); AddKick(1f); }
    public void PlayShoot(float window, float recoilVis)
    {
        PlayTimed("Shoot", window);
        AddKick(Feel.ReferenceKickDeg > 0.001f ? recoilVis / Feel.ReferenceKickDeg : 1f);
    }
    public void PlayReload(float window) { PlayTimed("Reload_Fast", window); }

    public void PlayTimed(string contains, float window)
    {
        if (!Ready || anim == null) return;
        string want = contains.ToLowerInvariant();
        foreach (AnimationState st in anim)
        {
            if (st == null || st.clip == null) continue;
            if (!st.clip.name.ToLowerInvariant().Contains(want)) continue;
            anim.Stop();
            st.weight = 1f;
            st.enabled = true;
            st.time = 0f;
            // the clip is stretched to the window, not the window to the clip: a 1.65 s reload clip shown
            // over a 2.2 s reload reads as a man who finished and stood there
            st.speed = (window > 0.01f && st.clip.length > 0.01f) ? st.clip.length / window : 1f;
            anim.Play(st.clip.name);
            timedName = st.clip.name;
            timedT = window;
            return;
        }
    }

    void Update()
    {
        if (Ready)
        {
            FeelTick(Time.deltaTime);
            ApplyPose();
        }
        if (timedT <= 0f) return;
        timedT -= Time.deltaTime;
        if (timedT > 0f) return;
        timedT = 0f;
        if (anim == null) return;
        foreach (AnimationState st in anim) if (st != null) st.speed = 1f;
        PlayClip("Idle");
    }

    public void SetAim01(float a) { aim01 = Mathf.Clamp01(a); }

    // ---- THE MOTION. Nothing here is a clip: the ACR carries no aim-idle, so the breath, the bob, the
    // kick and the turn lag are all procedural and all read their size from Feel.
    public AcrFeel Feel = new AcrFeel();
    public float Move01 { get; private set; }
    float breathPhase, bobPhase, kick01;
    Vector3 lagOffset;
    float lagYaw, lagPitch;
    Quaternion lastCamRot = Quaternion.identity;
    bool haveCamRot;

    public void SetMovement(float speed01, bool run)
    {
        Move01 = Mathf.Clamp01(speed01) * (run ? Feel.RunBobMul : 1f);
    }

    // one shot: the weapon jumps now and settles over the next few tenths of a second
    public void AddKick(float amount) { kick01 = Mathf.Clamp01(kick01 + Mathf.Max(0.2f, amount)); }

    public void FeelTick(float dt)
    {
        if (dt <= 0f) return;
        float aim = aim01;
        // breath: a slow rise and fall that only exists while the weapon is up at the eye
        breathPhase += dt * Mathf.PI * 2f * Feel.BreathHz;
        // walking bob, one cycle per stride, and it never runs while standing still
        bobPhase += dt * Mathf.PI * 2f * Feel.WalkBobHz * Mathf.Max(0.35f, Move01);
        // the kick settles back to nothing; a burst keeps re-arming it, which is the point
        kick01 = Mathf.MoveTowards(kick01, 0f, dt * Feel.KickReturn);
        // TURN LAG. The weapon trails the camera by an amount taken from how fast the camera turned, not
        // from where it is pointing: a slow look costs nothing, a flick costs a few centimetres.
        if (VmCamera != null && VmCamera.transform.parent != null)
        {
            var camT = VmCamera.transform.parent;
            if (!haveCamRot) { lastCamRot = camT.rotation; haveCamRot = true; }
            float dy = Mathf.DeltaAngle(lastCamRot.eulerAngles.y, camT.eulerAngles.y);
            float dp = Mathf.DeltaAngle(lastCamRot.eulerAngles.x, camT.eulerAngles.x);
            lastCamRot = camT.rotation;
            lagYaw = Mathf.Lerp(lagYaw, Mathf.Clamp(-dy * Feel.TurnLagDeg, -12f, 12f), Mathf.Clamp01(dt * Feel.TurnLagDamp));
            lagPitch = Mathf.Lerp(lagPitch, Mathf.Clamp(dp * Feel.TurnLagDeg * 0.5f, -8f, 8f), Mathf.Clamp01(dt * Feel.TurnLagDamp));
            lagOffset = new Vector3(Mathf.Clamp(-dy * 0.05f, -0.03f, 0.03f), 0f, 0f);
        }
        _ = aim;
    }

    // WHAT THE BUILD ACTUALLY LOADED, IN ONE LINE. This is the answer to "is the ACR really in the frame":
    // the object, the renderers under it, the clips that came off Resources, and the aim value on the last
    // frame the capture took. A rig that fell back to the old weapon reports zero clips, which is the
    // difference between "the wiring is broken" and "the capture camera could not see it".
    public int ClipCount { get { return anim != null ? anim.GetClipCount() : -1; } }
    public float Aim01 { get { return aim01; } }
    public int RendererCount
    {
        get
        {
            int n = 0;
            if (Model != null)
                foreach (var r in Model.GetComponentsInChildren<Renderer>(true))
                    if (r != null && r.enabled) n++;
            return n;
        }
    }
    public string Describe()
    {
        return (Model != null ? Model.name : "no model") + ", renderers " + RendererCount
             + ", clips " + ClipCount + ", aim01 " + aim01.ToString("F2")
             + ", scale " + PairScale.ToString("F2") + ", shoulder " + ShoulderOffset().ToString("F3");
    }

    // THE OPTIC IS OPAQUE, SO THERE IS NOTHING TO SEE THROUGH. The scope is one mesh with a lens plate and a
    // reticle baked onto it, so however the eye is placed it looks at a back plate. Hiding the scope body
    // while aiming is what a game does in this situation: the world shows, and the reticle is the HUD's own
    // crosshair rather than a picture of a reticle.
    public bool HideScopeWhenAiming = true;
    Renderer scopeRenderer;

    public void ApplyPose()
    {
        if (!Ready) return;
        if (scopeRenderer == null && scope != null) scopeRenderer = scope.GetComponent<Renderer>();
        if (scopeRenderer != null && HideScopeWhenAiming && !SuppressOldViewmodel) scopeRenderer.enabled = aim01 < 0.5f;
        // ---- THE BASE POSE, THEN THE MOTION ON TOP OF IT. Every term is metres or degrees from Feel, so
        // the whole feel of the weapon is tuned in one block instead of hunted through the pose maths.
        float breath = Mathf.Sin(breathPhase) * Feel.BreathAmp * aim01;
        float bob = Mathf.Sin(bobPhase) * Feel.WalkBobAmp * Mathf.Min(1f, Move01);
        float kickUp = kick01 * Feel.KickUp;
        float kickBack = kick01 * Feel.KickBack;
        Vector3 pos = Vector3.Lerp(hipPos, aimPos, aim01);
        pos += Vector3.up * (breath + kickUp + bob) + Vector3.forward * kickBack;
        pos += Quaternion.Euler(0f, lagYaw, 0f) * lagOffset;
        Quaternion rot = Quaternion.Slerp(hipRot, aimRot, aim01);
        rot *= Quaternion.Euler(-kick01 * Feel.KickPitch - breath * 40f, lagYaw, breath * Feel.BreathRollDeg * aim01 + lagPitch * 0.4f);
        Root.localPosition = pos + PoseOffset + CapExtra;
        Root.localRotation = rot;
        if (VmCamera != null) VmCamera.fieldOfView = Mathf.Lerp(HipFov, AdsFov, aim01);
        // one line per big change of the aim value, so the log of a capture says what the last frame was
        if (Mathf.Abs(aim01 - aimLogged) > 0.25f)
        {
            aimLogged = aim01;
            Debug.Log("ACRVM: aim01 " + aim01.ToString("F2") + " fov " + VmCamera.fieldOfView.ToString("F1")
                      + " renderers " + RendererCount + " clips " + ClipCount);
        }
    }

    public bool PlayClip(string contains)
    {
        if (anim == null) return false;
        foreach (AnimationState st in anim)
        {
            if (st == null || st.clip == null) continue;
            if (st.clip.name.ToLowerInvariant().Contains(contains.ToLowerInvariant()))
            {
                anim.Stop();
                st.weight = 1f;
                st.enabled = true;
                anim.Play(st.clip.name);
                return true;
            }
        }
        return false;
    }

    public void SampleAt(float t)
    {
        if (anim == null) return;
        foreach (AnimationState st in anim)
        {
            if (st == null || !st.enabled) continue;
            st.time = Mathf.Repeat(t, Mathf.Max(0.01f, st.length));
            st.speed = 0f;
        }
        anim.Sample();
    }

    public string ClipList()
    {
        if (anim == null) return "none";
        var sb = new System.Text.StringBuilder();
        foreach (AnimationState st in anim)
            if (st != null && st.clip != null) sb.Append(st.clip.name).Append('(').Append(st.length.ToString("F2")).Append("s) ");
        return sb.ToString();
    }
}
