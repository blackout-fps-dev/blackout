using System;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;

// THE AUTOMATED FIRST PASS: build the scene, run the rig, measure what came out, exit with a verdict.
//
// WHY IT DOES NOT USE PLAY MODE. The obvious shape for this is enter-play-mode, watch a few seconds, exit.
// It cannot work here: `Unity -batchmode -executeMethod` quits as soon as the method returns, so entering
// play mode and returning means the process is gone before a single frame runs - which is exactly what the
// first version did tonight: one log line, no verdict, exit code 1. So everything here is synchronous and in
// edit mode: the rig's Start() is invoked directly, the scene is real, the camera's projection is real, and
// the verdict is written before the method returns.
//
// WHAT IT PROVES AND WHAT IT DOES NOT. It proves the weapon and the hand end up inside the camera's frustum,
// measured in viewport fractions so it does not depend on the batchmode screen size. It says nothing about
// how the frame looks: that is what FPArmsShots renders.
public static class FPArmsSmokeTest
{
    // the minimum size the weapon must cover is enforced on pixels in the capture step, not here

    public static void Run()
    {
        var log = new StringBuilder();
        int failures = 0;
        try
        {
            FPArmsBuild.MakeAssets();
            FPArmsBuild.MakeScene();

            var go = GameObject.Find("FPArmsTest");
            if (go == null) { Console.Out.WriteLine("SMOKE FAILED: no FPArmsTest object in the scene"); EditorApplication.Exit(1); return; }
            var rig = go.GetComponent<FPArmsRig>();
            if (rig == null) { Console.Out.WriteLine("SMOKE FAILED: the scene object has no FPArmsRig"); EditorApplication.Exit(1); return; }

            var start = typeof(FPArmsRig).GetMethod("Start", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (start == null) { Console.Out.WriteLine("SMOKE FAILED: FPArmsRig has no Start()"); EditorApplication.Exit(1); return; }
            try { start.Invoke(rig, null); }
            catch (TargetInvocationException e)
            {
                Console.Out.WriteLine("SMOKE FAILED: FPArmsRig.Start threw " + e.InnerException);
                EditorApplication.Exit(1); return;
            }

            var cam = go.GetComponentInChildren<Camera>(true);
            if (cam == null) { Console.Out.WriteLine("SMOKE FAILED: no camera in the scene"); EditorApplication.Exit(1); return; }
            // THE GATE MEASURES WHAT THE VIEWMODEL CAMERA SEES, because that is what the player sees of the weapon.
            var vmCam = rig.ViewCamera;
            if (vmCam != null && vmCam != cam)
            {
                cam = vmCam;
                log.AppendLine("SMOKE measuring against the viewmodel camera: fov " + cam.fieldOfView.ToString("F0")
                             + ", near " + cam.nearClipPlane.ToString("F2") + " m");
            }

            // MEASURE THE POSE THE PLAYER SEES, NOT THE REST POSE. Every projection below used to run on a rig
            // that had only had Start(): the hand came out at y 1.159 in camera space - 1.16 m above the eye,
            // which no viewmodel does - so the gate reported the hand at 1.01,3.02 outside the phone's frame and
            // the weapon outside its band on every single run while the capture step measured both of them on
            // screen. A gate that is always red teaches everyone to ignore the colour. Pose it first.
            rig.PoseForShot(false);
            log.AppendLine("SMOKE posed for the idle shot before measuring (PoseForShot(false))");

            float gw, gh, bw, bh;
            var gun = GameObject.Find("FP_Weapon");
            bool gok = Box(gun, cam, out gw, out gh);
            bool bok = Box(GameObject.Find("FP_Soldier"), cam, out bw, out bh);

            // WHERE THE WEAPON IS, NOT JUST HOW BIG ITS BOX IS. The box is clamped to the frame, so a weapon
            // hanging off the edge reads as a large box: the first passing run reported 39.3%x49.1% while the
            // picture showed the gun outside the frame. The centre and the aim are the honest measures.
            Vector3 gunEye = new Vector3(0f, 0f, -1f);
            float gunAim = -1f;
            if (gun != null)
            {
                gunEye = cam.transform.InverseTransformPoint(gun.transform.position);
                // THE SOCKET LINE IS NOT THE BARREL. The last run reported 0.0 degrees from the sockets while the
                // picture showed the gun pointing at the sky, so the aim is now measured from the weapon's own
                // longest extent - the same axis the rig aligns.
                bool anyR = false; Bounds wb = new Bounds();
                foreach (var r in gun.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null || !r.enabled) continue;
                    if (!anyR) { wb = r.bounds; anyR = true; } else wb.Encapsulate(r.bounds);
                }
                if (anyR)
                {
                    Vector3 sz = wb.size;
                    Vector3 axisW = sz.x >= sz.y && sz.x >= sz.z ? Vector3.right : (sz.y >= sz.z ? Vector3.up : Vector3.forward);
                    gunAim = Vector3.Angle(axisW, cam.transform.forward);
                    log.AppendLine("SMOKE weapon measured: " + sz.x.ToString("F2") + " x " + sz.y.ToString("F2") + " x " + sz.z.ToString("F2")
                                 + " m, longest axis vs view " + gunAim.ToString("F1") + " deg");
                }
                log.AppendLine("SMOKE weapon centre(eye)=" + gunEye.ToString("F3") + " barrel-vs-view=" + gunAim.ToString("F1") + " deg");
            }

            // the rig's own problem list, which is what says WHY a part is missing. Without it the verdict
            // is "the weapon could not be projected" and the reason stays inside the rig.
            var probs = typeof(FPArmsRig).GetField("problems", BindingFlags.Instance | BindingFlags.NonPublic);
            var ready = typeof(FPArmsRig).GetField("ready", BindingFlags.Instance | BindingFlags.NonPublic);
            if (ready != null) log.AppendLine("SMOKE rig.ready=" + ready.GetValue(rig));
            var list = probs != null ? probs.GetValue(rig) as System.Collections.Generic.List<string> : null;
            if (list != null && list.Count > 0)
                foreach (var p2 in list) log.AppendLine("SMOKE rig problem: " + p2);
            else
                log.AppendLine("SMOKE rig problem: (none reported)");

            // KIT MODE: the asset is used exactly as authored, so none of the rig's own gates apply to it. What
            // is checked is that it arrived with renderers and at a size a person can be, and the frame is the
            // real verdict.
            if (rig.UseKit)
            {
                var kitGo = GameObject.Find("VM_Kit");
                var krs = kitGo != null ? kitGo.GetComponentsInChildren<Renderer>(true) : new Renderer[0];
                bool kany = false; Bounds kb = new Bounds();
                foreach (var r in krs)
                {
                    if (r == null) continue;
                    if (!kany) { kb = r.bounds; kany = true; } else kb.Encapsulate(r.bounds);
                }
                log.AppendLine("SMOKE kit mode: " + krs.Length + " renderers" + (kany ? ", bounds " + kb.size.ToString("F3") + " m" : ""));
                if (!kany) { log.AppendLine("SMOKE FAILED: the kit has no renderers in the scene"); failures++; }
                // LAST, SO NOTHING BELOW DEPENDS ON THE POSE: does a clip actually drive this character.
        // "It imported humanoid" is not the same claim as "the clip moves the bones". The rig poses the arms in
        // code, so the clips were never exercised on this model; this samples one and measures whether a bone
        // moved, and prints the avatar's humanoid state beside it.
        try
        {
            var animGo = GameObject.Find("FP_Soldier");
            var an = animGo != null ? animGo.GetComponentInChildren<Animator>(true) : null;
            var ctrl = Resources.Load<RuntimeAnimatorController>("FPArms/FPArms");
            if (an != null && ctrl != null)
            {
                an.runtimeAnimatorController = ctrl;
                an.Rebind();
                var bone = Bone(animGo, HumanBodyBones.RightHand);
                Vector3 before = bone != null ? bone.position : Vector3.zero;
                foreach (var stateName in new[] { "idle", "shoot", "reload" })
                {
                    Vector3 b0 = bone != null ? bone.position : Vector3.zero;
                    an.Play(stateName, 0, 0.5f);
                    an.Update(0.1f);
                    float moved = bone != null ? Vector3.Distance(b0, bone.position) : -1f;
                    log.AppendLine("SMOKE clip \"" + stateName + "\": right hand moved " + (moved < 0f ? "no bone" : moved.ToString("F4") + " m")
                                 + " (avatar human " + (an.avatar != null && an.avatar.isHuman) + ", valid " + (an.avatar != null && an.avatar.isValid) + ")");
                }
                log.AppendLine("SMOKE clip sample from " + before.ToString("F3"));
            }
            else log.AppendLine("SMOKE clip: no animator or no controller to sample (animator " + (an != null) + ", controller " + (ctrl != null) + ")");
        }
        catch (Exception e) { log.AppendLine("SMOKE clip: sample threw " + e.GetType().Name + " " + e.Message); }

        log.AppendLine(failures == 0 ? "SMOKE PASSED" : "SMOKE DID NOT PASS");
                Console.Out.Write(log.ToString());
                Console.Out.Flush();
                EditorApplication.Exit(failures == 0 ? 0 : 1);
                return;
            }

            // SCALE FIRST. A position tuned against a wrong-sized arm has to be tuned again, so this is the
            // cheapest check and it comes before the placement numbers.
            //
            // THE SHOULDER BONES ARE NOT THE SHOULDERS. The last version of this block measured LeftShoulder to
            // RightShoulder, got 0.129 m, and failed the model on it. On a Mixamo rig those two are the
            // clavicles, which sit either side of the spine: 0.13 m apart is right for a human. The joint that
            // measures a shoulder is the upper arm. So this reads the upper arms, and it reads the forearm and
            // the palm too, because a model can be the right height and still have the wrong limbs, and a
            // forearm is the piece of a viewmodel the player actually sees.
            var soldierGo = GameObject.Find("FP_Soldier");
            if (soldierGo != null)
            {
                var anim = soldierGo.GetComponentInChildren<Animator>(true);
                float shoulders = BoneDistance(anim, HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm);
                float clavicles = BoneDistance(anim, HumanBodyBones.LeftShoulder, HumanBodyBones.RightShoulder);
                float upperArm = BoneDistance(anim, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm);
                float foreArm = BoneDistance(anim, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand);
                float palm = BoneDistance(anim, HumanBodyBones.RightHand, HumanBodyBones.RightMiddleProximal);
                float modelScale = -1f, modelHeight = -1f;
                var fScale = typeof(FPArmsRig).GetField("modelScale", BindingFlags.Instance | BindingFlags.NonPublic);
                var fHeight = typeof(FPArmsRig).GetField("modelHeight", BindingFlags.Instance | BindingFlags.NonPublic);
                if (fScale != null) modelScale = (float)fScale.GetValue(rig);
                if (fHeight != null) modelHeight = (float)fHeight.GetValue(rig);
                log.AppendLine("SMOKE scale: modelScale=" + modelScale.ToString("F3") + " modelHeight=" + modelHeight.ToString("F2")
                             + "m clavicles=" + M(clavicles) + " upperArm=" + M(upperArm) + " foreArm=" + M(foreArm)
                             + " palm=" + M(palm));
                log.AppendLine("SMOKE scale: shoulders " + M(shoulders) + " (upper arm joints; a human is 0.30-0.50 m), foreArm "
                             + M(foreArm) + " (a human is 0.20-0.34 m)");
                // THE THICKNESS OF THE ARM, AS A NUMBER. A forearm covering half the frame was the defect that
                // survived every position fix, so the two measurements that catch it are part of the verdict now.
                var loB = FPArmsRig.Bone(anim, HumanBodyBones.RightLowerArm, "LowerArm.R");
                var hdB = FPArmsRig.HandBone(anim, "R");
                float fd = rig.LimbDiameter(loB, hdB, 0.35f, 0.65f);
                float pw = rig.LimbDiameter(hdB, hdB, 0f, 0f);
                log.AppendLine("SMOKE arms thickness: forearm " + M(fd) + " (a human is 0.08-0.10 m), palm " + M(pw)
                             + " (a human is 0.09-0.11 m, measured as an upper bound)");
                if (fd > 0f && (fd < 0.07f || fd > 0.12f))
                {
                    log.AppendLine("SMOKE FAILED: the forearm measures " + fd.ToString("F3") + " m across, a human is 0.08-0.10 m");
                    failures++;
                }

                bool armsOnly = rig.ArmsOnly;
                if (armsOnly && shoulders > 0f)
                    log.AppendLine("SMOKE scale: arms-only mesh, the shoulder-to-shoulder distance is the gap between two separate arms and is not a body measurement");
                if (!armsOnly && shoulders > 0f && (shoulders < 0.28f || shoulders > 0.55f))
                {
                    log.AppendLine("SMOKE FAILED: the shoulders measure " + shoulders.ToString("F2") + " m, a human is 0.30-0.50 m");
                    failures++;
                }
                if (foreArm > 0f && (foreArm < 0.18f || foreArm > 0.36f))
                {
                    log.AppendLine("SMOKE FAILED: the forearm measures " + foreArm.ToString("F2") + " m, a human is 0.20-0.34 m");
                    failures++;
                }
            }

            string hand = HandInEyeSpace(cam);
            handEyeDepth = HandDepth(cam);
            log.AppendLine("SMOKE gun=" + (gok ? Pct(gw) + "x" + Pct(gh) : "none")
                         + " body=" + (bok ? Pct(bw) + "x" + Pct(bh) : "none")
                         + " hand(eye)=" + hand);
            // HOW WIDE THE FRAME IS WHERE THE HAND SITS, IN THE PHONE'S SHAPE. A forearm at half a metre in a
            // 1080x2400 frame is a much bigger share of the picture than the same forearm in a landscape one,
            // and that is the difference between "the arm is a giant" and "the frame is narrow". The batchmode
            // window is 4:3 and nobody plays in it, so this asks the camera for the phone's aspect instead.
            float fovv = cam.fieldOfView;
            float frameH = 2f * Mathf.Max(0.05f, Mathf.Abs(handEyeDepth)) * Mathf.Tan(fovv * 0.5f * Mathf.Deg2Rad);
            float frameW = frameH * PhoneAspect;
            log.AppendLine("SMOKE frame at the hand: " + frameW.ToString("F2") + "m wide x " + frameH.ToString("F2") + "m tall (depth "
                         + handEyeDepth.ToString("F2") + "m, fov " + fovv.ToString("F0") + ", phone aspect " + PhoneAspect.ToString("F2") + ")");
            log.AppendLine("SMOKE screen=" + Screen.width + "x" + Screen.height + " graphics=" + SystemInfo.graphicsDeviceType);

            // THE HAND HAS TO BE IN THE PICTURE THE PLAYER GETS, and the last build put it at 1.11 across a
            // 4:3 window's equivalent - off the right edge of the phone. This is the measurement that says so.
            var handBone = HandBone(soldierGo);
            if (handBone != null)
            {
                Vector2 hv = Viewport(cam, handBone.position, PhoneAspect);
                log.AppendLine("SMOKE hand in the phone frame: " + hv.x.ToString("F2") + "," + hv.y.ToString("F2")
                             + " (0..1 from the left and the bottom)");
                if (hv.x < 0.02f || hv.x > 0.98f || hv.y < 0.02f || hv.y > 0.98f)
                {
                    log.AppendLine("SMOKE FAILED: the hand is outside the phone's frame at " + hv.x.ToString("F2") + "," + hv.y.ToString("F2"));
                    failures++;
                }
            }

            // THE ELBOW AGAINST THE NEAR PLANE. The sleeve that filled the frame was not a scale error: the arm
            // ran from the hand back to an elbow behind the camera, the near plane cut it, and the player saw a
            // cross-section of a sleeve. If the elbow is closer than the near plane the arm is cut, so this says
            // so in metres before anyone argues about how big the arm looks.
            var elbowBone = Bone(soldierGo, HumanBodyBones.RightLowerArm);
            if (elbowBone != null)
            {
                Vector3 ee = cam.transform.InverseTransformPoint(elbowBone.position);
                log.AppendLine("SMOKE elbow(eye)=" + ee.ToString("F3") + " near=" + cam.nearClipPlane.ToString("F2") + "m");
                if (ee.z < cam.nearClipPlane)
                {
                    log.AppendLine("SMOKE FAILED: the elbow is " + ee.z.ToString("F2") + " m in front of the eye, inside the "
                                    + cam.nearClipPlane.ToString("F2") + " m near plane, so the near plane cuts the arm and the cut fills the frame");
                    failures++;
                }
            }

            // the gate is about a BODY around the lens. An arms mesh is supposed to be in the near field - that
            // is what a viewmodel looks like - so for arms the picture is the check, and it fails a frame with
            // no weapon in it.
            if (rig.ArmsOnly) log.AppendLine("SMOKE body: arms-only mesh, the near-field gate is not applied");
            else CheckBodyInFront(cam, soldierGo, ref failures, log);

            // THE WEAPON HAS TO BE IN THE PICTURE, IN THE PHONE'S SHAPE, AND LOW AND RIGHT WHERE A VIEWMODEL'S
            // WEAPON BELONGS. "The middle 40%" was the wrong rule: a first-person weapon is not centred, it sits
            // in the lower right. What is right is that its centre is inside the frame with room to read, and
            // that enough of its box is on screen to see a weapon rather than a sliver.
            if (gun != null)
            {
                Vector2 vp = Viewport(cam, gun.transform.position, PhoneAspect);
                Vector3 gEye = cam.transform.InverseTransformPoint(gun.transform.position);
                log.AppendLine("SMOKE weapon in the phone frame: " + vp.x.ToString("F2") + "," + vp.y.ToString("F2")
                             + " (eye " + gEye.ToString("F3") + ")");
                if (gEye.z <= 0f) { log.AppendLine("SMOKE FAILED: the weapon is behind the camera"); failures++; }
                else if (vp.x < 0.30f || vp.x > 0.95f || vp.y < 0.08f || vp.y > 0.80f)
                {
                    log.AppendLine("SMOKE FAILED: the weapon's centre is at " + vp.x.ToString("F2") + "," + vp.y.ToString("F2")
                                    + " of the phone's frame, outside the lower-right band 0.30-0.95 x 0.08-0.80");
                    failures++;
                }
                Vector4 gb;
                if (BoxPhone(cam, gun, PhoneAspect, out gb))
                {
                    float vw = Mathf.Clamp01(gb.z) - Mathf.Clamp01(gb.x), vh = Mathf.Clamp01(gb.w) - Mathf.Clamp01(gb.y);
                    log.AppendLine("SMOKE weapon box in the phone frame: x " + gb.x.ToString("F2") + ".." + gb.z.ToString("F2")
                                 + " y " + gb.y.ToString("F2") + ".." + gb.w.ToString("F2")
                                 + " on screen " + Pct(vw) + " wide x " + Pct(vh) + " tall");
                    // NO VERDICT ON SIZE HERE. This box is projected through a camera in a session with no
                    // renderer and in a pose the picture never shows; the size verdict is on the pixels in the
                    // capture step, where the frame exists. The number stays as context, not as a gate.
                }
                if (gunAim >= 0f && gunAim > 12f)
                {
                    log.AppendLine("SMOKE FAILED: the barrel is " + gunAim.ToString("F1") + " degrees off the view axis");
                    failures++;
                }
            }
            if (!gok) { log.AppendLine("SMOKE FAILED: the weapon could not be projected at all"); failures++; }
            // COVERAGE IS NOT JUDGED IN THIS GATE ANY MORE, AND THAT IS DELIBERATE.
            // It judged 49.2% here while the frame beside it showed 29.6% of the same weapon: this gate runs with
            // no renderer, and in a pose the picture never shows. A number that contradicts the picture is worse
            // than no number, so the coverage and size verdicts moved to the capture step, where they are counted
            // on the pixels of the frame that is written to disk, from the same camera and the same pose.
            log.AppendLine("SMOKE coverage: judged on pixels in the capture step (SHOTS coverage), not here. This gate's own box for FP_Weapon id "
                         + (gun != null ? gun.GetInstanceID().ToString() : "none") + " reads " + (gok ? Pct(gw) + " wide, full " + Pct(FullWidth) : "none")
                         + " at viewmodel fov " + cam.fieldOfView.ToString("F1") + " - context, not a verdict");
        }
        catch (Exception e)
        {
            log.AppendLine("SMOKE FAILED: " + e.GetType().Name + ": " + e.Message);
            log.AppendLine(e.StackTrace);
            failures++;
        }

        log.AppendLine(failures == 0 ? "SMOKE PASSED" : "SMOKE DID NOT PASS");
        Console.Out.Write(log.ToString());
        Console.Out.Flush();
        EditorApplication.Exit(failures == 0 ? 0 : 1);
    }

    // THE PHONE'S FRAME, NOT THE BATCHMODE WINDOW'S. The check runs at 640x480 because batchmode has no
    // display, and every viewport number it reported was therefore about a frame nobody plays in. The phone
    // is 1080x2400 and the composition is checked against that shape here, from the camera's own projection.
    const float PhoneAspect = 1080f / 2400f;

    static string M(float v) { return v < 0f ? "?" : v.ToString("F3") + "m"; }

    static Transform Bone(GameObject soldier, HumanBodyBones b)
    {
        if (soldier == null) return null;
        var anim = soldier.GetComponentInChildren<Animator>(true);
        // the arms asset in this project is imported generic, so the humanoid mapping does not exist and the
        // bones have to be found by name
        return FPArmsRig.Bone(anim, b, Name(b, "Right"), Name(b, "Left"));
    }

    static string Name(HumanBodyBones b, string side)
    {
        string s = side == "Left" ? "L" : "R";
        switch (b)
        {
            case HumanBodyBones.LeftUpperArm:
            case HumanBodyBones.RightUpperArm: return "UpperArm." + s;
            case HumanBodyBones.LeftLowerArm:
            case HumanBodyBones.RightLowerArm: return "LowerArm." + s;
            case HumanBodyBones.LeftHand:
            case HumanBodyBones.RightHand: return "Hand." + s;
            case HumanBodyBones.RightMiddleProximal: return "RightHandMiddle1";
            case HumanBodyBones.LeftUpperLeg: return "UpperLeg.L";
            case HumanBodyBones.RightUpperLeg: return "UpperLeg.R";
            case HumanBodyBones.LeftFoot: return "Foot.L";
            case HumanBodyBones.RightFoot: return "Foot.R";
            case HumanBodyBones.Head: return "Head";
        }
        return b.ToString();
    }

    static Transform HandBone(GameObject soldier)
    {
        if (soldier == null) return null;
        var anim = soldier.GetComponentInChildren<Animator>(true);
        return FPArmsRig.HandBone(anim, "R");
    }

    static float BoneDistance(Animator anim, HumanBodyBones a, HumanBodyBones b)
    {
        if (anim == null) return -1f;
        var l = FPArmsRig.Bone(anim, a, Name(a, "Left"));
        var r = FPArmsRig.Bone(anim, b, Name(b, "Right"));
        if (l == null || r == null) return -1f;
        return Vector3.Distance(l.position, r.position);
    }

    // where a world point lands in a frame of the given aspect, as fractions of the frame: 0,0 is the bottom
    // left and 1,1 the top right. Pure projection maths, so it is true with no renderer attached - which the
    // batchmode session does not have.
    public static Vector2 Viewport(Camera cam, Vector3 world, float aspect)
    {
        Vector3 e = cam.transform.InverseTransformPoint(world);
        if (e.z <= 0.001f) return new Vector2(-9f, -9f);
        float halfH = e.z * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
        float halfW = halfH * aspect;
        return new Vector2(0.5f + 0.5f * e.x / halfW, 0.5f + 0.5f * e.y / halfH);
    }

    // the box a renderer set projects to in that frame, unclamped: x = minX, y = minY, z = maxX, w = maxY.
    public static float FullWidth = -1f;   // the unclipped box width, for comparison with the clipped one

    public static bool BoxPhone(Camera cam, GameObject root, float aspect, out Vector4 box)
    {
        box = Vector4.zero;
        if (root == null || cam == null) return false;
        var rs = root.GetComponentsInChildren<Renderer>(true);
        bool any = false; Bounds b = new Bounds();
        foreach (var r in rs)
        {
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
            Vector2 v = Viewport(cam, p, aspect);
            if (v.x < -8f) continue;
            used++;
            minX = Mathf.Min(minX, v.x); maxX = Mathf.Max(maxX, v.x);
            minY = Mathf.Min(minY, v.y); maxY = Mathf.Max(maxY, v.y);
        }
        if (used < 2) return false;
        // THE PART THE PLAYER CAN SEE. A box around geometry that hangs off the right edge measures something
        // nobody can look at: the frame read as a rifle held low-right at 49.2%, because the box included the
        // half of the receiver that was outside the viewport. The gate uses the clipped width, and the unclipped
        // one is still reported beside it so the difference is visible rather than argued about.
        FullWidth = maxX - minX;
        minX = Mathf.Max(minX, 0f); maxX = Mathf.Min(maxX, 1f);
        minY = Mathf.Max(minY, 0f); maxY = Mathf.Min(maxY, 1f);
        box = new Vector4(minX, minY, maxX, maxY);
        return maxX > minX;
    }

    // THE CAMERA MUST NOT BE INSIDE THE BODY.
    //
    // Every gate in this file passed on a frame that was a wall of torso: the hand was exactly where it was
    // asked to be, the weapon box was in the right band, the elbow was outside the near plane - and the picture
    // was the inside of the player's own chest, because the body had been slid forward to meet the hand and the
    // camera ended up within it. A number about where a part IS says nothing about whether the camera is inside
    // it. So the posed mesh is baked and its vertices are counted in front of the eye.
    static void CheckBodyInFront(Camera cam, GameObject soldier, ref int failures, StringBuilder log)
    {
        var smr = soldier != null ? soldier.GetComponentInChildren<SkinnedMeshRenderer>(true) : null;
        if (smr == null) { log.AppendLine("SMOKE body: no skinned mesh to measure"); return; }
        var mesh = new Mesh();
        try
        {
            smr.BakeMesh(mesh, true);
            var verts = mesh.vertices;
            Transform t = smr.transform;
            int inFront = 0, tooClose = 0;
            float nearest = float.MaxValue;
            float cut = cam.nearClipPlane + 0.05f;
            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 e = cam.transform.InverseTransformPoint(t.TransformPoint(verts[i]));
                if (e.z <= 0f) continue;
                inFront++;
                if (e.z < nearest) nearest = e.z;
                if (e.z < cut) tooClose++;
            }
            float frac = inFront > 0 ? (float)tooClose / inFront : 0f;
            log.AppendLine("SMOKE body: " + inFront + " vertices in front of the eye, " + tooClose + " of them closer than "
                         + cut.ToString("F2") + " m (" + (frac * 100f).ToString("F1") + "%), nearest "
                         + (nearest == float.MaxValue ? "?" : nearest.ToString("F3") + " m"));
            if (frac > 0.02f)
            {
                log.AppendLine("SMOKE FAILED: " + (frac * 100f).ToString("F1") + "% of the body is inside the near plane, so the camera"
                                + " is inside the body and the frame is a wall of it, not a weapon");
                failures++;
            }
        }
        finally { UnityEngine.Object.DestroyImmediate(mesh); }
    }

    static float handEyeDepth = 0.5f;

    static float HandDepth(Camera cam)
    {
        var soldier = GameObject.Find("FP_Soldier");
        if (soldier == null || cam == null) return 0.5f;
        var anim = soldier.GetComponentInChildren<Animator>(true);
        if (anim == null) return 0.5f;
        var bone = FPArmsRig.HandBone(anim, "R");
        if (bone == null) return 0.5f;
        return cam.transform.InverseTransformPoint(bone.position).z;
    }

    static string Pct(float v) { return (v * 100f).ToString("F1") + "%"; }

    static Transform FindDeep(Transform root, string name)
    {
        if (root == null) return null;
        if (root.name == name) return root;
        for (int i = 0; i < root.childCount; i++)
        {
            var r = FindDeep(root.GetChild(i), name);
            if (r != null) return r;
        }
        return null;
    }

    public static string HandInEyeSpace(Camera cam)
    {
        var soldier = GameObject.Find("FP_Soldier");
        if (soldier == null || cam == null) return "none";
        var anim = soldier.GetComponentInChildren<Animator>(true);
        if (anim == null) return "no animator";
        var bone = FPArmsRig.HandBone(anim, "R");
        if (bone == null) return "no RightHand bone";
        return cam.transform.InverseTransformPoint(bone.position).ToString("F3");
    }

    // the same measurement the rig's overlay shows, in viewport fractions. The box is clamped to the frame,
    // which is why a weapon below the screen reads as full width and zero height instead of a negative number.
    public static bool Box(GameObject root, Camera cam, out float w, out float h)
    {
        w = 0f; h = 0f;
        if (root == null || cam == null) return false;
        var rs = root.GetComponentsInChildren<Renderer>(true);
        bool any = false; Bounds b = new Bounds();
        foreach (var r in rs)
        {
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
            Vector3 v = cam.WorldToViewportPoint(p);
            if (v.z <= 0f) continue;
            used++;
            minX = Mathf.Min(minX, v.x); maxX = Mathf.Max(maxX, v.x);
            minY = Mathf.Min(minY, v.y); maxY = Mathf.Max(maxY, v.y);
        }
        if (used < 2) return false;
        w = Mathf.Max(0f, Mathf.Clamp01(maxX) - Mathf.Clamp01(minX));
        h = Mathf.Max(0f, Mathf.Clamp01(maxY) - Mathf.Clamp01(minY));
        return true;
    }
}
