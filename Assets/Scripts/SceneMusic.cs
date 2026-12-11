using UnityEngine;

// Scene music: four tracks, one per kind of place, crossfaded when the place changes instead of cut.
//
// The levels are measured, not guessed. Every file was run through volumedetect and the gain below is
// what brings it to the same mean level, then a master keeps the whole bed under the gunfire, which
// plays at 1.0.
//   night   (cand2 hardwar)      mean -13.2 dB   gain 0.58
//   combat  (cand1 brute_force)  mean -16.1 dB   gain 0.80
//   waves   (cand3 commando)     mean -23.8 dB   gain 1.95   <- the 8 dB the agent reported, measured
//   menu    (cand4 bass140)      mean -10.1 dB   gain 0.40
//
// The place comes from the map name the game already has and from the mission's own scenario: a defend
// wave is a different track from a street, and the sea wall gets nothing at all, which is what he asked
// for - water and wind only.
public static class SceneMusic
{
    public enum Zone { None = 0, Night = 1, Combat = 2, Waves = 3, Menu = 4 }

    static readonly string[] Clip =
    {
        null,
        "Audio/Music/music_night",
        "Audio/Music/music_combat",
        "Audio/Music/music_waves",
        "Audio/Music/music_menu"
    };
    static readonly float[] Gain = { 0f, 0.58f, 0.80f, 1.95f, 0.40f };
    // Doubled on 2026-12-11 so that the slider's default (0.5) reproduces exactly the level he heard
    // before the slider was wired to the beds: 0.60 * 0.5 is the 0.30 that used to play regardless. The
    // slider still has room both ways, and nothing in the mix had to be re-measured by ear.
    static readonly float[] Master = { 0f, 0.60f, 0.60f, 0.60f, 1.10f };
    const float FadeTime = 2.5f;
    // a street stops being a street when the shooting starts, and goes back to being one when it has
    // been quiet for this long
    const float HotAfter = 8f;

    public static bool On { get; private set; }
    // set by FpsGame on every screen change: true on every screen the player reads before a match
    public static bool InMenu;
    public static Zone Current { get { return cur; } }

    static Zone cur = Zone.None, want = Zone.None;
    static AudioSource a, b;
    static bool aIsCurrent = true;
    static float fade = 1f;
    static Host host;
    static string lastWhy = "not built";

    public static void Build(FpsGame game)
    {
        if (host == null)
        {
            var go = new GameObject("SceneMusic");
            Object.DontDestroyOnLoad(go);
            a = go.AddComponent<AudioSource>();
            b = go.AddComponent<AudioSource>();
            for (int i = 0; i < 2; i++)
            {
                var s = i == 0 ? a : b;
                s.loop = true; s.playOnAwake = false; s.spatialBlend = 0f; s.volume = 0f;
            }
            host = go.AddComponent<Host>();
        }
        On = true;
        // the old rotation played the menu's music list; in a match the scene bed is the only music
        if (game != null) game.StopRotationMusic();
        cur = want = Zone.None; fade = 1f;
        Debug.Log("SCENEMUSIC up: " + lastWhy);
    }

    // The music slider, linear, the same curve the other buses use: fx and voice are multiplied into
    // their source volumes the same way, and master is applied once on the listener.
    static float MusicVol() { return Mathf.Clamp01(FpsSettings.music); }

    public static string Report()
    {
        return "zone=" + cur + " fade=" + fade.ToString("F2") + " vol=" + (aIsCurrent ? a : b).volume.ToString("F2");
    }

    // the place, from what the game already knows
    static Zone ZoneNow()
    {
        // the menu is its own place, and it is the one track he picked for it
        if (InMenu) return Zone.Menu;
        string n = (Level.Name ?? "").ToUpperInvariant();
        if (n.Contains("SEA WALL")) return Zone.None;                 // water and wind only
        if (Mission.Cur.kind == Scenario.Defend) return Zone.Waves;    // the defend waves
        bool inside = n.Contains("WAREHOUSE") || n.Contains("GARAGE") || n.Contains("METRO")
                   || n.Contains("BUILDING") || n.Contains("DEPOT");
        if (inside) return Zone.Night;                                 // clearing inside uses the night bed
        bool hot = Time.time - FpsGame.LastShotAt < HotAfter;
        return hot ? Zone.Combat : Zone.Night;
    }

    static void Start(Zone z)
    {
        if (z == Zone.None) { want = z; fade = 0f; return; }
        var src = aIsCurrent ? b : a;
        var clip = Resources.Load<AudioClip>(Clip[(int)z]);
        if (clip == null) { lastWhy = "missing " + Clip[(int)z]; want = Zone.None; return; }
        src.clip = clip; src.volume = 0f; src.Play();
        aIsCurrent = !aIsCurrent;
        want = z; fade = 0f;
        lastWhy = "playing " + clip.name + " gain " + Gain[(int)z];
    }

    public static void Tick(float dt)
    {
        if (!On) return;
        var z = ZoneNow();
        if (z != want) Start(z);

        if (fade < 1f)
        {
            fade = Mathf.Min(1f, fade + dt / FadeTime);
            var now = aIsCurrent ? a : b;
            var old = aIsCurrent ? b : a;
            float k = fade * fade * (3f - 2f * fade);          // smoothstep, no click at either end
            if (want != Zone.None) now.volume = Master[(int)want] * Gain[(int)want] * k * MusicVol();
            old.volume = Mathf.Max(0f, old.volume - dt * 0.4f);
            if (old.volume <= 0.001f && old.isPlaying) old.Stop();
        }
        else if (want == Zone.None)
        {
            var now = aIsCurrent ? a : b;
            now.volume = Mathf.MoveTowards(now.volume, 0f, dt * 0.4f);
            if (now.volume <= 0.001f && now.isPlaying) now.Stop();
        }
        else
        {
            // The music slider is read every frame, so moving it in the settings screen changes the bed
            // under it while it plays, the same way the fx and voice sliders act on their own sources.
            var now = aIsCurrent ? a : b;
            // clamped at 1: the loudest bed at the top of the slider would otherwise run past unity and
            // clip on the device, and a slider that clips at the top is worse than one that tops out
            now.volume = Mathf.Clamp01(Master[(int)want] * Gain[(int)want] * MusicVol());
        }
    }

    class Host : MonoBehaviour { void Update() { SceneMusic.Tick(Time.unscaledDeltaTime); } }
}
