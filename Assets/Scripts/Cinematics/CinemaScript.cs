using System;
using UnityEngine;

namespace Blackout.Cinematics
{
    /// <summary>
    /// Reads the campaign script (Resources/Story/stages.json) so a cutscene never carries a second
    /// copy of a line. A shot names the stage and the beat; the line, the speaker and the voice key
    /// come from that file, which belongs to the story structure and stays the single source of truth.
    ///
    /// The three shapes below are a small deliberate mirror of that file. This package has to compile
    /// and play on a branch where the story director does not exist yet, and it has to keep working
    /// next to it after the merge, so it reads the same JSON with its own types and depends on nothing
    /// outside UnityEngine.
    /// </summary>
    public static class CinemaScript
    {
        [Serializable]
        public class Beat
        {
            public int beatNumber;
            public string speakerId = "";
            public string lineAr = "";
            public string lineEn = "";
            public string voiceKey = "";
        }

        [Serializable]
        public class Stage
        {
            // the campaign keys a stage one of two ways: a number (11, 12, ...) or a name ("م١").
            // Both are read; a cutscene may point at either with stage or stageKey.
            public int stageId;
            public string stageKey = "";
            public string titleEn = "";
            public Beat[] beats = new Beat[0];
        }

        [Serializable]
        public class StageSet
        {
            public Stage[] stages = new Stage[0];
        }

        static StageSet cached;
        static bool tried;
        static int lastStage;
        static int lastBeat;

        /// the highest beat number a cutscene has taken from the script so far
        public static int LastStage { get { return lastStage; } }
        public static int LastBeat { get { return lastBeat; } }

        static StageSet Load()
        {
            if (tried) return cached;
            tried = true;
            TextAsset asset = Resources.Load<TextAsset>("Story/stages");
            if (asset == null)
            {
                Debug.LogWarning("[CINEMA] no Resources/Story/stages.json: cutscene lines will be empty");
                return null;
            }
            cached = JsonUtility.FromJson<StageSet>(asset.text);
            if (cached == null || cached.stages == null)
                Debug.LogWarning("[CINEMA] could not parse Story/stages.json");
            return cached;
        }

        /// the line a shot should say, taken from the campaign script. Both languages come from
        /// the same beat: English is what the tape says, Arabic is what the subtitle shows.
        public static bool TryLine(int stageId, int beatNumber, out string speaker, out string lineAr,
                                   out string lineEn, out string voiceKey)
        {
            return TryLine(stageId, null, beatNumber, out speaker, out lineAr, out lineEn, out voiceKey);
        }

        /// the same, for a campaign that keys its stages by name
        public static bool TryLine(string stageKey, int beatNumber, out string speaker, out string lineAr,
                                   out string lineEn, out string voiceKey)
        {
            return TryLine(0, stageKey, beatNumber, out speaker, out lineAr, out lineEn, out voiceKey);
        }

        static bool TryLine(int stageId, string stageKey, int beatNumber, out string speaker, out string lineAr,
                            out string lineEn, out string voiceKey)
        {
            speaker = "";
            lineAr = "";
            lineEn = "";
            voiceKey = "";
            bool byNumber = stageId > 0;
            bool byName = !string.IsNullOrEmpty(stageKey);
            if ((!byNumber && !byName) || beatNumber <= 0) return false;

            StageSet set = Load();
            if (set == null || set.stages == null) return false;

            for (int i = 0; i < set.stages.Length; i++)
            {
                Stage stage = set.stages[i];
                if (stage == null || stage.beats == null) continue;
                bool match = byNumber ? stage.stageId == stageId
                                      : (!string.IsNullOrEmpty(stage.stageKey) && stage.stageKey == stageKey);
                if (!match) continue;
                for (int b = 0; b < stage.beats.Length; b++)
                {
                    Beat beat = stage.beats[b];
                    if (beat == null || beat.beatNumber != beatNumber) continue;
                    speaker = beat.speakerId;
                    lineAr = beat.lineAr;
                    lineEn = beat.lineEn;
                    voiceKey = beat.voiceKey;
                    lastStage = stage.stageId;
                    lastBeat = beatNumber;
                    return !string.IsNullOrEmpty(lineEn);
                }
            }

            Debug.LogWarning("[CINEMA] story beat not found: stage " + (byNumber ? stageId.ToString() : stageKey) + " beat " + beatNumber);
            return false;
        }

        /// fills every shot that names a beat and carries no line of its own
        public static void Resolve(CutsceneData data)
        {
            if (data == null) return;
            Fill(data.shots);
            Fill(data.moments);
            if (data.ending != null) Fill(data.ending.shots);
            if (data.endings != null)
            {
                for (int i = 0; i < data.endings.Length; i++)
                    if (data.endings[i] != null) Fill(data.endings[i].shots);
            }
        }

        static void Fill(ShotData[] shots)
        {
            if (shots == null) return;
            for (int i = 0; i < shots.Length; i++)
            {
                ShotData shot = shots[i];
                if (shot == null || shot.beat <= 0) continue;
                bool hasStage = shot.stage > 0 || !string.IsNullOrEmpty(shot.stageKey);
                if (!hasStage) continue;
                if (!string.IsNullOrEmpty(shot.lineEn) && !string.IsNullOrEmpty(shot.line)) continue;

                string speaker, ar, line, voice;
                bool found = shot.stage > 0
                    ? TryLine(shot.stage, shot.beat, out speaker, out ar, out line, out voice)
                    : TryLine(shot.stageKey, shot.beat, out speaker, out ar, out line, out voice);
                if (!found) continue;

                if (string.IsNullOrEmpty(shot.line)) shot.line = ar;
                if (string.IsNullOrEmpty(shot.lineEn)) shot.lineEn = line;
                if (string.IsNullOrEmpty(shot.speaker)) shot.speaker = speaker;
                if (string.IsNullOrEmpty(shot.voKey)) shot.voKey = voice;
            }
        }
    }
}
