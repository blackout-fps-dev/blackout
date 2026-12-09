using UnityEngine;

namespace Blackout.Cinematics
{
    /// <summary>
    /// Connects the cutscene player to the game without editing any of its files:
    /// it listens to the three events and keeps the one line that is being said.
    /// The game reads Active for the input lock, the HUD and the subtitle bar.
    /// </summary>
    public static class CinemaHooks
    {
        /// <summary>true while a cutscene is playing: the game must not take input or tick the AI.</summary>
        public static bool Active { get; private set; }
        public static string Ar { get; private set; }
        public static string En { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            CutscenePlayer.CinematicStateChanged -= OnState;
            CutscenePlayer.CinematicStateChanged += OnState;
            CutscenePlayer.SubtitleChanged -= OnSub;
            CutscenePlayer.SubtitleChanged += OnSub;
            CutscenePlayer.ShotStarted -= OnShot;
            CutscenePlayer.ShotStarted += OnShot;
            CutscenePlayer.Finished -= OnFinished;
            CutscenePlayer.Finished += OnFinished;
            Debug.Log("[CINEMA] hooks installed");
        }

        static void OnState(bool playing)
        {
            Active = playing;
            if (!playing) { Ar = null; En = null; }
            Debug.Log("[CINEMA] state " + (playing ? "playing" : "ended"));
        }

        static void OnSub(string ar, string en) { Ar = ar; En = en; }

        static void OnFinished(string id)
        {
            Active = false; Ar = null; En = null;
            Debug.Log("[CINEMA] finished " + id);
        }

        // The audioCue in the JSON is a written description of the sound ("دistant thunder, rain on
        // tin"), not a file name, and none of those recordings exist in Resources/Audio yet. The cue
        // is logged so the missing sound is visible in the log instead of silently absent.
        static void OnShot(ShotData shot)
        {
            if (shot == null) return;
            if (!string.IsNullOrEmpty(shot.audioCue))
                Debug.Log("[CINEMA] shot " + shot.id + " cue: " + shot.audioCue);
            AudioClip clip = string.IsNullOrEmpty(shot.audioCue) ? null : Resources.Load<AudioClip>("Audio/" + shot.audioCue);
            if (clip != null) Play(clip);
        }

        static AudioSource cueSrc;

        static void Play(AudioClip c)
        {
            if (cueSrc == null)
            {
                var go = new GameObject("~CinemaAudio");
                Object.DontDestroyOnLoad(go);
                cueSrc = go.AddComponent<AudioSource>();
                cueSrc.playOnAwake = false;
                cueSrc.spatialBlend = 0f;
            }
            cueSrc.PlayOneShot(c, 0.85f);
        }
    }
}
