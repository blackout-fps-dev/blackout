using System.Collections.Generic;
using UnityEngine;

// Manual retarget of the Mixamo rifle clips onto the AK74M arms rig.
//
// The viewmodel rig is Generic: arms, a rifle and a camera bone, and no hips, spine or legs, so Unity's
// humanoid retarget cannot touch it at all (retargeting is humanoid to humanoid only). Each clip is
// sampled on a hidden copy of the soldier, which carries the same mixamorig skeleton the clips were
// authored on, and the delta from that bone's rest pose is copied onto this rig.
//
// Two groups are driven:
//  - the torso above the arms (Hips, Spine, Spine1, Spine2, Neck, Shoulder), onto a chain of empty
//    nodes HandsRig puts above each arm, so the sway the clips were authored with reaches the arms
//    instead of being dropped;
//  - the arm itself (Arm, ForeArm, Hand) on both sides.
// Delta, not absolute: the rest poses differ between the two skeletons, and copying absolutes folds the
// hand at the wrist. Rotation only, never translation, so the clips being authored in centimetres and
// this rig being in metres does not matter.
public class HandsRetarget
{
    static readonly string[] ArmSrc = { "LeftArm", "LeftForeArm", "LeftHand", "RightArm", "RightForeArm", "RightHand" };
    static readonly string[] ArmDst = { "UpArm_L", "Forearm_L", "Hand_L", "UpArm_R", "Forearm_R", "Hand_R" };
    static readonly string[] TorsoSrc = { "Hips", "Spine", "Spine1", "Spine2", "Neck", "LeftShoulder", "RightShoulder" };
    // THE ONE NUMBER BOTH SIDES READ. HandsRig builds the chain that carries this pose and this class
    // consumes it, and the two were written against different counts - the chain made six nodes and this
    // asks for seven - so the length test failed and the entire arm animation was switched off with
    // "arm retarget OFF, the torso chain is missing". The builder now takes its count from here.
    public static int TorsoCount { get { return TorsoSrc.Length; } }

    GameObject sampler;
    Transform[] armSrc, armDst, torsoL, torsoR, torsoSrc;
    Quaternion[] armSrcRest, armDstRest, torsoSrcRest;
    AnimationClip idle, walk, run, reload, fire;
    float tIdle, tWalk, tRun, tReload, tFire, fireLeft;
    Quaternion[] acc, tAcc;
    public bool ok;
    public string why = "not built";
    // What the clip load actually found. The steps file prints ClipsLine as it stands, so the count on the
    // phone is the count that came back, not the count that was asked for, and a constructor that stopped
    // before the load says so instead of reporting zero clips found.
    public int ClipsLoaded;
    bool clipsTried;
    string clipSource = "none";

    public string ClipsLine
    {
        get
        {
            if (!clipsTried) return "HANDS: retarget clips not loaded, stopped before the clip load: " + why;
            return "HANDS: retarget clips " + ClipsLoaded + "/5 from " + clipSource + " (" + ClipNames() + ")";
        }
    }

    public HandsRetarget(Transform rigRoot, Transform[] armTargets, Transform[] torsoChainL, Transform[] torsoChainR)
    {
        if (armTargets == null || armTargets.Length != ArmDst.Length) { why = "arm targets missing"; return; }
        // the sampler: the one model in Resources that carries the mixamorig skeleton the clips name
        var proto = Resources.Load<GameObject>("Models/Soldier/swat_guy_clean");
        if (proto == null) { why = "no soldier model in Resources to sample the clips on"; return; }
        sampler = Object.Instantiate(proto);
        sampler.name = "HandsSampler";
        sampler.transform.position = new Vector3(0f, -5000f, 0f);
        foreach (var r in sampler.GetComponentsInChildren<Renderer>()) r.enabled = false;
        var an = sampler.GetComponent<Animator>();
        if (an != null) an.enabled = false;

        armSrc = new Transform[ArmSrc.Length];
        armDst = armTargets;
        armSrcRest = new Quaternion[ArmSrc.Length];
        armDstRest = new Quaternion[ArmSrc.Length];
        for (int i = 0; i < ArmSrc.Length; i++)
        {
            armSrc[i] = Find(sampler.transform, ArmSrc[i]);
            if (armSrc[i] == null) { why = "the sampler has no bone matching " + ArmSrc[i]; return; }
            armSrcRest[i] = armSrc[i].localRotation;
            armDstRest[i] = armDst[i].localRotation;
        }
        // the torso chain is built by HandsRig with identity transforms, so its rest is identity and the
        // clip's own delta is applied as is
        torsoL = torsoChainL;
        torsoR = torsoChainR;
        if (torsoL == null || torsoR == null || torsoL.Length != TorsoSrc.Length || torsoR.Length != TorsoSrc.Length)
        {
            // THE NUMBERS, NOT JUST THE VERDICT. "the torso chain is missing" cost a whole build: the chain
            // was built with six nodes and this asks for seven, and the line did not say so.
            why = "the torso chain is " + (torsoL == null ? "null" : torsoL.Length.ToString())
                + "/" + (torsoR == null ? "null" : torsoR.Length.ToString())
                + " nodes, the retarget needs " + TorsoSrc.Length;
            return;
        }
        torsoSrc = new Transform[TorsoSrc.Length];
        torsoSrcRest = new Quaternion[TorsoSrc.Length];
        for (int i = 0; i < TorsoSrc.Length; i++)
        {
            var t = Exact(sampler.transform, "mixamorig:" + TorsoSrc[i]);
            if (t == null)
            {
                // WHAT IT LOOKED FOR AND WHAT IS THERE. A name that misses is only fixable if the next log
                // carries the names the sampler actually has.
                why = "the sampler has no bone named mixamorig:" + TorsoSrc[i] + " (sampler has: " + BoneNames(sampler.transform, 24) + ")";
                return;
            }
            torsoSrc[i] = t;
            torsoSrcRest[i] = t.localRotation;
        }

        clipsTried = true;
        idle = Clip("fp_rifle_idle");
        walk = Clip("fp_rifle_walk");
        run = Clip("fp_rifle_run");
        reload = Clip("fp_rifle_reload");
        fire = Clip("fp_rifle_fire");
        ClipsLoaded = (idle != null ? 1 : 0) + (walk != null ? 1 : 0) + (run != null ? 1 : 0)
                    + (reload != null ? 1 : 0) + (fire != null ? 1 : 0);
        if (idle == null) { why = "fp_rifle_idle is not in Resources/" + ClipDir + " or Resources/Mixamo"; return; }
        // A clip whose bone paths do not match the sampler binds nothing and leaves every bone at its rest
        // pose, which would look exactly like the retarget quietly doing nothing. Sample it twice and make
        // sure the arm actually moves before switching it on.
        idle.SampleAnimation(sampler, 0f);
        Quaternion a0 = armSrc[0].localRotation;
        idle.SampleAnimation(sampler, Mathf.Max(0.02f, idle.length * 0.5f));
        float moved = Quaternion.Angle(a0, armSrc[0].localRotation);
        if (moved < 0.5f) { why = "fp_rifle_idle binds nothing on the sampler, arm moved " + moved.ToString("F2") + " deg"; return; }
        idle.SampleAnimation(sampler, 0f);

        acc = new Quaternion[ArmSrc.Length];
        tAcc = new Quaternion[TorsoSrc.Length];
        ok = true;
        why = "ok";
        Debug.Log("HANDS: retarget on, clips idle=" + Len(idle) + " walk=" + Len(walk) + " run=" + Len(run)
            + " reload=" + Len(reload) + " fire=" + Len(fire) + ", torso chain " + torsoL.Length + " nodes per side");
    }

    // one shot, restarted on every round so a burst keeps snapping
    public void Fire()
    {
        if (fire != null) fireLeft = fire.length;
    }

    static string Len(AnimationClip c) { return c == null ? "none" : c.length.ToString("F2") + "s"; }

    // The takes live inside the fbx, and Resources does not hand out a model's sub-assets at run time, so
    // asking for them straight out of Mixamo came back empty and the arms sat in bind pose. The build now
    // writes each take into its own .anim under Mixamo/anim (BuildScript.ExtractMixamoClips) and that
    // folder is what gets loaded. The fbx folder is still tried as a fallback, so a build that skipped the
    // editor step plays the old way instead of losing the arms, and clipSource says which one answered.
    const string ClipDir = "Mixamo/anim";

    // by the name the clip carries (Unity may prefix a take with the file name, as file|take)
    AnimationClip Clip(string want)
    {
        var c = Find(want, ClipDir);
        if (c != null) { if (clipSource == "none") clipSource = ClipDir; return c; }
        c = Find(want, "Mixamo");
        if (c != null) { if (clipSource == "none") clipSource = "Mixamo fbx (build step did not run)"; return c; }
        return null;
    }

    static AnimationClip Find(string want, string dir)
    {
        var all = Resources.LoadAll<AnimationClip>(dir);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] == null) continue;
            string n = all[i].name;
            if (n == want || n.EndsWith("|" + want) || n.StartsWith(want)) return all[i];
        }
        return null;
    }

    string ClipNames()
    {
        var s = new List<string>();
        if (idle != null) s.Add("idle");
        if (walk != null) s.Add("walk");
        if (run != null) s.Add("run");
        if (reload != null) s.Add("reload");
        if (fire != null) s.Add("fire");
        return s.Count == 0 ? "none" : string.Join(",", s.ToArray());
    }

    static Transform Find(Transform t, string token)
    {
        if (t.name.Contains(token)) return t;
        for (int i = 0; i < t.childCount; i++)
        {
            var r = Find(t.GetChild(i), token);
            if (r != null) return r;
        }
        return null;
    }

    // the first names on the sampler, for the log line above
    static string BoneNames(Transform root, int max)
    {
        var sb = new System.Text.StringBuilder();
        var all = root.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < all.Length && i < max; i++)
        {
            if (sb.Length > 0) sb.Append(", ");
            sb.Append(all[i].name);
        }
        if (all.Length > max) sb.Append(", ... " + all.Length + " nodes");
        return sb.ToString();
    }

    static Transform Exact(Transform t, string name)
    {
        if (t.name == name) return t;
        for (int i = 0; i < t.childCount; i++)
        {
            var r = Exact(t.GetChild(i), name);
            if (r != null) return r;
        }
        return null;
    }

    // idleW / walkW / runW are the blend weights, reload01 is how far through a reload we are (-1 when
    // not reloading). Weights are normalised, so a walk and a run at the same time is a real blend.
    public void Tick(float dt, float idleW, float walkW, float runW, float reload01)
    {
        if (!ok) return;
        float total = 0f;
        if (reload01 >= 0f && reload != null)
        {
            tReload = Mathf.Clamp01(reload01) * reload.length;
            Add(reload, tReload, 1f, ref total);
        }
        else
        {
            Add(idle, Ref(ref tIdle, dt, idle), idleW, ref total);
            Add(walk, Ref(ref tWalk, dt, walk), walkW, ref total);
            Add(run, Ref(ref tRun, dt, run), runW, ref total);
            if (total <= 0f) Add(idle, Ref(ref tIdle, dt, idle), 1f, ref total);   // never leave the arms unposed
        }
        // a shot rides on top of whatever the arms are doing, at a weight that wins but does not snap
        if (fireLeft > 0f && fire != null)
        {
            fireLeft -= dt;
            tFire = Mathf.Clamp(fire.length - fireLeft, 0f, fire.length);
            Add(fire, tFire, 0.85f, ref total);
        }
        if (total <= 0f) return;
        for (int i = 0; i < armDst.Length; i++)
            if (armDst[i] != null) armDst[i].localRotation = armDstRest[i] * (Quaternion.Inverse(armSrcRest[i]) * acc[i]);
        for (int i = 0; i < TorsoSrc.Length; i++)
        {
            Quaternion d = Quaternion.Inverse(torsoSrcRest[i]) * tAcc[i];
            if (torsoL[i] != null) torsoL[i].localRotation = d;
            if (torsoR[i] != null) torsoR[i].localRotation = d;
        }
    }

    static float Ref(ref float t, float dt, AnimationClip c)
    {
        if (c == null) return 0f;
        t = Mathf.Repeat(t + dt, Mathf.Max(0.01f, c.length));
        return t;
    }

    void Add(AnimationClip c, float t, float w, ref float total)
    {
        if (c == null || w <= 0.001f) return;
        c.SampleAnimation(sampler, t);
        float nw = total + w;
        for (int i = 0; i < armSrc.Length; i++)
        {
            Quaternion q = armSrc[i].localRotation;
            acc[i] = total <= 0f ? q : Quaternion.Slerp(acc[i], q, w / nw);
        }
        for (int i = 0; i < TorsoSrc.Length; i++)
        {
            Quaternion q = torsoSrc[i].localRotation;
            tAcc[i] = total <= 0f ? q : Quaternion.Slerp(tAcc[i], q, w / nw);
        }
        total = nw;
    }
}
