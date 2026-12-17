using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Blackout.Cinematics
{
    /// <summary>
    /// A Battlefield-style sequence: the camera NEVER leaves the player's eyes.
    ///
    /// There is no third person camera, no orbit, no shot that turns into a film. The player keeps
    /// the look stick the whole time; the game walks him along the path it already has, and the
    /// sequence is only a clock for the radio: which line plays when, which cue fires, and how the
    /// control comes back at the end.
    ///
    /// The data is the same JSON shape the cutscenes use, so a sequence is authored the same way and
    /// its lines still come from Resources/Story/stages.json through CinemaScript. What changes is
    /// that nothing here touches a Camera.
    /// </summary>
    public class WalkDirector : MonoBehaviour
    {
        public static WalkDirector Instance { get; private set; }

        /// true while a walk sequence is running. The game keeps ticking; it just reads the three
        /// values below and lets the player look.
        public static bool Active { get; private set; }

        /// the speed the game should walk the player at, in metres per second. 0 = leave his own walk
        /// alone and let him move at his normal speed.
        public static float SpeedTarget { get; private set; }

        /// 0 at the start of the sequence, 1 when the player has full control back. The game multiplies
        /// his movement input by this, so the handover at the end is a ramp and not a cut.
        public static float ControlReturn { get; private set; }

        /// the line on the radio right now: Arabic first, English second, empty strings = hide.
        public static event Action<string, string> LineChanged;
        /// a sound cue for the frame, already resolved against the project's own recordings.
        public static event Action<string> CueFired;
        /// the voice line for the beat: the key of a clip under Resources/Story/Voice. The walk
        /// sequence has no camera, but it is not silent: the radio is the whole point of it.
        public static event Action<string> VoiceFired;
        /// fires with the sequence id when it ends.
        public static event Action<string> Finished;

        public static bool IsPlaying { get { return Active; } }

        Coroutine running;
        bool skipRequested;
        bool lineFinished;
        float skipVisibleAt;
        bool skippable = true;

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        public static bool Play(string id, Action onDone = null)
        {
            if (CutscenePlayer.IsPlaying)
            {
                // the two directors write the same subtitle bar, so only one of them may run
                Debug.LogWarning("[WALK] refused " + id + ": a cutscene is playing");
                return false;
            }
            CutsceneData data = CutscenePlayer.Load(id);
            if (data == null || data.shots == null || data.shots.Length == 0)
            {
                Debug.LogWarning("[WALK] nothing to play: " + id);
                return false;
            }
            if (Instance == null)
            {
                var go = new GameObject("~WalkDirector");
                go.AddComponent<WalkDirector>();
            }
            if (Instance == null) return false;
            Instance.StartSequence(data, onDone);
            return true;
        }

        /// the player's skip: the sequence stops where it is and hands control back at once
        public static void Skip()
        {
            if (Instance == null || !Active || !Instance.skippable) return;
            Instance.skipRequested = true;
        }

        public static bool CanSkip
        {
            get { return Active && Instance != null && Instance.skippable && Time.unscaledTime >= Instance.skipVisibleAt; }
        }

        /// the game calls this when the line playing over the held last beat has finished, so the
        /// sequence ends on the audio and never cuts a line to fit a clock.
        public static void NotifyLineFinished()
        {
            if (Instance != null) Instance.lineFinished = true;
        }

        /// The clock the sequence runs on. Normally unscaled time, so a pause menu cannot stop the
        /// radio. A capture fixes the frame rate (Time.captureFramerate) and unscaled time ignores
        /// that, so under a capture the sequence used to run at render speed and finish in two
        /// seconds. When a frame rate is fixed, the sequence advances on the same fixed step the rest
        /// of the game does.
        static float Step()
        {
            return Time.captureFramerate > 0 ? Time.deltaTime : Time.unscaledDeltaTime;
        }

        void StartSequence(CutsceneData data, Action onDone)
        {
            if (running != null) StopCoroutine(running);
            running = StartCoroutine(Run(data, onDone));
        }

        IEnumerator Run(CutsceneData data, Action onDone)
        {
            Active = true;
            skipRequested = false;
            lineFinished = false;
            skippable = data.skippable;
            SpeedTarget = data.walkSpeed > 0f ? data.walkSpeed : 0f;
            ControlReturn = 0f;
            skipVisibleAt = Time.unscaledTime + Mathf.Max(0f, data.skipDelay);
            Debug.Log("[WALK] start " + data.id + " at " + SpeedTarget.ToString("0.0") + " m/s, look stays with the player");

            ShotData[] beats = data.shots;
            for (int i = 0; i < beats.Length; i++)
            {
                if (skipRequested) break;
                ShotData beat = beats[i];
                if (beat == null) continue;

                if (LineChanged != null) LineChanged(beat.line, beat.lineEn);
                if (VoiceFired != null && !string.IsNullOrEmpty(beat.voKey)) VoiceFired(beat.voKey);
                if (CueFired != null)
                {
                    string[] cues = CutscenePlayer.CueIds(beat);
                    for (int c = 0; c < cues.Length; c++) CueFired(cues[c]);
                }

                float dur = Mathf.Max(0.1f, beat.duration);
                float t = 0f;
                while (t < dur && !skipRequested)
                {
                    t += Step();
                    yield return null;
                }

                if (beat.holdTail && data.tailMaxSeconds > 0f && !skipRequested)
                {
                    float deadline = Time.unscaledTime + data.tailMaxSeconds;
                    while (!skipRequested && !lineFinished && Time.unscaledTime < deadline)
                        yield return null;
                    Debug.Log("[WALK] tail " + (lineFinished ? "ended on the voice" : "hit its cap"));
                }
            }

            if (LineChanged != null) LineChanged(string.Empty, string.Empty);

            // the handover: control comes back as a ramp, and the player never sees a cut
            float back = data.controlReturnSeconds > 0f ? data.controlReturnSeconds : 1.2f;
            float r = 0f;
            while (r < back && !skipRequested)
            {
                r += Step();
                ControlReturn = Mathf.Clamp01(r / back);
                yield return null;
            }

            ControlReturn = 1f;
            SpeedTarget = 0f;
            Active = false;
            running = null;
            if (!string.IsNullOrEmpty(data.seenKey))
            {
                PlayerPrefs.SetInt(data.seenKey, 1);
                PlayerPrefs.Save();
            }
            Debug.Log("[WALK] finished " + data.id);
            if (Finished != null) Finished(data.id);
            if (onDone != null) onDone();
        }
    }
}
