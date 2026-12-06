using System.Collections.Generic;
using UnityEngine;

// Which map a match is played on. The metro (two levels: concourse and platform, plus the street
// above) is still in the build and still the code path it always was; the yard is the one he picked
// after asking for a better map, and it is one level of 72 x 72 m. Everything that used to read
// MetroMap now reads this, so switching the map is one constant.
public static class Level
{
    public const bool Yard = false;   // the yard build flips this one line

    public static bool HasUnderground { get { return !Yard; } }

    public static Vector3 PlayerStart { get { return Yard ? YardMap.PlayerStart : MetroMap.PlayerStart; } }
    public static float PlayerYaw { get { return Yard ? YardMap.PlayerYaw : MetroMap.PlayerYaw; } }
    public static List<Vector3> Spawns { get { return Yard ? YardMap.Spawns : MetroMap.Spawns; } }
    public static List<Vector3> Waypoints { get { return Yard ? YardMap.Waypoints : MetroMap.Waypoints; } }
    public static List<MapRect> Map { get { return Yard ? YardMap.Map : MetroMap.Map; } }
    public static List<Light> Flicker { get { return Yard ? YardMap.Flicker : MetroMap.Flicker; } }
    public static Bounds Walkable { get { return Yard ? YardMap.Walkable : MetroMap.Walkable; } }

    public static GameObject Build()
    {
        var go = Yard ? YardMap.Build() : MetroMap.Build();
        Debug.Log("LEVEL: " + (Yard ? "yard 72x72, one level" : "metro, two levels") + " spawns=" + Spawns.Count + " waypoints=" + Waypoints.Count);
        return go;
    }
}
