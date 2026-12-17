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
        Hurt = 5, Backup = 6, OpenFire = 7, Reloading = 8, Clear = 9,
        // the three the squad set carries beyond the original ten, wired to events rather than to
        // states: one of theirs went down, the objective was taken, and one of ours went down
        Down = 10, Secured = 11, ManDown = 12,
        // Appended, never inserted: the slot order is the file order, so a take lands by name.
        Right = 13, Left = 14, Throw = 15
    }

    const int Lines = 16;

    // The squad set is one folder of named lines, dropped in as a set. Its names are the slots, so a
    // take lands in the right event without a code change:
    //
    //   spot  direction  cover  grenade  behind  hurt  backup  openfire  reload  clear  down  secured
    //
    // The two-voice boy/girl folders from before still load behind it: any slot the set does not fill
    // falls back to them, and a tree with no set at all behaves exactly as it did.
    const string SetFolder = "Audio/SoldierVoices/radiosoldier";
    static readonly string[] Slot =
    {
        "spot", "direction", "cover", "grenade", "behind", "hurt",
        "backup", "openfire", "reload", "clear", "down", "secured", "man_down",
        "right", "left", "throw"
    };
    // the fallback clip for a slot the two-voice folders do not have, so a man-down call exists before
    // the set lands
    static readonly string[] SlotFallback = { null, null, null, null, null, null, null, null, null, null, "Audio/voice_call_down", null, null, null, null, null };
    const float MinGap = 3.5f;

    // The loudest line is +3.5 dB, so the master sits below 0.7 to keep every one of them under 1.0.
    // The relative levels are what the table below is for; this is only the absolute shelf.
    const float BaseGain = 0.62f;

    // How much each recording needs to sit at the same loudness as the others, in dB, measured from
    // the files as delivered. The files themselves are never touched.
    static readonly float[] BoyDb = { -1.1f, -2.0f, -0.7f, -1.0f, -1.3f, 1.1f, -1.4f, -0.4f, -0.5f, 2.8f, 0f, 0f, 0f };
    static readonly float[] GirlDb = { 2.2f, 0.5f, 1.7f, 1.1f, 1.7f, -1.0f, 1.4f, 0.0f, 3.5f, 2.3f, 0f, 0f, 0f };

    static readonly AudioClip[] clips = new AudioClip[Lines];
    static AudioSource src;
    static AudioLowPassFilter lpF;
    static AudioDistortionFilter distF;
    // true when the squad set is the one loaded: it is already radio-forward, so the game's own radio
    // filter goes lighter on it instead of stacking a second radio on top of the first
    static bool setA;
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
            lpF = go.AddComponent<AudioLowPassFilter>();
            lpF.cutoffFrequency = 3200f;
            lpF.lowpassResonanceQ = 0.7f;
            distF = go.AddComponent<AudioDistortionFilter>();
            distF.distortionLevel = 0.12f;
        }
        if (loadedGender == gender) return;
        loadedGender = gender;

        // the set first: named slots, one file per slot
        setA = false;
        for (int i = 0; i < Lines; i++)
        {
            clips[i] = Resources.Load<AudioClip>(SetFolder + "/" + Slot[i]);
            if (clips[i] != null) setA = true;
        }
        if (!setA)
        {
            // no set in the tree: the two-voice folders, exactly as they were, plus the one clip the
            // old folders never had so a man-down call still exists
            string folder = gender == 1 ? "girl" : "boy";
            for (int i = 0; i < Lines; i++)
            {
                clips[i] = Resources.Load<AudioClip>("Audio/SoldierVoices/" + folder + "/v" + (i + 1).ToString("00"));
                if (clips[i] == null && SlotFallback[i] != null)
                    clips[i] = Resources.Load<AudioClip>(SlotFallback[i]);
            }
        }
        // With the set in the tree there is no fallback into the old folders on purpose: a slot the set
        // does not fill stays silent rather than mixing a second voice into the squad mid-sentence.
        if (lpF != null) lpF.cutoffFrequency = setA ? 5200f : 3200f;
        if (distF != null) distF.distortionLevel = setA ? 0.05f : 0.12f;
        Debug.Log("SOLDIERVOICE: " + (setA ? "squad set (radiosoldier) with a lighter radio filter" : "two-voice folders")
                  + ", down line " + (clips[(int)Line.Down] != null ? "present" : "missing"));
    }

    public static void Say(Line line)
    {
        Ensure();
        if (src == null) return;
        if (src.isPlaying) return;
        if (Time.time - lastAt < MinGap) return;
        int i = (int)line;
        if (i < 0 || i >= Lines || clips[i] == null) return;
        // the squad set is delivered at matched loudness, so its own gain table would be a second
        // correction on top of one already made; the two-voice folders still need theirs
        float db = setA ? 0f : (gender == 1 ? GirlDb[i] : BoyDb[i]);
        src.clip = clips[i];
        src.volume = Mathf.Clamp01(FpsSettings.voice) * BaseGain * Mathf.Pow(10f, db / 20f);
        src.Play();
        lastAt = Time.time;
    }
}
