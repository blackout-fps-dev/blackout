using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Blackout.Cinematics
{
    /// Plays a cutscene by moving the game camera along the shots in a JSON file.
    /// No video, no extra camera, no scene edits: the map you already loaded is the set.
    public class CutscenePlayer : MonoBehaviour
    {
        public static CutscenePlayer Instance { get; private set; }
        public static bool IsPlaying { get; private set; }
        /// <summary>true while the letterbox bars should be drawn: the game draws them, not a canvas.</summary>
        public static bool Letterbox { get; private set; }
        /// <summary>true once the skip delay has passed, so the game can show the skip hint.</summary>
        public static bool CanSkip { get { return IsPlaying && Instance != null && Time.unscaledTime >= Instance.skipVisibleAt; } }

        /// true when a cutscene starts, false when it ends. Use it to lock input, hide the HUD, pause AI.
        public static event Action<bool> CinematicStateChanged;
        /// the current subtitle line: Arabic first, English second. Empty strings mean "hide".
        public static event Action<string, string> SubtitleChanged;
        /// fires with the cutscene id when playback ends or is skipped.
        public static event Action<string> Finished;
        /// fires when a shot starts, so the game's audio system can start its bed or one-shot.
        public static event Action<ShotData> ShotStarted;
        /// fires with the cutscene's music cue id at the start, and with an empty string at the end.
        public static event Action<string> MusicChanged;
        /// the practical light the shot needs on screen (Arabic note from the shot list). Empty = none named.
        public static event Action<string> LightChanged;

        /// the shot on screen right now, null between cutscenes. Handy for debug overlays.
        public static ShotData CurrentShot { get; private set; }

        /// the title card the current shot holds on screen, empty when there is none.
        public static string Card { get; private set; }

        /// the game calls this when the line playing over the held last frame has finished, so the
        /// cutscene can end on the audio instead of on the clock.
        public static void NotifyLineFinished()
        {
            if (Instance != null) Instance.lineFinished = true;
        }

        bool lineFinished;


        Camera cam;
        Transform camT;
        Vector3 savedPos;
        Quaternion savedRot;
        float savedFov;
        readonly List<MonoBehaviour> pausedBehaviours = new List<MonoBehaviour>();

        Coroutine running;
        bool skipRequested;
        bool musicStarted;
        bool skippable = true;
        float skipVisibleAt;
        float lastTapAt = -1f;

        // what is playing, so Restart can replay it from the first shot
        CutsceneData lastData;
        ShotData[] lastShots;
        bool lastIsMoment;
        string lastSuffix = string.Empty;
        Action lastDone;

        // anchor free framing: the point a shot looks at when its lookAt is set
        Transform originT;
        Vector3 lookPoint;
        bool hasLook;

        Transform fromAnchor;
        Transform toAnchor;
        Transform lookTarget;
        Transform player;
        Vector3 fromPos;
        Vector3 toPos;
        Vector3 forwardDir = Vector3.forward;
        float orbitSweep = 45f;

        // THE SHOT'S VOICE. Every shot in the data carries a voKey and the player never read it, so an opening
        // cutscene was silent subtitles even when the wav existed: the stage path loads
        // Resources/Story/Voice/<key> and this now does the same. A missing clip is a warning once per key, not
        // an error, because the audio is dropped in after the lines are written.
        AudioSource voice;
        readonly HashSet<string> voiceWarned = new HashSet<string>();

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        void PlayVoice(ShotData shot)
        {
            if (shot == null || string.IsNullOrEmpty(shot.voKey)) return;
            if (voice == null)
            {
                voice = gameObject.GetComponent<AudioSource>();
                if (voice == null) voice = gameObject.AddComponent<AudioSource>();
                voice.playOnAwake = false;
                voice.spatialBlend = 0f;      // a cutscene line is not somewhere in the room
            }
            var clip = Resources.Load<AudioClip>("Story/Voice/" + shot.voKey);
            if (clip == null)
            {
                if (voiceWarned.Add(shot.voKey))
                    Debug.LogWarning("[CINEMA] no voice clip at Resources/Story/Voice/" + shot.voKey + " (shot " + shot.id + ")");
                return;
            }
            voice.Stop();
            voice.clip = clip;
            voice.Play();
            lineFinished = false;
            // the tail waits on the line: when the clip ends the held last frame may come down. Counted on the
            // unscaled clock, because a cutscene holds timeScale where it likes and Invoke would never fire.
            voiceEndsAt = Time.unscaledTime + Mathf.Max(0.01f, clip.length);
        }

        float voiceEndsAt = -1f;

        void Update()
        {
            // the line that was playing has ended: the held last frame is allowed to come down
            if (voiceEndsAt > 0f && Time.unscaledTime >= voiceEndsAt)
            {
                voiceEndsAt = -1f;
                lineFinished = true;
            }
            if (!IsPlaying) return;

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (CanSkipNow()) Skip();
                return;
            }

            bool tap = false;
            if (Input.touchCount > 0)
            {
                if (Input.touchCount == 1 && Input.GetTouch(0).phase == TouchPhase.Began) tap = true;
            }
            else if (Input.GetMouseButtonDown(0))
            {
                tap = true;
            }

            if (tap && CanSkipNow())
            {
                if (lastTapAt > 0f && Time.unscaledTime - lastTapAt < 0.35f)
                {
                    lastTapAt = -1f;
                    Skip();
                }
                else
                {
                    lastTapAt = Time.unscaledTime;
                }
            }
        }

        /// true when the player is allowed to skip right now: the cutscene is skippable and the
        /// skip delay has passed. The game shows its skip hint from the same flag.
        bool CanSkipNow()
        {
            return IsPlaying && skippable && Time.unscaledTime >= skipVisibleAt;
        }

        /// replay the cutscene that is playing from its first shot, for a restart button and for
        /// looking at a shot again after a change. Returns false when nothing is playing.
        public static bool Restart()
        {
            if (Instance == null) return false;
            return Instance.RestartNow();
        }

        bool RestartNow()
        {
            if (lastData == null || lastShots == null || lastShots.Length == 0) return false;
            if (running != null) StopCoroutine(running);
            running = null;
            Time.timeScale = 1f;
            // put the camera back where the run found it, so the restart starts from the same frame
            if (camT != null)
            {
                camT.position = savedPos;
                camT.rotation = savedRot;
            }
            if (cam != null && savedFov > 0f) cam.fieldOfView = savedFov;
            StartCutscene(lastData, lastShots, lastIsMoment, lastSuffix, lastDone);
            Debug.Log("[CINEMA] restart " + lastData.id);
            return true;
        }

        public static CutsceneData Load(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            TextAsset asset = Resources.Load<TextAsset>("Cinematics/" + id);
            if (asset == null)
            {
                Debug.LogWarning("[CINEMA] missing Resources/Cinematics/" + id + ".json");
                return null;
            }
            CutsceneData data = JsonUtility.FromJson<CutsceneData>(asset.text);
            if (data == null) Debug.LogWarning("[CINEMA] could not parse " + id);
            // a shot that names a stage and beat says the line from the campaign script, not a copy
            else CinemaScript.Resolve(data);
            return data;
        }

        /// the chapter opening cutscene
        public static bool Play(string id, Action onDone = null)
        {
            CutsceneData data = Load(id);
            if (data == null || data.shots == null || data.shots.Length == 0) return false;
            if (Instance == null) CutsceneBootstrap.EnsureRig();
            if (Instance == null) return false;
            Instance.StartCutscene(data, data.shots, false, "", onDone);
            return true;
        }

        /// the chapter ending cinematic: played when the chapter closes, after the last playable beat
        public static bool PlayEnding(string id, Action onDone = null)
        {
            CutsceneData data = Load(id);
            if (data == null || data.ending == null || data.ending.shots == null || data.ending.shots.Length == 0)
            {
                Debug.LogWarning("[CINEMA] no ending cinematic in " + id);
                return false;
            }
            if (Instance == null) CutsceneBootstrap.EnsureRig();
            if (Instance == null) return false;
            Instance.StartCutscene(data, data.ending.shots, false, "_ending", onDone);
            return true;
        }

        /// one closing beat of the epilogue, chosen by the campaign ending: key "A", "B" or "C"
        public static bool PlayEpilogueEnding(string key, Action onDone = null)
        {
            CutsceneData data = Load("epilogue");
            if (data == null || data.endings == null) return false;
            for (int i = 0; i < data.endings.Length; i++)
            {
                EpilogueEnding e = data.endings[i];
                if (e == null || e.key != key) continue;
                if (e.shots == null || e.shots.Length == 0) return false;
                if (Instance == null) CutsceneBootstrap.EnsureRig();
                if (Instance == null) return false;
                Instance.StartCutscene(data, e.shots, false, "_end_" + key, onDone);
                return true;
            }
            Debug.LogWarning("[CINEMA] epilogue ending not found: " + key);
            return false;
        }

        public static bool PlayMoment(string cutsceneId, string momentId, Action onDone = null)
        {
            CutsceneData data = Load(cutsceneId);
            if (data == null || data.moments == null) return false;
            for (int i = 0; i < data.moments.Length; i++)
            {
                ShotData m = data.moments[i];
                if (m == null || m.id != momentId) continue;
                if (Instance == null) CutsceneBootstrap.EnsureRig();
                if (Instance == null) return false;
                Instance.StartCutscene(data, new ShotData[] { m }, true, "", onDone);
                return true;
            }
            Debug.LogWarning("[CINEMA] moment not found: " + cutsceneId + " / " + momentId);
            return false;
        }

        /// the cue IDs of a shot, already split. Empty array when the shot has no audio.
        public static string[] CueIds(ShotData shot)
        {
            if (shot == null || string.IsNullOrEmpty(shot.audioCue)) return new string[0];
            return shot.audioCue.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
        }

        public static void Skip()
        {
            if (Instance == null || !IsPlaying) return;
            if (!Instance.skippable) return;
            Instance.skipRequested = true;
        }

        void StartCutscene(CutsceneData data, ShotData[] shots, bool isMoment, string seenSuffix, Action onDone)
        {
            if (running != null) StopCoroutine(running);
            running = StartCoroutine(Run(data, shots, isMoment, seenSuffix, onDone));
        }

        IEnumerator Run(CutsceneData data, ShotData[] shots, bool isMoment, string seenSuffix, Action onDone)
        {
            cam = Camera.main;
            if (cam == null) cam = FindObjectOfType<Camera>();
            if (cam == null)
            {
                Debug.LogWarning("[CINEMA] no camera in scene, cutscene " + data.id + " skipped");
                if (onDone != null) onDone();
                yield break;
            }

            camT = cam.transform;
            savedPos = camT.position;
            savedRot = camT.rotation;
            savedFov = cam.fieldOfView;
            PauseCameraBehaviours();

            lastData = data;
            lastShots = shots;
            lastIsMoment = isMoment;
            lastSuffix = seenSuffix;
            lastDone = onDone;

            IsPlaying = true;
            skipRequested = false;
            lastTapAt = -1f;
            skippable = data.skippable;
            lineFinished = false;
            Card = null;
            if (CinematicStateChanged != null) CinematicStateChanged(true);
            musicStarted = !isMoment;
            if (musicStarted && MusicChanged != null) MusicChanged(data.music);
            Letterbox = data.letterbox;
            skipVisibleAt = Time.unscaledTime + Mathf.Max(0f, data.skipDelay);

            for (int i = 0; i < shots.Length; i++)
            {
                if (skipRequested) break;
                ShotData shot = shots[i];
                if (shot == null) continue;
                CurrentShot = shot;
                Card = string.IsNullOrEmpty(shot.card) ? null : shot.card;
                if (SubtitleChanged != null) SubtitleChanged(shot.line, shot.lineEn);
                PlayVoice(shot);
                if (LightChanged != null) LightChanged(shot.light == null ? string.Empty : shot.light);
                yield return StartCoroutine(RunShot(shot, isMoment));

                // the tail: the last frame stays up until the voice over it finishes, so a line is
                // never cut to fit the cutscene. The cap is only there in case the voice never
                // reports back.
                if (shot.holdTail && !isMoment && data.tailMaxSeconds > 0f)
                {
                    float deadline = Time.unscaledTime + data.tailMaxSeconds;
                    while (!skipRequested && !lineFinished && Time.unscaledTime < deadline)
                        yield return null;
                    Debug.Log("[CINEMA] tail " + (lineFinished ? "ended on the voice" : "hit its cap"));
                }
            }

            CurrentShot = null;
            Card = null;
            Time.timeScale = 1f;
            if (SubtitleChanged != null) SubtitleChanged(string.Empty, string.Empty);
            if (LightChanged != null) LightChanged(string.Empty);
            camT.position = savedPos;
            camT.rotation = savedRot;
            cam.fieldOfView = savedFov;
            ResumeCameraBehaviours();
            Letterbox = false;

            IsPlaying = false;
            running = null;

            if (!isMoment && !string.IsNullOrEmpty(data.seenKey))
            {
                PlayerPrefs.SetInt(data.seenKey + seenSuffix, 1);
                PlayerPrefs.Save();
            }

            if (musicStarted && MusicChanged != null) MusicChanged(string.Empty);
            if (CinematicStateChanged != null) CinematicStateChanged(false);
            if (Finished != null) Finished(data.id);
            if (onDone != null) onDone();
        }

        IEnumerator RunShot(ShotData shot, bool isMoment)
        {
            ResolveFrame(shot, isMoment);
            if (ShotStarted != null) ShotStarted(shot);

            float dur = Mathf.Max(0.1f, shot.duration);
            bool slow = shot.slowMoSeconds > 0f;
            if (slow)
            {
                float scale = shot.slowMoScale <= 0f ? 0.4f : shot.slowMoScale;
                Time.timeScale = Mathf.Clamp(scale, 0.05f, 1f);
            }

            if (shot.fovFrom <= 0f) shot.fovFrom = cam.fieldOfView;
            if (shot.fovTo <= 0f) shot.fovTo = shot.fovFrom;
            cam.fieldOfView = shot.fovFrom;

            float t = 0f;
            float elapsed = 0f;
            float slowEnd = slow ? Time.unscaledTime + shot.slowMoSeconds : 0f;

            while (t < 1f)
            {
                if (skipRequested) break;

                float dt = Time.unscaledDeltaTime;
                t += dt / dur;
                elapsed += dt;
                float e = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
                Vector3 pos = fromPos;
                Quaternion rot = LookRotation(fromPos);

                if (shot.firstPerson)
                {
                    // Karim's own eyes: no anchor, the camera sits in the player's head
                    pos = EyePosition(elapsed);
                    rot = LookRotation(pos);
                }
                else
                {
                    switch (shot.move)
                    {
                        case "dolly":
                            pos = Vector3.Lerp(fromPos, toPos, e);
                            rot = LookRotation(pos);
                            break;

                        case "crane":
                            pos = Vector3.Lerp(fromPos, toPos, e);
                            rot = LookRotation(pos);
                            break;

                        case "push":
                            pos = fromPos;
                            cam.fieldOfView = Mathf.Lerp(shot.fovFrom, shot.fovTo, e);
                            rot = LookRotation(pos);
                            break;

                        case "orbit":
                        {
                            Vector3 pivot = PivotPoint();
                            Vector3 arm = fromPos - pivot;
                            pos = pivot + Quaternion.Euler(0f, orbitSweep * e, 0f) * arm;
                            rot = Quaternion.LookRotation((pivot - pos).normalized, Vector3.up);
                            break;
                        }

                        case "track":
                        {
                            if (lookTarget != null)
                            {
                                Vector3 follow = fromPos + (lookTarget.position - toPos);
                                pos = Vector3.Lerp(fromPos, follow, Mathf.Clamp01(t * 4f));
                            }
                            rot = LookRotation(pos);
                            break;
                        }

                        case "whip":
                        {
                            pos = fromPos;
                            float k = Mathf.Clamp01(t / 0.4f);
                            Quaternion a = LookRotation(pos);
                            Quaternion b = Quaternion.AngleAxis(60f, Vector3.up) * a;
                            rot = Quaternion.Slerp(a, b, Mathf.SmoothStep(0f, 1f, k));
                            break;
                        }

                        default: // hand held, and any unknown move, holds the frame and drifts
                            pos = fromPos;
                            rot = LookRotation(pos);
                            break;
                    }
                }

                // every shot is hand held in this grammar: drift, breathing, and the impact shake
                pos += HandheldOffset(shot, elapsed);
                Vector3 kick = ShakeOffset(shot, elapsed);
                pos += kick;
                if (kick.sqrMagnitude > 0f)
                    rot = rot * Quaternion.Euler(-kick.y * 40f, kick.x * 40f, kick.z * 90f);

                camT.position = pos;
                camT.rotation = rot;

                if (slow && Time.unscaledTime >= slowEnd) Time.timeScale = 1f;
                yield return null;
            }

            if (slow) Time.timeScale = 1f;
            cam.fieldOfView = shot.fovTo > 0f ? shot.fovTo : shot.fovFrom;
        }

        /// hand held drift scaled by the shot's "handheld" value, with a slow breathing beat
        Vector3 HandheldOffset(ShotData shot, float time)
        {
            float amount = Mathf.Clamp01(shot.handheld);
            if (amount <= 0.0001f) return Vector3.zero;
            float k = 0.015f + amount * 2.4f;
            float breath = Mathf.Sin(time * 2.1f) * 0.3f;
            return new Vector3(
                (Mathf.PerlinNoise(time * 1.7f, 0.3f) - 0.5f) * k,
                ((Mathf.PerlinNoise(0.7f, time * 1.9f) - 0.5f) + breath) * k,
                (Mathf.PerlinNoise(time * 1.3f, 0.9f) - 0.5f) * k * 0.4f);
        }

        /// impacts written in the shot list: each entry kicks at its second and decays
        Vector3 ShakeOffset(ShotData shot, float time)
        {
            if (shot.shake == null || shot.shake.Length == 0) return Vector3.zero;
            Vector3 acc = Vector3.zero;
            for (int i = 0; i < shot.shake.Length; i++)
            {
                ShakeData s = shot.shake[i];
                if (s == null || time < s.at || s.amp <= 0f) continue;
                float decay = Mathf.Exp(-(time - s.at) * 7f);
                float amp = s.amp * decay;
                acc += new Vector3(
                    (Mathf.PerlinNoise(time * 42f, i * 3.1f) - 0.5f) * 2f,
                    (Mathf.PerlinNoise(i * 5.7f, time * 47f) - 0.5f) * 2f,
                    (Mathf.PerlinNoise(time * 31f, i * 7.3f) - 0.5f)) * amp;
            }
            return acc;
        }

        Vector3 EyePosition(float time)
        {
            if (player == null) return fromPos;
            // a small walk bob so the insert reads as a body, not a floating camera
            float bob = Mathf.Sin(time * 6.2f) * 0.012f;
            return player.position + Vector3.up * 1.62f + Vector3.up * bob;
        }

        void ResolveFrame(ShotData shot, bool isMoment)
        {
            fromAnchor = FindAnchor(shot.anchor);
            toAnchor = FindAnchor(shot.anchorTo);
            lookTarget = null;
            player = FindPlayer();
            hasLook = false;
            originT = FindOrigin();
            Vector3 o = originT != null ? originT.position : Vector3.zero;
            float h = shot.height <= 0f ? 1.6f : shot.height;

            // a lookAt point frames the shot on its own, with or without anchors
            if (HasPos(shot.lookAt))
            {
                lookPoint = o + Vec(shot.lookAt);
                hasLook = true;
            }

            if (shot.firstPerson)
            {
                // first person inserts bypass the third person anchors completely
                fromPos = EyePosition(0f);
                forwardDir = hasLook ? (lookPoint - fromPos).normalized
                                     : (player != null ? player.forward : camT.forward);
                if (toAnchor != null) lookTarget = toAnchor;
                toPos = fromPos;
                orbitSweep = 0f;
                return;
            }

            if (fromAnchor != null)
            {
                fromPos = fromAnchor.position + Vector3.up * h;
                forwardDir = fromAnchor.forward;
            }
            else if (HasPos(shot.posFrom))
            {
                // the shot carries its own camera position, in the cutscene's local frame
                fromPos = o + Vec(shot.posFrom);
                forwardDir = hasLook ? (lookPoint - fromPos).normalized : camT.forward;
            }
            else if (isMoment)
            {
                Vector3 off = new Vector3(0f, 1.6f, -2.5f);
                if (shot.offset != null && shot.offset.Length == 3) off = new Vector3(shot.offset[0], shot.offset[1], shot.offset[2]);
                Vector3 origin = player != null ? player.position : camT.position;
                fromPos = origin + off;
                if (player != null) forwardDir = (player.position + Vector3.up * 1.4f - fromPos).normalized;
            }
            else
            {
                fromPos = camT.position;
                if (!string.IsNullOrEmpty(shot.anchor))
                    Debug.LogWarning("[CINEMA] anchor not found: " + shot.anchor + " (shot " + shot.id + "), using the current camera position");
            }

            if (toAnchor != null) toPos = toAnchor.position + Vector3.up * h;
            else if (HasPos(shot.posTo)) toPos = o + Vec(shot.posTo);
            else if (shot.move == "crane") toPos = fromPos + Vector3.up * 4f;
            else toPos = fromPos + forwardDir * 3f;

            if (toAnchor != null) lookTarget = toAnchor;
            else if (isMoment && player != null) lookTarget = player;

            orbitSweep = shot.move == "orbit" ? 45f : 0f;
        }

        static bool HasPos(float[] v)
        {
            return v != null && v.Length == 3;
        }

        static Vector3 Vec(float[] v)
        {
            return new Vector3(v[0], v[1], v[2]);
        }

        /// the empty the map puts down to place a cutscene's local frame; without one the cutscene
        /// uses the world origin, which is what a map that has no anchors yet gets.
        static Transform FindOrigin()
        {
            GameObject go = GameObject.Find("~CinemaOrigin");
            return go != null ? go.transform : null;
        }

        Vector3 PivotPoint()
        {
            if (hasLook) return lookPoint;
            if (toAnchor != null) return toAnchor.position + Vector3.up * 1.2f;
            if (fromAnchor != null) return fromPos + forwardDir * 4f;
            if (lookTarget != null) return lookTarget.position + Vector3.up * 1.2f;
            return fromPos + forwardDir * 4f;
        }

        Quaternion LookRotation(Vector3 pos)
        {
            Vector3 dir;
            if (hasLook) dir = lookPoint - pos;
            else if (lookTarget != null) dir = lookTarget.position + Vector3.up * 1.2f - pos;
            else dir = forwardDir;

            if (dir.sqrMagnitude < 0.0001f) return camT.rotation;
            return Quaternion.LookRotation(dir.normalized, Vector3.up);
        }

        static Transform FindAnchor(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            GameObject go = GameObject.Find(name);
            return go != null ? go.transform : null;
        }

        static Transform FindPlayer()
        {
            try
            {
                GameObject go = GameObject.FindWithTag("Player");
                if (go != null) return go.transform;
            }
            catch (Exception)
            {
                // the project has no "Player" tag; fall back to the anchor frame only
            }
            return null;
        }

        void PauseCameraBehaviours()
        {
            pausedBehaviours.Clear();
            MonoBehaviour[] all = cam.GetComponents<MonoBehaviour>();
            for (int i = 0; i < all.Length; i++)
            {
                MonoBehaviour mb = all[i];
                if (mb == null || !mb.enabled || mb == this) continue;
                mb.enabled = false;
                pausedBehaviours.Add(mb);
            }
        }

        void ResumeCameraBehaviours()
        {
            for (int i = 0; i < pausedBehaviours.Count; i++)
            {
                if (pausedBehaviours[i] != null) pausedBehaviours[i].enabled = true;
            }
            pausedBehaviours.Clear();
        }
    }
}
