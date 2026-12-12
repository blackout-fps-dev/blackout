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
    const float MinViewport = 0.10f;   // the weapon has to cover at least a tenth of the frame either way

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
                Vector3 barrel = gun.transform.forward;
                var muzzleT = FindDeep(gun.transform, "Socket_Muzzle");
                var gripT = FindDeep(gun.transform, "Socket_Grip");
                if (muzzleT != null && gripT != null) barrel = (muzzleT.position - gripT.position).normalized;
                gunAim = Vector3.Angle(barrel, cam.transform.forward);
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

            // SCALE FIRST. A position tuned against a wrong-sized arm has to be tuned again, so this is the
            // cheapest check and it comes before the placement numbers. The soldier is normalised to a human
            // height by the rig, so what has to be true is: the model measures about 1.8 m, the shoulders are
            // about 0.4 m apart, and the frame at the hand's depth is wide enough to hold a forearm.
            var soldierGo = GameObject.Find("FP_Soldier");
            if (soldierGo != null)
            {
                var anim = soldierGo.GetComponentInChildren<Animator>(true);
                float shoulder = -1f;
                if (anim != null)
                {
                    var l = anim.GetBoneTransform(HumanBodyBones.LeftShoulder) ?? anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                    var r = anim.GetBoneTransform(HumanBodyBones.RightShoulder) ?? anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
                    if (l != null && r != null) shoulder = Vector3.Distance(l.position, r.position);
                }
                float modelScale = -1f, modelHeight = -1f;
                var fScale = typeof(FPArmsRig).GetField("modelScale", BindingFlags.Instance | BindingFlags.NonPublic);
                var fHeight = typeof(FPArmsRig).GetField("modelHeight", BindingFlags.Instance | BindingFlags.NonPublic);
                if (fScale != null) modelScale = (float)fScale.GetValue(rig);
                if (fHeight != null) modelHeight = (float)fHeight.GetValue(rig);
                log.AppendLine("SMOKE scale: modelScale=" + modelScale.ToString("F3") + " modelHeight=" + modelHeight.ToString("F2")
                             + "m shoulders=" + (shoulder < 0f ? "?" : shoulder.ToString("F3") + "m"));
                if (shoulder > 0f && (shoulder < 0.25f || shoulder > 0.60f))
                {
                    log.AppendLine("SMOKE FAILED: the shoulders measure " + shoulder.ToString("F2") + " m, a human is 0.30-0.50 m");
                    failures++;
                }
            }

            string hand = HandInEyeSpace(cam);
            handEyeDepth = HandDepth(cam);
            log.AppendLine("SMOKE gun=" + (gok ? Pct(gw) + "x" + Pct(gh) : "none")
                         + " body=" + (bok ? Pct(bw) + "x" + Pct(bh) : "none")
                         + " hand(eye)=" + hand);
            // how wide the frame is where the hand sits: a forearm at 0.5 m in a 1080x2400 portrait frame is a
            // much bigger share of the picture than the same forearm in a landscape one, and that is the
            // difference between "the arm is a giant" and "the frame is narrow".
            float fovv = cam.fieldOfView;
            float frameH = 2f * Mathf.Max(0.05f, Mathf.Abs(handEyeDepth)) * Mathf.Tan(fovv * 0.5f * Mathf.Deg2Rad);
            float frameW = frameH * ((float)Screen.width / Mathf.Max(1, Screen.height));
            log.AppendLine("SMOKE frame at the hand: " + frameW.ToString("F2") + "m wide x " + frameH.ToString("F2") + "m tall (depth "
                         + handEyeDepth.ToString("F2") + "m, fov " + fovv.ToString("F0") + ")");
            log.AppendLine("SMOKE screen=" + Screen.width + "x" + Screen.height + " graphics=" + SystemInfo.graphicsDeviceType);

            // the weapon has to be IN the middle of the frame, not merely touching it
            if (gun != null)
            {
                Vector3 vp = cam.WorldToViewportPoint(gun.transform.position);
                if (vp.z <= 0f) { log.AppendLine("SMOKE FAILED: the weapon is behind the camera"); failures++; }
                else if (Mathf.Abs(vp.x - 0.5f) > 0.20f || Mathf.Abs(vp.y - 0.5f) > 0.20f)
                {
                    log.AppendLine("SMOKE FAILED: the weapon's centre is at " + vp.x.ToString("F2") + "," + vp.y.ToString("F2")
                                    + " of the frame, outside the middle 40%");
                    failures++;
                }
                if (gunAim >= 0f && gunAim > 12f)
                {
                    log.AppendLine("SMOKE FAILED: the barrel is " + gunAim.ToString("F1") + " degrees off the view axis");
                    failures++;
                }
            }
            if (!gok) { log.AppendLine("SMOKE FAILED: the weapon could not be projected at all"); failures++; }
            else if (gh < MinViewport) { log.AppendLine("SMOKE FAILED: the weapon box is " + Pct(gh) + " of the frame height, under " + Pct(MinViewport)); failures++; }
            else if (gw < MinViewport) { log.AppendLine("SMOKE FAILED: the weapon box is " + Pct(gw) + " of the frame width, under " + Pct(MinViewport)); failures++; }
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

    static float handEyeDepth = 0.5f;

    static float HandDepth(Camera cam)
    {
        var soldier = GameObject.Find("FP_Soldier");
        if (soldier == null || cam == null) return 0.5f;
        var anim = soldier.GetComponentInChildren<Animator>(true);
        if (anim == null) return 0.5f;
        var bone = anim.GetBoneTransform(HumanBodyBones.RightHand);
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
        var bone = anim.GetBoneTransform(HumanBodyBones.RightHand);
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
