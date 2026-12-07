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
    public const float FrontX = 12f;    // the building's street face
    public const float BackX = 30f;     // its back face
    public const float HalfZ = 14f;     // depth: z -14 .. 14
    public const float FloorH = 3.4f;   // one storey
    public const float RoofY = 10.2f;   // three storeys and the roof

    public static readonly Vector3 PlayerStart = new Vector3(20.5f, 0.1f, 0f);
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
        Alley();
        LanesSet();

        MapKit.End();
        Debug.Log("HAYY map: lanes=" + Lanes.Count + " breaches=" + BreachPos.Count);
    }

    // ------------------------------------------------------------------ the street
    static void Street()
    {
        // the road itself, then the two pavements either side of it
        MapKit.Slab(-16f, 8f, -64f, 64f, "Asphalt", 0f, 0.4f);
        MapKit.B(8f, 12f, 0f, 0.18f, -64f, 64f, "Concrete");
        MapKit.B(-20f, -16f, 0f, 0.18f, -64f, 64f, "Concrete");
        // the far side of the street, so the world does not end at the pavement
        MapKit.Building(-30f, -20f, -60f, -22f, 11f, "Plaster#6E6A63");
        MapKit.Building(-30f, -20f, -14f, 18f, 13f, "Plaster#7A6A55");
        MapKit.Building(-30f, -20f, 26f, 60f, 9.5f, "Brick#8A5A44");
        MapKit.Building(12f, 34f, -58f, -20f, 12f, "Plaster#6E6A63");
        MapKit.Building(12f, 34f, 20f, 58f, 10.5f, "Brick#8A5A44");

        // cover in the street: what the player can duck behind if he steps outside
        MapKit.Car(-6f, -22f, 88f, "Car1");
        MapKit.Car(-2f, 26f, 95f, "Car3");
        MapKit.Car(-9f, 44f, 180f, "Car2");
        MapKit.Barrier(-10f, -3f, 8f, 8.6f);
        MapKit.Barrier(-10f, -3f, -34f, -33.4f);
        MapKit.Container(1f, -12f, 12f);
        MapKit.Container(1f, 36f, 4f);
        MapKit.Crate(5f, -30f);
        MapKit.Crate(5.6f, -31.1f);
        MapKit.Crate(6.4f, 40f);
        MapKit.Lamp(-15f, -14f);
        MapKit.Lamp(-15f, 16f);
        MapKit.Lamp(7f, 34f);
        MapKit.Lamp(7f, -40f);
        MapKit.Point(new Vector3(-15f, 6.2f, -14f), 22f, 2.1f, new Color(1f, 0.86f, 0.62f));
        MapKit.Point(new Vector3(-15f, 6.2f, 16f), 22f, 2.1f, new Color(1f, 0.86f, 0.62f));
        MapKit.Point(new Vector3(7f, 6.2f, 34f), 20f, 1.8f, new Color(1f, 0.82f, 0.58f));
        MapKit.Point(new Vector3(7f, 6.2f, -40f), 20f, 1.8f, new Color(1f, 0.82f, 0.58f));

        // the two ends of the street are walled off: the waves come from there, nothing else does
        MapKit.B(-18f, 8f, 0f, 5.5f, 60f, 62f, "Concrete2");
        MapKit.B(-18f, 8f, 0f, 5.5f, -62f, -60f, "Concrete2");
    }

    // ------------------------------------------------------------------ the building
    static void Building()
    {
        const string wall = "Plaster#6E6A63";
        const string inner = "Plaster2#9C9488";

        // ground floor slab, then the two upper floors and the roof
        MapKit.Slab(12.5f, 29.5f, -13.5f, 13.5f, "TileFloor", 0.02f, 0.3f);
        MapKit.Slab(12.5f, 29.5f, -13.5f, 13.5f, "Concrete2", FloorH, 0.3f);
        MapKit.Slab(12.5f, 29.5f, -13.5f, 13.5f, "Concrete2", FloorH * 2f, 0.3f);
        MapKit.Slab(12.5f, 29.5f, -13.5f, 13.5f, "Roof", RoofY, 0.35f);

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
        MapKit.B(12.6f, 15.5f, 0f, 0.9f, -2f, 2f, "Concrete2");        // sandbags inside the front door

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
    static void LanesSet()
    {
        Lanes.Add(new Lane
        {
            key = "front_door", label = "الباب",
            path = new[] { new Vector3(0f, 0f, 56f), new Vector3(0f, 0f, 30f), new Vector3(4f, 0f, 8f), new Vector3(11f, 0f, 0f) },
            breach = new Vector3(12.25f, 0f, 0f),
            inside = new Vector3(15.5f, 0f, 0f)
        });
        Lanes.Add(new Lane
        {
            key = "window_s", label = "الشباك الجنوبي",
            path = new[] { new Vector3(-4f, 0f, -56f), new Vector3(-4f, 0f, -26f), new Vector3(4f, 0f, -10f), new Vector3(11f, 0f, -7.5f) },
            breach = new Vector3(12.25f, 0f, -7.5f),
            inside = new Vector3(15.5f, 0f, -7.5f)
        });
        Lanes.Add(new Lane
        {
            key = "window_n", label = "الشباك الشمالي",
            path = new[] { new Vector3(4f, 0f, 56f), new Vector3(4f, 0f, 34f), new Vector3(2f, 0f, 12f), new Vector3(11f, 0f, 7.5f) },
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
