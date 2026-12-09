using System.Collections.Generic;
using UnityEngine;

// Manual retarget of the Mixamo rifle clips onto the AK74M arms rig.
//
// The viewmodel rig is Generic: it has arms, a rifle and a camera bone, and no hips, spine or legs, so
// Unity's humanoid retarget cannot touch it at all (retargeting is humanoid to humanoid only). Instead
// each clip is sampled on a hidden copy of the soldier, which carries the same mixamorig skeleton the
// clips were authored on, and the delta from that bone's rest pose is copied onto the six arm bones.
// Delta, not absolute: the rest poses differ between the two skeletons, and copying absolutes folds the
// hand at the wrist.
//
// The rifle group is a sibling of the hands in this rig (PBody_058 < Root_01, Hand_R_037 < Root_01), so
// it used to stay put while the hand moved. HandsRig parents it to the right hand once, keeping the
// world transform, so the weapon follows the hand the way a held rifle does.
public class HandsRetarget
{
    static readonly string[] SrcNames = { "LeftArm", "LeftForeArm", "LeftHand", "RightArm", "RightForeArm", "RightHand" };
    static readonly string[] DstNames = { "UpArm_L", "Forearm_L", "Hand_L", "UpArm_R", "Forearm_R", "Hand_R" };

    GameObject sampler;
    Transform[] src, dst;
    Quaternion[] srcRest, dstRest;
    AnimationClip idle, walk, run, reload, fire;
    float tIdle, tWalk, tRun, tReload, tFire, fireLeft;
    Quaternion[] acc;
    public bool ok;
    public string why = "not built";

    public HandsRetarget(Transform rigRoot, Transform[] targets)
    {
        if (rigRoot == null || targets == null || targets.Length != DstNames.Length) { why = "no targets"; return; }
        // the sampler: the one model in Resources that carries the mixamorig skeleton the clips name
        var proto = Resources.Load<GameObject>("Models/Soldier/swat_guy_clean");
        if (proto == null) { why = "no soldier model in Resources to sample the clips on"; return; }
        sampler = Object.Instantiate(proto);
        sampler.name = "HandsSampler";
        sampler.transform.position = new Vector3(0f, -5000f, 0f);
        foreach (var r in sampler.GetComponentsInChildren<Renderer>()) r.enabled = false;
        var an = sampler.GetComponent<Animator>();
        if (an != null) an.enabled = false;

        src = new Transform[SrcNames.Length];
        dst = targets;
        srcRest = new Quaternion[SrcNames.Length];
        dstRest = new Quaternion[SrcNames.Length];
        for (int i = 0; i < SrcNames.Length; i++)
        {
            src[i] = Find(sampler.transform, SrcNames[i]);
            if (src[i] == null) { why = "the sampler has no bone matching " + SrcNames[i]; return; }
            srcRest[i] = src[i].localRotation;
            dstRest[i] = dst[i].localRotation;
        }

        idle = Clip("fp_rifle_idle");
        walk = Clip("fp_rifle_walk");
        run = Clip("fp_rifle_run");
        reload = Clip("fp_rifle_reload");
        fire = Clip("fp_rifle_fire");
        if (idle == null) { why = "fp_rifle_idle is not in Resources/Mixamo"; return; }
        // A clip whose bone paths do not match the sampler binds nothing and leaves every bone at its rest
        // pose, which would look exactly like the retarget quietly doing nothing. Sample it twice and make
        // sure the arm actually moves before switching it on.
        idle.SampleAnimation(sampler, 0f);
        Quaternion a0 = src[0].localRotation;
        idle.SampleAnimation(sampler, Mathf.Max(0.02f, idle.length * 0.5f));
        float moved = Quaternion.Angle(a0, src[0].localRotation);
        if (moved < 0.5f) { why = "fp_rifle_idle binds nothing on the sampler, arm moved " + moved.ToString("F2") + " deg"; return; }
        idle.SampleAnimation(sampler, 0f);
        acc = new Quaternion[SrcNames.Length];
        ok = true;
        why = "ok";
        Debug.Log("HANDS: retarget on, clips idle=" + Len(idle) + " walk=" + Len(walk) + " run=" + Len(run)
            + " reload=" + Len(reload) + " fire=" + Len(fire));
    }

    // one shot, restarted on every round so a burst keeps snapping
    public void Fire()
    {
        if (fire != null) fireLeft = fire.length;
    }

    static string Len(AnimationClip c) { return c == null ? "none" : c.length.ToString("F2") + "s"; }

    // the clip library, by the name the fbx gives the clip (Unity may prefix it with the file name)
    static AnimationClip Clip(string want)
    {
        var all = Resources.LoadAll<AnimationClip>("Mixamo");
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] == null) continue;
            string n = all[i].name;
            if (n == want || n.EndsWith("|" + want) || n.StartsWith(want)) return all[i];
        }
        return null;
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
        for (int i = 0; i < dst.Length; i++)
            if (dst[i] != null) dst[i].localRotation = dstRest[i] * (Quaternion.Inverse(srcRest[i]) * acc[i]);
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
        for (int i = 0; i < src.Length; i++)
        {
            Quaternion q = src[i].localRotation;
            acc[i] = total <= 0f ? q : Quaternion.Slerp(acc[i], q, w / nw);
        }
        total = nw;
    }
}
