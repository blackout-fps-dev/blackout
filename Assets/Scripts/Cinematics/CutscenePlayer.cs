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


        Camera cam;
        Transform camT;
        Vector3 savedPos;
        Quaternion savedRot;
        float savedFov;
        readonly List<MonoBehaviour> pausedBehaviours = new List<MonoBehaviour>();

        Coroutine running;
        bool skipRequested;
        bool musicStarted;
        float skipVisibleAt;
        float lastTapAt = -1f;

        Transform fromAnchor;
        Transform toAnchor;
        Transform lookTarget;
        Transform player;
        Vector3 fromPos;
        Vector3 toPos;
        Vector3 forwardDir = Vector3.forward;
        float orbitSweep = 45f;

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        void Update()
        {
            if (!IsPlaying) return;

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                Skip();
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

            if (tap)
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
            return data;
        }

        public static bool Play(string id, Action onDone = null)
        {
            CutsceneData data = Load(id);
            if (data == null || data.shots == null || data.shots.Length == 0) return false;
            if (Instance == null) CutsceneBootstrap.EnsureRig();
            if (Instance == null) return false;
            Instance.StartCutscene(data, null, onDone);
            return true;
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
                Instance.StartCutscene(data, m, onDone);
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
            Instance.skipRequested = true;
        }

        void StartCutscene(CutsceneData data, ShotData single, Action onDone)
        {
            if (running != null) StopCoroutine(running);
            running = StartCoroutine(Run(data, single, onDone));
        }

        IEnumerator Run(CutsceneData data, ShotData single, Action onDone)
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

            IsPlaying = true;
            skipRequested = false;
            lastTapAt = -1f;
            if (CinematicStateChanged != null) CinematicStateChanged(true);
            musicStarted = single == null;
            if (musicStarted && MusicChanged != null) MusicChanged(data.music);
            Letterbox = data.letterbox;
            skipVisibleAt = Time.unscaledTime + Mathf.Max(0f, data.skipDelay);

            ShotData[] shots = single != null ? new ShotData[] { single } : data.shots;
            bool isMoment = single != null;

            for (int i = 0; i < shots.Length; i++)
            {
                if (skipRequested) break;
                ShotData shot = shots[i];
                if (shot == null) continue;
                if (SubtitleChanged != null) SubtitleChanged(shot.line, shot.lineEn);
                yield return StartCoroutine(RunShot(shot, isMoment));
            }

            Time.timeScale = 1f;
            if (SubtitleChanged != null) SubtitleChanged(string.Empty, string.Empty);
            camT.position = savedPos;
            camT.rotation = savedRot;
            cam.fieldOfView = savedFov;
            ResumeCameraBehaviours();
            Letterbox = false;

            IsPlaying = false;
            running = null;

            if (single == null && !string.IsNullOrEmpty(data.seenKey))
            {
                PlayerPrefs.SetInt(data.seenKey, 1);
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
            float slowEnd = slow ? Time.unscaledTime + shot.slowMoSeconds : 0f;

            while (t < 1f)
            {
                if (skipRequested) break;

                t += Time.unscaledDeltaTime / dur;
                float e = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
                Vector3 pos = fromPos;
                Quaternion rot = LookRotation(fromPos);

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

                    default: // handheld, and any unknown move, stays put with a light shake
                    {
                        pos = fromPos + new Vector3(
                            (Mathf.PerlinNoise(Time.unscaledTime * 1.7f, 0.3f) - 0.5f) * 0.06f,
                            (Mathf.PerlinNoise(0.7f, Time.unscaledTime * 1.9f) - 0.5f) * 0.06f,
                            (Mathf.PerlinNoise(Time.unscaledTime * 1.3f, 0.9f) - 0.5f) * 0.06f);
                        rot = LookRotation(pos);
                        break;
                    }
                }

                camT.position = pos;
                camT.rotation = rot;

                if (slow && Time.unscaledTime >= slowEnd) Time.timeScale = 1f;
                yield return null;
            }

            if (slow) Time.timeScale = 1f;
            cam.fieldOfView = shot.fovTo > 0f ? shot.fovTo : shot.fovFrom;
        }

        void ResolveFrame(ShotData shot, bool isMoment)
        {
            fromAnchor = FindAnchor(shot.anchor);
            toAnchor = FindAnchor(shot.anchorTo);
            lookTarget = null;
            player = FindPlayer();
            float h = shot.height <= 0f ? 1.6f : shot.height;

            if (fromAnchor != null)
            {
                fromPos = fromAnchor.position + Vector3.up * h;
                forwardDir = fromAnchor.forward;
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
            else if (shot.move == "crane") toPos = fromPos + Vector3.up * 4f;
            else toPos = fromPos + forwardDir * 3f;

            if (toAnchor != null) lookTarget = toAnchor;
            else if (isMoment && player != null) lookTarget = player;

            orbitSweep = shot.move == "orbit" ? 45f : 0f;
        }

        Vector3 PivotPoint()
        {
            if (toAnchor != null) return toAnchor.position + Vector3.up * 1.2f;
            if (fromAnchor != null) return fromPos + forwardDir * 4f;
            if (lookTarget != null) return lookTarget.position + Vector3.up * 1.2f;
            return fromPos + forwardDir * 4f;
        }

        Quaternion LookRotation(Vector3 pos)
        {
            Vector3 dir;
            if (lookTarget != null) dir = lookTarget.position + Vector3.up * 1.2f - pos;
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
