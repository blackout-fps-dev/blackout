using UnityEngine;

// FALLING OUT OF THE MAP
//
// He found a spot in the souq where he went under the map. The kill line does not catch that on its
// own: the souq's floor slab is half a metre thick and the kill line is two metres down, so there is
// a metre and a half of pocket under the floor where a man is alive, under the world, and walking on
// nothing. This does two things about it.
//
// The first is a net: any map whose walkable volume starts above its own kill line is telling us that
// nothing legitimate happens below that line, so a player below it is put back where he last stood,
// with the coordinates in the log. On the maps where a fall is a real hazard (the metro is 24 m deep,
// the corniche has the sea) the walkable volume starts below the kill line, the net stays out of the
// way, and the existing kill line does what it always did.
//
// The second is a one-off audit a second after the map loads: a grid of rays straight down over the
// walkable area, and the log names every column with nothing under it. If there is a hole in the
// geometry, the next build says where it is instead of costing another round of guessing.
public partial class FpsGame
{
    Vector3 lastSafe;
    bool haveSafe, floorAudited;
    float auditAt = -1f;
    int fallCount;

    // the line under which a map has nothing legitimate: its walkable floor, if that is above its
    // kill line. When it is not, this returns a value nothing can cross, so the net stays off.
    float UnderLine()
    {
        float w = Level.Walkable.min.y;
        return w > Level.KillY + 0.1f ? w : float.NegativeInfinity;
    }

    void TickFall(float dt)
    {
        if (auditAt < 0f && state == St.Playing) auditAt = Time.time + 1.5f;
        if (!floorAudited && auditAt > 0f && Time.time > auditAt) { floorAudited = true; FloorAudit(); }

        if (state != St.Playing) return;
        var p = cc.transform.position;
        // the last place he stood on real ground, which is where a fall puts him back
        if (!dead && cc.isGrounded && p.y > Level.KillY + 0.5f) { lastSafe = p; haveSafe = true; return; }

        float line = UnderLine();
        if (float.IsNegativeInfinity(line) || dead || p.y >= line) return;
        Vector3 back = haveSafe ? lastSafe : Level.PlayerStart;
        cc.enabled = false; cc.transform.position = back; cc.enabled = true;
        velY = 0f; fallSpeed = 0f; airT = 0f;
        fallCount++;
        Debug.Log("FELL: out of the map at " + p.ToString("F2") + " under line " + line.ToString("F2")
            + " (" + Level.Name + "), put back at " + back.ToString("F2") + ", fall " + fallCount);
    }

    void FloorAudit()
    {
        var w = Level.Walkable;
        int holes = 0; string first = "";
        // from well above the roofs straight down: a column that hits nothing at all is a column a
        // man can drop through, and a column that hits a building is solid
        float from = w.center.y + 8f;
        for (float x = w.min.x + 2f; x <= w.max.x - 2f; x += 4f)
            for (float z = w.min.z + 2f; z <= w.max.z - 2f; z += 4f)
            {
                if (Physics.Raycast(new Vector3(x, from, z), Vector3.down, 60f, ~0, QueryTriggerInteraction.Ignore)) continue;
                holes++;
                if (holes <= 10) first += "(" + x.ToString("F0") + "," + z.ToString("F0") + ") ";
            }
        Debug.Log("FLOORAUDIT " + Level.Name + ": " + holes + " columns with nothing under them"
            + (holes > 0 ? ", first: " + first : "") + ", floor line " + UnderLine().ToString("F2"));
    }
}
