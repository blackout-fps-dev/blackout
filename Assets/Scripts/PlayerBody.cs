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
    // The body lives on a layer of its own and the first person camera DOES draw that layer, on purpose,
    // so looking down shows his chest, legs and boots. The arms and the head are cut out of the mesh in
    // Build, which is what keeps anything from reaching the lens; the layer is not a hiding place.
    // so no triangle of his own body can reach the lens, and the shadow he casts stays.
    public const int BodyLayer = 9;

    // True only when every skinned mesh was really cut open. A body left on the drawn layer with its arms
    // and head still on it is the camera inside his own neck, so the two are decided together and the log
    // says which state this build is in.
    public static bool CutOk;

    // Collapsing the head bone leaves a headless neck looking straight down, so it stays off: the
    // layer above is the fix, not this.
    const bool HideHead = false;
    // true while the arms are on the weapon: CutArms then takes the head only
    static bool KeepArms;

    FpsGame game;
    CharacterController cc;
    Human h;
    Transform follow;
    bool tickWarned;
    float airHold;   // how long the controller has said he is off the ground

    public static PlayerBody Attach(GameObject player, FpsGame owner)
    {
        if (player == null) return null;
        // a second Attach on the same player would stack components, and two bodies fighting over one
        // transform is a body that jitters
        var existing = player.GetComponent<PlayerBody>();
        if (existing != null) return existing;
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

        // the card's body, not the card's number: Adam's card is the Quantum soldier
        // The body is the tactical soldier now: the CC0 package, humanoid, readable, with its own 2k
        // surface. A build without it falls back to the look he chose in the front end, and then to the
        // geared soldier, so the player always has a body that moves.
        int model = Human.ModelTactical;
        h = Make(model);
        if ((h == null || !h.ok) && FpsGame.LookBody != model) { model = FpsGame.LookBody; h = Make(model); }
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
        // the legs have to know which way he is going: this body faces his aim, so walking sideways or
        // backwards is a clip of its own rather than a forward walk sliding along the ground
        h.dirBlend = true;
        h.SetVisible(true);
        if (FpsGame.LookGeared)
        {
            // the same kit the front end shows him in, so the body under the camera is the man he built
            if (FpsGame.LookGear == 0) Human.Dress(h.visual, FpsGame.LookUniform);
            else Human.Pack(h.visual, FpsGame.LookUniform);
        }
        // The cut is what keeps his own body off the lens. If it could not run, the fallback collapses the
        // arm and head bones, which leaves the shoulder cap and the neck exactly where the camera sits, so
        // a body that was not cut is not drawn at all.
        // the arms stay on the body when the solver can put the hands on the weapon. They still animate:
        // the clip drives them and the solve only corrects where the hands land, so he walks and turns
        // with arms instead of with stumps. The head is still cut - that is what keeps the camera out of
        // a closed skull - and if the solver cannot find the bones the arms are cut as before.
        BodyArms arms = null;
        if (game != null)
        {
            arms = BodyArms.Attach(h.visual, game);
            KeepArms = arms != null && arms.ok;
        }
        CutOk = CutArms(h.visual);
        // THE BODY IS SIZED HERE, FROM ITS OWN RENDERERS, AFTER EVERYTHING IS ON IT.
        // Models.Human normalises the skinned height once, before the arms are attached and before the
        // head is cut, and in this build the body still came out 2.89 m tall and 3.24 m wide. A camera at
        // 1.62 m then sits inside the chest, which is the black film the cutscene line measured, and it is
        // also why an arm holding a 0.88 m rifle reads like a flagpole. Measured here instead of trusted:
        // the number before and the number after both go in the log.
        NormalizeHeight(h.visual, 1.82f);
        SetBodyLayer(h.visual, BodyLayer);
        // A body that could not be cut is not drawn at all: shadows only. A layer the camera skips would
        // depend on that camera's mask, and a mask that carries every layer draws the body anyway; this
        // does not depend on the mask. He keeps his shadow, which is the reason the body exists.
        if (!CutOk) ShadowsOnly(h.visual);
        if (HideHead && h.headBone != null) h.headBone.localScale = Vector3.one * 0.001f;

        Debug.Log("PLAYERBODY ok: model=" + model + " soldier=" + h.soldierMode
                  + " arms=" + (KeepArms ? "on the weapon" : "cut") +
                  " head=" + (h.headBone != null ? h.headBone.name : "none") + " hideHead=" + HideHead
                  + " dirBlend=" + h.dirBlend + " cut=" + CutOk
                  + " body=" + (CutOk ? "drawn" : "shadows only"));
        try
        {
            BlackoutDiag.FileNote("PLAYERBODY cut=" + (CutOk ? "yes" : "NO")
                + " body=" + (CutOk ? "drawn" : "shadowsonly") + " model=" + model
                + (model == Human.ModelTactical ? " tactical" : ""));
        }
        catch (System.Exception) { }
    }

    // Casts the shadow and draws nothing. This is the state of a body whose arms and head could not be
    // removed: the mesh is still there for the light, and no camera of any kind can put it in front of
    // the lens.
    // Scales the whole body so its own renderers stand a real man tall. Nothing else about the rig is
    // touched: the bones, the clips and the arms stay exactly as they are, only the scale changes.
    static void NormalizeHeight(Transform visual, float metres)
    {
        if (visual == null) return;
        Bounds b = new Bounds();
        bool first = true;
        foreach (var r in visual.GetComponentsInChildren<Renderer>(true))
        {
            if (r == null) continue;
            if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds);
        }
        if (first) { Debug.LogWarning("PLAYERBODY: no renderer to measure, height not set"); return; }
        float ht = b.size.y;
        Debug.Log("PLAYERBODY: measured " + b.size.ToString("F2") + " m, height " + ht.ToString("F2"));
        if (ht > 0.05f && Mathf.Abs(ht - metres) > 0.05f)
        {
            float k = metres / ht;
            visual.localScale = visual.localScale * k;
            Debug.Log("PLAYERBODY: scaled by " + k.ToString("F3") + " to put him at " + metres.ToString("F2")
                      + " m, scale now " + visual.localScale.ToString("F3"));
        }
    }

    static void ShadowsOnly(Transform visual)
    {
        if (visual == null) return;
        int n = 0;
        foreach (var r in visual.GetComponentsInChildren<Renderer>(true))
        {
            if (r == null) continue;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
            n++;
        }
        Debug.LogWarning("PLAYERBODY: the cut could not run, " + n + " renderer(s) set to shadows only");
    }

    // Everything he is made of goes on one layer. The first person camera draws that layer, so his own
    // shoulders, chest and legs are in the frame when he looks down; the head is not on the mesh any
    // more (see CutArms), which is what makes that safe. The renderers keep casting shadows either way.
    static void SetBodyLayer(Transform visual, int layer)
    {
        if (visual == null) { Debug.LogWarning("PLAYERBODY: no visual to put on layer " + layer); return; }
        int n = 0;
        Bounds b = new Bounds(visual.position, Vector3.zero);
        bool first = true;
        foreach (var r in visual.GetComponentsInChildren<Renderer>(true))
        {
            if (r == null) continue;
            r.gameObject.layer = layer;
            if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds);
            n++;
        }
        Debug.Log("PLAYERBODY: " + n + " renderer(s) on layer " + layer + ", body bounds "
            + b.size.ToString("F2") + " m (a man is about 1.8 tall)");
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
    //
    // The head comes off the same way and for the same reason the arms do: the camera sits at 1.62 m,
    // inside a 1.82 m body's head, and a closed mesh seen from the inside fills the frame. Collapsing the
    // head bone instead left a headless neck looking straight down, so the triangles go, not the bone:
    // the neck and the shoulders stay and the head is simply not there to be inside of.
    static bool CutArms(Transform visual)
    {
        if (visual == null) return false;
        bool touched = false;
        // a mesh that could not be read is collapsed instead, and a collapsed arm still leaves its
        // shoulder in place: the caller has to know, because the layer decision hangs on it
        bool allCut = true;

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
                    Debug.LogWarning("PLAYERBODY: " + sr.name + " mesh is not readable, collapsing the arm and head bones instead");
                    CollapseArms(visual); touched = true; allCut = false; continue;
                }

                var bones = sr.bones;
                var arm = new bool[bones.Length];
                var head = new bool[bones.Length];
                int armBones = 0, headBones = 0;
                for (int i = 0; i < bones.Length; i++)
                {
                    if (bones[i] == null) continue;
                    string n = bones[i].name.ToLowerInvariant();
                    if (n.Contains("shoulder")) continue;   // the shoulder cap is the top of the torso, it stays
                    if (n.Contains("arm") || n.Contains("hand") || n.Contains("thumb") || n.Contains("finger"))
                    {
                        // the arms are only dropped when nothing can hold the weapon with them
                        if (!KeepArms) { arm[i] = true; armBones++; }
                    }
                    // the neck stays: it is what is left under the jaw and it is what you see looking down
                    else if (n.Contains("head") || n.Contains("jaw") || n.Contains("eye"))
                    { head[i] = true; headBones++; }
                }
                if (armBones == 0 && headBones == 0) { Debug.LogWarning("PLAYERBODY: no arm or head bones in " + sr.name + ", it is left whole"); continue; }

                var bw = mesh.boneWeights;
                if (bw == null || bw.Length != mesh.vertexCount)
                {
                    Debug.LogWarning("PLAYERBODY: " + sr.name + " has no usable bone weights, collapsing the arm and head bones instead");
                    CollapseArms(visual); touched = true; allCut = false; continue;
                }

                var copy = UnityEngine.Object.Instantiate(mesh);
                copy.name = mesh.name + "_NoArms";
                int droppedArm = 0, droppedHead = 0, total = 0;
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    var tri = mesh.GetTriangles(s);
                    var keep = new System.Collections.Generic.List<int>(tri.Length);
                    for (int t = 0; t + 2 < tri.Length; t += 3)
                    {
                        total++;
                        if (Masked(bw[tri[t]], arm) || Masked(bw[tri[t + 1]], arm) || Masked(bw[tri[t + 2]], arm)) { droppedArm++; continue; }
                        if (headBones > 0 && (Masked(bw[tri[t]], head) || Masked(bw[tri[t + 1]], head) || Masked(bw[tri[t + 2]], head))) { droppedHead++; continue; }
                        keep.Add(tri[t]); keep.Add(tri[t + 1]); keep.Add(tri[t + 2]);
                    }
                    copy.SetTriangles(keep, s);
                }
                copy.RecalculateBounds();
                sr.sharedMesh = copy;
                touched = true;
                Debug.Log("PLAYERBODY cut: " + sr.name + " dropped " + droppedArm + " arm and " + droppedHead
                          + " head triangles of " + total);
                // the count that says the camera is not inside his own head goes to the file as well: on
                // the phone it is the only evidence the cut ran on this model
                try { BlackoutDiag.FileNote("PLAYERBODY cut " + sr.name + ": -" + droppedArm + " arm, -" + droppedHead + " head of " + total + " tris"); }
                catch (System.Exception) { }
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("PLAYERBODY cut failed on " + sr.name + ": " + ex.Message);
                CollapseArms(visual); touched = true; allCut = false;
            }
        }

        if (!touched) { Debug.LogWarning("PLAYERBODY: no skinned mesh to cut the arms and the head from"); return false; }
        return allCut;
    }

    static bool Masked(BoneWeight w, bool[] mask)
    {
        float a = 0f;
        if (w.boneIndex0 >= 0 && w.boneIndex0 < mask.Length && mask[w.boneIndex0]) a += w.weight0;
        if (w.boneIndex1 >= 0 && w.boneIndex1 < mask.Length && mask[w.boneIndex1]) a += w.weight1;
        if (w.boneIndex2 >= 0 && w.boneIndex2 < mask.Length && mask[w.boneIndex2]) a += w.weight2;
        if (w.boneIndex3 >= 0 && w.boneIndex3 < mask.Length && mask[w.boneIndex3]) a += w.weight3;
        return a > 0.5f;
    }

    // Last resort when the mesh cannot be read: the arm bones collapse to a point at the shoulder and the
    // arm skin comes in with them, and the head does the same so the camera is not left inside a closed
    // head. Not as clean as dropping the triangles, and the log says which one ran.
    // THE BODY'S ARMS GO WHEN THE RIG DRAWS ITS OWN. Attach keeps them when the arm solver binds, which
    // is right for a body on its own and wrong the moment a hands rig holds the weapon in front of the
    // same camera: two pairs of arms in one frame is the extra hand he keeps reporting, and the renderer
    // filter in FpsGame found none of it because the body is one skinned mesh with no "arm" in its name.
    // The bones are collapsed into the shoulder, the same way the head is cut, so the arms cannot draw.
    public static int CollapseArmsNow(Transform playerRoot, Transform keep)
    {
        // ONLY THE BODY VISUAL, AND NEVER FROM THE PLAYER ROOT. The first version fell back to the player
        // root when the body visual was not found, and the hands rig hangs under that same root through the
        // camera: so the rig's arms - the ones holding the weapon - were collapsed and the body's empty arms
        // stayed on screen. That is the inversion he reported. If the body visual cannot be found, nothing is
        // touched at all and the log says so.
        PlayerBody pb = null;
        if (playerRoot != null)
        {
            pb = playerRoot.GetComponent<PlayerBody>();
            if (pb == null) pb = playerRoot.GetComponentInParent<PlayerBody>();
            if (pb == null) pb = playerRoot.GetComponentInChildren<PlayerBody>();
        }
        var visual = (pb != null && pb.h != null) ? pb.h.visual : null;
        if (visual == null)
        {
            Debug.Log("PLAYERBODY: no body visual found, so no arm was collapsed (the rig's arms are untouched)");
            return 0;
        }
        if (keep != null && (visual == keep || visual.IsChildOf(keep)))
        {
            Debug.Log("PLAYERBODY: the body visual is under the hands rig, refusing to collapse it");
            return 0;
        }
        int before = 0;
        foreach (var b in visual.GetComponentsInChildren<Transform>(true))
        {
            if (keep != null && (b == keep || b.IsChildOf(keep))) continue;      // the rig's own arms stay
            string n = b.name.ToLowerInvariant();
            if (n.Contains("arm") || n.Contains("hand") || n.Contains("thumb") || n.Contains("finger")) before++;
        }
        CollapseArms(visual, keep);
        Debug.Log("PLAYERBODY: the body's arms are collapsed because the hands rig holds the weapon (" + before
                  + " arm bones in " + visual.name + ", the rig at " + (keep != null ? keep.name : "none") + " is untouched)");
        return before;
    }

    static void CollapseArms(Transform visual) { CollapseArms(visual, null); }

    static void CollapseArms(Transform visual, Transform keep)
    {
        int n = 0, heads = 0;
        foreach (var bone in visual.GetComponentsInChildren<Transform>(true))
        {
            if (keep != null && (bone == keep || bone.IsChildOf(keep))) continue;
            string s = bone.name.ToLowerInvariant();
            if (s.Contains("shoulder")) continue;
            if (s.Contains("arm") || s.Contains("hand") || s.Contains("thumb") || s.Contains("finger")) { bone.localScale = Vector3.one * 0.001f; n++; }
            else if (s.Contains("head") || s.Contains("jaw") || s.Contains("eye")) { bone.localScale = Vector3.one * 0.001f; heads++; }
        }
        Debug.Log("PLAYERBODY: collapsed " + n + " arm bones and " + heads + " head bones");
    }

    void LateUpdate()
    {
        if (h == null) return;
        // Human is a plain class, so a null check on it says nothing about the transforms it drives: a
        // body whose follow object was destroyed throws on every frame from here on. Bail out instead.
        if (follow == null || transform == null) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        // the root moves first: Tick turns that movement into ground speed, and ground speed is what
        // picks the clip, so setting the position after the tick would animate a body standing still
        follow.position = transform.position;
        float yaw = game != null ? game.CapYaw : transform.eulerAngles.y;
        follow.rotation = Quaternion.Euler(0f, yaw, 0f);

        // the controller height is the crouch, measured rather than guessed: it lerps 1.8 to 1.15
        if (cc != null)
        {
            h.crouch = cc.height < 1.5f;
            // The jump and the fall: the controller is the only thing that knows he left the ground. It
            // also reports off the ground for a frame or two going down a step, and a body that plays a
            // fall every time he walks down stairs is worse than no jump clip at all, so the flag has to
            // hold for an eighth of a second before the legs believe it.
            bool off = !cc.isGrounded && Mathf.Abs(cc.velocity.y) > 0.6f;
            airHold = off ? airHold + dt : 0f;
            h.verticalSpeed = cc.velocity.y;
            h.airborne = airHold > 0.12f;
        }

        try { h.Tick(dt); }
        catch (System.Exception ex)
        {
            if (!tickWarned) { tickWarned = true; Debug.LogWarning("PLAYERBODY tick: " + ex.Message); }
        }
    }
}
