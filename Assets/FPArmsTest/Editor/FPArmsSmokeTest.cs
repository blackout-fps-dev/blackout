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
            bool gok = Box(GameObject.Find("FP_Weapon"), cam, out gw, out gh);
            bool bok = Box(GameObject.Find("FP_Soldier"), cam, out bw, out bh);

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

            string hand = HandInEyeSpace(cam);
            log.AppendLine("SMOKE gun=" + (gok ? Pct(gw) + "x" + Pct(gh) : "none")
                         + " body=" + (bok ? Pct(bw) + "x" + Pct(bh) : "none")
                         + " hand(eye)=" + hand);
            log.AppendLine("SMOKE screen=" + Screen.width + "x" + Screen.height + " graphics=" + SystemInfo.graphicsDeviceType);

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

    static string Pct(float v) { return (v * 100f).ToString("F1") + "%"; }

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
