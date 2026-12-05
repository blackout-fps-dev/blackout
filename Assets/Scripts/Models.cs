using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

// Real 3D models (CC0, Quaternius): loaded from Resources, measured and oriented at runtime.
public static class Models
{
    public static List<Vector3> Verts(Transform inst, Transform space)
    {
        var l = new List<Vector3>();
        foreach (var mf in inst.GetComponentsInChildren<MeshFilter>())
        {
            var m = mf.sharedMesh; if (m == null) continue;
            Vector3[] v;
            if (m.isReadable) v = m.vertices;
            else { var b = m.bounds; v = new Vector3[8]; for (int i = 0; i < 8; i++) v[i] = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)); }
            var t = mf.transform;
            foreach (var p in v) l.Add(space.InverseTransformPoint(t.TransformPoint(p)));
        }
        return l;
    }

    public static Bounds BoundsOf(List<Vector3> vs)
    {
        if (vs.Count == 0) return new Bounds(Vector3.zero, Vector3.one);
        var b = new Bounds(vs[0], Vector3.zero);
        foreach (var p in vs) b.Encapsulate(p);
        return b;
    }

    // Puts the barrel end towards +Z, scales to a length, centres it, returns the muzzle point (in parent space).
    public static Vector3 FitGun(GameObject inst, Transform parent, float length, float topY, float zCenter)
    {
        var t = inst.transform; t.SetParent(parent, false);
        t.localPosition = Vector3.zero; t.localRotation = Quaternion.identity; t.localScale = Vector3.one;
        var vs = Verts(t, parent); var b = BoundsOf(vs);
        int axis = b.size.x >= b.size.z ? 0 : 2;
        float lo = b.min[axis], hi = b.max[axis], len = hi - lo, k = len * 0.2f;
        float loMax = -1e9f, loMin = 1e9f, hiMax = -1e9f, hiMin = 1e9f;
        foreach (var p in vs)
        {
            float a = p[axis];
            if (a < lo + k) { loMax = Mathf.Max(loMax, p.y); loMin = Mathf.Min(loMin, p.y); }
            if (a > hi - k) { hiMax = Mathf.Max(hiMax, p.y); hiMin = Mathf.Min(hiMin, p.y); }
        }
        bool frontHi = (loMax - loMin) > (hiMax - hiMin);
        Quaternion rot;
        if (axis == 0) rot = Quaternion.Euler(0, frontHi ? -90f : 90f, 0); else rot = Quaternion.Euler(0, frontHi ? 0f : 180f, 0);
        t.localRotation = rot; t.localScale = Vector3.one * (length / Mathf.Max(len, 0.0001f));
        var b2 = BoundsOf(Verts(t, parent));
        t.localPosition += new Vector3(-b2.center.x, topY - b2.max.y, zCenter - b2.center.z);
        var b3 = BoundsOf(Verts(t, parent));
        foreach (var r in inst.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return new Vector3(0, b3.center.y + b3.size.y * 0.15f, b3.max.z);
    }

    // Cars: headlights decide which way is front.
    public static GameObject Car(string name, Vector3 pos, float yaw, Color paint, float length, Transform parent)
    {
        var pf = Resources.Load<GameObject>("Models/Cars/" + name);
        if (pf == null) return null;
        var holder = new GameObject("Car_" + name).transform; holder.SetParent(parent, false);
        holder.position = pos; holder.rotation = Quaternion.Euler(0, yaw, 0);
        var inst = UnityEngine.Object.Instantiate(pf, holder, false); inst.name = "Model";
        var t = inst.transform; t.localPosition = Vector3.zero; t.localRotation = Quaternion.identity; t.localScale = Vector3.one;
        // front direction from the headlight sub mesh
        Vector3 hl = Vector3.zero; int n = 0;
        foreach (var mf in inst.GetComponentsInChildren<MeshFilter>())
        {
            var mr = mf.GetComponent<MeshRenderer>(); var m = mf.sharedMesh; if (mr == null || m == null || !m.isReadable) continue;
            var ms = mr.sharedMaterials;
            for (int s = 0; s < ms.Length && s < m.subMeshCount; s++)
            {
                if (ms[s] == null || !ms[s].name.ToLower().Contains("headlight")) continue;
                var idx = m.GetIndices(s); var v = m.vertices;
                foreach (int i in idx) { hl += holder.InverseTransformPoint(mf.transform.TransformPoint(v[i])); n++; }
            }
        }
        if (n > 0)
        {
            hl /= n; hl.y = 0;
            if (hl.sqrMagnitude > 0.0001f) t.localRotation = Quaternion.Euler(0, Mathf.Round(Quaternion.FromToRotation(hl, Vector3.forward).eulerAngles.y / 90f) * 90f, 0);
        }
        var b = BoundsOf(Verts(t, holder));
        float lg = Mathf.Max(b.size.x, b.size.z);
        t.localScale = Vector3.one * (length / Mathf.Max(lg, 0.0001f));
        b = BoundsOf(Verts(t, holder));
        t.localPosition = new Vector3(-b.center.x, -b.min.y, -b.center.z);
        b = BoundsOf(Verts(t, holder));
        bool recolor = name != "Taxi" && name != "Cop";
        foreach (var r in inst.GetComponentsInChildren<Renderer>())
        {
            var ms = r.sharedMaterials; var nm = new Material[ms.Length];
            for (int i = 0; i < ms.Length; i++)
            {
                var m = new Material(ms[i]); string n2 = ms[i].name.ToLower();
                bool isPaint = !(n2.Contains("black") || n2.Contains("grey") || n2.Contains("gray") || n2.Contains("window") || n2.Contains("light") || n2.Contains("chrome") || n2.Contains("metal") || n2.Contains("tire") || n2.Contains("rubber"));
                if (n2.Contains("window")) { m.color = new Color(0.06f, 0.09f, 0.12f); m.SetFloat("_Glossiness", 0.95f); }
                else if (n2.Contains("headlight")) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", new Color(1f, 0.9f, 0.6f) * 0.8f); }
                else if (n2.Contains("taillight")) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", new Color(1f, 0.1f, 0.05f) * 0.6f); }
                else if (isPaint && recolor) { m.color = paint; m.SetFloat("_Glossiness", 0.75f); m.SetFloat("_Metallic", 0.3f); }
                nm[i] = m;
            }
            r.sharedMaterials = nm;
        }
        var bc = holder.gameObject.AddComponent<BoxCollider>();
        bc.center = holder.InverseTransformPoint(holder.TransformPoint(b.center)); bc.size = b.size;
        return holder.gameObject;
    }
}

// An animated human: Quaternius base character + Universal Animation Library clips via Playables.
public class Human
{
    public enum A { Idle, Walk, Run, Aim, Shoot, Hit, Death }
    static readonly string[] clipNames = { "Pistol_Idle_Loop", "Walk_Loop", "Jog_Fwd_Loop", "Pistol_Aim_Neutral", "Pistol_Shoot", "Hit_Chest", "Death01" };
    static readonly bool[] looped = { true, true, true, true, false, false, false };
    static AnimationClip[] clips; static GameObject proto; static bool loaded;

    public Transform root, visual, headBone, handBone; public GameObject gun; public Transform head;
    public Renderer[] rs;
    PlayableGraph graph; AnimationMixerPlayable mix; AnimationClipPlayable[] cp; float[] tm, wt;
    A baseA = A.Idle, one = A.Idle; float oneT; public bool dead; float deadHold;
    public bool ok;

    static void Load()
    {
        if (loaded) return; loaded = true;
        proto = Resources.Load<GameObject>("Models/Char/Superhero_Male_FullBody");
        var all = Resources.LoadAll<AnimationClip>("Models/Anim/UAL1_Standard");
        clips = new AnimationClip[clipNames.Length];
        for (int i = 0; i < clipNames.Length; i++)
            foreach (var c in all) if (!c.name.StartsWith("__") && (c.name == clipNames[i] || c.name.EndsWith("|" + clipNames[i]))) { clips[i] = c; break; }
    }

    static Transform Find(Transform t, string n)
    {
        if (t.name == n) return t;
        for (int i = 0; i < t.childCount; i++) { var r = Find(t.GetChild(i), n); if (r != null) return r; }
        return null;
    }

    public static Human Create(Transform parent, Material body, Material eyes, Material brow, Color tint, GameObject gunPrefab)
    {
        Load();
        if (proto == null) return null;
        for (int i = 0; i < clips.Length; i++) if (clips[i] == null) return null;
        var h = new Human(); h.root = parent;
        var inst = UnityEngine.Object.Instantiate(proto, parent, false); inst.name = "Visual";
        h.visual = inst.transform; h.visual.localPosition = Vector3.zero; h.visual.localRotation = Quaternion.identity; h.visual.localScale = Vector3.one;
        // facing: toes ahead of the ankle
        var foot = Find(inst.transform, "foot_l"); var ball = Find(inst.transform, "ball_l");
        if (foot != null && ball != null)
        {
            var d = parent.InverseTransformDirection(ball.position - foot.position); d.y = 0;
            if (d.sqrMagnitude > 1e-6f) h.visual.localRotation = Quaternion.Euler(0, Mathf.Round(Quaternion.FromToRotation(d, Vector3.forward).eulerAngles.y / 90f) * 90f, 0);
        }
        // height to 1.82 m
        var srs = inst.GetComponentsInChildren<SkinnedMeshRenderer>();
        if (srs.Length > 0)
        {
            var b = srs[0].bounds; foreach (var s in srs) b.Encapsulate(s.bounds);
            float ht = b.size.y; if (ht > 0.05f) h.visual.localScale = Vector3.one * (1.82f / ht);
            var b2 = srs[0].bounds; foreach (var s in srs) b2.Encapsulate(s.bounds);
            h.visual.localPosition = new Vector3(0, parent.position.y - b2.min.y, 0);
        }
        foreach (var r in inst.GetComponentsInChildren<Renderer>())
        {
            string n = r.name.ToLower();
            Material m = body;
            if (n.Contains("eyebrow")) m = brow; else if (n.Contains("eye")) m = eyes;
            var mi = new Material(m); if (m == body) mi.color = tint;
            var arr = new Material[r.sharedMaterials.Length]; for (int i = 0; i < arr.Length; i++) arr[i] = mi;
            r.sharedMaterials = arr;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        }
        foreach (var s in srs) s.updateWhenOffscreen = true;
        h.rs = inst.GetComponentsInChildren<Renderer>();
        h.headBone = Find(inst.transform, "Head"); h.handBone = Find(inst.transform, "hand_r");
        var an = inst.GetComponent<Animator>(); if (an == null) an = inst.AddComponent<Animator>();
        an.runtimeAnimatorController = null; an.applyRootMotion = false; an.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        h.graph = PlayableGraph.Create("Human"); h.graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
        h.mix = AnimationMixerPlayable.Create(h.graph, clips.Length);
        h.cp = new AnimationClipPlayable[clips.Length]; h.tm = new float[clips.Length]; h.wt = new float[clips.Length];
        for (int i = 0; i < clips.Length; i++)
        {
            h.cp[i] = AnimationClipPlayable.Create(h.graph, clips[i]); h.cp[i].SetSpeed(0);
            h.graph.Connect(h.cp[i], 0, h.mix, i); h.mix.SetInputWeight(i, i == 0 ? 1f : 0f);
        }
        h.wt[0] = 1f;
        var outp = AnimationPlayableOutput.Create(h.graph, "out", an); outp.SetSourcePlayable(h.mix);
        h.graph.Play();
        if (gunPrefab != null)
        {
            var holder = new GameObject("GunHolder").transform; holder.SetParent(parent, false);
            var g = UnityEngine.Object.Instantiate(gunPrefab); g.name = "EnemyGun";
            Models.FitGun(g, holder, 0.30f, 0.05f, 0f);
            foreach (var c in g.GetComponentsInChildren<Collider>()) UnityEngine.Object.Destroy(c);
            h.gun = holder.gameObject;
        }
        h.ok = true;
        return h;
    }

    public void SetBase(A a) { if (!dead) baseA = a; }
    public void Play(A a) { if (dead) return; one = a; oneT = Mathf.Min(clips[(int)a].length, a == A.Shoot ? 0.5f : 0.7f); tm[(int)a] = 0; }
    public void Die() { if (dead) return; dead = true; tm[(int)A.Death] = 0; deadHold = 0; }
    public void Revive() { dead = false; baseA = A.Idle; oneT = 0; for (int i = 0; i < tm.Length; i++) tm[i] = 0; if (gun) gun.SetActive(true); }

    // called every frame
    public void Tick(float dt)
    {
        if (!ok) return;
        A target = dead ? A.Death : (oneT > 0 ? one : baseA);
        if (oneT > 0) oneT -= dt;
        for (int i = 0; i < clips.Length; i++)
        {
            float goal = (i == (int)target) ? 1f : 0f;
            wt[i] = Mathf.MoveTowards(wt[i], goal, dt * (dead ? 8f : 6f));
            if (wt[i] > 0.001f)
            {
                tm[i] += dt;
                float len = clips[i].length;
                float tt = looped[i] ? tm[i] % len : Mathf.Min(tm[i], len - 0.001f);
                cp[i].SetTime(tt);
            }
        }
        float sum = 0; for (int i = 0; i < wt.Length; i++) sum += wt[i];
        if (sum < 0.001f) sum = 1f;
        for (int i = 0; i < wt.Length; i++) mix.SetInputWeight(i, wt[i] / sum);
        if (dead) { deadHold += dt; if (gun && deadHold > 0.4f) gun.SetActive(false); }
        // head hit box and gun follow
        if (head != null && headBone != null) head.position = headBone.position + Vector3.up * 0.04f;
        if (gun != null && gun.activeSelf && handBone != null)
        {
            gun.transform.position = handBone.position + root.forward * 0.06f;
            gun.transform.rotation = Quaternion.LookRotation(root.forward, Vector3.up);
        }
    }

    public void SetVisible(bool v) { if (visual != null) visual.gameObject.SetActive(v); }
}
