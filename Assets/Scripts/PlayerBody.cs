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
    // The camera sits at 1.62 m, which is inside the head of a 1.82 m body. A closed mesh seen from
    // the inside is culled, so the head does not fill the frame. If a build ever shows the inside of
    // the skull, this constant is the whole fix: collapsing the head bone leaves nothing in front of
    // the lens. Off by default, because what it leaves behind is a headless neck looking straight down.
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

        int model = Frontend.LookModel;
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
        if (Frontend.LookGeared)
        {
            // the same kit the front end shows him in, so the body under the camera is the man he built
            if (Frontend.LookGear == 0) Human.Dress(h.visual, Frontend.LookUniform);
            else Human.Pack(h.visual, Frontend.LookUniform);
        }
        if (HideHead && h.headBone != null) h.headBone.localScale = Vector3.one * 0.001f;

        Debug.Log("PLAYERBODY ok: model=" + model + " soldier=" + h.soldierMode +
                  " head=" + (h.headBone != null ? h.headBone.name : "none") + " hideHead=" + HideHead);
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
                Frontend.LookUniform, null, model);
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning("PLAYERBODY create threw: " + ex.Message);
            return null;
        }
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
