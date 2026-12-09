using System.Collections.Generic;
using UnityEngine;

// ============================================================ MAP 9  THE BUILDING
// One Egyptian apartment block you can walk into and fight through: a shop and the doorman's
// room at street level, a lobby, a dog-leg stairwell, two flats on every floor with a corridor,
// three rooms, a kitchen and a bath, and the roof with its tanks and washing. The flats are real
// rooms inside the building, not a borrowed set: same walls, same floor, windows on the street.
public static class BuildingMap
{
    // the block
    const float BX0 = -9f, BX1 = 9f, BZ0 = -7f, BZ1 = 7f;
    const float CX0 = -2.4f, CX1 = 2.4f;        // the core: lobby and stairwell
    const float LOBBY0 = 2f, LOBBY1 = BZ1;      // the lobby, from the street door to the stair
    const float ST0 = -2.4f, ST1 = LOBBY0;      // the stairwell
    const float FH = 3.0f;                      // floor to floor
    const int FLOORS = 3;                       // ground, first, second, then the roof
    const float WT = 0.35f;                     // wall thickness
    // the street
    const float SX0 = -20f, SX1 = 20f, SZ1 = 14.5f;

    public static Vector3 PlayerStart { get { return new Vector3(-1.2f, 0.2f, 12.4f); } }
    public static float PlayerYaw { get { return 180f; } }   // facing the door
    public static List<Vector3> Spawns { get { return MapKit.Spawns; } }
    public static List<Vector3> Waypoints { get { return MapKit.Waypoints; } }
    public static List<Light> Flicker { get { return MapKit.Flicker; } }
    public static List<MapRect> Map { get { return MapKit.Map; } }
    public static Bounds Walkable
    {
        get { return new Bounds(new Vector3(0f, 6f, 3f), new Vector3(SX1 - SX0, 20f, SZ1 - BZ0)); }
    }

    static readonly string[] FloorNames = { "GROUND", "FLOOR 1", "FLOOR 2" };

    static Dictionary<string, Material> signMats;
    static Mesh quad;

    public static GameObject Build()
    {
        MapKit.Begin("BUILDING");
        DistrictDoor.Clear();
        signMats = null;
        Textures();
        Street();
        for (int f = 0; f < FLOORS; f++)
        {
            float y = f * FH;
            MapKit.OnFloor(f, y, FloorNames[f]);
            FloorSlab(y);
            Core(f, y);
            if (f == 0) { Shop(y); Doorman(y); }
            Flat(CX0, BX0, f == 0 ? LOBBY0 - 9f : BZ0, f == 0 ? LOBBY0 : BZ1, y, 11 + f * 7);
            Flat(CX1, BX1, f == 0 ? LOBBY0 - 9f : BZ0, f == 0 ? LOBBY0 : BZ1, y, 31 + f * 7);
            Facade(y, f);
        }
        MapKit.OnFloor(FLOORS, FLOORS * FH, "ROOF");
        Roof(FLOORS * FH);
        Nav();
        SpawnsAndMap();
        return MapKit.End();
    }

    static void Textures()
    {
        MapKit.SetTexture("Ground", Resources.Load<Texture2D>("Tex/Asphalt031.color"));
        MapKit.SetTexture("Pave", Resources.Load<Texture2D>("Tex/Concrete034.color"));
        MapKit.SetTexture("Dirt", Resources.Load<Texture2D>("Tex/Plaster003.color"));
        MapKit.SetTexture("Wall", Resources.Load<Texture2D>("Tex/PaintedPlaster017.color"));
        MapKit.SetTexture("Brick", Resources.Load<Texture2D>("Tex/Bricks105.color"));
        MapKit.SetTexture("Trim", Resources.Load<Texture2D>("Tex/Concrete031.color"));
        MapKit.SetTexture("Tile", Resources.Load<Texture2D>("Tex/Tiles074.color"));
        MapKit.SetTexture("Metal", Resources.Load<Texture2D>("Tex/DiamondPlate009.color"));
    }

    // ---------------------------------------------------------------- the street
    static void Street()
    {
        MapKit.Slab(SX0, SX1, BZ0 - 1f, SZ1, "Dirt", 0f, 0.5f);
        // the road, the kerb, the pavement the building sits on
        MapKit.B(SX0, SX1, 0f, 0.05f, 9.6f, SZ1, "Ground", false);
        MapKit.B(SX0, SX1, 0f, 0.16f, 7.2f, 9.6f, "Pave", true);
        MapKit.B(BX0 - 2.5f, BX1 + 2.5f, 0f, 0.2f, BZ1, 7.2f, "Pave", true);
        MapKit.B(SX0, SX1, 0.16f, 0.24f, 9.6f, 9.85f, "Trim#9A9482", false);
        // the far side of the street: a wall of the next block, so the street is a street
        MapKit.B(SX0, SX1, 0f, 11f, SZ1, SZ1 + 1.2f, "Wall#B9AE95", true);
        for (float x = SX0 + 3f; x < SX1; x += 6f)
        {
            MapKit.B(x, x + 2.2f, 3.4f, 4.9f, SZ1 - 0.1f, SZ1, "Glass#22343D", false);
            MapKit.B(x, x + 2.2f, 6.6f, 8.1f, SZ1 - 0.1f, SZ1, "Glass#22343D", false);
        }
        // a lamp post, a bin, a parked car, and the kiosk on the corner
        MapKit.Lamp(SX0 + 6f, 8.6f);
        MapKit.Lamp(SX1 - 6f, 8.6f);
        BB(SX0 + 3.2f, SX0 + 4.2f, 0.16f, 1.1f, 8.4f, 9.2f, "Metal#4A5A4A", true);
        Models.Car("NormalCar1", new Vector3(SX1 - 5f, 0.05f, 11.4f), 268f, new Color(0.7f, 0.69f, 0.63f), 4.2f, MapKit.Root);
        Models.Car("Taxi", new Vector3(SX0 + 5.5f, 0.05f, 11.6f), 92f, new Color(0.92f, 0.9f, 0.86f), 4.4f, MapKit.Root);
        // the kiosk: a green box with a counter and a lit front, the way every corner has one
        BB(SX0 + 1f, SX0 + 4f, 0.16f, 2.6f, 12.2f, 14.2f, "Wall#2E5B4A", true);
        BB(SX0 + 1.2f, SX0 + 3.8f, 1.1f, 1.35f, 12.0f, 12.25f, "Wood#7A5B39", true);
        BB(SX0 + 1.3f, SX0 + 3.7f, 1.6f, 2.3f, 12.05f, 12.2f, "Lamp#FFD9A0", false);
        Sign("souq_10", SX0 + 2.5f, 2.9f, 12.1f, 2.6f, 0.7f, 180f);
    }

    // ---------------------------------------------------------------- shell
    static void FloorSlab(float y)
    {
        if (y <= 0f)
            MapKit.B(BX0, BX1, -0.3f, 0f, BZ0, BZ1, "Tile#8E8878", true);
        else
        {
            // the slab, with the stairwell left open
            MapKit.B(BX0, BX1, y - 0.28f, y, BZ0, ST0 - 0.4f, "Tile#8E8878", true);
            MapKit.B(BX0, BX1, y - 0.28f, y, ST1, BZ1, "Tile#8E8878", true);
            MapKit.B(BX0, CX0, y - 0.28f, y, ST0 - 0.4f, ST1, "Tile#8E8878", true);
            MapKit.B(CX1, BX1, y - 0.28f, y, ST0 - 0.4f, ST1, "Tile#8E8878", true);
        }
        // the back and the two sides
        MapKit.B(BX0, BX1, y, y + FH, BZ0, BZ0 + WT, "Wall#C6BBA2", true);
        MapKit.B(BX0, BX0 + WT, y, y + FH, BZ0, BZ1, "Wall#C6BBA2", true);
        MapKit.B(BX1 - WT, BX1, y, y + FH, BZ0, BZ1, "Wall#C6BBA2", true);
        // the street side: on the upper floors the two flats and the wall over the door, at street
        // level the shop's open front, the door, and the doorman's room with its own doorway
        if (y <= 0f)
        {
            MapKit.B(BX0, CX0 - WT, y + 2.45f, y + FH, BZ1 - WT, BZ1, "Wall#C6BBA2", true);
            MapKit.B(CX0 - WT, CX0, y, y + FH, BZ1 - WT, BZ1, "Wall#C6BBA2", true);
            MapKit.B(CX1, CX1 + WT, y, y + FH, BZ1 - WT, BZ1, "Wall#C6BBA2", true);
            MapKit.B(CX1 + WT, CX1 + WT + 0.5f, y, y + FH, BZ1 - WT, BZ1, "Wall#C6BBA2", true);
            MapKit.B(CX1 + WT + 1.6f, BX1, y, y + FH, BZ1 - WT, BZ1, "Wall#C6BBA2", true);
            MapKit.B(CX1 + WT + 0.5f, CX1 + WT + 1.6f, y + 2.2f, y + FH, BZ1 - WT, BZ1, "Wall#C6BBA2", true);
            // the jambs either side of the entrance, so the door fills its opening
            MapKit.B(CX0, CX0 + 0.9f, y, y + 2.5f, BZ1 - WT, BZ1, "Wall#C6BBA2", true);
            MapKit.B(CX0 + 2.4f, CX1, y, y + 2.5f, BZ1 - WT, BZ1, "Wall#C6BBA2", true);
            MapKit.B(CX1 + WT + 1.7f, BX1 - 0.4f, y + 0.95f, y + 2.1f, BZ1 - WT, BZ1, "Glass#22343D", false);
        }
        else
        {
            MapKit.B(BX0, CX0, y, y + FH, BZ1 - WT, BZ1, "Wall#C6BBA2", true);
            MapKit.B(CX1, BX1, y, y + FH, BZ1 - WT, BZ1, "Wall#C6BBA2", true);
        }
        MapKit.B(CX0, CX1, y + 2.5f, y + FH, BZ1 - WT, BZ1, "Wall#C6BBA2", true);
        // the core walls, with the two flat doors cut out of them
        MapKit.B(CX0 - WT, CX0, y, y + FH, BZ0, 0.1f, "Wall#D2C7AE", true);
        MapKit.B(CX0 - WT, CX0, y, y + FH, 1.2f, BZ1, "Wall#D2C7AE", true);
        MapKit.B(CX0 - WT, CX0, y + 2.2f, y + FH, 0.1f, 1.2f, "Wall#D2C7AE", true);
        MapKit.B(CX1, CX1 + WT, y, y + FH, BZ0, 0.1f, "Wall#D2C7AE", true);
        MapKit.B(CX1, CX1 + WT, y, y + FH, 1.2f, BZ1, "Wall#D2C7AE", true);
        MapKit.B(CX1, CX1 + WT, y + 2.2f, y + FH, 0.1f, 1.2f, "Wall#D2C7AE", true);
    }

    // the lobby, the stairwell and the door at the bottom of it
    static void Core(int f, float y)
    {
        float rise = FH * 0.5f;
        // flight one down the west half, the landing at the back, flight two back up the east half
        MapKit.Stairs(CX0 + 0.3f, CX0 + 2.1f, ST1, ST1 - 3.0f, y, y + rise, 8, "Trim#B2A88F");
        BB(CX0 + 0.2f, CX1 - 0.2f, y + rise - 0.14f, y + rise, ST1 - 4.2f, ST1 - 2.9f, "Trim#B2A88F", true);
        MapKit.Stairs(CX1 - 2.1f, CX1 - 0.3f, ST1 - 4.2f, ST1 - 1.2f, y + rise, y + FH, 8, "Trim#B2A88F");
        // the handrails
        BB(CX0 + 2.05f, CX0 + 2.15f, y + 0.95f, y + 1.05f, ST1 - 3.0f, ST1, "Metal#4A4A42", false);
        BB(CX1 - 2.15f, CX1 - 2.05f, y + rise + 0.95f, y + rise + 1.05f, ST1 - 4.2f, ST1 - 1.2f, "Metal#4A4A42", false);
        BB(CX0 + 0.2f, CX1 - 0.2f, y + rise + 0.95f, y + rise + 1.05f, ST1 - 4.2f, ST1 - 4.1f, "Metal#4A4A42", false);
        // the light on the landing, and the one that flickers
        if (f < FLOORS)
        {
            BB(CX1 - 0.5f, CX1 - 0.35f, y + rise + 2.35f, y + rise + 2.55f, ST1 - 3.6f, ST1 - 3.45f, "Lamp#FFDCA8", false);
            var l = MapKit.Point(new Vector3(CX1 - 0.8f, y + rise + 2.3f, ST1 - 3.7f), 9f, 0.95f, new Color(1f, 0.87f, 0.68f));
            if (f == 1) MapKit.Flicker.Add(l);
        }
        if (f == 0)
        {
            // the street door, and the doormat inside it
            Door(CX0 + 0.9f, BZ1 - WT * 0.5f, 0f, 1.5f, 2.4f, 96f);
            BB(CX0 + 0.8f, CX0 + 2.4f, 0f, 0.03f, BZ1 - 1.1f, BZ1 - 0.4f, "Cloth#6B5A3A", false);
            // the postboxes, and the building's number plate
            BB(CX1 - 0.35f, CX1 - 0.12f, 1.2f, 2.0f, LOBBY0 + 0.6f, LOBBY0 + 2.2f, "Metal#6A6A60", false);
            Sign("souq_09", CX1 - 0.1f, 2.5f, LOBBY0 + 1.4f, 1.5f, 0.5f, 270f);
            MapKit.Cover(CX0 + 0.8f, LOBBY0 + 1.2f);
            MapKit.Cover(CX1 - 0.9f, ST1 - 0.4f);
            // a chair for the doorman, and a gas cylinder waiting by the stair
            BB(CX0 + 0.5f, CX0 + 1.1f, 0f, 0.45f, LOBBY0 + 0.4f, LOBBY0 + 1.0f, "Cloth#2E4A5A", true);
            BB(CX1 - 0.9f, CX1 - 0.4f, 0f, 0.85f, ST1 - 0.2f, ST1 + 0.3f, "Metal#8A6A3A", true);
        }
        if (f > 0)
        {
            // the landing and the stairwell on the upper floors: the ground floor draws its own.
            // The slab goes first, so the rooms read as rooms cut into the block and not as boxes
            // floating in nothing.
            MapKit.MR(BX0, BX1, BZ0, BZ1, 0, null);
            MapKit.MR(CX0, CX1, LOBBY0, BZ1, 1, "LANDING");
            MapKit.MR(CX0, CX1, ST0 - 1.9f, LOBBY0, 3, "STAIR");
        }
        // the flat doors off the landing
        Door(CX0 - WT * 0.5f, 1.2f, 90f, 1.0f, 2.2f, -96f, y);
        Door(CX1 + WT * 0.5f, 0.1f, 270f, 1.0f, 2.2f, 96f, y);
    }

    // the shop at street level, west of the door
    static void Shop(float y)
    {
        float x0 = BX0, x1 = CX0 - WT;
        // the shop floor is the pavement, its ceiling the first slab
        MapKit.B(x0 + WT, x1, 0f, 0.04f, LOBBY0, BZ1 - WT, "Tile#8E8878", false);
        // the counter, the shelves, the fridge and the crates
        BB(x0 + 0.9f, x1 - 1.2f, 0f, 1.05f, BZ1 - 2.2f, BZ1 - 1.5f, "Wood#7A5B39", true);
        BB(x0 + 0.9f, x1 - 1.2f, 1.05f, 1.12f, BZ1 - 2.25f, BZ1 - 1.45f, "Wood#8E6A44", true);
        for (int s = 0; s < 3; s++)
            BB(x0 + WT + 0.1f, x1 - 0.2f, 0.6f + s * 0.55f, 0.65f + s * 0.55f, LOBBY0 + 0.2f, LOBBY0 + 0.7f, "Wood#6B4E33", false);
        BB(x1 - 1.1f, x1 - 0.2f, 0f, 1.9f, LOBBY0 + 0.9f, LOBBY0 + 1.7f, "Trim#A8A092", true);
        BB(x0 + 0.6f, x0 + 1.5f, 0f, 0.6f, LOBBY0 + 1.2f, LOBBY0 + 2.0f, "Crate#8A6B3F", true);
        BB(x0 + 0.65f, x0 + 1.45f, 0.6f, 1.15f, LOBBY0 + 1.25f, LOBBY0 + 1.95f, "Crate#7B5E36", false);
        // the shutter, half down: you can duck under it into the shop
        BB(x0 + WT, x1, 2.45f, 2.9f, BZ1 - 0.16f, BZ1 - 0.08f, "Metal#6A6A62", false);
        Sign("souq_10", (x0 + x1) * 0.5f, 3.15f, BZ1 - 0.06f, 3.2f, 0.8f, 0f);
        MapKit.Point(new Vector3((x0 + x1) * 0.5f, 2.2f, BZ1 - 1.8f), 7f, 0.8f, new Color(1f, 0.84f, 0.62f));
    }

    // the doorman's room, east of the door
    static void Doorman(float y)
    {
        float x0 = CX1 + WT, x1 = BX1;
        MapKit.B(x0, x1 - WT, 0f, 0.04f, LOBBY0, BZ1 - WT, "Tile#8E8878", false);
        // a bed, a table, a kettle, a television
        BB(x1 - 2.6f, x1 - 1.0f, 0f, 0.5f, BZ1 - 2.6f, BZ1 - 1.2f, "Wood#7A5B39", true);
        BB(x1 - 2.55f, x1 - 1.05f, 0.5f, 0.62f, BZ1 - 2.55f, BZ1 - 1.25f, "Cloth#B8B2A0", false);
        BB(x0 + 0.4f, x0 + 1.4f, 0f, 0.72f, BZ1 - 2.4f, BZ1 - 1.5f, "Wood#6B4E33", true);
        BB(x0 + 0.5f, x0 + 1.3f, 0.72f, 0.9f, BZ1 - 2.3f, BZ1 - 1.6f, "Metal#8A8A80", false);
        BB(x1 - 1.1f, x1 - 0.2f, 0.9f, 1.5f, LOBBY0 + 0.6f, LOBBY0 + 1.0f, "Glass#22343D", false);
        MapKit.Point(new Vector3((x0 + x1) * 0.5f, 2.3f, BZ1 - 2f), 6f, 0.75f, new Color(1f, 0.85f, 0.65f));
    }

    // ---------------------------------------------------------------- a flat
    // A corridor down the stairwell side, three rooms off it, and a kitchen and a bath at the back
    // of the flat. Everything off the corridor has a door, the same door the street has.
    static void Flat(float xWall, float xOut, float z0, float z1, float y, int sd)
    {
        int dir = (int)Mathf.Sign(xOut - xWall);
        float c0 = xWall, c1 = xWall + dir * 1.45f;         // the corridor
        float r0 = c1, r1 = xOut - dir * WT;                // the rooms' outer wall
        float top = y + FH;
        float D = z1 - z0;
        // the back band of the flat is the kitchen and the bath; the rest of the depth is rooms
        float KB = Mathf.Clamp(D * 0.31f, 3.0f, 4.4f);
        float roomsD = D - KB;
        int rooms = Mathf.Max(1, Mathf.RoundToInt(roomsD / 3.6f));
        float step = roomsD / rooms;
        float kz = z0 + KB * 0.5f;                          // the wall between the kitchen and the bath
        // the wall across the back band, and the one between the band and the first room
        BB(r0, r1, y, top, kz - 0.10f, kz + 0.10f, "Wall#D8CEB4", true);
        BB(r0, r1, y, top, z0 + KB - 0.12f, z0 + KB + 0.12f, "Wall#D8CEB4", true);
        Kitchen(r0, r1, z0, kz, y, sd);
        Bath(r0, r1, kz, z0 + KB, y, sd);
        CorridorDoor(c1, dir, y, top, z0, kz);
        CorridorDoor(c1, dir, y, top, kz, z0 + KB);
        for (int i = 0; i < rooms; i++)
        {
            float za = z0 + KB + i * step, zb = za + step;
            // the partition between rooms, with a 1 m doorway
            if (i > 0)
            {
                BB(r0, r1, y, top, za - 0.12f, za + 0.12f, "Wall#D8CEB4", true);
                BB(r0, r0 + 0.9f, y, y + 2.1f, za - 0.12f, za + 0.12f, "Wall#D8CEB4", false);
            }
            CorridorDoor(c1, dir, y, top, za, zb);
            // the room's own rectangle, named, so the minimap draws a plan and not a grey mass
            MapKit.MR(Mathf.Min(c1, r1), Mathf.Max(c1, r1), za + 0.14f, zb - 0.14f, 2,
                      ((sd + i) % 3) == 2 ? "LIVING" : "ROOM");
            // the room's furniture: a bed, a wardrobe, a table, a television
            Room(r0, r1, za, zb, y, sd + i);
        }
        // the corridor floor is tiled, and a bulb over it
        BB(c0, c1, y, y + 0.02f, z0, z1, "Tile#9A9484", false);
        BB(c0 + dir * 0.1f, c1 - dir * 0.1f, y + 2.45f, y + 2.6f, (z0 + z1) * 0.5f - 0.1f, (z0 + z1) * 0.5f + 0.1f, "Lamp#FFD9A0", false);
        MapKit.Point(new Vector3((c0 + c1) * 0.5f, y + 2.3f, (z0 + z1) * 0.5f), 7f, 0.8f, new Color(1f, 0.86f, 0.66f));
        // the corridor itself, and the landing it opens onto
        MapKit.MR(Mathf.Min(c0, c1), Mathf.Max(c0, c1), z0, z1, 3, null);
        MapKit.MR(CX0, CX1, LOBBY0, BZ1, 1, null);
    }

    // A doorway in the corridor wall: the two wall pieces either side, the lintel, and the door.
    static void CorridorDoor(float c1, int dir, float y, float top, float za, float zb)
    {
        float dz = (za + zb) * 0.5f;
        float xa = Mathf.Min(c1, c1 + dir * 0.12f), xb = Mathf.Max(c1, c1 + dir * 0.12f);
        BB(xa, xb, y, top, za, dz - 0.55f, "Wall#D8CEB4", true);
        BB(xa, xb, y, top, dz + 0.55f, zb, "Wall#D8CEB4", true);
        BB(xa, xb, y + 2.1f, top, dz - 0.55f, dz + 0.55f, "Wall#D8CEB4", false);
        Door(c1, dz - 0.55f, 270f, 1.0f, 2.1f, dir > 0 ? 96f : -96f, y);
    }

    // A window in the outer wall, the same one every room has.
    static void OuterWindow(float outer, float y, float wz, float half)
    {
        float wa = outer < 0f ? outer - WT : outer, wb = outer < 0f ? outer : outer + WT;
        BB(wa, wb, y + 0.95f, y + 2.05f, wz - half, wz + half, "Glass#22343D", false);
        BB(wa, wb, y + 0.90f, y + 2.10f, wz - half - 0.06f, wz - half + 0.02f, "Cloth#B9A87E", false);
    }

    // ---------------------------------------------------------------- kitchen and bath
    // A galley kitchen at the back of the flat: a counter with a marble top and a sink along the
    // outer wall, a stove at the end of it, a fridge, shelves over the counter, and a window.
    static void Kitchen(float x0, float x1, float z0, float z1, float y, int sd)
    {
        float od = Mathf.Sign(x1 - x0);                 // points at the outer wall
        float inner = x0, outer = x1;
        float wz = (z0 + z1) * 0.5f;
        BB(x0, x1, y, y + 0.02f, z0, z1, "Tile#8E8878", false);
        OuterWindow(outer, y, wz, 0.55f);
        // the counter, its marble top, the sink sunk into it and the tap
        float cIn = outer - od * 0.62f;
        BB(cIn, outer, y, y + 0.88f, z0 + 0.16f, z1 - 0.16f, "Wood#7A5B39", true);
        BB(outer - od * 0.66f, outer, y + 0.88f, y + 0.94f, z0 + 0.10f, z1 - 0.10f, "Trim#D8D2C4", true);
        BB(outer - od * 0.54f, outer - od * 0.12f, y + 0.80f, y + 0.90f, wz - 0.34f, wz + 0.34f, "Metal#8E8E84", false);
        BB(outer - od * 0.52f, outer - od * 0.44f, y + 0.94f, y + 1.22f, wz - 0.03f, wz + 0.03f, "Metal#B8B8AE", false);
        BB(outer - od * 0.50f, outer - od * 0.30f, y + 1.18f, y + 1.22f, wz - 0.15f, wz + 0.15f, "Metal#B8B8AE", false);
        // the stove at the far end of the counter, with four burners
        float ez = z1 - 0.78f;
        BB(outer - od * 0.64f, outer, y + 0.94f, y + 0.99f, ez - 0.36f, ez + 0.36f, "Metal#3A3A36", false);
        for (int b = 0; b < 4; b++)
        {
            float bx = outer - od * (0.22f + 0.22f * (b % 2)), bzz = ez - 0.18f + 0.36f * (b / 2);
            BB(bx - 0.08f, bx + 0.08f, y + 0.99f, y + 1.01f, bzz - 0.08f, bzz + 0.08f, "Dark#141210", false);
        }
        // the fridge against the corridor wall, the shelves over the counter, a bin in the corner
        BB(inner + od * 0.16f, inner + od * 0.86f, y, y + 1.78f, z1 - 0.86f, z1 - 0.16f, "Trim#A8A092", true);
        BB(inner + od * 0.18f, inner + od * 0.84f, y + 1.78f, y + 1.82f, z1 - 0.84f, z1 - 0.18f, "Metal#6A6A60", false);
        for (int sh = 0; sh < 2; sh++)
            BB(outer - od * 0.36f, outer - od * 0.06f, y + 1.52f + sh * 0.42f, y + 1.57f + sh * 0.42f,
               z0 + 0.24f, z1 - 0.95f, "Wood#6B4E33", false);
        BB(inner + od * 0.18f, inner + od * 0.50f, y, y + 0.55f, z0 + 0.16f, z0 + 0.48f, "Metal#5A5A52", true);
        MapKit.Point(new Vector3((x0 + x1) * 0.5f, y + 2.35f, wz), 5f, 0.75f, new Color(1f, 0.9f, 0.72f));
        MapKit.MR(Mathf.Min(x0, x1), Mathf.Max(x0, x1), z0, z1, 2, "KITCHEN");
    }

    // The bath: a toilet and a basin against the corridor wall, a shower in the far corner, a small
    // window, and a bulb. Tiled floor, tiles up the wall behind the fittings.
    static void Bath(float x0, float x1, float z0, float z1, float y, int sd)
    {
        float od = Mathf.Sign(x1 - x0);
        float inner = x0, outer = x1;
        BB(x0, x1, y, y + 0.02f, z0, z1, "Tile#7E8A8E", false);
        OuterWindow(outer, y, (z0 + z1) * 0.5f, 0.40f);
        BB(inner + od * 0.10f, inner + od * 0.14f, y, y + 1.90f, z0 + 0.10f, z1 - 0.10f, "Tile#9AA6AA", false);
        // the toilet
        float tz = z0 + 0.62f;
        BB(inner + od * 0.14f, inner + od * 0.34f, y + 0.32f, y + 0.92f, tz - 0.22f, tz + 0.22f, "Trim#E6E2D6", true);
        BB(inner + od * 0.30f, inner + od * 0.82f, y, y + 0.40f, tz - 0.21f, tz + 0.21f, "Trim#E6E2D6", true);
        BB(inner + od * 0.28f, inner + od * 0.86f, y + 0.40f, y + 0.45f, tz - 0.23f, tz + 0.23f, "Trim#F2EEE2", false);
        // the basin, with its mirror over it
        float bz = z0 + 1.42f;
        BB(inner + od * 0.14f, inner + od * 0.60f, y + 0.76f, y + 0.88f, bz - 0.30f, bz + 0.30f, "Trim#E6E2D6", true);
        BB(inner + od * 0.20f, inner + od * 0.52f, y + 0.88f, y + 0.93f, bz - 0.17f, bz + 0.17f, "Metal#B8B8AE", false);
        BB(inner + od * 0.12f, inner + od * 0.16f, y + 1.30f, y + 1.80f, bz - 0.26f, bz + 0.26f, "Glass#9AB0B8", false);
        // the shower in the far corner: a tray, a glass screen and a head
        BB(outer - od * 1.00f, outer, y, y + 0.06f, z1 - 1.00f, z1, "Tile#6E7A7E", false);
        BB(outer - od * 1.00f, outer - od * 0.94f, y + 0.06f, y + 1.95f, z1 - 1.00f, z1, "Glass#8FA8B0", false);
        BB(outer - od * 0.94f, outer - od * 0.06f, y + 0.06f, y + 1.95f, z1 - 1.00f, z1 - 0.94f, "Glass#8FA8B0", false);
        BB(outer - od * 0.30f, outer - od * 0.20f, y + 1.85f, y + 2.02f, z1 - 0.65f, z1 - 0.55f, "Metal#B8B8AE", false);
        // a towel on a rail, and the light
        BB(inner + od * 0.12f, inner + od * 0.16f, y + 1.55f, y + 1.58f, z1 - 1.20f, z1 - 0.40f, "Metal#6A6A60", false);
        BB(inner + od * 0.16f, inner + od * 0.24f, y + 1.05f, y + 1.55f, z1 - 1.10f, z1 - 0.50f, "Cloth#4A6B8A", false);
        MapKit.Point(new Vector3((x0 + x1) * 0.5f, y + 2.35f, (z0 + z1) * 0.5f), 4f, 0.7f, new Color(1f, 0.95f, 0.85f));
        MapKit.MR(Mathf.Min(x0, x1), Mathf.Max(x0, x1), z0, z1, 2, "BATH");
    }

    static void Room(float x0, float x1, float z0, float z1, float y, int sd)
    {
        // x1 is the outer wall of the block, x0 the corridor side; od points at the outer wall
        float od = Mathf.Sign(x1 - x0);
        float inner = x0, outer = x1;
        float wOut = outer - od * 0.05f;
        if ((sd % 3) != 2)
        {
            // a bed along the outer wall, a wardrobe at the back
            BB(wOut, outer - od * 1.05f, y, y + 0.55f, z0 + 0.3f, z0 + 2.3f, "Wood#7A5B39", true);
            BB(wOut, outer - od * 1.0f, y + 0.55f, y + 0.68f, z0 + 0.35f, z0 + 2.25f, "Cloth#B8B2A0", false);
            BB(wOut, outer - od * 0.95f, y + 0.68f, y + 0.78f, z0 + 0.4f, z0 + 0.95f, "Cloth#C7C3B6", false);
            BB(outer - od * 1.15f, outer - od * 1.85f, y, y + 1.9f, z1 - 1.1f, z1 - 0.25f, "Wood#6B4E33", true);
        }
        else
        {
            // the living room: a sofa on the outer wall, a table, a television opposite
            BB(wOut, outer - od * 0.9f, y, y + 0.45f, z0 + 0.4f, z1 - 0.4f, "Cloth#3E5B7A", true);
            BB(wOut, outer - od * 0.9f, y + 0.45f, y + 0.85f, z0 + 0.4f, z0 + 0.8f, "Cloth#3E5B7A", false);
            BB(inner + od * 0.4f, inner + od * 1.2f, y, y + 0.42f, (z0 + z1) * 0.5f - 0.6f, (z0 + z1) * 0.5f + 0.6f, "Wood#8E6A44", true);
            BB(inner + od * 0.15f, inner + od * 0.5f, y, y + 0.5f, z1 - 1.4f, z1 - 0.4f, "Wood#6B4E33", true);
            BB(inner + od * 0.2f, inner + od * 0.45f, y + 0.5f, y + 1.1f, z1 - 1.3f, z1 - 0.5f, "Glass#1E2A32", false);
        }
        // the window in the outer wall, and the curtain beside it
        float wz = (z0 + z1) * 0.5f;
        float wa = outer < 0f ? outer - WT : outer, wb = outer < 0f ? outer : outer + WT;
        BB(wa, wb, y + 0.95f, y + 2.05f, wz - 0.85f, wz + 0.85f, "Glass#22343D", false);
        BB(wa, wb, y + 0.9f, y + 2.1f, wz - 0.95f, wz - 0.85f, "Cloth#B9A87E", false);
        // something to get behind in here: the far corner of the room, and the side of the bed
        MapKit.Cover(inner + od * 1.6f, z1 - 0.8f, y + 0.1f);
        MapKit.Cover(inner + od * 2.2f, z0 + 1.2f, y + 0.1f);
    }

    // ---------------------------------------------------------------- the street face
    static void Facade(float y, int f)
    {
        // the two flats' street windows, and a balcony on each
        for (int s = -1; s <= 1; s += 2)
        {
            float xa = s < 0 ? BX0 + 1.2f : CX1 + 1.2f;
            float xb = s < 0 ? CX0 - 1.2f : BX1 - 1.2f;
            float cx = (xa + xb) * 0.5f;
            // a balcony slab and its railing, the way every block on the road has them. At street
            // level there is the shop front and the doorman's window instead.
            if (f == 0) continue;
            BB(xa, xb, y, y + 0.14f, BZ1, BZ1 + 1.0f, "Trim#B7AC92", true);
            BB(xa, xb, y + 0.95f, y + 1.03f, BZ1 + 0.9f, BZ1 + 1.0f, "Metal#4C4C46", false);
            for (float x = xa; x <= xb + 0.01f; x += 0.45f)
                BB(x - 0.03f, x + 0.03f, y + 0.14f, y + 0.95f, BZ1 + 0.94f, BZ1 + 1.0f, "Metal#4C4C46", false);
            // the door onto the balcony, and the washing line over it
            BB(cx - 0.6f, cx + 0.6f, y, y + 2.2f, BZ1 - WT, BZ1, "Glass#2A3A42", false);
            BB(xa + 0.2f, xb - 0.2f, y + 2.1f, y + 2.12f, BZ1 + 0.85f, BZ1 + 0.87f, "Metal#3A3A34", false);
            string[] cloth = { "Cloth#C7C3B6", "Cloth#4A6B8A", "Cloth#A85A3A", "Cloth#4A6B4A" };
            for (int i = 0; i < 3; i++)
            {
                float lx = xa + 0.5f + i * (xb - xa - 1.0f) / 2f;
                BB(lx - 0.25f, lx + 0.25f, y + 1.4f, y + 2.1f, BZ1 + 0.86f, BZ1 + 0.9f, cloth[(sd(f) + i) % cloth.Length], false);
            }
            // an air conditioner on the wall between the balconies
            if (s < 0)
                BB(cx + 1.6f, cx + 2.4f, y + 1.9f, y + 2.4f, BZ1, BZ1 + 0.45f, "Trim#A9A08A", true);
        }
        // the shop's own sign is at ground level; the building's name plate sits over the door
        if (f == 1)
        {
            Sign("souq_03", (CX0 + CX1) * 0.5f, y + 2.9f, BZ1 + 0.05f, 2.2f, 0.7f, 0f);
            // a satellite dish on the corner, and a fire escape ladder down the west side
            BB(BX0 - 0.05f, BX0 + 0.05f, y + 1.6f, y + 1.75f, BZ1 - 1.2f, BZ1 - 1.1f, "Metal#54544C", false);
            BB(BX0 - 0.45f, BX0 + 0.05f, y + 1.3f, y + 1.9f, BZ1 - 1.6f, BZ1 - 1.0f, "Trim#A8A092", false);
        }
    }

    static int sd(int f) { return f * 5 + 3; }

    // ---------------------------------------------------------------- roof
    static void Roof(float y)
    {
        MapKit.MR(BX0 - 0.15f, BX1 + 0.15f, BZ0 - 0.15f, BZ1 + 0.15f, 8, "ROOF");
        MapKit.B(BX0 - 0.15f, BX1 + 0.15f, y - 0.3f, y, BZ0 - 0.15f, BZ1 + 0.15f, "Trim#ADA38C", true);
        // the parapet all the way round
        MapKit.B(BX0 - 0.15f, BX1 + 0.15f, y, y + 0.85f, BZ0 - 0.15f, BZ0 + 0.15f, "Trim#ADA38C", true);
        MapKit.B(BX0 - 0.15f, BX1 + 0.15f, y, y + 0.85f, BZ1 - 0.15f, BZ1 + 0.15f, "Trim#ADA38C", true);
        MapKit.B(BX0 - 0.15f, BX0 + 0.15f, y, y + 0.85f, BZ0, BZ1, "Trim#ADA38C", true);
        MapKit.B(BX1 - 0.15f, BX1 + 0.15f, y, y + 0.85f, BZ0, BZ1, "Trim#ADA38C", true);
        // the stair head, with a door out onto the roof
        MapKit.B(CX0, CX1, y, y + 2.4f, ST0 - 0.2f, ST0 + 1.6f, "Wall#C6BBA2", true);
        MapKit.B(CX0, CX1, y, y + 2.4f, ST1 + 0.6f, ST1 + 0.8f, "Wall#C6BBA2", true);
        Door(CX0 + 0.7f, ST0 + 1.6f, 0f, 1.0f, 2.1f, 96f, y);
        // tanks, a washing line, a television aerial, the doorman's chair nobody moved
        for (int i = 0; i < 2; i++)
        {
            float x = BX0 + 2.5f + i * 3.2f;
            BB(x - 0.7f, x + 0.7f, y, y + 1.5f, BZ0 + 1.2f, BZ0 + 2.6f, "Trim#9A9078", true);
            BB(x - 0.75f, x + 0.75f, y + 1.5f, y + 1.58f, BZ0 + 1.15f, BZ0 + 2.65f, "Metal#5A5A52", false);
        }
        BB(BX1 - 3.2f, BX1 - 1.2f, y, y + 1.05f, BZ0 + 1f, BZ0 + 2.2f, "Trim#A9A08A", true);
        BB(BX0 + 1.2f, BX0 + 1.28f, y, y + 1.9f, BZ1 - 3.5f, BZ1 - 3.42f, "Metal#4A4A42", false);
        BB(BX1 - 3.8f, BX1 - 3.72f, y, y + 1.9f, BZ1 - 3.5f, BZ1 - 3.42f, "Metal#4A4A42", false);
        BB(BX0 + 1.2f, BX1 - 3.72f, y + 1.86f, y + 1.88f, BZ1 - 3.5f, BZ1 - 3.44f, "Metal#3A3A34", false);
        string[] cloth = { "Cloth#C7C3B6", "Cloth#4A6B8A", "Cloth#A85A3A" };
        for (int i = 0; i < 3; i++)
            BB(BX0 + 2.0f + i * 2.4f, BX0 + 2.6f + i * 2.4f, y + 1.15f, y + 1.86f, BZ1 - 3.5f, BZ1 - 3.44f, cloth[i], false);
        BB(BX1 - 6f, BX1 - 5.4f, y, y + 0.45f, BZ1 - 1.6f, BZ1 - 1.0f, "Cloth#2E6B4A", true);
        // the roof is open, so the tanks and the AC unit are the cover up here
        MapKit.CoverBox(BX0 + 1.8f, BX0 + 3.2f, BZ0 + 1.2f, BZ0 + 2.6f, y + 0.1f, 1.1f);
        MapKit.CoverBox(BX1 - 3.2f, BX1 - 1.2f, BZ0 + 1f, BZ0 + 2.2f, y + 0.1f, 1.1f);
    }

    // ---------------------------------------------------------------- nav, spawns, map
    static void Nav()
    {
        // the street first: Grid clears the list
        MapKit.Grid(SX0 + 2f, SX1 - 2f, 8.4f, SZ1 - 1f, 4f, 0.2f);
        // then every floor, at its own height, so the squad can come up the stairs after you
        for (int f = 0; f < FLOORS; f++)
        {
            float y = f * FH;
            MapKit.GridAdd(BX0 + 0.6f, CX0 - 0.4f, BZ0 + 0.6f, BZ1 - 0.6f, 2.6f, y + 0.1f);
            MapKit.GridAdd(CX1 + 0.4f, BX1 - 0.6f, BZ0 + 0.6f, BZ1 - 0.6f, 2.6f, y + 0.1f);
            MapKit.GridAdd(CX0 + 0.4f, CX1 - 0.4f, ST1 + 0.4f, LOBBY1 - 0.4f, 2.2f, y + 0.1f);
        }
        MapKit.GridAdd(BX0 + 1f, BX1 - 1f, BZ0 + 1f, BZ1 - 1f, 3.5f, FLOORS * FH + 0.1f);
        // the cover spots become navigation nodes the squad's cover search can use
        MapKit.FlushCovers();
        // the stair chain: down the west flight, across the landing, up the east flight
        for (int f = 0; f < FLOORS; f++)
        {
            float y = f * FH, rise = FH * 0.5f;
            MapKit.Waypoints.Add(new Vector3(CX0 + 1.2f, y + 0.3f, ST1 - 0.5f));
            MapKit.Waypoints.Add(new Vector3(CX0 + 1.2f, y + rise * 0.6f + 0.3f, ST1 - 1.9f));
            MapKit.Waypoints.Add(new Vector3(0f, y + rise + 0.3f, ST1 - 3.6f));
            MapKit.Waypoints.Add(new Vector3(CX1 - 1.2f, y + rise * 1.5f + 0.3f, ST1 - 2.6f));
            MapKit.Waypoints.Add(new Vector3(CX1 - 1.2f, y + FH + 0.3f, ST1 - 1.0f));
        }
    }

    static void SpawnsAndMap()
    {
        // four places to fight: the street, the lobby, the first-floor landing, the roof
        MapKit.Spawn(SX1 - 4f, 11.5f); MapKit.Spawn(SX0 + 7f, 11.8f); MapKit.Spawn(SX1 - 8f, 8.6f);
        MapKit.Spawn(CX0 + 1.2f, BZ1 - 2.5f); MapKit.Spawn(CX1 - 1.2f, LOBBY0 + 1.5f);
        MapKit.Spawn(CX0 + 1.2f, ST1 - 0.8f);
        MapKit.Spawn(CX1 - 1.2f, ST1 - 1.2f); MapKit.Spawn(CX0 + 1.0f, 0.8f);
        MapKit.Spawn(BX1 - 3f, BZ0 + 2f); MapKit.Spawn(BX0 + 3f, BZ1 - 2f);
        MapKit.Spawn(BX0 + 2.5f, BZ0 + 2.5f); MapKit.Spawn(CX1 + 1.5f, BZ1 - 2f);
        // the map picture: the block and the street first, then the rooms on top of them. The
        // rooms of every floor come from the floor loop, each stamped with its own floor, so the
        // minimap can show one floor at a time instead of all of them piled on each other.
        MapKit.OnFloor(0, 0f, FloorNames[0]);
        MapKit.MR(BX0, BX1, BZ0, BZ1, 0, "BUILDING");
        MapKit.MR(SX0, SX1, 9.6f, SZ1, 1, null);
        MapKit.MR(BX0 - 2.5f, BX1 + 2.5f, BZ1, 9.6f, 1, null);
        MapKit.MR(CX0, CX1, LOBBY0, BZ1, 1, "LOBBY");
        MapKit.MR(CX0, CX1, ST0 - 1.9f, LOBBY0, 3, "STAIR");
        MapKit.MR(BX0 + WT, CX0 - WT, LOBBY0, BZ1 - WT, 7, "SHOP");
        MapKit.MR(CX1 + WT, BX1 - WT, LOBBY0, BZ1 - WT, 2, "DOORMAN");
    }

    // ---------------------------------------------------------------- helpers
    static void BB(float xa, float xb, float ya, float yb, float za, float zb, string key, bool col = true)
    {
        MapKit.B(Mathf.Min(xa, xb), Mathf.Max(xa, xb), Mathf.Min(ya, yb), Mathf.Max(ya, yb), Mathf.Min(za, zb), Mathf.Max(za, zb), key, col);
    }

    // A door with a real leaf on a pivot: the HUD finds it, the button swings it, and it is the
    // same door component the district and the souq use, so it sounds the same too.
    static void Door(float hx, float hz, float yaw, float width, float height, float open, float y0 = 0f)
    {
        MapKit.DoorMark(hx, hz);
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

    static void Sign(string tex, float x, float y, float z, float w, float h, float yaw)
    {
        if (MapKit.Root == null) return;
        var g = new GameObject("Sign_" + tex);
        g.transform.SetParent(MapKit.Root, false);
        g.transform.position = new Vector3(x, y, z);
        g.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        g.transform.localScale = new Vector3(w, h, 1f);
        var mf = g.AddComponent<MeshFilter>();
        mf.sharedMesh = QuadMesh();
        var mr = g.AddComponent<MeshRenderer>();
        mr.sharedMaterial = SignMat(tex);
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    static Mesh QuadMesh()
    {
        if (quad != null) return quad;
        quad = new Mesh(); quad.name = "SignQuad";
        quad.vertices = new Vector3[]
        {
            new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f),
            new Vector3(0.5f, 0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f)
        };
        quad.uv = new Vector2[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
        quad.triangles = new int[] { 0, 1, 2, 0, 2, 3 };
        quad.RecalculateNormals(); quad.RecalculateBounds();
        return quad;
    }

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
}
