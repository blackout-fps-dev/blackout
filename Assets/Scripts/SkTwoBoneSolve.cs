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
    // THE FINGERS CLOSE. A wrist at the right place still reads as an open hand in the air, because the
    // fingers are exactly as they were exported. Each finger bone is turned so it points at the middle of
    // its own palm, which closes the hand without needing to know which axis this rig bends on.
    public Transform[] fingersR, fingersL;
    Quaternion[] restFingerR, restFingerL;
    Quaternion[] restWorldR, restWorldL;
    public float fingerCurl = 1f;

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
        Curl(rightTip, fingersR, frames, "R");
        Curl(leftTip, fingersL, frames, "L");
    }

    void Curl(Transform hand, Transform[] fingers, int frame, string side)
    {
        if (hand == null || fingers == null || fingers.Length == 0 || fingerCurl <= 0.001f) return;
        Vector3 palm = hand.position;
        int n = 0;
        for (int i = 0; i < fingers.Length; i++) if (fingers[i] != null) { palm += fingers[i].position; n++; }
        if (n == 0) return;
        palm /= (n + 1);
        if (frame == 30) Debug.Log("SHOTS: sk vm curl " + side + " fingers " + n + " palm " + palm.ToString("F3"));
        // THE FINGERS CLOSE AROUND THE GRIP, THEY DO NOT POINT AT THE PALM. The first version turned each
        // finger so it aimed at the middle of the palm, which reads as a claw: every finger straight and
        // splayed, none of them wrapped. It also applied the turn to the finger CURRENT rotation every
        // frame, so the pose depended on how many frames had passed. This one bends each finger about the
        // bone own bend axis, from the rest rotation captured once after the hand is posed, by an angle
        // that grows down the finger, so the proximal segment lays over the grip and the next two close
        // around it. Same pose on frame 1 and frame 600.
        bool first = false;
        if (restWorldR == null || restWorldR.Length != fingersR.Length) { restWorldR = new Quaternion[fingersR.Length]; first = true; }
        if (restWorldL == null || restWorldL.Length != fingersL.Length) { restWorldL = new Quaternion[fingersL.Length]; first = true; }
        if (restFingerR == null || restFingerR.Length != fingersR.Length) restFingerR = new Quaternion[fingersR.Length];
        if (restFingerL == null || restFingerL.Length != fingersL.Length) restFingerL = new Quaternion[fingersL.Length];
        Quaternion[] rest = side == "R" ? restWorldR : restWorldL;
        if (first)
            for (int i = 0; i < fingers.Length; i++)
                if (fingers[i] != null) rest[i] = fingers[i].rotation;
        // THE BEND AXIS IS THE ONE PERPENDICULAR TO THE FINGER AND TO THE PALM. Turning about the bone own
        // right axis did nothing but twist it, because on this rig that axis runs along the finger - which is
        // why the fingers stayed splayed. This bends each segment about the axis that actually closes it,
        // by a fixed angle from the rest pose, growing down the finger so the proximal lays over the grip
        // and the next two close around it.
        for (int i = 0; i < fingers.Length; i++)
        {
            Transform f = fingers[i];
            if (f == null) continue;
            int depth = 0;
            for (Transform p2 = f.parent; p2 != null && depth < 3; p2 = p2.parent)
                for (int k = 0; k < fingers.Length; k++) if (fingers[k] == p2) { depth++; break; }
            Vector3 tip = f.childCount > 0 ? f.GetChild(0).position : f.position + f.forward * 0.02f;
            Vector3 dir = tip - f.position;
            Vector3 toPalm = palm - f.position;
            if (dir.sqrMagnitude < 1e-8f || toPalm.sqrMagnitude < 1e-8f) continue;
            Vector3 axis = Vector3.Cross(dir, toPalm);
            if (axis.sqrMagnitude < 1e-8f) continue;
            float angle = fingerCurl * (55f + 12f * depth);
            Quaternion was = f.rotation;
            f.rotation = Quaternion.AngleAxis(angle, axis.normalized) * rest[i];
            // DID THE BONE ACTUALLY MOVE. Two runs were spent changing the angle and the axis on a hand that
            // looked identical, and neither run could say whether the bone had turned at all. This says it,
            // once per hand, with the chain the bone hangs from, so a finger that does not follow the mesh
            // can be told apart from a finger that is not being turned.
            if (i == 0 && frame == 30)
            {
                string ch = f.name;
                for (Transform pp = f.parent; pp != null && ch.Length < 90; pp = pp.parent) ch += " < " + pp.name;
                Debug.Log("SHOTS: sk vm finger " + side + " " + f.name + " restWorld "
                          + rest[i].eulerAngles.ToString("F1") + " was " + was.eulerAngles.ToString("F1")
                          + " now " + f.rotation.eulerAngles.ToString("F1")
                          + " turned " + Quaternion.Angle(was, f.rotation).ToString("F1")
                          + " axis " + axis.normalized.ToString("F2") + " angle " + angle.ToString("F1")
                          + " chain " + ch);
            }
        }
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
