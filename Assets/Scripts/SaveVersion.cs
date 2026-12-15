using UnityEngine;

// The save file carries the story's own state: which chapter is open, which stage, which beat, and the
// checkpoint. When the story changes, that state points at things that no longer exist - a mission
// screen reading a chapter that was deleted - so the save carries a version, and a save written by an
// older version starts fresh.
//
// What is cleared is story state only. The settings, the look and the controls are not story state and
// are left exactly where the player put them.
public static class SaveVersion
{
    public const string Key = "bl_save_v";
    // 1 = the Alexandria story (six chapters, three stages each). 2 = the military campaign.
    // 3 = the outbreak: a former soldier, his family, one companion, and the radio.
    // 4 = one line: the chapter-one fork is gone, so a save that remembers a branch starts fresh.
    public const int Current = 4;

    static readonly string[] StoryKeys = {
        Campaign.PrefChapter,                                 // "bl_campaign_ch": the open chapter
        "bl_story_path",                                      // the retired branch flag: deleted, never written again
        FpsGame.PrefStoryStage, FpsGame.PrefStoryBeat, FpsGame.PrefStorySec,   // the director's checkpoint
        "bl_intro_seen",                                      // the intro's content changes with the story
        "bl_weapon",                                          // the campaign's starting weapon
    };

    // Before the scene loads, so nothing has read the old state yet.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Boot() { Migrate(); }

    public static void Migrate()
    {
        int v = PlayerPrefs.GetInt(Key, 0);
        if (v >= Current) return;
        for (int i = 0; i < StoryKeys.Length; i++) PlayerPrefs.DeleteKey(StoryKeys[i]);
        PlayerPrefs.SetInt(Key, Current);
        PlayerPrefs.Save();
        Debug.Log("SAVE: story save was v" + v + ", moved to v" + Current + "; the old story state is cleared, settings kept");
    }
}
