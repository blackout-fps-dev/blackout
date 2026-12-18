using UnityEngine;
using UnityEngine.Animations.Rigging;

public class SkTwoBoneSolve : MonoBehaviour
{
    // THE BONES ARE HELD HERE, NOT READ OUT OF THE CONSTRAINT. The last run set them on the constraint
    // through its data property and nothing moved: the hands sat exactly where they were, which is what a
    // silently unwritten property looks like. His component still drives the weight and the targets, so
    // the constraint object is kept for exactly those two things and nothing else.
    public TwoBoneIKConstraint rightIK, leftIK;
    public Transform rightRoot, rightMid, rightTip, rightTarget, rightHint;
    public Transform leftRoot, leftMid, leftTip, leftTarget, leftHint;
    public Transform weapon;
    public Vector3 handOffsetR, handOffsetL;
    // THE FINGERS ARE NOT HERE ANY MORE. They are posed by the animation the arms asset ships, and the
    // curl that used to live here is deleted rather than disabled: two things writing the same bones is
    // how a hand ends up half closed, and the code that lost does not get to stay in the file.

    int frames;

    // IF THIS NEVER PRINTS, THE COMPONENT IS NOT ALIVE. Three runs changed the code inside a component whose
    // own log lines never appeared once, and nobody checked that the component was running at all. These two
    // lines make that impossible to miss again.
    void Awake() { Debug.Log("SHOTS: sk vm solve awake on " + gameObject.name + " enabled " + enabled); }
    void OnEnable() { Debug.Log("SHOTS: sk vm solve enabled on " + gameObject.name); }

    void LateUpdate()
    {
        if (frames < 3) Debug.Log("SHOTS: sk vm solve alive frame " + frames + " on " + gameObject.name
                                  + " active " + gameObject.activeInHierarchy + " enabled " + enabled);
        frames++;
        Pose();
    }

    // THE POSE, CALLABLE ON DEMAND. In batchmode the player loop runs a handful of frames while an editor
    // coroutine yields, so a capture that waits "ninety frames" can leave this component on its third tick
    // and shoot the untouched export pose. The pass calls this directly before every still, so the pose in
    // the picture is the pose the code computes, whatever the frame rate is doing.
    public void Pose()
    {
        Solve(rightIK, rightRoot, rightMid, rightTip, rightTarget, rightHint, frames, "R", handOffsetR);
        Solve(leftIK, leftRoot, leftMid, leftTip, leftTarget, leftHint, frames, "L", handOffsetL);
    }

    void Solve(TwoBoneIKConstraint ik, Transform a, Transform b, Transform c, Transform t, Transform hint,
               int frame, string side, Vector3 handOffset)
    {
        float w = ik != null ? Mathf.Clamp01(ik.weight) : 0f;
        if (frame == 30 || frame == 60)
            Debug.Log("SHOTS: sk vm solve " + side + " frame " + frame + " weight " + w.ToString("F2")
                      + " bones " + (a != null) + (b != null) + (c != null) + " target " + (t != null)
                      + " tip " + (c != null ? c.position.ToString("F3") : "none"));
        if (w <= 0.0001f) return;
        if (a == null || b == null || c == null || t == null) return;

        Vector3 pa = a.position, pb = b.position, pc = c.position, pt = t.position;
        float l1 = Vector3.Distance(pa, pb);
        float l2 = Vector3.Distance(pb, pc);
        if (l1 < 1e-5f || l2 < 1e-5f) return;

        Vector3 toT = pt - pa;
        float dist = toT.magnitude;
        if (dist < 1e-5f) return;
        Vector3 dir = toT / dist;
        dist = Mathf.Clamp(dist, Mathf.Abs(l1 - l2) + 1e-3f, l1 + l2 - 1e-3f);

        // the elbow angle from the law of cosines, then the elbow placed in the plane the hint defines
        float cosA = Mathf.Clamp((l1 * l1 + dist * dist - l2 * l2) / (2f * l1 * dist), -1f, 1f);
        float angA = Mathf.Acos(cosA);
        Vector3 pole = hint != null ? hint.position - pa : pa + Vector3.down;
        Vector3 perp = Vector3.ProjectOnPlane(pole, dir);
        if (perp.sqrMagnitude < 1e-8f) perp = Vector3.ProjectOnPlane(Vector3.up, dir);
        if (perp.sqrMagnitude < 1e-8f) perp = Vector3.ProjectOnPlane(Vector3.right, dir);
        perp.Normalize();
        Vector3 elbow = pa + (dir * Mathf.Cos(angA) + perp * Mathf.Sin(angA)) * l1;

        // upper arm first
        Vector3 upper = pb - pa;
        Vector3 upperWant = elbow - pa;
        if (upper.sqrMagnitude > 1e-10f && upperWant.sqrMagnitude > 1e-10f)
        {
            Quaternion want = Quaternion.FromToRotation(upper, upperWant) * a.rotation;
            a.rotation = Quaternion.Slerp(a.rotation, want, w);
        }

        // the forearm moved with the upper arm, so read both ends again before aiming it
        Vector3 fore = c.position - b.position;
        Vector3 foreWant = pt - b.position;
        if (fore.sqrMagnitude > 1e-10f && foreWant.sqrMagnitude > 1e-10f)
        {
            Quaternion want = Quaternion.FromToRotation(fore, foreWant) * b.rotation;
            b.rotation = Quaternion.Slerp(b.rotation, want, w);
        }

        // AND THE HAND IS TURNED TO THE WEAPON. Position alone leaves the exported bind rotation, which is
        // an open hand pointing at nothing. The offset is per side and is logged with the rest.
        if (weapon != null)
        {
            Quaternion want = weapon.rotation * Quaternion.Euler(handOffset);
            c.rotation = Quaternion.Slerp(c.rotation, want, w);
        }
    }
}
