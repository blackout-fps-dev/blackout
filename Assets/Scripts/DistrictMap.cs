using System.Collections.Generic;
using UnityEngine;

// THE DISTRICT - the Egyptian neighbourhood, built as a playable map.
//
// A fictional street laid out after the feel of the Borg El Arab airport road corridor: a wide dual
// carriageway with a planted median, sand at the edges, low concrete and red-brick blocks with a shop
// at street level, a workshop yard, palms and lamps down both kerbs. Everything about the layout -
// which block sits where, how tall it is, which shop it carries, and whether you can walk into it -
// comes from DistrictPlan, so the street is data rather than a wall of hand-placed boxes.
//
// Three blocks are enterable this pass: a restaurant, a carpentry workshop and a koshary. Each one has
// a front door that swings open, a lobby, two ground-floor rooms, a stair up to the first floor and a
// room over the shop, all lit from inside. The other nine are shells: solid mass, shuttered shopfront,
// sign, roof clutter. Adding an interior to one of them is the interior flag in DistrictPlan - the
// street does not move and nothing is rebuilt.
//
// The airport is not in this pass. When it comes it is an invented terminal, not a reconstruction.
public static class DistrictMap
{
    public static Vector3 PlayerStart = new Vector3(-73f, 0.1f, -3.4f);
    public static float PlayerYaw = 90f;
    public static Bounds Walkable = new Bounds(Vector3.zero, new Vector3(172f, 34f, 66f));
    public static List<MapRect> Map { get { return MapKit.Map; } }
    public static List<Vector3> Spawns { get { return MapKit.Spawns; } }
    public static List<Vector3> Waypoints { get { return MapKit.Waypoints; } }
    public static List<Light> Flicker { get { return MapKit.Flicker; } }

    // ---------------------------------------------------------------- the palette
    const string Sand = "Plaster#CBB98F";
    const string Road = "Asphalt#8E8E8E";
    const string Pavement = "Concrete2#B9B3A6";
    const string Kerb = "Concrete#D8D4C8";
    const string Soil = "Dark#3B2E22";
    const string GlassDark = "Glass#1A2228";
    const string Shutter = "Metal#9AA0A4";
    const string ShutterRib = "Metal#6E7478";
    const string Trunk = "Wood#6E5B3E";
    const string Leaf = "Leaf#2F5D2B";
    const string Steel = "Metal#4A4F52";
    const string Plaster = "Plaster#CFC6B4";
    const string Tile = "TileFloor#C9C2B4";
    const string Ceiling = "Concrete#B4AFA4";
    const string Bulb = "Lamp#FFE8BE";

    static Dictionary<string, Material> signMats;

    // ---------------------------------------------------------------- build
    public static GameObject Build()
    {
        MapKit.Begin("DISTRICT");
        DistrictDoor.Clear();   // the registry is static; the old map is gone with its root

        Ground();
        CrossStreet();
        Median();
        KerbsAndMarkings();

        for (int i = 0; i < DistrictPlan.Blocks.Length; i++) Block(DistrictPlan.Blocks[i]);

        Palms();
        Lamps();
        Furniture();
        Yard();

        Minimap();
        Nodes();

        MapKit.Spawn(-66f, 6f);
        MapKit.Spawn(-46f, -6f);
        MapKit.Spawn(-16f, 5.5f);
        MapKit.Spawn(6f, -6f);
        MapKit.Spawn(31f, 6f);
        MapKit.Spawn(64f, -5f);

        Debug.Log("DISTRICT: blocks=" + DistrictPlan.Blocks.Length + " enterable=" + DistrictPlan.Enterable()
                  + " doors=" + DistrictDoor.Count + " (every walk-in is one flat over the shop)");
        return MapKit.End();
    }

    // ---------------------------------------------------------------- ground
    static void Ground()
    {
        float minX = DistrictPlan.MinX, maxX = DistrictPlan.MaxX;
        // THE SAND GOES UNDER THE ROAD, NOT LEVEL WITH IT. The slab's top sat at 0 and the road's at 0.05, and
        // five centimetres is nothing to a depth buffer a few tens of metres away: the road and the sand
        // fought for the same pixels and the ground came back as wide alternating bands across the street.
        // The slab is dropped a quarter of a metre so the road always wins, and the step at the kerb is
        // hidden under the pavement.
        MapKit.Slab(minX - 44f, maxX + 44f, -72f, 72f, Sand, -0.25f, 0.6f);
        // two carriageways, 6.8 m each, two lanes
        MapKit.B(minX, maxX, -0.05f, 0.06f, -DistrictPlan.CarriageEdge, -DistrictPlan.MedianHalf, Road);
        MapKit.B(minX, maxX, -0.05f, 0.06f, DistrictPlan.MedianHalf, DistrictPlan.CarriageEdge, Road);
        // sidewalks, cut by the side street
        Sidewalk(minX, DistrictPlan.CrossX0 - 2.6f, -1f);
        Sidewalk(minX, DistrictPlan.CrossX0 - 2.6f, 1f);
        Sidewalk(DistrictPlan.CrossX1 + 2.6f, maxX, -1f);
        Sidewalk(DistrictPlan.CrossX1 + 2.6f, maxX, 1f);
    }

    static void Sidewalk(float x0, float x1, float side)
    {
        float inner = DistrictPlan.CarriageEdge, outer = DistrictPlan.WalkEdge;
        MapKit.B(x0, x1, 0f, 0.16f, side * inner, side * outer, Pavement);
        MapKit.B(x0, x1, 0f, 0.2f, side * inner, side * (inner + 0.24f), Kerb);
    }

    static void CrossStreet()
    {
        float x0 = DistrictPlan.CrossX0, x1 = DistrictPlan.CrossX1;
        MapKit.B(x0, x1, -0.05f, 0.06f, -30f, 30f, Road);
        foreach (float side in new[] { -1f, 1f })
        {
            MapKit.B(x0, x0 + 2.6f, 0f, 0.16f, side * DistrictPlan.WalkEdge, side * 30f, Pavement);
            MapKit.B(x1 - 2.6f, x1, 0f, 0.16f, side * DistrictPlan.WalkEdge, side * 30f, Pavement);
            MapKit.B(x0 + 2.6f, x0 + 2.84f, 0f, 0.2f, side * DistrictPlan.WalkEdge, side * 30f, Kerb, false);
            MapKit.B(x1 - 2.84f, x1 - 2.6f, 0f, 0.2f, side * DistrictPlan.WalkEdge, side * 30f, Kerb, false);
        }
    }

    // the planted median, broken at the crossings and at the side street
    static void Median()
    {
        MedianRun(DistrictPlan.MinX, -43f);
        MedianRun(-37f, -3f);
        MedianRun(3f, DistrictPlan.CrossX0 - 1f);
        MedianRun(DistrictPlan.CrossX1 + 1f, 57f);
        MedianRun(63f, DistrictPlan.MaxX);
    }

    static void MedianRun(float x0, float x1)
    {
        if (x1 - x0 < 1f) return;
        float h = DistrictPlan.MedianHalf;
        MapKit.B(x0, x1, 0f, 0.24f, -h, h, Kerb);
        MapKit.B(x0, x1, 0.24f, 0.27f, -h + 0.45f, h - 0.45f, Soil, false);
    }

    static void KerbsAndMarkings()
    {
        // lane dashes down the middle of each carriageway
        for (float x = DistrictPlan.MinX + 2f; x < DistrictPlan.MaxX - 3f; x += 9f)
        {
            MapKit.B(x, x + 3.6f, 0.05f, 0.07f, -5.66f, -5.5f, "Lamp#FFF6E0", false);
            MapKit.B(x, x + 3.6f, 0.05f, 0.07f, 5.5f, 5.66f, "Lamp#FFF6E0", false);
        }
        // zebra crossings where the median opens, one across each carriageway
        for (int i = 0; i < DistrictPlan.Crossings.Length; i++)
        {
            float cx = DistrictPlan.Crossings[i];
            for (int k = 0; k < 6; k++)
            {
                float x = cx - 2.6f + k * 1.05f;
                MapKit.B(x, x + 0.55f, 0.05f, 0.07f, -DistrictPlan.CarriageEdge + 0.4f, -DistrictPlan.MedianHalf - 0.3f, "Lamp#FFF6E0", false);
                MapKit.B(x, x + 0.55f, 0.05f, 0.07f, DistrictPlan.MedianHalf + 0.3f, DistrictPlan.CarriageEdge - 0.4f, "Lamp#FFF6E0", false);
            }
        }
    }

    // ---------------------------------------------------------------- buildings
    static void Block(DistrictPlan.Block b)
    {
        if (b.interior == 1) WalkInBlock(b);
        else ShellBlock(b);

        float yStart = b.interior == 1
            ? DistrictPlan.GroundH + DistrictPlan.FloorH
            : DistrictPlan.GroundH;
        Facade(b, yStart);
        Roof(b);
    }

    // a shell: one solid mass, a shuttered shopfront, a sign, roof clutter. Nothing inside.
    static void ShellBlock(DistrictPlan.Block b)
    {
        MapKit.B(b.x0, b.x1, 0f, b.Height, b.z0, b.z1, b.style);

        float zF = b.Facade, inw = b.Inward;
        float zo = zF - inw * 0.06f;
        // stall riser, shutter down to the pavement, ribs so it reads as a roller shutter
        MapKit.B(b.x0 + 0.7f, b.x1 - 0.7f, 0f, 0.9f, zF, zo, Plaster, false);
        MapKit.B(b.x0 + 0.7f, b.x1 - 0.7f, 0.9f, 3.3f, zF, zo, Shutter, false);
        for (float x = b.x0 + 0.8f; x < b.x1 - 0.9f; x += 0.34f)
            MapKit.B(x, x + 0.11f, 0.9f, 3.3f, zF, zo - inw * 0.05f, ShutterRib, false);
        // the door, shut
        MapKit.B(b.CX - 1.1f, b.CX + 1.1f, 0f, 2.7f, zF, zo - inw * 0.08f, "Wood#4A3A28", false);
    }

    // a walk-in block: hollow ground floor with a lobby, two rooms and a stair, a first-floor room,
    // and a solid mass above that.
    static void WalkInBlock(DistrictPlan.Block b)
    {
        float g = DistrictPlan.GroundH, fh = DistrictPlan.FloorH, t = DistrictPlan.Wall;
        float zF = b.Facade, inw = b.Inward, zBack = b.Back;
        float cx = b.CX;
        float doorL = cx - DistrictPlan.DoorW * 0.5f, doorR = cx + DistrictPlan.DoorW * 0.5f;
        float dH = DistrictPlan.DoorH;

        // everything above the first floor is solid
        MapKit.B(b.x0, b.x1, g + fh, b.Height, b.z0, b.z1, b.style);

        // ---- ground floor walls. The facade is a sill, a glass band and a lintel, with the door
        // in the middle, so the shop reads as a shop from the street.
        MapKit.B(b.x0, doorL, 0f, 0.9f, zF, zF + inw * t, b.style);
        MapKit.B(doorR, b.x1, 0f, 0.9f, zF, zF + inw * t, b.style);
        MapKit.B(b.x0, doorL, 0.9f, dH, zF, zF + inw * t, GlassDark);
        MapKit.B(doorR, b.x1, 0.9f, dH, zF, zF + inw * t, GlassDark);
        MapKit.B(b.x0, b.x1, dH, g, zF, zF + inw * t, b.style);
        // side and back walls
        MapKit.B(b.x0, b.x0 + t, 0f, g, zF, zBack, b.style);
        MapKit.B(b.x1 - t, b.x1, 0f, g, zF, zBack, b.style);
        MapKit.B(b.x0, b.x1, 0f, g, zBack - inw * t, zBack, b.style);
        // a tiled floor over the sand slab
        MapKit.B(b.x0 + t, b.x1 - t, 0f, 0.02f, zF + inw * t, zBack - inw * t, Tile, false);

        // ---- partitions: a lobby 6.5 m deep in the middle, a room either side, a cross wall with a
        // gap where the stairs go
        float dLob = 7.6f;
        InteriorWallX(cx - 3.0f, cx - 2.6f, zF, inw, 0.2f, 2.0f, g);
        InteriorWallX(cx - 3.0f, cx - 2.6f, zF, inw, 3.4f, dLob, g);
        InteriorWallX(cx + 2.6f, cx + 3.0f, zF, inw, 0.2f, 2.0f, g);
        InteriorWallX(cx + 2.6f, cx + 3.0f, zF, inw, 3.4f, dLob, g);
        // lintels over the two room doorways
        MapKit.B(cx - 3.0f, cx - 2.6f, 2.2f, g, zF + inw * 2.0f, zF + inw * 3.4f, Plaster, false);
        MapKit.B(cx + 2.6f, cx + 3.0f, 2.2f, g, zF + inw * 2.0f, zF + inw * 3.4f, Plaster, false);
        // the cross wall, open where the stair begins
        MapKit.B(b.x0 + t, cx - 1.35f, 0f, g, zF + inw * dLob, zF + inw * (dLob + 0.3f), Plaster);
        MapKit.B(cx + 1.35f, b.x1 - t, 0f, g, zF + inw * dLob, zF + inw * (dLob + 0.3f), Plaster);

        // ---- the stair: twelve steps, 0.35 m each, well under the controller's 0.45 m step
        MapKit.Stairs(cx - 1.25f, cx + 1.25f, zF + inw * 8.0f, zF + inw * 13.0f, 0f, g, 12, Ceiling);

        // ---- first floor: slab with a hole over the stair, walls, window band, ceiling
        float fy = g + 0.25f, fyTop = g + fh - 0.25f;
        float dS0 = 8.0f, dS1 = 13.0f;
        MapKit.B(b.x0 + t, b.x1 - t, g, fy, zF + inw * t, zF + inw * dS0, Kerb);
        MapKit.B(b.x0 + t, cx - 1.25f, g, fy, zF + inw * dS0, zF + inw * dS1, Kerb);
        MapKit.B(cx + 1.25f, b.x1 - t, g, fy, zF + inw * dS0, zF + inw * dS1, Kerb);
        MapKit.B(b.x0 + t, b.x1 - t, g, fy, zF + inw * dS1, zBack - inw * t, Kerb);
        // walls: one solid band, with a window per bay proud of it, so the first floor reads as
        // windows rather than a ribbon of glass
        MapKit.B(b.x0, b.x1, fy, fyTop, zF, zF + inw * t, b.style);
        int fBays = Mathf.Max(1, Mathf.FloorToInt((b.x1 - b.x0) / 3.3f));
        float fw = (b.x1 - b.x0) / fBays;
        for (int i = 0; i < fBays; i++)
            MapKit.B(b.x0 + fw * i + 0.5f, b.x0 + fw * (i + 1) - 0.5f, fy + 0.9f, fy + 2.2f,
                     zF, zF - inw * 0.06f, GlassDark, false);
        MapKit.B(b.x0, b.x0 + t, fy, fyTop, zF, zBack, b.style);
        MapKit.B(b.x1 - t, b.x1, fy, fyTop, zF, zBack, b.style);
        MapKit.B(b.x0, b.x1, fy, fyTop, zBack - inw * t, zBack, b.style);
        MapKit.B(b.x0, b.x1, fyTop, fyTop + 0.25f, zF, zBack, Ceiling, false);
        // a handrail up the stair, and the first-floor floor finish
        MapKit.B(cx + 1.25f, cx + 1.32f, 0.9f, g + 0.9f, zF + inw * 8.2f, zF + inw * 12.8f, Steel, false);
        // the floor finish follows the slab, hole included: one sheet across the stairwell would cap
        // the stair with tile and the player would climb through it
        MapKit.B(b.x0 + t, b.x1 - t, fy, fy + 0.02f, zF + inw * t, zF + inw * dS0, Tile, false);
        MapKit.B(b.x0 + t, cx - 1.25f, fy, fy + 0.02f, zF + inw * dS0, zF + inw * dS1, Tile, false);
        MapKit.B(cx + 1.25f, b.x1 - t, fy, fy + 0.02f, zF + inw * dS0, zF + inw * dS1, Tile, false);
        MapKit.B(b.x0 + t, b.x1 - t, fy, fy + 0.02f, zF + inw * dS1, zBack - inw * t, Tile, false);

        // the flat itself: landing, living room, kitchen, two bedrooms, four doors
        Flat(b, fy, fyTop, cx, zF, inw, zBack, t);

        // ---- furniture inside, so the rooms are rooms and not empty boxes
        float roomAz = zF + inw * 3.6f;
        MapKit.B(b.x0 + t + 1.0f, b.x0 + t + 4.0f, 0f, 0.75f, roomAz - 1.0f, roomAz + 1.0f, "Wood#5A4028");      // west room table
        MapKit.B(cx + 3.2f, b.x1 - t - 0.8f, 0f, 0.6f, roomAz - 1.2f, roomAz + 1.2f, "Wood#5A4028");             // east room counter
        MapKit.B(cx - 2.4f, cx - 1.0f, 0f, 1.05f, zF + inw * 5.6f, zF + inw * 6.4f, "Wood#5A4028");              // lobby desk
        MapKit.B(cx + 0.9f, cx + 2.3f, 0f, 0.95f, zF + inw * 9.0f, zF + inw * 10.2f, Steel);                      // workshop bench

        // ---- light inside: a warm lamp per room, a strip on the ceiling, and one tube that flickers
        MapKit.Point(new Vector3(cx, 3.5f, zF + inw * 3.4f), 9f, 1.5f, new Color(1f, 0.86f, 0.66f));
        MapKit.B(cx - 1.0f, cx + 1.0f, g - 0.18f, g - 0.1f, zF + inw * 3.0f, zF + inw * 3.3f, Bulb, false);
        MapKit.Point(new Vector3((b.x0 + t + cx - 3f) * 0.5f, 3.2f, roomAz), 7f, 1.1f, new Color(1f, 0.88f, 0.7f));
        MapKit.B((b.x0 + t + cx - 3f) * 0.5f - 0.7f, (b.x0 + t + cx - 3f) * 0.5f + 0.7f, g - 0.18f, g - 0.1f, roomAz - 0.12f, roomAz + 0.12f, Bulb, false);
        MapKit.Point(new Vector3((cx + 3f + b.x1 - t) * 0.5f, 3.2f, roomAz), 7f, 1.1f, new Color(1f, 0.88f, 0.7f));
        MapKit.B((cx + 3f + b.x1 - t) * 0.5f - 0.7f, (cx + 3f + b.x1 - t) * 0.5f + 0.7f, g - 0.18f, g - 0.1f, roomAz - 0.12f, roomAz + 0.12f, Bulb, false);
        MapKit.Point(new Vector3(cx, 6.4f, zF + inw * 4.6f), 8f, 1.2f, new Color(1f, 0.86f, 0.68f));
        var tube = MapKit.Point(new Vector3(cx + 1.4f, 3.4f, zF + inw * 6.4f), 6f, 1.0f, new Color(0.92f, 0.97f, 1f));
        MapKit.Flicker.Add(tube);

        // ---- the doors: the front one, and one into each ground-floor room
        Door(doorL, zF + inw * 0.12f, 0f, DistrictPlan.DoorW, dH, -96f * inw);
        Door(cx - 2.8f, zF + inw * 2.0f, -90f * inw, 1.4f, 2.2f, 80f * inw);
        Door(cx + 2.8f, zF + inw * 3.4f, 90f * inw, 1.4f, 2.2f, -80f * inw);
    }

    // ---------------------------------------------------------------- the flat upstairs
    // The first floor of a walk-in is a real flat, not one open room. The stair arrives in a landing
    // corridor across the back; a living room and a kitchen sit either side of the stairwell, and each
    // of those leads through a door to a bedroom over the shop. Every room is big enough to fight in
    // and is entered through a doorway, so the squad's route upstairs has corners to hold and a
    // doorway to be held at.
    static void Flat(DistrictPlan.Block b, float fy, float fyTop, float cx, float zF, float inw, float zBack, float t)
    {
        float h = fyTop - fy;                       // 2.7 m of headroom
        const float dw = 1.0f, dh = 2.1f;           // doorway width and height
        const float dA = 8.0f, dB = 13.0f;          // the stairwell runs between these two depths
        float wIn0 = b.x0 + t, wIn1 = b.x1 - t;     // inner faces of the side walls
        float xw0 = cx - 1.25f, xw1 = cx + 1.25f;   // the stairwell opening

        // the wall down the middle, between the two bedrooms
        MapKit.B(cx - 0.1f, cx + 0.1f, fy, fy + h, zF + inw * t, zF + inw * dA, Plaster);

        // the stairwell shaft: two walls, or the living rooms open onto a four metre drop
        MapKit.B(cx - 1.25f, cx - 1.05f, fy, fy + h, zF + inw * dA, zF + inw * dB, Plaster);
        MapKit.B(cx + 1.05f, cx + 1.25f, fy, fy + h, zF + inw * dA, zF + inw * dB, Plaster);

        // the cross walls either side of the stairwell: bedrooms behind, living rooms in front
        FlatWall(wIn0, xw0, dA, cx - 6.0f, dw, dh, fy, h, zF, inw);
        FlatWall(xw1, wIn1, dA, cx + 6.0f, dw, dh, fy, h, zF, inw);
        // and the landing wall at the back of the stairwell
        FlatWall(wIn0, xw0, dB, cx - 6.0f, dw, dh, fy, h, zF, inw);
        FlatWall(xw1, wIn1, dB, cx + 6.0f, dw, dh, fy, h, zF, inw);

        // a stub wall in each room, so no room is one long sightline from its door to the far wall:
        // four open boxes with a table in them are not places to fight from
        MapKit.B(cx - 4.1f, cx - 0.1f, fy, fy + h, zF + inw * 4.5f, zF + inw * 4.7f, Plaster);
        MapKit.B(cx + 0.1f, cx + 4.1f, fy, fy + h, zF + inw * 4.5f, zF + inw * 4.7f, Plaster);
        MapKit.B(wIn0, wIn0 + 3.4f, fy, fy + h, zF + inw * 10.7f, zF + inw * 10.9f, Plaster);
        MapKit.B(wIn1 - 3.0f, wIn1, fy, fy + h, zF + inw * 10.7f, zF + inw * 10.9f, Plaster);

        // four doors, hinged on the near jamb, each swinging into the room behind it
        Door(cx - 6.0f, zF + inw * (dA - 0.1f), 0f, dw, dh, -92f * inw, fy);
        Door(cx + 6.0f, zF + inw * (dA - 0.1f), 0f, dw, dh, -92f * inw, fy);
        Door(cx - 6.0f, zF + inw * (dB - 0.1f), 0f, dw, dh, -92f * inw, fy);
        Door(cx + 6.0f, zF + inw * (dB - 0.1f), 0f, dw, dh, -92f * inw, fy);

        // ---- furnished, because furniture is what makes a room a place to fight from
        // west bedroom: bed, wardrobe, dresser
        MapKit.B(wIn0 + 1.0f, wIn0 + 3.2f, fy, fy + 0.55f, zF + inw * 5.6f, zF + inw * 7.2f, "Wood#5A4028");
        MapKit.B(wIn0 + 0.4f, wIn0 + 1.4f, fy, fy + 2.0f, zF + inw * 0.9f, zF + inw * 1.7f, "Wood#3A2E22");
        MapKit.B(cx - 4.2f, cx - 2.4f, fy, fy + 0.85f, zF + inw * 6.4f, zF + inw * 7.4f, "Wood#5A4028");
        // east bedroom
        MapKit.B(wIn1 - 3.2f, wIn1 - 1.0f, fy, fy + 0.55f, zF + inw * 5.6f, zF + inw * 7.2f, "Wood#5A4028");
        MapKit.B(wIn1 - 1.4f, wIn1 - 0.4f, fy, fy + 2.0f, zF + inw * 0.9f, zF + inw * 1.7f, "Wood#3A2E22");
        MapKit.B(cx + 2.4f, cx + 4.2f, fy, fy + 0.85f, zF + inw * 6.4f, zF + inw * 7.4f, "Wood#5A4028");
        // the west living room: a sofa, a shelf against the outer wall, a table
        MapKit.B(wIn0 + 0.8f, wIn0 + 3.2f, fy, fy + 0.75f, zF + inw * 9.2f, zF + inw * 10.4f, "Wood#4A3A28");
        MapKit.B(wIn0 + 0.4f, wIn0 + 0.8f, fy, fy + 1.9f, zF + inw * 11.2f, zF + inw * 12.8f, "Wood#3A2E22");
        MapKit.B(cx - 4.6f, cx - 3.0f, fy, fy + 0.7f, zF + inw * 10.6f, zF + inw * 11.8f, "Wood#5A4028");
        // the east kitchen: a counter run, a fridge, a table
        MapKit.B(xw1 + 0.6f, xw1 + 3.8f, fy, fy + 0.9f, zF + inw * 8.4f, zF + inw * 9.1f, "Metal#8A8F94");
        MapKit.B(wIn1 - 1.2f, wIn1 - 0.4f, fy, fy + 1.85f, zF + inw * 9.4f, zF + inw * 10.2f, "Metal#B8BEC4");
        MapKit.B(cx + 3.0f, cx + 4.4f, fy, fy + 0.72f, zF + inw * 11.4f, zF + inw * 12.4f, "Wood#5A4028");
        // the landing: a shoe cabinet, so the corridor is not a bare tube
        MapKit.B(cx - 3.8f, cx - 2.6f, fy, fy + 1.0f, zF + inw * 14.2f, zF + inw * 14.8f, "Wood#3A2E22");

        // ---- light: one lamp on the landing, one over the front rooms, and the tubes themselves
        MapKit.Point(new Vector3(cx, fy + 2.1f, zF + inw * 14.0f), 7f, 1.1f, new Color(1f, 0.86f, 0.68f));
        MapKit.B(cx - 0.9f, cx + 0.9f, fyTop - 0.16f, fyTop - 0.09f, zF + inw * 13.9f, zF + inw * 14.1f, Bulb, false);
        MapKit.Point(new Vector3(cx, fy + 2.1f, zF + inw * 4.2f), 10f, 1.2f, new Color(1f, 0.86f, 0.68f));
        MapKit.B(cx - 1.2f, cx + 1.2f, fyTop - 0.16f, fyTop - 0.09f, zF + inw * 4.1f, zF + inw * 4.3f, Bulb, false);
    }

    // a wall across the building at depth d, with a doorway in it, and a lintel over the opening
    static void FlatWall(float xa, float xb, float d, float dx0, float dw, float dh, float fy, float h, float zF, float inw)
    {
        float z0 = zF + inw * (d - 0.1f), z1 = zF + inw * (d + 0.1f);
        if (dx0 > xa + 0.05f) MapKit.B(xa, Mathf.Min(dx0, xb), fy, fy + h, z0, z1, Plaster);
        if (dx0 + dw < xb - 0.05f) MapKit.B(Mathf.Max(dx0 + dw, xa), xb, fy, fy + h, z0, z1, Plaster);
        MapKit.B(dx0, dx0 + dw, fy + dh, fy + h, z0, z1, Plaster, false);
    }

    static void InteriorWallX(float xa, float xb, float zF, float inw, float d0, float d1, float h)
    {
        MapKit.B(xa, xb, 0f, h, zF + inw * d0, zF + inw * d1, Plaster);
    }

    // window bands, balconies, AC units, the shop sign
    static void Facade(DistrictPlan.Block b, float yStart)
    {
        float zF = b.Facade, inw = b.Inward;
        float zo = zF - inw * 0.06f;
        int bays = Mathf.Max(1, Mathf.FloorToInt(b.Width / 3.3f));
        float bw = b.Width / bays;

        for (float y = yStart; y + 1.6f < b.Height - 0.5f; y += DistrictPlan.FloorH)
        {
            for (int i = 0; i < bays; i++)
            {
                float wx = b.x0 + bw * i + bw * 0.5f;
                float ww = Mathf.Min(1.9f, bw * 0.6f);
                MapKit.B(wx - ww * 0.5f, wx + ww * 0.5f, y + 0.75f, y + 2.1f, zo, zo - inw * 0.06f, GlassDark, false);
                MapKit.B(wx - ww * 0.5f - 0.12f, wx + ww * 0.5f + 0.12f, y + 0.62f, y + 0.75f, zo, zo - inw * 0.24f, Kerb, false);
                if (((i * 3 + (int)y) & 3) == 0)
                    MapKit.B(wx + ww * 0.5f, wx + ww * 0.5f + 0.72f, y + 0.95f, y + 1.55f, zo, zo - inw * 0.52f, Steel, false);
            }
            // the slab line between floors
            MapKit.B(b.x0 - 0.07f, b.x1 + 0.07f, y - 0.14f, y, zo, zo - inw * 0.2f, Kerb, false);
            // a balcony on every other floor, over one half of the block
            if (((int)(y / DistrictPlan.FloorH)) % 2 == 0)
            {
                float bx0 = b.x0 + b.Width * 0.1f, bx1 = b.x0 + b.Width * 0.52f;
                MapKit.B(bx0, bx1, y + 0.86f, y + 0.98f, zo, zo - inw * 1.2f, Kerb, false);
                MapKit.B(bx0, bx1, y + 0.98f, y + 1.9f, zo - inw * 1.12f, zo - inw * 1.2f, "Metal#7A7F82", false);
                MapKit.B(bx0, bx0 + 0.1f, y + 0.98f, y + 1.9f, zo, zo - inw * 1.2f, "Metal#7A7F82", false);
                MapKit.B(bx1 - 0.1f, bx1, y + 0.98f, y + 1.9f, zo, zo - inw * 1.2f, "Metal#7A7F82", false);
            }
        }

        // the shop sign over the door, on its own board, with a lamp under it
        float sx = b.CX;
        MapKit.B(sx - 2.0f, sx + 2.0f, 3.4f, 4.3f, zo, zo - inw * 0.14f, "Dark#20211F", false);
        Sign(b.sign, sx, 3.85f, zo - inw * 0.2f, 3.6f, 0.74f, b.South ? 180f : 0f);
        MapKit.Point(new Vector3(sx, 3.2f, zF - inw * 1.1f), 7f, 0.9f, new Color(1f, 0.82f, 0.58f));

        // A big board on the wall above the shop. The reference street is covered in them, and a bare
        // facade is what makes a block read as a box instead of a street: it goes on the taller blocks
        // only, over the shop sign, on a dark frame with one lamp under it.
        if (b.Height >= DistrictPlan.FloorH * 4f && b.Width >= 7f)
        {
            float by = Mathf.Min(b.Height - 2.4f, 4.5f + DistrictPlan.FloorH * 1.15f);
            float bwd = Mathf.Min(b.Width - 1.4f, 9.5f);
            MapKit.B(b.CX - bwd * 0.5f - 0.16f, b.CX + bwd * 0.5f + 0.16f, by - 1.5f, by + 1.5f, zo, zo - inw * 0.10f, "Dark#141513", false);
            Sign(BigAdTex(b), b.CX, by, zo - inw * 0.16f, bwd, 2.7f, b.South ? 180f : 0f);
            MapKit.Point(new Vector3(b.CX, by - 1.9f, zF - inw * 1.35f), 9f, 0.7f, new Color(0.86f, 0.90f, 1f));
        }

        // an awning over half of the shopfronts
        if ((((int)b.x0 + b.floors) & 1) == 0)
            MapKit.Box(new Vector3(sx, 3.18f, zF - inw * 0.85f), new Vector3(5.2f, 0.07f, 1.8f), "Plaster#B03A2E",
                Quaternion.Euler(-inw * 13f, 0f, 0f), false);
    }

    static void Roof(DistrictPlan.Block b)
    {
        float H = b.Height;
        // a generator on one roof in three. It is a positional loop and not another flat bed, so the
        // street changes as he walks under it and a wall between them is audible
        if ((((int)b.x0 + (int)b.z0) % 3) == 0)
            Ambience.AddLoop("amb_generator", new Vector3(b.CX, H + 0.7f, (b.z0 + b.z1) * 0.5f), 0.26f, 26f);
        float zA = Mathf.Min(b.z0, b.z1), zB = Mathf.Max(b.z0, b.z1);
        // parapet, four strips
        MapKit.B(b.x0, b.x1, H, H + 0.75f, zA, zA + 0.3f, Kerb, false);
        MapKit.B(b.x0, b.x1, H, H + 0.75f, zB - 0.3f, zB, Kerb, false);
        MapKit.B(b.x0, b.x0 + 0.3f, H, H + 0.75f, zA, zB, Kerb, false);
        MapKit.B(b.x1 - 0.3f, b.x1, H, H + 0.75f, zA, zB, Kerb, false);
        // water tanks, a dish, and on the walk-in blocks the stair bulkhead
        int n = 2 + (b.floors + b.id.Length) % 3;
        for (int i = 0; i < n; i++)
        {
            float tx = b.x0 + 2.0f + i * 2.9f;
            if (tx > b.x1 - 2.0f) break;
            MapKit.B(tx - 0.62f, tx + 0.62f, H, H + 1.25f, zA + 2.6f, zA + 3.85f, "Metal#3B3F42", false);
            MapKit.B(tx - 0.5f, tx + 0.5f, H + 1.25f, H + 1.32f, zA + 2.7f, zA + 3.75f, "Dark#1E1F20", false);
        }
        MapKit.B(b.x0 + b.Width * 0.62f, b.x0 + b.Width * 0.62f + 1.1f, H + 0.9f, H + 1.05f, zA + 5.2f, zA + 6.1f, "Plaster#B8B2A6", false);
        if (b.interior == 1)
            MapKit.B(b.x0 + b.Width * 0.4f, b.x0 + b.Width * 0.4f + 2.6f, H, H + 2.4f, zB - 3.2f, zB - 0.4f, b.style, false);
    }

    // ---------------------------------------------------------------- signs
    static Material SignMat(string tex)
    {
        if (signMats == null) signMats = new Dictionary<string, Material>();
        Material m;
        if (signMats.TryGetValue(tex, out m)) return m;
        var t = Resources.Load<Texture2D>("Signs/" + tex);
        var sh = Shader.Find("Standard");
        if (sh == null) sh = Shader.Find("Sprites/Default");
        m = new Material(sh);
        if (t != null)
        {
            m.mainTexture = t;
            m.SetTexture("_EmissionMap", t);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", new Color(0.5f, 0.45f, 0.36f));
            m.SetFloat("_Glossiness", 0.08f);
        }
        else m.color = new Color(0.16f, 0.45f, 0.28f);
        signMats[tex] = m;
        return m;
    }

    // the big boards share the sign art, picked from where the block stands so the street does not
    // repeat the same picture down its length
    static readonly string[] Ads = { "sign_01", "sign_02", "sign_03", "sign_04", "sign_05" };
    static string BigAdTex(DistrictPlan.Block b)
    {
        int i = Mathf.Abs((int)(b.x0 * 7f + b.z0 * 3f)) % Ads.Length;
        return Ads[i];
    }

    static void Sign(string tex, float x, float y, float z, float w, float h, float yaw)
    {
        var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
        q.name = "Sign_" + tex;
        q.transform.SetParent(MapKit.Root, false);
        q.transform.position = new Vector3(x, y, z);
        q.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        q.transform.localScale = new Vector3(w, h, 1f);
        var col = q.GetComponent<Collider>();
        if (col != null) Object.Destroy(col);
        var r = q.GetComponent<MeshRenderer>();
        if (r != null) r.sharedMaterial = SignMat(tex);
    }

    // ---------------------------------------------------------------- doors
    static void Door(float hx, float hz, float yaw, float width, float height, float open, float y0 = 0f)
    {
        var pivot = new GameObject("DoorPivot");
        pivot.transform.SetParent(MapKit.Root, false);
        pivot.transform.position = new Vector3(hx, y0, hz);
        pivot.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

        var leaf = GameObject.CreatePrimitive(PrimitiveType.Cube);
        leaf.name = "DoorLeaf";
        leaf.transform.SetParent(pivot.transform, false);
        leaf.transform.localPosition = new Vector3(width * 0.5f, height * 0.5f, 0f);
        leaf.transform.localScale = new Vector3(width, height, 0.09f);
        var r = leaf.GetComponent<Renderer>();
        var m = Resources.Load<Material>("FpsMats/Wood");
        if (m != null && r != null) r.sharedMaterial = m;

        var d = pivot.AddComponent<DistrictDoor>();
        d.openAngle = open;
    }

    // ---------------------------------------------------------------- palms and lamps
    static void Palms()
    {
        for (float x = DistrictPlan.MinX + 6f; x < DistrictPlan.MaxX; x += 13f)
        {
            if (InGap(x)) continue;
            Palm(x, 0f);
        }
        Palm(19f, -15.6f);
        Palm(-28f, 11.3f);
        Palm(52f, 11.3f);
        Palm(-58f, -11.3f);
    }

    static bool InGap(float x)
    {
        for (int i = 0; i < DistrictPlan.Crossings.Length; i++)
            if (Mathf.Abs(x - DistrictPlan.Crossings[i]) < 3.8f) return true;
        return x > DistrictPlan.CrossX0 - 2f && x < DistrictPlan.CrossX1 + 2f;
    }

    static void Palm(float x, float z)
    {
        MapKit.B(x - 0.34f, x + 0.34f, 0f, 0.3f, z - 0.34f, z + 0.34f, Soil);
        MapKit.Column(x, z, 5.2f, 0.17f, Trunk);
        for (int i = 0; i < 7; i++)
        {
            float a = i * (360f / 7f);
            var q = Quaternion.Euler(0f, a, -18f);
            MapKit.Box(new Vector3(x, 5.35f, z) + q * new Vector3(1.45f, 0f, 0f), new Vector3(3.0f, 0.1f, 0.6f), Leaf, q, false);
        }
        MapKit.B(x - 0.3f, x + 0.3f, 5.1f, 5.5f, z - 0.3f, z + 0.3f, "Dark#2A2418", false);
    }

    static void Lamps()
    {
        int k = 0;
        for (float x = DistrictPlan.MinX + 9f; x < DistrictPlan.MaxX; x += 17f)
        {
            float side = (k % 2 == 0) ? -1f : 1f;
            float z = side * (DistrictPlan.CarriageEdge + 1.5f);
            MapKit.Lamp(x, z);
            if (k % 3 == 0)
                MapKit.Point(new Vector3(x, 6.0f, z), 17f, 1.15f, new Color(1f, 0.84f, 0.62f));
            k++;
        }
        // the side street gets two, so it does not read as a hole
        MapKit.Lamp(DistrictPlan.CrossX0 + 3f, 20f);
        MapKit.Lamp(DistrictPlan.CrossX1 - 3f, -20f);
    }

    // ---------------------------------------------------------------- street furniture
    static void Furniture()
    {
        // parked cars along both kerbs
        MapKit.Car(-66f, -8.1f, 0f, "Plaster#2E4A6B");
        MapKit.Car(-58f, -8.1f, 0f, "Plaster#7A2E22");
        MapKit.Car(-20f, -8.1f, 0f, "Plaster#3A3A3A");
        MapKit.Car(4f, -8.1f, 0f, "Plaster#5E6B2E");
        MapKit.Car(50f, -8.1f, 0f, "Plaster#2E4A6B");
        MapKit.Car(-40f, 8.1f, 180f, "Plaster#3A3A3A");
        MapKit.Car(-12f, 8.1f, 180f, "Plaster#7A2E22");
        MapKit.Car(12f, 8.1f, 180f, "Plaster#5E6B2E");
        MapKit.Car(56f, 8.1f, 180f, "Plaster#2E4A6B");

        // the kiosk on the south pavement: a box, an awning, a sign, a light
        MapKit.B(-15.4f, -12.9f, 0f, 2.5f, 10.0f, 11.5f, "Plaster#CFE0D6");
        MapKit.B(-15.8f, -12.5f, 2.5f, 2.65f, 9.6f, 11.9f, Kerb, false);
        Sign("sign_10", -14.15f, 2.05f, 9.96f, 2.2f, 0.5f, 180f);
        MapKit.Point(new Vector3(-14.1f, 2.2f, 9.2f), 6f, 0.9f, new Color(1f, 0.84f, 0.6f));

        // bins, crates, tyres, a barrier or two: the street is used, not swept
        for (int i = 0; i < 9; i++)
        {
            float x = -70f + i * 17f;
            float side = (i % 2 == 0) ? 1f : -1f;
            MapKit.B(x - 0.32f, x + 0.32f, 0f, 0.95f, side * 10.4f - 0.32f, side * 10.4f + 0.32f, Steel);
        }
        for (int i = 0; i < 5; i++) MapKit.Crate(-33f + i * 1.6f, 10.6f, 0.45f);
        MapKit.Barrels(44f, 10.4f, 4);
        MapKit.Barrier(20f, 22.4f, 10.6f, 11.1f);
        MapKit.Barrier(-46f, -43.6f, -11.1f, -10.6f);
    }

    // ---------------------------------------------------------------- the sand yard
    static void Yard()
    {
        float x0 = DistrictPlan.YardX0, x1 = DistrictPlan.YardX1;
        MapKit.B(x0, x1, 0f, 0.07f, -DistrictPlan.WalkEdge, -27.9f, Sand);
        // a corrugated shed at the back of the yard
        MapKit.B(x0 + 1f, x1 - 1f, 0f, 3.6f, -26.6f, -20.4f, "Metal#8A8F93");
        MapKit.B(x0 + 0.7f, x1 - 0.7f, 3.6f, 3.85f, -26.9f, -20.1f, "Metal#5F6468", false);
        for (float x = x0 + 1.2f; x < x1 - 1.2f; x += 0.6f)
            MapKit.B(x, x + 0.2f, 0.2f, 3.5f, -26.6f, -26.45f, "Metal#6E7478", false);
        // the frontage fence, with the gate left open
        MapKit.Fence(x0, x0 + 4.2f, -DistrictPlan.WalkEdge - 0.1f);
        MapKit.Fence(x1 - 2.4f, x1, -DistrictPlan.WalkEdge - 0.1f);
        // a truck backed in, tyres, pallets, barrels
        MapKit.Truck(x0 + 5.4f, -16.5f, 90f, "Plaster#3E5A6B");
        for (int i = 0; i < 3; i++) MapKit.B(x0 + 1.4f, x0 + 2.6f, i * 0.34f, (i + 1) * 0.34f, -19.6f + i * 0.05f, -18.4f + i * 0.05f, "Dark#26262A");
        MapKit.Pallet(x0 + 7.4f, -22.6f);
        MapKit.Pallet(x0 + 7.4f, -23.6f);
        MapKit.Barrels(x1 - 2.2f, -22.5f, 4, false);
        MapKit.Crate(x0 + 2.4f, -23.2f, 0.6f);
    }

    // ---------------------------------------------------------------- minimap and navigation
    static void Minimap()
    {
        MapKit.MR(DistrictPlan.MinX, DistrictPlan.MaxX, -DistrictPlan.WalkEdge, DistrictPlan.WalkEdge, 1, "STREET");
        MapKit.MR(DistrictPlan.CrossX0, DistrictPlan.CrossX1, -30f, 30f, 1, "SIDE STREET");
        MapKit.MR(DistrictPlan.YardX0, DistrictPlan.YardX1, -27.9f, -DistrictPlan.WalkEdge, 1, "YARD");
        for (int i = 0; i < DistrictPlan.Blocks.Length; i++)
        {
            var b = DistrictPlan.Blocks[i];
            MapKit.MR(b.x0, b.x1, b.z0, b.z1, 0, "BLOCKS");
        }
    }

    static void Nodes()
    {
        // the street itself, at five metres: the squad needs nodes on the pavement and the road
        MapKit.Grid(DistrictPlan.MinX + 2f, DistrictPlan.MaxX - 2f, -DistrictPlan.WalkEdge + 1.2f, DistrictPlan.WalkEdge - 1.2f, 5f);
        // the side street
        MapKit.GridAdd(DistrictPlan.CrossX0 + 3f, DistrictPlan.CrossX1 - 3f, -28f, 28f, 5f, 0.1f);
        // the yard
        MapKit.GridAdd(DistrictPlan.YardX0 + 1f, DistrictPlan.YardX1 - 1f, -26f, -13.5f, 3f, 0.1f);
        // and inside every walk-in block, at 2.2 m, or the squad stands at the door
        for (int i = 0; i < DistrictPlan.Blocks.Length; i++)
        {
            var b = DistrictPlan.Blocks[i];
            if (b.interior != 1) continue;
            float zA = Mathf.Min(b.z0, b.z1) + 1.0f, zB = Mathf.Max(b.z0, b.z1) - 1.0f;
            MapKit.GridAdd(b.x0 + 1.0f, b.x1 - 1.0f, zA, zB, 2.2f, 0.1f);

            // the flat above, at three metres: coarse enough that the pathing graph stays small (the
            // squad solves every pair of nodes), fine enough for rooms this size
            float fy = DistrictPlan.GroundH + 0.35f;
            MapKit.GridAdd(b.x0 + 1.2f, b.x1 - 1.2f, zA + 0.4f, zB - 0.4f, 3.0f, fy);

            // and a chain of nodes up the stair itself. The squad paths by line of sight between
            // nodes, so without these the flat is a room nobody can reach.
            float zF = b.Facade, inw = b.Inward, cx = b.CX;
            for (int s = 0; s < 12; s += 2)
            {
                float d = 8.0f + (s + 1) * (5.0f / 12f);
                float y = DistrictPlan.GroundH * (s + 1) / 12f + 0.1f;
                MapKit.GridAdd(cx - 1.0f, cx + 1.0f, zF + inw * (d - 0.2f), zF + inw * (d + 0.2f), 2.0f, y);
            }
        }
    }
}
