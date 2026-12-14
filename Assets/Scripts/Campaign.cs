using UnityEngine;

// CAMPAIGN: the story, as three sub-stages per chapter.
//
// The mission structure used to be one objective per map: pick a map, clear it, done. The story is not
// shaped like that. Each of the six chapters is three sub-stages, and each sub-stage is its own
// objective with its own checkpoint, so dying sends the player back to the start of the sub-stage he
// is on rather than to the top of the chapter.
//
// This file is the structure and nothing else: which chapter plays on which map, what the three
// sub-stages ask for, where the checkpoint sits and which gun the story puts in his hands. Mission.Cur
// reads the active sub-stage, so everything that already draws or ticks an objective (the HUD line,
// MissionTick, the mission weapon) works on a sub-stage without being rewritten.
//
// The chapter names and the sub-stage lines come from the story document. The objective SHAPES
// (assault / hold / defend / extract) and their numbers are the closest fit the game has today and are
// one edit each: the document says what happens, not how many men it takes.
public static class Campaign
{
    // One sub-stage. A field left at zero means "let the map decide": the hold point zero is the
    // middle of the map's walkable box, exitX zero is its far end, so no coordinate is invented here
    // for a map that was built in code.
    public struct Stage
    {
        public string id;         // م١ / م٢ / م٣
        public string objective;  // the line the story document gives, Arabic, shown on the HUD
        public Scenario kind;
        public int kills;         // assault: men to put down in this sub-stage
        public int waves;         // defend: waves to survive
        public float holdSeconds, radius;
        public Vector3 point;     // hold: where, zero = the middle of the map
        public float exitX;       // extract: the far line, zero = the far end of the map
        public int weapon;        // the gun the story puts in his hands for this sub-stage
        public string moment;     // the in-play cutscene moment this sub-stage opens with, "" for none
    }

    public struct Chapter
    {
        public string id;         // chapter_01: the cutscene in Resources/Cinematics
        public string title;      // القاهرة — الشارع
        public int map;           // index into Maps.All, or NoMap while the map is still being built
        public Stage[] stages;    // exactly three
    }

    // weapon indices are FpsGame's pack: 0 rifle, 1 pistol, 2 SMG, 3 shotgun, 4 knife, 5 sniper, 6 grease gun
    static Stage S(string id, string objective, Scenario kind, int weapon, int kills = 0, int waves = 0,
                   float holdSeconds = 0f, float radius = 0f, float exitX = 0f, string moment = "")
    {
        return new Stage { id = id, objective = objective, kind = kind, kills = kills, waves = waves,
                           holdSeconds = holdSeconds, radius = radius, exitX = exitX,
                           weapon = weapon, moment = moment };
    }

    // The six chapters, in the order the story tells them. His decision, Dec 13: the map list and this
    // list are the same six in the same order, the names are the places, and the old names
    // (حارة العطارين, مرسى الأنفوشي and the rest) are gone.
    //
    // Chapter five plays on Raml Station, which is built: Assets/Resources/Story/alex_raml.json through
    // StoryMapBuilder, and StoryMaps.AlexRaml is its index in Maps.All. A chapter with no map is NoMap:
    // the menu shows it marked not ready and does not open, and the story stops before it with a line in
    // the log instead of dropping him on the wrong map.
    public const int NoMap = Maps.NoMap;

    public static readonly Chapter[] All =
    {
        new Chapter { id = "chapter_01", title = "القاهرة — الشارع", map = 1, stages = new[] {
            S("م١", "توصل لبيت شوقي من غير ما الحراس يشوفوك", Scenario.Extract, 1),
            S("م٢", "تحمي شوقي وهو بيدوّر في الكراسة", Scenario.Defend, 2, waves: 2, moment: "CS1_M1"),
            S("م٣", "تخرج من الحارة والغراب قافلها", Scenario.Assault, 0, kills: 12),
        }},
        new Chapter { id = "chapter_02", title = "القاهرة — السوق", map = 7, stages = new[] {
            S("م١", "توصل لعم صلاح على المرسى", Scenario.Extract, 1),
            S("م٢", "تفتح مصنع التلج القديم", Scenario.Assault, 3, kills: 12, moment: "CS2_M1"),
            S("م٣", "تعرف إن الشحنة رايحة لفرج أبو سليم", Scenario.Extract, 0),
        }},
        new Chapter { id = "chapter_03", title = "إسكندرية — الكورنيش", map = 12, stages = new[] {
            S("م١", "تطلع العمارة وتلاقي غادة", Scenario.Extract, 1),
            S("م٢", "تاخد الدفاتر وتحميها من بدر", Scenario.Defend, 2, waves: 2, moment: "CS3_M1"),
            S("م٣", "تهرب من العمارة مع سلمى", Scenario.Extract, 1),
        }},
        new Chapter { id = "chapter_04", title = "إسكندرية — الحي", map = 13, stages = new[] {
            S("م١", "تشق طريقك والغراب قافل الشارع من الناحيتين", Scenario.Assault, 0, kills: 14),
            S("م٢", "تفضل ورا يوسف لحد السراديب", Scenario.Extract, 0, moment: "CS4_M1"),
            S("م٣", "تحمي لابتوب الأرشيف", Scenario.Defend, 2, waves: 2),
        }},
        new Chapter { id = "chapter_05", title = "إسكندرية — محطة الرمل", map = StoryMaps.AlexRaml, stages = new[] {
            S("م١", "تنزل السراديب من غير نور", Scenario.Extract, 1),
            S("م٢", "تسمع راديو آدم وتلاقي الحاوية", Scenario.Assault, 2, kills: 12, moment: "CS5_M1"),
            S("م٣", "تواجه الغراب على المفتاح", Scenario.Hold, 6, holdSeconds: 45f, radius: 8f),
        }},
        new Chapter { id = "chapter_06", title = "الميناء — الإخلاء", map = 0, stages = new[] {
            S("م١", "تدخل الميناء", Scenario.Extract, 0),
            S("م٢", "توصل للحاوية ١٤", Scenario.Assault, 3, kills: 14, moment: "CS6_M1"),
            S("م٣", "القرار الأخير", Scenario.Hold, 0, holdSeconds: 60f, radius: 8f),
        }},
    };

    // where the campaign has got to. Stored, because a chapter transition reloads the scene onto the
    // next chapter's map and the boot that follows has to know where the story was.
    public const string PrefChapter = "bl_campaign_ch";
    public static int Resume = -1;

    public static bool Running { get; private set; }
    public static int Index { get; private set; }        // which chapter
    public static int StageIndex { get; private set; }   // which sub-stage, 0..2
    // where the player restarts from. Set when a sub-stage begins and never moved backwards, so a
    // death costs the sub-stage he is in, not the chapter.
    public static Vector3 Checkpoint { get; private set; }
    public static float CheckpointYaw { get; private set; }

    static Mission.Def cached; static int cachedCh = -1, cachedSt = -1;

    public static Chapter Active { get { return All[Mathf.Clamp(Index, 0, All.Length - 1)]; } }
    public static Stage StageAt(int i) { var ch = Active; return ch.stages[Mathf.Clamp(i, 0, ch.stages.Length - 1)]; }
    public static Stage Current { get { return StageAt(StageIndex); } }

    // the chapter whose map this is, or -1 when the map has no chapter
    public static int ChapterForMap(int map)
    {
        for (int i = 0; i < All.Length; i++) if (All[i].map == map) return i;
        return -1;
    }

    public static int MapOf(int chapter) { return All[Mathf.Clamp(chapter, 0, All.Length - 1)].map; }

    // the chapter the story stopped on, or -1 on a fresh install. A chapter whose map is not in this
    // build counts as no chapter: the story cannot open on a map that does not exist.
    public static int StoredChapter()
    {
        int ch = PlayerPrefs.GetInt(PrefChapter, -1);
        if (ch < 0 || ch >= All.Length) return -1;
        if (All[ch].map == NoMap) return -1;
        return ch;
    }

    // the first chapter that has a map in this build
    public static int FirstPlayable
    {
        get
        {
            for (int i = 0; i < All.Length; i++) if (All[i].map != NoMap) return i;
            return 0;
        }
    }

    public static bool HasMap(int chapter)
    {
        if (chapter < 0 || chapter >= All.Length) return false;
        return All[chapter].map != NoMap;
    }

    // Start the campaign on the map the match is being played on. The stored chapter wins when its map
    // is this one, which is how a chapter transition lands on the right chapter after its reload.
    public static bool Begin(int map)
    {
        // The story is data. With no chapters defined the match still runs, it just has no story
        // structure over it - which is the state the tree is in between the old story going and the
        // new campaign's stages being written in. Without this guard an empty chapter list was read
        // as All[-1] and took the whole start down.
        if (All.Length == 0)
        {
            Running = false;
            Debug.LogWarning("CAMPAIGN: no chapters are defined, the match runs without the story");
            return false;
        }
        int ch = StoredChapter();
        if (ch < 0 || All[ch].map != map) ch = ChapterForMap(map);
        if (ch < 0) ch = 0;
        Index = ch; StageIndex = 0; Running = true; Resume = -1;
        cachedCh = cachedSt = -1;
        Checkpoint = Level.PlayerStart; CheckpointYaw = Level.PlayerYaw;
        Debug.Log("CAMPAIGN: chapter " + (Index + 1) + "/" + All.Length + " " + Active.title
                  + " on map " + Level.Name + ", " + Active.stages.Length + " sub-stages");
        return true;
    }

    public static void Stop() { Running = false; Index = 0; StageIndex = 0; cachedCh = cachedSt = -1; }

    // The chapter is over. Returns the next chapter, or -1 when the story has no more. The next one is
    // stored and the caller reloads onto its map; the boot after that reload reads Resume.
    public static int Finish()
    {
        int next = Index + 1;
        // the next chapter's map is still being built: stop the story here and say so, rather than
        // dropping him onto a map that is not the one the chapter is written for
        if (next < All.Length && All[next].map == NoMap)
        {
            string note = "CAMPAIGN: chapter " + (next + 1) + " " + All[next].title
                        + " has no map in this build, so the story stops at the end of chapter " + (Index + 1);
            Debug.Log(note);
            try { BlackoutDiag.FileNote(note); } catch (System.Exception) { }
            Stop();
            return -1;
        }
        if (next >= All.Length)
        {
            PlayerPrefs.SetInt(PrefChapter, 0); PlayerPrefs.Save(); Stop();
            Debug.Log("CAMPAIGN: the story is finished, progress back to chapter 1");
            return -1;
        }
        PlayerPrefs.SetInt(PrefChapter, next); PlayerPrefs.Save();
        Resume = next;
        Debug.Log("CAMPAIGN: chapter " + (Index + 1) + " done, next is " + (next + 1) + " " + All[next].title
                  + " on " + Maps.Name(All[next].map));
        return next;
    }

    // The active sub-stage as the flat shape the rest of the game already reads: Mission.Cur, the HUD
    // line, MissionTick and the mission weapon all take this and need no idea that stages exist.
    public static Mission.Def Cur
    {
        get
        {
            if (!Running) return Mission.Cur;
            if (cachedCh == Index && cachedSt == StageIndex) return cached;
            var s = Current;
            cached = new Mission.Def
            {
                name = s.id + " " + s.objective,
                brief = s.objective,
                kind = s.kind,
                kills = s.kills,
                waves = s.waves,
                holdSeconds = s.holdSeconds,
                radius = s.radius > 0f ? s.radius : 8f,
                point = s.point == Vector3.zero ? MapCentre() : s.point,
                exitX = s.exitX != 0f ? s.exitX : MapFarEnd(),
                weapon = s.weapon,
            };
            cachedCh = Index; cachedSt = StageIndex;
            return cached;
        }
    }

    // The map's own numbers, so a sub-stage never carries a coordinate for a map built in code. Both
    // come from the map's waypoints, which are the points it has already proven have floor under them,
    // so a hold point can never land inside a wall and an exit line can never sit in the sea.
    static Vector3 MapCentre()
    {
        var b = Level.Walkable;
        var c = new Vector3(b.center.x, 0.1f, b.center.z);
        var wp = Level.Waypoints;
        if (wp == null || wp.Count == 0) return c;
        var best = wp[0]; float bd = (new Vector2(best.x - c.x, best.z - c.z)).sqrMagnitude;
        for (int i = 1; i < wp.Count; i++)
        {
            float d = (new Vector2(wp[i].x - c.x, wp[i].z - c.z)).sqrMagnitude;
            if (d < bd) { bd = d; best = wp[i]; }
        }
        return new Vector3(best.x, 0.1f, best.z);
    }

    // the far side of the map from where he starts, so an extract sub-stage is a walk across it
    static float MapFarEnd()
    {
        var b = Level.Walkable;
        var wp = Level.Waypoints;
        float startX = Level.PlayerStart.x;
        if (wp == null || wp.Count == 0) return startX < b.center.x ? b.max.x - 6f : b.min.x + 6f;
        float far = wp[0].x;
        bool wantMax = startX < b.center.x;
        for (int i = 1; i < wp.Count; i++)
        {
            if (wantMax ? wp[i].x > far : wp[i].x < far) far = wp[i].x;
        }
        return far;
    }

    // Move to the next sub-stage. False means the chapter is finished and the caller closes it.
    // The checkpoint moves with the stage: from here a death restarts the new sub-stage, not the one
    // already behind him. A hold or defend sub-stage restarts on its own point, because the fight is
    // there and walking back from the map's start would undo the stage.
    public static bool Advance()
    {
        if (!Running) return false;
        if (StageIndex >= Active.stages.Length - 1)
        {
            Debug.Log("CAMPAIGN: chapter " + Active.title + " complete");
            return false;
        }
        StageIndex++;
        cachedCh = cachedSt = -1;
        var s = Current;
        if (s.kind == Scenario.Hold || s.kind == Scenario.Defend)
        {
            Checkpoint = Cur.point; CheckpointYaw = Level.PlayerYaw;
        }
        else { Checkpoint = Level.PlayerStart; CheckpointYaw = Level.PlayerYaw; }
        Debug.Log("CAMPAIGN: sub-stage " + (StageIndex + 1) + "/" + Active.stages.Length + " " + s.id
                  + " (" + s.kind + ", weapon " + s.weapon + ") checkpoint "
                  + Checkpoint.x.ToString("F1") + ", " + Checkpoint.z.ToString("F1"));
        return true;
    }

    // what the HUD shows above the objective: the chapter and which sub-stage of three
    public static string Title()
    {
        var ch = Active;
        return ch.title + "   " + (StageIndex + 1) + " / " + ch.stages.Length;
    }

    // The camera anchors the chapter files name. Only the souq ever had them, so every other chapter
    // logged "anchor not found" and its camera filmed from wherever the player happened to stand.
    // These are placeholders the map itself gives: a ring inside its walkable box at eye height, with
    // two of them raised to look down. A hand-placed set replaces them anchor by anchor, and an anchor
    // that already exists is left alone, so the souq's five keep their own positions.
    public static void EnsureAnchors()
    {
        int ch = ChapterForMap(Level.Index);
        if (ch >= 0) Ring("CS" + (ch + 1) + "_A", 8);
        if (Level.Index == Level.Market)
        {
            Ring("HM_A", 4);   // the hay mode cutscene
            Ring("EP_A", 2);   // the epilogue
        }
    }

    static void Ring(string prefix, int count)
    {
        var b = Level.Walkable;
        float r = Mathf.Min(b.size.x, b.size.z) * 0.30f;
        float y = Level.PlayerStart.y;
        int made = 0;
        for (int i = 1; i <= count; i++)
        {
            string name = prefix + i;
            if (GameObject.Find(name) != null) continue;
            float a = (i - 1) / (float)count * Mathf.PI * 2f;
            // the two raised ones give a cut an angle over the ground the rest stand on
            float h = (i == 5 || i == count) ? 7f : 1.7f;
            var p = new Vector3(b.center.x + Mathf.Cos(a) * r, y + h, b.center.z + Mathf.Sin(a) * r);
            // onto the nearest point the map has already proven walkable, so the camera is never inside
            // a wall: the ring decides which way to look, the waypoint decides where to stand
            var wp = Level.Waypoints;
            if (wp != null && wp.Count > 0)
            {
                var best = wp[0]; float bd = (new Vector2(best.x - p.x, best.z - p.z)).sqrMagnitude;
                for (int k = 1; k < wp.Count; k++)
                {
                    float d = (new Vector2(wp[k].x - p.x, wp[k].z - p.z)).sqrMagnitude;
                    if (d < bd) { bd = d; best = wp[k]; }
                }
                p = new Vector3(best.x, best.y + h, best.z);
            }
            var go = new GameObject(name);
            go.transform.SetParent(MapKit.Root, false);
            go.transform.position = p;
            go.transform.LookAt(new Vector3(b.center.x, p.y, b.center.z));
            made++;
        }
        if (made > 0) Debug.Log("CAMPAIGN: " + made + " camera anchors " + prefix + "1.." + prefix + count + " on " + Level.Name);
    }
}
