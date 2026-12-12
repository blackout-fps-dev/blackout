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
        public string id;         // "1".."3", the sub-stage within its chapter
        public string objective;  // the line the story document gives, Arabic, shown on the HUD
        public Scenario kind;
        public int kills;         // assault: men to put down in this sub-stage
        public int waves;         // defend: waves to survive
        public float holdSeconds, radius;
        public Vector3 point;     // hold: where, zero = the middle of the map
        public string anchor;     // a story map's own anchor by name; wins over point when set
        public float exitX;       // extract: the far line, zero = the far end of the map
        public int weapon;        // the gun the story puts in his hands for this sub-stage
        public string moment;     // the in-play cutscene moment this sub-stage opens with, "" for none
    }

    public struct Chapter
    {
        public string id;         // chapter_01: the cutscene in Resources/Cinematics
        public string title;      // The Run
        public int map;           // index into Maps.All the chapter is played on
        public Stage[] stages;    // exactly three
        public string next;       // the chapter that follows, by id; "" ends the story
    }

    // weapon indices are FpsGame's pack: 0 rifle, 1 pistol, 2 SMG, 3 shotgun, 4 knife, 5 sniper, 6 grease gun
    static Stage S(string id, string objective, Scenario kind, int weapon, int kills = 0, int waves = 0,
                   float holdSeconds = 0f, float radius = 0f, float exitX = 0f, string moment = "",
                   string anchor = "")
    {
        return new Stage { id = id, objective = objective, kind = kind, kills = kills, waves = waves,
                           holdSeconds = holdSeconds, radius = radius, exitX = exitX,
                           weapon = weapon, moment = moment, anchor = anchor };
    }

    // The six chapters, in the order the story tells them.
    //
    // map is which map the chapter is played on TODAY. None of the six chapters has a map of its own
    // yet, so each plays on the closest thing that exists: the street, the depot (container rows and a
    // gate), the district, the building, the garage, and the metro - the only map under the ground,
    // standing in for the ship's lower decks. When the real maps are built, the number changes and
    // nothing else in this file does.
    // BLACKOUT: six chapters, in the order the player lives them.
    //
    // A former soldier, a family held aboard the last ship, exactly one companion, and a relief team
    // on the radio he can call in at a price. Chapter one is a cold open: the game starts with him
    // already running, and the deal is delivered by the radio mid-run rather than by a scene. He does
    // not see his family until the story is over.
    //
    // The stage id is derived, not stored: chapter_0c, sub-stage n is stageId c*10 + n, so chapter
    // one is 11/12/13 and chapter six is 61/62/63. That is the number the story data in
    // Resources/Story/stages.json is keyed on, and FpsGame.Story starts the matching stage when the
    // campaign moves into a sub-stage.
    //
    // map is a PLACEHOLDER until the story maps land. The campaign plays on the closest map that
    // exists today, so the structure can be walked end to end before its own maps arrive; the story
    // map branch changes this number and nothing else in this file.
    public static readonly Chapter[] All = new Chapter[]
    {
        // 1. The cold open, on the real Ostervik underground (map 14). The station entrance, the ticket
        // hall, the platform, the signal room. No prologue and no title card: he is already running.
        // The radio does not work underground, so the deal is only said out loud when he reaches the
        // signal room at the end of the chapter, which is the one place ANCHOR gets through.
        //
        // These three sub-stages sit on the map's own anchors rather than on invented coordinates:
        // A2_TICKET_HALL, A3_PLATFORM, A5_SIGNAL_ROOM. The map runs along Z and an extract stage tests
        // the player's X against a line, so "reach" is a short hold on the anchor here.
        new Chapter { id = "chapter_01", title = "The Run", map = 14, stages = new[] {
            S("1", "Get down to the ticket hall",   Scenario.Hold,   0, holdSeconds: 6f, radius: 6f, anchor: "A2_TICKET_HALL"),
            S("2", "Hold the platform",            Scenario.Defend, 0, waves: 2, anchor: "A3_PLATFORM"),
            S("3", "Reach the signal room",         Scenario.Hold,   0, holdSeconds: 10f, radius: 6f, anchor: "A5_SIGNAL_ROOM"),
        }},
        // 2. The road out. The checkpoint nobody came back through, the gate, the relay.
        new Chapter { id = "chapter_02", title = "The Road to Fajr Base", map = 10, stages = new[] {
            S("1", "Open the checkpoint gate",                     Scenario.Extract, 0),
            S("2", "Hold the gate",                         Scenario.Hold,    3, holdSeconds: 40f, radius: 9f),
            S("3", "Get to the relay",                             Scenario.Extract, 0),
        }},
        // 3. The valley the army wrote off, on its own map (15): the road, the culvert under it, and the
        // wadi cut up to the ridge. She is sealed in the culvert, which is the one closed space on the
        // map, and the only way out with her is the path up to the ridge.
        //
        // The culvert is the map's own anchor, A2_CULVERT. The climb out is a plain extract: the map's
        // far waypoint is the ridge lip (A5_OVERWATCH at x 180) and the player starts at x -150, so the
        // far end of the walkable box is the ridge without a coordinate written here.
        new Chapter { id = "chapter_03", title = "Wadi al-Ramad", map = 15, stages = new[] {
            S("1", "Find the culvert",                        Scenario.Hold,    0, holdSeconds: 8f, radius: 6f, anchor: "A2_CULVERT"),
            S("2", "Hold the culvert mouth",                  Scenario.Hold,    0, holdSeconds: 45f, radius: 8f, anchor: "A2_CULVERT"),
            S("3", "Get him to the ridge",                    Scenario.Extract, 0),
        }},
        // 4. The town that went quiet on purpose. Why she did not turn, in a dead doctor's writing.
        new Chapter { id = "chapter_04", title = "Sarmad", map = 11, stages = new[] {
            S("1", "Get into the clinic",                          Scenario.Extract, 0),
            S("2", "Hold the clinic",                        Scenario.Defend,  3, waves: 2),
            S("3", "Get out before the town wakes",                Scenario.Extract, 0),
        }},
        // 5. The pump station under the dam. The sample, and a garrison nobody relieved.
        new Chapter { id = "chapter_05", title = "The Dam", map = 8, stages = new[] {
            S("1", "Reach the pump room",                          Scenario.Extract, 0),
            S("2", "Hold the pump room",                     Scenario.Hold,    0, holdSeconds: 50f, radius: 9f),
            S("3", "Get to the bridge",                            Scenario.Extract, 0),
        }},
        // 6. The last ship. A box for everybody else, and a berth for his family.
        new Chapter { id = "chapter_06", title = "The Ship", map = 4, next = "", stages = new[] {
            S("1", "Get below to the cold room",                   Scenario.Extract, 0),
            S("2", "Hold the corridor",                      Scenario.Defend,  2, waves: 2),
            S("3", "Get to the deck",                              Scenario.Extract, 1),
        }},
        // PATH B: he refuses the deal and stays. Two chapters of his own, then back in at chapter four.
        // They sit after chapter six in the table because the table is not the play order any more: the
        // play order is the `next` on each chapter, and chapter one decides it from the saved path.
        //
        // 7. He refuses and fights his way out of the city. Moving, not sheltering: the cordon, the
        // gap in it, and the two civilians behind a chained door on the other side.
        new Chapter { id = "chapter_07", title = "The Way Out", map = 1, next = "chapter_08", stages = new[] {
            S("1", "Get to the cordon",                            Scenario.Extract, 0),
            S("2", "Break the cordon",                             Scenario.Assault, 0, kills: 12),
            S("3", "Get through the gap",                          Scenario.Extract, 0),
        }},
        // 8. The people he picks up on the way out, the only locked house on the street, and the call he
        // makes with his own terms: her life for his family's and his people's.
        // 8. Path B's version of reaching the doctor: the same wadi map and the same culvert, but he
        // arrives with two civilians instead of alone, and the chapter ends on the call he makes.
        new Chapter { id = "chapter_08", title = "The Culvert", map = 15, next = "chapter_04", stages = new[] {
            S("1", "Get them down the road",                       Scenario.Extract, 0),
            S("2", "Hold the culvert while it opens",         Scenario.Hold,    0, holdSeconds: 45f, radius: 8f, anchor: "A2_CULVERT"),
            S("3", "Get him out, then make the call",              Scenario.Extract, 0),
        }},
    };

    // where the campaign has got to. Stored, because a chapter transition reloads the scene onto the
    // next chapter's map and the boot that follows has to know where the story was.
    public const string PrefChapter = "bl_campaign_ch";
    public static int Resume = -1;

    // Which path he took at the end of chapter one. 0, the default, is the deal: his family keeps the
    // berth and he works for it. 1 is the refusal: he stays, they sail, and the story is about the
    // people around him instead. One number, saved, read once when chapter one ends.
    public const string PrefPath = "bl_story_path";
    public static bool PathB { get { return PlayerPrefs.GetInt(PrefPath, 0) == 1; } }

    // The decision itself. Whatever asks the question calls this once, at the end of chapter one, and
    // the next chapter is picked from it. Nothing in chapter one's own lines answers it: he reads the
    // terms back on the radio and never says yes.
    public static void SetPath(bool refuse)
    {
        PlayerPrefs.SetInt(PrefPath, refuse ? 1 : 0);
        PlayerPrefs.Save();
        Debug.Log("CAMPAIGN: the deal at the end of chapter one: " + (refuse ? "refused, path B" : "taken, path A"));
    }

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

    // the chapter the story stopped on, or -1 on a fresh install
    public static int StoredChapter()
    {
        int ch = PlayerPrefs.GetInt(PrefChapter, -1);
        return (ch >= 0 && ch < All.Length) ? ch : -1;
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
        int next = NextIndex();
        if (next < 0)
        {
            PlayerPrefs.SetInt(PrefChapter, 0); PlayerPrefs.Save(); Stop();
            Debug.Log("CAMPAIGN: the story is finished, progress back to chapter 1");
            return -1;
        }
        PlayerPrefs.SetInt(PrefChapter, next); PlayerPrefs.Save();
        Resume = next;
        Debug.Log("CAMPAIGN: " + Active.id + " done, next is " + All[next].id + " " + All[next].title
                  + " on " + Maps.Name(All[next].map));
        return next;
    }

    // Which chapter follows the one that just ended. Chapter one is the branch: refusing the deal sends
    // him into path B's own two chapters instead of the road, and path B comes back in at chapter four.
    // Every other chapter says it outright in `next`, and an empty one ends the story.
    static int NextIndex()
    {
        string id = Active.id == "chapter_01" ? (PathB ? "chapter_07" : "chapter_02") : Active.next;
        if (string.IsNullOrEmpty(id)) return -1;
        for (int i = 0; i < All.Length; i++) if (All[i].id == id) return i;
        Debug.LogWarning("CAMPAIGN: " + Active.id + " points at " + id + ", which is not a chapter");
        return -1;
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
            bool anchorMissing = false;
            Vector3 pt = s.point != Vector3.zero ? s.point : MapCentre();
            if (s.point == Vector3.zero && !string.IsNullOrEmpty(s.anchor))
            {
                Vector3 a;
                if (TryAnchor(s.anchor, out a)) pt = a;
                else anchorMissing = true;
            }
            cached = new Mission.Def
            {
                name = s.id + " " + s.objective,
                brief = s.objective,
                kind = s.kind,
                kills = s.kills,
                waves = s.waves,
                holdSeconds = s.holdSeconds,
                radius = s.radius > 0f ? s.radius : 8f,
                point = pt,
                exitX = s.exitX != 0f ? s.exitX : MapFarEnd(),
                weapon = s.weapon,
            };
            cachedCh = Index; cachedSt = StageIndex;
            // the map had not published its anchors yet, so this answer is the fallback: do not keep it
            if (anchorMissing) cachedCh = -1;
            return cached;
        }
    }

    // A story map publishes its anchors by name, so a sub-stage can say where it happens instead of
    // carrying a coordinate for a map that is built from data. A name that is not on the current map
    // is a warning, not a crash: the sub-stage falls back to the middle of the map.
    static bool TryAnchor(string name, out Vector3 p)
    {
        p = Vector3.zero;
        // the anchors of whichever story map was built last: Ostervik, the wadi, and the next one
        var names = StoryMapBuilder.AnchorNames;
        var pts = StoryMapBuilder.Anchors;
        if (names == null || pts == null) return false;
        for (int i = 0; i < names.Count && i < pts.Count; i++)
        {
            if (names[i] != name) continue;
            p = new Vector3(pts[i].x, pts[i].y + 0.1f, pts[i].z);
            return true;
        }
        Debug.LogWarning("CAMPAIGN: anchor " + name + " is not on " + Level.Name + ", using the map centre");
        return false;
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
