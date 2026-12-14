using UnityEngine;

// THE WEAPON IS HELD, NOT GLUED TO THE SCREEN.
// A clip can carry the weapon's own motion - the fire kick, the reload arc - but the small motions that make a
// held object read as held are not in any clip and cannot be: the weapon lags a turn of the head, it bobs with
// the player's steps, and recoil is an impulse that lands on top of whatever clip is playing. Those three are
// driven here from the player's actual look and movement, and the result is applied as an offset on the
// viewmodel root so the arms and the weapon move together, the way a pair of hands does.
public class WeaponSway : MonoBehaviour
{
    public Transform Eye;                  // the camera the viewmodel hangs from
    public float SwayDegreesPerRadian = 0.055f;  // positional lag per radian of look per second
    public float SwayMax = 0.035f;               // metres; clamp, so a fast flick does not throw the weapon off frame
    public float SwaySmooth = 9f;                // how fast the lag settles back
    // BOB, SET FROM THE REFERENCE CLIPS. Two shipped mobile clips decoded frame by frame (39.27 and 41.31 fps)
    // give 2.4-2.5% of frame height of vertical weapon travel at 2.8-3.2 steps/s, and the amplitude barely moves
    // between the two cadences. At 0.40 m from the eye and a 66.5 degree viewmodel FOV, 2.45% is 0.0128 m.
    // The old 0.012 m was scaled by speed/4.5, so a walk got 0.82% - about a third of the reference - and only a
    // sprint reached the reference's amplitude.
    public float BobMetres = 0.013f;             // peak vertical travel at BobWalkSpeed
    public float BobWalkSpeed = 1.6f;            // m/s; the speed the amplitude was measured at
    public float BobStepsPerMetre = 1.9f;        // steps per metre walked, so the bob matches the ground speed
    public float BobMaxStepsPerSecond = 3.4f;    // the reference's fastest clip is 3.22 steps/s; a run must not buzz
    public float BobMaxSpeed = 4.5f;             // m/s; running bobs no harder than this
    public float BobTurnFull = 1.6f;             // rad/s of look that gives the full sideways travel (about 90 deg/s)
    public float RecoilKick = 0.02f;             // metres back per unit of recoil
    public float RecoilDegrees = 2.5f;           // degrees of muzzle rise per unit of recoil
    public float RecoilRecover = 12f;            // how fast the kick is absorbed

    Vector3 basePos;
    Quaternion baseRot;
    Vector3 sway;        // metres, current lag
    Vector3 bobNow;      // metres, current step bob
    Vector3 recoilPos;   // metres
    Vector3 recoilRot;   // degrees
    float phase;
    float distance;
    float lastYaw, lastPitch;
    bool haveLook;

    public Vector3 PositionOffset => sway + bobNow + recoilPos;
    public Vector3 RotationOffset => recoilRot;
    public float DistanceWalked => distance;

    void Awake() { basePos = transform.localPosition; baseRot = transform.localRotation; }

    // One step of the whole model. Deterministic, so the smoke run can drive it with numbers instead of waiting
    // for a frame: the gate has to prove the sway moves the weapon by the amount the code claims.
    public void Simulate(float dt, float yawDelta, float pitchDelta, float speed, float recoil)
    {
        if (dt <= 0f) return;

        // LOOK LAG: turning right pushes the weapon left in view, and the lag is clamped and settles back.
        Vector3 target = new Vector3(-yawDelta * SwayDegreesPerRadian / Mathf.Max(dt, 1e-4f),
                                     -pitchDelta * SwayDegreesPerRadian / Mathf.Max(dt, 1e-4f), 0f);
        target = Vector3.ClampMagnitude(target * dt, SwayMax);
        sway = Vector3.Lerp(sway, target, 1f - Mathf.Exp(-SwaySmooth * dt));

        // BOB: the phase advances with distance walked, not with time, so standing still never bobs and the
        // bob keeps pace with the feet at any speed.
        float v = Mathf.Clamp(speed, 0f, BobMaxSpeed);
        distance += v * dt;

        // CADENCE: right at a walk, 2.7x too fast at a run. 1.9 steps/m is a 0.53 m stride, which gives 3.04
        // steps/s at 1.6 m/s - inside the reference's 2.8-3.2 - and 8.6 steps/s at 4.5 m/s, which reads as a
        // vibration rather than footsteps. The cap sits just above the reference's fastest clip.
        float stepsPerSecond = Mathf.Min(v * BobStepsPerMetre, BobMaxStepsPerSecond);
        phase += stepsPerSecond * dt * Mathf.PI * 2f;

        // AMPLITUDE: the measured travel at the walking reference, holding to 1.1x at a run, because the two
        // reference clips show 2.4% and 2.5% at their two cadences - the amplitude is nearly flat with speed.
        float amp = Mathf.Clamp(v / Mathf.Max(0.1f, BobWalkSpeed), 0f, 1.1f);

        // THE DIP: fast down on the footfall, slow recovery. Measured on the reference, 23-26% of every cycle
        // sits below the midline, so the weapon drops quickly into the step and eases back. The old abs(sin)
        // only ever lifted the weapon, so it rose and settled instead of dropping.
        float u = Mathf.Repeat(phase / (Mathf.PI * 2f), 1f);
        float dip = u < 0.25f
            ? -Mathf.Sin(u / 0.25f * Mathf.PI * 0.5f)
            : -Mathf.Cos((u - 0.25f) / 0.75f * Mathf.PI * 0.5f);

        // LATERAL: the reference travels 2.5% of frame height sideways while the view is turning and 0.4% while
        // walking straight, so the sideways term follows the turn instead of wobbling a fixed amount always.
        float turn = Mathf.Clamp01(Mathf.Abs(yawDelta) / Mathf.Max(dt, 1e-4f) / Mathf.Max(0.1f, BobTurnFull));
        Vector3 bob = new Vector3(Mathf.Cos(phase) * BobMetres * 0.5f * turn, dip * BobMetres, 0f) * amp;
        bobNow = bob;

        // RECOIL: an impulse that decays. Applied on top of the clip, never instead of it.
        recoilPos += new Vector3(0f, RecoilKick * 0.15f, -RecoilKick) * recoil;
        recoilRot += new Vector3(-RecoilDegrees, Random.Range(-0.25f, 0.25f) * RecoilDegrees, 0f) * recoil;
        float k = Mathf.Exp(-RecoilRecover * dt);
        recoilPos *= k;
        recoilRot *= k;

        transform.localPosition = basePos + sway + bob + recoilPos;
        transform.localRotation = baseRot * Quaternion.Euler(recoilRot);
    }

    public void AddRecoil(float amount) { Simulate(1f / 60f, 0f, 0f, 0f, amount); }

    void Update()
    {
        float yaw = 0f, pitch = 0f;
        if (Eye != null)
        {
            yaw = Mathf.DeltaAngle(lastYaw, Eye.eulerAngles.y) * Mathf.Deg2Rad;
            pitch = Mathf.DeltaAngle(lastPitch, Eye.eulerAngles.x) * Mathf.Deg2Rad;
            if (!haveLook) { yaw = 0f; pitch = 0f; haveLook = true; }
            lastYaw = Eye.eulerAngles.y;
            lastPitch = Eye.eulerAngles.x;
        }
        Simulate(Time.deltaTime, yaw, pitch, InputSpeed(), 0f);
    }

    // The player's own ground speed. A CharacterController is what the game uses; if there is none the weapon
    // simply does not bob, which is honest - a bob with no walking behind it looks like a bug.
    float InputSpeed()
    {
        var cc = GetComponentInParent<CharacterController>();
        if (cc != null) return cc.velocity.magnitude;
        return 0f;
    }
}
