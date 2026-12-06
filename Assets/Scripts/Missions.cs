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
    }

    static Def D(string name, string brief, Scenario kind, int kills = 0, int waves = 0, float holdSeconds = 0f, float radius = 0f, float px = 0f, float pz = 0f, float exitX = 0f)
    {
        return new Def { name = name, brief = brief, kind = kind, kills = kills, waves = waves, holdSeconds = holdSeconds, radius = radius, point = new Vector3(px, 0.1f, pz), exitX = exitX };
    }

    // one per map, in the same order as Maps.All
    public static readonly Def[] All = new Def[]
    {
        D("THE CORDON",     "clear the street",        Scenario.Assault, kills: 20),
        D("HOLD THE YARD",  "hold the middle",         Scenario.Hold, holdSeconds: 60f, radius: 9f),
        D("CLEAR THE STATION","clear both levels",     Scenario.Assault, kills: 22),
        D("TAKE THE FOUNTAIN","hold the centre",       Scenario.Hold, holdSeconds: 75f, radius: 10f),
        D("CONTAINER SWEEP","clear the quay",          Scenario.Assault, kills: 24),
        D("CLEAR THE AISLES","hold out, four waves",   Scenario.Defend, waves: 4),
        D("NIGHT MARKET",   "clear the alleys",        Scenario.Assault, kills: 24),
        D("HOLD THE RAMP",  "hold out, three waves",   Scenario.Defend, waves: 3),
        D("ROOFTOP",        "clear the roof",          Scenario.Assault, kills: 20),
        D("THE YARD GATE",  "clear the yard",          Scenario.Assault, kills: 22),
        D("ROOM TO ROOM",   "clear the block",         Scenario.Assault, kills: 22),
        D("CROSS THE DECK", "reach the far end",       Scenario.Extract, exitX: 80f),
    };

    public static Def Cur
    {
        get { return All[Mathf.Clamp(Level.Index, 0, All.Length - 1)]; }
    }

    // the objective line on the HUD: what to do, and how far along it is
    public static string Line(int kills, float holdT, int wavesDone, int lives)
    {
        var d = Cur;
        string tail = "   lives " + lives;
        switch (d.kind)
        {
            case Scenario.Hold: return d.name + "   " + Mathf.Clamp(Mathf.FloorToInt(holdT), 0, 999) + " / " + Mathf.RoundToInt(d.holdSeconds) + " s" + tail;
            case Scenario.Defend: return d.name + "   wave " + Mathf.Clamp(wavesDone + 1, 1, d.waves) + " / " + d.waves + tail;
            case Scenario.Extract: return d.name + "   reach the far end" + tail;
            default: return d.name + "   " + Mathf.Min(kills, d.kills) + " / " + d.kills + tail;
        }
    }
}
