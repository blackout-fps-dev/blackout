using System.Collections.Generic;
using UnityEngine;

// Which map a match is played on. Every map lives in Maps.All with the same eight members, so
// switching a map is one index and adding a map is one entry there. The demo build opens on the
// souq, which is the first of the four maps the picker shows (see Maps.Demo).
public static class Level
{
    public const int Market = 7;   // the souq: chapter one belongs to this map
    public static int Index = 7;   // MARKET, the souq: the map the demo build opens on

    public static int Count { get { return Maps.Count; } }
    public static string Name { get { return Maps.Name(Index); } }
    static Maps.Info Cur { get { return Maps.All[Mathf.Clamp(Index, 0, Maps.Count - 1)]; } }

    public static bool HasUnderground { get { return Cur.underground; } }

    // below this the player has left the map: the port's water and the bridge's gaps are real drops
    public static float KillY { get { return Cur.killY; } }

    public static Vector3 PlayerStart { get { return Cur.start(); } }
    public static float PlayerYaw { get { return Cur.yaw(); } }
    public static List<Vector3> Spawns { get { return Cur.spawns(); } }
    public static List<Vector3> Waypoints { get { return Cur.waypoints(); } }
    public static List<MapRect> Map { get { return Cur.map(); } }
    public static List<Light> Flicker { get { return Cur.flicker(); } }
    public static Bounds Walkable { get { return Cur.walkable(); } }

    public static GameObject Build()
    {
        var go = Cur.build();
        // the minimap is a picture of the map that was just built, so it is baked here, once
        FpsGame.BakeMiniMap();
        Debug.Log("LEVEL: " + Name + " (" + (Index + 1) + " of " + Maps.Count + ") spawns=" + Spawns.Count + " waypoints=" + Waypoints.Count + " killY=" + KillY);
        // The chapter belongs to the map, not to the scene. Only the souq ever played one, so chapters
        // two to six were written, shipped and never called; now the map's own chapter opens on it.
        // The anchors come first: a chapter's shots are filmed from them, and an anchor that does not
        // exist yet is a shot filmed from the player's head.
        Campaign.EnsureAnchors();
        int ch = Campaign.ChapterForMap(Index);
        if (ch >= 0) Blackout.Cinematics.CinemaHooks.PlayChapterOnce(Campaign.All[ch].id);
        return go;
    }
}
