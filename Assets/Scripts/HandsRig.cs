using UnityEngine;
using UnityEngine.Rendering;

// One rig for every weapon. The arms, the rifle and eight clips come from a single CC-BY model
// (Cransh, fps_ak-74m_animations) that ships them together, so the grip is authored rather than solved.
//
// The rifle grip does not guess where the hands go. The model carries its own camera reference bone and
// its own rifle, so the rig is placed by putting that bone on the camera: the framing, the palm on the
// pistol grip, the left hand on the foregrip and the finger curl are then exactly what the artist
// authored, and the clip that plays is the clip that was authored with them. The other grips have no
// weapon of their own in this model, so for them the table below places the rig and the hand pose is the
// AK hold with that weapon's mesh hidden - good enough to see, not a real grip for those weapons yet.
public class HandsRig : MonoBehaviour
{
    // Every line this file prints is the only record of whether the viewmodel ever got in front of the
    // camera, and Debug.Log never leaves the phone. These two write to the steps file as well, which is
    // the file the probe reads back as LAST RUN.
    static void Log(string s)
    {
        Debug.Log(s);
        try { BlackoutDiag.FileNote(s); } catch (System.Exception) { }
    }
    static void Warn(string s)
    {
        Debug.LogWarning(s);
        try { BlackoutDiag.FileNote(s); } catch (System.Exception) { }
    }

    public enum Grip { Rifle, Pistol, Knife, Grenade, Empty }

    // The one material the arms wear. The skin and the sleeve are the same texture, so the character's
    // colour can only be blended over the whole thing; kept here so the tint can be set after the rig
    // is built without walking the hierarchy again.
    Material armMat;

    // THE MODEL IS A .GLB NOW, NOT THE .GLTF. The .gltf next to it needs its .bin and its seven
    // textures resolved by the importer, and in a clean checkout that import leaves nothing behind: the
    // build log says the model is NULL and the model has 0 clips, so the rig never builds and the game
    // draws the fallback white arms. A .glb carries the buffer and the textures inside itself, and the
    // pistol package already proves that path works - it is a .glb in Resources loaded exactly like this.
    const string ModelPath = "Hands/AK74M/AK74M_mobile";
    // the rig test's list, in the rig test's order
    static readonly string[] ModelPaths = { "Hands/AK74M/scene", "Hands/AK74M/AK74M_mobile" };
    // the old path is still tried, so a project where the .gltf does import is not made worse
    const string ModelPathOld = "Hands/AK74M/scene";
    const string CtrlPath = "Hands/AK74M/AK";
    const float Blend = 0.25f;

    struct Pose { public Vector3 pos, eul, aimPos; public float scale; public bool rifle; }
    static readonly Pose[] Poses =
    {
        // Rifle: zero, because the camera bone places it. aimPos is a small push toward the eye.
        new Pose { pos = new Vector3(0.14f, -0.18f, 0.42f), eul = Vector3.zero, aimPos = new Vector3(0.00f, -0.10f, 0.34f), scale = 1f, rifle = true },
        // The other grips are the AK hold with the AK hidden. They sit at the rifle pose's distance
        // on purpose: the old 0.30 m brought a life-size arm 12 cm closer to the eye than the rifle
        // pose that was accepted, and with nothing in front of it that bare forearm filled a third
        // of the frame. Nothing here is guessed any more: the hands are placed where they were
        // already seen to be right, and only the weapon in them changes.
        new Pose { pos = new Vector3(0.14f, -0.19f, 0.42f), eul = Vector3.zero, aimPos = new Vector3(0.00f, -0.10f, 0.34f), scale = 1f, rifle = false },
        new Pose { pos = new Vector3(0.15f, -0.19f, 0.42f), eul = new Vector3(0f, -20f, 0f), aimPos = new Vector3(0.00f, -0.10f, 0.34f), scale = 1f, rifle = false },
        new Pose { pos = new Vector3(0.14f, -0.20f, 0.42f), eul = Vector3.zero, aimPos = new Vector3(0.00f, -0.10f, 0.34f), scale = 1f, rifle = false },
        new Pose { pos = new Vector3(0.15f, -0.21f, 0.42f), eul = Vector3.zero, aimPos = new Vector3(0.00f, -0.10f, 0.34f), scale = 1f, rifle = false },
    };

    // ---- HOLDING A WEAPON THAT IS NOT THIS MODEL'S OWN ----
    //
    // The arms are welded to an AK-74M in this model: the rifle and its magazine are two skinned meshes on
    // the same skeleton as the hands, so the only way the rig could hold anything else was to hide them and
    // let the game's own mesh sit in the frame, held by nothing. That is the weld this removes.
    //
    // Holding is the whole mechanism: the rig is placed every frame so the right palm is on the weapon's
    // grip and the model's own barrel lies along the weapon's bore. Nothing is baked per weapon, because
    // nothing here knows which weapon it is - it measures the one in front of it. A new weapon model needs
    // no entry, no offset and no scale in this file.
    //
    // The rig is NOT parented to the weapon. The game rebuilds the weapon on every swap by destroying its
    // children, so a rig parented under it would be destroyed with them; it stays on the camera and follows.
    Transform heldRoot;
    Vector3 heldGrip, heldFore;
    // 1/s: the align solve is a correction of the clip's own motion, not a snap, so it is smoothed. The
    // floor keeps it moving when a frame reports zero delta (the edit-mode proof pumps frames by hand).
    const float AlignRate = 22f;
    float alignLogT, alignWorstDeg, alignWorstCm, supportLogT;

    public bool HoldsWeapon { get { return heldRoot != null; } }

    // the scale the whole viewmodel is drawn at: the arms and the weapon in them have to be the same size,
    // and this is the one number that says what size that is
    public float ViewmodelScale { get { return biasScale; } }

    Transform root, scaleRoot, camT, headCam, muzzleT, rifleBody;
    // the node the procedural pose writes: it sits between the clip pose and the model, so a pose this
    // rig makes itself composes with the clips instead of fighting them
    Transform procNode;
    Animator anim;
    HandsAnim poseAnim;
    Renderer[] gunRenderers;
    Grip want = Grip.Rifle, shown = Grip.Rifle;
    Vector3 fromPos, toPos, fromEul, toEul;
    float blendT = 1f, aim, shootLen = 0.2f, reloadLen = 1f, backT;
    // 0.35 is the size the capture picked: at life size the rifle covered half the screen, and 0.28
    // made it too small to read. The rest of the fields are the capture's, judged in one build.
    // The live build ran at 1 because only the capture-only SetBias ever wrote this field, and the phone
    // showed what the capture saw at life size: the rifle over half the frame, no hands in view.
    Vector3 bias, biasEul; float biasScale = 0.35f;
    // CAPTURE ONLY: the framing candidates. While a weapon is held this rig is placed by driving the
    // rear sight onto HipSight and its scale is written once when the weapon is taken, so bias alone
    // moves nothing - which is why four different bias values produced four identical frames. These
    // two let one build photograph four real framings instead of one.
    Vector3 capHip; float capScale; bool capFrameOn;
    public void CapFrame(Vector3 hip, float scale)
    {
        capHip = hip; capScale = scale; capFrameOn = true;
        transform.localScale = Vector3.one * scale;
        Log("HANDS: capframe hip " + hip.ToString("F3") + " scale " + scale.ToString("F2"));
    }
    float placeLogT; int placeLogs; int handLogs;
    // sight geometry, measured from the model itself at bind pose (see BindSights)
    Transform handBoneR;
    Transform upArmR, foreArmR, armL, armR;
    Transform[] torsoL, torsoR;
    HandsRetarget retarget;
    bool sightsBound;
    Vector3 rifLocalFwd, rifLocalUp, rearLocal, frontLocal;
    // true while the rig is in front of the camera. FpsGame only hides its own rifle mesh when this is
    // true, so a viewmodel that is somewhere else can never leave the player holding nothing.
    public bool InView
    {
        get
        {
            if (!ready || camT == null || !gameObject.activeInHierarchy) return false;
            // The rifle has to be a thing on the screen, not a point in front of the lens: measure the
            // bounds of the renderers that are actually drawn, and require the centre to sit inside the
            // frame with a margin. A rig that is off to the side, above the frame, or whose rifle
            // renderers were never found must never be allowed to hide the game's own weapon.
            if (gunRenderers == null || gunRenderers.Length == 0) return false;
            bool any = false; Bounds b = new Bounds();
            for (int i = 0; i < gunRenderers.Length; i++)
            {
                var r = gunRenderers[i];
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            if (!any) return false;
            // The Camera component is not always on the transform the rig was attached to: it can sit on
            // a parent or a child of it. Asking only that one transform answered null, and a null camera
            // made every frame report the rig as off screen, which then kept the game's own rifle drawn
            // beside the rig's one.
            var cam = camT.GetComponent<Camera>();
            if (cam == null) cam = camT.GetComponentInParent<Camera>();
            if (cam == null) cam = camT.GetComponentInChildren<Camera>();
            if (cam == null) cam = Camera.main;
            if (cam == null) return false;
            Vector3 v = cam.WorldToViewportPoint(b.center);
            return v.z > 0.10f && v.z < 3f && v.x > 0.06f && v.x < 0.94f && v.y > 0.06f && v.y < 0.94f;
        }
    }
    // where the top of the rear sight sits in camera space: low and to the right at the hip, and on the
    // centre line just under the crosshair when aiming, so the back and front sights are on the eye line.
    // The distance is what decides whether any of this is visible at all: the camera is 65 deg vertical on
    // a 2.2:1 phone screen, which is about 109 deg across, and at 0.92 m a 0.35-scaled rifle is a thumbnail
    // in the middle of the screen. 0.40 m at the same scale is the size the capture judged readable.
    static readonly Vector3 HipSight = new Vector3(0.09f, -0.06f, 0.40f);
    static readonly Vector3 AdsSight = new Vector3(0f, -0.004f, 0.24f);
    bool ready;
    // the model's own rifle is drawn only while the AK is the weapon in hand. Every other weapon is
    // the game's own mesh, so a second rifle on screen was the whole reason the grip read wrong.
    bool modelRifle = true;
    // the left hand is solved onto the foregrip of whatever weapon is actually held, so it stops
    // hanging on the grip of a rifle that is not there
    bool support; Vector3 supportAt; Transform upArmL, foreArmL, handBoneL; bool supportLogged;
    // The left hand's own place on this rifle, in the rifle's space, measured at bind pose: the artist
    // put it on the foregrip, so that is the point the support solve aims at when clips are driving the
    // arms. Without it the left hand goes wherever a clip authored on a different rifle puts it.
    Vector3 supportLocal; bool supportLocalOk; bool supportAuthored;
    // the model's own unit scale: the gltf ships a 100 on its scene root, so the rig has to bring the
    // model back to the size of a real rifle before biasScale decides how big the viewmodel reads
    float modelScale = 1f;
    // the model's own scale, as the import authored it, so the arms can be brought to the weapon's scale
    // by the one factor the weapon was brought by, and by nothing else
    Vector3 rootScaleAuthored = Vector3.one;
    bool sizeChecked; int framesSeen;

    // what the overlay carries so a screenshot answers what a build log cannot: the material each group
    // ended with, whether its colour map is really bound and how big it is, the rifle's measured length,
    // and how far the receiver sits from the eye. No logs have to come off the phone for any of it.
    Renderer armShown, gunShown;
    Renderer[] modelRenderers;
    Quaternion handInRifle; bool handInRifleOk;
    // the right hand's authored rotation in the welded rifle's own frame, captured at the weld before the
    // animator poses anything: the palm faces the grip because the artist put it there, not because the
    // weapon's rotation is copied onto the wrist
    Quaternion handInInnerR; bool handInInnerROk;
    string lightInfo = "LIGHT -";
    string texInfo = "TEX -", sizeInfo = "LEN -";
    bool sizeLocked;
    // THE RIG TEST RIG, AS IT IS. His decision after three failed builds: take the model and its own weapon
    // exactly as the rig test build has them, and stop rebuilding the hold in the game. In this mode the model
    // is instantiated, its own camera node is put on the camera, its own animator plays its own clips, and
    // nothing else is built: no torso chain, no retarget, no procedural pose, no sight solve, no socket hold.
    // Set it to false to get the rebuilt rig back; nothing else reads it.
    public const bool RigTestMode = true;
    // THE RIFLE IS WELDED AND THE NUMBERS ARE WRITTEN DOWN. Everything above this line is the history of a
    // rig that was placed by correcting itself every frame - Place against the clips, SetAim against
    // FovCompensate, the pose table against both - and the capture measured what that produces: a rifle
    // 0.94 m long whose box is inside the frustum and whose pixels are lying across the frame. So the rifle
    // is baked out of its skinned pose once, given to one node, and placed by the constants below. One
    // transform, one owner, no correction. The arms keep their clips underneath it.
    public const bool SimpleHold = true;
    const float HoldLength = 0.94f;                 // an AK-74M with the stock out, in metres
    // THE RIFLE IS 0.94 m LONG, SO ITS CENTRE HAS TO SIT MORE THAN HALF A METRE OUT or its back half is
    // behind the lens: at 0.255 m the lab frame showed nothing but the front sight tip, because that was
    // the only part of it in front of the near plane.
    static readonly Vector3 HoldPos = new Vector3(0.095f, -0.115f, 0.52f);    // hip, camera space
    static readonly Vector3 HoldEuler = new Vector3(0f, -2.5f, 0f);
    static readonly Vector3 AdsPos = new Vector3(0f, -0.058f, 0.46f);
    static readonly Vector3 AdsEuler = Vector3.zero;
    // ============================================================ THE RIFLE'S UP IS AUTHORED
    // SolveHold fixes the bore with FromToRotation, which leaves the turn about the bore free, and that
    // free turn is the roll: the receiver showed its top instead of its side. The last pass took the
    // missing half of the rotation from the magazine, and the magazine cannot give it - it sits 4 cm
    // under the bore on a 39 cm tall weapon, so the part of its offset that is across the bore is noise,
    // and rolling that noise onto the camera's down turned the weapon about a third of a turn about its
    // own bore and put the magazine out of the top of the frame.
    // So the up is written down once, here, in the mesh's own space, and never derived again. It is the
    // axis of the rifle's own box that is across the bore and reaches the sights: of the two axes across
    // the bore, the long one is the one the sights stand on top of and the magazine hangs under, 0.385
    // of the mesh's units against 0.097 of thickness, and in this mesh it is +Y. It is a serialized
    // field so it is visible and editable, and it is read through each part's own orientation below.
    // THE AXIS, READ BACK FROM THE LAB RATHER THAN ASSUMED. With +Y the lab answered "the authored up is
    // 100 percent along the bore": the importer turns the file's long axis onto the mesh's own Y, so in the
    // mesh as Unity holds it the bore is Y and the height - the axis the sights stand on - is Z. -Z is the
    // side the sights are on, and the lab's "top" number is what proves it: an up on the wrong side gives
    // zero, because every corner of the box then projects to or below the anchor.
    [SerializeField] Vector3 rifleUpModel = new Vector3(0f, 0f, -1f);
    Transform rifleHold, rifleInner; float holdLen;
    Quaternion innerRotHip, innerRotAds; Vector3 innerPosHip, innerPosAds; float innerScaleHip = 1f, innerScaleAds = 1f;
    Vector3 gripLocal, guardLocal;

    // world = rot * s * (p - aStock) + tStock, solved from the two anchors and the two targets. The scale is
    // NOT taken from the ratio of the two lengths: it is passed in, because the rifle must be the same size
    // at the hip and down the sights. A weapon that grows when you aim is exactly what he reported.
    static void SolveHold(Vector3 aMuzzle, Vector3 aStock, Vector3 tMuzzle, Vector3 tStock, float s,
                          Vector3 downLocal, out Quaternion rot, out Vector3 pos)
    {
        Vector3 ad = (aMuzzle - aStock).normalized, td = (tMuzzle - tStock).normalized;
        rot = Quaternion.FromToRotation(ad, td);
        // THE ROLL. FromToRotation leaves the rotation about the bore free, which is why the receiver showed
        // its top. The rifle's own down comes in as an argument - the authored axis, not the magazine - and
        // the solved rotation is then rolled about the bore until that down matches the camera's down. Two
        // vectors, one signed angle, no guessing.
        Vector3 p1 = Vector3.ProjectOnPlane(rot * downLocal, td);
        Vector3 p2 = Vector3.ProjectOnPlane(Vector3.down, td);
        if (p1.sqrMagnitude > 1e-8f && p2.sqrMagnitude > 1e-8f)
            rot = Quaternion.AngleAxis(Vector3.SignedAngle(p1.normalized, p2.normalized, td), td) * rot;
        pos = tStock - rot * (s * aStock);
    }

    // THE HANDS HOLD THE WEAPON WITH BOTH BONES OF THE ARM, NOT WITH THE HAND ALONE.
    // A hand bone is the end of a chain. Setting handBoneR.position and handBoneL.position and nothing
    // else leaves the upper arm and the forearm where the clip put them and stretches the sleeve from
    // the elbow to a hand a metre away, which is the arm lying across the middle of the frame and
    // hiding the weapon. So each arm is solved as two bones - shoulder to elbow, elbow to wrist - with
    // the wrist put on the weapon's own grip and handguard points and the elbow placed by a pole, which
    // is the one degree of freedom a two-bone chain has left over. The parent is turned and the children
    // follow: nothing here is scaled, and no bone is moved twice.
    void PlaceHands()
    {
        if (rifleInner == null) return;
        var cam = ViewCam();
        Vector3 down = cam != null ? -cam.transform.up : -transform.up;
        Vector3 right = cam != null ? cam.transform.right : transform.right;
        Vector3 fwd = cam != null ? cam.transform.forward : transform.forward;
        // THE POLES ARE WHERE AN ELBOW GOES, NOT NUMBERS TO TUNE. An elbow sits below the hand that it
        // serves and out to its own side, a little behind it, which is the only thing a two-bone chain
        // cannot work out for itself.
        Vector3 poleR = (down + right * 0.45f - fwd * 0.20f).normalized;
        Vector3 poleL = (down - right * 0.80f - fwd * 0.20f).normalized;
        Vector3 atGrip = rifleInner.TransformPoint(gripLocal);
        Vector3 atGuard = rifleInner.TransformPoint(guardLocal);
        // the right hand on the grip, its wrist turned by the authored grip rotation, not by the weapon's
        // rotation alone: the forearm is aimed by the solve, so copying the weapon onto the wrist only says
        // which way the gun points and leaves the palm facing wherever that lands
        Quaternion wristR = handInInnerROk ? rifleInner.rotation * handInInnerR : rifleInner.rotation;
        ArmIK(upArmR, foreArmR, handBoneR, atGrip, poleR, wristR, true);
        // the left hand on the handguard; its wrist keeps the rotation the clip gives it, which was
        // authored on a foregrip and does not need a second opinion from here
        ArmIK(upArmL, foreArmL, handBoneL, atGuard, poleL, Quaternion.identity, false);
        // WHERE THE HANDS ACTUALLY LANDED. A solve that runs and does not reach reads exactly like a solve
        // that never ran, so the first few frames say which: the bone's own position against the target it
        // was given, and the reach the two bones have.
        if (handLogs < 3)
        {
            handLogs++;
            Log("HANDS: right hand " + Pos(handBoneR) + " at " + atGrip.ToString("F3")
                + " off " + Cm(handBoneR, atGrip) + " cm, reach " + Reach(upArmR, foreArmR, handBoneR)
                + " cm, need " + Need(upArmR, atGrip) + " cm");
            Log("HANDS: left hand " + Pos(handBoneL) + " at " + atGuard.ToString("F3")
                + " off " + Cm(handBoneL, atGuard) + " cm, reach " + Reach(upArmL, foreArmL, handBoneL)
                + " cm, need " + Need(upArmL, atGuard) + " cm");
        }
    }

    // One arm, solved. The elbow lands on the plane the pole picks out, the wrist lands on the target,
    // and the reach is clamped to what the two bones can actually span so a target just out of range
    // straightens the arm instead of breaking it.
    void ArmIK(Transform upper, Transform fore, Transform hand, Vector3 target, Vector3 pole,
               Quaternion wrist, bool turnWrist)
    {
        if (upper == null || fore == null || hand == null) return;
        float l1 = Vector3.Distance(upper.position, fore.position);
        float l2 = Vector3.Distance(fore.position, hand.position);
        Vector3 to = target - upper.position;
        float reach = to.magnitude;
        if (l1 < 1e-5f || l2 < 1e-5f || reach < 1e-5f) return;
        Vector3 dir = to / reach;
        float d = Mathf.Clamp(reach, Mathf.Abs(l1 - l2) + 1e-3f, l1 + l2 - 1e-3f);
        Vector3 bend = Vector3.ProjectOnPlane(pole, dir);
        if (bend.sqrMagnitude < 1e-8f) bend = Vector3.ProjectOnPlane(transform.up, dir);
        if (bend.sqrMagnitude < 1e-8f) return;
        bend.Normalize();
        // the shoulder angle, from the triangle the two bones and the reach make
        float cosA = Mathf.Clamp((l1 * l1 + d * d - l2 * l2) / (2f * l1 * d), -1f, 1f);
        Vector3 axis = Vector3.Cross(dir, bend);
        if (axis.sqrMagnitude < 1e-8f) return;
        Vector3 upperDir = Quaternion.AngleAxis(Mathf.Acos(cosA) * Mathf.Rad2Deg, axis.normalized) * dir;
        TurnBone(upper, fore, upperDir);
        Vector3 wristDir = target - fore.position;
        if (wristDir.sqrMagnitude < 1e-8f) return;
        TurnBone(fore, hand, wristDir.normalized);
        if (turnWrist) hand.rotation = wrist;
    }

    static string Pos(Transform t) { return t == null ? "NONE" : t.position.ToString("F3"); }
    static string Cm(Transform t, Vector3 target)
    {
        return t == null ? "?" : (Vector3.Distance(t.position, target) * 100f).ToString("F1");
    }
    static string Reach(Transform a, Transform b, Transform c)
    {
        if (a == null || b == null || c == null) return "?";
        return ((Vector3.Distance(a.position, b.position) + Vector3.Distance(b.position, c.position)) * 100f).ToString("F1");
    }
    static string Need(Transform a, Vector3 target)
    {
        return a == null ? "?" : (Vector3.Distance(a.position, target) * 100f).ToString("F1");
    }

    // Turn a bone so the line to its own child lies along a direction. The child comes with it, which is
    // the whole point: the chain follows the hand instead of the sleeve stretching to reach it.
    static void TurnBone(Transform b, Transform child, Vector3 worldDir)
    {
        if (b == null || child == null) return;
        Vector3 cur = child.position - b.position;
        if (cur.sqrMagnitude < 1e-10f) return;
        b.rotation = Quaternion.FromToRotation(cur, worldDir) * b.rotation;
    }

    // THE AUTHORED UP, CARRIED INTO THE WELDED FRAME. The baked parts keep the mesh's own orientation, so
    // the mesh's own axis converts with one direction change per part. The parts are averaged so a single
    // stray part cannot decide the roll.
    Vector3 AuthoredUp(Transform frame, Renderer[] parts)
    {
        Vector3 sum = Vector3.zero; int n = 0;
        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i] == null) continue;
            Vector3 l = frame.InverseTransformDirection(parts[i].transform.TransformDirection(rifleUpModel));
            if (l.sqrMagnitude < 1e-8f) continue;
            sum += l.normalized; n++;
        }
        if (n == 0) { Log("HANDS: no baked part to read the up from, using the rig's up"); return Vector3.up; }
        sum /= n;
        if (sum.sqrMagnitude < 1e-8f) { Log("HANDS: the authored up cancels across the parts, using the rig's up"); return Vector3.up; }
        return sum.normalized;
    }

    void ApplyHold(float aim)
    {
        if (rifleInner == null) return;
        Vector3 cp = Vector3.Lerp(innerPosHip, innerPosAds, aim);
        Quaternion cr = Quaternion.Slerp(innerRotHip, innerRotAds, aim);
        float cs = Mathf.Lerp(innerScaleHip, innerScaleAds, aim);
        var cam = ViewCam();
        if (cam != null)
        {
            rifleInner.position = cam.transform.TransformPoint(cp);
            rifleInner.rotation = cam.transform.rotation * cr;
        }
        else
        {
            rifleInner.localPosition = cp;
            rifleInner.localRotation = cr;
        }
        rifleInner.localScale = Vector3.one * cs;
    }
    float baseFov = 65f;
    // THE RIG TEST'S MODEL, BROUGHT TO THE SIZE OF A RIFLE. This mode returns before the drawn-size
    // measurement the game path does, so the model was drawn at the author's units: the capture measured a
    // 2.09 m rifle and 2.46 m of arms. One measured factor, 0.94 m / the rifle's own length, applied in
    // FovCompensate because that is the only writer of the rig's scale in this mode.
    float testNorm = 1f;
    // THE MOTION LAYER. It is applied to the rig's own root, never inside the model, so the rig test's
    // shape, weapon and scale are untouched: sway and bob with the feet, a damped recoil on every shot,
    // a little breathing at rest, and a dip through the reload.
    Vector3 rigBasePos; Quaternion rigBaseRot; bool rigBaseReady;
    float mtWalk, mtRun, mtPhase, mtReload, mtAim, mtT, lastSwayAim;
    float recoil, recoilV;
    string idleState, locoState;
    Vector3 sway;
    int clipMissLogged;
    // THE FEEL TEST'S TWO KNOBS. MotionScale multiplies the whole layer (light / medium / heavy), and the
    // two readouts are what the test screen prints so he can say a number instead of "heavy".
    // THE ONE NUMBER FOR THE WHOLE FEEL. He tried the three in the feel test and picked MEDIUM, so this is
    // the value the game ships: 0.50 is what the feel test called LIGHT and 1.90 what it called HEAVY. Change
    // this one line to change bob, sway, recoil, breathing and the reload dip together.
    public const float FeelLight = 0.50f, FeelMedium = 1.00f, FeelHeavy = 1.90f;
    public static float MotionScale = FeelMedium;
    public float BobNow { get { return bobNow; } }
    public float RecoilNow { get { return recoil; } }
    float bobNow;
    int rollLogged;
    int sizeChecks;
    float recZ = -1f;
    // the viewmodel's own field of view, as a scale (see SetAim)
    float vmScale = 1f, vmLogged = 1f;

    // where the receiver sits in front of the eye, in metres: the one number that says whether the
    // rifle ended up where the placement maths thinks it did
    public float ReceiverZ
    {
        get
        {
            if (!ready || camT == null || rifleBody == null) return -999f;
            return camT.InverseTransformPoint(rifleBody.position).z;
        }
    }

    public bool Ready { get { return ready; } }
    public bool RifleShown { get { return modelRifle; } }
    // what the build log has to say if the hands are still invisible on the phone: one line, printed
    // once at the first shot, that names every condition the viewmodel depends on
    public bool SightsBound { get { return sightsBound; } }
    // the one line the on-screen readout carries, so a recording from the phone answers the questions
    // we cannot answer from a build log: is the rig up, did the sights bind, how many rifle renderers
    // were found, and does the game think the rifle is on screen
    public string PerfLine
    {
        get
        {
            if (!ready) return "hands: no rig";
            return "hands " + (sightsBound ? "bound" : "NOTbound")
                 + " rrend " + (gunRenderers != null ? gunRenderers.Length : 0)
                 + " inView " + (InView ? "Y" : "N");
        }
    }

    // The overlay lines, in the order they are read off a screenshot: is the rig up and are the sights
    // bound, what material the arms wear and what shader and map it really has on the device, the same for
    // the rifle, what the rifle measures, and where its receiver sits relative to the eye.
    public string[] Diag
    {
        get
        {
            return new string[]
            {
                "RIG " + (ready ? "up" : "NONE") + " sights " + (sightsBound ? "ok" : "NO")
                    + " rrend " + (gunRenderers != null ? gunRenderers.Length : 0)
                    + " clip " + (poseAnim != null && poseAnim.ok ? "ok" : "NO")
                    + " wrist " + (handInRifleOk ? "snap" : "NO")
                    + " inView " + (InView ? "Y" : "N"),
                "ARM " + Describe(armShown),
                "GUN " + Describe(gunShown),
                RendererList(),
                GunState(),
                PipelineLine(),
                lightInfo,
                sizeInfo,
                texInfo,
                "MAT " + MatLine(gunShown, "gun") + " | " + MatLine(armShown, "arm"),
                ScaleLine(),
                "EYE receiver " + (recZ < 0f ? "-" : recZ.ToString("F2") + "m"),
            };
        }
    }

    // ---- the frame audit ---------------------------------------------------------------
    // ONE LINE PER RENDERER THE CAMERA DRAWS, in the terms the complaint was made in. "One hand is white
    // and the other is coloured" is a fact about a renderer, and the two hands are not necessarily the same
    // renderer: the arms of this model are a single skinned mesh, so a white hand beside a coloured one is
    // either a second object in the frame or a second material slot nobody set. This prints which object
    // each one is, which rig it belongs to, the material it really carries, its shader, whether that
    // shader's colour map property is bound and to what, and whether it is switched on at all. Compared
    // side by side on one screenshot, the white one names itself.
    public static string Audit(Renderer r, string tag)
    {
        if (r == null) return "A " + tag + " null";
        var sb = new System.Text.StringBuilder(96);
        sb.Append("A ").Append(tag).Append(' ').Append(Short(r.name));
        sb.Append(r is SkinnedMeshRenderer ? " S" : " M");
        var ms = r.sharedMaterials;
        sb.Append(" sl").Append(ms == null ? 0 : ms.Length);
        if (ms != null && ms.Length > 0 && ms[0] != null)
        {
            var m = ms[0];
            sb.Append(' ').Append(Short(m.name));
            sb.Append(' ').Append(m.shader != null ? Short(m.shader.name) : "noSh");
            sb.Append(" MT:").Append(Prop(m, "_MainTex")).Append(" BM:").Append(Prop(m, "_BaseMap"));
        }
        else sb.Append(" NOMAT");
        sb.Append(r.enabled ? " en1" : " en0");
        sb.Append(r.gameObject.activeInHierarchy ? " act1" : " act0");
        return sb.ToString();
    }

    // HOW MANY PIXELS THE RIFLE COVERS ON SCREEN, from the camera's own projection rather than from the
    // scale the code believes it set. The eight corners of the rifle's world box are projected and the span
    // of the ones in front of the camera is the answer. This is the number he was promised would not change
    // when he aims, so it is measured at the hip, at the sights and mid-reload and put on the overlay.
    // A skinned mesh reports bounds that follow its bones, so this is the drawn box, not a guess.
    public bool PxSize(out float w, out float h)
    {
        w = 0f; h = 0f;
        var cam = ViewCam();
        if (cam == null) return false;
        Renderer r = gunShown;
        if (r == null && gunRenderers != null && gunRenderers.Length > 0) r = gunRenderers[0];
        if (r == null) return false;
        Bounds b = r.bounds;
        Vector3 c = b.center, e = b.extents;
        float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
        int used = 0;
        for (int i = 0; i < 8; i++)
        {
            Vector3 p = c + new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z);
            Vector3 s = cam.WorldToScreenPoint(p);
            if (s.z <= 0f) continue;
            used++;
            if (s.x < minX) minX = s.x;
            if (s.x > maxX) maxX = s.x;
            if (s.y < minY) minY = s.y;
            if (s.y > maxY) maxY = s.y;
        }
        if (used < 2) return false;
        w = maxX - minX; h = maxY - minY;
        return true;
    }

    // The same question asked a second, independent way: the barrel and the receiver are two real points
    // on the model, so the pixel distance between them is a length on screen that owes nothing to a bounding
    // box. If one number moves and the other does not, the box is what moved.
    public float AxisPx()
    {
        var cam = ViewCam();
        if (cam == null || muzzleT == null || rifleBody == null) return -1f;
        Vector3 a = cam.WorldToScreenPoint(muzzleT.position);
        Vector3 b = cam.WorldToScreenPoint(rifleBody.position);
        if (a.z <= 0f || b.z <= 0f) return -1f;
        return Vector2.Distance(new Vector2(a.x, a.y), new Vector2(b.x, b.y));
    }

    // What a renderer really draws with, read back after the material was set, not what was intended. The
    // renderer's own name is first, because the line is only useful if it says which object it is about.
    static string Describe(Renderer r)
    {
        if (r == null) return "no renderer";
        var m = r.sharedMaterial;
        if (m == null) return Short(r.name) + " NULL material";
        var t = m.mainTexture;
        // mainTexture is only a shorthand for whichever property the shader calls its main one. Built-in
        // Standard reads _MainTex and URP Lit reads _BaseMap, so both are asked for by name and both are
        // printed: a material can look right in the inspector and bind nothing the shader ever samples.
        string bind = " MT:" + Prop(m, "_MainTex") + " BM:" + Prop(m, "_BaseMap");
        return Short(r.name) + " " + Short(m.name) + " " + (m.shader != null ? Short(m.shader.name) : "noShader")
             + (m.shader != null && m.shader.isSupported ? " sup" : " UNSUPPORTED")
             + " | " + (t == null ? "tex NONE" : "tex " + Short(t.name) + " " + t.width + "x" + t.height + " " + FormatOf(t))
             + (m.HasProperty("_Metallic") ? " m" + m.GetFloat("_Metallic").ToString("F2") : "") + bind;
    }
    static string Short(string s)
    {
        if (string.IsNullOrEmpty(s)) return "?";
        return s.Length <= 16 ? s : s.Substring(0, 16);
    }
    // Every renderer on the model with its slot count and the first material on it, because assuming one
    // material stands for all of them is how a renderer keeps the material the import gave it.
    string RendererList()
    {
        if (modelRenderers == null || modelRenderers.Length == 0) return "REND none";
        var sb = new System.Text.StringBuilder("REND " + modelRenderers.Length + ":");
        int n = Mathf.Min(modelRenderers.Length, 5);
        for (int i = 0; i < n; i++)
        {
            var r = modelRenderers[i];
            if (r == null) { sb.Append(" null"); continue; }
            var ms = r.sharedMaterials;
            sb.Append(" ").Append(Short(r.name)).Append("[").Append(ms == null ? 0 : ms.Length).Append(":");
            if (ms != null && ms.Length > 0 && ms[0] != null) sb.Append(Short(ms[0].name));
            sb.Append("]");
        }
        if (modelRenderers.Length > n) sb.Append(" +").Append(modelRenderers.Length - n);
        return sb.ToString();
    }

    // The pipeline the build really runs and the device's graphics api: a null currentRenderPipeline is
    // built-in, and a shader that is right on the desktop can still be unsupported here.
    static string PipelineLine()
    {
        var rp = GraphicsSettings.currentRenderPipeline;
        return "PIPE " + (rp == null ? "builtin" : Short(rp.name)) + " dev " + SystemInfo.graphicsDeviceType;
    }

    // Are the rifle renderers the ones being drawn, and where does the game think they are? "en 2/2 vis 1"
    // is enabled out of found and how many the camera can see; vp is the viewport point of their box.
    string GunState()
    {
        if (gunRenderers == null || gunRenderers.Length == 0) return "GUNR none found";
        int en = 0; bool any = false; Bounds b = new Bounds();
        for (int i = 0; i < gunRenderers.Length; i++)
        {
            var r = gunRenderers[i];
            if (r == null) continue;
            if (r.enabled) en++;
            if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
            if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
        }
        string vp = "-";
        Camera cam = null;
        if (camT != null)
        {
            cam = camT.GetComponent<Camera>();
            if (cam == null) cam = camT.GetComponentInParent<Camera>();
            if (cam == null) cam = camT.GetComponentInChildren<Camera>();
        }
        if (cam == null) cam = Camera.main;
        if (any && cam != null)
        {
            Vector3 v = cam.WorldToViewportPoint(b.center);
            vp = v.x.ToString("F2") + "," + v.y.ToString("F2") + "," + v.z.ToString("F2");
        }
        return "GUNR " + gunRenderers.Length + " en " + en + "/" + gunRenderers.Length
             + " vis " + (any ? 1 : 0) + " vp " + vp + (cam == null ? " noCam" : "");
    }

    // the format the map really arrived in on this device, which is the one import setting that can turn
    // a map that loads on the desktop into something the gpu cannot sample
    static string FormatOf(Texture t)
    {
        var t2 = t as Texture2D;
        return t2 == null ? "" : t2.format.ToString();
    }
    // what one named texture property holds: the map's name, "none" when the property exists and is empty,
    // "noProp" when this shader has no such property at all
    static string Prop(Material m, string name)
    {
        if (m == null || !m.HasProperty(name)) return "noProp";
        var t = m.GetTexture(name);
        return t == null ? "none" : Short(t.name);
    }
    static string MapName(Texture t)
    {
        return t == null ? "NONE" : Short(t.name) + " " + t.width + "x" + t.height;
    }
    // The shaders a phone build can be relied on to carry, best looking first. Standard is the one that
    // reads like the rest of the game; Unlit/Texture is the last resort and is still better than a white
    // surface, because it draws the map at full brightness with no lighting to wash it out.
    // The shader of the first renderer on the model that has one: whatever the imported material was built
    // on is a shader this build contains, which is exactly the property a Shader.Find list does not have.
    static Shader ViewShaderOf(GameObject root)
    {
        if (root != null)
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || r.sharedMaterial == null) continue;
                var sh = r.sharedMaterial.shader;
                if (sh == null) continue;
                // THE THREE THINGS THAT DECIDE WHETHER THE VIEWMODEL CAN DRAW AT ALL. A null shader is a
                // material with no shader; Hidden/InternalErrorShader is a build that stripped the one it was
                // imported with; and isSupported false is the device refusing it, which no binding code can
                // fix. One line, once, so the next log answers this instead of a screenshot.
                if (shaderLogged == 0)
                {
                    shaderLogged = 1;
                    Log("HANDS: shader on the model, first renderer " + r.name + " = " + sh.name
                        + ", null False, isSupported " + sh.isSupported);
                }
                if (sh.name != "Hidden/InternalErrorShader") return sh;
            }
        return ViewShader();
    }

    static int shaderLogged;

    // EVERY NAME THE COLOUR MAP GOES BY. mainTexture writes _MainTex, which is what Standard and the legacy
    // shaders read; URP reads _BaseMap and HDRP _BaseColorMap. Setting only the names that exist on the
    // shader in hand is the difference between a textured rifle and a white one, and which names took is
    // written to the overlay, so the next screenshot says it instead of a guess.
    static string SetMap(Material m, Texture t)
    {
        if (m == null || t == null) return "NO MAP";
        m.mainTexture = t;
        string stuck = "main";
        if (m.HasProperty("_MainTex")) { m.SetTexture("_MainTex", t); stuck += "+MainTex"; }
        if (m.HasProperty("_BaseMap")) { m.SetTexture("_BaseMap", t); stuck += "+BaseMap"; }
        if (m.HasProperty("_BaseColorMap")) { m.SetTexture("_BaseColorMap", t); stuck += "+BaseColorMap"; }
        return stuck;
    }

    // the size of the map that actually loaded, because a map that arrives at a quarter of its pixels is a
    // map that was imported too small, and that is a number, not an impression
    static string TexSize(Texture t) { return t == null ? "none" : t.width + "x" + t.height; }

    // A gltf material can arrive transparent, and a rifle drawn with alpha blending and no opaque pass draws
    // nothing at all: a viewmodel that is there in the hierarchy and invisible on the screen. Everything the
    // rig draws is opaque by construction, so this is applied to every material it touches.
    static void Opaque(Material m)
    {
        if (m == null) return;
        if (m.HasProperty("_Mode")) m.SetFloat("_Mode", 0f);
        if (m.HasProperty("_SrcBlend")) m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
        if (m.HasProperty("_DstBlend")) m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.Zero);
        if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 1f);
        m.DisableKeyword("_ALPHATEST_ON");
        m.DisableKeyword("_ALPHABLEND_ON");
        m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        m.SetOverrideTag("RenderType", "Opaque");
        m.renderQueue = -1;
    }

    // WHAT ONE RENDERER IS ACTUALLY DRAWING WITH. A rifle that is not on screen is one of three things: no
    // material, a material whose blend mode makes it invisible, or a shader with no colour map. This says
    // which, per renderer, on the device rather than in a guess.
    static string MatLine(Renderer r, string tag)
    {
        if (r == null) return tag + " none";
        var m = r.sharedMaterial;
        if (m == null) return tag + " NOMAT";
        string blend = m.IsKeywordEnabled("_ALPHABLEND_ON") ? "ALPHA"
                     : m.IsKeywordEnabled("_ALPHATEST_ON") ? "cut" : "opaque";
        return tag + " " + (m.shader != null ? Short(m.shader.name) : "NOshader")
             + " rq" + m.renderQueue + " " + blend
             + " main " + Prop(m, "_MainTex") + " base " + Prop(m, "_BaseMap");
    }

    Camera ViewCam()
    {
        if (camT == null) return Camera.main;
        var c = camT.GetComponent<Camera>();
        if (c == null) c = camT.GetComponentInParent<Camera>();
        if (c == null) c = camT.GetComponentInChildren<Camera>();
        return c != null ? c : Camera.main;
    }

    // WHERE THE RIFLE REALLY IS AND WHETHER THE CAMERA IS ALLOWED TO DRAW IT: the world scale the renderer
    // ends up with, its layer against the camera's mask, and the distance from the eye to the nearest point
    // of its box against the near clip. A scale of zero, a layer outside the mask and a box inside the near
    // plane are the three ways a renderer that exists is not drawn, and each has a number here.
    string ScaleLine()
    {
        var r = gunShown;
        if (r == null && gunRenderers != null && gunRenderers.Length > 0) r = gunRenderers[0];
        if (r == null) return "SCALE no rifle renderer";
        var cam = ViewCam();
        float gap = -1f;
        if (camT != null)
        {
            var b = r.bounds;
            gap = Vector3.Distance(camT.position, b.ClosestPoint(camT.position));
        }
        int layer = r.gameObject.layer;
        bool inMask = cam != null && (cam.cullingMask & (1 << layer)) != 0;
        return "SCALE world " + r.transform.lossyScale.x.ToString("F4")
             + " layer " + layer + " mask " + (inMask ? 1 : 0)
             + " gap " + gap.ToString("F2") + "m near " + (cam != null ? cam.nearClipPlane.ToString("F2") : "-")
             + " shadows " + r.shadowCastingMode.ToString();
    }

    static Shader ViewShader()
    {
        string[] order = { "Standard", "Universal Render Pipeline/Lit", "Legacy Shaders/Diffuse", "Mobile/Diffuse", "Unlit/Texture", "Sprites/Default" };
        for (int i = 0; i < order.Length; i++)
        {
            var s = Shader.Find(order[i]);
            if (s == null) { Log("HANDS: Shader.Find missed " + order[i] + " (not in this build)"); continue; }
            Log("HANDS: Shader.Find chose " + s.name + ", isSupported " + s.isSupported);
            if (s != null) return s;
        }
        Log("HANDS: Shader.Find found none of the fallback list");
        return null;
    }

    // A MATERIAL ASSET IS A HARD REFERENCE, AND THAT IS THE POINT OF IT. A material built from Shader.Find
    // leaves the shader unreferenced by any asset, and an unreferenced shader is one the build may strip: the
    // viewmodel then draws with a missing shader, which on the phone is the white arms and the invisible
    // rifle. The asset carries the shader into the build by being in it; this only borrows its shader and
    // then sets the map and the blend mode as before. If the asset is missing or its shader did not survive,
    // this says so and the old path runs unchanged, so the asset can never be the thing that breaks a build.
    const string SkinMatPath = "Viewmodel/ViewmodelSkin";
    static Material ViewMaterialAsset()
    {
        var m = Resources.Load<Material>(SkinMatPath);
        if (m == null) { Warn("HANDS: no material asset at Resources/" + SkinMatPath + ", building the material from Shader.Find"); return null; }
        if (m.shader == null || m.shader.name == "Hidden/InternalErrorShader")
        {
            Warn("HANDS: material asset " + SkinMatPath + " has no usable shader (" + (m.shader == null ? "null" : m.shader.name) + ")");
            return null;
        }
        Log("HANDS: material asset " + SkinMatPath + " carries shader " + m.shader.name + ", isSupported " + m.shader.isSupported);
        return m;
    }
    // A colour map made in code, for the case where the model's texture file did not come through the
    // build: a material with a null map draws white, and white is the exact thing being fixed.
    static Texture2D Solid(Color c, string name)
    {
        var t = new Texture2D(4, 4, TextureFormat.RGBA32, false);
        t.name = name;
        var px = new Color32[16];
        Color32 c32 = c;
        for (int i = 0; i < px.Length; i++) px[i] = c32;
        t.SetPixels32(px);
        t.Apply(false, false);
        return t;
    }
    public string State
    {
        get
        {
            return "ready=" + ready + " sights=" + (sightsBound ? "bound" : "NOT bound") + " grip=" + want
                + " clips=" + (poseAnim != null && poseAnim.ok) + " scale=" + biasScale.ToString("F2")
                + " modelRifle=" + modelRifle + " rifleBone=" + (rifleBody != null) + " hands=" + (handBoneL != null) + "/" + (handBoneR != null);
        }
    }
    GameObject viewLightGo;
    public void Cleanup()
    {
        if (viewLightGo != null) { Destroy(viewLightGo); viewLightGo = null; }
    }
    public Transform MuzzlePoint { get { return muzzleT; } }
    public Transform RightHand { get { return root; } }

    public static HandsRig Attach(Transform cam)
    {
        if (cam == null) return null;
        // THE RIG TEST'S ORDER, COPIED. The rig test asks for the .gltf scene first and falls back to the
        // self-contained .glb, and it is the build that draws this model correctly on his phone. The game
        // asked for the .glb alone, so the two builds were not loading the same thing. Both are tried in
        // the same order here and the log names the one that answered.
        GameObject pf = null;
        string usedPath = null;
        for (int i = 0; i < ModelPaths.Length && pf == null; i++)
        {
            pf = Resources.Load<GameObject>(ModelPaths[i]);
            if (pf != null) usedPath = ModelPaths[i];
        }
        if (pf == null) { Warn("HANDS: no model in Resources at " + string.Join(", ", ModelPaths) + ", keeping the old arms"); return null; }
        Log("HANDS: model " + usedPath + " renderers " + pf.GetComponentsInChildren<Renderer>(true).Length);
        var go = new GameObject("HandsRig");
        go.transform.SetParent(cam, false);
        var r = go.AddComponent<HandsRig>();
        try { r.Build(pf, cam); }
        catch (System.Exception e) { Warn("HANDS: rig build failed, " + e); }
        if (!r.Ready)
        {
            // A half-built rig hangs in front of the camera and its light is parented to the camera, not
            // to the rig, so both have to go or the frame is dirty for the rest of the match.
            r.Cleanup();
            Destroy(go);
            return null;
        }
        return r;
    }

    void Build(GameObject pf, Transform cam)
    {
        camT = cam;
        GameObject poseGo;
        var inst = Instantiate(pf);
        inst.name = "HandsModel";
        root = inst.transform;
        rootScaleAuthored = root.localScale;
        root.SetParent(transform, false);
        // The pose node: the clips animate this transform and the align step keeps writing the rig above
        // it, so a real animation and the sight correction never write the same transform.
        poseGo = new GameObject("HandsPose");
        poseGo.transform.SetParent(transform, false);
        // The normalisation scale lives on a node of its own, with nothing else writing it: the model root
        // is left at the scale it was authored with, and the viewmodel bias and the fov compensation stay
        // on the rig above. One transform, one owner, so a change to any of the three cannot quietly undo
        // another, and the measurement below always has a known frame to measure in.
        var scaleGo = new GameObject("WeaponScaleRoot");
        scaleRoot = scaleGo.transform;
        procNode = new GameObject("HandsProc").transform;
        procNode.SetParent(poseGo.transform, false);
        scaleRoot.SetParent(procNode, false);
        root.SetParent(scaleRoot, false);

        // the model's own camera reference and muzzle: the first is what places the rig, the second is
        // where the flash and the tracer leave from, so neither is a guessed offset
        foreach (var t in inst.GetComponentsInChildren<Transform>())
        {
            if (headCam == null && t.name.StartsWith("Head_Cam")) headCam = t;
            if (muzzleT == null && t.name.StartsWith("Rif_end")) muzzleT = t;
            // the exported node is "Rif_059" and its tip "Rif_end_079", so an exact "Rif" match
            // never fired: the barrel alignment then measured from the model root and turned the
            // whole rig, which is the rifle arriving side-on and the hand off the grip
            if (rifleBody == null && (t.name == "Rif" || (t.name.StartsWith("Rif_") && !t.name.StartsWith("Rif_end")))) rifleBody = t;
            if (upArmL == null && t.name.StartsWith("UpArm_L")) upArmL = t;
            if (foreArmL == null && t.name.StartsWith("Forearm_L")) foreArmL = t;
            if (handBoneL == null && t.name.StartsWith("Hand_L")) handBoneL = t;
            if (handBoneR == null && t.name.StartsWith("Hand_R")) handBoneR = t;
            if (upArmR == null && t.name.StartsWith("UpArm_R")) upArmR = t;
            if (armL == null && t.name.StartsWith("Arm_L")) armL = t;
            if (armR == null && t.name.StartsWith("Arm_R")) armR = t;
            if (foreArmR == null && t.name.StartsWith("Forearm_R")) foreArmR = t;
        }

        // The artist held the foregrip in the bind pose, so the wrist's rotation in the rifle's own frame
        // is the authored grip and is captured here, before anything moves the rig. The support IK below
        // puts the hand ON the grip point; this is what turns the wrist the way the artist had it, instead
        // of leaving whatever rotation the clip happened to leave and guessing an offset by eye.
        if (rifleBody != null && handBoneL != null)
        {
            handInRifle = Quaternion.Inverse(rifleBody.rotation) * handBoneL.rotation;
            handInRifleOk = true;
            Log("HANDS: authored left wrist captured, " + handInRifle.eulerAngles.ToString("F1") + " in rifle space");
        }
        else Log("HANDS: no authored left wrist to capture (rifle " + (rifleBody != null) + ", hand " + (handBoneL != null) + ")");

        anim = inst.GetComponentInChildren<Animator>();
        if (anim == null) anim = inst.AddComponent<Animator>();
        var ctrl = Resources.Load<RuntimeAnimatorController>(CtrlPath);
        if (ctrl != null) { anim.runtimeAnimatorController = ctrl; anim.applyRootMotion = false; anim.cullingMode = AnimatorCullingMode.AlwaysAnimate; }
        else Warn("HANDS: no animator controller at " + CtrlPath + ", the rig will stand still");
        // how long a one shot runs, so the rig can go back to idle on its own without transitions
        if (ctrl != null)
            foreach (var c in ctrl.animationClips)
            {
                if (c == null) continue;
                string n = c.name.ToLower();
                if (n.Contains("shot") || n.Contains("fire")) shootLen = Mathf.Max(0.1f, c.length);
                else if (n.Contains("reload")) reloadLen = Mathf.Max(0.1f, c.length);
            }

        // The rifle and its magazine are separate skinned meshes on the same model. They are found by the
        // mesh or the material that names the rifle, not by the material alone: a model that arrives with
        // an empty material array still has to be recognised, and a material-name-only test missed it.
        modelRenderers = inst.GetComponentsInChildren<Renderer>(true);
        var list = new System.Collections.Generic.List<Renderer>();
        foreach (var r0 in inst.GetComponentsInChildren<Renderer>(true))
        {
            if (r0 == null) continue;
            var smr = r0 as SkinnedMeshRenderer;   // updateWhenOffscreen lives on the skinned renderer, not on Renderer
            if (smr != null) smr.updateWhenOffscreen = true;
            if (IsRifleRenderer(r0)) list.Add(r0);
        }
        gunRenderers = list.ToArray();
        if (SimpleHold) WeldRifle();

        // What the model arrived with, logged before anything is replaced. This is the evidence for whether
        // the imported materials and their colour maps survive into the build, and it is read before the
        // decision, because a material that already has its shader and its colour map is the artist's and
        // is left exactly as it is.
        // true: hidden children included. A renderer that is inactive at this moment is not configured by
        // the active-only overload, and it keeps the material the import gave it, which is the one surface
        // that can then appear with no map at all when something switches it on later.
        foreach (var r0 in inst.GetComponentsInChildren<Renderer>(true))
        {
            if (r0 == null) continue;
            var mats = r0.sharedMaterials;
            Log("HANDS: imported " + r0.name + " mesh " + MeshNameOf(r0) + " materials " + (mats == null ? "-1" : mats.Length.ToString()));
            if (mats == null) continue;
            for (int k = 0; k < mats.Length; k++)
            {
                var m = mats[k];
                Log("HANDS: imported material " + k + " on " + r0.name + " " + (m == null ? "NULL" : m.name)
                    + " shader " + (m == null || m.shader == null ? "NULL" : m.shader.name)
                    + " map " + (m == null || m.mainTexture == null ? "NONE" : m.mainTexture.name)
                    + " metal " + (m == null || !m.HasProperty("_Metallic") ? "-" : m.GetFloat("_Metallic").ToString("F2")));
            }
        }

        // THE RIG TEST'S PATH, COPIED: NOTHING IS REBUILT. The rig test loads this model, keeps the
        // materials it shipped with, and draws it correctly on his phone with the same file. The game
        // replaced them with materials built from loose textures in Resources, and the replacement is what
        // drew white. So the imported materials are left exactly as they arrived, and the only things
        // written are the two renderer settings the rig test gets for free from a scene that has no
        // reflection probes and no skybox, and that this map does not: probe reflection and light probe
        // sampling are off, so the surface is lit by the viewmodel light and the ambient colour alone,
        // which is the rig test's lighting. The state of every renderer is logged after that, so the boot
        // section names the surface that is still wrong instead of leaving it to a screenshot.
        int keptSlots = 0;
        foreach (var r0 in inst.GetComponentsInChildren<Renderer>(true))
        {
            if (r0 == null) continue;
            r0.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            r0.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            var fin = r0.sharedMaterial;
            keptSlots += r0.sharedMaterials != null ? r0.sharedMaterials.Length : 0;
            // THE SURFACE THAT KEEPS DRAWING WHITE, DESCRIBED EXACTLY. A map bound with no size, or a 1x1
            // placeholder where the picture should be, is white with every material setting correct, and
            // neither the name of the map nor the name of the shader can tell those apart. So the map is
            // printed with its size and format, and the material with the property names it really has and
            // the keywords it is really running: a base map that is bound but whose sampling keyword is off
            // draws the base colour factor, which is white.
            string mapLine = "NONE";
            if (fin != null && fin.mainTexture != null)
            {
                var t2 = fin.mainTexture;
                mapLine = t2.name + " " + t2.width + "x" + t2.height + " " + t2.graphicsFormat;
            }
            string props = "-";
            if (fin != null)
            {
                try
                {
                    var pn = fin.GetPropertyNames(UnityEngine.MaterialPropertyType.Texture);
                    var pn2 = fin.GetPropertyNames(UnityEngine.MaterialPropertyType.Float);
                    var all2 = new System.Collections.Generic.List<string>();
                    if (pn != null) all2.AddRange(pn);
                    if (pn2 != null) all2.AddRange(pn2);
                    props = string.Join(",", all2.ToArray());
                    if (props.Length > 220) props = props.Substring(0, 220) + "...";
                }
                catch (System.Exception) { props = "unreadable"; }
                // THE BASE COLOUR, WHATEVER THIS SHADER CALLS IT. A glTF PBR material has no _Color, which is
                // why the tint path reported "no _Color, tint skipped": the factor it does have is named
                // _BaseColor or _BaseColorFactor, and it is the value multiplied into the map.
                string[] colourProps = { "_BaseColor", "_BaseColorFactor", "baseColorFactor", "_Color" };
                for (int cp = 0; cp < colourProps.Length; cp++)
                    if (fin.HasProperty(colourProps[cp]))
                    {
                        Color was = fin.GetColor(colourProps[cp]);
                        Log("HANDS: base colour on " + r0.name + " is " + colourProps[cp] + " = " + was.ToString("F2"));
                        break;
                    }
            }
            // WHICH SLOT THE MAP IS REALLY IN. mainTexture answers for whichever property the shader tags
            // as its main texture, and a texture sitting in a property the shader does not sample draws the
            // base colour factor instead - white, with the map "assigned" in every log line. So each of the
            // names a glTF base map goes by is printed with the texture it holds.
            string slots = "-";
            if (fin != null)
            {
                string[] mapNames = { "_BaseColorMap", "_BaseMap", "_MainTex", "_BaseColorTexture" };
                var sb2 = new System.Text.StringBuilder();
                for (int mi = 0; mi < mapNames.Length; mi++)
                {
                    if (!fin.HasProperty(mapNames[mi])) continue;
                    var tm = fin.GetTexture(mapNames[mi]);
                    if (sb2.Length > 0) sb2.Append(", ");
                    sb2.Append(mapNames[mi]).Append('=').Append(tm == null ? "null" : tm.name + " " + tm.width + "x" + tm.height);
                }
                if (sb2.Length > 0) slots = sb2.ToString();
            }
            string kw = "-";
            if (fin != null && fin.shaderKeywords != null && fin.shaderKeywords.Length > 0) kw = string.Join(",", fin.shaderKeywords);
            Log("HANDS: final " + r0.name + " shader " + (fin == null || fin.shader == null ? "NULL" : fin.shader.name)
                + " map " + mapLine
                + " metal " + (fin == null || !fin.HasProperty("_Metallic") ? "-" : fin.GetFloat("_Metallic").ToString("F2"))
                + " probes off slots[" + slots + "] keywords[" + kw + "] props[" + props + "]");
            if (IsRifleRenderer(r0)) { if (gunShown == null) gunShown = r0; }
            else if (armShown == null) { armShown = r0; armMat = fin; }
        }
        texInfo = "TEX untouched, " + keptSlots + " slots, probe off";
        Log("HANDS: imported materials left alone on " + keptSlots + " slots, probe reflection off");

        if (RigTestMode)
        {
            // THE RIG TEST'S OWN TWO STEPS, AND NOTHING ELSE. Its holder is placed so that the model's own
            // camera node sits exactly where our camera is, which is how its author framed it; then the
            // model's animator, with the controller it ships with, plays its clips on its own.
            if (headCam != null)
            {
                Quaternion d = camT.rotation * Quaternion.Inverse(headCam.rotation);
                transform.rotation = d * transform.rotation;
                transform.position += camT.position - headCam.position;
                Log("HANDS: RIGTEST aligned on " + headCam.name + ", the model's own camera node on the camera");
            }
            else
            {
                transform.localPosition = new Vector3(0f, -0.1f, 0.1f);
                Log("HANDS: RIGTEST has no camera node, using the rig test's own guessed offset");
            }
            var cc0 = camT.GetComponent<Camera>();
            baseFov = cc0 != null ? cc0.fieldOfView : 65f;
            rigBasePos = transform.localPosition;
            rigBaseRot = transform.localRotation;
            rigBaseReady = true;
            if (ctrl != null)
            {
                // WHAT THE MODEL'S OWN CONTROLLER CAN ACTUALLY PLAY. The one-shots are useless if the state
                // is not there, and an Animator.Play on a missing state is an error per shot rather than a
                // visible failure, so the inventory is logged once.
                var names = new System.Collections.Generic.List<string>();
                foreach (var c in ctrl.animationClips) if (c != null) names.Add(c.name);
                Log("HANDS: RIGTEST controller " + ctrl.name + " clips [" + string.Join(", ", names.ToArray()) + "]"
                    + " shoot state " + (anim.HasState(0, Animator.StringToHash("Shoot")) ? "yes" : "NO")
                    + " reload state " + (anim.HasState(0, Animator.StringToHash("Reload")) ? "yes" : "NO"));
                // THE STATE TO COME BACK TO. A one-shot that is played and never left keeps playing: the
                // reload state loops, so his reload happened again and again. The way back is a name that
                // exists in this controller, not a guessed "Idle".
                if (anim.HasState(0, Animator.StringToHash("Idle"))) idleState = "Idle";
                else if (names.Count > 0) idleState = names[0];
                Log("HANDS: RIGTEST returns to state " + (idleState ?? "NONE"));
            }
            {
                var gb = LongestGun();
                float len = 0f;
                if (gb != null)
                {
                    var smr0 = gb as SkinnedMeshRenderer;
                    var gm0 = smr0 != null ? smr0.sharedMesh : null;
                    if (gm0 == null) { var mf0 = gb.GetComponent<MeshFilter>(); if (mf0 != null) gm0 = mf0.sharedMesh; }
                    if (gm0 != null)
                    {
                        var sv0 = gb.transform.lossyScale;
                        var sz0 = Vector3.Scale(gm0.bounds.size, new Vector3(Mathf.Abs(sv0.x), Mathf.Abs(sv0.y), Mathf.Abs(sv0.z)));
                        len = Mathf.Max(sz0.x, Mathf.Max(sz0.y, sz0.z));
                    }
                }
                if (len > 0.05f)
                {
                    testNorm = 0.94f / len;
                    Log("HANDS: rig test model normalised, rifle " + len.ToString("F2") + " m -> 0.94 m, factor "
                        + testNorm.ToString("F4"));
                }
                else Log("HANDS: rig test model not normalised, no rifle mesh to measure");
            }
            ready = true;
            Log("HANDS: RIGTEST rig ready, the model and its own weapon as in the rig test build, clips "
                + (ctrl != null ? ctrl.animationClips.Length.ToString() : "0") + ", no retarget, no procedural pose, no sight solve");
            return;
        }

        // The model is authored at whatever unit its author used, and the rig has to end up the size of a
        // real rifle in front of a real camera. This gltf measures its rifle at 1.38 m in the mesh and its
        // arms at 0.66 m across, and its scene root carries a scale of 100: the estimate below is that
        // product, and it is only a starting point, because a skinned mesh is drawn through its bones and
        // not through its own node. CheckDrawnSize() measures what is really drawn a frame later and
        // corrects this to one metre whatever this estimate said. Both numbers go to the overlay.
        if (gunRenderers.Length > 0 && LongestGun() != null)
        {
            var gunBody = LongestGun();
            Mesh gm = null;
            var gsmr = gunBody as SkinnedMeshRenderer;
            if (gsmr != null) gm = gsmr.sharedMesh;
            else { var mf = gunBody.GetComponent<MeshFilter>(); if (mf != null) gm = mf.sharedMesh; }
            if (gm != null)
            {
                Vector3 bs = gm.bounds.size;
                float longest = Mathf.Max(bs.x, Mathf.Max(bs.y, bs.z));
                Vector3 ls = gunBody.transform.lossyScale;
                float unit = Mathf.Max(Mathf.Abs(ls.x), Mathf.Max(Mathf.Abs(ls.y), Mathf.Abs(ls.z)));
                float world = longest * unit;
                Log("HANDS: rifle mesh " + longest.ToString("F3") + " m in the mesh, hierarchy scale " + unit.ToString("F3")
                    + ", estimate " + world.ToString("F2") + " m drawn");
                if (world > 0.05f)
                {
                    modelScale = Mathf.Clamp(1.00f / world, 0.0002f, 8f);
                    Log("HANDS: model scale estimate " + modelScale.ToString("F4") + " (rifle 1.00 m before the viewmodel scale)");
                }
                else Log("HANDS: rifle mesh estimate " + world.ToString("F3") + " m, too small to scale from, waiting for the drawn size");
            }
        }
        WriteScale();          // the build-time estimate goes through the one writer too

        // the night level leaves the viewmodel in shadow, so the hands read as black gloves even with the
        // right material on them: a short range light on the camera puts light on the gun and the hands
        // and reaches no further than the wall the player is standing against
        var viewLight = new GameObject("ViewmodelLight").AddComponent<Light>();
        viewLightGo = viewLight.gameObject;
        viewLight.transform.SetParent(camT != null ? camT : transform, false);
        viewLight.transform.localPosition = new Vector3(0.25f, 0.20f, 0.35f);
        viewLight.type = LightType.Point;
        viewLight.range = 3f;
        // THE INTENSITY IS WHAT DECIDES WHETHER THE VIEWMODEL HAS ANY SHADING AT ALL. A point light's
        // falloff divides by the square of the distance, so at a quarter of a metre this one multiplies
        // itself by about sixteen: 2.6 put roughly forty times the light on the arms that the surface can
        // show, every pixel clipped to white with no gradient left. That is the white that survived three
        // builds with the right material, the right map and metallic zero. 0.12 lands near 1.0 on the arms
        // and still lifts them out of the night.
        viewLight.intensity = 0.12f;
        viewLight.color = new Color(1f, 0.96f, 0.90f);
        viewLight.shadows = LightShadows.None;
        lightInfo = "LIGHT " + viewLight.intensity.ToString("F2") + " range " + viewLight.range.ToString("F1")
                  + " at " + viewLight.transform.localPosition.ToString("F2");
        Log("HANDS: viewmodel light on the camera, intensity " + viewLight.intensity.ToString("F2")
            + ", range " + viewLight.range.ToString("F1") + " m, at " + viewLight.transform.localPosition.ToString("F2"));

        // The model is authored at whatever unit its author used, and the rig has to end up the size of a
        // real rifle in front of a real camera. Measure the rifle mesh and scale to a known length, then
        // put the model's own camera bone on the camera once, at bind pose. Doing this every frame moved
        // the rig by however far the animation had swung the head, which can throw it out of the frame.
        // The gltf is authored in metres: its rifle measures 1.38 m with the stock and its arms 0.66 m
        // across, so the rig keeps the 0.35 scale the capture picked (biasScale, applied at the end of
        // this method), which is the size that reads on a phone. Measuring the renderer bounds at runtime is not a safe
        // scale source either: a skinned mesh reports a tiny bind pose box, which made the first attempt
        // scale the whole rig up and put the camera inside the arm.
        Log("HANDS: rig scale " + biasScale.ToString("F2") + " (0.35 is the size the capture picked, 1 is life size), rifle renderers " + gunRenderers.Length);
        // The rifle group and the hands are siblings in this rig (PBody_058 and Hand_R_037 both hang off
        // Root_01), so the weapon stayed where it was while the hand moved, which is the rifle floating
        // beside the arm. Parent the rifle to the right hand once, keeping the world transform, so it is
        // held. The magazine is a sibling too, so it goes with it or the reload leaves it behind.
        var pbody = BoneNamed(inst.transform, "PBody");
        var magA = BoneNamed(inst.transform, "Pmag_0");
        var magB = BoneNamed(inst.transform, "Pmag2");
        if (handBoneR != null)
        {
            if (pbody != null) pbody.SetParent(handBoneR, true);
            if (magA != null) magA.SetParent(handBoneR, true);
            if (magB != null) magB.SetParent(handBoneR, true);
            Log("HANDS: rifle parented to " + handBoneR.name + " (body " + (pbody != null ? pbody.name : "NONE")
                + ", mag " + (magA != null ? magA.name : "NONE") + ")");
        }
        BindSights();
        // where the artist's left hand sits on this rifle at bind pose: the support solve's target
        if (rifleBody != null && handBoneL != null)
        {
            supportLocal = rifleBody.InverseTransformPoint(handBoneL.position);
            supportLocalOk = true;
            // A sanity check on that point. The left hand holds the handguard, so it sits close under the
            // bore; a point far off the barrel means the model was not standing in its bind pose when this
            // was measured, and a solve aimed there would pull the arm somewhere absurd. The handguard
            // point on the sight axis is used instead, and the log says which one was taken.
            Vector3 ab = frontLocal - rearLocal;
            if (ab.sqrMagnitude > 1e-6f)
            {
                float t = Mathf.Clamp(Vector3.Dot(supportLocal - rearLocal, ab) / ab.sqrMagnitude, 0.35f, 0.75f);
                Vector3 onAxis = rearLocal + ab * t;
                float offAxis = (supportLocal - onAxis).magnitude;
                if (offAxis > 0.25f)
                {
                    supportLocal = onAxis;
                    Log("HANDS: authored left grip off the barrel by " + offAxis.ToString("F2")
                        + " m, using the handguard point instead");
                }
            }
            Log("HANDS: support grip " + supportLocal.ToString("F3") + " in rifle space");
        }
        Apply(want, true);
        var rp = Poses[(int)Grip.Rifle];
        poseAnim = new HandsAnim(poseGo.transform, rp.pos, rp.eul, rp.aimPos);
        // The clips animate the torso above the arms (Hips, Spine, Spine1, Spine2, Neck, shoulders) and the
        // arms hang off the neck, so driving the arm bones alone would drop half the motion. This rig has no
        // torso, so a six node chain is put above each arm with identity transforms: the arm keeps the world
        // pose it was authored in, and the clip's torso rotation swings it the way a held rifle breathes.
        torsoL = Chain(armL, "L");
        torsoR = Chain(armR, "R");
        // the arms themselves: the Mixamo rifle clips retargeted onto this rig's arm bones
        retarget = new HandsRetarget(inst.transform, new Transform[] { upArmL, foreArmL, handBoneL, upArmR, foreArmR, handBoneR }, torsoL, torsoR);
        Log(retarget.ok ? "HANDS: arm retarget on" : "HANDS: arm retarget OFF, " + retarget.why);
        // the count that came back, written whether the retarget turned on or not: an OFF line on its own
        // says the arms are not animating but not whether the clips or the bones were the reason
        Log(retarget.ClipsLine);
        // frame zero is already on screen: the align block would otherwise leave the rig at the camera
        // origin until it has run, which is inside the near clip and invisible
        transform.localPosition = HipSight;
        ready = true;
        Log("HANDS: rig up, renderers " + inst.GetComponentsInChildren<Renderer>().Length
            + ", rifle renderers " + gunRenderers.Length
            + ", camera bone " + (headCam != null ? headCam.name : "NONE")
            + ", muzzle " + (muzzleT != null ? muzzleT.name : "NONE")
            + ", controller " + (ctrl != null ? ctrl.name : "NONE")
            + ", clips " + (ctrl != null ? ctrl.animationClips.Length : 0));
    }

    // The rifle's own axes and sights, read off the model at bind pose. Everything is measured from the
    // model's bones, so nothing here depends on how the importer flipped the axes: the forward direction
    // is the line from the right hand (pistol grip) to the left hand (handguard), and up is the model's up.
    // The sight positions are the numbers in the glTF mesh (rear sight top and front post top are both
    // 0.202 m above the floor line, 0.33 m and 0.83 m along the rifle), taken relative to the Rif bone at
    // (-0.043, 0.121, 0.309) m, and scaled by how long the hand-to-hand span really is in this import.
    void BindSights()
    {
        if (rifleBody == null || handBoneL == null || handBoneR == null || root == null)
        {
            Log("HANDS: sights NOT bound, bones rifle=" + (rifleBody != null) + " handL=" + (handBoneL != null) + " handR=" + (handBoneR != null));
            return;
        }
        Vector3 up0 = root.up;
        Vector3 raw = handBoneL.position - handBoneR.position;
        float span = raw.magnitude;
        if (span < 1e-5f) { Log("HANDS: sights NOT bound, hands on the same point"); return; }
        float u = span / 0.4802f;   // the authored hand-to-hand span is 0.4802 m
        // THE MUZZLE BONE POINTS AT THE SHOOTER. The model's "Rif_end_079" sits 5.8 cm BEHIND the receiver
        // bone, so the line from the receiver to it is the line to the stock: aiming that at the camera
        // turned the whole rifle round, put the front sight 21 cm behind the lens and left the phone with no
        // hands and no weapon in frame. The bore is read off the rifle mesh instead: its longest side is the
        // barrel, and the muzzle is the end farther from the grip hand (that end is 4 cm across, the other
        // is a 12 cm stock). Nothing here assumes which way the importer turned the model.
        Vector3 meshEnd;
        Vector3 fwd0 = BoreFromMesh(out meshEnd);
        if (fwd0.sqrMagnitude < 1e-8f)
        {
            Vector3 bar = muzzleT != null ? muzzleT.position - rifleBody.position : Vector3.zero;
            fwd0 = bar.sqrMagnitude > 1e-6f ? bar.normalized : (raw - Vector3.Dot(raw, up0) * up0);
            Log("HANDS: no rifle mesh to measure, the bore falls back to "
                + (bar.sqrMagnitude > 1e-6f ? "the muzzle bone" : "the hand line"));
        }
        if (fwd0.sqrMagnitude < 1e-8f) { Log("HANDS: sights NOT bound, no barrel line"); return; }
        fwd0.Normalize();
        Vector3 barBone = muzzleT != null ? muzzleT.position - rifleBody.position : Vector3.zero;
        Log("HANDS: bore measured from the rifle mesh, the muzzle bone is "
            + (barBone.sqrMagnitude > 1e-6f ? Vector3.Angle(barBone, fwd0).ToString("F1") + " deg off it" : "missing")
            + ", the hand line is " + Vector3.Angle(raw, fwd0).ToString("F1") + " deg off it");
        // the flash and the tracer leave from the muzzle end of the mesh, not from the bone that is not one
        if (meshEnd.sqrMagnitude > 1e-8f)
        {
            var mp = new GameObject("MuzzlePoint");
            mp.transform.SetParent(rifleBody, false);
            mp.transform.position = meshEnd;
            muzzleT = mp.transform;
        }
        Vector3 right0 = Vector3.Cross(up0, fwd0);   // the player's right; the glTF +x axis is his left
        Vector3 p0 = rifleBody.position;
        Vector3 rearW = p0 + (fwd0 * (0.330f - 0.30916f) + up0 * (0.2019f - 0.12086f) - right0 * 0.04307f) * u;
        Vector3 frontW = p0 + (fwd0 * (0.830f - 0.30916f) + up0 * (0.2031f - 0.12086f) - right0 * 0.04307f) * u;
        rifLocalFwd = rifleBody.InverseTransformDirection(fwd0);
        rifLocalUp = rifleBody.InverseTransformDirection(up0);
        rearLocal = rifleBody.InverseTransformPoint(rearW);
        frontLocal = rifleBody.InverseTransformPoint(frontW);
        sightsBound = true;
        Log("HANDS: sights bound, unit " + u.ToString("F3") + " (1 = metres), forward " + fwd0.ToString("F2")
            + ", rear " + rearW.ToString("F3") + ", front " + frontW.ToString("F3") + ", rifle bone " + p0.ToString("F3")
            + ", muzzle " + (muzzleT != null ? muzzleT.position.ToString("F3") : "NONE"));
    }

    // The bore, measured from the rifle mesh in the model's own frame: the longest side of the mesh is the
    // barrel and the muzzle is the end farther from the hand on the pistol grip. Returns zero when there is
    // no rifle mesh in the rig, so the caller can fall back to the bones.
    Vector3 BoreFromMesh(out Vector3 muzzleEnd)
    {
        muzzleEnd = Vector3.zero;
        SkinnedMeshRenderer best = null; float bestVol = 0f;
        if (gunRenderers != null)
            foreach (var r0 in gunRenderers)
            {
                var smr = r0 as SkinnedMeshRenderer;
                if (smr == null || smr.sharedMesh == null) continue;
                Vector3 bs = smr.sharedMesh.bounds.size;
                float vol = bs.x * bs.y * bs.z;   // the body, not the magazine
                if (vol > bestVol) { bestVol = vol; best = smr; }
            }
        if (best == null || handBoneR == null) return Vector3.zero;
        Bounds lb = best.sharedMesh.bounds;
        Vector3 sz = lb.size;
        int ax = sz.x >= sz.y && sz.x >= sz.z ? 0 : (sz.y >= sz.z ? 1 : 2);
        Vector3 axis = Vector3.zero; axis[ax] = 1f;
        Vector3 endA = best.transform.TransformPoint(lb.center + axis * sz[ax] * 0.5f);
        Vector3 endB = best.transform.TransformPoint(lb.center - axis * sz[ax] * 0.5f);
        bool aIsMuzzle = Vector3.Distance(endA, handBoneR.position) > Vector3.Distance(endB, handBoneR.position);
        muzzleEnd = aIsMuzzle ? endA : endB;
        Vector3 dirW = best.transform.TransformDirection(axis);
        if (!aIsMuzzle) dirW = -dirW;
        return root != null ? root.InverseTransformDirection(dirW) : dirW.normalized;
    }

    // The chosen character's colour on the arms. The body under the camera already wears it properly,
    // and hands in a sleeve of another colour read as two people in one frame. It is a blend rather
    // than an exact match because the sleeve and the skin share one texture: an exact match needs a
    // per-character arm texture, which is art, not code.
    public void SetUniform(Color c)
    {
        if (armMat == null) { Warn("HANDS: no arm material to tint"); return; }
        // the arm material is now the artist's imported one, and a gltf shader does not carry _Color:
        // writing .color on it logs an error every time the character is chosen and changes nothing
        if (!armMat.HasProperty("_Color"))
        {
            // the glTF shader names its base colour differently, and skipping the tint was reported as if the
            // material had no colour at all. It is written through whichever name this shader uses.
            string[] cp2 = { "_BaseColor", "_BaseColorFactor", "baseColorFactor" };
            for (int i = 0; i < cp2.Length; i++)
                if (armMat.HasProperty(cp2[i]))
                {
                    armMat.SetColor(cp2[i], Color.Lerp(Color.white, new Color(c.r, c.g, c.b, 1f), 0.35f));
                    Log("HANDS: arms tinted toward the character colour " + ColorUtility.ToHtmlStringRGB(c) + " through " + cp2[i]);
                    return;
                }
            Log("HANDS: imported arm material has no colour property at all, tint skipped");
            return;
        }
        armMat.color = Color.Lerp(Color.white, new Color(c.r, c.g, c.b, 1f), 0.35f);
        Log("HANDS: arms tinted toward the character colour " + ColorUtility.ToHtmlStringRGB(c));
    }

    public void SetGrip(Grip g)
    {
        if (g == want) return;
        want = g;
        Apply(g, false);
    }

    // HAND THE RIG A WEAPON TO HOLD. gripLocal and foreLocal are the weapon's own grip and fore-end points,
    // in the weapon's space - the same numbers the game already uses to place the hands on it. The weapon's
    // +Z is its bore (Models.FitGun puts the model's barrel there), so the aim of the weapon is the aim of
    // the arms and nothing has to be told which way the gun points.
    public bool HoldWeapon(Transform weaponRoot, Vector3 gripLocal, Vector3 foreLocal)
    {
        if (!ready || weaponRoot == null || rifleBody == null || handBoneR == null)
        {
            Warn("HANDS: cannot hold " + (weaponRoot != null ? weaponRoot.name : "null") + " - rig " + ready
                + ", rifle bone " + (rifleBody != null) + ", right hand " + (handBoneR != null));
            return false;
        }
        // called every frame by the game, so the steady state is a no-op: only the grip point can move
        // under it, and that is the one thing worth refreshing
        if (heldRoot == weaponRoot) { heldGrip = gripLocal; heldFore = foreLocal; return true; }
        // A FORE-END BEHIND THE GRIP IS NOT A FORE-END. The RPG-7's pack socket sits behind its own grip
        // along the weapon's forward axis, so a support hand solved onto it is pulled back past the
        // trigger and hangs under the tube; the game's own left-hand point inherits the same number. When
        // the socket is not forward of the grip it is ignored and the fore-end is taken along the barrel.
        if (Vector3.Dot(foreLocal - gripLocal, Vector3.forward) <= 0.02f)
        {
            Log("HANDS: fore-end socket " + foreLocal.ToString("F3") + " is not ahead of the grip "
                + gripLocal.ToString("F3") + ", using a point along the barrel");
            foreLocal = gripLocal + new Vector3(0f, 0.035f, 0.30f);
        }
        heldRoot = weaponRoot;
        heldGrip = gripLocal;
        heldFore = foreLocal;
        // the AK this model carries is not the weapon in hand, and two weapons in one frame is the defect
        // this whole change exists to end
        SetModelRifle(false);
        // the arms keep the viewmodel's scale; the weapon carries the same one (FpsGame sets it), so the
        // hand and the grip are drawn at one size
        transform.localScale = Vector3.one * biasScale;
        if (upArmL != null && foreArmL != null && handBoneL != null) support = true;
        AlignToWeapon(true);
        Log("HANDS: holding " + weaponRoot.name + " at grip " + gripLocal.ToString("F3") + ", palm on the grip "
            + (Vector3.Distance(handBoneR.position, weaponRoot.TransformPoint(gripLocal)) * 100f).ToString("F1") + " cm");
        return true;
    }

    // back to the model's own rifle, for a weapon that has no model of its own (the code-built fallbacks)
    public void ReleaseWeapon()
    {
        if (heldRoot == null) return;
        heldRoot = null;
        SetModelRifle(true);
        transform.localScale = Vector3.one * biasScale;
        Log("HANDS: weapon released, the model's own rifle is drawn again");
    }

    // ONE SOLVE, EVERY FRAME. The rotation happens about the palm and only then is the palm slid onto the
    // grip socket: the other order drags the hand off the grip by the whole rotation error, which on a
    // reload clip is several centimetres, and that reads as the hand letting go of the gun.
    void AlignToWeapon(bool instant)
    {
        if (heldRoot == null || rifleBody == null || handBoneR == null) return;
        // the model's own barrel, measured from its mesh when the sights were bound; the bone pair is the
        // fallback, and it is a shorter baseline so it is only used when the mesh measure is not there
        Vector3 modelFwd = sightsBound ? rifleBody.TransformDirection(rifLocalFwd)
                                       : (muzzleT != null ? muzzleT.position - rifleBody.position : rifleBody.forward);
        Vector3 modelUp = sightsBound ? rifleBody.TransformDirection(rifLocalUp) : rifleBody.up;
        if (modelFwd.sqrMagnitude < 1e-8f || modelUp.sqrMagnitude < 1e-8f) return;
        Quaternion want = Quaternion.LookRotation(heldRoot.forward, heldRoot.up)
                        * Quaternion.Inverse(Quaternion.LookRotation(modelFwd.normalized, modelUp.normalized));
        float k = instant ? 1f : Mathf.Clamp01(1f - Mathf.Exp(-AlignRate * Mathf.Max(Time.deltaTime, 0.016f)));
        Quaternion r = Quaternion.Slerp(Quaternion.identity, want, k);
        Vector3 pivot = handBoneR.position;
        transform.rotation = r * transform.rotation;
        transform.position = pivot + r * (transform.position - pivot);
        // then the palm goes onto the grip, measured again after the rotation
        transform.position += heldRoot.TransformPoint(heldGrip) - handBoneR.position;
        // THE NUMBERS, IN THE LOG. Two lines a second for the first eight seconds and then the worst case
        // for the rest of the run, so a capture answers "is the hand on the grip" with a distance in
        // centimetres and an angle in degrees instead of an opinion about a picture.
        float cm = Vector3.Distance(handBoneR.position, heldRoot.TransformPoint(heldGrip)) * 100f;
        // the two BORES, not the two bones: a bone's own axes are whatever the artist's exporter left, so
        // the angle between the bones says nothing. The angle between the barrel directions is the number
        // that decides whether the weapon points where the arms point.
        float deg = Vector3.Angle(rifleBody.TransformDirection(rifLocalFwd), heldRoot.forward);
        if (cm > alignWorstCm) alignWorstCm = cm;
        if (deg > alignWorstDeg) alignWorstDeg = deg;
        alignLogT -= Time.deltaTime;
        if (instant || alignLogT <= 0f)
        {
            alignLogT = 0.5f;
            Log("HANDS: hold " + heldRoot.name + " palm-to-grip " + cm.ToString("F2") + " cm, bore off "
                + deg.ToString("F1") + " deg (worst " + alignWorstCm.ToString("F1") + " cm / "
                + alignWorstDeg.ToString("F1") + " deg)");
        }
    }

    // the nominal pose SetAim hands to Place on the frames Place owns the transform, and the depth probe's
    // own state: three lines, once each, so the next build answers the depth question with a number
    Vector3 poseNominal, poseNominalEul;
    bool poseNominalValid;
    float depthLogT;
    bool hipLogged, adsLogged, reloadLogged;

    // ONE WRITER FOR THE MODEL'S SCALE. Two numbers decide how big the model is drawn: the grip pose's own
    // factor, and the normalisation measured from the drawn size. Each of them used to write
    // scaleRoot.localScale itself, and two writers on one transform is the defect class that produced the
    // frame-rate jitter in Place(). The drawn size is now the product of the two numbers this class owns and
    // this is the only statement that reaches the transform: Apply() changes the pose, the build-time
    // estimate and CheckDrawnSize() change the normalisation, and every one of them calls here.
    void WriteScale()
    {
        if (scaleRoot == null) return;
        scaleRoot.localScale = Vector3.one * (Poses[(int)shown].scale * modelScale);
    }

    void Apply(Grip g, bool instant)
    {
        var p = Poses[(int)g];
        fromPos = transform.localPosition; fromEul = transform.localEulerAngles;
        toPos = p.pos; toEul = p.eul;
        blendT = instant ? 1f : 0f;
        shown = g;
        WriteScale();          // the grip's own factor, through the one writer
        // the model's rifle is drawn for the rifle grip only: the game's rifle mesh steps aside for it,
        // and for the other weapons there is exactly one weapon in the frame
        SetRifleVis();
        Log("HANDS: grip " + g + (modelRifle ? " (model rifle drawn)" : " (model rifle hidden)"));
    }

    // aim 0..1 slides the rig toward the eye, so ADS never snaps
    // The pose from the clips: aim is how much of the aim clip, walk how much of the walk clip, and
    // phase is the step the player is on, so the rifle moves with his feet and not with a clock.
    // The blend the arm retarget runs with, taken in Update and applied in LateUpdate: an Animator writes
    // its bones between the two, so posing the arms in Update would be overwritten whenever this rig has a
    // controller on it.
    float rIdle = 1f, rWalk, rRun, rReload = -1f;

    public void DrivePose(float dt, float walk01, float phase01, float reload01, float run01)
    {
        // the motion layer reads these whether or not the old pose stack runs
        mtWalk = walk01; mtPhase = phase01; mtReload = reload01; mtRun = run01;
        if (want != Grip.Rifle) { rIdle = 1f; rWalk = 0f; rRun = 0f; rReload = -1f; return; }
        if (poseAnim != null && poseAnim.ok) poseAnim.Pose(dt, aim, walk01, phase01);
        // idle, walk and run cross faded by how fast we are moving, and a reload overrides all three
        float w = Mathf.Clamp01(walk01), r = Mathf.Clamp01(run01);
        rIdle = 1f - w; rWalk = w * (1f - r); rRun = w * r; rReload = reload01;
    }

    // six empty nodes above the arm, in the order the clips animate them. Identity local transforms, so at
    // rest nothing moves and the arm's world pose is exactly what the model was authored with.
    static Transform[] Chain(Transform arm, string side)
    {
        // THE COUNT COMES FROM THE RETARGET, NOT FROM A COPY OF IT. This built six nodes and the retarget
        // asks for seven, so the length test failed and the whole arm animation was off with "the torso
        // chain is missing". One number, one owner: HandsRetarget.TorsoCount.
        var names = new string[] { "Hips", "Spine", "Spine1", "Spine2", "Neck", "Shoulder", "ShoulderEnd" };
        if (arm == null) return null;
        int n = HandsRetarget.TorsoCount;
        var made = new Transform[n];
        Transform cur = arm.parent;
        for (int i = 0; i < n; i++)
        {
            var g = new GameObject("Torso" + names[Mathf.Min(i, names.Length - 1)] + "_" + side);
            g.transform.SetParent(cur, false);
            made[i] = g.transform;
            cur = g.transform;
        }
        arm.SetParent(cur, true);   // keep the arm exactly where it was
        Log("HANDS: torso chain " + n + " nodes above " + arm.name + " (" + side + "), the retarget asks for " + HandsRetarget.TorsoCount);
        return made;
    }

    public void Fire()
    {
        // every shot kicks the rig back along its own axis and the spring brings it home
        recoilV += 1.35f;
        if (retarget != null && retarget.ok) retarget.Fire();
        procKick = Mathf.Min(1f, procKick + 0.9f);
    }

    // the gltf node names all carry an index suffix (PBody_058), so match on the stem
    static Transform BoneNamed(Transform t, string stem)
    {
        if (t.name.StartsWith(stem)) return t;
        for (int i = 0; i < t.childCount; i++)
        {
            var r = BoneNamed(t.GetChild(i), stem);
            if (r != null) return r;
        }
        return null;
    }

    // The weapon and the arms hang off the camera, so the world's field of view magnifies them too: a
    // 65 degree view narrowing to 46 doubled the rifle on screen, and a scoped 28 degree view put it
    // across the whole frame. A viewmodel is drawn with its own fixed field of view in every shooter
    // that gets this right; here that is a scale, tan(fov/2)/tan(base/2), applied to the rig, so the
    // weapon keeps its size on screen while the view zooms. The distance stays what Place() set.
    public void SetAim(float a, float viewK)
    {
        if (!ready) return;
        // IN THE RIG TEST MODE THE SCALE BELONGS TO FovCompensate AND TO NOBODY ELSE. This method wrote
        // biasScale * vmScale * distK every frame while FovCompensate wrote its own value in LateUpdate,
        // so the two traded the transform and the surviving number did not track the field of view: at hip
        // the camera read 66.8 deg and at the sights 53.5, a 1.25x zoom, and the rig's scale moved by 2%
        // instead of the 24% the compensation asks for. That is the weapon growing when he aims.
        // the simple hold reads aim from this field and owns the transform itself
        if (SimpleHold) { aim = Mathf.Clamp01(a); return; }
        if (RigTestMode) return;
        aim = Mathf.Clamp01(a);
        mtAim = aim;
        // WHILE HOLDING A WEAPON THIS METHOD WRITES NOTHING ELSE. The weapon is what moves the viewmodel
        // now - its sway, its kick and its aim are the game's, already tuned - so the rig's own pose table
        // and view scale would be a second writer on the same transform, and its scale would size the arms
        // against the weapon instead of with it.
        if (heldRoot != null) return;
        poseNominalValid = false;      // only the rifle branch below may hand Place a nominal pose this frame
        vmScale = Mathf.Clamp(viewK, 0.2f, 1.3f);
        // THE DISTANCE COUNTS TOO. The view factor keeps the size right only while the rifle stays the same
        // distance from the eye, and Place() puts the rear sight 0.40 m out at the hip and 0.24 m out when
        // aiming: 1.67x of magnification that the field of view factor does not touch. That is the weapon
        // getting bigger down the sights. Scaling by the same ratio cancels it, so aiming moves the rifle to
        // the sight line and changes its size by nothing at all.
        float distK = Mathf.Lerp(HipSight.z, AdsSight.z, aim) / HipSight.z;
        transform.localScale = Vector3.one * (biasScale * vmScale * distK);
        if (Mathf.Abs(vmScale - vmLogged) > 0.03f)
        {
            vmLogged = vmScale;
            Log("HANDS: viewmodel scale " + (biasScale * vmScale * distK).ToString("F3") + " (rig " + biasScale.ToString("F2")
                + " x fov " + vmScale.ToString("F2") + ") at aim " + aim.ToString("F2"));
        }
        // NO SIGHT GEOMETRY MEANS NOBODY ELSE PLACES THE RIG. The align block in LateUpdate is gated on
        // sightsBound, and the clip path below returns early, so a rig whose sights failed to bind stayed
        // at the camera origin: inside the head, behind the near clip, with the player seeing no hands and
        // no weapon for the whole match. This places it on the same camera-space numbers the align block
        // would have driven it to, so a failed bind is a wrong-looking hold instead of an empty frame.
        if (!sightsBound)
        {
            var pf = Poses[(int)want];
            Vector3 fp = Vector3.Lerp(pf.pos, pf.aimPos, aim) + bias;
            Vector3 fe = Vector3.Lerp(pf.eul, Vector3.zero, aim) + biasEul;
            if (blendT < 1f)
            {
                blendT = Mathf.Clamp01(blendT + Time.deltaTime / Blend);
                fp = Vector3.Lerp(fromPos, fp, blendT);
                fe = Vector3.Lerp(fromEul, fe, blendT);
            }
            transform.localPosition = fp;
            transform.localEulerAngles = fe;
            if (root != null) root.localEulerAngles = fe;
            return;
        }
        // ONE OWNER FOR THE POSE, AND IT IS NOT CONDITIONAL ON THE CLIP. Place() writes this transform's
        // position and rotation in LateUpdate whenever the sights are bound and the rifle grip is in hand, and
        // on those frames this method writes the scale above and nothing else. Before, the pose write here was
        // skipped only when the clip path was up, so a rig with bound sights and no clip had two writers on one
        // transform in the same frame - the same defect class as the scale and the Place() jitter. The nominal
        // pose is still the starting point when there is no clip, so it is handed over as a value and Place
        // applies it before it corrects: same numbers, one writer.
        if (want == Grip.Rifle)
        {
            if (poseAnim != null && poseAnim.ok) return;      // the clip places the rifle, Place corrects it
            var pr = Poses[(int)want];
            Vector3 np = pr.pos + bias;
            Vector3 ne = Vector3.Lerp(pr.eul, Vector3.zero, aim) + biasEul;
            if (blendT < 1f)
            {
                blendT = Mathf.Clamp01(blendT + Time.deltaTime / Blend);
                np = Vector3.Lerp(fromPos, np, blendT);
                ne = Vector3.Lerp(fromEul, ne, blendT);
            }
            poseNominal = np; poseNominalEul = ne; poseNominalValid = true;
            return;
        }
        var p = Poses[(int)want];
        Vector3 target = Vector3.Lerp(p.pos, p.aimPos, aim);
        Vector3 eul = Vector3.Lerp(p.eul, Vector3.zero, aim);
        if (blendT < 1f)
        {
            blendT = Mathf.Clamp01(blendT + Time.deltaTime / Blend);
            target = Vector3.Lerp(fromPos, target, blendT);
            eul = Vector3.Lerp(fromEul, eul, blendT);
        }
        // the pose goes on the HandsRig object, not on the model root: the arms clip animates the model
        // root every frame, so a rotation written there is overwritten before it is ever seen
        transform.localPosition = target + bias;
        transform.localEulerAngles = eul + biasEul;
        root.localEulerAngles = eul;
    }

    // The model was built for a first person camera that sits on its own Head_Cam bone, so every frame
    // the rig is shifted by however far that bone has drifted from the camera. The animation moves the
    // arms; this keeps the eye where the artist put it.
    // PLACEMENT IS A CORRECTION, NOT A RUNNING TOTAL. This used to measure the turn that puts the barrel on
    // the camera axis once, keep it, and then add it again on every frame, and do the same with the shift
    // that puts the rear sight on the eye line: the rig rotated by the same angle and slid 13 cm further
    // away on every frame, so it left the frame in about three frames. A capture renders the single frame
    // the correction lands on and looks right; the phone renders the frames after it and shows an empty
    // screen. Each step below is measured from where the rig is NOW and applied toward a target, so once it
    // lands the next frame's correction is zero and the pose is a fixed point.
    // HOW HARD THE PLACEMENT IS ALLOWED TO PULL. Every step below is measured against the pose the clips
    // put the rifle in THIS frame, and the clips move it every frame - that motion is the walk. Applied at
    // full strength the corrections cancelled the clip's motion exactly and handed the residual back as a
    // frame-rate vibration, which is the rifle buzzing in his hands. Damped, the rig walks toward the
    // correction instead of snapping to it, so the clip's own bob survives and only real drift is fixed.
    const float PlaceRate = 12f;        // 1/s: 63% of the correction in 83 ms, 95% in 250 ms
    const float PlaceDeadDeg = 0.25f;   // below this the correction is the clip's own motion, not drift
    const float PlaceDeadM = 0.002f;    // 2 mm of sight error is smaller than a pixel at the eye

    void Place()
    {
        if (rifleBody == null || camT == null) return;
        // THE NOMINAL POSE, WHEN THERE IS NO CLIP TO PLACE THE RIFLE. SetAim used to write it here itself; now it
        // hands it over as a value and this method is the only writer of this transform's position and rotation
        // on the frames it runs. One owner, and the starting point is the same as it was.
        if (poseNominalValid) { transform.localPosition = poseNominal; transform.localEulerAngles = poseNominalEul; poseNominalValid = false; }
        float pk = 1f - Mathf.Exp(-PlaceRate * Time.deltaTime);
        // 1. the bore on the camera axis: the clips turn the rifle every frame, so this is measured every frame
        Vector3 bore = rifleBody.TransformDirection(rifLocalFwd);
        float off = Vector3.Angle(bore, camT.forward);
        if (off > PlaceDeadDeg)
        {
            Vector3 pivot = rifleBody.position;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.FromToRotation(bore, camT.forward) * transform.rotation, pk);
            transform.position += pivot - rifleBody.position;   // turn about the receiver, not about the rig origin
        }
        // 2. no roll: the rifle's top square to the camera, turned about the bore so step 1 stays true
        Vector3 upCam = camT.InverseTransformDirection(rifleBody.TransformDirection(rifLocalUp));
        float roll = Mathf.Atan2(upCam.x, upCam.y) * Mathf.Rad2Deg;
        if (Mathf.Abs(roll) > PlaceDeadDeg)
        {
            Vector3 pivot = rifleBody.position;
            // DAMPED, AND THAT IS THE MEASURED ANSWER. Applying it in full was tried: the log then read
            // -159.9, 35.0, -79.4 and 151.8 degrees on consecutive frames, because the correction turns the
            // rig by the angle measured in the frame before and the rifle follows the hand it hangs from, so
            // a full correction overshoots past the target and back. A slerp walks toward the target instead.
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.AngleAxis(-roll, camT.forward) * transform.rotation, pk);
            transform.position += pivot - rifleBody.position;
            // AND THE RESIDUAL IS MEASURED. A correction that cannot hold means the up axis is wrong, which is
            // a different fix from a correction that is merely slow; this line tells them apart.
            Vector3 upAfter = camT.InverseTransformDirection(rifleBody.TransformDirection(rifLocalUp));
            float after = Mathf.Atan2(upAfter.x, upAfter.y) * Mathf.Rad2Deg;
            if (Mathf.Abs(after) > 2f && rollLogged < 4)
            {
                rollLogged++;
                Log("HANDS: roll after the full correction is still " + after.ToString("F1") + " deg (was " + roll.ToString("F1") + "), the rifle up axis may be the wrong one");
            }
        }
        // 3. the rear sight on the eye line for this aim: hip low and right, ADS on the centre line
        Vector3 target = Vector3.Lerp(capFrameOn ? capHip : HipSight, AdsSight, aim);
        Vector3 now = camT.InverseTransformPoint(rifleBody.TransformPoint(rearLocal));
        Vector3 err = camT.TransformVector(target - now);
        // THE ALONG-VIEW PART IS BOUNDED. A clip that swings the rifle - the reload pulling the magazine in,
        // the sprint carry - moves the sight point several centimetres, and chasing that dragged the whole
        // rig toward the eye, which reads as the weapon growing while he reloads. Up to 2.5 cm a frame it is
        // drift and it is corrected; past that it is the animation, and the rifle stays where it is.
        Vector3 errCam = camT.InverseTransformVector(err);
        errCam.z = Mathf.Clamp(errCam.z, -0.025f, 0.025f);
        err = camT.TransformVector(errCam);
        if (err.magnitude > PlaceDeadM) transform.position += err * pk;

        // 4. never inside the man holding it: if the receiver lands closer to the eye than a rifle can sit
        // and still be in front of the player's own body, it is pushed out along the camera axis. The step
        // is measured from where the rig is now, so once it lands the next frame adds nothing.
        recZ = camT.InverseTransformPoint(rifleBody.position).z;
        if (recZ < 0.18f) { transform.position += camT.forward * (0.18f - recZ) * pk; recZ = camT.InverseTransformPoint(rifleBody.position).z; }
        // THE ONE NUMBER THE SCALE ASSUMES. distK in SetAim is computed from the nominal sight depths (0.40 m
        // hip, 0.24 m ADS) and this method drives the sight to that same nominal, so whatever is left over is
        // the clip's own motion that the damped correction has not caught up with yet. Three lines - hip, ADS
        // and mid-reload - print that leftover in millimetres and as a percentage of the depth, so the next
        // build answers "millimetres or centimetres" with a measurement instead of an estimate.
        depthLogT -= Time.deltaTime;
        if (depthLogT <= 0f && ((aim < 0.05f && !hipLogged) || (aim > 0.95f && !adsLogged) || (rReload > 0.3f && rReload < 0.7f && !reloadLogged)))
        {
            depthLogT = 1f;
            string tag = aim > 0.95f ? "ADS" : ((rReload > 0.3f && rReload < 0.7f) ? "mid-reload" : "hip");
            if (tag == "ADS") adsLogged = true; else if (tag == "mid-reload") reloadLogged = true; else hipLogged = true;
            float gapMm = (now.z - target.z) * 1000f;
            Log("HANDS: sight depth " + tag + " actual " + now.z.ToString("F3") + " m, nominal " + target.z.ToString("F3")
                + " m, gap " + gapMm.ToString("F1") + " mm = " + (Mathf.Abs(gapMm) / Mathf.Max(1f, target.z * 1000f) * 100f).ToString("F1") + "% of the size factor");
        }
        // five lines over the first ten seconds: the same rear sight position every time is what a rig that
        // stays put looks like in the log, and a rig that is still sliding shows it moving
        placeLogT -= Time.deltaTime;
        if (placeLogT <= 0f && placeLogs < 5)
        {
            placeLogT = 2f; placeLogs++;
            Vector3 fnow = camT.InverseTransformPoint(rifleBody.TransformPoint(frontLocal));
            Log("HANDS: rig placed, barrel " + off.ToString("F2") + " deg off the camera axis, roll "
                + roll.ToString("F1") + " deg, rear sight at " + now.ToString("F3") + " (target " + target.ToString("F3")
                + "), front sight at " + fnow.ToString("F3") + ", receiver "
                + camT.InverseTransformPoint(rifleBody.position).z.ToString("F2") + " m from the eye");
        }
    }

    // The always-available pose. Small on purpose: it must read as a weapon that is held by a person,
    // not as a camera on a spring, and it is added on top of whatever the clips are doing, so a build
    // where the retarget does bind still gets the bob and the kick.
    float procT, procKick;
    void ProceduralPose()
    {
        if (procNode == null) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) dt = 0.016f;
        procT += dt;
        float speed = Mathf.Clamp01(Mathf.Max(rWalk, rRun));
        float stride = procT * Mathf.Lerp(1.5f, 8.0f, speed) * Mathf.PI * 2f;
        // at rest only the breath; moving, a stride bob twice per cycle and a roll once per stride
        float bobY = Mathf.Sin(stride * 2f) * (0.0012f + 0.011f * speed);
        float bobX = Mathf.Sin(stride) * (0.0006f + 0.008f * speed);
        float roll = Mathf.Sin(stride) * (0.5f + 3.4f * speed);
        // a reload drops the weapon and brings it back up over the reload's own progress
        float dip = 0f, dipRoll = 0f;
        if (rReload >= 0f)
        {
            float arc = Mathf.Sin(Mathf.Clamp01(rReload) * Mathf.PI);
            dip = -0.030f * arc; dipRoll = 14f * arc;
        }
        procKick = Mathf.Lerp(procKick, 0f, 1f - Mathf.Exp(-16f * dt));
        procNode.localPosition = new Vector3(bobX, bobY + dip, -procKick * 0.012f);
        procNode.localRotation = Quaternion.Euler(-procKick * 2.2f, 0f, roll + dipRoll);
    }

    void LateUpdate()
    {
        if (!ready) return;
        if (SimpleHold && rifleHold != null) { SimpleHoldTick(Time.deltaTime); return; }
        if (RigTestMode)
        {
            // the scale first, because the sight it aims with is a child of that scale; then the aim pose;
            // then the motion layer, which adds its bob and kick on top of whatever pose is already there
            FovCompensate();
            AdsPlace();
            RunCarry();
            MotionLayer(Time.deltaTime);
            TickOneShots(Time.deltaTime);
            TickLocomotion();
            return;
        }
        // the drawn size can only be measured after the mesh has been skinned once, so it is measured a
        // frame in and then three more times in case the first measurement landed before the pose settled.
        // Each pass divides out every scale above the model, so a pass that finds the size already right
        // changes nothing, and the four passes converge on one metre.
        if (sizeChecks < 4 && ++framesSeen > 1) { framesSeen = 0; sizeChecks++; sizeChecked = sizeChecks >= 4; CheckDrawnSize(); }
        // the arms first, so the rifle they hold is where it really is before the sights are lined up
        if (retarget != null && retarget.ok) retarget.Tick(Time.deltaTime, rIdle, rWalk, rRun, rReload);
        // IF THE RETARGET DID NOT BIND, SOMETHING STILL HAS TO MOVE THE ARMS. The clips and the Mixamo
        // retarget are two paths that can fail silently on a skeleton they do not recognise, and when
        // both do, the viewmodel stands still in the frame, which is exactly what he saw. This pose is
        // made by the rig itself and cannot fail to bind: it needs no clip and no bone name, it moves
        // the node the whole model hangs from. Breathing at rest, a stride bob and roll while moving, a
        // kick when the rifle fires, and a dip through the reload.
        ProceduralPose();
        // the socket rig, when it is holding the game's own weapon, aligns to that weapon's grip and bore;
        // otherwise the model's own rifle is placed against the sights
        if (heldRoot != null) AlignToWeapon(false);
        else if (want == Grip.Rifle && sightsBound) Place();
        // (the placement is Place(), called above, so nothing here has to move the rig)
        if (support && upArmL != null && foreArmL != null && handBoneL != null)
        {
            var pole = camT != null ? camT.TransformPoint(new Vector3(-0.55f, -0.70f, -0.26f))
                                    : handBoneL.position + Vector3.down * 0.5f;
            Vector3 at = supportAt;
            // the rifle's own grip point, carried with the rifle, when this rig is holding it
            if (heldRoot != null) at = heldRoot.TransformPoint(heldFore);
            // AND IF THE ARM CANNOT GET THERE, THE CLIP'S OWN POSE STANDS. A fore-end further out than
            // the arm is long does not bend the hand onto the weapon: TwoBone straightens the arm and the
            // hand floats beside the gun, which reads as a hand holding nothing. The idle clip was authored
            // with a hand on a rifle's foregrip, and since the rig is aligned to the weapon's grip and bore,
            // that pose is already a plausible hold on anything rifle-shaped. So the solve only runs when
            // the fore-end is inside the arm's reach, and otherwise nothing moves the arm at all.
            bool reachable = true;
            if (heldRoot != null && upArmL != null && foreArmL != null)
            {
                float reach = (Vector3.Distance(upArmL.position, foreArmL.position)
                             + Vector3.Distance(foreArmL.position, handBoneL.position)) * 0.95f;
                float need = Vector3.Distance(upArmL.position, at);
                reachable = need <= reach;
                if (!reachable && supportLogT <= 0f)
                {
                    supportLogT = 1f;
                    Log("HANDS: fore-end " + (need * 100f).ToString("F1") + " cm from the shoulder, the arm reaches "
                        + (reach * 100f).ToString("F1") + " cm - the clip's own grip stands");
                }
            }
            if (reachable) TwoBone(upArmL, foreArmL, handBoneL, at, pole);
            // and the wrist is turned the way the artist had it in the bind pose, in the rifle's own frame.
            // TwoBone only moves the hand to the grip point; without this the hand can arrive at the right
            // place facing the wrong way, which is a hand lying against the foregrip instead of holding it.
            if (reachable && (supportAuthored || heldRoot != null) && handInRifleOk && rifleBody != null)
                handBoneL.rotation = rifleBody.rotation * handInRifle;
            // HOW FAR THE SUPPORT HAND LANDED FROM THE FORE-END. An arm that cannot reach a long weapon's
            // handguard straightens and stops short, and that is a number, not an opinion about a picture.
            if (heldRoot != null && reachable)
            {
                supportLogT -= Time.deltaTime;
                if (supportLogT <= 0f)
                {
                    supportLogT = 1f;
                    Log("HANDS: support hand " + (Vector3.Distance(handBoneL.position, at) * 100f).ToString("F1")
                        + " cm from the fore-end (reach " + ((Vector3.Distance(upArmL.position, foreArmL.position)
                        + Vector3.Distance(foreArmL.position, handBoneL.position)) * 100f).ToString("F1") + " cm)");
                }
            }
        }
        if (backT > 0f)
        {
            backT -= Time.deltaTime;
            if (backT <= 0f && anim != null) anim.Play("Idle", 0, 0f);
        }
    }

    // The mesh a renderer draws, by name: the rifle is recognised by it when the material array is empty.
    static string MeshNameOf(Renderer r)
    {
        if (r == null) return "NONE";
        var smr = r as SkinnedMeshRenderer;
        if (smr != null && smr.sharedMesh != null) return smr.sharedMesh.name;
        var mf = r.GetComponent<MeshFilter>();
        if (mf != null && mf.sharedMesh != null) return mf.sharedMesh.name;
        return "NONE";
    }

    // What the rifle really measures once it is drawn: the renderer's own world bounds, taken into the
    // scale node's frame, so every scale above the model is already divided out. The build-time estimate
    // multiplies the mesh bounds by the hierarchy scale and is only a starting point for a skinned mesh,
    // so this runs a frame in, after the first skinning and after the retarget, and then three more times.
    // an AK-74M with the stock out, in metres. The number the viewmodel is scaled to, instead of a metre
    // that made every rifle the same wrong length.
    const float RifleLen = 0.94f;

    // ---- THE RIFLE IS HELD WHILE HE RUNS, NOT RAISED ----
    // The model's own run clip lifts the weapon toward the lens, which is what he saw and did not want: he
    // asked for it held low and level across the body while he runs. This measures where the rear sight
    // sits while he stands, and while he runs it takes back however far the clip has lifted it. The clip
    // still moves the arms and the weapon still rides; it rides at carry height instead of climbing.
    float idleSightY = float.NaN;
    bool runCarryLogged;
    void RunCarry()
    {
        if (!sightsBound || rifleBody == null || camT == null) return;
        float sightY = camT.InverseTransformPoint(rifleBody.TransformPoint(rearLocal)).y;
        float run = Mathf.Clamp01(mtRun), a = Mathf.Clamp01(aim);
        if (run < 0.05f && a < 0.05f)
        {
            // the reference, followed rather than frozen: the idle clip breathes, and the carry height
            // has to be the height of the pose that is actually on screen
            idleSightY = float.IsNaN(idleSightY) ? sightY : Mathf.Lerp(idleSightY, sightY, 1f - Mathf.Exp(-6f * Time.deltaTime));
            return;
        }
        if (float.IsNaN(idleSightY) || a > 0.05f) return;
        float lift = sightY - idleSightY;
        if (lift <= 0f) return;                 // the clip is not lifting it, so there is nothing to take back
        transform.position -= camT.up * (lift * run);
        if (!runCarryLogged && run > 0.9f)
        {
            runCarryLogged = true;
            Log("HANDS: run carry holds the sight at " + idleSightY.ToString("F3") + " m, the clip lifted it by "
                + (lift * 100f).ToString("F1") + " cm and that is taken back while he runs");
        }
    }

    // ---- THE AIM POSE IN THE RIG TEST RIG ----
    // The rig test rig never ran Place(): its LateUpdate returned before the align block, so the aim slider
    // moved the field of view and the rig's scale and left the rifle at the hip. That is what "ADS does not
    // look through the sights" was: the view zoomed in on a rifle still held at his waist.
    // This is a pure function of the base pose, not a running total. Every frame it starts from the base the
    // rig test captured, measures where the rifle actually is, and applies as much of the correction toward
    // the sight line as the aim is worth. Nothing accumulates, so half a pull of the aim gives half the
    // correction, and there is no feedback loop to buzz at the frame rate.
    float hipRearZ = -1f, hipRearX, hipRearY;
    bool adsNoSightsLogged, adsLogged2;
    void AdsPlace()
    {
        if (!rigBaseReady || rifleBody == null || camT == null) return;
        // the base first, every frame: the measurement below is of the rig as the clips posed it, not of
        // last frame's correction
        transform.localPosition = rigBasePos;
        transform.localRotation = rigBaseRot;
        // the world rotation that base actually is, read off the transform rather than rebuilt from the
        // camera: whatever the rig is parented to, this is the pose the corrections start from
        Quaternion baseWorld = transform.rotation;
        if (!sightsBound)
        {
            if (!adsNoSightsLogged) { adsNoSightsLogged = true; Log("HANDS: ADS off, the sights never bound so there is no sight line to aim down"); }
            return;
        }
        float a = Mathf.Clamp01(aim);
        Vector3 rearHip = camT.InverseTransformPoint(rifleBody.TransformPoint(rearLocal));
        if (a < 0.05f)
        {
            // the hip numbers are followed, not frozen: the clip poses the rifle every frame, and the aim
            // pose has to be measured against the pose that is really on screen
            float k = 1f - Mathf.Exp(-6f * Time.deltaTime);
            if (hipRearZ < 0f) { hipRearZ = rearHip.z; hipRearX = rearHip.x; hipRearY = rearHip.y; }
            else
            {
                hipRearZ = Mathf.Lerp(hipRearZ, rearHip.z, k);
                hipRearX = Mathf.Lerp(hipRearX, rearHip.x, k);
                hipRearY = Mathf.Lerp(hipRearY, rearHip.y, k);
            }
        }
        // a build that starts already aiming never sees the hip, so the first frame seeds the numbers from
        // wherever the rifle is instead of leaving the aim pose waiting for a hip pose that never comes
        if (hipRearZ < 0f) { hipRearZ = Mathf.Max(0.05f, rearHip.z); hipRearX = rearHip.x; hipRearY = rearHip.y; }
        if (a <= 0.002f) return;
        // THE AIM DISTANCE IS A RATIO OF THIS RIG'S OWN, NOT A COPIED NUMBER. The rebuilt rig's 0.24 m of
        // 0.40 m belongs to a rig drawn at 0.35 scale; this one is drawn at whatever the model ships with,
        // so the same ratio is applied to the distance this rig actually has.
        float adsZ = Mathf.Clamp(hipRearZ * 0.6f, 0.14f, 0.9f);
        Vector3 target = new Vector3(Mathf.Lerp(hipRearX, 0f, a), Mathf.Lerp(hipRearY, -0.004f, a),
                                     Mathf.Lerp(hipRearZ, adsZ, a));
        // 1. THE BORE ON THE CAMERA AXIS AND THE TOP SQUARE TO IT, as one exact rotation. Both sight points
        // sit the same distance above the bore, so a bore on the camera axis puts the front post on the same
        // line as the rear notch: that line is what looking through the sights means.
        Quaternion turn = Quaternion.identity;
        Vector3 bore = rifleBody.TransformDirection(rifLocalFwd);
        float off = Vector3.Angle(bore, camT.forward);
        if (off > 0.01f) turn = Quaternion.FromToRotation(bore, camT.forward);
        Vector3 upCam = camT.InverseTransformDirection(turn * rifleBody.TransformDirection(rifLocalUp));
        float roll = Mathf.Atan2(upCam.x, upCam.y) * Mathf.Rad2Deg;
        if (Mathf.Abs(roll) > 0.01f) turn = Quaternion.AngleAxis(-roll, camT.forward) * turn;
        // turned about the receiver, not about the rig origin, so the sight moves along an arc instead of
        // being thrown sideways by a rotation about a point half a metre away
        Vector3 pivot = rifleBody.position;
        transform.rotation = Quaternion.Slerp(baseWorld, turn * baseWorld, a);
        transform.position += pivot - rifleBody.position;
        // 2. THE REAR SIGHT ON THE EYE LINE FOR THIS AIM
        Vector3 now = camT.InverseTransformPoint(rifleBody.TransformPoint(rearLocal));
        Vector3 err = camT.TransformVector(target - now);
        Vector3 errCam = camT.InverseTransformVector(err);
        errCam.z = Mathf.Clamp(errCam.z, -0.5f, 0.5f);   // the whole hip-to-sight move, never a runaway
        err = camT.TransformVector(errCam);
        if (err.magnitude > PlaceDeadM) transform.position += err;
        // the numbers, once, so the next build answers "does it line up" with a measurement: the bore angle
        // it had to correct, the rear sight it landed on against the one it aimed for, and where the front
        // post ended up. A front post on the same camera-space y as the rear notch is a lined-up sight.
        if (!adsLogged2 && a > 0.95f)
        {
            adsLogged2 = true;
            Vector3 now2 = camT.InverseTransformPoint(rifleBody.TransformPoint(rearLocal));
            Vector3 frontNow = camT.InverseTransformPoint(rifleBody.TransformPoint(frontLocal));
            Log("HANDS: ADS placement, bore was " + off.ToString("F1") + " deg off the camera axis, rear sight at "
                + now2.ToString("F3") + " (target " + target.ToString("F3") + "), front post at "
                + frontNow.ToString("F3") + ", hip distance " + hipRearZ.ToString("F3") + " m, aim distance "
                + adsZ.ToString("F3") + " m");
        }
    }

    // THE ONE THING THE GAME ADDS TO THE RIG TEST RIG. Aiming narrows the camera's field of view and the
    // model hangs under that camera, so without this the weapon grows on screen as the world zooms. It is one
    // scale on the rig root, tan(fov/2)/tan(base/2), and it is not a re-rig: the model inside is untouched.
    void FovCompensate()
    {
        var c = camT != null ? camT.GetComponent<Camera>() : null;
        if (c == null) return;
        float k = Mathf.Tan(c.fieldOfView * 0.5f * Mathf.Deg2Rad) / Mathf.Tan(baseFov * 0.5f * Mathf.Deg2Rad);
        transform.localScale = Vector3.one * (Mathf.Clamp(k, 0.2f, 1.3f) * testNorm);
    }

    // ONE WRITER, ONE SET OF NUMBERS, AND THE FEEL HE ASKED FOR. The rig root carries the scale that makes
    // the rifle HoldLength long, the pose that puts it in front of the eye, the kick and the sway. Nothing
    // else in this class writes any of those while this runs.
    float kick, kickV, swayX, swayY, swayVX, swayVY, aimSm, bobT;
    void SimpleHoldTick(float dt)
    {
        if (dt <= 0f || dt > 0.2f) dt = 0.0166f;
        if (rifleHold == null) return;
        // the size, once: the baked rifle is holdLen long in the model's own units
        transform.localScale = Vector3.one;   // the solve sets the size on the inner node, once
        aimSm = Mathf.MoveTowards(aimSm, Mathf.Clamp01(aim), dt * 9f);
        // THE KICK. A spring back to centre, so a shot reads as weight and the weapon returns by itself.
        kickV += (-kick * 260f - kickV * 26f) * dt;
        kick += kickV * dt;
        // THE SWAY. Slower and smaller down the sights, so aiming holds still and the hip carries weight.
        float damp = Mathf.Lerp(1f, 0.22f, aimSm);
        swayVX += (-swayX * 90f - swayVX * 14f) * dt;
        swayVY += (-swayY * 90f - swayVY * 14f) * dt;
        swayX += swayVX * dt; swayY += swayVY * dt;
        bobT += dt;
        float sx = Mathf.Sin(bobT * 1.7f) * 0.0035f * damp + swayX;
        float sy = Mathf.Cos(bobT * 2.3f) * 0.0028f * damp + swayY;
        // the placement is the solve on the inner node; this node carries only the feel
        ApplyHold(aimSm);
        rifleHold.localPosition = new Vector3(sx, sy, -kick * 0.045f);
        rifleHold.localEulerAngles = new Vector3(-kick * 5.5f, sx * 60f, sx * 120f);
        // THE HANDS GO ON THE WEAPON. Both points are computed from the rifle's own anchors, so the grip and
        // the handguard are on the mesh, not near it. The bones are moved after the animation has run, which
        // is why this is in the rig's late update: a bone a clip drives has to be placed after the clip.
        PlaceHands();
    }

    // A SHOT, FROM THE GAME. One call, one kick, and the spring above brings it back.
    // the game sets this when a round leaves the barrel; the rig consumes it in its own tick, so the shot
    // and the weapon never write the same transform in the same frame
    public float KickAmount;
    public void Kick(float amount)
    {
        kickV -= Mathf.Abs(amount) * 6f;
        swayVX += (Random.value - 0.5f) * Mathf.Abs(amount) * 2f;
    }

    // BAKE THE RIFLE OUT OF THE SKINNED POSE AND PUT IT ON ONE NODE. A skinned mesh is drawn through its
    // bones, so moving its transform moves nothing: that is why every correction that moved the rig moved
    // the arms and left the rifle where the clip put it. The rifle and its magazine are baked to plain
    // meshes once, at the pose the model was authored in, and parented to a node whose local transform is
    // the four constants above. From then on the rifle is where the numbers say it is, and the arms are
    // decoration that can be wrong without the weapon going with them.
    void WeldRifle()
    {
        if (gunRenderers == null || gunRenderers.Length == 0) { Log("HANDS: nothing to weld, no rifle renderers"); return; }
        var holdGo = new GameObject("RifleHold");
        rifleHold = holdGo.transform;
        rifleHold.SetParent(transform, false);
        // the squared-away frame lives one node lower, so the hold itself is free to be placed by the
        // constants and the tick can write it every frame without undoing the alignment
        var innerGo = new GameObject("RifleInner");
        rifleInner = innerGo.transform;
        rifleInner.SetParent(rifleHold, false);
        // THE HAND'S OWN ROTATION ON THE WEAPON, TAKEN FROM THE BIND POSE. The model was authored with the
        // right hand on the pistol grip, so the wrist's rotation in the rifle's own frame IS the grip. It is
        // captured here, before any clip has run, and applied at the end as weapon * this.
        if (handBoneR != null)
        {
            handInInnerR = Quaternion.Inverse(rifleInner.rotation) * handBoneR.rotation;
            handInInnerROk = true;
            Log("HANDS: authored right wrist captured, " + handInInnerR.eulerAngles.ToString("F1") + " in rifle space");
        }
        Bounds total = new Bounds(); bool any = false;
        for (int i = 0; i < gunRenderers.Length; i++)
        {
            var smr = gunRenderers[i] as SkinnedMeshRenderer;
            if (smr == null || smr.sharedMesh == null) continue;
            var mesh = new Mesh();
            mesh.name = smr.sharedMesh.name + "_baked";
            smr.BakeMesh(mesh, true);
            var go = new GameObject(smr.name + "_baked");
            var mf = go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            mf.sharedMesh = mesh;
            mr.sharedMaterials = smr.sharedMaterials;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            // same world placement the skinned renderer had, then parented so the rig moves it
            go.transform.position = smr.transform.position;
            go.transform.rotation = smr.transform.rotation;
            go.transform.localScale = smr.transform.lossyScale;
            go.transform.SetParent(rifleInner, true);
            smr.enabled = false;
            var b = mr.bounds;
            if (!any) { total = b; any = true; } else total.Encapsulate(b);
        }
        if (!any) { Log("HANDS: weld failed, no skinned rifle mesh"); return; }
        holdLen = Mathf.Max(total.size.x, Mathf.Max(total.size.y, total.size.z));
        // WHICH WAY THE RIFLE POINTS, ASKED OF THE BAKED MESH. The longest side of its own box is the
        // barrel, exactly the rule the game path uses on the skinned mesh; the difference is that this box
        // now belongs to a mesh that cannot move. The rifle is turned so that axis is the rig's forward,
        // then rolled until the magazine hangs below it, and only then placed on the constants.
        Vector3 bore = total.size.x >= total.size.y && total.size.x >= total.size.z ? Vector3.right
                     : total.size.y >= total.size.z ? Vector3.up : Vector3.forward;
        Vector3 boreW = bore;   // total.size is a world box, so its longest axis is a world axis
        rifleInner.rotation = Quaternion.FromToRotation(boreW, transform.forward) * rifleInner.rotation;
        // THE CENTRE ON THE NUMBER, NOT THE PIVOT. The baked rifle hangs off its own node's origin, which is
        // wherever the model put it, so setting the hold to HoldPos put the gun's pivot there and the gun
        // itself off the bottom of the frame - the lab's next frame showed nothing but the front sight tip.
        // The hold is moved by the difference between where the rifle's box centre is and where HoldPos says
        // it should be, so the number is about the rifle and not about an invisible origin.
        // ONE ANALYTIC SOLVE, NOT A NUMBER TRIED AGAIN. Two anchors on the rifle are read off its own
        // baked mesh: the two extreme points along its long axis, with the muzzle being the end farther
        // from the magazine. Two target points are chosen in camera space for each pose. The transform is
        // then solved in closed form - rotation taking the anchor pair's direction onto the target pair's,
        // scale from the ratio of their lengths, translation so the stock anchor lands exactly on its
        // target - so if the anchors land where the solve says, the frame is right by construction.
        {
            var rs = rifleInner.GetComponentsInChildren<Renderer>();
            Bounds lb = new Bounds(); bool anyL = false;
            foreach (var r3 in rs) { if (r3 == null) continue; if (!anyL) { lb = r3.bounds; anyL = true; } else lb.Encapsulate(r3.bounds); }
            if (anyL)
            {
                Vector3 sz = lb.size;
                Vector3 axis = sz.x >= sz.y && sz.x >= sz.z ? Vector3.right : sz.y >= sz.z ? Vector3.up : Vector3.forward;
                Vector3 e1 = lb.center + axis * (Vector3.Dot(axis, sz) * 0.5f);
                Vector3 e2 = lb.center - axis * (Vector3.Dot(axis, sz) * 0.5f);
                Transform magT = rifleInner.Find("Object_99_baked");
                Vector3 magP = magT != null ? magT.position : lb.center;
                // the muzzle is the end farther from the magazine
                Vector3 aMuzzleW = Vector3.Distance(e1, magP) > Vector3.Distance(e2, magP) ? e1 : e2;
                Vector3 aStockW = aMuzzleW == e1 ? e2 : e1;
                Vector3 aMuzzle = rifleInner.InverseTransformPoint(aMuzzleW);
                Vector3 aStock = rifleInner.InverseTransformPoint(aStockW);
                Vector3 dir = (aMuzzle - aStock).normalized;
                float L = (aMuzzle - aStock).magnitude;
                // THE RIFLE'S OWN UP, AUTHORED AND STORED, NOT TAKEN FROM THE MAGAZINE. Read through the
                // baked parts, so it arrives in the welded frame whatever orientation the import gave it.
                Vector3 upLocal = AuthoredUp(rifleInner, rs);
                Vector3 downLocal = -upLocal;
                float upAlongBore = Mathf.Abs(Vector3.Dot(upLocal, dir));
                if (upAlongBore > 0.25f)
                    Warn("HANDS: the authored up is " + (upAlongBore * 100f).ToString("F0")
                         + " percent along the bore and cannot roll the weapon - check rifleUpModel");
                // the top of the weapon, measured off its own box, is where the sights sit
                float top = 0f;
                foreach (var r4 in rs)
                {
                    if (r4 == null) continue;
                    Bounds wb = r4.bounds;
                    for (int c = 0; c < 8; c++)
                    {
                        Vector3 corner = new Vector3(
                            (c & 1) == 0 ? wb.min.x : wb.max.x,
                            (c & 2) == 0 ? wb.min.y : wb.max.y,
                            (c & 4) == 0 ? wb.min.z : wb.max.z);
                        float h = Vector3.Dot(rifleInner.InverseTransformPoint(corner) - aStock, upLocal);
                        if (h > top) top = h;
                    }
                }
                // ONE SIZE FOR BOTH POSES: the rifle is 0.94 m, and that is the only scale used.
                float sTrue = 0.94f / L;
                // the sight line: the rear sight 0.33 m along the weapon, the front post 0.83 m along it,
                // both on the top of the receiver - the same two numbers the sight binding uses
                Vector3 rearSight = aStock + dir * (L * (0.33f / 0.94f)) + upLocal * top;
                Vector3 frontPost = aStock + dir * (L * (0.83f / 0.94f)) + upLocal * top;
                // hip: stock low and right, muzzle out toward the middle of the frame
                Vector3 hStock = new Vector3(0.115f, -0.155f, 0.255f);
                Vector3 hMuzzle = hStock + Vector3.Normalize(new Vector3(-0.065f, 0.135f, 1.745f)) * (L * sTrue);
                // aimed: THE SIGHT LINE ON THE CAMERA AXIS, so the eye looks through the sights instead of
                // over the top of the receiver
                Vector3 aRearT = new Vector3(0f, 0f, 0.220f);
                Vector3 aFrontT = new Vector3(0f, 0f, 0.220f + (frontPost - rearSight).magnitude * sTrue);
                SolveHold(aMuzzle, aStock, hMuzzle, hStock, sTrue, downLocal, out innerRotHip, out innerPosHip);
                SolveHold(frontPost, rearSight, aFrontT, aRearT, sTrue, downLocal, out innerRotAds, out innerPosAds);
                innerScaleHip = innerScaleAds = sTrue;
                // THE ARMS CARRY THE SAME ONE SCALE AS THE WEAPON. The model is authored at 2.76 m of
                // rifle - the lab measured it - and the weld takes the rifle to 0.94 m; the arms were left
                // at the author's size, so the lab drew 2.38 m of arm around a 0.94 m weapon and the
                // forearm filled the frame whatever the hand bone did. Same factor, applied once, to the
                // model root: the weapon lives under rifleInner and is not under this node, so this cannot
                // change its size, and it is the same sTrue the weapon is scaled by, not a second scale.
                if (root != null) root.localScale = rootScaleAuthored * sTrue;
                // where the hands go on the weapon, from the same anchors
                gripLocal = aStock + dir * (L * 0.32f) - upLocal * (top * 0.35f);
                guardLocal = aStock + dir * (L * 0.66f) - upLocal * (top * 0.45f);
                Log("HANDS: rifle solved, anchors " + aStock.ToString("F3") + " -> " + aMuzzle.ToString("F3")
                    + " (length " + L.ToString("F3") + " units), one scale " + sTrue.ToString("F4")
                    + " giving " + (L * sTrue).ToString("F3") + " m at both poses, sights at "
                    + rearSight.ToString("F3") + " / " + frontPost.ToString("F3") + ", top " + top.ToString("F3"));
                ApplyHold(0f);
                var camNow = ViewCam();
                if (camNow != null)
                {
                    Log("HANDS: hip anchors land at stock "
                        + camNow.transform.InverseTransformPoint(rifleInner.TransformPoint(aStock)).ToString("F3")
                        + " muzzle "
                        + camNow.transform.InverseTransformPoint(rifleInner.TransformPoint(aMuzzle)).ToString("F3")
                        + " (targets " + hStock.ToString("F3") + " / " + hMuzzle.ToString("F3") + ")");
                    ApplyHold(1f);
                    Log("HANDS: ads sight line lands at rear "
                        + camNow.transform.InverseTransformPoint(rifleInner.TransformPoint(rearSight)).ToString("F3")
                        + " front "
                        + camNow.transform.InverseTransformPoint(rifleInner.TransformPoint(frontPost)).ToString("F3")
                        + " (targets " + aRearT.ToString("F3") + " / " + aFrontT.ToString("F3") + ")");
                    ApplyHold(0f);
                }
            }
            else Log("HANDS: rifle solve skipped, no baked renderers");
        }
        Log("HANDS: rifle welded, " + gunRenderers.Length + " part(s), bounds " + total.size.ToString("F3")
            + ", longest " + holdLen.ToString("F3") + " m, placed at " + HoldPos.ToString("F3"));
    }

    // THE MOTION LAYER, ON THE ROOT AND NOWHERE ELSE. The rig test's model, weapon and scale are exactly as
    // they are; this moves and turns the rig's own root around the pose it was aligned to, so nothing inside
    // the model is rebuilt, re-posed or re-scaled by it.
    // A one-shot is played and then left. Without this the reload state keeps looping, which is the reload
    // that happened again and again in his hand.
    void TickOneShots(float dt)
    {
        if (backT <= 0f) return;
        backT -= dt;
        if (backT > 0f || anim == null || string.IsNullOrEmpty(idleState)) return;
        // hand the animator back to the locomotion, which picks the state his feet are in
        locoState = null;
    }

    // THE HANDS MOVE WITH HIM. The model carries AK_Walk and AK_Run and the controller never had them, so the
    // arms sat in the idle hold however fast he moved and only the rig root swayed - which is what read as
    // fake. The state follows the same walk and run blends the game already passes in, and the change is a
    // cross fade so it reads as a shift of weight rather than a cut.
    void TickLocomotion()
    {
        if (anim == null || string.IsNullOrEmpty(idleState)) return;
        if (backT > 0f) return;                    // a shot or a reload owns the animator until it ends
        string want = mtRun > 0.5f ? "Run" : (mtWalk > 0.08f ? "Walk" : "Idle");
        if (!anim.HasState(0, Animator.StringToHash(want))) want = idleState;
        if (want == locoState) return;
        locoState = want;
        anim.CrossFade(want, 0.12f, 0, 0f);
    }

    void MotionLayer(float dt)
    {
        if (!rigBaseReady) return;
        mtT += dt;
        float walk = Mathf.Clamp01(mtWalk);
        float run = Mathf.Clamp01(mtRun);
        float idle = 1f - walk;
        // bob: two steps per stride, up and down plus a little side to side
        float amp = Mathf.Lerp(0.006f, 0.016f, run) * walk;
        float ph = mtPhase * Mathf.PI * 2f;
        // WITH THE AIM DOWN THE SAME MOTION IS DAMPED, NOT REMOVED: a sight that is perfectly still reads as
        // a camera, and a sight that swings with the walk is not aimed. mtAim is the game's own aim amount.
        float k0 = MotionScale * Mathf.Lerp(1f, 0.45f, Mathf.Clamp01(mtAim));
        amp *= k0;
        Vector3 bob = new Vector3(Mathf.Sin(ph) * amp * 0.55f, -Mathf.Abs(Mathf.Sin(ph)) * amp, 0f);
        bobNow = bob.y;
        // breathing at rest, small enough to read as life rather than as drift
        float breath = Mathf.Sin(mtT * 1.55f) * 0.0022f * idle;
        // recoil: a spring, so the kick comes back to rest instead of sticking
        const float K = 210f, C = 21f;
        recoilV += (-K * recoil - C * recoilV) * dt;
        recoil += recoilV * dt;
        // sway follows the aim change: the weapon lags the turn and catches up
        float dAim = Mathf.Clamp(mtAim - lastSwayAim, -0.25f, 0.25f);
        lastSwayAim = mtAim;
        sway = Vector3.Lerp(sway, new Vector3(-dAim * 0.02f, -Mathf.Abs(dAim) * 0.008f, 0f), 1f - Mathf.Exp(-9f * dt));
        // the reload dips the weapon out of the sight line and back
        float dip = mtReload > 0f ? Mathf.Sin(Mathf.Clamp01(mtReload) * Mathf.PI) * 0.03f : 0f;
        // ADDED ON TOP OF THE POSE THAT IS ALREADY THERE, not written from the base: AdsPlace puts the rig on
        // the sight line before this runs, and writing rigBasePos here would throw that away every frame.
        // With the aim down, the same sway and bob are damped rather than removed, so a held sight still reads
        // as a weapon held by a man.
        transform.localPosition += bob + sway * k0 + new Vector3(0f, (breath - dip) * k0, -recoil * 0.013f * k0);
        transform.localRotation *= Quaternion.Euler(-recoil * 6.5f * k0, sway.x * 180f * k0, (sway.x * 260f + bob.x * 120f) * k0);
    }

    void CheckDrawnSize()
    {
        // MEASURED ONCE, THEN LOCKED. This ran four times and each run measured a different animated pose -
        // 1.04, 1.09, 0.72 and 0.66 m for the same rifle in one second - so each correction undid the last
        // and the weapon's size was decided by whichever frame happened to be last.
        if (sizeLocked) return;
        var gunBody = LongestGun();
        if (gunBody == null) return;
        Bounds b = gunBody.bounds;
        float drawn = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
        float rigK = Mathf.Max(0.0001f, transform.lossyScale.x);
        // The box is taken into the scale node's own frame rather than divided by one axis of the rig
        // scale: that frame sits below the rig, so the rig bias, the fov compensation and the pose clip are
        // already out of it, and it is the frame the normalisation factor acts in. What is left is the
        // model's own metres, the 100x nodes the gltf carries inside it included.
        if (scaleRoot == null) return;
        // THE MESH'S OWN BOX, NOT THE ANIMATED WORLD BOX. Renderer.bounds is the world AABB of the pose on
        // this frame; sharedMesh.bounds is the mesh itself and does not move when a clip plays.
        Vector3 meshSize = b.size;
        Mesh gm = null;
        var smrG = gunBody as SkinnedMeshRenderer;
        if (smrG != null) gm = smrG.sharedMesh;
        if (gm == null) { var mfG = gunBody.GetComponent<MeshFilter>(); if (mfG != null) gm = mfG.sharedMesh; }
        if (gm != null)
        {
            var sv = gunBody.transform.lossyScale;
            meshSize = Vector3.Scale(gm.bounds.size, new Vector3(Mathf.Abs(sv.x), Mathf.Abs(sv.y), Mathf.Abs(sv.z)));
        }
        Vector3 ls = scaleRoot.InverseTransformVector(meshSize);
        float modelLen = Mathf.Max(Mathf.Abs(ls.x), Mathf.Max(Mathf.Abs(ls.y), Mathf.Abs(ls.z)));
        if (modelLen < 0.02f)
        {
            sizeInfo = "LEN model " + modelLen.ToString("F2") + "m too small to scale from";
            return;
        }
        // The drawn length is the model length times every scale above it, so correcting the model is the
        // only form of this that stays right when a parent scale changes.
        // THE RIFLE'S REAL LENGTH, NOT ONE METRE. Normalising every model to 1.00 m stretched the AK-74M by
        // 6% and, worse, made a rifle that is already 3.83 m in its own units read as a long blade once the
        // arms were scaled against it. An AK-74M with the stock out is 0.94 m, and that is what the viewmodel
        // is now scaled to.
        modelScale = Mathf.Clamp(RifleLen / modelLen, 0.0002f, 8f);
        WriteScale();          // the measured normalisation, through the one writer
        sizeLocked = true;     // one measurement decides the size; nothing re-measures it after this
        sizeInfo = "LEN " + Short(gunBody.name) + " model " + modelLen.ToString("F2") + "m -> " + RifleLen.ToString("F2") + "m, rig x"
                 + rigK.ToString("F2") + ", scale " + modelScale.ToString("F4");
        Log("HANDS: drawn rifle (" + gunBody.name + ") " + drawn.ToString("F2") + " m in the world, rig scale " + rigK.ToString("F3")
            + ", so the model measures " + modelLen.ToString("F2") + " m, corrected to " + RifleLen.ToString("F2") + " m (model scale "
            + modelScale.ToString("F4") + ", measured once and locked)");
    }

    // A texture from the model's own folder. The typed load is tried first and the untyped one after it,
    // because a texture that was imported as something other than a plain Texture2D answers the second
    // call and not the first, and a null here is a white material on the phone.
    static Texture2D ViewTexture(string path)
    {
        var t = Resources.Load<Texture2D>(path);
        if (t == null) t = Resources.Load(path) as Texture2D;
        return t;
    }

    // The rifle is more than one renderer on this model: the body and its magazine are separate skinned
    // meshes. The one that decides the length is the longest of them. Picking by index would make the
    // magazine's quarter of a metre the whole rifle if the order ever changed, and the model would then be
    // scaled up four times over.
    Renderer LongestGun()
    {
        if (gunRenderers == null) return null;
        Renderer best = null; float bestLen = 0f;
        for (int i = 0; i < gunRenderers.Length; i++)
        {
            var r = gunRenderers[i];
            if (r == null) continue;
            Vector3 sz = r.bounds.size;
            float l = Mathf.Max(sz.x, Mathf.Max(sz.y, sz.z));
            if (l > bestLen) { bestLen = l; best = r; }
        }
        return best;
    }

    // A renderer belongs to the rifle when its mesh or any of its materials names it. The mesh name is
    // checked first because a model that arrives with an empty material array has no material to read.
    static bool IsRifleRenderer(Renderer r)
    {
        if (r == null) return false;
        string meshName = "";
        var smr = r as SkinnedMeshRenderer;
        if (smr != null && smr.sharedMesh != null) meshName = smr.sharedMesh.name.ToLower();
        else { var mf = r.GetComponent<MeshFilter>(); if (mf != null && mf.sharedMesh != null) meshName = mf.sharedMesh.name.ToLower(); }
        if (meshName.Contains("ak74m") || meshName.Contains("ak_")) return true;
        var mats = r.sharedMaterials;
        if (mats != null)
            for (int k = 0; k < mats.Length; k++)
                if (mats[k] != null && mats[k].name.ToLower().Contains("ak74m")) return true;
        return false;
    }

    // the AK mesh inside the rig is drawn only for the AK; every other weapon is the game's own
    public void SetModelRifle(bool on) { if (modelRifle == on) return; modelRifle = on; SetRifleVis(); }
    // TRUE WHEN THE RIG IS HOLDING THE GAME'S OWN WEAPON. The game has to know: the weapon it hid last
    // build is the one this rig is holding, and hiding it is what made the rifle disappear from the frame.
    public bool HoldingWeapon { get { return heldRoot != null; } }
    // THE GAME'S OWN WEAPON, MOUNTED IN THE MODEL'S HANDS. The arms are one rig and the animation is the
    // arms', so any weapon can hang off the rifle bone and take the same Idle/Walk/Run/Shot/Reload. The mount
    // is computed, not guessed: every weapon .glb in this project is authored in metres with the bore on Z,
    // the same convention as the rifle inside this model, so the centre of its bounds goes on the centre of
    // the model rifle's bounds and the scale is the ratio between the two spaces.
    public Transform RifleBone { get { return rifleBody; } }
    public bool WeaponMounted { get { return mountedWeapon != null; } }
    public string MountInfo { get { return mountInfo; } }
    Transform mountedWeapon;
    string mountInfo = "-";

    public bool MountWeapon(Transform w)
    {
        if (rifleBody == null || w == null) return false;
        // the model rifle's own bounds in the bone's space, measured once
        if (!rifleBoxDone)
        {
            var gun = LongestGun();
            if (gun != null)
            {
                Bounds b = gun.bounds;
                rifleCentre = rifleBody.InverseTransformPoint(b.center);
                rifleBoxDone = true;
            }
        }
        // the weapon's own bounds in its own space
        var rs = w.GetComponentsInChildren<Renderer>(true);
        if (rs.Length == 0) return false;
        Bounds wb = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) if (rs[i] != null) wb.Encapsulate(rs[i].bounds);
        Vector3 wcLocal = w.InverseTransformPoint(wb.center);
        float s = rifleBody.lossyScale.x > 1e-4f ? 1f / rifleBody.lossyScale.x : 1f;
        w.SetParent(rifleBody, false);
        w.localRotation = Quaternion.identity;
        w.localScale = Vector3.one * s;
        w.localPosition = rifleCentre - wcLocal * s;
        mountedWeapon = w;
        SetModelRifle(false);
        mountInfo = "MOUNT " + w.name + " scale " + s.ToString("F3") + " off " + w.localPosition.ToString("F3");
        Log("HANDS: " + mountInfo + " (the weapon hangs off " + rifleBody.name + ", the model's own rifle is off)");
        return true;
    }

    public void UnmountWeapon()
    {
        if (mountedWeapon == null) return;
        mountedWeapon.SetParent(null, true);
        mountedWeapon = null;
        mountInfo = "-";
        SetModelRifle(true);
    }

    Vector3 rifleCentre; bool rifleBoxDone;

    // THROUGH THE GLASS. With a scope on, the optic is a model standing in front of the camera and the
    // scope overlay is drawn behind it, so what the player saw was the outside of his own rifle and its
    // scope tube instead of the glass. While the scope is up the whole rig leaves the frame: glass,
    // reticle, and nothing else. Coming back, the rifle's own visibility is decided by the same rule as
    // always (SetRifleVis), so a weapon that does not draw the model's rifle does not get it back here.
    bool scopeHidden;
    public void SetScopeHidden(bool on)
    {
        if (scopeHidden == on) return;
        scopeHidden = on;
        // the model instance is a local in Setup; its root is the field this class keeps
        if (modelRenderers == null && root != null) modelRenderers = root.GetComponentsInChildren<Renderer>(true);
        if (modelRenderers == null) return;
        for (int i = 0; i < modelRenderers.Length; i++)
            if (modelRenderers[i] != null) modelRenderers[i].enabled = !on;
        if (!on) SetRifleVis();
        Log("HANDS: scope view " + (on ? "on, the rig is out of the frame" : "off, the rig is back"));
    }

    void SetRifleVis()
    {
        for (int i = 0; i < gunRenderers.Length; i++)
            if (gunRenderers[i] != null) gunRenderers[i].enabled = modelRifle;
    }

    // The support hand on the rifle this rig was built around. The point is the one the artist authored,
    // carried by the rifle itself, so the left hand stays on the foregrip while the clips move the arms.
    // Off while the arm retarget is off: the arms are then in that same authored pose already, and an IK
    // pass over a pose that is already right can only move it.
    public void SetSupportAuthored(bool on)
    {
        supportAuthored = on && supportLocalOk && retarget != null && retarget.ok;
        support = supportAuthored;
        if (on && !supportLogged)
        {
            supportLogged = true;
            Log("HANDS: support IK " + (supportAuthored ? "authored grip " + supportLocal.ToString("F3")
                : "OFF (" + (supportLocalOk ? "no arm retarget" : "no authored grip point") + ")"));
        }
    }

    // the support hand goes on the foregrip of the weapon in hand, in world space, every frame
    public void SetSupport(bool on, Vector3 worldTarget)
    {
        supportAuthored = false;
        support = on; supportAt = worldTarget;
        if (on && !supportLogged)
        {
            supportLogged = true;
            Log("HANDS: support IK " + ((upArmL != null && foreArmL != null && handBoneL != null)
                ? "on " + upArmL.name + " / " + foreArmL.name + " / " + handBoneL.name
                : "UNAVAILABLE, arm bones not found in the model"));
        }
    }

    // Two-bone solve: the shoulder turns so the elbow bends toward the pole, then the forearm points
    // at the target. Enough to put a hand on a foregrip; the fingers keep whatever the clip gave them.
    static void TwoBone(Transform upper, Transform lower, Transform hand, Vector3 target, Vector3 pole)
    {
        float l1 = Vector3.Distance(upper.position, lower.position);
        float l2 = Vector3.Distance(lower.position, hand.position);
        Vector3 to = target - upper.position;
        float d = to.magnitude;
        if (l1 < 0.0001f || l2 < 0.0001f || d < 0.0001f) return;
        d = Mathf.Clamp(d, Mathf.Abs(l1 - l2) + 0.001f, l1 + l2 - 0.001f);
        Vector3 dir = to.normalized;
        float cosA = Mathf.Clamp((l1 * l1 + d * d - l2 * l2) / (2f * l1 * d), -1f, 1f);
        float a = Mathf.Acos(cosA) * Mathf.Rad2Deg;
        Vector3 axis = Vector3.Cross(dir, (pole - upper.position).normalized);
        if (axis.sqrMagnitude < 1e-6f) axis = Vector3.Cross(dir, Vector3.up);
        Vector3 want = Quaternion.AngleAxis(-a, axis.normalized) * dir;
        upper.rotation = Quaternion.FromToRotation((lower.position - upper.position).normalized, want) * upper.rotation;
        lower.rotation = Quaternion.FromToRotation((hand.position - lower.position).normalized, (target - lower.position).normalized) * lower.rotation;
    }

    public void SetBias(Vector3 b, float sc, Vector3 eu) { bias = b; biasScale = sc; biasEul = eu; Log("HANDS: bias " + b.ToString("F3") + " scale " + sc.ToString("F3") + " eul " + eu.ToString("F1")); }

    public void Shoot()
    {
        if (anim == null || anim.runtimeAnimatorController == null) return;
        if (!anim.HasState(0, Animator.StringToHash("Shoot")))
        {
            if (clipMissLogged < 2) { clipMissLogged += 2; Log("HANDS: the model's controller has no Shoot state, the shot is the motion layer's recoil only"); }
            return;
        }
        anim.Play("Shoot", 0, 0f);
        backT = shootLen;
    }

    // the model carries AK_Draw and the weapon change plays it, so a swap is not a teleport
    public void Draw()
    {
        if (anim == null || anim.runtimeAnimatorController == null) return;
        if (!anim.HasState(0, Animator.StringToHash("Draw"))) return;
        anim.Play("Draw", 0, 0f);
        backT = 0.65f;
    }

    public void Reload()
    {
        if (anim == null || anim.runtimeAnimatorController == null) return;
        if (!anim.HasState(0, Animator.StringToHash("Reload")))
        {
            if (clipMissLogged < 1) { clipMissLogged++; Log("HANDS: the model's controller has no Reload state, the reload is the motion layer's dip only"); }
            return;
        }
        anim.Play("Reload", 0, 0f);
        backT = reloadLen;
    }
}
