using System.Collections.Generic;
using UnityEngine;

// ============================================================ MAP  EGYPT
// The Egyptian block. Every other map here is built from boxes in code; this one is not built here at
// all. BlackoutEgyptBlockBuilder generates it in the editor from the Poly Haven CC0 kit and copies the
// prefab into Resources/Maps, so the geometry, the materials and the textures travel inside the APK.
// This file only places the player, the squad spawns and the navigation rects on top of it.
//
// The builder's street runs along X from -40 to 44, with a 9 m road and a 3 m pavement either side
// (BlackoutEgyptBlockBuilder.RoadWidth / SidewalkW). If those numbers change there, change them here.
public static class EgyptMap
{
    public const string PrefabPath = "Maps/BlackoutEgyptBlock";

    const float X0 = -40f, X1 = 44f;
    const float RoadHalf = 4.5f, WalkHalf = 7.5f;

    public static Vector3 PlayerStart = new Vector3(-30f, 0.2f, 0f);
    public static float PlayerYaw = 90f;
    public static Bounds Walkable = new Bounds(new Vector3(2f, 10f, 0f), new Vector3(96f, 26f, 28f));

    public static List<MapRect> Map { get { return MapKit.Map; } }
    public static List<Vector3> Spawns { get { return MapKit.Spawns; } }
    public static List<Vector3> Waypoints { get { return MapKit.Waypoints; } }
    public static List<Light> Flicker { get { return MapKit.Flicker; } }

    public static GameObject Build()
    {
        var pf = Resources.Load<GameObject>(PrefabPath);
        if (pf == null)
        {
            // the editor copies the prefab in before the export; if it is not here the street would
            // silently not exist, so say it in the log rather than hand back an empty map quietly
            Debug.LogError("EGYPT: no " + PrefabPath + " in Resources - this build has no street block");
            return new GameObject("EgyptMissing");
        }

        var go = Object.Instantiate(pf);
        go.name = "BlackoutEgyptBlock";

        // the same four lists every map fills; cleared here because they are static in MapKit
        MapKit.Map.Clear(); MapKit.Spawns.Clear(); MapKit.Waypoints.Clear(); MapKit.Flicker.Clear();

        // road and both pavements are the walkable strip, the buildings either side are solid, and the
        // cross street at the far end is walkable too
        MapKit.MR(X0, X1, -WalkHalf, WalkHalf, 1, "ROAD");
        MapKit.MR(X0, X1, WalkHalf, WalkHalf + 12f, 0, "BUILDINGS");
        MapKit.MR(X0, X1, -WalkHalf - 12f, -WalkHalf, 0, "BUILDINGS");
        MapKit.MR(X1, X1 + 12f, -WalkHalf - 12f, WalkHalf + 12f, 1, "CROSS");

        // spawns down the road, alternating sides, far enough apart that neither team starts on top of
        // the other one
        foreach (float x in new[] { -32f, -16f, 0f, 16f, 32f })
        {
            MapKit.Spawn(x, -2.6f);
            MapKit.Spawn(x + 4f, 2.6f);
        }

        // the squad walks the road. Ten metres is the spacing the other open maps use; the probe needs
        // the block's colliders to exist, so it runs after the prefab is instantiated.
        MapKit.Grid(X0 + 2f, X1 - 2f, -WalkHalf + 1f, WalkHalf - 1f, 10f);

        Debug.Log("EGYPT: street block in the level, rects=" + Map.Count + " spawns=" + Spawns.Count
            + " waypoints=" + Waypoints.Count);
        return go;
    }
}
