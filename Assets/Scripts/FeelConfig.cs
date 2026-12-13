// The movement feel of a build, in one place.
//
// Two presets, one switch: Settings > Gameplay > MOVEMENT FEEL. Index 0 is the feel the game shipped
// with. Index 1 is the lighter, slower one he asked for after playing it: "moving the player or the
// camera is heavy, and he runs faster than real". Everything that decides how a step feels is here,
// so the comparison is one tap in the settings instead of two APKs.
//
// The numbers in preset 1 are NOT measured from Battlefield 3 and are not claimed to be: they are
// chosen in the direction he described, from real walking and jogging speeds and from how quickly a
// person changes pace. If he says "that is not BF3", these are the numbers to move, and they are all
// in this file.
//
// Gravity stays where it was: it is what gives the jump its snap, and it was never the complaint.
public static class FeelConfig
{
    public const float Gravity = 18f;
    // a test build must never replace the copy on the phone: a variant suffix gives it its own package
    // id, so it installs next to BLACKOUT instead of over it
    public const string Variant = "ours";

    // 0 = the feel the game shipped with, 1 = the new one
    static bool New { get { return FpsSettings.motionFeel == 1; } }

    // top speed at full stick, metres per second. 5.4 was a middle distance runner's pace, not a man
    // with a rifle and a vest.
    public static float WalkTop { get { return New ? 2.8f : 3.2f; } }
    public static float RunTop { get { return New ? 4.6f : 5.4f; } }
    // The sprint top is derived from the run clip instead of picked by hand. The body plays the run
    // cycle at speed / JogSpeed, so a top speed far above that makes the feet skate: 6.2 asked the clip
    // for 1.82x its own cadence. 1.55x is the fastest the same cycle can run and still read as a man
    // sprinting rather than a man shuffling, so the sprint is 5.27 m/s instead of 6.2. Slower, and the
    // feet stay on the ground: that is the trade that was chosen.
    // 1.55x was still too fast for him. A man with a rifle, a vest and kit sprints at about 4.4 m/s,
    // which is 1.30x the jog cycle, so that is what both presets now use: the feet stay on the ground
    // and the run reads as carrying weight rather than as a track sprint.
    public static float SprintTop { get { return New ? Human.JogSpeed * 1.30f : 5.4f; } }

    // how fast he reaches that speed, m/s per second: the biggest single number in how heavy the game
    // feels. 20 m/s2 takes a quarter of a second to reach 5.4; 26 does it in under a fifth.
    public static float AccelRun { get { return New ? 26f : 20f; } }
    // AND IT RAMPS IN. 14 m/s2 reached the top in a third of a second, which reads as a snap rather than
    // as a man picking up speed with weight on his back; 5.5 takes about eight tenths of a second.
    public static float AccelSprint { get { return New ? 5.5f : 5.0f; } }
    public static float AccelStop { get { return New ? 34f : 26f; } }
    public static float AirControl { get { return New ? 0.35f : 0.25f; } }

    // the arc: launch speed is derived from height and gravity, so this is the whole jump
    public static float JumpHeight { get { return New ? 0.95f : 1.07f; } }

    // the field of view is an offset on the player's own setting, so the FOV slider still means
    // something: 65 reads as crawling on a tall phone, and a wider view also reads as faster
    public static float FovAdd { get { return New ? 7f : 0f; } }
    public static float SprintFovAdd { get { return New ? 4f : 5f; } }
    // The aim zoom, named so the whole thing is one number: the aimed field of view is the hip one
    // divided by this, which is 65 / 46 = 1.413x. At the current hip 72 that is 51 degrees aimed, inside
    // the 50-55 the aim was asked to sit in, and it stays the same ratio whatever the FOV slider says.
    public const float AdsZoom = 65f / 46f;
    // the scoped weapon keeps its own number, scaled the same way as the hip field of view
    public const float ScopeFov = 28f;
    public static float FovLerp { get { return New ? 18f : 12f; } }

    public static float AdsSpeed { get { return New ? 7f : 5.5f; } }
    public static float AdsMove { get { return New ? 0.65f : 0.55f; } }
    // how far the camera leans when he strafes: the shipped value leans hard enough to read as weight
    public static float RollMul { get { return New ? 1.0f : 1.6f; } }

    // the walk bob, in metres, at the slow and the fast end
    public static float BobLow { get { return New ? 0.008f : 0.012f; } }
    public static float BobHigh { get { return New ? 0.028f : 0.045f; } }

    // stamina: how fast a sprint drains it and how fast it comes back
    public static float SprintDrain { get { return New ? 0.16f : 0.22f; } }
    public static float StaminaRegen { get { return New ? 0.35f : 0.30f; } }

    // degrees of turn per pixel of drag, before the player's own sensitivity setting
    public static float TouchSens { get { return New ? 0.095f : 0.085f; } }
}
