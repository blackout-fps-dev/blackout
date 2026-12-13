using System.Collections.Generic;
using UnityEngine;

// Which map a match is played on. Every map lives in Maps.All with the same eight members, so
// switching a map is one index and adding a map is one entry there. The demo build opens on the
// district: 172 by 66 m of egyptian neighbourhood with shops you can walk into, which is the
// closest thing the fourteen maps have to a real alexandrian street. The souq it used to open on
// is four lanes and a handful of stalls, and it was the first thing he saw and did not like.
public static class Level
{
    public const int Market = 7;   // the souq
    public const int District = 13;   // the neighbourhood
    public const int Street = 1;   // the corridor from the video
    // THE STREET OPENS THE GAME: it is chapter one of the campaign (Maps.Campaign, story order), and
    // the story starts with him already running, so the map he lands on has to be that one.
    // RIGTEST used to open every build while the model was being tested in it. It is the rig room and
    // his rule is that it never appears in a build he runs, so nothing opens on it any more: the map
    // stays in Maps.All, and the rig test is reached by the editor and by MapStats, not by the phone.
    public const int RigTestEnv = 14;
    public static int Index = Street;

    public static int Count { get { return Maps.Count; } }
    public static string Name { get { return Maps.Name(Index); } }
    static Maps.Info Cur { get { return Maps.All[Mathf.Clamp(Index, 0, Maps.Count - 1)]; } }

    public static bool HasUnderground { get { return Cur.underground; } }

    // below this the player has left the map: the port's water and the bridge's gaps are real drops
    public static float KillY { get { return Cur.killY; } }

    public static Vector3 PlayerStart { get { return Cur.start(); } }
    public static float PlayerYaw { get { return Cur.yaw(); } }
    public static List<Vector3> Spawns { get { return Cur.spawns(); } }
    // the anchors inside the flats, from the map's own builder. They are the men who wait in a room.
    public static List<Vector3> InteriorSpawns { get { return MapKit.InteriorSpawns; } }
    public static List<Vector3> Waypoints { get { return Cur.waypoints(); } }
    public static List<MapRect> Map { get { return Cur.map(); } }
    public static List<Light> Flicker { get { return Cur.flicker(); } }
    public static Bounds Walkable { get { return Cur.walkable(); } }

    public static GameObject Build()
    {
        var go = Cur.build();
        // the minimap is a picture of the map that was just built, so it is baked here, once
        FpsGame.BakeMiniMap();
        Debug.Log("LEVEL: " + Name + " (" + (Index + 1) + " of " + Maps.Count + ") spawns=" + Spawns.Count
                  + " indoor=" + InteriorSpawns.Count + " waypoints=" + Waypoints.Count + " killY=" + KillY);
        // The chapter belongs to the map, not to the scene. Only the souq ever played one, so chapters
        // two to six were written, shipped and never called; now the map's own chapter opens on it.
        // The anchors come first: a chapter's shots are filmed from them, and an anchor that does not
        // exist yet is a shot filmed from the player's head.
        Campaign.EnsureAnchors();
        int ch = Campaign.ChapterForMap(Index);
        // CHAPTER ONE OPENS IN THE WALK MODE. The camera does not move and the look stick stays his; the
        // sequence only times the radio and ramps control back. Every other chapter keeps the old call.
        // The frame that does move the camera plays first, and both return false when their JSON or stage
        // data is missing, which means no sequence rather than an exception.
        bool cine = false;
        if (ch >= 0)
        {
            string id = Campaign.All[ch].id;
            if (ch == 0)
            {
                try { Blackout.Cinematics.CutscenePlayer.Play("frame_anchor"); } catch (System.Exception e) { Debug.LogWarning("CINE frame_anchor: " + e.Message); }
                try { cine = Blackout.Cinematics.WalkDirector.Play("walk_ch1_entry"); } catch (System.Exception e) { Debug.LogWarning("CINE walk_ch1_entry: " + e.Message); }
                Debug.Log("CINE: chapter one opening, walk mode " + (cine ? "started" : "not started"));
            }
            if (!cine) Blackout.Cinematics.CinemaHooks.PlayChapterOnce(Campaign.All[ch].id);
        }
        return go;
    }
}
