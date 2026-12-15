using System;
using System.Collections.Generic;
using UnityEngine;

// BLACKOUT stage story director.
//
// Replaces the timed-beat idea in the reference document (TimedStoryDirector.cs) with a version that
// fits this project: one scene, a procedurally generated city, IMGUI/TMP subtitles, an existing
// mission system with saved progress, and a pause menu that sets Time.timeScale to 0.
//
// It depends on UnityEngine only, plus IStoryHost which is declared here and implemented by the game.
// Nothing in this file touches a type from the project, so it compiles on its own; the wiring is the
// host implementation. Beats are fired from one ordered cursor, not from a coroutine per beat, so two
// beats can never race, a cancelled stage cannot keep firing, and a checkpoint can restore the cursor.
namespace Blackout.Story
{
    // The stage data is content and is swapped without touching the machinery: this is the shape a
    // JSON asset deserialises into (Resources/Story/stages.json, read with JsonUtility).
    [Serializable]
    public class StoryStageSet
    {
        public StoryStage[] stages = new StoryStage[0];
    }

    [Serializable]
    public class StoryBeat
    {
        public int beatNumber;                 // authoring id, for the writer and the data sheet
        public float atSeconds;                // relative to stage start
        public string speakerId = "";          // "KARIM", "ADAM", "POLICE", ...
        public string lineAr = "";
        public string lineEn = "";
        // the second path's words for the same beat. Empty on a beat that reads the same either way,
        // which is most of them: the stage, the camera and the timing do not fork, only the words do.
        public string lineArB = "";
        public string lineEnB = "";
        public string voiceKey = "";           // clip key, resolved by the host (no AudioClip here)
        public float holdSeconds;              // 0 = use a default derived from the line length
        // A beat that asks the player something. The stage stops on it until the host answers: the
        // director carries the question and the three labels, and the host decides what an answer
        // means. That is how the ending is a decision he makes, not a flag built out of how he played.
        public string choiceId = "";
        public string[] choiceEn = new string[0];
        public string[] choiceAr = new string[0];
        public string actorId = "";            // who performs the animation
        public string animTrigger = "";        // "" = no animation
        public string activateId = "";         // object / effect / explosion to switch on
    }

    [Serializable]
    public class StoryStage
    {
        public int stageId;
        public string titleAr = "";
        public string titleEn = "";
        public string objectiveAr = "";
        public string objectiveEn = "";
        public float durationSeconds = 10f;    // expected length; the stage ends when the clock passes it
        public StoryBeat[] beats = new StoryBeat[0];
    }

    // Implemented once, by the game. Every side effect goes through here.
    public interface IStoryHost
    {
        void OnStageStart(StoryStage stage);
        void OnStageEnd(StoryStage stage);
        void SetObjective(string ar, string en);
        void ShowLine(string speakerId, string ar, string en, float holdSeconds);
        void HideLine();
        void PlayVoice(string voiceKey);
        void TriggerAnimation(string actorId, string trigger);
        void Activate(string activateId, bool on);
        void SetPlayerControl(bool enabled);
    }

    public class StoryDirector : MonoBehaviour
    {
        [Header("Stages")]
        public StoryStage[] stages = new StoryStage[0];
        public bool autoStartFirstStage = false;
        // set by the host from the saved path: when true a beat that carries lineEnB/lineArB says those
        // instead, so one frame stage can serve both paths without a second stage or a second camera
        public bool alternateLines = false;
        [Header("Timing")]
        [Tooltip("Used when a beat leaves holdSeconds at 0. Scaled by words per second.")]
        public float wordsPerSecond = 2.6f;
        public float minHoldSeconds = 1.1f;

        IStoryHost host;
        StoryStage current;
        int cursor;
        float clock;
        bool running;
        bool paused;
        float holdLeft;

        // a question on screen, and the labels it carries
        bool awaitingChoice;
        string choiceId = "";
        string[] choiceEn = new string[0], choiceAr = new string[0];
        // set by the host: the index of the label the player picked, 0-based. The director does not
        // know or care what the answer means.
        public System.Action<int> onChoice;

        readonly Queue<StoryBeat> lineQueue = new Queue<StoryBeat>();

        public bool IsRunning { get { return running; } }
        public bool AwaitingChoice { get { return awaitingChoice; } }
        public string ChoiceId { get { return choiceId; } }
        public string[] ChoiceEn { get { return choiceEn; } }
        public string[] ChoiceAr { get { return choiceAr; } }
        public int CurrentStageId { get { return current != null ? current.stageId : 0; } }
        public float StageClock { get { return clock; } }

        void Awake()
        {
            host = GetComponent<IStoryHost>();
            if (host == null)
            {
                Debug.LogError("StoryDirector: no IStoryHost on this GameObject. The director is inert.");
                enabled = false;
                return;
            }
            ValidateStages();
        }

        void Start()
        {
            if (autoStartFirstStage && stages != null && stages.Length > 0) StartStage(stages[0].stageId);
        }

        // A duplicate or missing stage id is a data error, and a silent one is worse than a loud one.
        void ValidateStages()
        {
            if (stages == null) return;
            var seen = new HashSet<int>();
            for (int i = 0; i < stages.Length; i++)
            {
                if (stages[i] == null) { Debug.LogError("StoryDirector: null stage at index " + i); continue; }
                if (!seen.Add(stages[i].stageId))
                    Debug.LogError("StoryDirector: duplicate stageId " + stages[i].stageId);
                SortBeats(stages[i]);
            }
        }

        static void SortBeats(StoryStage s)
        {
            if (s == null || s.beats == null) return;
            Array.Sort(s.beats, delegate (StoryBeat a, StoryBeat b)
            {
                if (a == null) return 1;
                if (b == null) return -1;
                return a.atSeconds.CompareTo(b.atSeconds);
            });
        }

        public bool StartStage(int id)
        {
            if (host == null) return false;
            if (stages == null || stages.Length == 0) { Debug.LogError("StoryDirector: no stages."); return false; }
            if (running && current != null && current.stageId == id) return false;

            StoryStage s = null;
            for (int i = 0; i < stages.Length; i++) if (stages[i] != null && stages[i].stageId == id) { s = stages[i]; break; }
            if (s == null) { Debug.LogError("StoryDirector: no stage with id " + id); return false; }

            // A new stage cancels the old one without ending it: no stray beats, no double subtitles.
            if (running) StopInternal();
            lineQueue.Clear();
            holdLeft = 0f;
            awaitingChoice = false;
            current = s;
            cursor = 0;
            clock = 0f;
            running = true;
            paused = false;
            host.SetObjective(s.objectiveAr, s.objectiveEn);
            host.OnStageStart(s);
            return true;
        }

        // Called by the mission system when the stage's objective is met, so the stage does not wait
        // out its authored duration when the player is faster than the script.
        public void CompleteStage(int id)
        {
            if (!running || current == null || current.stageId != id) return;
            EndStage();
        }

        public void Pause() { paused = true; }
        public void Resume() { paused = false; }

        // Fire nothing else, close the stage. Used by a skip prompt and by mission abort.
        public void SkipStage()
        {
            if (!running || current == null) return;
            cursor = current.beats != null ? current.beats.Length : 0;
            awaitingChoice = false;
            lineQueue.Clear();
            holdLeft = 0f;
            host.HideLine();
            EndStage();
        }

        void Update()
        {
            // a question stops the stage: no clock, no queued line, no next beat until it is answered
            if (!running || paused || awaitingChoice || current == null) return;

            clock += Time.unscaledDeltaTime;   // the pause menu sets timeScale 0; the director keeps its own clock

            if (current.beats != null)
            {
                while (cursor < current.beats.Length)
                {
                    StoryBeat next = current.beats[cursor];
                    if (next == null) { cursor++; continue; }   // a hole in the array must not stall the stage
                    if (next.atSeconds > clock) break;
                    Fire(next);
                    cursor++;
                    // a beat that asks something stops the cursor: nothing after the question fires
                    if (awaitingChoice) break;
                }
            }

            if (holdLeft > 0f)
            {
                holdLeft -= Time.unscaledDeltaTime;
                if (holdLeft > 0f) return;
                holdLeft = 0f;
                host.HideLine();
            }
            if (lineQueue.Count > 0) ShowNext();

            bool beatsDone = current.beats == null || cursor >= current.beats.Length;
            if (beatsDone && lineQueue.Count == 0 && holdLeft <= 0f && clock >= current.durationSeconds)
                EndStage();
        }

        void Fire(StoryBeat b)
        {
            if (b == null) return;
            if (!string.IsNullOrEmpty(b.animTrigger) && !string.IsNullOrEmpty(b.actorId))
                host.TriggerAnimation(b.actorId, b.animTrigger);
            if (!string.IsNullOrEmpty(b.activateId))
                host.Activate(b.activateId, true);
            if (!string.IsNullOrEmpty(b.voiceKey))
                host.PlayVoice(b.voiceKey);
            if (!string.IsNullOrEmpty(b.choiceId)) AskChoice(b);

            string ar, en;
            Lines(b, out ar, out en);
            bool hasLine = !string.IsNullOrEmpty(ar) || !string.IsNullOrEmpty(en);
            if (!hasLine) return;
            lineQueue.Enqueue(b);          // queued, never overwritten: two beats close together both get read
            if (holdLeft <= 0f && lineQueue.Count == 1) ShowNext();
        }

        // The stage freezes here and the host draws the labels. AnswerChoice is the only way out, so a
        // scene that asks cannot be walked past by waiting.
        void AskChoice(StoryBeat b)
        {
            awaitingChoice = true;
            choiceId = b.choiceId;
            choiceEn = b.choiceEn != null ? b.choiceEn : new string[0];
            choiceAr = b.choiceAr != null ? b.choiceAr : new string[0];
            Debug.Log("STORY: waiting on a choice: " + choiceId + ", " + choiceEn.Length + " answers");
        }

        public void AnswerChoice(int index)
        {
            if (!awaitingChoice) return;
            awaitingChoice = false;
            string id = choiceId;
            choiceId = ""; choiceEn = new string[0]; choiceAr = new string[0];
            var cb = onChoice;
            Debug.Log("STORY: choice " + id + " answered with " + index);
            if (cb != null) cb(index);
        }

        void ShowNext()
        {
            if (lineQueue.Count == 0) return;
            StoryBeat b = lineQueue.Dequeue();
            string ar, en;
            Lines(b, out ar, out en);
            float hold = b.holdSeconds > 0f ? b.holdSeconds : EstimateHold(ar, en);
            host.ShowLine(b.speakerId, ar, en, hold);
            holdLeft = hold;
        }

        // The beat's line, in the words of the path being played. A beat with no second-path line is
        // the same on both, and a beat with an empty speaker and no line is a silence either way.
        void Lines(StoryBeat b, out string ar, out string en)
        {
            ar = b.lineAr;
            en = b.lineEn;
            if (!alternateLines) return;
            if (!string.IsNullOrEmpty(b.lineArB)) ar = b.lineArB;
            if (!string.IsNullOrEmpty(b.lineEnB)) en = b.lineEnB;
        }

        float EstimateHold(string ar, string en)
        {
            // The voice is recorded from the English line, so the hold follows the English line. The
            // Arabic is the caption underneath and its word count says nothing about how long the man
            // takes to say it. Anything timed off the Arabic line is provisional.
            string s = !string.IsNullOrEmpty(en) ? en : ar;
            if (string.IsNullOrEmpty(s)) return minHoldSeconds;
            int words = 1;
            for (int i = 0; i < s.Length; i++) if (s[i] == ' ') words++;
            float h = words / Mathf.Max(0.5f, wordsPerSecond);
            return h < minHoldSeconds ? minHoldSeconds : h;
        }

        void EndStage()
        {
            StoryStage finished = current;
            running = false;
            current = null;
            cursor = 0;
            clock = 0f;
            host.HideLine();
            host.OnStageEnd(finished);
        }

        void StopInternal()
        {
            running = false;
            current = null;
            cursor = 0;
            clock = 0f;
            awaitingChoice = false;
            choiceId = ""; choiceEn = new string[0]; choiceAr = new string[0];
            host.HideLine();
        }

        // Checkpoint support: the mission system stores three numbers, and the stage resumes where it was.
        public void SaveState(out int stageId, out int beatIndex, out float stageSeconds)
        {
            stageId = CurrentStageId;
            beatIndex = cursor;
            stageSeconds = clock;
        }

        // Cancel closes the stage without running its ending: mission abort, a death that reloads, or a
        // new stage taking over. Nothing fires after it.
        public void Cancel()
        {
            if (!running) return;
            StopInternal();
        }

        // Swappable content: hand the director a different stage set and it validates it again. A
        // missing or broken set is said out loud, because an empty director must never look like a
        // stage that simply has no beats.
        public void SetStages(StoryStage[] data)
        {
            if (running) Cancel();
            stages = data != null ? data : new StoryStage[0];
            ValidateStages();
        }

        public bool LoadStagesFrom(string resourcePath)
        {
            var ta = Resources.Load<TextAsset>(resourcePath);
            if (ta == null)
            {
                Debug.LogError("StoryDirector: no stage data at Resources/" + resourcePath + ", the director stays empty");
                return false;
            }
            StoryStageSet set = null;
            try { set = JsonUtility.FromJson<StoryStageSet>(ta.text); }
            catch (Exception e)
            {
                Debug.LogError("StoryDirector: stage data at Resources/" + resourcePath + " does not parse: " + e.Message);
                return false;
            }
            if (set == null || set.stages == null || set.stages.Length == 0)
            {
                Debug.LogError("StoryDirector: stage data at Resources/" + resourcePath + " holds no stages");
                return false;
            }
            SetStages(set.stages);
            Debug.Log("StoryDirector: " + set.stages.Length + " stages loaded from Resources/" + resourcePath);
            return true;
        }

        public bool RestoreState(int stageId, int beatIndex, float stageSeconds)
        {
            if (!StartStage(stageId)) return false;
            paused = true;
            cursor = Mathf.Clamp(beatIndex, 0, current.beats != null ? current.beats.Length : 0);
            clock = Mathf.Max(0f, stageSeconds);
            lineQueue.Clear();
            holdLeft = 0f;
            host.HideLine();
            return true;
        }
    }
}
