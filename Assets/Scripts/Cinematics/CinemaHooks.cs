using System.Collections.Generic;
using UnityEngine;

namespace Blackout.Cinematics
{
    /// <summary>
    /// Connects the cutscene player to the game without editing any of its files:
    /// it listens to the three events, keeps the one line that is being said, and picks the
    /// sound for a shot out of the audio the project already owns.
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

        /// <summary>
        /// Plays a chapter the first time its map is loaded. The chapter belongs to the map, not to
        /// the scene: every map in this game is built inside the one scene.
        /// </summary>
        public static void PlayChapterOnce(string id)
        {
            CutsceneData data = CutscenePlayer.Load(id);
            if (data == null) return;
            if (!string.IsNullOrEmpty(data.seenKey) && PlayerPrefs.GetInt(data.seenKey, 0) == 1)
            {
                Debug.Log("[CINEMA] " + id + " already seen on this device");
                return;
            }
            if (!string.IsNullOrEmpty(data.seenKey)) PlayerPrefs.SetInt(data.seenKey, 1);
            Debug.Log("[CINEMA] opening " + id + " on " + Level.Name);
            CutscenePlayer.Play(id);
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

        // The audioCue in the JSON is a written description of the soundscape, not a file name:
        // "رعد بعيد، مطر على الصاج". Each comma-separated piece is matched against the recordings
        // the project already has, and every piece with no recording is logged so nothing goes
        // silent without a line in the log.
        static readonly string[,] CueWords =
        {
            { "قزاز",     "glass_break1" },
            { "أبواب",    "door_close1" },
            { "باب",      "door_open1" },
            { "خطوات",    "step_asphalt1" },
            { "جري",      "step_asphalt3" },
            { "نفس",      "breath_hard1" },
            { "كاسيت",    "bg_music" },
            { "موسيقى",   "bg_music" },
            { "لمبة",     "amb_hum" },
            { "همس",      "amb_room" },
            { "مطر",      "amb_wind" },
            { "رعد",      "amb_wind" },
        };

        static void OnShot(ShotData shot)
        {
            if (shot == null || string.IsNullOrEmpty(shot.audioCue)) return;
            string[] parts = shot.audioCue.Split(new[] { '،', ',' }, System.StringSplitOptions.RemoveEmptyEntries);
            var used = new HashSet<string>();
            var missing = new List<string>();
            foreach (string raw in parts)
            {
                string part = raw.Trim();
                if (part.Length == 0) continue;
                string clip = ClipFor(part);
                if (clip == null) { missing.Add(part); continue; }
                if (!used.Add(clip)) continue;
                AudioClip c = Resources.Load<AudioClip>("Audio/" + clip);
                if (c == null) { missing.Add(part); continue; }
                Play(c);
            }
            if (missing.Count > 0)
                Debug.Log("[CINEMA] " + shot.id + " has no recording for: " + string.Join(" / ", missing.ToArray()));
        }

        static string ClipFor(string part)
        {
            for (int i = 0; i < CueWords.GetLength(0); i++)
                if (part.Contains(CueWords[i, 0])) return CueWords[i, 1];
            return null;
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
