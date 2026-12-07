using UnityEngine;

// Sampled CC0 sound kit, plus two synthesised cues (heartbeat and the ringing ear).
// Every file lives in Assets/Resources/Audio/Sfx and is credited in ASSETS_AUDIO.md.
public class Sfx : MonoBehaviour
{
    public static Sfx I;

    AudioSource a, b, c;   // a: one shots, b: heartbeat loop, c: ear ring
    AudioClip hitBody, hitHead, hitKill, hitKnife, pain, gasp, pickup, reward, streak, reloadC, emptyC, distant;
    AudioClip[] stepTile, stepMetal;
    AudioClip[] grenBounce, grenBoom, ric;
    AudioClip grenThrow, impactHard, gibs, jumpC, fallC, distantFire;
    AudioClip heart, ring;
    float heartT, ambT, ringT;
    int lastTile = -1, lastMetal = -1;

    float Vol { get { return Mathf.Clamp01(FpsSettings.master) * Mathf.Clamp01(FpsSettings.fx); } }

    public static Sfx Ensure(GameObject go)
    {
        if (I != null) return I;
        var s = go.GetComponent<Sfx>(); if (s == null) s = go.AddComponent<Sfx>();
        return s;
    }

    void Awake()
    {
        I = this;
        a = gameObject.AddComponent<AudioSource>(); a.playOnAwake = false; a.spatialBlend = 0f;
        b = gameObject.AddComponent<AudioSource>(); b.playOnAwake = false; b.spatialBlend = 0f; b.loop = true;
        c = gameObject.AddComponent<AudioSource>(); c.playOnAwake = false; c.spatialBlend = 0f;
        hitBody = L("hit_body"); hitHead = L("hit_head"); hitKill = L("hit_kill"); hitKnife = L("hit_knife");
        pain = L("pain"); gasp = L("gasp"); pickup = L("pickup"); reward = L("reward"); streak = L("streak");
        reloadC = L("reload"); emptyC = L("empty"); distant = L("distant");
        stepTile = new AudioClip[3]; stepMetal = new AudioClip[3];
        for (int i = 0; i < 3; i++) { stepTile[i] = L("step_tile" + (i + 1)); stepMetal[i] = L("step_metal" + (i + 1)); }
        grenBounce = new AudioClip[2]; grenBoom = new AudioClip[2]; ric = new AudioClip[2];
        for (int i = 0; i < 2; i++) { grenBounce[i] = L("gren_bounce" + (i + 1)); grenBoom[i] = L("gren_boom" + (i + 1)); ric[i] = L("ric" + (i + 1)); }
        grenThrow = L("gren_throw"); impactHard = L("impact_hard"); gibs = L("gibs");
        jumpC = L("jump1"); fallC = L("fall1"); distantFire = L("distant_fire");
        heart = Heartbeat(); ring = Ring();
        b.clip = heart; b.volume = 0f; b.Play();
    }

    static AudioClip L(string n) { return Resources.Load<AudioClip>("Audio/Sfx/" + n); }

    void Shot(AudioClip c, float v, float pitch)
    {
        if (c == null || a == null) return;
        a.pitch = pitch; a.PlayOneShot(c, Mathf.Clamp01(v) * Vol);
    }

    // kind: 0 rifle, 1 headshot, 2 knife, 3 explosive
    public void Hit(int kind, bool lethal)
    {
        float p = Random.Range(0.96f, 1.05f);
        if (lethal) { Shot(hitKill, 0.9f, 1f); if (kind == 1) Shot(reward, 0.35f, 1.15f); }
        else if (kind == 1) Shot(hitHead, 0.85f, p);
        else if (kind == 2) Shot(hitKnife, 0.8f, p);
        else Shot(hitBody, 0.75f, p);
    }

    public void Reward(float v) { Shot(reward, v, 1f); }
    public void Streak() { Shot(streak, 0.55f, 1f); }
    public void Pickup() { Shot(pickup, 0.7f, Random.Range(0.97f, 1.04f)); }
    public void Reload() { Shot(reloadC, 0.6f, 1f); }
    public void Dry() { Shot(emptyC, 0.6f, 1f); }
    static AudioClip Pick(AudioClip[] a) { return a == null || a.Length == 0 ? null : a[Random.Range(0, a.Length)]; }

    public void GrenadeThrow() { Shot(grenThrow, 0.6f, Random.Range(0.96f, 1.04f)); }
    public void GrenadeBounce() { Shot(Pick(grenBounce), 0.45f, Random.Range(0.9f, 1.12f)); }
    public void GrenadeBoom() { Shot(Pick(grenBoom), 1.0f, Random.Range(0.94f, 1.06f)); }
    public void Ricochet() { Shot(Pick(ric), 0.32f, Random.Range(0.9f, 1.12f)); }
    public void ImpactHard() { Shot(impactHard, 0.34f, Random.Range(0.92f, 1.08f)); }
    public void Gibs() { Shot(gibs, 0.6f, Random.Range(0.95f, 1.05f)); }
    public void Jump() { Shot(jumpC, 0.45f, Random.Range(0.96f, 1.05f)); }
    public void Land() { Shot(fallC, 0.5f, Random.Range(0.94f, 1.06f)); }

    public void Pain(float health) { Shot(health < 30f ? gasp : pain, 0.75f, Random.Range(0.93f, 1.06f)); }

    public void Step(bool metal, float v)
    {
        var arr = metal ? stepMetal : stepTile;
        int i = Random.Range(0, 3);
        if (arr == stepTile && i == lastTile) i = (i + 1) % 3;
        if (arr == stepMetal && i == lastMetal) i = (i + 1) % 3;
        if (metal) lastMetal = i; else lastTile = i;
        Shot(arr[i], v, Random.Range(0.92f, 1.08f));
    }

    // a grenade close enough to hurt also leaves the ears ringing
    public void Blast(Vector3 at, Vector3 from, float dist)
    {
        if (dist > 16f) return;
        ringT = 3.2f;
        b.volume = 0f;
        heartT = 0f;
    }

    // health 0..1: the heart speeds up as it drops, and the breathing picks up with it
    public void Vitals(float health, bool alive)
    {
        if (!alive) { b.volume = 0f; return; }
        float want = Mathf.Lerp(0.45f, 1.05f, Mathf.Clamp01(health));      // seconds per beat
        float vol = health < 0.45f ? Mathf.Lerp(0.55f, 0.22f, health / 0.45f) : 0f;
        if (ringT > 0f) { ringT -= Time.deltaTime; b.volume = 0f; return; }
        b.volume = vol * Vol;
        b.pitch = Mathf.Clamp(1f / want, 0.6f, 1.9f);
        if (vol <= 0f) { heartT = 0f; return; }
        heartT -= Time.deltaTime;
        if (heartT <= 0f) { heartT = want; Shot(health < 0.25f ? gasp : pain, 0.22f, Random.Range(0.95f, 1.05f)); }
    }

    // far away firefight so the street never sounds empty
    public void Ambience()
    {
        if (distantFire != null) distant = distantFire;
        if (distant == null || a == null) return;
        ambT -= Time.deltaTime;
        if (ambT > 0f) return;
        ambT = Random.Range(4.5f, 11f);
        Shot(distant, Random.Range(0.05f, 0.14f), Random.Range(0.7f, 0.95f));
    }

    void Update()
    {
        if (ringT > 0f)
        {
            if (c != null && !c.isPlaying && ring != null) { c.pitch = 1f; c.PlayOneShot(ring, 0.5f * Vol); }
            ringT -= Time.deltaTime;
        }
    }

    // 58 Hz double thump, no assets needed
    static AudioClip Heartbeat()
    {
        int n = (int)(44100 * 0.7f); var d = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / 44100f, v = 0f;
            for (int k = 0; k < 2; k++)
            {
                float s = t - k * 0.22f;
                if (s < 0f || s > 0.2f) continue;
                v += Mathf.Sin(2f * Mathf.PI * 52f * s) * Mathf.Exp(-22f * s) * (k == 0 ? 1f : 0.62f);
            }
            d[i] = v * 0.9f;
        }
        var c = AudioClip.Create("hb", n, 1, 44100, false); c.SetData(d, 0); return c;
    }

    // 3.7 kHz tone that fades out over three seconds
    static AudioClip Ring()
    {
        int n = (int)(44100 * 3.4f); var d = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / 44100f, fade = Mathf.Pow(1f - t / 3.4f, 1.6f);
            d[i] = (Mathf.Sin(2f * Mathf.PI * 3700f * t) * 0.6f + Mathf.Sin(2f * Mathf.PI * 3840f * t) * 0.4f) * fade * 0.5f;
        }
        var c = AudioClip.Create("ring", n, 1, 44100, false); c.SetData(d, 0); return c;
    }
}
