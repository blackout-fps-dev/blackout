using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

// Real 3D models (CC0, Quaternius): loaded from Resources, measured and oriented at runtime.
public static class Models
{
    // the models name their own attachment points; this walks the instance to find one by name
    static Transform FindDeep(Transform t, string n)
    {
        if (t.name == n) return t;
        for (int i = 0; i < t.childCount; i++) { var r = FindDeep(t.GetChild(i), n); if (r != null) return r; }
        return null;
    }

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

    // Where the gun's bore, pistol grip and handguard sit once the model is in place, all in
    // parent space. The muzzle is measured from the barrel itself, not from the bounding box.
    public struct GunRig
    {
        public Vector3 muzzle, grip, fore;
        public float length;
        public int axis;
        public float dir;
    }

    static float Median(List<Vector3> vs, int c)
    {
        if (vs.Count == 0) return 0f;
        var a = new List<float>(vs.Count);
        foreach (var p in vs) a.Add(p[c]);
        a.Sort();
        return a[a.Count / 2];
    }

    // Cross-section of a thin slice at one end of the mesh: the barrel end is thin, the stock end is
    // thick, which is how the muzzle end is told apart from the butt of the gun.
    static float EndArea(List<Vector3> vs, int ax, int o1, int o2, float z0, float z1)
    {
        float a0 = 1e9f, a1 = -1e9f, b0 = 1e9f, b1 = -1e9f; int n = 0;
        foreach (var p in vs)
        {
            if (p[ax] < z0 || p[ax] > z1) continue;
            n++;
            if (p[o1] < a0) a0 = p[o1];
            if (p[o1] > a1) a1 = p[o1];
            if (p[o2] < b0) b0 = p[o2];
            if (p[o2] > b1) b1 = p[o2];
        }
        if (n == 0) return 0f;
        return Mathf.Max(a1 - a0, 0.0001f) * Mathf.Max(b1 - b0, 0.0001f);
    }

    // Mean of one coordinate across a slice near the end of the mesh: where the barrel actually sits,
    // which a scope or a front sight post cannot drag off the bore.
    static float SliceMean(List<Vector3> vs, int ax, int c, float zc, float k)
    {
        float s = 0f; int n = 0;
        foreach (var p in vs) if (Mathf.Abs(p[ax] - zc) <= k) { s += p[c]; n++; }
        if (n > 0) return s / n;
        float t = 0f;
        foreach (var p in vs) t += p[c];
        return vs.Count > 0 ? t / vs.Count : 0f;
    }

    // How far the bore climbs across the front of the gun, in degrees. Slices of the front 45% are
    // measured at their median height and a line is fitted through them, which the silhouette of a
    // stock or a scope cannot bend.
    static float BorePitch(List<Vector3> vs, Bounds b)
    {
        float z0 = b.min.z + b.size.z * 0.55f, z1 = b.max.z;
        float step = (z1 - z0) / 8f;
        if (step < 1e-6f) return 0f;
        float sz = 0f, sy = 0f, szz = 0f, szy = 0f; int n = 0;
        for (int i = 0; i < 8; i++)
        {
            float a = z0 + step * i, c = a + step;
            var ys = new List<float>();
            foreach (var p in vs) if (p.z >= a && p.z <= c) ys.Add(p.y);
            if (ys.Count < 5) continue;
            ys.Sort();
            float med = ys[ys.Count / 2], zc = (a + c) * 0.5f;
            n++; sz += zc; sy += med; szz += zc * zc; szy += zc * med;
        }
        if (n < 3) return 0f;
        float den = n * szz - sz * sz;
        if (Mathf.Abs(den) < 1e-6f) return 0f;
        return Mathf.Atan((n * szy - sz * sy) / den) * Mathf.Rad2Deg;
    }

    // Puts the barrel end towards +Z, its top towards +Y, scales it to a length, then slides the
    // whole model so its pistol grip lands on `gripAt` (parent space). The bore, the grip and the
    // handguard are measured from the mesh itself, so the source file's orientation and the
    // bounding box of a magazine or a stock cannot move them.
    public static GunRig FitGun(GameObject inst, Transform parent, float length, Vector3 gripAt)
    {
        var t = inst.transform; t.SetParent(parent, false);
        t.localPosition = Vector3.zero; t.localRotation = Quaternion.identity; t.localScale = Vector3.one;
        var vs = Verts(t, parent);
        var b = BoundsOf(vs);
        var sz = b.size;
        // barrel axis = the longest axis of the mesh
        int ax = 0;
        if (sz.y > sz[ax]) ax = 1;
        if (sz.z > sz[ax]) ax = 2;
        int o1 = (ax + 1) % 3, o2 = (ax + 2) % 3;
        float lo = b.min[ax], hi = b.max[ax], len = Mathf.Max(hi - lo, 0.0001f), k = len * 0.18f;
        // The pack names its own muzzle, and when it does, that is the answer. The thin-end guess is
        // only the fallback: it reads an MP5's retracted stock, an UZI's folded stock and the RPG's
        // blast cone as the muzzle, and turns those three weapons round. Measured on the 14 models in
        // StreamingAssets, those are the only three it gets wrong and all three carry a Socket_Muzzle.
        float dir;
        var muzSocket = FindDeep(inst.transform, "Socket_Muzzle");
        if (muzSocket != null)
        {
            float mp = parent.InverseTransformPoint(muzSocket.position)[ax];
            dir = mp < (b.min[ax] + b.max[ax]) * 0.5f ? -1f : 1f;
        }
        else
        {
            float areaLo = EndArea(vs, ax, o1, o2, lo, lo + k);
            float areaHi = EndArea(vs, ax, o1, o2, hi - k, hi);
            dir = areaLo <= areaHi ? -1f : 1f;
        }
        Vector3 fwd = Vector3.zero; fwd[ax] = dir;
        // up axis = the taller of the other two; the barrel sits high, so the muzzle slice is above the middle
        int up = sz[o1] >= sz[o2] ? o1 : o2;
        float mid = (b.min[up] + b.max[up]) * 0.5f;
        float muzzleC = SliceMean(vs, ax, up, dir < 0f ? lo : hi, k * 1.5f);
        Vector3 upv = Vector3.zero; upv[up] = muzzleC >= mid ? 1f : -1f;
        // inverse: the model barrel axis has to land on +Z, not the model +Z on the barrel axis
        t.localRotation = Quaternion.Inverse(Quaternion.LookRotation(fwd, upv));
        t.localScale = Vector3.one * (length / len);
        var v2 = Verts(t, parent);
        var b2 = BoundsOf(v2);
        float L = Mathf.Max(b2.size.z, 0.0001f);

        // The asset itself can be pitched. The sniper ships with its bore about sixteen degrees off
        // its own bounding box, so aligning the box leaves the gun pointing at the sky. The bore is
        // measured across the front of the gun and that line is turned level.
        float pitch = BorePitch(v2, b2);
        if (Mathf.Abs(pitch) > 0.25f && Mathf.Abs(pitch) < 30f)
        {
            t.localRotation = t.localRotation * Quaternion.Euler(-pitch, 0f, 0f);
            v2 = Verts(t, parent);
            b2 = BoundsOf(v2);
            L = Mathf.Max(b2.size.z, 0.0001f);
        }

        // The bore: the front 6% of the gun. The median, not the mean, so a front sight post or a
        // sling loop cannot drag the muzzle off the barrel.
        var front = new List<Vector3>();
        foreach (var p in v2) if (p.z >= b2.max.z - L * 0.06f) front.Add(p);
        Vector3 bore = b2.center; bore.z = b2.max.z;
        if (front.Count > 2) { bore.x = Median(front, 0); bore.y = Median(front, 1); }

        // The pistol grip sits between the butt and the magazine, so the search runs over that band
        // only: the butt of a sniper stock hangs lower than its grip, and a rifle magazine hangs
        // lower than both, and neither of them is where the hand goes.
        // The pack names the grip too, and the socket is the answer when it exists. The band search
        // below is the fallback: it looks in the rear 12-36 percent, which is where a rifle grip sits,
        // but an UZI carries its magazine inside the grip at about the middle of the gun, so the band
        // can land on the stock instead.
        Vector3 grip;
        var gripSocket = FindDeep(inst.transform, "Socket_Grip");
        if (gripSocket == null) gripSocket = FindDeep(inst.transform, "Socket_Hand");
        if (gripSocket != null)
        {
            grip = parent.InverseTransformPoint(gripSocket.position);
        }
        else
        {
            var rear = new List<Vector3>();
            float rz0 = b2.min.z + L * 0.12f, rz1 = b2.min.z + L * 0.36f;
            foreach (var p in v2) if (p.z >= rz0 && p.z <= rz1) rear.Add(p);
            if (rear.Count < 3) foreach (var p in v2) if (p.z <= b2.min.z + L * 0.34f) rear.Add(p);
            if (rear.Count == 0) rear = v2;
            float rmin = 1e9f; foreach (var p in rear) if (p.y < rmin) rmin = p.y;
            grip = Vector3.zero; int gn = 0;
            foreach (var p in rear) if (p.y <= rmin + b2.size.y * 0.12f) { grip += p; gn++; }
            grip = gn > 0 ? grip / gn : b2.center;
        }

        // The support hand goes on the forend, a third of the gun ahead of the grip and halfway up
        // towards the bore, which keeps it off the magazine on every weapon.
        Vector3 fore = grip + new Vector3(0f, (bore.y - grip.y) * 0.5f, L * 0.34f);

        Vector3 shift = gripAt - grip;
        t.localPosition += shift;
        foreach (var r in inst.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var rig = new GunRig();
        rig.muzzle = bore + shift; rig.grip = grip + shift; rig.fore = fore + shift;
        rig.length = L; rig.axis = ax; rig.dir = dir;
        return rig;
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

    // The gun hangs off the hand bone, and the hand moves with the clip, so a barrel direction measured
    // once at spawn is wrong in every other frame: the weapon swung up until it read as a stick held
    // vertically. This keeps the weapon level and on the soldier's own line every frame, and the Muzzle
    // child rides with it, so the flash and the tracer leave the barrel instead of the sky.
    public static void AimGun(Human h, Vector3 dir)
    {
        if (h == null || h.gun == null) return;
        var flat = new Vector3(dir.x, 0f, dir.z);
        if (flat.sqrMagnitude < 1e-6f) return;
        h.gun.transform.rotation = Quaternion.LookRotation(flat.normalized, Vector3.up);
    }
}

// An animated human: Quaternius base character + Universal Animation Library clips via Playables.
public class Human
{
    // The clip library. The order of this enum is the index into soldierClips and into the mixer, so
    // it must match clipNames one for one: the locomotion weights in Tick name clips by this enum.
    // Idle, Walk and Run are the forward set the speed blend uses; the directional clips after them
    // are what a body that faces its aim needs, so its legs match the way it is actually travelling.
    public enum A
    {
        Idle, Walk, Run, Aim, Shoot, Hit, Death, CrouchIdle, CrouchWalk,
        Jump, Fall, Land, StrafeL, StrafeR, WalkL, WalkR, Back, RunBack, CrouchBack, CrouchLeft, CrouchRight,
        // Appended, never inserted: the directional clips are indexed as 9 + i and the weight table
        // names the slots by value, so a new slot in the middle would silently shift the whole set.
        Reload
    }
    // The clip library the table above is written against. It is the Quaternius UAL1 pack, and it
    // lives here; the soldier's own folder only ever holds a copy of it.
    const string ClipLibrary = "Models/Anim/UAL1_Standard";
    static readonly string[] clipNames = {
        "Pistol_Idle_Loop", "Walk_Loop", "Jog_Fwd_Loop", "Pistol_Aim_Neutral", "Pistol_Shoot", "Hit_Chest", "Death01", "Crouch_Idle_Loop", "Crouch_Fwd_Loop",
        "Jump_Up", "Fall_Loop", "Land", "Strafe_L", "Strafe_R", "Walk_L", "Walk_R", "Walk_Back", "Run_Back", "Crouch_Back", "Crouch_Left", "Crouch_Right",
        // No library clip carries this name: the rifle set fills it from the AbuSelim pack below.
        "Reload" };
    // Capture only: which of the seven clips the build actually found, as a mask like 1110000.
    public static string CapClips()
    {
        if (soldierClips == null) return "none";
        var s = new System.Text.StringBuilder();
        for (int i = 0; i < soldierClips.Length; i++) s.Append(soldierClips[i] != null ? '1' : '0');
        return s.ToString();
    }
    static readonly bool[] looped = {
        true, true, true, true, false, false, false, true, true,
        false, true, false, true, true, true, true, true, true, true, true, true,
        false };   // Reload: a one-shot pose, it must not wrap
    static AnimationClip[] clips; static GameObject proto; static bool loaded;
    static GameObject protoSoldier; static AnimationClip[] soldierClips; static bool soldierTried;
    static GameObject protoAbu; static AnimationClip[] abuClips;
    // Karim's own mesh: a realistic character on the same mixamorig skeleton as the soldier, so the
    // retargeted clips bind to it by bone path with no remap. Checked the same way the SWAT model is,
    // because a rig without a human avatar stands in bind pose and that reads worse than the body it
    // replaced.
    static GameObject protoJosh;
    static bool swatModel;   // the loaded soldier is the SWAT rig, not the old CC0 one
    // The Quantum bodies and the light copy of the first one. The light body is not a second
    // character: it is the same skeleton with the fingers and the loose kit taken out, so it rides
    // on the full body's own bones and there is only ever one animation to keep in step.
    static GameObject protoQuantumA, protoQuantumB, protoQuantumLod;
    // the player's own body: the tactical soldier package, imported humanoid and readable so the arm and
    // head cut can run on it. It plays the soldier's clip library, which is humanoid and retargets onto
    // any valid humanoid avatar.
    static GameObject protoTactical;
    static Material tacticalMat;
    static bool tacticalMatWarned;
    public const int ModelTactical = 7;
    // The enemy body and its light copy: the same rig, plain clothes, no armour.
    static GameObject protoEnemyBody, protoEnemyLod;
    // Screen-relative height at which a body switches. A 1.83 m man fills about a fifth of a phone's
    // screen at 9 m, so the full body holds through the fight and the light one carries the rest;
    // below the last value the body is not drawn at all.
    const float LodFullAbove = 0.18f, LodLightAbove = 0.06f, LodCullBelow = 0.02f;
    public bool soldierMode; public Vector3 visualBase; public Quaternion visualBaseRot;

    public Transform root, visual, headBone, handBone; public GameObject gun; public Transform head;
    // Foot reference for grounding. The renderer bounds cannot be used for this: localBounds are grown
    // 1.8x downwards for animation culling, so their min.y sits far below his soles.
    public Transform footL, footR, toeL, toeR; public float sole;
    public Renderer[] rs;
    PlayableGraph graph; AnimationMixerPlayable mix; AnimationClipPlayable[] cp; float[] tm, wt, rt;
    // Locomotion driven by how fast he is actually moving rather than by an on/off state. The
    // three locomotion clips are Idle, Walk and Jog, and these are the speeds they were authored
    // at: feeding the measured ground speed in means the feet keep pace with the ground with no
    // rate fudge on top. Off by default, so nothing changes until a caller turns it on.
    public bool speedBlend; public float blendSpeed;
    public const float WalkSpeed = 1.4f, JogSpeed = 3.4f;
    // MOVEYAW: the soldier's body turns toward the way he is actually moving instead of sliding
    // sideways on a forward clip. The turn is rate limited, so it reads as a person turning, and it
    // goes back to zero while he aims, fires, is hit or dies. Only the drawn body turns; the object the
    // game aims and collides with does not.
    public bool faceVelocity = true;
    public float moveTurnRate = 540f;      // degrees per second
    public float moveYawMinSpeed = 0.4f;   // m/s below which he does not turn
    public float moveYawDeg;               // current offset of the body from the aim direction
    Vector3 lastRootPos; bool haveLastPos;
    // CLIPRATE: the locomotion clips play faster or slower with the measured ground speed, within
    // these limits, so the feet keep pace with the ground
    // clipRateMax is the ceiling on how fast a clip may play before the feet stop keeping up with
    // the ground. At 1.3 the jog clip tops out at JogSpeed * 1.3 = 4.4 m/s, and the AI runs at up to
    // 5.0 (3.7 * 1.35), so the fastest men slid. 1.6 lets the clip follow a man up to 5.4 m/s, which
    // covers every soldier class, and the AI is capped at the same number from its side.
    // PLAYTEST: the floor was 0.75, which is the number that made a slow walk skate: a man crossing a
    // room at 0.6 m/s had his walk clip held at 0.75 of its authored pace, so the feet covered ground
    // faster than the body did. The ceiling was 2.05 to cover a sprint that no longer exists: the sprint
    // is 1.30x the jog cycle now, and the fastest AI is 4.7 m/s against a 3.4 jog, so 1.4 covers every
    // man on the field and stops a clip running faster than the body.
    public float clipRateMin = 0.15f, clipRateMax = 1.4f;
    public float groundSpeed;              // measured from root movement, m/s
    // CROUCH: set by the caller. While true and he is just standing or moving (not aiming, firing, hit
    // or dead) the Crouch_Idle_Loop and Crouch_Fwd_Loop clips from the same clip library replace the
    // standing locomotion, crossfaded by ground speed. Aiming and firing still use the standing clips.
    public bool crouch; public float crouchWalkSpeed = 0.9f;
    // DIRBLEND: the forward speed blend assumes the body is walking the way it is facing. That is true
    // of the squad, whose body turns to face its travel, and false of the man you play, who faces where
    // he looks and can walk backwards or sideways. With this on, the speed blend is split by the
    // direction of travel in the body's own frame, and the side and back clips take their share.
    public bool dirBlend;
    // AIR: reported by the owner of the body. Off the ground he plays the jump, then the fall, then
    // the landing, instead of walking in mid air. Both default to grounded so a body whose owner never
    // sets them keeps exactly the locomotion it has today.
    public bool airborne; public float verticalSpeed;
    float airT, landT; float[] want;
    A baseA = A.Idle, one = A.Idle; float oneT; public bool dead; float deadHold;
    public bool ok;

    static Transform FindLike(Transform t, string token)
    {
        if (t.name.ToLower().Contains(token.ToLower())) return t;
        for (int i = 0; i < t.childCount; i++) { var r = FindLike(t.GetChild(i), token); if (r != null) return r; }
        return null;
    }

    // A humanoid clip only retargets onto a model whose own avatar is valid and human. Anything else
    // and the model stands in bind pose with no other symptom, so the check is made once, here.
    static bool SwatUsable(GameObject go, out string reason)
    {
        reason = "";
        if (go == null) { reason = "no-model"; return false; }
        var an = go.GetComponentInChildren<Animator>();
        if (an == null) { reason = "no-animator"; return false; }
        var av = an.avatar;
        if (av == null) { reason = "no-avatar"; return false; }
        if (!av.isValid) { reason = "avatar-invalid"; return false; }
        if (!av.isHuman) { reason = "avatar-not-human"; return false; }
        return true;
    }

    static void LoadSoldier()
    {
        if (soldierTried) return; soldierTried = true;
        // The SWAT model is the soldier now. It carries the standard Mixamo skeleton, which is what
        // the clip library retargets onto, and the bone names Dress and Pack look for.
        //
        // It is only taken when its own humanoid avatar is real. A model whose avatar is missing,
        // invalid or not human cannot carry a humanoid clip: it stands in bind pose, which is worse
        // than the model it replaced. In that case the old CC0 soldier is loaded instead and the log
        // says why, so a build always ships a soldier that moves.
        var swat = Resources.Load<GameObject>("Models/Soldier/swat_guy_clean");
        string swatWhy = "";
        if (swat != null && SwatUsable(swat, out swatWhy))
        {
            protoSoldier = swat; swatModel = true;
            Debug.Log("SOLDIER: the SWAT model is in use");
        }
        else
        {
            if (swat != null) Debug.LogWarning("SWATFALLBACK reason=" + swatWhy);
            protoSoldier = Resources.Load<GameObject>("Models/Soldier/soldier");
            swatModel = false;
        }
        if (protoSoldier == null)
        {
            // glTFast may name the imported prefab after the file; take any rigged object in the folder
            var gos = Resources.LoadAll<GameObject>("Models/Soldier");
            Debug.Log("SOLDIER probe: " + gos.Length + " objects in Models/Soldier");
            foreach (var g in gos)
            {
                Debug.Log("SOLDIER candidate: " + g.name + " skinned=" + (g.GetComponentInChildren<SkinnedMeshRenderer>() != null));
                if (protoSoldier == null && g.GetComponentInChildren<SkinnedMeshRenderer>() != null) protoSoldier = g;
            }
        }
        Debug.Log("SOLDIER loaded: " + (protoSoldier != null ? protoSoldier.name : "none"));
        if (protoSoldier == null) return;
        // The library is read from where the pack lives, not from the soldier's own folder. That
        // folder holds the models and their textures and no animation at all; the clips only ever
        // reached it through a copy an editor pass makes during the build, so any run where that pass
        // did not happen shipped a soldier whose every slot was null, standing in bind pose with no
        // line in the log to say why. The folder copy is still read, but only as the fallback.
        var all = Resources.LoadAll<AnimationClip>(ClipLibrary);
        if (all == null || all.Length == 0) all = Resources.LoadAll<AnimationClip>("Models/Soldier");
        soldierClips = new AnimationClip[clipNames.Length];
        foreach (var c in all)
        {
            string n = c.name;
            if (n.StartsWith("__")) continue;
            for (int i = 0; i < clipNames.Length; i++)
                if (n == clipNames[i] || n.EndsWith("|" + clipNames[i])) soldierClips[i] = c;
        }
        // retargeted clips are named like the UAL1 ones; the glb only has Idle/Walk/Run as a fallback
        if (soldierClips[0] == null) foreach (var c in all) if (c.name.ToLower().Contains("idle")) { soldierClips[0] = c; break; }
        if (soldierClips[1] == null) foreach (var c in all) if (c.name.ToLower().Contains("walk")) { soldierClips[1] = c; break; }
        if (soldierClips[2] == null) foreach (var c in all) if (c.name.ToLower().Contains("run")) { soldierClips[2] = c; break; }
        if (soldierClips[3] == null) soldierClips[3] = soldierClips[0];
        if (soldierClips[4] == null) soldierClips[4] = soldierClips[0];
        if (soldierClips[5] == null) soldierClips[5] = soldierClips[0];
        if (soldierClips[6] == null) soldierClips[6] = soldierClips[0];
        // crouch clips come from the same clip library; if either is missing the crouch falls back to the standing clips
        if (soldierClips[7] == null) soldierClips[7] = soldierClips[0];
        if (soldierClips[8] == null) soldierClips[8] = soldierClips[1];
        if (soldierClips[0] == null) soldierClips[0] = soldierClips[1] ?? soldierClips[2];
        if (soldierClips[1] == null) soldierClips[1] = soldierClips[0];
        if (soldierClips[2] == null) soldierClips[2] = soldierClips[1];
        // The directional set is newer than the rig and is baked from files that may not be in an old
        // tree, so each one has a stand-in: a missing clip falls back to the forward clip it most
        // resembles, which is the body sliding the way it does today rather than a null clip taking
        // the whole mixer down on the first frame. Ascending, so Jump is filled before Fall leans on it.
        int[] dirFallback =
        {
            2, 9, 2,              // Jump <- Run, Fall <- Jump, Land <- Run
            2, 2, 1, 1, 1, 2,     // StrafeL/R <- Run (the rate code authors them at jog speed), WalkL/R, Back <- Walk, RunBack <- Run
            8, 8, 8               // CrouchBack/Left/Right <- CrouchWalk
        };
        for (int i = 0; i < dirFallback.Length; i++)
        {
            int idx = 9 + i;
            if (idx >= soldierClips.Length) break;
            if (soldierClips[idx] == null) soldierClips[idx] = soldierClips[dirFallback[i]];
        }
        FillRifle(soldierClips);
        // The only line that says whether the body can move, and it goes to the steps file the probe
        // reads back, because a soldier in bind pose looks exactly like a soldier with a missing clip.
        int filled = 0;
        for (int i = 0; i < soldierClips.Length; i++) if (soldierClips[i] != null) filled++;
        Debug.Log("SOLDIER clips: " + all.Length + " in the library, " + filled + " of " + clipNames.Length + " slots filled");
        try { BlackoutDiag.FileNote("SOLDIER clips: " + all.Length + " in library, " + filled + "/" + clipNames.Length + " filled"); } catch (System.Exception) { }
    }

    // The three rifle poses come from the AbuSelim pack. UAL's aim, shoot and reload are pistol poses
    // and the body carries a rifle now, so those three slots are taken from the rifle set instead.
    // They bind onto any humanoid body: HayyHumanoid imports them humanoid against the UAL avatar,
    // because the build's own model pass pins every fbx under /Anim/ to a generic rig and a generic
    // clip does not retarget onto a humanoid body, it just never shows.
    static void FillRifle(AnimationClip[] into)
    {
        if (into == null || into.Length <= (int)A.Reload) return;
        var all = Resources.LoadAll<AnimationClip>("Models/Anim/AbuSelim");
        int got = 0;
        foreach (var c in all)
        {
            if (c == null) continue;
            string n = c.name.ToLowerInvariant();
            // Specific names only: abu_firing_walking also contains "firing", and it is a walking
            // clip, so a loose match would put it in the standing shoot slot.
            int slot = n.Contains("aim_idle") ? (int)A.Aim
                     : n.Contains("shoot_rifle") ? (int)A.Shoot
                     : n.Contains("reload") ? (int)A.Reload
                     : -1;
            if (slot < 0) continue;
            into[slot] = c; got++;
        }
        // A body is refused outright if any slot in its clip array is null, so the new slot can never
        // be left empty: with no rifle reload it holds the rifle shoot pose, which is the same body
        // stance for the length of a reload rather than no animation at all.
        if (into[(int)A.Reload] == null) into[(int)A.Reload] = into[(int)A.Shoot] ?? into[(int)A.Aim] ?? into[0];
        Debug.Log("SOLDIER rifle clips: " + got + " of 3 from AbuSelim, library=" + all.Length);
        try { BlackoutDiag.FileNote("SOLDIER rifle clips: " + got + "/3, library=" + all.Length); } catch (System.Exception) { }
    }

    // Which slot a clip in Models/Anim/AbuSelim fills, read off the name the file is saved under.
    // The first matcher here looked for a bare substring and it cannot tell walk_back from walking,
    // or aim_idle from idle; with twenty-one files in one folder it would have thrown most of them
    // away and filled the wrong slots with the survivors. Most specific name first, and a name that
    // matches nothing returns -1 so it is left alone instead of landing on the wrong row.
    static int AbuSlot(string file)
    {
        string n = (file ?? "").ToLowerInvariant();
        if (n.Contains("crouch_walk_right")) return (int)A.CrouchRight;
        if (n.Contains("crouch_walk_left")) return (int)A.CrouchLeft;
        if (n.Contains("crouch_walk")) return (int)A.CrouchWalk;
        if (n.Contains("crouch_back")) return (int)A.CrouchBack;
        if (n.Contains("crouch_idle") || n.Contains("crouch")) return (int)A.CrouchIdle;
        if (n.Contains("walk_back")) return (int)A.Back;
        if (n.Contains("walk_left")) return (int)A.WalkL;
        if (n.Contains("walk_right")) return (int)A.WalkR;
        if (n.Contains("run_back")) return (int)A.RunBack;
        if (n.Contains("strafe_right")) return (int)A.StrafeR;
        if (n.Contains("strafe_left")) return (int)A.StrafeL;
        if (n.Contains("death")) return (int)A.Death;
        if (n.Contains("hit")) return (int)A.Hit;
        if (n.Contains("aim")) return (int)A.Aim;
        if (n.Contains("jump")) return (int)A.Jump;
        if (n.Contains("land")) return (int)A.Land;
        if (n.Contains("firing") || n.Contains("shoot")) return (int)A.Shoot;
        if (n.Contains("run")) return (int)A.Run;
        if (n.Contains("walk")) return (int)A.Walk;
        if (n.Contains("idle")) return (int)A.Idle;
        return -1;
    }

    static void Load()
    {
        if (loaded) return; loaded = true;
        LoadSoldier();
        {
            // the body the player wears from now on, when the package is in the build and its avatar is
            // a real humanoid one: a body whose avatar is not human plays no clip at all and stands in
            // bind pose, which reads as a broken character rather than as a missing model
            string tWhy = "";
            var tac = Resources.Load<GameObject>("Models/Tactical/Soldier_Tactical_LOD0");
            if (tac != null && SwatUsable(tac, out tWhy)) protoTactical = tac;
            else if (tac != null) Debug.LogWarning("TACTICAL body unusable: " + tWhy);
            else Debug.LogWarning("TACTICAL body: Models/Tactical/Soldier_Tactical_LOD0 is not in Resources");
            string tLine = "TACTICAL body: model=" + (protoTactical != null ? protoTactical.name : "none")
                         + " avatar=" + (tac != null ? (protoTactical != null ? "human" : tWhy) : "no-file")
                         + " clips=" + (soldierClips != null && soldierClips[0] != null ? "soldier library" : "none");
            Debug.Log(tLine);
            try { BlackoutDiag.FileNote(tLine); } catch (System.Exception) { }
        }
        {
            var josh = Resources.Load<GameObject>("Models/Karim/josh_final");
            string why = "";
            if (josh != null && SwatUsable(josh, out why)) protoJosh = josh;
            else if (josh != null) Debug.LogWarning("JOSHFALLBACK reason=" + why);
            Debug.Log("KARIM: model=" + (protoJosh != null ? protoJosh.name : "none")
                      + " clips=" + (soldierClips != null && soldierClips[0] != null ? "soldier library" : "none"));
        }
        // The Quantum bodies. They carry no animation of their own, so they are only taken when the
        // soldier's clip library is real: a humanoid body with no clip to play stands in bind pose,
        // which is worse than the body it replaced. The light body is optional and never fatal.
        {
            string qWhy = "";
            var qa = Resources.Load<GameObject>("Models/Quantum/SoldierA_Quantum");
            if (qa != null && SwatUsable(qa, out qWhy)) protoQuantumA = qa;
            else if (qa != null) Debug.LogWarning("QUANTUM A unusable: " + qWhy);
            var qb = Resources.Load<GameObject>("Models/Quantum/SoldierB_Quantum");
            if (qb != null && SwatUsable(qb, out qWhy)) protoQuantumB = qb;
            else if (qb != null) Debug.LogWarning("QUANTUM B unusable: " + qWhy);
            protoQuantumLod = Resources.Load<GameObject>("Models/Quantum/SoldierA_LOD1");
            var qe = Resources.Load<GameObject>("Models/Quantum/SoldierB_Enemy");
            if (qe != null && SwatUsable(qe, out qWhy)) protoEnemyBody = qe;
            else if (qe != null) Debug.LogWarning("QUANTUM enemy unusable: " + qWhy);
            protoEnemyLod = Resources.Load<GameObject>("Models/Quantum/SoldierB_Enemy_LOD1");
            Debug.Log("QUANTUM: A=" + (protoQuantumA != null) + " B=" + (protoQuantumB != null)
                      + " lod1=" + (protoQuantumLod != null)
                      + " enemy=" + (protoEnemyBody != null) + " enemyLod1=" + (protoEnemyLod != null)
                      + " clips=" + (soldierClips != null && soldierClips[0] != null ? "soldier library" : "none"));
        }
        // Abu Selim: the Mixamo rig with his own seven clips. The slots the package does not cover yet
        // fall back to the nearest clip he does have, so a body is never left holding a null.
        {
            var abu = Resources.Load<GameObject>("Models/Char/abu_selim_balaclava");
            // declared outside the condition: an out variable inside a short-circuited test is not
            // definitely assigned on the branch that reads it, which is CS0165 and cost a build
            string abuWhy = "";
            if (abu != null && SwatUsable(abu, out abuWhy)) protoAbu = abu;
            else if (abu != null) Debug.LogWarning("ABU: unusable, " + abuWhy);
            if (abu != null)
            {
                // The mesh arrives from Mixamo with its texture as a loose png, and the fbx names the
                // file it was authored against (Ch42_1001_Diffuse.png). Whether that bound on import is
                // the difference between a character and a white silhouette, and I cannot see the
                // screen, so the build log carries the answer: untextured_mats=0 is a textured model.
                int withTex = 0, noTex = 0;
                foreach (var r in abu.GetComponentsInChildren<Renderer>(true))
                    foreach (var m in r.sharedMaterials)
                        if (m == null || m.mainTexture == null) noTex++; else withTex++;
                Debug.Log("ABU: model=" + abu.name + " textured_mats=" + withTex + " untextured_mats=" + noTex);
            }
            var allAbu = Resources.LoadAll<AnimationClip>("Models/Anim/AbuSelim");
            if (allAbu != null && allAbu.Length > 0)
            {
                abuClips = new AnimationClip[clipNames.Length];
                for (int i = 0; i < allAbu.Length; i++)
                {
                    int slot = AbuSlot(allAbu[i].name);
                    if (slot >= 0 && abuClips[slot] == null) abuClips[slot] = allAbu[i];
                }
                // the editor writes flattened copies of the clips whose hips drift (AbuRootFix), and
                // they win when they are there: same names, one folder over
                var fixedAbu = Resources.LoadAll<AnimationClip>("Models/Anim/AbuSelimFixed");
                int overridden = 0;
                if (fixedAbu != null)
                    for (int i = 0; i < fixedAbu.Length; i++)
                    {
                        int slot = AbuSlot(fixedAbu[i].name);
                        if (slot >= 0) { abuClips[slot] = fixedAbu[i]; overridden++; }
                    }
                if (overridden > 0) Debug.Log("ABU: " + overridden + " clip(s) replaced by the flattened copies");
                int idle = (int)A.Idle, walk = (int)A.Walk, run = (int)A.Run, ci = (int)A.CrouchIdle, cw = (int)A.CrouchWalk;
                if (abuClips[idle] == null) abuClips[idle] = abuClips[walk] ?? abuClips[run];
                if (abuClips[walk] == null) abuClips[walk] = abuClips[idle];
                if (abuClips[run] == null) abuClips[run] = abuClips[walk];
                if (abuClips[ci] == null) abuClips[ci] = abuClips[idle];
                if (abuClips[cw] == null) abuClips[cw] = abuClips[walk];
                // whatever the package still does not cover plays the nearest clip it does have, so a
                // body is never left holding a null. The count is real, not a number written by hand.
                int placeholders = 0;
                for (int i = 0; i < abuClips.Length; i++)
                {
                    if (abuClips[i] != null) continue;
                    placeholders++;
                    abuClips[i] = (i >= (int)A.StrafeL && i <= (int)A.CrouchRight) ? abuClips[walk] : abuClips[idle];
                }
                Debug.Log("ABU: clips loaded=" + allAbu.Length + ", idle=" + (abuClips[idle] != null) + ", placeholder_slots=" + placeholders + " of " + abuClips.Length);
            }
        }
        proto = Resources.Load<GameObject>("Models/Char/Superhero_Male_FullBody");
        var all = Resources.LoadAll<AnimationClip>("Models/Anim/UAL1_Standard");
        clips = new AnimationClip[clipNames.Length];
        for (int i = 0; i < clipNames.Length; i++)
            foreach (var c in all) if (!c.name.StartsWith("__") && (c.name == clipNames[i] || c.name.EndsWith("|" + clipNames[i]))) { clips[i] = c; break; }
        // the two crouch clips are new entries; a rig that lacks them plays the standing clip instead of a null
        if (clips[7] == null) clips[7] = clips[0];
        if (clips[8] == null) clips[8] = clips[1];
        // same rifle set as the soldier: the table is shared, so a slot left null here would refuse the
        // hero body outright rather than show a wrong pose
        FillRifle(clips);
    }

    static Transform Find(Transform t, string n)
    {
        if (t.name == n) return t;
        for (int i = 0; i < t.childCount; i++) { var r = Find(t.GetChild(i), n); if (r != null) return r; }
        return null;
    }

    public static Human Create(Transform parent, Material body, Material eyes, Material brow, Color tint, GameObject gunPrefab, int model = -1)
    {
        Load();
        // model: -1 keeps the old behaviour (whichever the build has), 0 asks for the geared soldier,
        // 1 for the second model, 2 for Karim's own mesh. A build missing the model that was asked for
        // still gets a character that moves, and the log names which one it fell back to.
        bool soldierOk = protoSoldier != null && soldierClips != null && soldierClips[0] != null;
        bool heroOk = proto != null && clips != null;
        if (heroOk) for (int i = 0; i < clips.Length; i++) if (clips[i] == null) { heroOk = false; break; }
        // Karim needs the soldier's clip library: his own mesh carries no animation
        bool joshOk = protoJosh != null && soldierClips != null && soldierClips[0] != null;
        bool abuOk = protoAbu != null && abuClips != null && abuClips[0] != null;
        bool useJosh = model == 2 && joshOk;
        bool useAbu = model == 3 && abuOk;
        // 4 is the Quantum body with the cap, 5 the bald one. Both are humanoid, so the soldier's own
        // clip library retargets onto them; neither brings an animation of its own.
        bool qaOk = protoQuantumA != null && soldierClips != null && soldierClips[0] != null;
        bool qbOk = protoQuantumB != null && soldierClips != null && soldierClips[0] != null;
        bool enemyOk = protoEnemyBody != null && soldierClips != null && soldierClips[0] != null;
        bool tacticalOk = protoTactical != null && soldierClips != null && soldierClips[0] != null;
        bool useQA = model == 4 && qaOk;
        bool useQB = model == 5 && qbOk;
        bool useEnemy = model == 6 && enemyOk;
        bool useTactical = model == ModelTactical && tacticalOk;
        bool useSoldier = soldierOk;
        if (model == 0) useSoldier = true;
        else if (model == 1) useSoldier = !heroOk;
        else if (model == 2) useSoldier = !joshOk;
        else if (model == 3) useSoldier = !abuOk;
        else if (model == 4) useSoldier = !qaOk;
        else if (model == 5) useSoldier = !qbOk;
        else if (model == 6) useSoldier = !enemyOk;
        else if (model == ModelTactical) useSoldier = !tacticalOk;
        bool useQuantum = useQA || useQB || useEnemy;
        // rigged: a mixamo model that plays a clip library rather than the superhero one
        bool rigged = useSoldier || useJosh || useAbu || useQuantum || useTactical;
        var src = useTactical ? protoTactical
                : useEnemy ? protoEnemyBody : useQB ? protoQuantumB : useQA ? protoQuantumA
                : useAbu ? protoAbu : useJosh ? protoJosh : (useSoldier ? protoSoldier : proto);
        if (src == null) return null;
        if (!rigged) for (int i = 0; i < clips.Length; i++) if (clips[i] == null) return null;
        // THE ENEMY BODY IS ONE LOOK, SO IT IS ONE SET OF MATERIALS. The three colour variants cycle so a
        // squad is not eight identical clones, but they also triple the material count and stop a group
        // batching: his decision is the same militia man for every one of them, so the enemy body always
        // takes variant 0 and a squad of six shares the same materials.
        int variant = (rigged && model != 6) ? soldierSeq++ % 3 : 0;
        var h = new Human(); h.root = parent; h.soldierMode = rigged; if (useAbu) h.ownClips = abuClips;
        var inst = UnityEngine.Object.Instantiate(src, parent, false); inst.name = "Visual";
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
        // the bones that tell us where his soles are, and how far the lowest of them sits above the
        // sole in this bind pose. Measured once, here, before the local bounds are inflated.
        h.footL = FindLike(inst.transform, "LeftFoot"); if (h.footL == null) h.footL = Find(inst.transform, "foot_l");
        h.footR = FindLike(inst.transform, "RightFoot"); if (h.footR == null) h.footR = Find(inst.transform, "foot_r");
        h.toeL = FindLike(inst.transform, "LeftToeBase"); if (h.toeL == null) h.toeL = Find(inst.transform, "ball_l");
        h.toeR = FindLike(inst.transform, "RightToeBase"); if (h.toeR == null) h.toeR = Find(inst.transform, "ball_r");
        // The sole is a fixed 6 cm: the boot is 10 cm tall and sits 2 cm proud of the foot bone, so the
        // lowest foot bone belongs 6 cm above the floor. This used to be measured against the skinned
        // renderer's bounds, and those bounds sit above the feet on the phone, which measured a sole of
        // about minus a leg length and sank every soldier into the ground up to his waist.
        h.sole = 0.06f;
        // and put him on the floor right here, from the same bones. The per-frame alignment only runs
        // once the game is playing, so a still taken before that had him sunk to the waist.
        {
            float low = float.MaxValue;
            if (h.footL != null) low = Mathf.Min(low, h.footL.position.y);
            if (h.footR != null) low = Mathf.Min(low, h.footR.position.y);
            if (h.toeL != null) low = Mathf.Min(low, h.toeL.position.y);
            if (h.toeR != null) low = Mathf.Min(low, h.toeR.position.y);
            if (low < float.MaxValue)
            {
                var lp = h.visual.localPosition;
                lp.y += (parent.position.y + h.sole) - low;
                h.visual.localPosition = lp;
                Debug.Log("SOLEALIGN " + parent.name + " low=" + low.ToString("F3") + " visLocalY=" + lp.y.ToString("F3"));
            }
        }
        Debug.Log("FEETBONES " + parent.name + " footL=" + (h.footL != null) + " footR=" + (h.footR != null) +
                  " toeL=" + (h.toeL != null) + " sole=" + h.sole.ToString("0.000"));
        AnimationClip[] useClips = clips;
        if (rigged)
        {
            useClips = new AnimationClip[soldierClips.Length];
            for (int i = 0; i < soldierClips.Length; i++) useClips[i] = soldierClips[i];
        }
        // the CC0 soldier brings its own 4K PBR maps; use them when the build produced the material
        var pbrMat = useSoldier ? Resources.Load<Material>("Models/Soldier/SoldierBody") : null;
        // The atlas covers the whole soldier, so the chosen colour has to reach it. A tinted copy of
        // the body material dyes the cloth and leaves the face alone; see SoldierDye.shader.
        var bodyMat = pbrMat != null ? DyeMat(pbrMat, tint) : null;
        foreach (var r in inst.GetComponentsInChildren<Renderer>())
        {
            if (useQuantum)
            {
                // The pack ships no textures: twelve temp-coloured materials, one per piece. The skin,
                // the eyes and the teeth keep their own colour and everything that is cloth or kit
                // takes the team's, so two squads are told apart at a glance.
                var qs = r.sharedMaterials; var qc = new Material[qs.Length];
                for (int i = 0; i < qs.Length; i++) qc[i] = QuantumMat(qs[i], tint, variant);
                r.sharedMaterials = qc;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                continue;
            }
            if (useTactical)
            {
                // the package brings its own 2k set and its own UV layout, so it wears its own material
                // rather than the soldier atlas. There is one player body, so the material is made once.
                if (tacticalMat == null) tacticalMat = Resources.Load<Material>("FpsMats/TacticalBody");
                if (tacticalMat != null)
                {
                    var tms = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                    for (int i = 0; i < tms.Length; i++) tms[i] = tacticalMat;
                    r.sharedMaterials = tms;
                }
                else if (!tacticalMatWarned)
                {
                    tacticalMatWarned = true;
                    Debug.LogWarning("TACTICAL: no FpsMats/TacticalBody material in this build, the body keeps the bare fbx material");
                }
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                continue;
            }
            if (rigged && (swatModel || useJosh))
            {
                // The SWAT model brings its own surface, and the soldier atlas is not its UV layout:
                // it keeps its own material and takes the chosen colour as a tint on it. The tint is
                // cached per material and colour, so a squad of eight does not build eight materials
                // for the same two colours.
                var sm = r.sharedMaterials; var sc = new Material[sm.Length];
                for (int i = 0; i < sm.Length; i++) sc[i] = TintMat(sm[i], tint);
                r.sharedMaterials = sc;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                continue;
            }
            if (useSoldier && bodyMat != null)
            {
                var pm = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                for (int i = 0; i < pm.Length; i++) pm[i] = bodyMat;
                r.sharedMaterials = pm;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                continue;
            }
            if (useSoldier)
            {
                // the model ships with no textures: dress it in generated camo uniform, dark helmet
                // and gunmetal gear, cycling three palettes so a squad is not eight identical clones
                var srcMats = r.sharedMaterials; var copy = new Material[srcMats.Length];
                for (int i = 0; i < srcMats.Length; i++) copy[i] = SoldierMat(srcMats[i] != null ? srcMats[i].name : "Body", tint, variant);
                r.sharedMaterials = copy;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                continue;
            }
            string n = r.name.ToLower();
            Material m = body;
            if (n.Contains("eyebrow")) m = brow; else if (n.Contains("eye")) m = eyes;
            var mi = new Material(m); if (m == body) mi.color = tint;
            var arr = new Material[r.sharedMaterials.Length]; for (int i = 0; i < arr.Length; i++) arr[i] = mi;
            r.sharedMaterials = arr;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        }
        // Recomputing the bounds from the animated vertices every frame also pins the renderer to
        // "always visible", so the animator never culls and a soldier behind the player still pays
        // for its skeleton and its shadow. Off, with the local bounds grown to cover the animation,
        // keeps the same silhouette and lets both the mesh and the skeleton be culled.
        foreach (var s in srs) { s.updateWhenOffscreen = false; var lb = s.localBounds; lb.size = lb.size * 1.8f; s.localBounds = lb; }
        h.rs = inst.GetComponentsInChildren<Renderer>();
        h.headBone = rigged ? FindLike(inst.transform, "Head") : Find(inst.transform, "Head");
        // THE RIGHT HAND, by every name the rigs in this project use. The old fallback was a bare
        // "hand", which matches LeftHand first in hierarchy order on most rigs and hangs the rifle
        // off the wrong arm: the weapon is then either hidden behind the body or floating beside the
        // shoulder with its laser still on. A model with no hand bone at all gets the forearm rather
        // than a guess, and the log names the model so a build can say which one it was.
        h.handBone = FindLike(inst.transform, "RightHand");
        if (h.handBone == null) h.handBone = FindLike(inst.transform, "hand_r");
        if (h.handBone == null) h.handBone = FindLike(inst.transform, "righthand");
        if (h.handBone == null) h.handBone = FindLike(inst.transform, "RightForeArm");
        if (h.handBone == null) h.handBone = FindLike(inst.transform, "LowerArm_R");
        var an = inst.GetComponent<Animator>(); if (an == null) an = inst.AddComponent<Animator>();
        an.runtimeAnimatorController = null; an.applyRootMotion = false; // off-screen soldiers stop evaluating their skeleton: on a phone that is a real frame back
                an.cullingMode = AnimatorCullingMode.CullCompletely;
        h.graph = PlayableGraph.Create("Human"); h.graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
        h.mix = AnimationMixerPlayable.Create(h.graph, useClips.Length);
        h.cp = new AnimationClipPlayable[useClips.Length]; h.tm = new float[useClips.Length]; h.wt = new float[useClips.Length];
        h.rt = new float[useClips.Length]; for (int i = 0; i < h.rt.Length; i++) h.rt[i] = 1f;
        for (int i = 0; i < useClips.Length; i++)
        {
            h.cp[i] = AnimationClipPlayable.Create(h.graph, useClips[i]); h.cp[i].SetSpeed(0);
            h.graph.Connect(h.cp[i], 0, h.mix, i); h.mix.SetInputWeight(i, i == 0 ? 1f : 0f);
        }
        h.wt[0] = 1f;
        h.want = new float[useClips.Length];
        var outp = AnimationPlayableOutput.Create(h.graph, "out", an); outp.SetSourcePlayable(h.mix);
        h.graph.Play();
        if (gunPrefab != null)
        {
            var holder = new GameObject("GunHolder").transform; holder.SetParent(parent, false);
            var g = UnityEngine.Object.Instantiate(gunPrefab); g.name = "EnemyGun";
            var gripAt = new Vector3(0f, 0.02f, 0.04f);
            // 0.30 m is shorter than the player's pistol (0.40 in GunLen), so the enemy weapon
            // rendered as a stub of a black bar. A rifle is a rifle: the same 0.90 the player's
            // rifle-class weapons use.
            var gunRig = Models.FitGun(g, holder, 0.90f, gripAt);
            // MUZZLE: an empty child at the barrel's end, in the gun's own space (barrel on +Z), so the
            // flash and tracer can start from the weapon itself. The name is a contract with FpsGame.
            var muzzleGo = new GameObject("Muzzle").transform; muzzleGo.SetParent(holder, false);
            muzzleGo.localPosition = gunRig.muzzle; muzzleGo.localRotation = Quaternion.identity;
            // GRIP: the gun hangs off the right-hand bone, so it moves and turns with the hand in the
            // same frame the animation does; nothing re-places it afterwards. The offset is measured
            // once, with the skeleton posed by the idle clip (the pistol hold), because in the bind
            // pose the arm points sideways and a rotation taken there would be wrong in every hold.
            if (h.handBone == null)
            {
                // loud on purpose: the humanoid model's hand bone is found by name, and a model that
                // lacks it must not silently leave the gun at the soldier's feet
                Debug.LogWarning("HUMANGUN no hand bone found in " + inst.name + ": the gun is hung on the body at chest height");
                holder.localPosition = new Vector3(0.18f, 1.2f, 0.3f);
            }
            else
            {
                try { h.graph.Evaluate(0f); } catch (System.Exception ex) { Debug.LogWarning("HUMANGUN pose sample failed: " + ex.Message); }
                Quaternion worldRot = parent.rotation;            // barrel along the soldier's forward
                Vector3 worldPos = h.handBone.position + parent.forward * 0.02f - worldRot * gripAt;
                // The Quantum rig carries a WeaponSocket under the right hand that no mesh is weighted
                // to, so the weapon hangs off the socket the pack authored instead of off the wrist.
                var sock = h.handBone.Find("WeaponSocket");
                var hangOn = sock != null ? sock : h.handBone;
                holder.SetParent(hangOn, true);
                holder.rotation = worldRot; holder.position = worldPos;
                // AND IT IS RE-AIMED EVERY FRAME. The rotation above is taken once, from the bind pose;
                // after that the walk and aim clips turn the hand bone underneath the rifle and the gun
                // swings with it, which is what "they hold the rifle horizontally" is. The position still
                // follows the hand, so the rifle stays in it, but the barrel keeps pointing where the
                // soldier faces instead of wherever the wrist happened to end up.
                var aim = holder.gameObject.AddComponent<AimAlong>();
                aim.target = parent;
                Debug.Log("HUMANGUN " + inst.name + " gun on bone " + hangOn.name + " local " + holder.localPosition.ToString("F3") + " euler " + holder.localEulerAngles.ToString("F0"));
            }
            // the PBR weapon packs ship without materials, so pull the one the editor built for it
            var gm = GunMats.Get(gunPrefab.name);
            if (gm != null)
                foreach (var gr in g.GetComponentsInChildren<Renderer>())
                {
                    var garr = new Material[Mathf.Max(1, gr.sharedMaterials.Length)];
                    for (int i = 0; i < garr.Length; i++) garr[i] = gm;
                    gr.sharedMaterials = garr;
                }
            foreach (var c in g.GetComponentsInChildren<Collider>()) UnityEngine.Object.Destroy(c);
            h.gun = holder.gameObject;
        }
        // A body that carries its own kit is not dressed again: the Quantum soldier already wears its
        // cap, vest, pouches and patch, and a box backpack on top of them is the same box he called out.
        bool plainBody = !useSoldier && !useQuantum;
        if (plainBody) { try { DressMesh(inst, tint); } catch (System.Exception ex) { Debug.LogWarning("Cloth: " + ex.Message); } }
        // the box kit backpack is a box: he called it out on sight. The soldier model carries its own
        // gear, so the boxes only go on the fallback body that has none.
        try { if (plainBody) Pack(inst.transform, tint); } catch (System.Exception ex) { Debug.LogWarning("Pack: " + ex.Message); }
        // the light body, bound to the bones the full one has just built. One line per body in LodFor,
        // so a body that arrives with a light copy of its own needs nothing here.
        {
            var lodSrc = rigged ? LodFor(model) : null;
            if (lodSrc != null) BuildBodyLod(inst, lodSrc, tint, variant);
        }
        h.rs = inst.GetComponentsInChildren<Renderer>();
        h.visualBase = h.visual.localPosition; h.visualBaseRot = h.visual.localRotation;
        h.ok = true;
        return h;
    }

    // ---- military kit: helmet, plate carrier with pouches, belt, shoulder pads, gloves, boots.
    // Built in bone space so every piece follows the animation. Sizes are world metres and are
    // divided by the bone's lossy scale, so a rig with 0.01 or 100 scale still fits.
    static Material gearCacheMat;
    static Material GearMat(Color c, float gloss)
    {
        var m = new Material(Shader.Find("Standard"));
        m.color = c;
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", gloss);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.05f);
        return m;
    }

    // ---------------------------------------------------------------- soldier materials
    // The SWAT model ships without textures, so the uniform, gear and weapon materials are made
    // here: a procedurally generated camo albedo per variant, with roughness and metalness set to
    // real values. Three palettes cycle so a squad never looks like clones of one soldier.
    static readonly Dictionary<string, Material> solMats = new Dictionary<string, Material>();
    // Keyed by the palette variant and the chosen colour. The colour is baked into the cloth, so a
    // cache keyed by the variant alone handed the same camo back after he picked another colour.
    static readonly Dictionary<string, Texture2D> camoTex = new Dictionary<string, Texture2D>();
    static int soldierSeq;

    static readonly Color[][] Palettes = {
        new[]{ new Color(0.19f, 0.22f, 0.15f), new Color(0.10f, 0.12f, 0.09f), new Color(0.30f, 0.31f, 0.22f) },   // olive woodland
        new[]{ new Color(0.33f, 0.29f, 0.20f), new Color(0.19f, 0.16f, 0.12f), new Color(0.46f, 0.41f, 0.30f) },   // desert tan
        new[]{ new Color(0.17f, 0.19f, 0.21f), new Color(0.09f, 0.10f, 0.12f), new Color(0.29f, 0.32f, 0.35f) }    // urban grey
    };

    static Texture2D Camo(int variant, Color team)
    {
        Texture2D t;
        string key = variant + "|" + ColorUtility.ToHtmlStringRGB(team);
        if (camoTex.TryGetValue(key, out t) && t != null) return t;
        var pal = Palettes[Mathf.Abs(variant) % Palettes.Length];
        // the chosen colour carries the cloth instead of hinting at it: at 0.18 the uniform hardly moved
        Color a = Color.Lerp(pal[0], team, 0.62f), b = Color.Lerp(pal[1], team, 0.34f), c = Color.Lerp(pal[2], team, 0.34f);
        const int S = 256;
        var px = new Color[S * S];
        for (int i = 0; i < px.Length; i++) px[i] = a;
        var rnd = new System.Random(101 + variant);
        for (int k = 0; k < 90; k++)
        {
            int cx = rnd.Next(S), cy = rnd.Next(S), r = 5 + rnd.Next(20);
            var col = rnd.Next(2) == 0 ? b : c;
            for (int y = -r; y <= r; y++)
                for (int x = -r; x <= r; x++)
                {
                    if (x * x + y * y > r * r) continue;
                    int ix = ((cx + x) % S + S) % S, iy = ((cy + y) % S + S) % S;
                    px[iy * S + ix] = col;
                }
        }
        // fine weave so the cloth is not flat colour up close
        for (int i = 0; i < px.Length; i++)
        {
            float n = ((i * 7919) % 13) / 13f - 0.5f;
            px[i] = new Color(Mathf.Clamp01(px[i].r + n * 0.045f), Mathf.Clamp01(px[i].g + n * 0.045f), Mathf.Clamp01(px[i].b + n * 0.045f), 1f);
        }
        t = new Texture2D(S, S, TextureFormat.RGBA32, true);
        t.SetPixels(px); t.wrapMode = TextureWrapMode.Repeat; t.filterMode = FilterMode.Trilinear; t.Apply(true);
        camoTex[key] = t;
        return t;
    }

    // The Quantum pack's own twelve materials, coloured here. Its temp colours are a flat grey, so
    // every man on the field would look the same and the two teams could not be told apart. The skin,
    // the eyes and the teeth keep their own colour, because a camo face reads as a mask; the cloth and
    // the kit take the team's. Cached like the soldier's materials: a squad of eight must not build
    // eight copies of the same twelve.
    static Material QuantumMat(Material src, Color team, int variant)
    {
        string name = src != null ? src.name : "Body";
        string key = "Q|" + name + "|" + variant + "|" + ColorUtility.ToHtmlStringRGB(team);
        Material m;
        if (solMats.TryGetValue(key, out m) && m != null) return m;
        string n = name.ToLower();
        // the piece's own colour where the piece is skin: the enemy's skin is authored darker than the
        // player's, and flattening both to one tone makes the two men the same man
        Color own = src != null && src.HasProperty("_Color") ? src.color : new Color(0.64f, 0.49f, 0.38f);
        bool skin = n.Contains("skin") || n.Contains("arms")
                    || (n.Contains("head") && !n.Contains("gear") && !n.Contains("helmet"));
        if (skin)
        {
            m = GearMat(own, 0.22f);
        }
        else if (n.Contains("eye") || n.Contains("iris") || n.Contains("lash") || n.Contains("teeth"))
        {
            m = GearMat(new Color(0.09f, 0.08f, 0.07f), 0.20f);
        }
        else if (n.Contains("weapon"))
        {
            m = GearMat(new Color(0.075f, 0.078f, 0.082f), 0.55f);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.65f);
        }
        else
        {
            m = new Material(Shader.Find("Standard"));
            m.SetTexture("_MainTex", Camo(variant, team));
            m.SetTextureScale("_MainTex", new Vector2(3f, 3f));
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.28f);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.0f);
        }
        solMats[key] = m;
        return m;
    }

    // The light body, hung on the full one.
    //
    // SoldierA_LOD1 is the same skeleton with the finger and twist bones and the loose kit taken out:
    // 15,246 triangles against 59,279, and 22 bones against 276. It is bound to the full body's own
    // bone transforms by name, so both meshes are driven by one animation and there is no second rig
    // to keep in step. The light file's own skeleton is thrown away, because the only transforms it
    // needs are the ones already standing there. A LODGroup does the switching and the cull; it is
    // Unity's own path, not a per-frame script measuring distance.
    //
    // A light body whose bones do not all bind is dropped and the log says so: one standing in the
    // bind pose beside an animated one would read worse than no light body at all.
    // Which light copy belongs to which body. A body with no line here is drawn at full detail at
    // every distance, which is what every body except the Quantum one does.
    static GameObject LodFor(int model)
    {
        if (model == 4) return protoQuantumLod;
        if (model == 6) return protoEnemyLod;
        return null;
    }

    static void BuildBodyLod(GameObject inst, GameObject lodSrc, Color tint, int variant)
    {
        if (lodSrc == null) return;
        try
        {
            var map = new Dictionary<string, Transform>();
            foreach (var t in inst.GetComponentsInChildren<Transform>(true))
                if (!map.ContainsKey(t.name)) map[t.name] = t;
            var full = inst.GetComponentsInChildren<SkinnedMeshRenderer>();
            if (full.Length == 0) { Debug.LogWarning("QUANTUMLOD no skinned mesh on the full body"); return; }
            var tmp = UnityEngine.Object.Instantiate(lodSrc, inst.transform, false);
            tmp.name = "LOD1src";
            var tmpSmrs = tmp.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (tmpSmrs.Length == 0)
            {
                UnityEngine.Object.Destroy(tmp);
                Debug.LogWarning("QUANTUMLOD the light body has no skinned mesh");
                return;
            }
            var light = new List<Renderer>();
            int bound = 0, missing = 0;
            foreach (var s in tmpSmrs)
            {
                var go = new GameObject("LOD1_" + s.name);
                go.transform.SetParent(inst.transform, false);
                var r = go.AddComponent<SkinnedMeshRenderer>();
                r.sharedMesh = s.sharedMesh;
                var from = s.bones; var to = new Transform[from.Length];
                for (int i = 0; i < from.Length; i++)
                {
                    Transform hit;
                    if (from[i] != null && map.TryGetValue(from[i].name, out hit)) { to[i] = hit; bound++; }
                    else { to[i] = from[i]; missing++; }
                }
                r.bones = to;
                if (s.rootBone != null)
                {
                    Transform rb;
                    r.rootBone = map.TryGetValue(s.rootBone.name, out rb) ? rb : s.rootBone;
                }
                // the same colours the full body was given, from the light body's own material names,
                // so the two meshes do not change colour at the switch
                var sm = s.sharedMaterials; var qm = new Material[Mathf.Max(1, sm.Length)];
                for (int i = 0; i < qm.Length; i++) qm[i] = QuantumMat(sm.Length > 0 ? sm[i] : null, tint, variant);
                r.sharedMaterials = qm;
                r.updateWhenOffscreen = false;
                var lb = s.localBounds; lb.size = lb.size * 1.8f; r.localBounds = lb;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                light.Add(r);
            }
            UnityEngine.Object.Destroy(tmp);
            if (missing > 0)
            {
                foreach (var r in light) UnityEngine.Object.Destroy(r.gameObject);
                Debug.LogWarning("QUANTUMLOD light body dropped: " + missing + " of " + (bound + missing) + " bones did not match the full rig");
                return;
            }
            var lg = inst.AddComponent<LODGroup>();
            lg.SetLODS(new LOD[] {
                new LOD(LodFullAbove, full),
                new LOD(LodLightAbove, light.ToArray()),
                new LOD(LodCullBelow, new Renderer[0]) });
            lg.RecalculateBounds();
            Debug.Log("QUANTUMLOD " + inst.name + " bones=" + bound + " lod0=" + full.Length + " lod1=" + light.Count
                      + " switch=" + LodFullAbove.ToString("0.00") + "/" + LodLightAbove.ToString("0.00") + " cull=" + LodCullBelow.ToString("0.00"));
        }
        catch (System.Exception ex) { Debug.LogWarning("QUANTUMLOD failed: " + ex.Message); }
    }

    static readonly Dictionary<string, Material> dyeMats = new Dictionary<string, Material>();
    static readonly Dictionary<string, Material> tintMats = new Dictionary<string, Material>();

    // The chosen colour on a model that brings its own material: a copy with the colour multiplied
    // in, cached by the source material and the colour.
    // Only when the material has a texture for the colour to sit under: with no map the material
    // colour is the whole body, face included, and a tint would colour his face. The SWAT model
    // carries two maps, one for the body and one for the head, so the head is left alone and the
    // chosen colour lands on the uniform.
    static Material TintMat(Material src, Color team)
    {
        if (src == null) return SoldierMat("Body", team, 0);
        var tex = src.HasProperty("_MainTex") ? src.GetTexture("_MainTex") : null;
        if (tex == null) return src;
        // The head is its own material and its own map, so the face keeps its own colour and the
        // uniform takes his: the colour goes on the cloth and nothing else.
        string id = ((src.name ?? "") + " " + (tex.name ?? "")).ToLowerInvariant();
        if (id.Contains("head") || id.Contains("face") || id.Contains("skin")) return src;
        const float k = 0.35f;
        string key = src.name + "#" + ColorUtility.ToHtmlStringRGB(team) + "#" + k;
        Material m;
        if (tintMats.TryGetValue(key, out m) && m != null) return m;
        m = new Material(src);
        m.name = "Tint_" + key;
        if (m.HasProperty("_Color"))
            m.color = Color.Lerp(Color.white, new Color(team.r, team.g, team.b, 1f), k);
        tintMats[key] = m;
        return m;
    }

    // A copy of the soldier's PBR material with the chosen colour on it. The dye goes through the
    // atlas and only the green side takes it, so the uniform changes and the face does not.
    static Material DyeMat(Material src, Color team)
    {
        if (src == null) return null;
        string key = ColorUtility.ToHtmlStringRGB(team);
        Material m;
        if (dyeMats.TryGetValue(key, out m) && m != null) return m;
        var sh = Shader.Find("Blackout/SoldierDye");
        if (sh == null) return src; // no dye shader in this build: the plain body is the safe fallback
        m = new Material(sh);
        m.name = "SoldierBody_" + key;
        m.SetTexture("_MainTex", src.GetTexture("_MainTex"));
        var bp = src.GetTexture("_BumpMap"); if (bp != null) m.SetTexture("_BumpMap", bp);
        var mg = src.GetTexture("_MetallicGlossMap"); if (mg != null) m.SetTexture("_MetallicGlossMap", mg);
        m.SetColor("_Dye", DyeColor(team));
        m.SetFloat("_DyeAmount", 0.90f);
        dyeMats[key] = m;
        return m;
    }

    // The palette is stored dark so it reads on a phone at night; a multiply needs the hue at full
    // strength or every choice comes out as the same dark grey.
    static Color DyeColor(Color team)
    {
        float mx = Mathf.Max(team.r, Mathf.Max(team.g, team.b));
        if (mx <= 0.001f) return Color.white;
        return new Color(team.r / mx, team.g / mx, team.b / mx, 1f);
    }

    static Material SoldierMat(string name, Color team, int variant)
    {
        string key = name + "|" + variant + "|" + ColorUtility.ToHtmlStringRGB(team);
        Material m;
        if (solMats.TryGetValue(key, out m) && m != null) return m;
        string n = (name ?? "").ToLower();
        if (n.Contains("eyelash") || n.Contains("eye"))
        {
            m = GearMat(new Color(0.10f, 0.08f, 0.07f), 0.2f);
        }
        else if (n.Contains("ksvr") || n.Contains("gun") || n.Contains("vector") || n.Contains("weapon"))
        {
            m = GearMat(new Color(0.075f, 0.078f, 0.082f), 0.55f);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.65f);
        }
        else if (n.Contains("headgear") || n.Contains("helmet"))
        {
            m = GearMat(new Color(0.11f, 0.12f, 0.11f), 0.40f);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.25f);
        }
        else
        {
            m = new Material(Shader.Find("Standard"));
            var tex = Camo(variant, team);
            m.SetTexture("_MainTex", tex);
            m.SetTextureScale("_MainTex", new Vector2(3f, 3f));
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.28f);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.0f);
        }
        solMats[key] = m;
        return m;
    }

    static Transform Kit(Transform bone, string name, Vector3 worldSize, Vector3 worldOffset, Material m, Vector3 euler)
    {
        if (bone == null) return null;
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        UnityEngine.Object.Destroy(g.GetComponent<Collider>());
        g.name = name;
        g.transform.SetParent(bone, false);
        Vector3 ls = bone.lossyScale;
        float kx = Mathf.Abs(ls.x) > 1e-4f ? ls.x : 1f, ky = Mathf.Abs(ls.y) > 1e-4f ? ls.y : 1f, kz = Mathf.Abs(ls.z) > 1e-4f ? ls.z : 1f;
        g.transform.localScale = new Vector3(worldSize.x / kx, worldSize.y / ky, worldSize.z / kz);
        g.transform.localPosition = new Vector3(worldOffset.x / kx, worldOffset.y / ky, worldOffset.z / kz);
        g.transform.localRotation = Quaternion.Euler(euler);
        var r = g.GetComponent<Renderer>(); r.sharedMaterial = m;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        return g.transform;
    }

    public static void Bloody(Transform visual, float amount)
    {
        if (visual == null || amount <= 0f) return;
        var blood = new Color(0.30f, 0.035f, 0.03f, 1f);
        foreach (var r in visual.GetComponentsInChildren<Renderer>())
        {
            if (r == null) continue;
            var mats = r.materials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null || !mats[i].HasProperty("_Color")) continue;
                mats[i].color = Color.Lerp(mats[i].color, blood, Mathf.Clamp01(amount));
                if (mats[i].HasProperty("_Glossiness")) mats[i].SetFloat("_Glossiness", Mathf.Min(mats[i].GetFloat("_Glossiness"), 0.25f));
            }
            r.materials = mats;
        }
    }

    static Transform Bone(Transform t, params string[] names)
    {
        foreach (var n in names) { var r = Find(t, n); if (r != null) return r; }
        foreach (var n in names) { var r = FindLike(t, n); if (r != null) return r; }
        return null;
    }

    // Assault pack, bedroll, thigh holster and knife sheath. Works on both rigs: UAL1 bone names and
    // the Mixamo skeleton of the SWAT model, so the soldier always carries his kit.
    public static void Pack(Transform visual, Color uniform)
    {
        if (visual == null) return;
        var cloth = GearMat(new Color(uniform.r * 0.9f, uniform.g * 0.9f, uniform.b * 0.9f, 1f), 0.22f);
        var gear = GearMat(new Color(0.09f, 0.10f, 0.09f, 1f), 0.3f);
        var strap = GearMat(new Color(0.055f, 0.055f, 0.05f, 1f), 0.35f);
        var accent = GearMat(new Color(Mathf.Clamp01(uniform.r * 1.7f), Mathf.Clamp01(uniform.g * 1.7f), Mathf.Clamp01(uniform.b * 1.7f), 1f), 0.12f);
        var spine = Bone(visual, "spine_03", "Spine2", "spine_02", "Spine1", "Spine");
        var thighR = Bone(visual, "thigh_r", "RightUpLeg");
        var thighL = Bone(visual, "thigh_l", "LeftUpLeg");
        Kit(spine, "Backpack", new Vector3(0.30f, 0.335f, 0.175f), new Vector3(0f, -0.015f, -0.245f), cloth, Vector3.zero);
        Kit(spine, "BackpackFlap", new Vector3(0.315f, 0.115f, 0.195f), new Vector3(0f, 0.125f, -0.245f), gear, Vector3.zero);
        Kit(spine, "BackpackPouch", new Vector3(0.155f, 0.155f, 0.085f), new Vector3(0f, -0.115f, -0.345f), cloth, Vector3.zero);
        Kit(spine, "BackpackBuckle", new Vector3(0.055f, 0.035f, 0.03f), new Vector3(0f, -0.055f, -0.375f), accent, Vector3.zero);
        Kit(spine, "StrapL", new Vector3(0.05f, 0.30f, 0.032f), new Vector3(-0.145f, 0.055f, 0.13f), strap, new Vector3(0f, 0f, 7f));
        Kit(spine, "StrapR", new Vector3(0.05f, 0.30f, 0.032f), new Vector3(0.145f, 0.055f, 0.13f), strap, new Vector3(0f, 0f, -7f));
        Kit(spine, "Bedroll", new Vector3(0.335f, 0.085f, 0.105f), new Vector3(0f, -0.205f, -0.25f), accent, Vector3.zero);
        Kit(thighR, "Holster", new Vector3(0.095f, 0.185f, 0.085f), new Vector3(0.015f, -0.115f, 0.01f), gear, Vector3.zero);
        Kit(thighR, "HolsterGrip", new Vector3(0.055f, 0.075f, 0.05f), new Vector3(0.015f, 0.005f, 0.01f), strap, Vector3.zero);
        Kit(thighL, "Sheath", new Vector3(0.07f, 0.20f, 0.05f), new Vector3(-0.01f, -0.125f, 0.02f), gear, Vector3.zero);
        Kit(thighL, "SheathHandle", new Vector3(0.035f, 0.10f, 0.04f), new Vector3(-0.01f, 0.01f, 0.02f), strap, Vector3.zero);
    }

    public static void Dress(Transform visual, Color uniform)
    {
        var cloth = GearMat(uniform * 0.9f, 0.12f);
        var gear = GearMat(new Color(uniform.r * 0.55f, uniform.g * 0.55f, uniform.b * 0.6f, 1f), 0.18f);
        var boot = GearMat(new Color(0.055f, 0.055f, 0.06f, 1f), 0.3f);
        var accent = GearMat(new Color(Mathf.Clamp01(uniform.r * 1.9f), Mathf.Clamp01(uniform.g * 1.9f), Mathf.Clamp01(uniform.b * 1.9f), 1f), 0.1f);
        var head = Bone(visual, "Head");
        var spine = Bone(visual, "spine_03", "Spine2", "spine_02", "Spine1", "Spine");
        var pelvis = Bone(visual, "pelvis", "Hips");
        var armL = Bone(visual, "upperarm_l", "LeftArm"); var armR = Bone(visual, "upperarm_r", "RightArm");
        var handL = Bone(visual, "hand_l", "LeftHand"); var handR = Bone(visual, "hand_r", "RightHand");
        var footL = Bone(visual, "foot_l", "LeftFoot"); var footR = Bone(visual, "foot_r", "RightFoot");
        var calfL = Bone(visual, "calf_l", "LeftLeg"); var calfR = Bone(visual, "calf_r", "RightLeg");
        var thighL = Bone(visual, "thigh_l", "LeftUpLeg"); var thighR = Bone(visual, "thigh_r", "RightUpLeg");
        // helmet + brim + side rails
        Kit(head, "Helmet", new Vector3(0.235f, 0.155f, 0.255f), new Vector3(0f, 0.075f, 0.005f), gear, Vector3.zero);
        Kit(head, "HelmetBrim", new Vector3(0.25f, 0.028f, 0.30f), new Vector3(0f, 0.008f, 0.02f), gear, Vector3.zero);
        Kit(head, "HelmetRail", new Vector3(0.26f, 0.03f, 0.05f), new Vector3(0f, 0.055f, 0.11f), boot, Vector3.zero);
        // plate carrier, pouches, team patch
        Kit(spine, "Vest", new Vector3(0.375f, 0.40f, 0.255f), new Vector3(0f, 0.01f, 0.01f), gear, Vector3.zero);
        Kit(spine, "Pouch1", new Vector3(0.10f, 0.115f, 0.055f), new Vector3(-0.10f, -0.10f, 0.145f), cloth, Vector3.zero);
        Kit(spine, "Pouch2", new Vector3(0.10f, 0.115f, 0.055f), new Vector3(0f, -0.10f, 0.15f), cloth, Vector3.zero);
        Kit(spine, "Pouch3", new Vector3(0.10f, 0.115f, 0.055f), new Vector3(0.10f, -0.10f, 0.145f), cloth, Vector3.zero);
        Kit(spine, "Patch", new Vector3(0.075f, 0.06f, 0.02f), new Vector3(-0.135f, 0.12f, 0.135f), accent, Vector3.zero);
        Kit(spine, "BackPlate", new Vector3(0.30f, 0.30f, 0.05f), new Vector3(0f, 0.02f, -0.135f), gear, Vector3.zero);
        // assault pack on the back: body, top flap, side pouch, shoulder straps, bedroll
        Kit(spine, "Backpack", new Vector3(0.30f, 0.335f, 0.175f), new Vector3(0f, -0.015f, -0.245f), cloth, Vector3.zero);
        Kit(spine, "BackpackFlap", new Vector3(0.315f, 0.115f, 0.195f), new Vector3(0f, 0.125f, -0.245f), gear, Vector3.zero);
        Kit(spine, "BackpackPouch", new Vector3(0.155f, 0.155f, 0.085f), new Vector3(0f, -0.115f, -0.345f), cloth, Vector3.zero);
        Kit(spine, "BackpackBuckle", new Vector3(0.055f, 0.035f, 0.03f), new Vector3(0f, -0.055f, -0.375f), accent, Vector3.zero);
        Kit(spine, "StrapL", new Vector3(0.05f, 0.30f, 0.032f), new Vector3(-0.145f, 0.055f, 0.13f), boot, new Vector3(0f, 0f, 7f));
        Kit(spine, "StrapR", new Vector3(0.05f, 0.30f, 0.032f), new Vector3(0.145f, 0.055f, 0.13f), boot, new Vector3(0f, 0f, -7f));
        Kit(spine, "Bedroll", new Vector3(0.335f, 0.085f, 0.105f), new Vector3(0f, -0.205f, -0.25f), accent, Vector3.zero);
        // holster on the right thigh, knife sheath on the left
        Kit(thighR, "Holster", new Vector3(0.095f, 0.185f, 0.085f), new Vector3(0.015f, -0.115f, 0.01f), boot, Vector3.zero);
        Kit(thighR, "HolsterGrip", new Vector3(0.055f, 0.075f, 0.05f), new Vector3(0.015f, 0.005f, 0.01f), gear, Vector3.zero);
        Kit(thighL, "Sheath", new Vector3(0.07f, 0.20f, 0.05f), new Vector3(-0.01f, -0.125f, 0.02f), boot, Vector3.zero);
        Kit(thighL, "SheathHandle", new Vector3(0.035f, 0.10f, 0.04f), new Vector3(-0.01f, 0.01f, 0.02f), gear, Vector3.zero);
        // belt
        Kit(pelvis, "Belt", new Vector3(0.345f, 0.075f, 0.255f), new Vector3(0f, 0.045f, 0f), boot, Vector3.zero);
        // shoulder pads + team band
        Kit(armL, "ShoulderL", new Vector3(0.135f, 0.105f, 0.145f), new Vector3(0f, 0.075f, 0f), gear, Vector3.zero);
        Kit(armR, "ShoulderR", new Vector3(0.135f, 0.105f, 0.145f), new Vector3(0f, 0.075f, 0f), gear, Vector3.zero);
        Kit(armL, "BandL", new Vector3(0.14f, 0.032f, 0.15f), new Vector3(0f, 0.02f, 0f), accent, Vector3.zero);
        Kit(armR, "BandR", new Vector3(0.14f, 0.032f, 0.15f), new Vector3(0f, 0.02f, 0f), accent, Vector3.zero);
        // gloves
        Kit(handL, "GloveL", new Vector3(0.085f, 0.085f, 0.13f), new Vector3(0f, 0.03f, 0.03f), boot, Vector3.zero);
        Kit(handR, "GloveR", new Vector3(0.085f, 0.085f, 0.13f), new Vector3(0f, 0.03f, 0.03f), boot, Vector3.zero);
        // trousers over thighs and calves, boots, knee pads
        Kit(thighL, "TrouserL", new Vector3(0.175f, 0.36f, 0.185f), new Vector3(0f, -0.16f, 0f), cloth, Vector3.zero);
        Kit(thighR, "TrouserR", new Vector3(0.175f, 0.36f, 0.185f), new Vector3(0f, -0.16f, 0f), cloth, Vector3.zero);
        Kit(calfL, "ShinL", new Vector3(0.155f, 0.30f, 0.16f), new Vector3(0f, -0.13f, 0f), cloth, Vector3.zero);
        Kit(calfR, "ShinR", new Vector3(0.155f, 0.30f, 0.16f), new Vector3(0f, -0.13f, 0f), cloth, Vector3.zero);
        Kit(calfL, "KneeL", new Vector3(0.13f, 0.11f, 0.09f), new Vector3(0f, -0.02f, 0.075f), gear, Vector3.zero);
        Kit(calfR, "KneeR", new Vector3(0.13f, 0.11f, 0.09f), new Vector3(0f, -0.02f, 0.075f), gear, Vector3.zero);
        Kit(footL, "BootL", new Vector3(0.115f, 0.10f, 0.27f), new Vector3(0f, 0.02f, 0.055f), boot, Vector3.zero);
        Kit(footR, "BootR", new Vector3(0.115f, 0.10f, 0.27f), new Vector3(0f, 0.02f, 0.055f), boot, Vector3.zero);
    }

    // Fitted clothing cut from the soldier's own body mesh: the uniform is the body surface pushed
    // out a few centimetres along its normals, split into vest / sleeves / trousers / boots and
    // skinned with the same bones, so it moves exactly like the body instead of sitting on it as boxes.
    public static void DressMesh(GameObject go, Color uniform)
    {
        var sr = go.GetComponentInChildren<SkinnedMeshRenderer>();
        if (sr == null || sr.sharedMesh == null || !sr.sharedMesh.isReadable) return;
        var m = sr.sharedMesh;
        var verts = m.vertices; var norms = m.normals;
        if (verts == null || verts.Length == 0 || norms == null || norms.Length != verts.Length) return;
        var b = m.bounds;
        float h0 = b.min.y, H = Mathf.Max(0.01f, b.size.y);
        var vs = new Vector3[verts.Length];
        for (int i = 0; i < verts.Length; i++)
        {
            float ny = (verts[i].y - h0) / H, ax = Mathf.Abs(verts[i].x);
            float off;
            if (ny >= 0.905f && norms[i].y > -0.15f) off = 0.030f;   // helmet shell over the skull
            else if (ny < 0.085f) off = 0.035f;                      // boots
            else if (ny < 0.50f) off = 0.026f;                       // trousers
            else if (ny < 0.82f) off = ax < 0.20f ? 0.058f : 0.022f; // plate carrier over the chest, sleeves on the arms
            else off = 0.0f;                                         // face and neck stay skin
            vs[i] = verts[i] + norms[i] * (off * H / 1.8f);
        }
        var groups = new List<int>[5];
        for (int i = 0; i < 5; i++) groups[i] = new List<int>();
        for (int sm = 0; sm < m.subMeshCount; sm++)
        {
            var idx = m.GetTriangles(sm);
            for (int i = 0; i + 2 < idx.Length; i += 3)
            {
                var c = (verts[idx[i]] + verts[idx[i + 1]] + verts[idx[i + 2]]) / 3f;
                float ny = (c.y - h0) / H, ax = Mathf.Abs(c.x);
                var cn = (norms[idx[i]] + norms[idx[i + 1]] + norms[idx[i + 2]]) / 3f;
                int g;
                if (ny >= 0.905f && cn.y > -0.15f) g = 4;
                else if (ny < 0.085f) g = 3;
                else if (ny < 0.50f) g = 2;
                else if (ny < 0.82f) g = ax < 0.20f ? 0 : 1;
                else continue;
                groups[g].Add(idx[i]); groups[g].Add(idx[i + 1]); groups[g].Add(idx[i + 2]);
            }
        }
        var mesh = UnityEngine.Object.Instantiate(m);
        mesh.name = "Uniform";
        mesh.vertices = vs;
        mesh.normals = norms;
        mesh.subMeshCount = 5;
        for (int i = 0; i < 5; i++) mesh.SetTriangles(groups[i], i, false);
        mesh.RecalculateBounds();
        var matVest = GearMat(new Color(uniform.r * 0.62f, uniform.g * 0.62f, uniform.b * 0.68f, 1f), 0.18f);
        var matSleeve = GearMat(uniform, 0.1f);
        var matTrouser = GearMat(new Color(uniform.r * 0.78f, uniform.g * 0.78f, uniform.b * 0.8f, 1f), 0.1f);
        var matBoot = GearMat(new Color(0.055f, 0.055f, 0.06f, 1f), 0.3f);
        var matHelmet = GearMat(new Color(uniform.r * 0.45f, uniform.g * 0.45f, uniform.b * 0.5f, 1f), 0.35f);
        var sr2 = sr.gameObject.AddComponent<SkinnedMeshRenderer>();
        sr2.sharedMesh = mesh;
        sr2.bones = sr.bones;
        sr2.rootBone = sr.rootBone;
        sr2.sharedMaterials = new Material[] { matVest, matSleeve, matTrouser, matBoot, matHelmet };
        sr2.updateWhenOffscreen = false; var lb2 = sr2.localBounds; lb2.size = lb2.size * 1.8f; sr2.localBounds = lb2;
        sr2.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
    }

    public void SetBase(A a) { if (!dead) baseA = a; }
    public void Play(A a) { if (dead) return; one = a; float len = cps(a).length; oneT = Mathf.Min(len, a == A.Shoot ? 0.5f : a == A.Reload ? 2.0f : 0.7f); tm[(int)a] = 0; }
    // The clip behind an enum value, by index. It used to fold Aim, Shoot, Hit and Death onto the idle
    // clip, so their loop lengths came from a nine second clip; the index is the enum value now and
    // the clamp is only there for the older models whose library is shorter.
    // A character can bring its own library: Abu Selim's clips are authored on the Mixamo rig and
    // cannot play the soldier's Quaternius set. Null means the shared library, which is every other
    // body in the game.
    public AnimationClip[] ownClips;
    AnimationClip cps(A a)
    {
        int i = (int)a;
        if (ownClips != null) return ownClips[Mathf.Clamp(i, 0, ownClips.Length - 1)];
        if (soldierMode) return soldierClips[Mathf.Clamp(i, 0, soldierClips.Length - 1)];
        return clips[Mathf.Clamp(i, 0, clips.Length - 1)];
    }
    // HOW THIS MAN GOES DOWN. Every body used to fall the same way: forward, eighty-two degrees, in
    // the same seven tenths of a second. Eight men dropping identically reads as one animation
    // played eight times, not as eight men. The direction is now picked per man at the moment he
    // dies - forward, backward, onto either shoulder, or somewhere between - with a little yaw.
    // PLAYTEST: new - the fall used to be one fixed forward rotation for every man
    public float fallPitch = -82f, fallRoll, fallYaw;
    public bool downed;
    // A DOWNED MAN IS NOT A CORPSE. He is on the ground, on his back with a shoulder up, and the body
    // is still his: the pose is shallow and rolled instead of the forward fold of a man who is done,
    // and the same code brings him back up when the player revives him.
    public void Down()
    {
        if (dead) return;
        dead = true; downed = true; tm[(int)A.Death] = 0; deadHold = 0;
        fallPitch = 71f; fallRoll = 30f; fallYaw = UnityEngine.Random.Range(-30f, 30f);
    }
    public void Die()
    {
        if (dead) return;
        dead = true; downed = false; tm[(int)A.Death] = 0; deadHold = 0;
        int fd = UnityEngine.Random.Range(0, 4);
        fallPitch = fd == 0 ? -82f : fd == 1 ? 76f : UnityEngine.Random.Range(-24f, 24f);
        fallRoll = fd == 2 ? -68f : fd == 3 ? 68f : UnityEngine.Random.Range(-14f, 14f);
        fallYaw = UnityEngine.Random.Range(-28f, 28f);
    }
    public void Revive() { dead = false; downed = false; baseA = A.Idle; oneT = 0; for (int i = 0; i < tm.Length; i++) tm[i] = 0; if (gun) gun.SetActive(true); if (soldierMode && visual != null) { visual.localRotation = visualBaseRot; visual.localPosition = visualBase; } }

    // called every frame
    public void Tick(float dt)
    {
        if (!ok) return;
        A target = dead ? A.Death : (oneT > 0 ? one : baseA);
        if (oneT > 0) oneT -= dt;
        // measured ground velocity of the root, for the body turn and the clip rate
        Vector3 vel = Vector3.zero;
        if (root != null && dt > 0.0001f)
        {
            if (haveLastPos) { vel = (root.position - lastRootPos) / dt; vel.y = 0f; }
            lastRootPos = root.position; haveLastPos = true;
        }
        groundSpeed = Mathf.Lerp(groundSpeed, vel.magnitude, Mathf.Clamp01(dt * 10f));
        // Speed blend: idle below walking pace, walk up to jog pace, jog above it, and the two
        // neighbours crossfade across the threshold so there is no pop. Only when the wanted state
        // is one of the three locomotion clips - aiming, firing, taking a hit and dying keep the
        // discrete weights they always had.
        // MOTION: the locomotion blend runs on the measured ground speed when nobody feeds blendSpeed.
        // HayyGame never sets speedBlend or blendSpeed, so without this fallback the body turn and the
        // walk/jog crossfade were dead in the mode that is actually played. FpsGame does feed
        // blendSpeed, and its own numbers still win, so its path is unchanged.
        float locoSpeed = blendSpeed > 0.01f ? blendSpeed : groundSpeed;
        bool loco = !dead && oneT <= 0f && (int)target <= 2 && (speedBlend || locoSpeed > 0.05f);
        // DIRECTIONAL: the share of the travel that is forward, back, left and right in the body's own
        // frame. With dirBlend off these stay forward-only and nothing below changes for the squad,
        // which turns its body toward its travel and so only ever needs the forward set.
        bool dir = dirBlend && soldierMode && !dead && oneT <= 0f && (int)target <= 2;
        float dFwd = 1f, dBack = 0f, dLeft = 0f, dRight = 0f;
        float l0 = 0f, l1 = 0f, l2 = 0f;
        if (loco)
        {
            float s = Mathf.Max(0f, locoSpeed);
            // THE WEIGHT BLENDS, OR THE RATE MATCHES THE GROUND, NEVER BOTH.
            // This is the actual skating, and it is not the rate floor: the walk weight was set to
            // speed/WalkSpeed and the walk clip rate was ALSO set to speed/WalkSpeed, so the slowdown
            // was counted twice. At 0.7 m/s the clip ran at half pace under half weight, the feet
            // covered a quarter of the ground the body did, and the body slid across it. Above the walk
            // speed the weights alone match the ground exactly, because the two clips were authored at
            // those two speeds; below it the walk clip keeps the whole weight and its rate does the
            // matching. Idle only comes back in the last eighteen centimetres a second, which is a stop.
            if (s <= WalkSpeed) { l0 = s < 0.18f ? 1f - s / 0.18f : 0f; l1 = 1f - l0; }
            else { l2 = Mathf.Clamp01((s - WalkSpeed) / (JogSpeed - WalkSpeed)); l1 = 1f - l2; }
            if (dir && s > 0.15f && root != null)
            {
                Vector3 fw = root.forward; fw.y = 0f;
                Vector3 rt = root.right; rt.y = 0f;
                if (fw.sqrMagnitude > 0.0001f && rt.sqrMagnitude > 0.0001f)
                {
                    float f = Vector3.Dot(vel, fw.normalized), r = Vector3.Dot(vel, rt.normalized);
                    float m = Mathf.Sqrt(f * f + r * r);
                    if (m > 0.001f)
                    {
                        float fu = f / m, ru = r / m;
                        dFwd = Mathf.Max(0f, fu); dBack = Mathf.Max(0f, -fu);
                        dRight = Mathf.Max(0f, ru); dLeft = Mathf.Max(0f, -ru);
                    }
                }
            }
        }
        bool crouching = crouch && soldierMode && !dead && oneT <= 0f && (int)target <= 2;
        float cw = crouching ? Mathf.Clamp01(groundSpeed / Mathf.Max(0.1f, crouchWalkSpeed)) : 0f;
        int nClips = tm.Length;
        if (want == null || want.Length != nClips) want = new float[nClips];

        // AIR: off the ground the legs are the jump, then the fall, then the landing, and no locomotion
        // weight is applied at all. A step off a kerb lasts under a tenth of a second and does not earn
        // a landing clip, which is why the landing needs a real air time behind it.
        int airClip = -1;
        if (soldierMode && !dead && oneT <= 0f)
        {
            if (airborne) { airT += dt; landT = 0f; airClip = verticalSpeed > 0.6f ? (int)A.Jump : (int)A.Fall; }
            else
            {
                if (airT > 0.12f) landT = 0.28f;
                airT = 0f;
                if (landT > 0f) { landT -= dt; airClip = (int)A.Land; }
            }
        }

        // One weight set per frame, then eased toward it, so a clip change is a crossfade rather than
        // a jump cut and every branch below is one readable table.
        for (int i = 0; i < nClips; i++) want[i] = 0f;
        if (airClip >= 0 && airClip < nClips) want[airClip] = 1f;
        else if (crouching)
        {
            want[7] = 1f - cw;
            want[8] = cw * (dir ? dFwd : 1f);
            if (dir && nClips > (int)A.CrouchRight)
            {
                want[(int)A.CrouchBack] = cw * dBack;
                want[(int)A.CrouchLeft] = cw * dLeft;
                want[(int)A.CrouchRight] = cw * dRight;
            }
        }
        else if (loco)
        {
            want[0] = l0;
            want[1] = l1 * (dir ? dFwd : 1f);
            want[2] = l2 * (dir ? dFwd : 1f);
            if (dir && nClips > (int)A.RunBack)
            {
                want[(int)A.WalkL] = l1 * dLeft;
                want[(int)A.StrafeL] = l2 * dLeft;
                want[(int)A.WalkR] = l1 * dRight;
                want[(int)A.StrafeR] = l2 * dRight;
                want[(int)A.Back] = l1 * dBack;
                want[(int)A.RunBack] = l2 * dBack;
            }
        }
        // the old path never lit a clip from the crouch or directional half of the library by name
        else if ((int)target < 7 && (int)target < nClips) want[(int)target] = 1f;

        for (int i = 0; i < nClips; i++)
        {
            wt[i] = Mathf.MoveTowards(wt[i], want[i], dt * (dead ? 8f : 6f));
            if (wt[i] > 0.001f)
            {
                float rate = 1f;
                bool settling = false;
                if (loco && !crouching && airClip < 0 && groundSpeed > 0.2f)
                {
                    // the pace a clip was authored at, so the feet keep up with the ground in every
                    // direction rather than only going forwards
                    float authored = 0f;
                    if (i == 1 || i == (int)A.WalkL || i == (int)A.WalkR || i == (int)A.Back) authored = WalkSpeed;
                    else if (i == 2 || i == (int)A.StrafeL || i == (int)A.StrafeR || i == (int)A.RunBack) authored = JogSpeed;
                    // the crouch set walks at 0.55 of the walk top, and with no authored speed its rate
                    // stayed at 1.0, so a fast crouch-walk slid the feet the same way the strafes did
                    else if (i == (int)A.CrouchWalk || i == (int)A.CrouchBack || i == (int)A.CrouchLeft || i == (int)A.CrouchRight) authored = WalkSpeed * 0.55f;
                    if (authored > 0f)
                    {
                        // ONLY ONE OF THE TWO MECHANISMS MAY MATCH THE GROUND AT A TIME. Below the walk
                        // speed the walk clip carries the whole weight, so its rate is the ground speed
                        // over its authored speed. Above it the two clips are crossfaded by weight and
                        // both play at their authored pace, because the blend of a 1.4 clip and a 3.4
                        // clip weighted by speed is the ground speed already. The jog only takes a rate
                        // of its own past its authored speed, which is a sprint.
                        if (groundSpeed <= WalkSpeed) rate = authored == WalkSpeed ? Mathf.Clamp(groundSpeed / WalkSpeed, clipRateMin, 1f) : 1f;
                        else rate = authored == JogSpeed ? Mathf.Clamp(groundSpeed / JogSpeed, 1f, clipRateMax) : 1f;
                    }
                }
                else if (loco && !crouching && airClip < 0 && (i == 1 || i == 2))
                {
                    // SETTLE. He has stopped, but the step already under way finishes instead of freezing
                    // mid stride: the walk and jog clips keep turning at a decaying rate for the moment
                    // it takes the body to come to rest. A body that stops dead reads as a switch, and a
                    // foot pinned to the floor at the end of a stride is the most visible frame of all.
                    rate = Mathf.Max(0.30f, rt[i] * 0.90f);
                    settling = true;
                }
                // THE RATE FOLLOWS THE SPEED, it does not jump to it: a rate that changes on the same
                // frame the speed does flickers on every start and stop, and that flicker is the rest of
                // what reads as skating.
                rt[i] = settling ? rate : Mathf.Lerp(rt[i], rate, Mathf.Clamp01(dt * 12f));
                tm[i] += dt * rt[i];
                float len = soldierMode ? cps((A)i).length : clips[i].length;
                if (len <= 0.0001f) len = 1f;
                float tt = looped[i] ? tm[i] % len : Mathf.Min(tm[i], len - 0.001f);
                cp[i].SetTime(tt);
            }
        }
        float sum = 0; for (int i = 0; i < wt.Length; i++) sum += wt[i];
        if (sum < 0.001f) sum = 1f;
        for (int i = 0; i < wt.Length; i++) mix.SetInputWeight(i, wt[i] / sum);
        if (dead) { deadHold += dt; if (gun && deadHold > 0.4f) gun.SetActive(false); }
        if (soldierMode && visual != null && !dead)
        {
            float goalYaw = 0f;
            if (faceVelocity && loco && vel.magnitude > moveYawMinSpeed && root != null)
            {
                Vector3 fwd = root.forward; fwd.y = 0f;
                if (fwd.sqrMagnitude > 0.0001f) goalYaw = Vector3.SignedAngle(fwd, vel, Vector3.up);
            }
            moveYawDeg = Mathf.MoveTowardsAngle(moveYawDeg, goalYaw, moveTurnRate * dt);
            visual.localRotation = Quaternion.AngleAxis(moveYawDeg, Vector3.up) * visualBaseRot;
        }
        if (soldierMode && visual != null)
        {
            if (dead)
            {
                moveYawDeg = 0f;
                // gravity, not a linear slide: he accelerates into the floor over the first seven
                // tenths of a second, and then settles a few degrees further, which is the part a
                // body does and an animation does not
                float k = Mathf.Clamp01(deadHold / 0.7f);
                float fk = k * k;
                float settle = Mathf.Clamp01((deadHold - 0.6f) / 0.4f);
                visual.localRotation = Quaternion.Slerp(visualBaseRot,
                    visualBaseRot * Quaternion.Euler(fallPitch, fallYaw, fallRoll + settle * 5f), fk);
                visual.localPosition = visualBase + Vector3.down * (0.35f * fk + 0.03f * settle);
            }
        }
        // head hit box and gun follow
        if (head != null && headBone != null) head.position = headBone.position + Vector3.up * 0.04f;
        // the gun is a child of the hand bone (see Build), so there is no per-frame placement here
    }

    public void SetVisible(bool v) { if (visual != null) visual.gameObject.SetActive(v); }
}

// Real modular building facades (Quaternius Downtown City MegaKit, CC0).
public static class Bld
{
    static readonly Dictionary<string, bool> flip = new Dictionary<string, bool>();
    static readonly Dictionary<string, Material> matCache = new Dictionary<string, Material>();
    public static Transform Root;
    public static int count;

    static Material Q(string miName, Color tint, int tintKey)
    {
        string n = miName.Replace("MI_", "").Replace(" (Instance)", "");
        bool tintable = n == "RedBrick" || n == "RedBrick_Pale" || n == "Trim";
        string key = n + (tintable ? "#" + tintKey : "");
        Material m;
        if (matCache.TryGetValue(key, out m)) return m;
        var src = Resources.Load<Material>("FpsMats/Q_" + n);
        if (src == null) src = Resources.Load<Material>("FpsMats/Q_Trim");
        if (src == null) return null;
        m = src;
        if (tintable) { m = new Material(src); m.color = tint; }
        matCache[key] = m; return m;
    }

    public static GameObject Place(string name, Vector3 pos, Quaternion rot, float sx, float sy, float sz, Color tint, int tintKey, bool shadows)
    {
        var pf = Resources.Load<GameObject>("Models/Bld/" + name);
        if (pf == null) return null;
        var g = UnityEngine.Object.Instantiate(pf, Root, false); g.name = name;
        var t = g.transform;
        bool f;
        if (!flip.TryGetValue(name, out f))
        {
            t.localPosition = Vector3.zero; t.localRotation = Quaternion.identity; t.localScale = Vector3.one;
            var b = Models.BoundsOf(Models.Verts(t, t));
            f = Mathf.Abs(b.max.z) > Mathf.Abs(b.min.z);
            flip[name] = f;
        }
        t.position = pos; t.rotation = rot * (f ? Quaternion.Euler(0, 180, 0) : Quaternion.identity); t.localScale = new Vector3(sx, sy, sz);
        foreach (var r in g.GetComponentsInChildren<Renderer>())
        {
            var ms = r.sharedMaterials; var nm = new Material[ms.Length];
            for (int i = 0; i < ms.Length; i++) { var q = ms[i] != null ? Q(ms[i].name, tint, tintKey) : null; nm[i] = q != null ? q : ms[i]; }
            r.sharedMaterials = nm;
            if (!shadows) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        count++;
        return g;
    }

    // One street-facing facade: origin = centre of the wall at ground level, outward = which way it faces.
    public static void Facade(Vector3 origin, Vector3 outward, float width, int floors, float floorH, int seed, float doorOff, Color tint)
    {
        if (Root == null) return;
        var rot = Quaternion.LookRotation(outward, Vector3.up);
        var right = rot * Vector3.right;
        int n = Mathf.Max(2, Mathf.RoundToInt(width / 2f)); float step = width / n;
        bool brick = (seed % 2) == 0;
        int doorK = Mathf.Clamp(Mathf.RoundToInt((width / 2f + doorOff) / step - 0.5f), 0, n - 1);
        float sy = floorH / 3f;
        string win = brick ? "Brick_Window_Square_Single" : "Metal_FullWindow", plain = brick ? "Brick_Plain_3" : "Metal_Plain_3";
        var start = origin - right * (width / 2f);
        var off = outward * 0.2f;
        for (int f = 0; f < floors; f++)
            for (int k = 0; k < n; k++)
            {
                var c = start + right * (step * (k + 0.5f)) + Vector3.up * (f * floorH) + off;
                string nm;
                if (f == 0) nm = (k == doorK) ? "DoorFrame_Wooden" : (((k + seed) % 3 == 0) ? "Metal_FirstFloor_Wall" : "Metal_FirstFloor_Window");
                else nm = ((k + f + seed) % 3 == 2) ? plain : win;
                Place(nm, c, rot, step / 2f, sy, 1f, tint, seed, true);
                if (f == 0 && k == doorK) Place("Door_1", c, rot, 1f, 1f, 1f, tint, seed, true);
            }
        for (int k = 0; k < n; k++)
            Place(brick ? "Cornice_Brick_Center" : "Cornice_Metal_Center", start + right * (step * (k + 0.5f)) + Vector3.up * (floors * floorH) + off, rot, step / 2f, 1f, 1f, tint, seed, true);
        // one solid collider so bullets and holes land on the visible face
        var col = new GameObject("FacadeCollider"); col.transform.SetParent(Root, false);
        col.transform.position = origin + Vector3.up * (floors * floorH / 2f) + outward * 0.1f; col.transform.rotation = rot;
        var bc = col.AddComponent<BoxCollider>(); bc.size = new Vector3(width, floors * floorH, 0.4f);
    }

    public static void Skyline(Vector3 frontPos, float yaw, string name, bool shadows)
    {
        Place(name, frontPos, Quaternion.Euler(0, yaw, 0), 1f, 1f, 1f, Color.white, 0, shadows);
    }

    public static void Prop(string name, Vector3 pos, float yaw) { Place(name, pos, Quaternion.Euler(0, yaw, 0), 1f, 1f, 1f, Color.white, 0, true); }

    public static void Finish()
    {
        if (Root == null) return;
        try { StaticBatchingUtility.Combine(Root.gameObject); } catch (System.Exception e) { Debug.LogWarning("Combine skipped: " + e.Message); }
    }
}

// THE PACKS SHIP WITHOUT MATERIALS. The enemy rifle used to load only
// Resources/Models/Guns/<name>_Mat, and no _Mat material exists anywhere in that folder - the packs are
// fbx plus textures - so every enemy rifle drew with a null material. This builds one from the pack's own
// base-colour map, the same way the player's viewmodel does, and caches it so a squad of twelve shares
// one material instead of twelve.
public static class GunMats
{
    static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();

    public static Material Get(string name)
    {
        Material m;
        if (cache.TryGetValue(name, out m)) return m;
        m = Resources.Load<Material>("Models/Guns/" + name + "_Mat");
        if (m == null)
        {
            var tex = Resources.Load<Texture2D>("Models/Guns/" + name + "_Base_Color");
            var sh = Shader.Find("Standard");
            if (sh == null) sh = Shader.Find("Legacy Shaders/Diffuse");
            if (sh == null) sh = Shader.Find("Sprites/Default");
            if (sh != null)
            {
                m = new Material(sh);
                if (tex != null) { m.SetTexture("_MainTex", tex); m.color = Color.white; }
                else m.color = new Color(0.16f, 0.17f, 0.19f);
                if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.35f);
                if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.45f);
            }
            Debug.Log("ENEMYGUN mat " + name + " tex=" + (tex != null) + " shader=" + (sh != null ? sh.name : "none"));
        }
        cache[name] = m;
        return m;
    }
}

// A rifle in a soldier's hand has to point where the soldier faces. The gun hangs off the right-hand
// bone, so its position follows the hand, but its rotation is sampled once when the body is built and
// the hand then animates underneath it. This puts the barrel back on the body's forward axis after the
// skeleton has been evaluated, which is the last thing that runs in the frame.
public class AimAlong : MonoBehaviour
{
    public Transform target;
    void LateUpdate()
    {
        if (target == null) return;
        transform.rotation = Quaternion.LookRotation(target.forward, target.up);
    }
}
