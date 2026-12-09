using UnityEngine;

// PLAYERBODY: the man you play, given a body.
//
// First person only means the body you play has nothing in the frame when you look down and casts no
// shadow on the ground, so a sunlit yard has one shadow missing and the boots you hear are nobody's.
// This puts a real soldier there, driven by the same locomotion the squad uses, and leaves the
// viewmodel alone: HandsRig, the weapon pose, the arm rig and the capture rigs are not touched, so
// the weapon hold that was approved stays exactly as it was.
//
// The body sits on its own object that follows the player, because Human.Tick measures ground speed
// from how far its root moved and that is what picks idle, walk or jog. It faces the look direction
// rather than the direction of travel: a first person body that turns to face a strafe reads as
// somebody else walking.
//
// Known, and deliberate for now: the body's own arms hang in the idle pose, so looking down shows the
// arms at the sides next to the viewmodel hands on the weapon. There is no rifle hold clip in the
// library to pose them with (the pack has pistol idle and pistol aim only), so the arms are left in
// idle rather than pushed into a pose that would be wrong in a different way.
public class PlayerBody : MonoBehaviour
{
    // The camera sits at 1.62 m, which is inside the head of a 1.82 m body. "A closed mesh seen from
    // the inside is culled" was the assumption that put his own shoulders across the whole frame on
    // his phone: back face culling does not save you when the surface in front of the lens faces you.
    // The body now lives on a layer of its own and the first person camera does not draw that layer,
    // so no triangle of his own body can reach the lens, and the shadow he casts stays.
    public const int BodyLayer = 9;

    // Collapsing the head bone leaves a headless neck looking straight down, so it stays off: the
    // layer above is the fix, not this.
    const bool HideHead = false;

    FpsGame game;
    CharacterController cc;
    Human h;
    Transform follow;
    bool tickWarned;

    public static PlayerBody Attach(GameObject player, FpsGame owner)
    {
        if (player == null) return null;
        var pb = player.AddComponent<PlayerBody>();
        pb.game = owner;
        return pb;
    }

    void Start() { Build(); }

    void Build()
    {
        cc = GetComponent<CharacterController>();

        var go = new GameObject("BodyRoot");
        follow = go.transform;
        follow.SetParent(transform, false);
        follow.position = transform.position;
        follow.rotation = Quaternion.identity;

        int model = FpsGame.LookModel;
        h = Make(model);
        // the geared soldier is what the squad wears and what this was asked to use; if the first
        // choice produced nothing usable, take the soldier rather than no body at all
        if ((h == null || !h.ok) && model != 0) { model = 0; h = Make(0); }

        if (h == null || !h.ok)
        {
            Debug.LogWarning("PLAYERBODY: no body in this build, the view stays first person only");
            if (go != null) Destroy(go);
            h = null;
            return;
        }

        h.faceVelocity = false;   // face where he looks, not where he is moving
        h.speedBlend = true;      // idle, walk and jog crossfade on measured speed
        h.SetVisible(true);
        if (FpsGame.LookGeared)
        {
            // the same kit the front end shows him in, so the body under the camera is the man he built
            if (FpsGame.LookGear == 0) Human.Dress(h.visual, FpsGame.LookUniform);
            else Human.Pack(h.visual, FpsGame.LookUniform);
        }
        CutArms(h.visual);
        SetBodyLayer(h.visual);
        if (HideHead && h.headBone != null) h.headBone.localScale = Vector3.one * 0.001f;

        Debug.Log("PLAYERBODY ok: model=" + model + " soldier=" + h.soldierMode +
                  " head=" + (h.headBone != null ? h.headBone.name : "none") + " hideHead=" + HideHead);
    }

    // Everything he is made of goes on one layer, and FpsGame.BuildPlayer takes that layer out of the
    // first person camera's mask. The renderers stay enabled and keep casting shadows; they are simply
    // not drawn by the camera that sits inside his own head.
    static void SetBodyLayer(Transform visual)
    {
        if (visual == null) { Debug.LogWarning("PLAYERBODY: no visual to put on layer " + BodyLayer); return; }
        int n = 0;
        Bounds b = new Bounds(visual.position, Vector3.zero);
        bool first = true;
        foreach (var r in visual.GetComponentsInChildren<Renderer>(true))
        {
            if (r == null) continue;
            r.gameObject.layer = BodyLayer;
            if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds);
            n++;
        }
        Debug.Log("PLAYERBODY: " + n + " renderer(s) on layer " + BodyLayer + ", the fps camera does not draw them"
            + ", body bounds " + b.size.ToString("F2") + " m (a man is about 1.8 tall)");
    }

    Human Make(int model)
    {
        try
        {
            // no gun prefab: the weapon in his hands is the viewmodel, and a second one hanging off
            // the hand bone would be a rifle nobody is holding
            return Human.Create(follow,
                Resources.Load<Material>("FpsMats/CharBody"),
                Resources.Load<Material>("FpsMats/CharEyes"),
                Resources.Load<Material>("FpsMats/CharBrow"),
                FpsGame.LookUniform, null, model);
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning("PLAYERBODY create threw: " + ex.Message);
            return null;
        }
    }

    // The body gives the legs, the torso and the shadow; the hands and the weapon come from the
    // viewmodel. Two arms hanging at the sides under the camera read as somebody else standing in your
    // shoes, and the clip library has no rifle hold to pose them with, so the arm geometry comes off the
    // mesh itself. The arm bones stay and the animation still drives them: only the triangles whose
    // weights put them on an arm are removed, so what is left is a shoulder cap and no arm.
    static void CutArms(Transform visual)
    {
        if (visual == null) return;
        bool touched = false;

        foreach (var sr in visual.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            try
            {
                var mesh = sr.sharedMesh;
                if (mesh == null) continue;
                if (!mesh.isReadable)
                {
                    // the editor build sets Read/Write on every model outside /Char/, so this is the
                    // exception rather than the rule, and it is logged rather than passed over
                    Debug.LogWarning("PLAYERBODY: " + sr.name + " mesh is not readable, collapsing the arm bones instead");
                    CollapseArms(visual); touched = true; continue;
                }

                var bones = sr.bones;
                var arm = new bool[bones.Length];
                int armBones = 0;
                for (int i = 0; i < bones.Length; i++)
                {
                    if (bones[i] == null) continue;
                    string n = bones[i].name.ToLowerInvariant();
                    if (n.Contains("shoulder")) continue;   // the shoulder cap is the top of the torso, it stays
                    if (n.Contains("arm") || n.Contains("hand") || n.Contains("thumb") || n.Contains("finger"))
                    { arm[i] = true; armBones++; }
                }
                if (armBones == 0) { Debug.LogWarning("PLAYERBODY: no arm bones in " + sr.name + ", the arms stay on"); continue; }

                var bw = mesh.boneWeights;
                if (bw == null || bw.Length != mesh.vertexCount)
                {
                    Debug.LogWarning("PLAYERBODY: " + sr.name + " has no usable bone weights, collapsing the arm bones instead");
                    CollapseArms(visual); touched = true; continue;
                }

                var copy = UnityEngine.Object.Instantiate(mesh);
                copy.name = mesh.name + "_NoArms";
                int dropped = 0, total = 0;
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    var tri = mesh.GetTriangles(s);
                    var keep = new System.Collections.Generic.List<int>(tri.Length);
                    for (int t = 0; t + 2 < tri.Length; t += 3)
                    {
                        total++;
                        if (IsArm(bw[tri[t]], arm) || IsArm(bw[tri[t + 1]], arm) || IsArm(bw[tri[t + 2]], arm)) { dropped++; continue; }
                        keep.Add(tri[t]); keep.Add(tri[t + 1]); keep.Add(tri[t + 2]);
                    }
                    copy.SetTriangles(keep, s);
                }
                copy.RecalculateBounds();
                sr.sharedMesh = copy;
                touched = true;
                Debug.Log("PLAYERBODY arms cut: " + sr.name + " dropped " + dropped + " of " + total + " triangles");
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("PLAYERBODY arm cut failed on " + sr.name + ": " + ex.Message);
                CollapseArms(visual); touched = true;
            }
        }

        if (!touched) Debug.LogWarning("PLAYERBODY: no skinned mesh to cut the arms from");
    }

    static bool IsArm(BoneWeight w, bool[] arm)
    {
        float a = 0f;
        if (w.boneIndex0 >= 0 && w.boneIndex0 < arm.Length && arm[w.boneIndex0]) a += w.weight0;
        if (w.boneIndex1 >= 0 && w.boneIndex1 < arm.Length && arm[w.boneIndex1]) a += w.weight1;
        if (w.boneIndex2 >= 0 && w.boneIndex2 < arm.Length && arm[w.boneIndex2]) a += w.weight2;
        if (w.boneIndex3 >= 0 && w.boneIndex3 < arm.Length && arm[w.boneIndex3]) a += w.weight3;
        return a > 0.5f;
    }

    // Last resort when the mesh cannot be read: the arm bones collapse to a point at the shoulder and the
    // arm skin comes in with them. Not as clean as dropping the triangles, and the log says which one ran.
    static void CollapseArms(Transform visual)
    {
        int n = 0;
        foreach (var bone in visual.GetComponentsInChildren<Transform>(true))
        {
            string s = bone.name.ToLowerInvariant();
            if (s.Contains("shoulder")) continue;
            if (s.Contains("arm") || s.Contains("hand") || s.Contains("thumb") || s.Contains("finger")) { bone.localScale = Vector3.one * 0.001f; n++; }
        }
        Debug.Log("PLAYERBODY: collapsed " + n + " arm bones");
    }

    void LateUpdate()
    {
        if (h == null) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        // the root moves first: Tick turns that movement into ground speed, and ground speed is what
        // picks the clip, so setting the position after the tick would animate a body standing still
        follow.position = transform.position;
        float yaw = game != null ? game.CapYaw : transform.eulerAngles.y;
        follow.rotation = Quaternion.Euler(0f, yaw, 0f);

        // the controller height is the crouch, measured rather than guessed: it lerps 1.8 to 1.15
        if (cc != null) h.crouch = cc.height < 1.5f;

        try { h.Tick(dt); }
        catch (System.Exception ex)
        {
            if (!tickWarned) { tickWarned = true; Debug.LogWarning("PLAYERBODY tick: " + ex.Message); }
        }
    }
}
