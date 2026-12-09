using UnityEngine;

// CAMPAIGN - one mission per map, so picking a map is picking its mission.
//
// The match loop already had a kill target, lives and waves. These four shapes are built from that:
// ASSAULT clear the position (a kill target), HOLD stand on a point for a set time, DEFEND survive a
// number of waves, EXTRACT reach the far end after the fighting. The story, the names and the words
// are his to write; this is only the structure a mission hangs on.
public enum Scenario { Assault, Hold, Defend, Extract }

public static class Mission
{
    public struct Def
    {
        public string name;      // the mission's working name
        public string brief;     // one line, shown on the result screen
        public Scenario kind;
        public int kills;        // assault: how many to clear
        public int waves;        // defend: how many waves
        public float holdSeconds, radius;   // hold: how long, how close
        public Vector3 point;    // hold: where
        public float exitX;      // extract: the far end
        public int weapon;       // the weapon the story puts in his hands, as an index into FpsGame's weapon pack
    }

    static Def D(string name, string brief, Scenario kind, int kills = 0, int waves = 0, float holdSeconds = 0f, float radius = 0f, float px = 0f, float pz = 0f, float exitX = 0f, int weapon = 0)
    {
        return new Def { name = name, brief = brief, kind = kind, kills = kills, waves = waves, holdSeconds = holdSeconds, radius = radius, point = new Vector3(px, 0.1f, pz), exitX = exitX, weapon = weapon };
    }

    // one per map, in the same order as Maps.All
    //
    // weapon is the story's weapon for that mission and nothing else: in the campaign the player does
    // not choose it and cannot swap it, so this one number is what he carries for the whole mission.
    // Left at 0 (the rifle) everywhere until the missions say otherwise: which gun a stage hands him is
    // a story decision, and it is one number per line here.
    public static readonly Def[] All = new Def[]
    {
        D("CONTAINER SWEEP","clear the quay",          Scenario.Assault, kills: 24),
        D("THE CORDON",     "clear the street",        Scenario.Assault, kills: 20),
        D("THE BLOCK",      "clear the front",         Scenario.Assault, kills: 22),
        D("HOLD THE YARD",  "hold the middle",         Scenario.Hold, holdSeconds: 60f, radius: 9f),
        D("CLEAR THE STATION","clear both levels",     Scenario.Assault, kills: 22),
        D("TAKE THE FOUNTAIN","hold the centre",       Scenario.Hold, holdSeconds: 75f, radius: 10f),
        D("CLEAR THE AISLES","hold out, four waves",   Scenario.Defend, waves: 4),
        D("NIGHT MARKET",   "clear the alleys",        Scenario.Assault, kills: 24),
        D("HOLD THE RAMP",  "hold out, three waves",   Scenario.Defend, waves: 3),
        D("ROOFTOP",        "clear the roof",          Scenario.Assault, kills: 20),
        D("THE YARD GATE",  "clear the yard",          Scenario.Assault, kills: 22),
        D("ROOM TO ROOM",   "clear the block",         Scenario.Assault, kills: 22),
        D("THE SEA WALL",   "hold the walk, three waves", Scenario.Defend, waves: 3),
        D("STREET SWEEP",   "clear the neighbourhood",  Scenario.Assault, kills: 22),
    };

    // The district: one building, five waves, and the building is the objective rather than the
    // ground under the player's feet. Its numbers live in FpsGame with the rest of the mode.
    public static readonly Def District = D("DEFEND THE BUILDING", "five waves on the district", Scenario.Defend, waves: 5);

    // In the campaign the active sub-stage IS the mission: it carries its own objective, numbers, hold
    // point, exit and weapon. Everything that reads Cur (the HUD line, MissionTick, the weapon choice)
    // therefore works on a sub-stage without knowing that stages exist. Every other mode reads the map's
    // single mission, which is what it always did.
    public static Def Cur
    {
        get
        {
            if (Campaign.Running) return Campaign.Cur;
            // the district is a mode, not a map: every map plays it the same way
            if (FpsGame.matchMode == FpsGame.Mode.District) return District;
            return All[Mathf.Clamp(Level.Index, 0, All.Length - 1)];
        }
    }

    // the objective line on the HUD: what to do, and how far along it is
    // The same names in Arabic, in the same order as All, so the objective line on the HUD is Arabic
    // too instead of an English sentence sitting in an Arabic interface.
    static readonly string[] ArNames = {
        "اكتساح الحاويات", "الطوق", "البلوك", "صمد في الساحة", "أمّن المحطة",
        "خد النافورة", "أمّن الممرات", "سوق الليل", "صمد على المنحدر", "السطح",
        "بوابة الساحة", "أوضة أوضة", "سور البحر", "اكتساح الحي" };

    // the stage name alone, localized, for the quiet line under the compass on the hud
    public static string Name()
    {
        // the campaign names the chapter and which of its three sub-stages he is in
        if (Campaign.Running) return Campaign.Title();
        var d = Cur;
        string nm = d.name;
        int idx = System.Array.IndexOf(All, d);
        if (Loc.Arabic && idx >= 0 && idx < ArNames.Length) nm = ArNames[idx];
        return nm;
    }

    public static string Line(int kills, float holdT, int wavesDone, int lives)
    {
        var d = Cur;
        string nm = Name();
        string tail = Loc.Arabic ? "   محاولات " + lives : "   lives " + lives;
        switch (d.kind)
        {
            case Scenario.Hold:
                return nm + "   " + Mathf.Clamp(Mathf.FloorToInt(holdT), 0, 999) + " / "
                    + Mathf.RoundToInt(d.holdSeconds) + (Loc.Arabic ? " ثانية" : " s") + tail;
            case Scenario.Defend:
                return nm + (Loc.Arabic ? "   موجة " : "   wave ") + Mathf.Clamp(wavesDone + 1, 1, d.waves)
                    + " / " + d.waves + tail;
            case Scenario.Extract:
                return nm + (Loc.Arabic ? "   اوصل لآخر الرصيف" : "   reach the far end") + tail;
            default:
                return nm + "   " + Mathf.Min(kills, d.kills) + " / " + d.kills + tail;
        }
    }
}
