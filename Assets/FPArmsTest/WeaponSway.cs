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
    // LESS FLOAT, MORE KICK. He said the weapon's fault was the shake, and that it has to feel heavy and
    // hit. So the two motions that read as float - the lag on a head turn and the step bob - are cut hard:
    // the lag to a third of what it was and the bob to a third, and the bob is now a hint that the feet are
    // moving rather than a bounce. The recoil is turned up instead and takes longer to come back, because
    // weight in the hands is the kick and the recovery, not the drift.
    public float SwayDegreesPerRadian = 0.018f;  // positional lag per radian of look per second
    public float SwayMax = 0.012f;               // metres; clamp, so a fast flick does not throw the weapon off frame
    public float SwaySmooth = 14f;               // how fast the lag settles back: quicker, so it does not hang
    public float BobMetres = 0.004f;             // peak vertical travel at walking speed
    public float BobStepsPerMetre = 1.9f;        // steps per metre walked, so the bob matches the ground speed
    public float BobMaxSpeed = 4.5f;             // m/s; running bobs no harder than this
    public float RecoilKick = 0.026f;            // metres back per unit of recoil
    public float RecoilDegrees = 3.2f;           // degrees of muzzle rise per unit of recoil
    public float RecoilRecover = 10f;            // how fast the kick is absorbed: slower, so the hit is felt

    Vector3 basePos;
    Quaternion baseRot;
    Vector3 sway;        // metres, current lag
    Vector3 recoilPos;   // metres
    Vector3 recoilRot;   // degrees
    float phase;
    float distance;
    float lastYaw, lastPitch;
    bool haveLook;

    public Vector3 PositionOffset => sway + recoilPos;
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
        phase += v * dt * Mathf.PI * 2f * BobStepsPerMetre;
        Vector3 bob = new Vector3(Mathf.Cos(phase) * BobMetres * 0.5f,
                                  Mathf.Abs(Mathf.Sin(phase)) * BobMetres, 0f) * (v / BobMaxSpeed);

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
