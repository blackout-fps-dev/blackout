using System.Collections.Generic;
using UnityEngine;

// "الحي" (the neighbourhood): one street and one building, built at run time out of MapKit
// primitives. Nothing here is imported: every wall, sill, step and barricade line is a box placed by
// this file, which is why the lanes and the ways in can be defined next to the geometry they belong to.
//
// The building is the thing being held, so the four ways in are the four things that can be sealed:
// the front door, the two street windows and the back door off the alley. Every lane ends at one of
// them, and Lane.breach is the point the barricade for that way in sits on.
public static class HayyMap
{
    // Marks the colliders that are really floor: the defence building's own slabs and its internal
    // stairs. Everything else in the scene, including the Egyptian street block's decorations, is
    // not floor, and HayyGame.GroundAt only trusts what carries this.
    public class HayyFloor : MonoBehaviour { }

    // The three points a man walks inside the building, one list per floor. No graph: a man inside
    // belongs to one floor and only ever walks that floor's points. Floor 0 is the ground floor, 1 and
    // 2 the storeys above it.
    // The upper floors are cut in two by a wall at z=0 whose only opening is the doorway at x 20..21.5,
    // so a man changing rooms has to walk through it. Each upper floor's middle point sits in that
    // doorway: with no NavMesh a straight line between the rooms would jam him against the wall.
    public static readonly Vector3[][] InteriorPoints =
    {
        new[] { new Vector3(16f, 0.1f, -8f), new Vector3(17f, 0.1f, 6f), new Vector3(27f, 0.1f, -5f) },
        new[] { new Vector3(16f, 0.1f, -8f), new Vector3(20.75f, 0.1f, 0f), new Vector3(27f, 0.1f, 5f) },
        new[] { new Vector3(17f, 0.1f, 8f), new Vector3(20.75f, 0.1f, 0f), new Vector3(27f, 0.1f, -5f) },
    };

    public static float FloorY(int floor) { return floor <= 0 ? 0.02f : FloorH * floor; }

    // The colliders a MapKit box creates are one child of the map root each, so counting the root's
    // children before and after a group of boxes marks exactly that group.
    static int Mark() { return MapKit.Root != null ? MapKit.Root.childCount : 0; }

    static void MarkSince(int before)
    {
        if (MapKit.Root == null) return;
        for (int i = before; i < MapKit.Root.childCount; i++)
            MapKit.Root.GetChild(i).gameObject.AddComponent<HayyFloor>();
    }

    // A floor with a stair well in it: four slabs around the opening, so a man on the floor above
    // still has something under him everywhere except the well itself.
    static void SlabHole(float x0, float x1, float z0, float z1, float top, float thick,
                         float hx0, float hx1, float hz0, float hz1, string key)
    {
        MapKit.Slab(x0, hx0, z0, z1, key, top, thick);
        MapKit.Slab(hx1, x1, z0, z1, key, top, thick);
        MapKit.Slab(hx0, hx1, z0, hz0, key, top, thick);
        MapKit.Slab(hx0, hx1, hz1, z1, key, top, thick);
    }

    public const float FrontX = 12f;    // the building's street face
    public const float BackX = 30f;     // its back face
    public const float HalfZ = 14f;     // depth: z -14 .. 14
    public const float FloorH = 3.4f;   // one storey
    public const float RoofY = 10.2f;   // three storeys and the roof

    public static readonly Vector3 PlayerStart = new Vector3(17.8f, 0.1f, 0f);   // close enough to the door
                                                                                  // to see the street through it
    public const float PlayerYaw = 268f;   // looking down the room at the front door

    public class Lane
    {
        public string key;          // the barricade this lane has to get through
        public Vector3[] path;      // spawn point, then the points walked in order
        public Vector3 breach;      // the barricade plane
        public Vector3 inside;      // first point past the breach
        public string label;
    }

    public static readonly List<Lane> Lanes = new List<Lane>();

    static Transform props;     // where the city pack's street furniture goes, when the pack is there

    // Where each barricade stands, and how big it is: the game seals these with planks.
    public static readonly Dictionary<string, Vector3> BreachPos = new Dictionary<string, Vector3>();
    public static readonly Dictionary<string, Vector3> BreachSize = new Dictionary<string, Vector3>();

    static void Breach(string key, Vector3 pos, Vector3 size)
    {
        BreachPos[key] = pos;
        BreachSize[key] = size;
    }

    public static void Build()
    {
        MapKit.Begin("HAYY");
        Lanes.Clear();

        Street();
        Building();
        Detail();
        Alley();
        LanesSet();

        MapKit.End();
        Debug.Log("HAYY map: lanes=" + Lanes.Count + " breaches=" + BreachPos.Count);
    }

    // ------------------------------------------------------------------ the street
    static void Street()
    {
        // the road itself, then the two pavements either side of it. The street block brings its own
        // ground, road, kerbs and pavements, so those slabs step out of the way when it is there.
        if (!HayyEgypt.Present)
        {
            MapKit.Slab(-16f, 8f, -64f, 64f, "Asphalt", 0f, 0.4f);
            MapKit.B(8f, 12f, 0f, 0.18f, -64f, 64f, "Concrete");
            MapKit.B(-20f, -16f, 0f, 0.18f, -64f, 64f, "Concrete");
        }
        // the far side of the street, so the world does not end at the pavement
        Neighbours();

        // cover in the street: what the player can duck behind if he steps outside
        if (HayyEgypt.Present)
        {
            // the block's road is 9 m wide, x 0..9, with its pavements at 9..12 and -3..0
            MapKit.Car(6.6f, -22f, 88f, "Car1");
            MapKit.Car(1.4f, 26f, 95f, "Car3");
            MapKit.Car(3.2f, 44f, 180f, "Car2");
            MapKit.Barrier(0.4f, 8.6f, 38.6f, 39.2f);
            MapKit.Barrier(0.4f, 8.6f, -41.2f, -40.6f);
        }
        else
        {
            MapKit.Car(-6f, -22f, 88f, "Car1");
            MapKit.Car(-2f, 26f, 95f, "Car3");
            MapKit.Car(-9f, 44f, 180f, "Car2");
            MapKit.Barrier(-10f, -3f, 8f, 8.6f);
            MapKit.Barrier(-10f, -3f, -34f, -33.4f);
        }
        // cover in the road: the pack's dumpsters when it is there, plain containers when it is not
        if (props != null)
        {
            HayyCity.Prop(props, "dumpster", new Vector3(1f, 0f, -12f), 22f, 1.25f);
            HayyCity.Prop(props, "dumpster", new Vector3(1f, 0f, 36f), 205f, 1.25f);
        }
        else
        {
            MapKit.Container(1f, -12f, 12f);
            MapKit.Container(1f, 36f, 4f);
        }
        MapKit.Crate(5f, -30f);
        MapKit.Crate(5.6f, -31.1f);
        MapKit.Crate(6.4f, 40f);
        float farLamp = HayyEgypt.Present ? -1.7f : -15f;   // the far pavement, whichever street it is
        MapKit.Lamp(farLamp, -14f);
        MapKit.Lamp(farLamp, 16f);
        MapKit.Lamp(7f, 34f);
        MapKit.Lamp(7f, -40f);
        MapKit.Point(new Vector3(farLamp, 6.2f, -14f), 22f, 2.1f, new Color(1f, 0.86f, 0.62f));
        MapKit.Point(new Vector3(farLamp, 6.2f, 16f), 22f, 2.1f, new Color(1f, 0.86f, 0.62f));
        MapKit.Point(new Vector3(7f, 6.2f, 34f), 20f, 1.8f, new Color(1f, 0.82f, 0.58f));
        MapKit.Point(new Vector3(7f, 6.2f, -40f), 20f, 1.8f, new Color(1f, 0.82f, 0.58f));

        // the front of the building turns its back on MapKit's sun, so it gets its own light:
        // two lamps on the pavement either side of the door, and one over the porch
        MapKit.Lamp(9.6f, -9f);
        MapKit.Lamp(9.6f, 9f);
        MapKit.Point(new Vector3(9.6f, 6.2f, -9f), 26f, 2.8f, new Color(1f, 0.84f, 0.6f));
        MapKit.Point(new Vector3(9.6f, 6.2f, 9f), 26f, 2.8f, new Color(1f, 0.84f, 0.6f));
        MapKit.Point(new Vector3(9.2f, 3.6f, 0f), 20f, 2.2f, new Color(1f, 0.8f, 0.55f));

        // the two ends of the street are walled off: the waves come from there, nothing else does
        if (HayyEgypt.Present)
        {
            MapKit.B(-3f, 12f, 0f, 5.5f, 41f, 43f, "Concrete2");
            MapKit.B(-3f, 12f, 0f, 5.5f, -46f, -44f, "Concrete2");
        }
        else
        {
            MapKit.B(-18f, 8f, 0f, 5.5f, 60f, 62f, "Concrete2");
            MapKit.B(-18f, 8f, 0f, 5.5f, -62f, -60f, "Concrete2");
        }
    }

    // ------------------------------------------------------------------ the neighbours
    // Everything across the road is built here and nowhere else. When the city pack lands, its
    // prefabs go in this function and the blockouts below stop being used: the street, the lanes, the
    // breaches and the game never learn the difference.
    static void Neighbours()
    {
        if (HayyEgypt.Present)
        {
            // the street block brings its own houses, poles and wires, and the city pack's dumpsters
            // go with them: the containers below stay the cover in the road
            props = null;
            return;
        }
        var root = new GameObject("City").transform;
        props = HayyCity.Present ? root : null;
        if (HayyCity.Present)
        {
            // the far side of the road, then the two blocks that flank the building we are holding
            int far = HayyCity.BuildRow(root, -20f, +1, -58f, 58f, new[] { 13f, 16f, 18f, 14f, 12f, 15f }, 0);
            int near = HayyCity.BuildRow(root, 12f, -1, -58f, -20f, new[] { 15f, 12f, 17f, 14f }, 3)
                     + HayyCity.BuildRow(root, 12f, -1, 20f, 58f, new[] { 14f, 16f, 13f, 15f }, 1);
            HayyCity.StreetLamps(root, -18.4f, 9.6f, -46f, 46f, 6);
            Debug.Log("HAYY city: houses far=" + far + " near=" + near);
            if (far + near > 0) return;
        }

        // no pack, or nothing in it loaded: the blockouts stand in, and the street still works
        Debug.LogWarning("HAYY city: pack missing, using the blockout houses");
        MapKit.Building(-30f, -20f, -60f, -22f, 11f, "Plaster#6E6A63");
        MapKit.Building(-30f, -20f, -14f, 18f, 13f, "Plaster#7A6A55");
        MapKit.Building(-30f, -20f, 26f, 60f, 9.5f, "Brick#8A5A44");
        MapKit.Building(12f, 34f, -58f, -20f, 12f, "Plaster#6E6A63");
        MapKit.Building(12f, 34f, 20f, 58f, 10.5f, "Brick#8A5A44");
    }

    // ------------------------------------------------------------------ the building
    static void Building()
    {
        const string wall = "Plaster#6E6A63";
        const string inner = "Plaster2#9C9488";

        // ground floor slab, then the two upper floors and the roof
        MapKit.Slab(12.5f, 29.5f, -13.5f, 13.5f, "TileFloor", 0.02f, 0.3f);
        int floorMark = Mark();
        // The two upper floors carry a stair well. The flight from the ground pierces the first floor
        // slab at its head (z 9.5..11.5) and the flight from the first floor pierces the second
        // (z -11.5..-9.5), so each slab is four pieces around its own opening.
        SlabHole(12.5f, 29.5f, -13.5f, 13.5f, FloorH, 0.3f, 26f, 29f, 9.5f, 11.5f, "Concrete2");
        SlabHole(12.5f, 29.5f, -13.5f, 13.5f, FloorH * 2f, 0.3f, 26f, 29f, -11.5f, -9.5f, "Concrete2");
        MapKit.Slab(12.5f, 29.5f, -13.5f, 13.5f, "Roof", RoofY, 0.35f);
        // the two internal flights, inside the building: ground to first, first to second
        MapKit.Stairs(26f, 29f, 8f, 11.5f, 0f, FloorH, 14, "Concrete2");
        MapKit.Stairs(26f, 29f, -8f, -11.5f, FloorH, FloorH * 2f, 14, "Concrete2");
        MarkSince(floorMark);
        // Two rooms a floor: one wall across the middle of each upper floor with a real doorway in it
        // (1.5 m clear, a lintel over the top), so a man can be in one room without seeing the other.
        for (int f = 1; f <= 2; f++)
        {
            float y = FloorH * f;
            MapKit.B(12.5f, 20f, y, y + 2.8f, -0.1f, 0.1f, inner);
            MapKit.B(21.5f, 29.5f, y, y + 2.8f, -0.1f, 0.1f, inner);
            MapKit.B(20f, 21.5f, y + 2.1f, y + 2.8f, -0.1f, 0.1f, inner);   // lintel over the door
        }

        // ---- the street face: a door in the middle, a window either side of it
        FrontFace(0f, 3.4f, wall);
        FrontFace(FloorH, RoofY, wall);            // upper floors: solid, with window recesses
        for (int f = 1; f <= 2; f++)
        {
            float y = FloorH * f;
            foreach (float z in new[] { -7.5f, 0f, 7.5f })
            {
                MapKit.B(11.94f, 12.06f, y + 1.05f, y + 2.35f, z - 1.5f, z + 1.5f, "Glass#1A2430", false);
                MapKit.B(11.9f, 12.1f, y + 0.95f, y + 1.05f, z - 1.6f, z + 1.6f, "Brick", false);
                MapKit.B(11.9f, 12.1f, y + 2.35f, y + 2.45f, z - 1.6f, z + 1.6f, "Brick", false);
            }
        }

        // ---- the back face, with the alley door
        MapKit.B(29.5f, 30f, 0f, 3.4f, -14f, 3f, wall);
        MapKit.B(29.5f, 30f, 2.4f, 3.4f, 3f, 5.4f, wall);      // lintel over the back door
        MapKit.B(29.5f, 30f, 0f, 3.4f, 5.4f, 14f, wall);
        MapKit.B(29.5f, 30f, FloorH, RoofY, -14f, 14f, wall);

        // ---- the two sides
        MapKit.B(12f, 30f, 0f, RoofY, 13.5f, 14f, wall);
        MapKit.B(12f, 30f, 0f, RoofY, -14f, -13.5f, wall);

        // ---- inside: the room is one open floor, with columns and a counter to fight around
        for (int i = 0; i < 3; i++)
        {
            MapKit.Column(17f + i * 4.5f, -7f, FloorH, 0.32f, inner);
            MapKit.Column(17f + i * 4.5f, 7f, FloorH, 0.32f, inner);
        }
        MapKit.B(25.5f, 29.4f, 0f, 1.05f, -3.5f, 3.5f, "Wood");        // the counter
        MapKit.B(25.4f, 29.5f, 1.05f, 1.15f, -3.6f, 3.6f, "Dark", false);
        MapKit.Crate(15.5f, 11f);
        MapKit.Crate(16.4f, 10.2f);
        MapKit.Crate(15.9f, -11.5f);
        MapKit.B(12.6f, 15.5f, 0f, 0.55f, -2f, 2f, "Concrete2");       // sandbags inside the front door, low
                                                                  // enough to shoot over and see the street

        // interior light: two warm lamps, plus a red one over the radio at the back
        MapKit.Point(new Vector3(17f, 3.1f, 0f), 16f, 2.0f, new Color(1f, 0.88f, 0.66f));
        MapKit.Point(new Vector3(24f, 3.1f, 0f), 14f, 1.7f, new Color(1f, 0.88f, 0.66f));
        MapKit.B(26.6f, 27.4f, 0f, 0.95f, -0.4f, 0.4f, "Dark");        // the radio on its table

        // ---- the roof: parapet all round, and the head of the outside stair
        MapKit.B(12f, 30f, RoofY, RoofY + 1.05f, 13.3f, 13.9f, wall);
        MapKit.B(12f, 30f, RoofY, RoofY + 1.05f, -13.9f, -13.3f, wall);
        MapKit.B(12f, 12.6f, RoofY, RoofY + 1.05f, -14f, 14f, wall);
        MapKit.B(29.4f, 30f, RoofY, RoofY + 1.05f, -14f, 9f, wall);    // gap at z 9..12: the stair head
        MapKit.Crate(21f, 6f, 0.9f, RoofY);
        MapKit.Crate(22f, 4.6f, 0.9f, RoofY);

        // ---- the outside stair from the alley to the roof
        MapKit.Stairs(30.6f, 33.4f, -2f, 12f, 0f, RoofY, 34, "Concrete2");
        MapKit.B(30.4f, 30.6f, 0f, RoofY + 1.05f, 12f, 12.6f, wall);   // the stair's back wall

        Breach("front_door", new Vector3(12.25f, 1.2f, 0f), new Vector3(0.4f, 2.4f, 2.9f));
        Breach("window_s", new Vector3(12.25f, 1.75f, -7.5f), new Vector3(0.4f, 1.3f, 3.0f));
        Breach("window_n", new Vector3(12.25f, 1.75f, 7.5f), new Vector3(0.4f, 1.3f, 3.0f));
        Breach("back_door", new Vector3(29.75f, 1.2f, 4.2f), new Vector3(0.4f, 2.4f, 2.5f));
    }

    // The street face is written out in pieces so the door and the two windows are real holes, not
    // textures: a barricade only means something if the thing behind it is open.
    static void FrontFace(float y0, float y1, string key)
    {
        const float x0 = 12f, x1 = 12.5f;
        bool ground = y0 < 0.01f;
        MapKit.B(x0, x1, y0, y1, -14f, -9f, key);
        MapKit.B(x0, x1, y0, y1, 9f, 14f, key);
        if (ground)
        {
            // window sills and heads, and the lintel over the door
            MapKit.B(x0, x1, y0, 1.1f, -9f, -6f, key);
            MapKit.B(x0, x1, 2.4f, y1, -9f, -6f, key);
            MapKit.B(x0, x1, y0, 1.1f, 6f, 9f, key);
            MapKit.B(x0, x1, 2.4f, y1, 6f, 9f, key);
            MapKit.B(x0, x1, y0, y1, -6f, -1.4f, key);
            MapKit.B(x0, x1, y0, y1, 1.4f, 6f, key);
            MapKit.B(x0, x1, 2.4f, y1, -1.4f, 1.4f, key);
        }
        else
        {
            MapKit.B(x0, x1, y0, y1, -9f, 9f, key);
        }
    }

    // ------------------------------------------------------------------ the alley behind
    static void Alley()
    {
        MapKit.Slab(30f, 46f, -6f, 22f, "Concrete2", 0f, 0.4f);
        MapKit.Fence(34f, 46f, 21f, 2.6f);
        MapKit.Fence(34f, 46f, -6f, 2.6f);
        MapKit.B(44f, 46f, 0f, 3.2f, -6f, 22f, "Brick#7A5A46");
        MapKit.Container(38f, 6f, 90f);
        MapKit.Container(38f, 14f, 90f, "Metal#8C3A2E");
        MapKit.Crate(35f, 18f);
        MapKit.Crate(35.8f, 19f);
        MapKit.Lamp(43f, 8f);
        MapKit.Point(new Vector3(43f, 6.2f, 8f), 20f, 1.9f, new Color(1f, 0.82f, 0.58f));
    }

    // ------------------------------------------------------------------ the four ways in
    // ------------------------------------------------------------------ street detail
    // Everything here is still a box, but a box with a sill, a railing, a shutter and a tank on the
    // roof reads as a building instead of a slab, which is the whole complaint.
    static void Detail()
    {
        // balconies on the two upper floors of the street face, with a door behind each and a warm
        // light inside it, so the facade has depth at night
        for (int f = 1; f <= 2; f++)
        {
            float y = FloorH * f;
            foreach (float z in new[] { -7.5f, 7.5f })
            {
                MapKit.B(10.85f, 12.02f, y - 0.18f, y, z - 1.75f, z + 1.75f, "Concrete2");
                MapKit.B(10.8f, 12.0f, y + 1.0f, y + 1.09f, z - 1.75f, z + 1.75f, "Dark", false);
                MapKit.B(10.8f, 10.9f, y, y + 1.0f, z - 1.75f, z + 1.75f, "Dark", false);
                for (float zz = -1.5f; zz <= 1.5f; zz += 0.5f)
                    MapKit.B(10.82f, 10.88f, y, y + 1.0f, z + zz - 0.025f, z + zz + 0.025f, "Dark", false);
                MapKit.B(11.9f, 12.06f, y + 0.02f, y + 2.05f, z - 0.55f, z + 0.55f, "Wood", false);
                MapKit.Point(new Vector3(12.4f, y + 1.85f, z), 6f, 1.2f, new Color(1f, 0.82f, 0.55f));
            }
        }

        // air conditioners hanging off the street face, and an awning over the ground floor windows
        foreach (var p in new[] { new Vector3(11.8f, 5.2f, -3.2f), new Vector3(11.8f, 8.7f, 3.4f), new Vector3(11.8f, 2.1f, 5.6f) })
            MapKit.B(p.x - 0.38f, p.x + 0.02f, p.y, p.y + 0.55f, p.z - 0.45f, p.z + 0.45f, "Metal#8C3A2E", false);
        foreach (float z in new[] { -7.5f, 7.5f })
        {
            MapKit.B(10.7f, 12.0f, 3.05f, 3.15f, z - 1.8f, z + 1.8f, "Brick#7A5A46", false);
            MapKit.B(10.7f, 10.78f, 2.35f, 3.05f, z - 1.8f, z + 1.8f, "Brick#7A5A46", false);
        }

        // shutters, signs and a lamp over each shop on the far side of the road. The street block
        // builds its own shops, shutters and signs there, so this loop only runs for the blockout.
        for (int i = 0; i < 6 && !HayyEgypt.Present; i++)
        {
            float z = -24f + i * 9f;
            MapKit.B(-19.92f, -19.74f, 0.4f, 2.9f, z - 2.4f, z + 2.4f, "Dark", false);
            MapKit.B(-19.96f, -19.7f, 3.0f, 3.95f, z - 2.6f, z + 2.6f, i % 2 == 0 ? "Brick#8A5A44" : "Metal#8C3A2E", false);
            MapKit.Point(new Vector3(-19.1f, 3.35f, z), 8f, 1.3f, new Color(1f, 0.85f, 0.6f));
        }

        // roof clutter on the building: three tanks, a mast, and the parapet caps
        for (int i = 0; i < 3; i++)
        {
            float x = 16.5f + i * 5f;
            MapKit.B(x - 0.55f, x + 0.55f, RoofY + 0.35f, RoofY + 1.55f, 10.4f, 11.6f, "Metal#8C3A2E", false);
            MapKit.B(x - 0.62f, x + 0.62f, RoofY + 0.35f, RoofY + 0.45f, 10.3f, 11.7f, "Concrete2", false);
        }
        MapKit.B(24.55f, 24.66f, RoofY + 0.35f, RoofY + 3.7f, -8.4f, -8.29f, "Dark", false);
        MapKit.B(24.2f, 25.0f, RoofY + 3.55f, RoofY + 3.65f, -9.3f, -7.4f, "Dark", false);

        // cables strung across the street, and bins on the pavement. The block already carries wires
        // between its own poles, so these only go up over the blockout street.
        for (int i = 0; i < 3 && !HayyEgypt.Present; i++)
        {
            float z = -18f + i * 16f;
            MapKit.B(-20f, 12f, 7.5f + i * 0.4f, 7.55f + i * 0.4f, z - 0.02f, z + 0.02f, "Dark", false);
        }
        MapKit.Crate(9.7f, -12.6f);
        MapKit.Crate(9.3f, 12.7f);
        MapKit.Crate(10.1f, -11.9f, 0.7f);
    }

    static void LanesSet()
    {
        // the block's road is 9 m wide against this map's 24, so the two side lanes come in towards
        // the middle and the men still walk on tarmac. The breaches do not move: they are the
        // building's own door and windows.
        bool egypt = HayyEgypt.Present;
        float doorX = egypt ? 2.5f : 0f;
        float southX = egypt ? 1.6f : -4f;
        float northX = egypt ? 3.2f : 4f;
        float northIn = egypt ? 2.6f : 2f;

        Lanes.Add(new Lane
        {
            key = "front_door", label = "الباب",
            path = new[] { new Vector3(doorX, 0f, 34f), new Vector3(doorX, 0f, 30f), new Vector3(4f, 0f, 8f), new Vector3(11f, 0f, 0f) },
            breach = new Vector3(12.25f, 0f, 0f),
            inside = new Vector3(15.5f, 0f, 0f)
        });
        Lanes.Add(new Lane
        {
            key = "window_s", label = "الشباك الجنوبي",
            path = new[] { new Vector3(southX, 0f, -34f), new Vector3(southX, 0f, -26f), new Vector3(4f, 0f, -10f), new Vector3(11f, 0f, -7.5f) },
            breach = new Vector3(12.25f, 0f, -7.5f),
            inside = new Vector3(15.5f, 0f, -7.5f)
        });
        Lanes.Add(new Lane
        {
            key = "window_n", label = "الشباك الشمالي",
            path = new[] { new Vector3(northX, 0f, 34f), new Vector3(northX, 0f, 34f), new Vector3(northIn, 0f, 12f), new Vector3(11f, 0f, 7.5f) },
            breach = new Vector3(12.25f, 0f, 7.5f),
            inside = new Vector3(15.5f, 0f, 7.5f)
        });
        Lanes.Add(new Lane
        {
            key = "back_door", label = "الباب الخلفي",
            path = new[] { new Vector3(42f, 0f, 18f), new Vector3(36f, 0f, 16f), new Vector3(33f, 0f, 8f), new Vector3(31f, 0f, 4.2f) },
            breach = new Vector3(29.75f, 0f, 4.2f),
            inside = new Vector3(27f, 0f, 4.2f)
        });
    }
}
