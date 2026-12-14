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
// THE BODY IS NOT DRAWN IN FIRST PERSON. It is there for the shadow and for the walk it drives, and
// every renderer it owns is switched off the moment it exists. That is his decision after four builds
// of taking the arms off selectively: nothing is matched by bone name, nothing depends on finding a
// "body" object, and there is no second pair of arms to appear in the frame, because the only body in
// the frame is the hands rig's.
public class PlayerBody : MonoBehaviour
{
    // The body keeps a layer of its own so the shot trace and the hit mask can exclude it by layer, which
    // they do. The camera still lists that layer, and that no longer matters: nothing of the body is
    // drawn at all.
    public const int BodyLayer = 9;

    // True when the body was found and its renderers are off. The log and the diag overlay print it, so a
    // build whose body was not found says so in one line instead of looking the same as one that worked.
    public static bool CutOk;

    // THE BODY DOES NOT DRAW IN FIRST PERSON. Four builds were spent taking the body's arms off by bone
    // name, then by triangle weights, then by reference, and the extra hand survived every one of them.
    // The body has nothing to do in a first person frame: the hands and the weapon are the viewmodel
    // rig's. So the body's renderers are switched off whole, and nothing in that path matches a bone
    // name, a mesh name, or a "body" object - there is one object, the body visual, and it is off.
    // True only in the rig test, where the body is on screen on purpose.
    public static bool BodyDrawn;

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
        // NO CUT, NO BONE MATCHING, NO ARM SOLVER. The body is not drawn in a first person frame, so
        // there is nothing of it to cut and no arm to solve: BodyArms is not attached any more, because
        // it poses arms on a mesh no camera draws.
        CutOk = HideBodyNow(transform, null);

        Debug.Log("PLAYERBODY ok: model=" + model + " soldier=" + h.soldierMode
                  + " drawn=" + BodyDrawn + " body=" + (BodyDrawn ? "drawn" : "off in first person")
                  + " head=" + (h.headBone != null ? h.headBone.name : "none")
                  + " dirBlend=" + h.dirBlend);
        try
        {
            BlackoutDiag.FileNote("PLAYERBODY body=" + (BodyDrawn ? "drawn" : "off")
                + " model=" + model + (model == Human.ModelTactical ? " tactical" : ""));
        }
        catch (System.Exception) { }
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

    // THE ONE CULL. Every renderer the body owns goes off, and then everything still visible under the
    // player that is not the hands rig is listed by name. That list is the evidence: it should be empty,
    // and one line of the log says so without anyone having to look at a phone.
    public static bool HideBodyNow(Transform playerRoot, Transform keep)
    {
        if (BodyDrawn) return false;   // the rig test draws the body on purpose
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
            Debug.LogWarning("PLAYERBODY: no body visual under " + (playerRoot != null ? playerRoot.name : "nothing")
                             + ", so nothing of the body was hidden");
            return false;
        }
        if (keep != null && (visual == keep || visual.IsChildOf(keep)))
        {
            Debug.LogWarning("PLAYERBODY: the body visual is under the hands rig, refusing to hide it");
            return false;
        }

        int off = 0;
        var names = new System.Text.StringBuilder();
        foreach (var r in visual.GetComponentsInChildren<Renderer>(true))
        {
            if (r == null) continue;
            // the rig is never touched, by reference: it is the hand that holds the weapon
            if (keep != null && (r.transform == keep || r.transform.IsChildOf(keep))) continue;
            if (r.enabled) off++;
            r.enabled = false;
            if (names.Length < 500) names.Append(r.name).Append(' ');
        }

        // what is still drawn under the player, outside the rig: the answer to "did it work"
        var left = new System.Text.StringBuilder();
        int leftN = 0;
        if (playerRoot != null)
            foreach (var r in playerRoot.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || !r.enabled) continue;
                if (keep != null && (r.transform == keep || r.transform.IsChildOf(keep))) continue;
                leftN++;
                if (left.Length < 500) left.Append(Path(r.transform)).Append(' ');
            }

        string line = "PLAYERBODY: body off, " + off + " renderer(s) [" + names + "]"
                      + "; still visible under the player outside the rig: "
                      + (leftN == 0 ? "none" : leftN + " [" + left + "]");
        Debug.Log(line);
        try { BlackoutDiag.FileNote(line); } catch (System.Exception) { }
        return true;
    }

    static string Path(Transform t)
    {
        if (t == null) return "?";
        string s = t.name;
        for (var p = t.parent; p != null; p = p.parent) s = p.name + "/" + s;
        return s;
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
