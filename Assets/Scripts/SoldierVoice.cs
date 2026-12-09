using UnityEngine;

// The squad's voice: ten recorded lines per voice, one 2D AudioSource, and the discipline that makes
// them read as a squad and not as a crowd. The recordings are in Resources, one folder per voice, so
// the settings choice picks a folder and the level table stays here beside the code.
//
// Two rules the callers never have to think about, which is why they live here and not at the call
// sites:
//  - at least 3.5 s between lines, so four men in one firefight do not talk over each other;
//  - a line that arrives while one is still playing is dropped, never cut in. Half a shouted sentence
//    is worse than a missing one.
public static class SoldierVoice
{
    public enum Line
    {
        Spot = 0, Direction = 1, Cover = 2, Grenade = 3, Behind = 4,
        Hurt = 5, Backup = 6, OpenFire = 7, Reloading = 8, Clear = 9
    }

    const int Lines = 10;
    const float MinGap = 3.5f;

    // The loudest line is +3.5 dB, so the master sits below 0.7 to keep every one of them under 1.0.
    // The relative levels are what the table below is for; this is only the absolute shelf.
    const float BaseGain = 0.62f;

    // How much each recording needs to sit at the same loudness as the others, in dB, measured from
    // the files as delivered. The files themselves are never touched.
    static readonly float[] BoyDb = { -1.1f, -2.0f, -0.7f, -1.0f, -1.3f, 1.1f, -1.4f, -0.4f, -0.5f, 2.8f };
    static readonly float[] GirlDb = { 2.2f, 0.5f, 1.7f, 1.1f, 1.7f, -1.0f, 1.4f, 0.0f, 3.5f, 2.3f };

    static readonly AudioClip[] clips = new AudioClip[Lines];
    static AudioSource src;
    static float lastAt = -999f;
    static int gender;
    static int loadedGender = -1;

    // Reads the setting. Call it after the setting changes; the next line loads the other folder.
    public static void Apply()
    {
        gender = Mathf.Clamp(FpsSettings.soldierVoice, 0, 1);
        loadedGender = -1;
    }

    static void Ensure()
    {
        if (src == null)
        {
            var go = new GameObject("SoldierVoice");
            Object.DontDestroyOnLoad(go);
            src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            // 2D on purpose: these are the squad's lines to the player, not a voice somewhere in the
            // street, so they must not fade with distance or pan with the camera.
            src.spatialBlend = 0f;
            src.volume = 1f;
            // the source filters are the radio, so they have to run: bypassEffects would skip them.
            // The listener effects stay off, so a reverb zone later does not put the squad inside it
            src.bypassEffects = false;
            src.bypassListenerEffects = true;
            // A set, not a man standing beside him: everything above 3.2 kHz is gone, and a little
            // distortion and drive puts the line through a handheld radio. Both are built-in Unity
            // filters, so this costs one low-pass and one waveshaper per line, not a new asset.
            var lp = go.AddComponent<AudioLowPassFilter>();
            lp.cutoffFrequency = 3200f;
            lp.lowpassResonanceQ = 0.7f;
            var clip = go.AddComponent<AudioDistortionFilter>();
            clip.distortionLevel = 0.12f;
        }
        if (loadedGender == gender) return;
        loadedGender = gender;
        string folder = gender == 1 ? "girl" : "boy";
        for (int i = 0; i < Lines; i++)
            clips[i] = Resources.Load<AudioClip>("Audio/SoldierVoices/" + folder + "/v" + (i + 1).ToString("00"));
    }

    public static void Say(Line line)
    {
        Ensure();
        if (src == null) return;
        if (src.isPlaying) return;
        if (Time.time - lastAt < MinGap) return;
        int i = (int)line;
        if (i < 0 || i >= Lines || clips[i] == null) return;
        float db = gender == 1 ? GirlDb[i] : BoyDb[i];
        src.clip = clips[i];
        src.volume = Mathf.Clamp01(FpsSettings.voice) * BaseGain * Mathf.Pow(10f, db / 20f);
        src.Play();
        lastAt = Time.time;
    }
}
