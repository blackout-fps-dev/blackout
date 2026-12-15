using System.Collections.Generic;
using UnityEngine;
using Blackout.Story;
using Blackout.Cinematics;

// ============================================================ STORY
// The stage director is machinery: one ordered cursor fires the beats and every side effect comes back
// through IStoryHost. This file is that host, and it is the only place the director can touch the game.
// It points the director at what this project already has: the mission line on the HUD, the subtitle
// bar and its Arabic shaping, the save file, and the cutscene player that owns the camera.
public partial class FpsGame : IStoryHost
{
    StoryDirector story;

    // what the director last asked the screen to say
    string storyObjAr = "", storyObjEn = "";
    string storySpk = "", storyLineAr = "", storyLineEn = "";
    bool storyControlLock;

    // the story save: three numbers written while a stage runs and read on the boot that follows a
    // scene reload. SaveVersion clears them together when the story changes.
    public const string PrefStoryStage = "bl_story_stage";
    public const string PrefStoryBeat = "bl_story_beat";
    public const string PrefStorySec = "bl_story_sec";
    float storySaveT;

    readonly HashSet<string> storyWarned = new HashSet<string>();

    bool StoryControlLock { get { return storyControlLock; } }

    // ------------------------------------------------------------------ boot and tick
    void StoryBoot()
    {
        if (story != null) return;
        story = gameObject.AddComponent<StoryDirector>();
        // the stages are content, not code: they are loaded from a resource so the story can change
        // without this file changing, and an empty set is said out loud by the loader
        story.LoadStagesFrom("Story/stages");
        story.autoStartFirstStage = false;
        // the last scene asks one question, and the answer is the ending
        story.onChoice = StoryChoiceAnswered;
        // a restored stage wins over the campaign position: the sync below starts a stage when the
        // campaign MOVES, and at boot it has not moved yet
        if (StoryRestore())
        {
            storySyncedCh = Campaign.Running ? Campaign.Index : -1;
            storySyncedSt = Campaign.Running ? Campaign.StageIndex : -1;
        }
    }

    void StoryTick()
    {
        if (story == null) return;
        StorySyncCampaign();
        if (!story.IsRunning) return;
        // the pause menu stops the world with timeScale 0 and the director runs on unscaled time, so
        // without this it would keep talking through a pause
        if (state == St.Paused) story.Pause();
        else if (state == St.Playing) story.Resume();
        storySaveT -= Time.unscaledDeltaTime;
        if (storySaveT <= 0f) { storySaveT = 5f; SaveStory(); }
    }

    bool StoryRestore()
    {
        if (story == null || !PlayerPrefs.HasKey(PrefStoryStage)) return false;
        int st = PlayerPrefs.GetInt(PrefStoryStage, 0);
        if (st <= 0) return false;
        int beat = PlayerPrefs.GetInt(PrefStoryBeat, 0);
        float sec = PlayerPrefs.GetFloat(PrefStorySec, 0f);
        if (story.RestoreState(st, beat, sec))
        {
            Debug.Log("STORY: restored stage " + st + ", beat " + beat + " at " + sec.ToString("0.0") + "s");
            return true;
        }
        Debug.LogWarning("STORY: stage " + st + " was saved but no stage with that id is loaded");
        return false;
    }

    // ------------------------------------------------------------------ the campaign's story
    // One place decides which story stage is playing: the campaign's own position. The director is
    // told when that position changes and at no other time, so a reload cannot restart a stage that
    // is already running, and a checkpoint restore is not overwritten by the boot that follows it.
    int storySyncedCh = -1, storySyncedSt = -1;

    // A stage id is the chapter's OWN number times ten, plus the sub-stage: chapter_01 sub-stage 2 is
    // 12. The number is read from the chapter's id, not from its position in the list, so reordering
    // the campaign (moving the train to mission four, opening on the desert road) never re-keys the
    // stage data - the chapters move and their stages move with them.
    public static int StoryStageIdFor(string chapterId, int stage)
    {
        int n = 1;
        if (!string.IsNullOrEmpty(chapterId))
        {
            int val = 0, mul = 1;
            bool any = false;
            for (int i = chapterId.Length - 1; i >= 0 && chapterId[i] >= '0' && chapterId[i] <= '9'; i--)
            {
                val += (chapterId[i] - '0') * mul;
                mul *= 10;
                any = true;
            }
            if (any && val > 0) n = val;
        }
        return n * 10 + stage;
    }

    void StorySyncCampaign()
    {
        // the frame stages carry a second set of lines for path B, so the director has to know which
        // path is being played before it reads a beat out loud
        if (story != null) story.alternateLines = Campaign.PathB;
        if (!Campaign.Running)
        {
            if (storySyncedCh >= 0)
            {
                storySyncedCh = storySyncedSt = -1;
                if (story.IsRunning) story.Cancel();
            }
            return;
        }
        int ch = Campaign.Index, st = Campaign.StageIndex;
        if (ch == storySyncedCh && st == storySyncedSt) return;
        storySyncedCh = ch;
        storySyncedSt = st;
        int id = StoryStageIdFor(Campaign.Active.id, st + 1);
        if (!story.StartStage(id))
            Debug.LogWarning("STORY: chapter " + (ch + 1) + " sub-stage " + (st + 1)
                             + " wants stage " + id + " and the stage data has no such id");
    }

    void SaveStory()
    {
        if (story == null || !story.IsRunning) return;
        int stageId, beat;
        float sec;
        story.SaveState(out stageId, out beat, out sec);
        PlayerPrefs.SetInt(PrefStoryStage, stageId);
        PlayerPrefs.SetInt(PrefStoryBeat, beat);
        PlayerPrefs.SetFloat(PrefStorySec, sec);
        PlayerPrefs.Save();
    }

    void ClearStorySave()
    {
        PlayerPrefs.DeleteKey(PrefStoryStage);
        PlayerPrefs.DeleteKey(PrefStoryBeat);
        PlayerPrefs.DeleteKey(PrefStorySec);
        PlayerPrefs.Save();
    }

    // ------------------------------------------------------------------ driven by the mission system
    // A stage is named by value. An id that names no loaded stage is a data error and the director
    // refuses it out loud; nothing here guesses at "the next one".
    public bool StoryStart(int stageId)
    {
        if (story == null) return false;
        bool ok = story.StartStage(stageId);
        if (!ok) Debug.LogError("STORY: no stage " + stageId + " to start");
        return ok;
    }

    public void StorySkip()
    {
        if (story != null && story.IsRunning) story.SkipStage();
    }

    public void StoryCancel()
    {
        if (story != null && story.IsRunning) story.Cancel();
    }

    // the mission system's objective closed: the stage that is running closes with it
    void StoryObjectiveDone()
    {
        if (story != null && story.IsRunning) story.CompleteStage(story.CurrentStageId);
    }

    // the HUD objective line: the stage's own line while a stage runs, the mission's otherwise
    string HudObjectiveLine()
    {
        if (story != null && story.IsRunning)
        {
            bool ar = Loc.Arabic;
            string s = ar ? storyObjAr : storyObjEn;
            if (string.IsNullOrEmpty(s)) s = ar ? storyObjEn : storyObjAr;
            if (!string.IsNullOrEmpty(s)) return Loc.ShapeCached(s);
        }
        return Mission.Line(ObjectiveKills, objT, objWaves, lives);
    }

    // ------------------------------------------------------------------ IStoryHost
    void IStoryHost.OnStageStart(StoryStage stage)
    {
        int beats = stage != null && stage.beats != null ? stage.beats.Length : 0;
        Debug.Log("STORY: stage " + (stage != null ? stage.stageId : 0) + " starts, " + beats + " beats, "
            + (stage != null ? stage.durationSeconds.ToString("0.0") : "0") + "s");
        storyControlLock = false;
        storySaveT = 5f;
        SaveStory();

        // THE FRAME: a truck cab stopped at night, one radio, ANCHOR on it. Stage 101 is the frame,
        // so it plays here, before the stage says its own first beat, and the director is paused for
        // the length of it so no line is said twice. The seen key is written before playback starts,
        // so a stage re-entered or a boot after a crash cannot fire it a second time.
        if (stage != null && stage.stageId == 101)
        {
            Blackout.Cinematics.CutsceneData frame = Blackout.Cinematics.CutscenePlayer.Load("frame_anchor");
            bool unseen = frame != null &&
                (string.IsNullOrEmpty(frame.seenKey) || PlayerPrefs.GetInt(frame.seenKey, 0) == 0);
            if (unseen)
            {
                if (story != null) story.Pause();
                if (!string.IsNullOrEmpty(frame.seenKey))
                {
                    PlayerPrefs.SetInt(frame.seenKey, 1);
                    PlayerPrefs.Save();
                }
                Blackout.Cinematics.CutscenePlayer.Play("frame_anchor", delegate
                {
                    if (story != null) story.Resume();
                });
            }
        }
    }

    void IStoryHost.OnStageEnd(StoryStage stage)
    {
        Debug.Log("STORY: stage " + (stage != null ? stage.stageId : 0) + " ends");
        storyControlLock = false;
        storyObjAr = storyObjEn = "";
        storySpk = storyLineAr = storyLineEn = "";
        ClearStorySave();
    }

    void IStoryHost.SetObjective(string ar, string en)
    {
        storyObjAr = ar != null ? ar : "";
        storyObjEn = en != null ? en : "";
    }

    void IStoryHost.ShowLine(string speakerId, string ar, string en, float holdSeconds)
    {
        storySpk = speakerId != null ? speakerId : "";
        storyLineAr = ar != null ? ar : "";
        storyLineEn = en != null ? en : "";
    }

    void IStoryHost.HideLine()
    {
        storySpk = storyLineAr = storyLineEn = "";
    }

    void IStoryHost.PlayVoice(string voiceKey)
    {
        if (string.IsNullOrEmpty(voiceKey)) return;
        var clip = Resources.Load<AudioClip>("Story/Voice/" + voiceKey);
        if (clip == null) { StoryWarnOnce("voice clip Resources/Story/Voice/" + voiceKey); return; }
        PlayFx(clip, 1f);
    }

    void IStoryHost.TriggerAnimation(string actorId, string trigger)
    {
        if (string.IsNullOrEmpty(actorId) || string.IsNullOrEmpty(trigger)) return;
        var go = StoryFind(actorId);
        if (go == null) { StoryWarnOnce("actor " + actorId); return; }
        var an = go.GetComponentInChildren<Animator>();
        if (an == null) { StoryWarnOnce("animator on " + actorId); return; }
        an.SetTrigger(trigger);
    }

    void IStoryHost.Activate(string activateId, bool on)
    {
        if (string.IsNullOrEmpty(activateId)) return;
        var go = StoryFind(activateId);
        if (go == null) { StoryWarnOnce("object " + activateId); return; }
        go.SetActive(on);
    }

    void IStoryHost.SetPlayerControl(bool enabled)
    {
        storyControlLock = !enabled;
        if (!enabled)
        {
            // let go of everything the thumb was holding, or the player walks into the scene with the
            // stick still pushed when the controls come back
            moveVec = Vector2.zero;
            lookDelta = Vector2.zero;
            fireHeld = false;
            moveFinger = lookFinger = -1;
        }
    }

    // The last scene asks, and the answer IS the ending: nothing about how he played reaches this.
    // One question, three endings, and the first answer stands.
    void StoryChoiceAnswered(int index)
    {
        if (!EpilogueChoice.Choose(index + 1))
        {
            Debug.LogWarning("STORY: the answer " + index + " was refused, no ending was started");
            return;
        }
        if (!EpilogueChoice.PlayChosen())
            Debug.LogWarning("STORY: chosen " + EpilogueChoice.Key + ", but no ending scene could start");
    }

    // ------------------------------------------------------------------ the screen
    void DrawStorySub()
    {
        if (story == null || !story.IsRunning) return;
        float W = Screen.width, H = Screen.height;

        // a stage reads as a scene, not as the hud talking to itself: the same bars the cutscenes draw
        if (storyControlLock || storyLineAr.Length + storyLineEn.Length > 0)
        {
            float bar = H * 0.11f;
            var full = ScreenRect();
            Fill(new Rect(full.x, full.y, full.width, bar), Color.black);
            Fill(new Rect(full.x, full.yMax - bar, full.width, bar), Color.black);
        }

        if (ParaBtn(new Rect(W - W * 0.24f, H * 0.90f, W * 0.20f, H * 0.06f), Loc.T("intro.skip"), false, false))
            story.SkipStage();

        if (FpsSettings.subtitles == 0) return;
        if (storyLineAr.Length + storyLineEn.Length == 0) return;

        // The campaign is spoken in English and captioned in Egyptian Arabic underneath it: the voice
        // is the English line, so English leads and the Arabic sits under it on the same bar. The
        // setting still overrides both ways: 1 = English only, 2 = Arabic only.
        bool arOnly = FpsSettings.subtitleLang == 2;
        bool enOnly = FpsSettings.subtitleLang == 1;
        string en = storyLineEn;
        string ar = storyLineAr;
        if (string.IsNullOrEmpty(en) && !arOnly) { en = ar; ar = ""; }   // a line that exists in one language only
        if (enOnly) ar = "";
        if (string.IsNullOrEmpty(en) && string.IsNullOrEmpty(ar)) return;

        var band = new Rect(W * 0.06f, H * 0.74f, W * 0.88f, H * 0.19f);
        Fill(band, new Color(0f, 0f, 0f, 0.42f));
        var inner = new Rect(band.x + W * 0.02f, band.y + H * 0.012f, band.width - W * 0.04f, band.height - H * 0.024f);
        float y = inner.y;
        if (!string.IsNullOrEmpty(storySpk))
        {
            Txt(new Rect(inner.x, y, inner.width, H * 0.026f), storySpk, sSmall, FS(0.020f),
                new Color(1f, 1f, 1f, 0.55f), TextAnchor.UpperLeft);
            y += H * 0.028f;
        }
        if (!string.IsNullOrEmpty(en))
        {
            Txt(new Rect(inner.x, y, inner.width, H * 0.05f), en, sSmall, FS(0.030f),
                new Color(1f, 1f, 1f, 0.95f), TextAnchor.UpperLeft);
            y += H * 0.048f;
        }
        // the data carries plain Arabic letters: without the game's own shaper they come out
        // disconnected and in the wrong order
        if (!string.IsNullOrEmpty(ar))
            Txt(new Rect(inner.x, y, inner.width, H * 0.05f), Loc.ShapeCached(ar), sSmall, FS(0.027f),
                new Color(1f, 1f, 1f, 0.78f), TextAnchor.UpperRight);
    }

    // The question at the end of the campaign. The stage is frozen on it, so the only way forward is an
    // answer: the English label is the one that matches the voice, the Arabic caption sits under it.
    void DrawStoryChoice()
    {
        if (story == null || !story.AwaitingChoice) return;
        string[] en = story.ChoiceEn, ar = story.ChoiceAr;
        int n = en != null && en.Length > 0 ? en.Length : (ar != null ? ar.Length : 0);
        if (n <= 0) return;
        float W = Screen.width, H = Screen.height;
        float bh = H * 0.062f, step = H * 0.105f;
        float top = H * 0.50f - (n * step) * 0.5f;
        for (int i = 0; i < n; i++)
        {
            string le = en != null && i < en.Length ? en[i] : "";
            string la = ar != null && i < ar.Length ? ar[i] : "";
            var r = new Rect(W * 0.10f, top + i * step, W * 0.80f, bh);
            if (ParaBtn(r, le, false, false)) story.AnswerChoice(i);
            if (!string.IsNullOrEmpty(la))
                Txt(new Rect(r.x, r.yMax + H * 0.002f, r.width, H * 0.030f), Loc.ShapeCached(la), sSmall,
                    FS(0.024f), new Color(1f, 1f, 1f, 0.75f), TextAnchor.UpperCenter);
        }
    }

    // ------------------------------------------------------------------ bits
    static GameObject StoryFind(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        var all = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None);
        for (int i = 0; i < all.Length; i++)
            if (string.Equals(all[i].name, id, System.StringComparison.OrdinalIgnoreCase)) return all[i].gameObject;
        return null;
    }

    // one line per missing thing, not one per beat: a stage with no assets must not fill the log
    void StoryWarnOnce(string what)
    {
        if (storyWarned.Count > 64) return;
        if (!storyWarned.Add(what)) return;
        Debug.LogWarning("STORY: no " + what + " - that beat did nothing");
    }
}
