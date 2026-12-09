using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

// The hand and rifle pose used to be arithmetic: SetAim lerped one position and one euler every frame,
// so the weapon could only slide between two frozen poses, the aim read as a jump, and nothing in the
// rig ever moved with a step. The three clips here are real keyframed curves on the rig's own pose
// node, played through the same playable mixer the soldiers use (Models.cs), and blended by weight:
// the hip and the aim cross-fade over 0.16 s instead of snapping, and the walk clip is driven by the
// step phase the player already has, so the rifle moves with his feet rather than with a clock.
//
// This is also the seam a real first person arms-and-rifle animation pack plugs into later: the clips
// are the only thing that would change, the mixer and the weights stay.
public class HandsAnim
{
    const int Hip = 0, Aim = 1, Walk = 2, N = 3;
    const float HipLen = 5f, AimLen = 4f, WalkLen = 1f;

    PlayableGraph graph; AnimationMixerPlayable mix; AnimationClipPlayable[] cp;
    float wAim, wWalk;
    public bool ok;

    public HandsAnim(Transform poseNode, Vector3 hipPos, Vector3 hipEul, Vector3 aimPos)
    {
        if (poseNode == null) return;
        var an = poseNode.GetComponent<Animator>();
        if (an == null) an = poseNode.gameObject.AddComponent<Animator>();
        an.runtimeAnimatorController = null;
        an.applyRootMotion = false;
        an.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        var clips = new AnimationClip[N];
        clips[Hip] = Make("HandsHip", HipLen, T3(HipLen), BreathPos(hipPos), BreathEul(hipEul));
        clips[Aim] = Make("HandsAim", AimLen, T3(AimLen), BreathPos(aimPos), BreathEul(Vector3.zero));
        clips[Walk] = WalkClip(hipPos, hipEul);

        graph = PlayableGraph.Create("HandsPose");
        graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
        mix = AnimationMixerPlayable.Create(graph, N);
        cp = new AnimationClipPlayable[N];
        for (int i = 0; i < N; i++)
        {
            cp[i] = AnimationClipPlayable.Create(graph, clips[i]);
            cp[i].SetSpeed(0);                 // the time is driven by hand: the step phase and the clock
            graph.Connect(cp[i], 0, mix, i);
            mix.SetInputWeight(i, i == Hip ? 1f : 0f);
        }
        var outp = AnimationPlayableOutput.Create(graph, "hands", an);
        outp.SetSourcePlayable(mix);
        graph.Play();
        ok = true;
        Debug.Log("HANDS: pose clips up, " + N + " clips, hip " + hipPos.ToString("F2") + " aim " + aimPos.ToString("F2"));
    }

    // dt, how much of the pose is the aim pose (0..1), how much walking is happening (0..1), and the
    // step phase (0..1 through one stride)
    public void Pose(float dt, float aim, float walk, float phase)
    {
        if (!ok) return;
        wAim = Mathf.MoveTowards(wAim, Mathf.Clamp01(aim), dt / 0.16f);      // a smooth aim, not a jump
        wWalk = Mathf.MoveTowards(wWalk, Mathf.Clamp01(walk), dt / 0.22f);
        mix.SetInputWeight(Hip, 1f - wAim);
        mix.SetInputWeight(Aim, wAim);
        mix.SetInputWeight(Walk, wWalk * (1f - 0.65f * wAim));                // aiming steadies the walk
        cp[Hip].SetTime(Time.time % HipLen);
        cp[Aim].SetTime(Time.time % AimLen);
        cp[Walk].SetTime(Mathf.Repeat(phase, 1f) * WalkLen);
    }

    // ---------------------------------------------------------------- the curves
    static AnimationClip Make(string name, float len, float[] tt, Vector3[] p, Vector3[] e)
    {
        var c = new AnimationClip();
        c.name = name;
        c.SetCurve("", typeof(Transform), "localPosition.x", Curve(tt, p, 0));
        c.SetCurve("", typeof(Transform), "localPosition.y", Curve(tt, p, 1));
        c.SetCurve("", typeof(Transform), "localPosition.z", Curve(tt, p, 2));
        c.SetCurve("", typeof(Transform), "localEulerAngles.x", Curve(tt, e, 0));
        c.SetCurve("", typeof(Transform), "localEulerAngles.y", Curve(tt, e, 1));
        c.SetCurve("", typeof(Transform), "localEulerAngles.z", Curve(tt, e, 2));
        return c;
    }

    static AnimationCurve Curve(float[] tt, Vector3[] v, int ax)
    {
        var k = new Keyframe[tt.Length];
        for (int i = 0; i < tt.Length; i++)
            k[i] = new Keyframe(tt[i], ax == 0 ? v[i].x : ax == 1 ? v[i].y : v[i].z);
        var c = new AnimationCurve(k);
        for (int i = 0; i < c.length; i++) c.SmoothTangents(i, 0f);           // curves, not linear corners
        return c;
    }

    static float[] T3(float len) { return new float[] { 0f, len * 0.5f, len }; }

    // breathing: the weapon is never perfectly still, and at the aim pose the sway is a third of this
    static Vector3[] BreathPos(Vector3 b)
    {
        return new Vector3[] { b, b + new Vector3(0.004f, -0.006f, 0f), b };
    }

    static Vector3[] BreathEul(Vector3 b)
    {
        return new Vector3[] { b, b + new Vector3(0.6f, 0.4f, 0f), b };
    }

    // one second, two steps: the muzzle dips at each footfall, the weapon sways side to side once per
    // stride and rolls with the shoulders
    static AnimationClip WalkClip(Vector3 b, Vector3 e)
    {
        float[] tt = { 0f, 0.25f, 0.5f, 0.75f, 1f };
        var p = new Vector3[5];
        var r = new Vector3[5];
        for (int i = 0; i < 5; i++)
        {
            float y = (i == 1 || i == 3) ? -0.014f : 0f;
            float x = i == 1 ? 0.010f : i == 3 ? -0.010f : 0f;
            float z = i == 2 ? -0.006f : 0f;
            p[i] = b + new Vector3(x, y, z);
            float roll = i == 1 ? 0.9f : i == 3 ? -0.9f : 0f;
            float pitch = (i == 1 || i == 3) ? -0.5f : 0f;
            r[i] = e + new Vector3(pitch, 0f, roll);
        }
        return Make("HandsWalk", WalkLen, tt, p, r);
    }
}
