using UnityEngine;

// The game's theme. One clip, named on one line, played by one AudioSource that outlives every scene.
//
// Why a persistent object and not part of a screen: the theme starts on the start screen and has to be
// the same continuous piece of audio when the match comes up. A source owned by a scene stops at the
// scene change and starts again from the top. This one is created before the first scene loads, marked
// DontDestroyOnLoad, and is never stopped or restarted for the whole session.
//
// The bed sits under the effects on purpose: the slider scales MusicCeiling, never 1, so a gunshot or a
// voice line is always louder than the music it plays over.
public sealed class BlackoutMusic : MonoBehaviour
{
    // ---------------------------------------------------------------- the one line
    // Swapping the track is this string and nothing else: put the file at Assets/Resources/<path>.mp3.
    public const string ClipPath = "Audio/blackout_theme_50s";
    // ---------------------------------------------------------------------------------

    public const float MusicCeiling = 0.45f;   // the bed never reaches the effects' level

    static BlackoutMusic instance;

    AudioSource src;
    AudioClip clip;
    bool paused, focus = true, muted;
    float level = 0.5f;

    // ---------------------------------------------------------------- lifecycle
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatic() { instance = null; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Boot() { Ensure(); }

    static BlackoutMusic Ensure()
    {
        if (instance != null) return instance;
        var go = new GameObject("BLACKOUT Theme");
        DontDestroyOnLoad(go);
        return go.AddComponent<BlackoutMusic>();
    }

    void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;
        DontDestroyOnLoad(gameObject);

        src = gameObject.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.loop = true;            // the file is 50.000 s and loops on itself
        src.spatialBlend = 0f;      // 2D: it is the bed, not a sound in the world
        src.priority = 48;          // under the guns, the voices and the interface
        src.volume = 0f;

        clip = Resources.Load<AudioClip>(ClipPath);
        if (clip == null) Debug.LogWarning("BLACKOUT: theme not found at Resources/" + ClipPath);

        level = FpsSettings.music;
        muted = FpsSettings.musicMute;
    }

    // ---------------------------------------------------------------- what the screens call
    // Idempotent by design: the start screen calls it, the match scene calls it, and the second call
    // does nothing, so the music never restarts on the way from one to the other.
    public static void EnsurePlaying()
    {
        var m = Ensure();
        if (m != null) m.Play();
    }

    // The pause screen is the only place the game is frozen; the menus keep the bed running.
    public static void SetGamePaused(bool on)
    {
        if (instance == null) return;
        instance.paused = on;
        instance.Apply();
    }

    public static void SetVolume(float v)
    {
        if (instance == null) return;
        instance.level = Mathf.Clamp01(v);
        instance.Apply();
    }

    public static void SetMuted(bool on)
    {
        if (instance == null) return;
        instance.muted = on;
        instance.Apply();
    }

    public static bool IsPlaying { get { return instance != null && instance.src != null && instance.src.isPlaying; } }

    // ---------------------------------------------------------------- playing
    void Play()
    {
        if (clip == null) return;
        if (src.clip != clip) { src.clip = clip; src.time = 0f; }
        Apply();
    }

    bool Audible { get { return !paused && focus && !muted && level > 0.001f; } }

    void Apply()
    {
        if (src == null) return;
        src.volume = muted ? 0f : level * MusicCeiling;
        if (Audible) { if (!src.isPlaying && src.clip != null) src.Play(); }
        // Pause, never Stop: the position is kept, so unmuting or coming back from the background
        // resumes exactly where it was instead of starting the theme over.
        else if (src.isPlaying) src.Pause();
    }

    // A call, the home button or another app is a pause, not a stop.
    void OnApplicationFocus(bool hasFocus) { focus = hasFocus; Apply(); }
    void OnApplicationPause(bool isPaused) { focus = !isPaused; Apply(); }
}
