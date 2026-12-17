using System.Collections.Generic;
using UnityEngine;

namespace Blackout.Cinematics
{
    /// <summary>
    /// Connects the cutscene player to the game without editing any of its files:
    /// it listens to the four events, keeps the one line that is being said, and picks the
    /// sound for a shot out of the recordings this project already owns.
    /// The game reads Active for the input lock, the HUD, the bars and the subtitle bar.
    /// </summary>
    public static class CinemaHooks
    {
        /// <summary>true while a cutscene is playing: the game must not take input or tick the AI.</summary>
        public static bool Active { get; private set; }
        public static string Ar { get; private set; }
        public static string En { get; private set; }

        // cue id -> the recording this project already has. Every cue the manifest marks as
        // "source" is not here on purpose: it has no file yet, and it is logged instead of played.
        static readonly Dictionary<string, string[]> Cues = new Dictionary<string, string[]>
        {
            { "AMB_CITY_NIGHT",  new[] { "amb_city" } },
            { "AMB_HARBOR",      new[] { "amb_wind" } },
            { "AMB_INDOOR_TONE", new[] { "amb_wind" } },
            { "AMB_WIND",        new[] { "amb_wind" } },
            { "SFX_CROWD_FAR",   new[] { "amb_city" } },
            { "SFX_FOOTSTEPS",   new[] { "step_asphalt1" } },
            // the CC0 set delivered for the cutscenes: the first file is the one that plays, the
            // alternates stay in the folder until a shot needs them
            { "AMB_RAIN_LIGHT",     new[] { "SFX_Cutscene/rain_loop_xfade" } },
            { "SFX_RADIO_STATIC",   new[] { "SFX_Cutscene/radio_static_crackle" } },
            { "SFX_SIGN_CREAK",     new[] { "SFX_Cutscene/shop_sign_creak_wind" } },
            { "SFX_TUKTUK",         new[] { "SFX_Cutscene/tuktuk_engine_idle", "SFX_Cutscene/tuktuk_passby" } },
            { "SFX_BRAKE",          new[] { "SFX_Cutscene/brakes_squeal_stop", "SFX_Cutscene/brakes_decel_to_stop" } },
            // the thunder trimmed to the first 10 s so the rumble lands on the cut; the full
            // 14 s file stays in the folder for a background bed
            { "AMB_THUNDER_FAR",    new[] { "SFX_Cutscene/thunder_distant_rumble_10s", "SFX_Cutscene/thunder_distant_rumble" } },
            // recordings the library already had, which the manifest counted as missing
            { "SFX_GLASS_BREAK",    new[] { "glass_break1" } },
            { "SFX_GUNFIRE_FAR",    new[] { "gun_rifle_far" } },
            // the frame and the walk sequences: the room tone, the set, the underground
            { "AMB_ROOM_TONE",      new[] { "amb_room" } },
            { "AMB_TUNNEL",         new[] { "amb_hum" } },
            { "SFX_TAPE_CLICK",     new[] { "casing_metal1" } },
            { "SFX_BOLT_PULL",      new[] { "bolt_pull1", "bolt_pull2" } },
            // the intro track: what the player hears first, so the cutscene opens on the same music.
            // MUS_TENSION is cut from it and is not processed yet, so it points at the same file.
            { "MUS_INTRO",          new[] { "music_war" } },
            { "MUS_TENSION",        new[] { "music_war" } },
        };

        // one line per missing cue, not one per shot: the log stays readable
        static readonly HashSet<string> loggedMissing = new HashSet<string>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            CutscenePlayer.CinematicStateChanged -= OnState;
            CutscenePlayer.CinematicStateChanged += OnState;
            CutscenePlayer.SubtitleChanged -= OnSub;
            CutscenePlayer.SubtitleChanged += OnSub;
            CutscenePlayer.ShotStarted -= OnShot;
            CutscenePlayer.ShotStarted += OnShot;
            CutscenePlayer.MusicChanged -= OnMusic;
            CutscenePlayer.MusicChanged += OnMusic;
            CutscenePlayer.Finished -= OnFinished;
            CutscenePlayer.Finished += OnFinished;

            // a walk sequence has no camera, but it says lines and fires cues the same way
            WalkDirector.LineChanged -= OnSub;
            WalkDirector.LineChanged += OnSub;
            WalkDirector.CueFired -= OnCue;
            WalkDirector.CueFired += OnCue;
            WalkDirector.VoiceFired -= OnVoice;
            WalkDirector.VoiceFired += OnVoice;
            WalkDirector.Finished -= OnWalkFinished;
            WalkDirector.Finished += OnWalkFinished;
            Debug.Log("[CINEMA] hooks installed");
        }

        /// plays one cue id from the same table the cutscenes use
        public static void PlayCue(string cueId)
        {
            if (string.IsNullOrEmpty(cueId)) return;
            AudioClip clip = ClipFor(cueId.Trim());
            if (clip != null) Play(clip);
        }

        static void OnCue(string cueId) { PlayCue(cueId); }

        // the same rule the cutscene shots follow: the key is the file name under Story/Voice
        static void OnVoice(string voKey)
        {
            if (string.IsNullOrEmpty(voKey)) return;
            AudioClip vo = Resources.Load<AudioClip>("Story/Voice/" + voKey);
            if (vo != null) Play(vo);
            else if (loggedMissing.Add("vo:" + voKey))
                Debug.Log("[CINEMA] no voice clip Story/Voice/" + voKey + " (logged once)");
        }

        static void OnWalkFinished(string id)
        {
            Ar = null; En = null;
            Debug.Log("[CINEMA] walk sequence finished " + id);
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

            // A WALK SEQUENCE IS NOT A CUTSCENE. The chapter openings keep the camera in his eyes and
            // let the game walk him; that is the walk director's job, and it is the only one of the two
            // that lets the match keep ticking. Sending a walkMode file to CutscenePlayer froze the
            // world and played the radio over a still picture.
            if (data.walkMode)
            {
                Debug.Log("[CINEMA] opening " + id + " as a walk on " + Level.Name);
                WalkDirector.Play(id);
                return;
            }

            Debug.Log("[CINEMA] opening " + id + " on " + Level.Name);
            CutscenePlayer.Play(id);
        }

        /// <summary>
        /// A match start inherits nothing from the menu. If the flag is set while no cutscene is
        /// playing, the match returns out of its own tick every frame: the camera never moves, no
        /// input, no AI, the picture never changes, and the sound keeps playing.
        /// </summary>
        public static void Reset()
        {
            if (Active) Debug.Log("[CINEMA] clearing a stale active flag at match start");
            Active = false; Ar = null; En = null;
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

        static void OnMusic(string cue)
        {
            if (string.IsNullOrEmpty(cue)) { StopMusic(); return; }
            AudioClip clip = ClipFor(cue);
            if (clip == null) return;
            if (musicSrc == null)
            {
                var go = new GameObject("~CinemaMusic");
                Object.DontDestroyOnLoad(go);
                musicSrc = go.AddComponent<AudioSource>();
                musicSrc.playOnAwake = false;
                musicSrc.spatialBlend = 0f;
                musicSrc.loop = true;
            }
            musicSrc.clip = clip;
            musicSrc.volume = 0.55f;
            musicSrc.Play();
            Debug.Log("[CINEMA] music " + cue);
        }

        static void StopMusic()
        {
            if (musicSrc != null && musicSrc.isPlaying) musicSrc.Stop();
        }

        static void OnShot(ShotData shot)
        {
            if (shot == null) return;
            // the shot's own voice line, if it has one. The key is the file name under
            // Resources/Story/Voice, which is where the story director already looks for its lines, so a
            // line recorded once serves both the frame and the mission it came from.
            if (!string.IsNullOrEmpty(shot.voKey))
            {
                AudioClip vo = Resources.Load<AudioClip>("Story/Voice/" + shot.voKey);
                if (vo != null) Play(vo);
                else if (loggedMissing.Add("vo:" + shot.voKey))
                    Debug.Log("[CINEMA] no voice clip Story/Voice/" + shot.voKey + " (logged once)");
            }
            if (string.IsNullOrEmpty(shot.audioCue)) return;
            string[] ids = shot.audioCue.Split(new[] { ',', '،' }, System.StringSplitOptions.RemoveEmptyEntries);
            var used = new HashSet<string>();
            foreach (string raw in ids)
            {
                string id = raw.Trim();
                if (id.Length == 0) continue;
                AudioClip clip = ClipFor(id);
                if (clip == null) continue;
                if (!used.Add(clip.name)) continue;
                Play(clip);
            }
        }

        // returns the clip, or null and one log line per cue id the project has no recording for
        static AudioClip ClipFor(string cue)
        {
            string[] names;
            if (!Cues.TryGetValue(cue, out names))
            {
                if (loggedMissing.Add(cue))
                    Debug.Log("[CINEMA] no recording for cue " + cue + " (logged once)");
                return null;
            }
            for (int i = 0; i < names.Length; i++)
            {
                AudioClip c = Resources.Load<AudioClip>("Audio/" + names[i]);
                if (c != null) return c;
            }
            if (loggedMissing.Add(cue))
                Debug.LogWarning("[CINEMA] cue " + cue + " points at a file that is not in Resources/Audio");
            return null;
        }

        static AudioSource cueSrc, musicSrc;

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
