using UnityEngine;

/// <summary>
/// Two-bone IK for the left arm that grips WeaponHandGrip.leftHandGrip.
/// Runs in LateUpdate (after the Animator) so it owns the whole arm chain.
///
/// When the target is out of reach it compensates in this order:
///   1. shift the shoulder toward the target (small, invisible in first person)
///   2. slide the grip point back along the handguard (within the weapon's range)
///   3. stop the hand at maximum reach (never stretch the mesh, never move the weapon)
///
/// Do NOT also put a TwoBoneIKConstraint on this arm.
/// </summary>
[DefaultExecutionOrder(100)] // after weapon sway / recoil scripts
public class LeftHandGripSolver : MonoBehaviour
{
    [Header("Left arm bones")]
    public Transform upperArm;
    public Transform foreArm;
    public Transform hand;
    [Tooltip("Fallback elbow target. If empty and the weapon has no hint, the animated elbow direction is kept.")]
    public Transform defaultElbowHint;

    [Header("Weapon")]
    public WeaponHandGrip weapon;

    [Header("Blend")]
    [Range(0f, 1f)] public float weight = 1f; // lower it to 0 while the left hand leaves the gun (reload, etc.)

    [Header("Reach")]
    [Tooltip("Max shoulder shift in meters.")]
    public float maxShoulderShift = 0.06f;
    [Tooltip("Fraction of full arm length at which the shoulder starts to help.")]
    [Range(0.5f, 1f)] public float softStartRatio = 0.92f;
    [Tooltip("Fraction of full arm length treated as the maximum reach (avoids a locked, popping elbow).")]
    [Range(0.9f, 1f)] public float maxReachRatio = 0.995f;
    public float smoothTime = 0.05f;

    [Header("Hand")]
    [Tooltip("Fixes the difference between the grip's axes and the hand bone's axes. Tune once, works for all weapons.")]
    public Vector3 handRotationOffsetEuler = Vector3.zero;

    float _lenUpper, _lenLower, _measuredScale = -1f;
    float _shift, _shiftVel;
    float _slide, _slideVel;

    Vector3 _baseLocal, _wroteLocal;
    bool _wrote;

    void Start()
    {
        if (upperArm == null || foreArm == null || hand == null)
        {
            Debug.LogError("LeftHandGripSolver: assign upperArm, foreArm and hand.", this);
            enabled = false;
            return;
        }

        MeasureLengths();
        if (_lenUpper < 1e-4f || _lenLower < 1e-4f)
        {
            Debug.LogError("LeftHandGripSolver: bone lengths are zero, check the bone assignment.", this);
            enabled = false;
        }
    }

    // MEASURED EVERY FRAME, NOT ONCE IN START. This rig scales itself at build time - the arm root is
    // multiplied by the viewmodel scale on top of the prefab's own scale, so the arm ends up at 0.300 of the
    // asset - and Start can run before that. A length measured once there reads about 3.3x too long, and the
    // solver then believes it has reach it does not have and never shifts the shoulder. Two distances per
    // frame cost nothing and this class of bug cannot come back.
    void MeasureLengths()
    {
        if (upperArm == null || foreArm == null || hand == null) return;
        _lenUpper = Vector3.Distance(upperArm.position, foreArm.position);
        _lenLower = Vector3.Distance(foreArm.position, hand.position);
        _measuredScale = transform.lossyScale.x;
    }

    public void SetWeapon(WeaponHandGrip newWeapon)
    {
        weapon = newWeapon;
        _shift = _shiftVel = 0f;
        _slide = _slideVel = 0f;
    }

    // If the Animator did not overwrite the shoulder position this frame,
    // our previous shift is still on it: undo it so shifts never accumulate.
    void RestoreShoulder()
    {
        if (_wrote && (upperArm.localPosition - _wroteLocal).sqrMagnitude < 1e-10f)
            upperArm.localPosition = _baseLocal;
        _wrote = false;
    }

    void LateUpdate() { Solve(); }

    // Public so a batch scene can drive one solve without a frame loop.
    public void Solve()
    {
        RestoreShoulder();

        if (weapon == null || weapon.leftHandGrip == null || weight <= 0.001f)
        {
            _shift = _shiftVel = 0f;
            _slide = _slideVel = 0f;
            return;
        }

        float dt = Time.deltaTime;
        if (Mathf.Abs(transform.lossyScale.x - _measuredScale) > 1e-5f) MeasureLengths();
        float a = _lenUpper;
        float b = _lenLower;
        float reach = (a + b) * maxReachRatio;

        // Snapshot of the animated pose, used for blending with the weight.
        Quaternion animUpper = upperArm.rotation;
        Quaternion animFore = foreArm.rotation;
        Quaternion animHand = hand.rotation;
        Vector3 shoulder = upperArm.position;
        Vector3 animElbowVec = foreArm.position - shoulder;

        Vector3 gripBase = weapon.leftHandGrip.position;
        Vector3 axis = weapon.SlideAxisWorld;

        // 1) Shoulder shift (continuous: starts gradually at softStart)
        float dist = Vector3.Distance(shoulder, gripBase);
        float wantShift = Mathf.Clamp(dist - reach * softStartRatio, 0f, maxShoulderShift);
        _shift = Mathf.SmoothDamp(_shift, wantShift, ref _shiftVel, smoothTime, Mathf.Infinity, dt);

        Vector3 toGrip = (gripBase - shoulder).normalized;
        Vector3 newShoulder = shoulder + toGrip * (_shift * weight);

        // 2) Slide the grip back along the handguard if still out of reach
        Vector3 w = gripBase - newShoulder;
        float wantSlide = 0f;
        if (w.magnitude > reach && weapon.slideBackRange > 0f)
        {
            // Solve |w + axis*s| = reach and take the root closest to 0.
            float bDot = Vector3.Dot(w, axis);
            float disc = bDot * bDot - w.sqrMagnitude + reach * reach;
            float s = disc >= 0f ? -bDot + Mathf.Sqrt(disc) : -bDot; // no root: closest approach
            wantSlide = Mathf.Clamp(s, -weapon.slideBackRange, 0f);
        }
        _slide = Mathf.SmoothDamp(_slide, wantSlide, ref _slideVel, smoothTime, Mathf.Infinity, dt);

        Vector3 gripPos = gripBase + axis * _slide;
        Quaternion gripRot = weapon.leftHandGrip.rotation * Quaternion.Euler(handRotationOffsetEuler);

        // 3) Clamp to reach: the hand stops short instead of stretching
        Vector3 toTarget = gripPos - newShoulder;
        float d = toTarget.magnitude;
        Vector3 u = d > 1e-5f ? toTarget / d : toGrip;
        float dMin = Mathf.Abs(a - b) + 0.001f;
        float dC = Mathf.Clamp(d, dMin, reach);
        Vector3 targetPos = newShoulder + u * dC;

        // Elbow position from the law of cosines
        Transform hintT = weapon.elbowHint != null ? weapon.elbowHint : defaultElbowHint;
        Vector3 poleVec = hintT != null ? hintT.position - newShoulder : animElbowVec;
        Vector3 p = Vector3.ProjectOnPlane(poleVec, u);
        if (p.sqrMagnitude < 1e-6f) p = Vector3.ProjectOnPlane(Vector3.down, u);
        p.Normalize();

        float cosA = Mathf.Clamp((a * a + dC * dC - b * b) / (2f * a * dC), -1f, 1f);
        float sinA = Mathf.Sqrt(1f - cosA * cosA);
        Vector3 elbow = newShoulder + u * (a * cosA) + p * (a * sinA);

        // Apply: shoulder position, then bone rotations down the chain
        _baseLocal = upperArm.localPosition;
        upperArm.position = newShoulder;
        _wroteLocal = upperArm.localPosition;
        _wrote = true;

        Vector3 curUpper = foreArm.position - upperArm.position;
        upperArm.rotation = Quaternion.FromToRotation(curUpper, elbow - newShoulder) * upperArm.rotation;

        Vector3 curLower = hand.position - foreArm.position;
        foreArm.rotation = Quaternion.FromToRotation(curLower, targetPos - foreArm.position) * foreArm.rotation;

        hand.rotation = gripRot;

        if (weight < 1f)
        {
            upperArm.rotation = Quaternion.Slerp(animUpper, upperArm.rotation, weight);
            foreArm.rotation = Quaternion.Slerp(animFore, foreArm.rotation, weight);
            hand.rotation = Quaternion.Slerp(animHand, hand.rotation, weight);
        }
    }
}
