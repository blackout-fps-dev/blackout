using System.Collections.Generic;
using UnityEngine;

// STORY MAPS - the data-driven maps of THE NORTHERN FRONTIER.
//
// A story map is authored as geometry data (Assets/Resources/Story/<id>.json, written by
// tools/story_map/build_*.py) and this file is the only thing that turns that data into a level:
// every box goes to MapKit.B, so a story map costs the same draw calls and the same colliders as any
// of the hand-written maps and the AI, the minimap and the cover read it exactly as they read those.
//
// One source of geometry is the point. The same file feeds the preview renderer and the capture pass,
// so a walkthrough cannot show a map that the game does not build.
//
// What the data carries: boxes with a MapKit material key, cars, lamp posts, point lights, spawn
// points, interior anchors, hinged doors, minimap rectangles with their floor, the navigation grids
// per level, the story anchors (one per mission beat) and the capture route.

[System.Serializable]
public class StoryBox { public float[] b; public string k; public int c; public int r; public float yaw; }
[System.Serializable]
public class StoryRect { public float[] r; public int kind; public string label; public int floor; }
[System.Serializable]
public class StoryFloor { public int i; public float y; public string name; }
[System.Serializable]
public class StoryAnchor { public string id; public string name; public float[] p; }
[System.Serializable]
public class StoryPoint { public float[] p; public float r; public float i; public float[] c; }
[System.Serializable]
public class StoryDoor { public float x, z, yaw, w, h, open, y; }
[System.Serializable]
public class StoryCar { public float x, z, yaw; public string k; }
[System.Serializable]
public class StoryGrid { public float x0, x1, z0, z1, step, y; }
[System.Serializable]
public class StoryVec { public float[] p; }
[System.Serializable]
public class StoryLamp { public float x, z, h; }
[System.Serializable]
public class StoryPos { public float x, y, z; }
// a prefab placed by name: the data says where, the project supplies what
[System.Serializable]
public class StoryProp { public string n; public float[] p; public float yaw; public float s; }

[System.Serializable]
public class StoryMapFile
{
    public string id, name;
    public float[] playerStart;
    public float playerYaw;
    public float[] walkable;                 // centre xyz, size xyz
    public StoryFloor[] floors;
    public StoryBox[] boxes;
    public StoryCar[] cars;
    public StoryLamp[] lamps;
    public StoryPoint[] points;
    public StoryPos[] spawns;
    public StoryPos[] interiors;
    public StoryDoor[] doors;
    public StoryAnchor[] anchors;
    public StoryRect[] rects;
    public StoryGrid[] grids;
    public StoryPos[] waypoints;            // hand-placed nodes, a stair flight and the like
    public StoryPos[] covers;
    public StoryProp[] props;
    public StoryVec[] route;
}

public static class StoryMapBuilder
{
    // filled by the last Build: the walk the capture pass films, and the story anchors by name
    public static readonly List<Vector3> Route = new List<Vector3>();
    public static readonly List<Vector3> Anchors = new List<Vector3>();
    public static readonly List<string> AnchorNames = new List<string>();

    public static StoryMapFile Read(string resPath)
    {
        var ta = Resources.Load<TextAsset>(resPath);
        if (ta == null)
        {
            Debug.LogError("STORYMAP: no data at Resources/" + resPath);
            return null;
        }
        var d = JsonUtility.FromJson<StoryMapFile>(ta.text);
        if (d == null) Debug.LogError("STORYMAP: could not parse Resources/" + resPath);
        return d;
    }

    // THE STORY MAPS ARE NOT GREYBOXES. Every box in the data carries a material key with a tint, and
    // without a texture that key is a flat Standard colour: at the map team's own coordinates the walls came
    // out as pure white panels and the street as a black hole, which is not the city. The textures are the
    // same library the hand-built maps dress from, hung on the keys the story data actually uses, so the
    // tint still decides the colour of each face and the texture decides what the surface is made of.
    static void Dress()
    {
        Hang("Concrete", "Tex/Concrete034.color");
        Hang("Concrete2", "Tex/Concrete031.color");
        Hang("Plaster", "Tex/Plaster003.color");
        Hang("Asphalt", "Tex/Asphalt031.color");
        Hang("Brick", "Tex/Bricks105.color");
        Hang("Tile", "Tex/Tiles074.color");
        Hang("Metal", "Tex/DiamondPlate009.color");
        // glass and wood keep their flat colour: the library has no wood, and a texture on a window pane
        // reads as dirt rather than as glass
    }

    static void Hang(string key, string res)
    {
        var t = Resources.Load<Texture2D>(res);
        if (t == null) { Debug.LogWarning("STORYMAP: no texture at Resources/" + res + " for key " + key); return; }
        t.wrapMode = TextureWrapMode.Repeat;
        t.filterMode = FilterMode.Bilinear;
        MapKit.SetTexture(key, t);
    }

    public static GameObject Build(string resPath)
    {
        Route.Clear(); Anchors.Clear(); AnchorNames.Clear();
        var d = Read(resPath);
        if (d == null) return new GameObject("StoryMapMissing");

        MapKit.Begin(string.IsNullOrEmpty(d.name) ? d.id.ToUpperInvariant() : d.name);
        Dress();
        DistrictDoor.Clear();               // the registry is static; the last map is gone with its root

        for (int i = 0; i < d.floors.Length; i++) MapKit.OnFloor(d.floors[i].i, d.floors[i].y, d.floors[i].name);

        for (int i = 0; i < d.boxes.Length; i++)
        {
            var bx = d.boxes[i];
            var b = bx.b;
            if (bx.yaw > 0.01f || bx.yaw < -0.01f)
            {
                // a turned box: a city street does not run on the world axes. Same call MapKit already
                // takes for a hinged door leaf, so a turned wall costs what a straight one costs.
                var c = new Vector3((b[0] + b[1]) * 0.5f, (b[2] + b[3]) * 0.5f, (b[4] + b[5]) * 0.5f);
                var s = new Vector3(b[1] - b[0], b[3] - b[2], b[5] - b[4]);
                MapKit.Box(c, s, bx.k, Quaternion.Euler(0f, bx.yaw, 0f), bx.c != 0, bx.r != 0);
            }
            else MapKit.B(b[0], b[1], b[2], b[3], b[4], b[5], bx.k, bx.c != 0, bx.r != 0);
        }

        if (d.cars != null)
            for (int i = 0; i < d.cars.Length; i++) MapKit.Car(d.cars[i].x, d.cars[i].z, d.cars[i].yaw, d.cars[i].k);
        if (d.lamps != null)
            for (int i = 0; i < d.lamps.Length; i++) MapKit.Lamp(d.lamps[i].x, d.lamps[i].z, d.lamps[i].h);

        if (d.points != null)
        {
            if (StoryMapLights.Pooled)
            {
                // a fixed pool that walks onto the nearest authored lights: 76 points, 12 lights
                StoryMapLights.Attach(d.points);
            }
            else
            {
                // fallback: every authored light built and left on, the way it was before the budget
                for (int i = 0; i < d.points.Length; i++)
                {
                    var p = d.points[i];
                    var l = MapKit.Point(new Vector3(p.p[0], p.p[1], p.p[2]), p.r, p.i, new Color(p.c[0], p.c[1], p.c[2]));
                    // one light in seven is on the flicker list, so a long dead level still moves
                    if (l != null && (i % 7) == 3) MapKit.Flicker.Add(l);
                }
            }
        }

        if (d.spawns != null)
            for (int i = 0; i < d.spawns.Length; i++) MapKit.Spawn(d.spawns[i].x, d.spawns[i].z, d.spawns[i].y);
        if (d.interiors != null)
            for (int i = 0; i < d.interiors.Length; i++) MapKit.SpawnIn(d.interiors[i].x, d.interiors[i].z, d.interiors[i].y);

        if (d.doors != null)
            for (int i = 0; i < d.doors.Length; i++) Door(d.doors[i]);

        if (d.rects != null)
            for (int i = 0; i < d.rects.Length; i++)
            {
                var r = d.rects[i];
                MapKit.Map.Add(new MapRect
                {
                    x0 = r.r[0], x1 = r.r[1], z0 = r.r[2], z1 = r.r[3],
                    kind = r.kind, label = r.label, floor = r.floor
                });
            }

        if (d.grids != null)
            for (int i = 0; i < d.grids.Length; i++)
            {
                var g = d.grids[i];
                if (i == 0) MapKit.Grid(g.x0, g.x1, g.z0, g.z1, g.step, g.y);
                else MapKit.GridAdd(g.x0, g.x1, g.z0, g.z1, g.step, g.y);
            }
        // hand-placed nodes last, because MapKit.Grid empties the list: this is how a stair gets a
        // chain up it, the same thing BuildingMap does by hand in C#
        if (d.waypoints != null)
            for (int i = 0; i < d.waypoints.Length; i++)
            {
                var w = d.waypoints[i];
                MapKit.Waypoints.Add(new Vector3(w.x, w.y, w.z));
            }
        if (d.covers != null)
            for (int i = 0; i < d.covers.Length; i++) MapKit.Cover(d.covers[i].x, d.covers[i].z, d.covers[i].y);
        MapKit.FlushCovers();

        // props: street dressing built as prefabs. The data only names them, so a map can be dressed
        // without a line of code, and a missing prefab is a warning, not a broken level.
        if (d.props != null)
            for (int i = 0; i < d.props.Length; i++)
            {
                var pr = d.props[i];
                var prefab = Resources.Load<GameObject>("Story/Props/" + pr.n);
                if (prefab == null)
                {
                    Debug.LogWarning("STORYPROP: no prefab at Resources/Story/Props/" + pr.n);
                    continue;
                }
                var go = UnityEngine.Object.Instantiate(prefab);
                go.name = "prop_" + pr.n;
                go.transform.SetParent(MapKit.Root, false);
                go.transform.position = new Vector3(pr.p[0], pr.p[1], pr.p[2]);
                go.transform.rotation = Quaternion.Euler(0f, pr.yaw, 0f);
                float sc = pr.s <= 0.001f ? 1f : pr.s;
                go.transform.localScale = new Vector3(sc, sc, sc);
            }

        if (d.anchors != null)
            for (int i = 0; i < d.anchors.Length; i++)
            {
                Anchors.Add(new Vector3(d.anchors[i].p[0], d.anchors[i].p[1], d.anchors[i].p[2]));
                AnchorNames.Add(d.anchors[i].id);
            }
        if (d.route != null)
            for (int i = 0; i < d.route.Length; i++)
                Route.Add(new Vector3(d.route[i].p[0], d.route[i].p[1], d.route[i].p[2]));

        Debug.Log("STORYMAP " + d.id + ": boxes=" + d.boxes.Length + " doors=" + DistrictDoor.Count
                  + " anchors=" + Anchors.Count + " route=" + Route.Count
                  + " lightsAuthored=" + (d.points == null ? 0 : d.points.Length)
                  + " lightsActive=" + StoryMapLights.LastActive
                  + " props=" + (d.props == null ? 0 : d.props.Length));
        return MapKit.End();
    }

    // A hinged door, the same leaf DistrictDoor hangs: the player opens it, the squad walks through it.
    static void Door(StoryDoor d)
    {
        var pivot = new GameObject("DoorPivot");
        pivot.transform.SetParent(MapKit.Root, false);
        pivot.transform.position = new Vector3(d.x, d.y, d.z);
        pivot.transform.rotation = Quaternion.Euler(0f, d.yaw, 0f);

        var leaf = GameObject.CreatePrimitive(PrimitiveType.Cube);
        leaf.name = "DoorLeaf";
        leaf.transform.SetParent(pivot.transform, false);
        leaf.transform.localPosition = new Vector3(d.w * 0.5f, d.h * 0.5f, 0f);
        leaf.transform.localScale = new Vector3(d.w, d.h, 0.09f);
        var r = leaf.GetComponent<Renderer>();
        var m = Resources.Load<Material>("FpsMats/Metal");
        if (m == null) m = Resources.Load<Material>("FpsMats/Wood");
        if (m != null && r != null) r.sharedMaterial = m;

        var dd = pivot.AddComponent<DistrictDoor>();
        dd.openAngle = d.open;
        MapKit.DoorMark(d.x, d.z);
    }
}

// OSTERVIK UNDERGROUND - chapter one.
//
// Three levels under the station: the entrance pavilion and its stairs, the ticket hall with the
// escalator, the platform hall with one flooded platform, and the service level where the signal
// room is. The data is the map; this class is the small amount of Unity-side identity a level needs.
public static class OstervikMap
{
    public const string Data = "Story/ostervik_underground";

    public static Vector3 PlayerStart = new Vector3(0f, 0.1f, 88f);
    public static float PlayerYaw = 180f;
    // the box the fall net, the floor audit and the campaign's own point picking read: the whole
    // footprint, from under the service level to the top of the pavilion
    public static Bounds Walkable = new Bounds(new Vector3(0f, -7.5f, 11f), new Vector3(220f, 26f, 162f));
    public static List<MapRect> Map { get { return MapKit.Map; } }
    public static List<Vector3> Spawns { get { return MapKit.Spawns; } }
    public static List<Vector3> Waypoints { get { return MapKit.Waypoints; } }
    public static List<Light> Flicker { get { return MapKit.Flicker; } }

    public static GameObject Build() { return StoryMapBuilder.Build(Data); }
}

// WADI AL-RAMAD - chapter two: the desert road and the gun on the ridge.
//
// The map is the ambush site: the road runs the length of it, the ridge stands over the whole road,
// and the way up is a wadi cut through the rock. The convoy comes in from the west end.
public static class WadiMap
{
    public const string Data = "Story/wadi_al_ramad";

    public static Vector3 PlayerStart = new Vector3(-150f, 0.1f, -1f);
    public static float PlayerYaw = 90f;
    public static Bounds Walkable = new Bounds(new Vector3(0f, 12f, 20f), new Vector3(1100f, 70f, 260f));
    public static List<MapRect> Map { get { return MapKit.Map; } }
    public static List<Vector3> Spawns { get { return MapKit.Spawns; } }
    public static List<Vector3> Waypoints { get { return MapKit.Waypoints; } }
    public static List<Light> Flicker { get { return MapKit.Flicker; } }

    public static GameObject Build() { return StoryMapBuilder.Build(Data); }
}

// RAML STATION - chapter five. The real place: the tram island with its two cars, the station
// canopy, the square, the corniche with the sea at the edge, and four buildings he can walk into.
//
// Every number below comes out of the JSON, not out of this file: playerStart, playerYaw and the
// walkable box are the map's own. Changing the map in tools/story_map/build_alex_raml.py and
// rebuilding the JSON moves the spawn with it.
public static class AlexRamlMap
{
    public const string Data = "Story/alex_raml";

    public static Vector3 PlayerStart = new Vector3(-206f, 0.12f, -6f);
    public static float PlayerYaw = 90f;
    // centre (5, 0, 20), size (490, 34, 460): the whole footprint the walk, the fall net and the
    // campaign's point picking read
    public static Bounds Walkable = new Bounds(new Vector3(5f, 0f, 20f), new Vector3(490f, 34f, 460f));
    public static List<MapRect> Map { get { return MapKit.Map; } }
    public static List<Vector3> Spawns { get { return MapKit.Spawns; } }
    public static List<Vector3> Waypoints { get { return MapKit.Waypoints; } }
    public static List<Light> Flicker { get { return MapKit.Flicker; } }

    public static GameObject Build() { return StoryMapBuilder.Build(Data); }
}

// The registry the campaign and the capture pass read.
public static class StoryMaps
{
    // index into Maps.All. These have to match the position of the I("...") entry in Maps.All: the
    // list is append-only, so RIGTEST taking 14 moved the story maps up one. Maps.cs uses these
    // constants rather than numbers, so a mismatch is one edit in one place.
    public const int Ostervik = 15;
    public const int WadiAlRamad = 16;
    public const int AlexRaml = 17;

    public static readonly string[] Ids = { "ostervik_underground", "wadi_al_ramad", "alex_raml" };

    public static GameObject Build(string id)
    {
        switch (id)
        {
            case "ostervik_underground": return OstervikMap.Build();
            case "wadi_al_ramad": return WadiMap.Build();
            case "alex_raml": return AlexRamlMap.Build();
            default: Debug.LogWarning("STORYMAPS: unknown id '" + id + "'"); return null;
        }
    }

    // The walk the capture pass films, floor level. Empty until a story map has been built.
    public static List<Vector3> CaptureRoute() { return StoryMapBuilder.Route; }

    // Story anchors, by id: A1_ENTRANCE, A2_TICKET_HALL, A3_PLATFORM, A4_FLOOD, A5_SIGNAL_ROOM,
    // A6_SERVICE_TUNNEL for Ostervik. The campaign can place an objective on one instead of guessing.
    public static List<Vector3> Anchors() { return StoryMapBuilder.Anchors; }
    public static List<string> AnchorNames() { return StoryMapBuilder.AnchorNames; }
}
