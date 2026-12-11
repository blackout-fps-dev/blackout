using System.Collections.Generic;
using UnityEngine;

// ============================================================ MAP  THE CORNICHE
// The Alexandria corniche at the end of the afternoon: the sea on one side, the wall and the
// promenade, the road with its vans and its tuk-tuks, and a row of blocks with a cafe you can walk
// into and a terrace over it.
//
// It is the sea that makes it this street: the water is the map's edge on one side, the wall stops
// you falling in, and the two gaps in the wall are steps down to the rocks, which is where people
// sit and fish and where a fight can go wrong. Everything is boxes and the map's own palette, so
// the whole corniche is a few dozen draw groups.
public static class CornicheMap
{
    const float X0 = -70f, X1 = 70f;            // how much corniche there is
    const float SeaZ = -46f;                    // the far edge of the water
    const float WallZ = -16f;                   // the sea wall, and the water side of the promenade
    const float PromZ = -15.4f, PromEndZ = -9f; // the promenade
    const float RoadZ0 = -9f, RoadZ1 = -1.5f;   // the road
    const float KerbZ = -1.5f, PaveZ = -1.1f;   // the kerb and the pavement in front of the blocks
    const float BuildZ0 = 0.6f, BuildZ1 = 16f;  // the blocks
    const float WallH = 1.05f;                  // the parapet: high enough to stop you, low enough to shoot over
    const float SeaY = -2.2f;

    // the cafe, the map's own room
    const float CX0 = -24f, CX1 = -8f, CZ0 = BuildZ0, CZ1 = 9f, CH = 4.3f;

    public static Vector3 PlayerStart { get { return new Vector3(0f, 0.2f, -11.5f); } }
    public static float PlayerYaw { get { return 0f; } }     // facing the blocks, the sea behind him
    public static List<Vector3> Spawns { get { return MapKit.Spawns; } }
    public static List<Vector3> Waypoints { get { return MapKit.Waypoints; } }
    public static List<Light> Flicker { get { return MapKit.Flicker; } }
    public static List<MapRect> Map { get { return MapKit.Map; } }
    public static Bounds Walkable
    {
        get { return new Bounds(new Vector3(0f, 7f, -14f), new Vector3(X1 - X0, 34f, BuildZ1 - SeaZ)); }
    }

    public static GameObject Build()
    {
        MapKit.Begin("CORNICHE");
        // The floor under the whole land side, the way every other map has one: this map had none at
        // all, and the walk, the road and the cafe were drawn as thin boxes with collide=false, so
        // there was nothing under any of them. One slab at y=0 under everything is the net; the
        // surfaces themselves carry their own colliders below, so a man stands on the tile he sees
        // and not five centimetres inside it.
        MapKit.Slab(X0, X1, WallZ, BuildZ1, "Tile#8E8878", 0f, 0.4f);
        DistrictDoor.Clear();
        StreetCall.Clear();
        Sea();
        SeaWall();
        Promenade();
        Road();
        Blocks();
        Nav();
        SpawnsAndMap();
        return MapKit.End();
    }

    static void B(float xa, float xb, float ya, float yb, float za, float zb, string key, bool col = true)
    {
        MapKit.B(Mathf.Min(xa, xb), Mathf.Max(xa, xb), Mathf.Min(ya, yb), Mathf.Max(ya, yb),
                 Mathf.Min(za, zb), Mathf.Max(za, zb), key, col);
    }

    // ---------------------------------------------------------------- the sea
    static void Sea()
    {
        MapKit.Water(X0 - 30f, X1 + 30f, SeaZ - 30f, WallZ - 1.4f, SeaY);
        // the rocks the wall stands on: a jagged band, so falling off the wall lands on stone and
        // only the water itself kills you
        for (float x = X0 - 2f; x < X1 + 2f; x += 3.0f)
        {
            float k = Mathf.Abs(Mathf.Sin(x * 0.63f));
            float top = -1.05f + k * 0.45f;
            B(x, x + 2.8f, top - 1.4f, top, WallZ - 2.2f, WallZ, "Wall#6E6656", true);
        }
        // three boats moored out, and two buoys
        Boat(-42f, -23.5f, 0.9f);
        Boat(-18f, -25.0f, 1.4f);
        Boat(24f, -22.5f, 0.6f);
        for (int i = 0; i < 2; i++)
        {
            float bx = i == 0 ? -55f : 40f;
            B(bx - 0.35f, bx + 0.35f, SeaY, SeaY + 0.7f, -21f - i * 3f, -20.3f - i * 3f, "Cloth#A85A3A", false);
        }
    }

    static void Boat(float x, float z, float yaw)
    {
        // a wooden fishing boat: hull, deck lip, wheelhouse, mast
        B(x - 3.2f, x + 3.2f, SeaY - 0.1f, SeaY + 0.9f, z - 1.1f, z + 1.1f, "Wood#6B4E3A", false);
        B(x - 3.4f, x + 3.4f, SeaY + 0.9f, SeaY + 1.05f, z - 1.3f, z + 1.3f, "Wood#8A6A44", false);
        B(x - 0.8f, x + 1.4f, SeaY + 1.05f, SeaY + 2.2f, z - 0.85f, z + 0.85f, "Trim#E4E2DC", false);
        B(x + 1.6f, x + 1.72f, SeaY + 1.05f, SeaY + 3.4f, z - 0.06f, z + 0.06f, "Metal#6A6A60", false);
        B(x - 3.0f, x + 3.0f, SeaY + 0.55f, SeaY + 0.62f, z - 1.15f, z - 1.05f, "Cloth#2E5B8A", false);
    }

    // ---------------------------------------------------------------- the wall and its steps
    static void SeaWall()
    {
        // three runs, with two gaps where the steps go down to the rocks
        WallRun(X0, -36f);
        WallRun(-32f, 20f);
        WallRun(24f, X1);
        Steps(-34f);
        Steps(22f);
        // a bench at each gap, and a life ring on the wall between them
        for (float x = X0 + 8f; x < X1 - 4f; x += 24f)
            B(x - 1.4f, x + 1.4f, WallH, WallH + 0.10f, WallZ - 0.75f, WallZ + 0.10f, "Trim#C4B89E", false);
        B(-8f, -6.6f, 0.35f, 0.9f, WallZ + 0.02f, WallZ + 0.10f, "Cloth#C85A3A", false);
    }

    static void WallRun(float xa, float xb)
    {
        if (xb - xa < 0.5f) return;
        B(xa, xb, 0f, WallH, WallZ - 0.6f, WallZ, "Wall#B0A48C", true);
        B(xa, xb, WallH, WallH + 0.14f, WallZ - 0.74f, WallZ + 0.08f, "Trim#C4B89E", false);
        // the sea face is whitewashed, the way the corniche wall is
        B(xa, xb, 0f, 0.45f, WallZ - 0.66f, WallZ - 0.60f, "Wall#D8D2C4", false);
        // cover behind it, every eight metres
        for (float x = xa + 2f; x < xb - 1f; x += 8f) MapKit.Cover(x, WallZ + 0.9f);
    }

    static void Steps(float xc)
    {
        MapKit.Stairs(xc - 2.2f, xc + 2.2f, WallZ, WallZ - 2.6f, 0f, -1.0f, 7, "Trim#B7AC92");
        // the low walls either side of the steps
        for (int s = -1; s <= 1; s += 2)
        {
            float x = xc + s * 2.4f;
            B(x - 0.18f, x + 0.18f, -1.0f, 0.55f, WallZ - 2.6f, WallZ, "Wall#B0A48C", true);
        }
    }

    // ---------------------------------------------------------------- the promenade
    static void Promenade()
    {
        B(X0, X1, 0f, 0.05f, PromZ, PromEndZ, "Tile#9A9484", true);
        // palms, benches and lamps, spaced so the walk is not a corridor
        int i = 0;
        for (float x = X0 + 6f; x < X1 - 3f; x += 11f, i++)
        {
            Palm(x, PromZ + 1.1f, 0.35f + 0.5f * Mathf.Abs(Mathf.Sin(x * 0.31f)));
            if (i % 2 == 0) Bench(x + 4.2f, PromZ + 0.5f);
            if (i % 3 == 1) MapKit.Lamp(x + 2.2f, PromZ + 0.6f, 5.4f);
        }
        // two kiosks and the fish stall, the three places on the walk people stand at
        Kiosk(-2f, -10.6f, "Cloth#2E5B8A");
        Kiosk(34f, -10.6f, "Cloth#A85A3A");
        FishStall(14f, -10.8f);
        // bollards along the kerb
        for (float x = X0 + 4f; x < X1 - 2f; x += 5f) MapKit.Bollard(x, RoadZ0 + 0.3f);
    }

    static void Palm(float x, float z, float lean)
    {
        float h = 4.4f + lean * 2.2f;
        for (int i = 0; i < 4; i++)
        {
            float t = i / 4f, t2 = (i + 1) / 4f;
            float bx = x + lean * t * 0.7f;
            B(bx - 0.17f, bx + 0.17f, t * h, t2 * h + 0.02f, z - 0.17f, z + 0.17f, "Wood#8A6A44", true);
        }
        float cx = x + lean * 0.7f;
        // the crown: six fronds, in a star
        for (int f = 0; f < 4; f++)
        {
            float a = f * 1.5708f;
            float dx = Mathf.Cos(a) * 0.85f, dz = Mathf.Sin(a) * 0.85f;
            B(cx + dx - 0.22f, cx + dx + 0.22f, h + 0.05f, h + 0.30f, z + dz - 0.22f, z + dz + 0.22f, "Cloth#3E6B3A", false);
        }
        B(cx - 0.30f, cx + 0.30f, h + 0.25f, h + 0.55f, z - 0.30f, z + 0.30f, "Cloth#35603A", false);
        MapKit.Cover(cx + 0.9f, z + 0.9f);
    }

    static void Bench(float x, float z)
    {
        B(x - 1.1f, x + 1.1f, 0.42f, 0.48f, z - 0.24f, z + 0.24f, "Wood#7A5B39", true);
        B(x - 1.1f, x + 1.1f, 0.48f, 0.92f, z + 0.16f, z + 0.24f, "Wood#7A5B39", false);
        for (int s = -1; s <= 1; s += 2)
            B(x + s * 0.9f - 0.06f, x + s * 0.9f + 0.06f, 0f, 0.42f, z - 0.22f, z + 0.22f, "Metal#5A5A52", false);
    }

    static void Kiosk(float x, float z, string awning)
    {
        B(x - 1.6f, x + 1.6f, 0f, 2.4f, z - 1.2f, z + 1.2f, "Wall#2E5B4A", true);
        B(x - 1.4f, x + 1.4f, 1.0f, 1.3f, z - 1.36f, z - 1.2f, "Wood#7A5B39", true);
        B(x - 1.3f, x + 1.3f, 1.5f, 2.2f, z - 1.28f, z - 1.18f, "Lamp#FFD9A0", false);
        B(x - 1.95f, x + 1.95f, 2.4f, 2.56f, z - 1.8f, z + 1.3f, awning, false);
        MapKit.Point(new Vector3(x, 2.0f, z - 1.7f), 6f, 0.85f, new Color(1f, 0.86f, 0.6f));
        MapKit.CoverBox(x - 1.6f, x + 1.6f, z - 1.2f, z + 1.2f);
    }

    static void FishStall(float x, float z)
    {
        // a trestle with the morning's catch, a parasol, and the crates under it
        B(x - 2.0f, x + 2.0f, 0.70f, 0.78f, z - 0.7f, z + 0.7f, "Wood#8A6A44", true);
        for (int s = -1; s <= 1; s += 2)
            B(x + s * 1.8f - 0.07f, x + s * 1.8f + 0.07f, 0f, 0.70f, z - 0.6f, z + 0.6f, "Wood#6B4E33", false);
        for (int i = 0; i < 3; i++)
            B(x - 1.7f + i * 1.2f, x - 0.7f + i * 1.2f, 0.78f, 0.86f, z - 0.5f, z + 0.5f, "Crate#8A6B3F", false);
        B(x - 0.6f, x + 0.6f, 0.86f, 0.92f, z - 0.35f, z + 0.35f, "Metal#B0B4B8", false);
        B(x - 0.05f, x + 0.05f, 0.78f, 2.6f, z - 0.05f, z + 0.05f, "Metal#6A6A60", false);
        B(x - 2.4f, x + 2.4f, 2.6f, 2.75f, z - 1.6f, z + 1.6f, "Cloth#C7C3B6", false);
        MapKit.CoverBox(x - 2.0f, x + 2.0f, z - 0.7f, z + 0.7f);
    }

    // ---------------------------------------------------------------- the road
    static void Road()
    {
        B(X0, X1, 0f, 0.05f, RoadZ0, RoadZ1, "Asphalt#3A3A36", true);
        // the centre line, dashed, and the kerb
        for (float x = X0; x < X1; x += 6f)
            B(x, x + 2.6f, 0.05f, 0.07f, -5.35f, -5.15f, "Trim#D8D2C4", false);
        B(X0, X1, 0f, 0.18f, KerbZ, PaveZ, "Trim#B7AC92", true);
        B(X0, X1, 0f, 0.18f, PaveZ, BuildZ0, "Pave#8E8A7E", true);
        // parked cars along the kerb, a microbus and a tuk-tuk among them
        Models.Car("NormalCar1", new Vector3(-52f, 0.05f, -7.4f), 90f, new Color(0.62f, 0.6f, 0.52f), 4.3f, MapKit.Root);
        Models.Car("Taxi", new Vector3(-14f, 0.05f, -7.4f), 270f, new Color(0.92f, 0.9f, 0.86f), 4.4f, MapKit.Root);
        Models.Car("NormalCar2", new Vector3(30f, 0.05f, -7.4f), 90f, new Color(0.55f, 0.2f, 0.18f), 4.3f, MapKit.Root);
        Models.Car("SUV", new Vector3(58f, 0.05f, -7.4f), 270f, new Color(0.2f, 0.24f, 0.3f), 4.7f, MapKit.Root);
        StreetVehicles.Microbus(-30f, -7.6f);
        StreetVehicles.Tuktuk(6f, -7.2f);
        // the traffic itself, crossing the road as it calls
        StreetCall.SpawnPatrol("traffic", new Vector3(X0 + 4f, 1.4f, -4.2f), new Vector3(X1 - 4f, 1.4f, -4.2f));
    }

    // ---------------------------------------------------------------- the blocks, and the cafe
    static void Blocks()
    {
        // four blocks with alleys between them, the cafe in the second
        Block(X0 - 2f, -27f, 12.8f, 0, -36f, -27f);
        WalkUp(-36f, -27f, 101, true);
        // the cafe's block is only one storey at the front: the cafe sits in it and its roof is the
        // terrace. The taller part of the block stands behind, so the terrace has a wall to its back
        // and the block still reads as a block from the road.
        B(CX0, CX1, 0f, 11f, CZ1, BuildZ1, "Wall#C6BBA2", true);
        B(CX0, CX1, CH + 0.3f, CH + 1.6f, CZ1 - 0.3f, CZ1 + 0.1f, "Trim#B7AC92", false);
        for (int f = 1; f < 3; f++)
        {
            float y = CH + 0.6f + f * 2.4f;
            for (float x = CX0 + 2f; x < CX1 - 2f; x += 3.4f)
                B(x, x + 1.4f, y, y + 1.1f, CZ1 - 0.08f, CZ1, "Glass#22343D", false);
        }
        Block(-5f, 22f, 14f, 2);
        Block(25f, 44f, 12f, 3);
        Block(47f, X1, 12.8f, 4, 47f, 56f);
        WalkUp(47f, 56f, 202, false);
        Cafe();
        BuildingMap.Sign("souq_03", (CX0 + CX1) * 0.5f, 3.5f, BuildZ0 - 0.06f, 3.4f, 0.9f, 180f);
    }

    static void Block(float x0, float x1, float h, int seed, float hx0 = 0f, float hx1 = 0f)
    {
        bool hole = hx1 > hx0;
        if (!hole)
        {
            B(x0, x1, 0f, h, BuildZ0, BuildZ1, "Wall#C6BBA2", true);
            B(x0, x1, h, h + 0.4f, BuildZ0 - 0.2f, BuildZ1, "Trim#B7AC92", false);
            Front(x0, x1, h, seed);
            return;
        }
        // the mass either side of the walk-up, and the block standing behind it
        if (hx0 - x0 > 0.1f) B(x0, hx0, 0f, h, BuildZ0, BuildZ1, "Wall#C6BBA2", true);
        if (x1 - hx1 > 0.1f) B(hx1, x1, 0f, h, BuildZ0, BuildZ1, "Wall#C6BBA2", true);
        B(hx0, hx1, 0f, h, WUZ1, BuildZ1, "Wall#C6BBA2", true);
        if (hx0 - x0 > 0.1f) B(x0, hx0, h, h + 0.4f, BuildZ0 - 0.2f, BuildZ1, "Trim#B7AC92", false);
        if (x1 - hx1 > 0.1f) B(hx1, x1, h, h + 0.4f, BuildZ0 - 0.2f, BuildZ1, "Trim#B7AC92", false);
        B(hx0, hx1, h, h + 0.4f, WUZ1, BuildZ1, "Trim#B7AC92", false);
        Front(x0, hx0, h, seed);
        Front(hx1, x1, h, seed + 1);
    }

    // the street face of a block: windows with their green shutters, balconies, the air conditioners
    static void Front(float a, float b, float h, int seed)
    {
        if (b - a < 2.5f) return;
        for (int f = 1; f < 4; f++)
        {
            float y = f * 3.2f;
            if (y + 2.2f > h) break;
            int k = 0;
            for (float x = a + 1.8f; x < b - 2.2f; x += 3.2f, k++)
            {
                B(x, x + 1.5f, y + 0.9f, y + 2.1f, BuildZ0 - 0.06f, BuildZ0 + 0.02f, "Glass#22343D", false);
                B(x - 0.14f, x + 0.02f, y + 0.85f, y + 2.15f, BuildZ0 - 0.12f, BuildZ0, "Wood#5E7A6A", false);
                B(x + 1.48f, x + 1.64f, y + 0.85f, y + 2.15f, BuildZ0 - 0.12f, BuildZ0, "Wood#5E7A6A", false);
                B(x - 0.2f, x + 1.7f, y + 0.78f, y + 0.88f, BuildZ0 - 0.20f, BuildZ0, "Trim#C4B89E", false);
                if (((k + seed) & 1) == 0)
                {
                    // a balcony with its railing, the way every block on the corniche has them
                    B(x - 0.5f, x + 2.0f, y - 0.05f, y + 0.06f, BuildZ0 - 1.1f, BuildZ0, "Trim#B7AC92", true);
                    B(x - 0.5f, x + 2.0f, y + 0.06f, y + 0.90f, BuildZ0 - 1.1f, BuildZ0 - 1.02f, "Metal#4C4C46", false);
                }
                else if (((k + seed) & 2) == 0)
                    B(x + 0.1f, x + 0.9f, y + 0.35f, y + 0.75f, BuildZ0 - 0.35f, BuildZ0 - 0.06f, "Trim#A9A08A", false);
            }
        }
        // the ground floor: a plinth, a doorway, and the shutters of the shops that are closed
        B(a, b, 0f, 0.5f, BuildZ0 - 0.08f, BuildZ0, "Wall#9A9484", false);
        for (float x = a + 1.5f; x < b - 3f; x += 3.2f) Shutter(x, 1.6f);
        MapKit.CoverBox(a + 0.2f, b - 0.2f, BuildZ0 - 0.1f, BuildZ0 + 0.1f, 0.1f, 1.1f);
    }

    // ---------------------------------------------------------------- a walk-up you can enter
    // Two of the blocks are real buildings: a stair core off the street and one flat on every floor,
    // built by FlatKit, the same builder the building map uses, so every flat comes furnished and no
    // two are alike. The core stands against the block and the flat is on the alley side, so the
    // flat's windows open onto a real outside wall and not into the next building.
    const float FH = 3.2f;          // floor to floor in the walk-ups
    const float WT = 0.35f;         // wall thickness
    const int WF = 4;               // the ground and three floors above
    const float WUZ1 = 9f;          // how far back from the street the walk-up goes

    static void WalkUp(float wx0, float wx1, int seed, bool alleyEast)
    {
        float fw = wx1 - wx0 - 3.4f;                       // the flat, beside the core
        float fx0 = alleyEast ? wx1 - fw : wx0, fx1 = fx0 + fw;
        float cx0 = alleyEast ? wx0 : fx1, cx1 = cx0 + 3.4f;
        float mx = (cx0 + cx1) * 0.5f;
        float z0 = BuildZ0, z1 = WUZ1;
        float ry = WF * FH;
        for (int f = 0; f < WF; f++)
        {
            float y = f * FH;
            // the walk-ups' floors and the cafe terrace share one ladder of heights, kept in
            // order, because the minimap picks the floor by asking which one is under his feet
            int fi = f <= 1 ? f : f + 1;
            MapKit.OnFloor(fi, y, f == 0 ? "GROUND" : "FLOOR " + f);
            // the slab of this floor, with the stairwell left open over the flights and the landing
            B(fx0, fx1, y - 0.3f, y, z0, z1, "Tile#8E8878", true);
            B(cx0, cx1, y - 0.3f, y, z0, 2.4f, "Tile#8E8878", true);
            B(cx0, cx1, y - 0.3f, y, 7.0f, z1, "Tile#8E8878", true);
            // the core: the wall against the block, the wall against the flat with the flat's door
            // cut in it, the back wall, and the front with the street door
            float wxa = alleyEast ? cx0 : cx1 - WT;
            B(wxa, wxa + WT, y, y + FH, z0, z1, "Wall#C6BBA2", true);
            float dxa = alleyEast ? cx1 - WT : cx0;
            B(dxa, dxa + WT, y, y + FH, z0, 1.0f, "Wall#C6BBA2", true);
            B(dxa, dxa + WT, y, y + FH, 2.0f, z1, "Wall#C6BBA2", true);
            B(dxa, dxa + WT, y + 2.2f, y + FH, 1.0f, 2.0f, "Wall#C6BBA2", true);
            B(cx0, cx1, y, y + FH, z1 - WT, z1, "Wall#C6BBA2", true);
            B(cx0, mx - 0.65f, y, y + FH, z0, z0 + WT, "Wall#C6BBA2", true);
            B(mx + 0.65f, cx1, y, y + FH, z0, z0 + WT, "Wall#C6BBA2", true);
            B(mx - 0.65f, mx + 0.65f, y + 2.35f, y + FH, z0, z0 + WT, "Wall#C6BBA2", true);
            if (f == 0)
            {
                Door(mx - 0.65f, z0 + WT * 0.5f, 0f, 1.3f, 2.35f, 96f, 0f);
                B(mx - 1.1f, mx + 1.1f, 0f, 0.04f, z0 - 0.9f, z0, "Tile#8E8878", true);
                B(mx - 0.16f, mx + 0.16f, 2.5f, 2.62f, z0 - 0.16f, z0, "Lamp#FFDCA8", false);
                MapKit.Point(new Vector3(mx, 2.5f, z0 - 0.5f), 5f, 0.8f, new Color(1f, 0.85f, 0.65f));
            }
            else
                B(mx - 0.6f, mx + 0.6f, y + 1.0f, y + 2.0f, z0 + WT, z0 + WT + 0.02f, "Glass#22343D", false);
            // the flat: its two end walls, the wall on the alley, its door off the landing
            B(fx0, fx1, y, y + FH, z0, z0 + WT, "Wall#D8CEB4", true);
            B(fx0, fx1, y, y + FH, z1 - WT, z1, "Wall#D8CEB4", true);
            float ox = alleyEast ? fx1 - WT : fx0;
            B(ox, ox + WT, y, y + FH, z0, z1, "Wall#D8CEB4", true);
            Door(alleyEast ? fx0 : fx1, 1.0f, 270f, 1.0f, 2.2f, alleyEast ? -96f : 96f, y);
            FlatKit.Build(alleyEast ? fx0 : fx1, alleyEast ? fx1 : fx0, z0, z1, y, FH, WT, seed + f * 7);
            // the stair: down the one side, the landing at the back, back up the other side
            float rise = FH * 0.5f;
            MapKit.Stairs(cx0 + 0.25f, cx0 + 1.6f, 2.6f, 5.6f, y, y + rise, 8, "Trim#B2A88F");
            B(cx0 + 0.2f, cx1 - 0.2f, y + rise - 0.16f, y + rise, 5.6f, 7.0f, "Trim#B2A88F", true);
            MapKit.Stairs(cx1 - 1.6f, cx1 - 0.25f, 7.0f, 2.4f, y + rise, y + FH, 8, "Trim#B2A88F");
            B(cx0 + 1.58f, cx0 + 1.66f, y + 0.95f, y + 1.05f, 2.6f, 5.6f, "Metal#4A4A42", false);
            B(cx1 - 1.66f, cx1 - 1.58f, y + rise + 0.95f, y + rise + 1.05f, 2.4f, 7.0f, "Metal#4A4A42", false);
            // the light over the landing, and the cover a fight in the stairwell needs
            B(mx - 0.12f, mx + 0.12f, y + FH - 0.36f, y + FH - 0.26f, 1.1f, 1.34f, "Lamp#FFDCA8", false);
            var l = MapKit.Point(new Vector3(mx, y + FH - 0.55f, 1.2f), 7f, 0.85f, new Color(1f, 0.87f, 0.68f));
            if (f == 1) MapKit.Flicker.Add(l);
            MapKit.CoverBox(cx0 + 0.4f, cx1 - 0.4f, 0.9f, 2.2f, y + 0.1f, 1.0f);
            MapKit.MR(cx0, cx1, z0, 2.4f, 1, f == 0 ? "LOBBY" : "LANDING");
            MapKit.MR(cx0, cx1, 2.4f, 7.0f, 3, "STAIR");
        }
        // ------------------------------------------------------------ the roof
        MapKit.OnFloor(WF + 1, ry, "ROOF");
        B(fx0, fx1, ry - 0.3f, ry, z0, z1, "Trim#ADA38C", true);
        B(cx0, cx1, ry - 0.3f, ry, z0, 2.4f, "Trim#ADA38C", true);
        B(cx0, cx1, ry - 0.3f, ry, 7.0f, z1, "Trim#ADA38C", true);
        B(wx0, wx1, ry, ry + 0.85f, z0, z0 + 0.18f, "Trim#ADA38C", true);
        B(wx0, wx0 + 0.18f, ry, ry + 0.85f, z0, z1, "Trim#ADA38C", true);
        B(wx1 - 0.18f, wx1, ry, ry + 0.85f, z0, z1, "Trim#ADA38C", true);
        // the stair head over the well, with the door out onto the roof
        B(cx0, mx - 0.55f, ry, ry + 2.3f, 2.4f, 2.58f, "Wall#C6BBA2", true);
        B(mx + 0.55f, cx1, ry, ry + 2.3f, 2.4f, 2.58f, "Wall#C6BBA2", true);
        B(mx - 0.55f, mx + 0.55f, ry + 2.15f, ry + 2.3f, 2.4f, 2.58f, "Wall#C6BBA2", true);
        B(cx0, cx0 + 0.15f, ry, ry + 2.3f, 2.58f, 7.0f, "Wall#C6BBA2", true);
        B(cx1 - 0.15f, cx1, ry, ry + 2.3f, 2.58f, 7.0f, "Wall#C6BBA2", true);
        B(cx0, cx1, ry, ry + 2.3f, 6.85f, 7.0f, "Wall#C6BBA2", true);
        B(cx0, cx1, ry + 2.3f, ry + 2.45f, 2.4f, 7.0f, "Trim#ADA38C", true);
        Door(mx - 0.55f, 2.5f, 0f, 1.1f, 2.15f, 96f, ry);
        // tanks, a washing line and an aerial: the roof every Egyptian block has
        for (int i = 0; i < 2; i++)
        {
            float tx = fx0 + 1.2f + i * 2.4f;
            B(tx - 0.65f, tx + 0.65f, ry, ry + 1.5f, z0 + 1.0f, z0 + 2.3f, "Trim#9A9078", true);
            B(tx - 0.7f, tx + 0.7f, ry + 1.5f, ry + 1.58f, z0 + 0.95f, z0 + 2.35f, "Metal#5A5A52", false);
        }
        B(wx0 + 0.6f, wx0 + 0.68f, ry, ry + 1.9f, z0 + 5.0f, z0 + 5.08f, "Metal#4A4A42", false);
        B(wx1 - 0.68f, wx1 - 0.6f, ry, ry + 1.9f, z0 + 5.0f, z0 + 5.08f, "Metal#4A4A42", false);
        B(wx0 + 0.68f, wx1 - 0.68f, ry + 1.86f, ry + 1.88f, z0 + 5.0f, z0 + 5.06f, "Metal#3A3A34", false);
        for (int i = 0; i < 2; i++)
            B(wx0 + 1.4f + i * 2.0f, wx0 + 2.0f + i * 2.0f, ry + 1.15f, ry + 1.86f, z0 + 5.0f, z0 + 5.06f,
              i == 0 ? "Cloth#C7C3B6" : "Cloth#4A6B8A", false);
        MapKit.CoverBox(fx0 + 0.5f, fx0 + 1.9f, z0 + 1.0f, z0 + 2.3f, ry + 0.1f, 1.1f);
    }

    // The walk-up's navigation, added in Nav() after the street grid has cleared the list: the
    // lobby, every landing, every flat, the roof, and the chain of nodes up the stairs.
    static void WalkUpNav(float wx0, float wx1, bool alleyEast)
    {
        float fw = wx1 - wx0 - 3.4f;
        float fx0 = alleyEast ? wx1 - fw : wx0, fx1 = fx0 + fw;
        float cx0 = alleyEast ? wx0 : fx1, cx1 = cx0 + 3.4f;
        float z0 = BuildZ0, z1 = WUZ1, ry = WF * FH;
        float mx = (cx0 + cx1) * 0.5f;
        MapKit.GridAdd(cx0 + 0.3f, cx1 - 0.3f, z0 + 0.3f, 2.4f, 1.5f, 0.14f);
        for (int f = 1; f < WF; f++)
            MapKit.GridAdd(cx0 + 0.3f, cx1 - 0.3f, z0 + 0.3f, 2.3f, 1.5f, f * FH + 0.14f);
        for (int f = 0; f < WF; f++)
            MapKit.GridAdd(fx0 + 0.5f, fx1 - 0.5f, z0 + 0.5f, z1 - 0.5f, 2.4f, f * FH + 0.14f);
        MapKit.GridAdd(wx0 + 0.7f, wx1 - 0.7f, z0 + 0.7f, z1 - 0.7f, 3.0f, ry + 0.14f);
        for (int f = 0; f < WF; f++)
        {
            float y = f * FH, rise = FH * 0.5f;
            MapKit.Waypoints.Add(new Vector3(cx0 + 0.95f, y + 0.3f, 2.9f));
            MapKit.Waypoints.Add(new Vector3(cx0 + 0.95f, y + rise * 0.6f + 0.3f, 4.6f));
            MapKit.Waypoints.Add(new Vector3(mx, y + rise + 0.3f, 6.3f));
            MapKit.Waypoints.Add(new Vector3(cx1 - 0.95f, y + rise * 1.5f + 0.3f, 4.7f));
            MapKit.Waypoints.Add(new Vector3(cx1 - 0.95f, y + FH + 0.3f, 2.9f));
        }
    }

    // a real door leaf on a pivot, the same one the flats and the cafe use
    static void Door(float hx, float hz, float yaw, float width, float height, float open, float y0)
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

    static void Shutter(float x, float w)
    {
        B(x, x + w, 0.5f, 2.6f, BuildZ0 - 0.05f, BuildZ0, "Metal#6A6A62", false);
        for (float y = 0.6f; y < 2.6f; y += 0.18f)
            B(x, x + w, y, y + 0.05f, BuildZ0 - 0.09f, BuildZ0 - 0.05f, "Metal#55554E", false);
    }

    // ---------------------------------------------------------------- the cafe
    // Open to the street along its whole front, five tables, the counter at the back, the fans over
    // it, and an outside stair up the side alley to the terrace on the roof.
    static void Cafe()
    {
        B(CX0, CX1, 0f, 0.04f, CZ0, CZ1, "Tile#8E8878", true);
        // the walls: two sides, the back, and a pier at each end of the open front
        B(CX0, CX0 + 0.4f, 0f, CH, CZ0, CZ1, "Wall#C6BBA2", true);
        B(CX1 - 0.4f, CX1, 0f, CH, CZ0, CZ1, "Wall#C6BBA2", true);
        B(CX0, CX1, 0f, CH, CZ1 - 0.4f, CZ1, "Wall#C6BBA2", true);
        B(CX0, CX0 + 1.8f, 0f, CH, CZ0, CZ0 + 0.35f, "Wall#C6BBA2", true);
        B(CX1 - 1.8f, CX1, 0f, CH, CZ0, CZ0 + 0.35f, "Wall#C6BBA2", true);
        // the ceiling, which is also the terrace floor, with its parapet
        B(CX0, CX1, CH, CH + 0.3f, CZ0, CZ1, "Trim#B7AC92", true);
        B(CX0, CX1, CH + 0.3f, CH + 1.1f, CZ0, CZ0 + 0.18f, "Wall#B0A48C", false);
        B(CX0, CX1, CH + 0.3f, CH + 1.1f, CZ1 - 0.18f, CZ1, "Wall#B0A48C", false);
        B(CX0, CX0 + 0.18f, CH + 0.3f, CH + 1.1f, CZ0, CZ1, "Wall#B0A48C", false);
        // the east parapet is in two runs: the gap between them is where the outside stair comes up
        B(CX1 - 0.18f, CX1, CH + 0.3f, CH + 1.1f, CZ0, 6.8f, "Wall#B0A48C", false);
        B(CX1 - 0.18f, CX1, CH + 0.3f, CH + 1.1f, 8.7f, CZ1, "Wall#B0A48C", false);
        // the counter along the back wall, with the coffee machine and the shelves of glasses
        B(CX0 + 0.6f, CX1 - 4.4f, 0f, 1.05f, CZ1 - 1.5f, CZ1 - 0.9f, "Wood#7A5B39", true);
        B(CX0 + 0.5f, CX1 - 4.3f, 1.05f, 1.12f, CZ1 - 1.6f, CZ1 - 0.8f, "Trim#D8D2C4", true);
        B(CX1 - 6.4f, CX1 - 5.0f, 1.12f, 1.75f, CZ1 - 1.45f, CZ1 - 1.0f, "Metal#9AA0A6", false);
        for (int s = 0; s < 2; s++)
            B(CX0 + 0.8f, CX1 - 4.0f, 1.75f + s * 0.5f, 1.80f + s * 0.5f, CZ1 - 0.95f, CZ1 - 0.85f, "Wood#6B4E33", false);
        // the kitchen at the east end, behind its door
        // the kitchen wall, in two runs with the door's gap between them
        B(CX1 - 4.4f, CX1 - 4.1f, 0f, CH, CZ0 + 0.35f, CZ1 - 3.8f, "Wall#D8CEB4", true);
        B(CX1 - 4.4f, CX1 - 4.1f, 0f, CH, CZ1 - 2.6f, CZ1 - 1.6f, "Wall#D8CEB4", true);
        B(CX1 - 4.4f, CX1 - 1.8f, 0f, CH, CZ0, CZ0 + 0.35f, "Wall#C6BBA2", true);   // and shut off the street
        CafeDoor(CX1 - 4.4f, CZ1 - 3.2f);
        // and the kitchen itself: a worktop down the east wall, a fridge, a stove and a shelf
        B(CX1 - 1.0f, CX1 - 0.4f, 0f, 0.9f, CZ0 + 0.6f, CZ1 - 2.0f, "Wood#7A5B39", true);
        B(CX1 - 1.0f, CX1 - 0.4f, 0.9f, 0.96f, CZ0 + 0.5f, CZ1 - 1.9f, "Trim#D8D2C4", true);
        B(CX1 - 2.0f, CX1 - 1.1f, 0f, 1.9f, CZ1 - 2.4f, CZ1 - 1.7f, "Metal#B9BDC0", true);
        B(CX1 - 2.1f, CX1 - 1.2f, 0f, 0.85f, CZ0 + 0.7f, CZ0 + 1.6f, "Metal#8E9296", true);
        B(CX1 - 3.4f, CX1 - 1.2f, 1.6f, 1.75f, CZ0 + 0.5f, CZ0 + 0.9f, "Wood#6B4E33", false);
        // five tables in two rows, each with its chairs
        for (int i = 0; i < 3; i++) CafeTable(CX0 + 3.6f + i * 3.4f, CZ0 + 3.2f);
        for (int i = 0; i < 2; i++) CafeTable(CX0 + 5.8f + i * 4.4f, CZ0 + 6.0f);
        // two fans, three lights, and the warm wash over the counter
        for (int i = 0; i < 2; i++)
        {
            float fx = CX0 + 6.5f + i * 8.5f, fz = CZ0 + 4.6f;
            B(fx - 0.06f, fx + 0.06f, CH - 0.75f, CH, fz - 0.06f, fz + 0.06f, "Metal#8A8A80", false);
            for (int b = 0; b < 3; b++)
            {
                float a = b * 2.0944f;
                float dx = Mathf.Cos(a) * 0.6f, dz = Mathf.Sin(a) * 0.6f;
                B(fx + dx - 0.18f, fx + dx + 0.18f, CH - 0.78f, CH - 0.72f, fz + dz - 0.18f, fz + dz + 0.18f, "Wood#6B4E33", false);
            }
        }
        for (int i = 0; i < 3; i++)
            MapKit.Point(new Vector3(CX0 + 4.5f + i * 6.5f, CH - 0.4f, CZ0 + 4.4f), 8f, 0.85f, new Color(1f, 0.84f, 0.6f));
        MapKit.Point(new Vector3((CX0 + CX1) * 0.5f, 1.9f, CZ1 - 1.3f), 5f, 0.7f, new Color(1f, 0.9f, 0.75f));
        // the terrace: three tables and their chairs, over the sea
        for (int i = 0; i < 3; i++) CafeTable(CX0 + 3.5f + i * 5.2f, CZ0 + 3.0f, CH + 0.3f);
        MapKit.Point(new Vector3((CX0 + CX1) * 0.5f, CH + 2.4f, CZ0 + 3f), 9f, 0.7f, new Color(1f, 0.8f, 0.55f));
        // the outside stair up the side alley, and its door onto the terrace
        MapKit.Stairs(CX1 + 0.2f, CX1 + 1.4f, CZ0 + 1.0f, CZ1 - 0.5f, 0f, CH + 0.3f, 14, "Trim#B7AC92");
        B(CX1, CX1 + 0.2f, CH + 0.3f, CH + 0.4f, CZ0 + 0.6f, CZ1 - 0.2f, "Trim#C4B89E", false);
    }

    static void CafeTable(float x, float z, float y = 0f)
    {
        B(x - 0.45f, x + 0.45f, y + 0.72f, y + 0.78f, z - 0.45f, z + 0.45f, "Wood#8E6A44", true);
        B(x - 0.06f, x + 0.06f, y, y + 0.72f, z - 0.06f, z + 0.06f, "Metal#5A5A52", false);
        for (int s = -1; s <= 1; s += 2)
        {
            float cz = z + s * 0.72f;
            B(x - 0.24f, x + 0.24f, y + 0.42f, y + 0.47f, cz - 0.24f, cz + 0.24f, "Wood#6B4E33", true);
            B(x - 0.24f, x + 0.24f, y + 0.47f, y + 0.90f, cz + s * 0.18f - 0.03f, cz + s * 0.18f + 0.03f, "Wood#6B4E33", false);
            for (int t = -1; t <= 1; t += 2)
                B(x + t * 0.20f - 0.03f, x + t * 0.20f + 0.03f, y, y + 0.42f, cz - 0.20f, cz + 0.20f, "Metal#5A5A52", false);
        }
    }

    static void CafeDoor(float x, float z)
    {
        MapKit.DoorMark(x, z);
        var pivot = new GameObject("DoorPivot");
        pivot.transform.SetParent(MapKit.Root, false);
        pivot.transform.position = new Vector3(x, 0f, z);
        pivot.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
        var leaf = GameObject.CreatePrimitive(PrimitiveType.Cube);
        leaf.name = "DoorLeaf";
        leaf.transform.SetParent(pivot.transform, false);
        leaf.transform.localPosition = new Vector3(0.5f, 1.05f, 0f);
        leaf.transform.localScale = new Vector3(1.0f, 2.1f, 0.09f);
        var r = leaf.GetComponent<Renderer>();
        var m = Resources.Load<Material>("FpsMats/Wood");
        if (m != null && r != null) r.sharedMaterial = m;
        var d = pivot.AddComponent<DistrictDoor>();
        d.openAngle = 96f;
    }

    // ---------------------------------------------------------------- nav, spawns, map
    static void Nav()
    {
        // the walk and the road first: Grid clears the list
        MapKit.Grid(X0 + 3f, X1 - 3f, PromZ + 1.2f, RoadZ1 - 0.8f, 4f, 0.12f);
        // the two walk-ups, after the grid has cleared the node list
        WalkUpNav(-36f, -27f, true);
        WalkUpNav(47f, 56f, false);
        MapKit.GridAdd(X0 + 3f, X1 - 3f, PromZ + 0.8f, PromEndZ - 0.4f, 4f, 0.12f);
        MapKit.GridAdd(X0 + 3f, X1 - 3f, PaveZ, BuildZ0 - 0.4f, 5f, 0.20f);
        // the cafe floor, and the terrace above it
        MapKit.GridAdd(CX0 + 0.8f, CX1 - 0.8f, CZ0 + 0.8f, CZ1 - 1.8f, 2.6f, 0.14f);
        MapKit.GridAdd(CX0 + 0.6f, CX1 - 0.6f, CZ0 + 0.6f, CZ1 - 0.6f, 3.0f, CH + 0.4f);
        // the rocks at the foot of the wall, reachable by the steps
        MapKit.GridAdd(-38f, -30f, WallZ - 2.4f, WallZ - 0.6f, 2.2f, -0.75f);
        MapKit.GridAdd(18f, 26f, WallZ - 2.4f, WallZ - 0.6f, 2.2f, -0.75f);
        // the stair up the alley, in its own chain so the squad can follow him onto the roof
        MapKit.Waypoints.Add(new Vector3(CX1 + 0.8f, 0.3f, CZ0 + 1.4f));
        MapKit.Waypoints.Add(new Vector3(CX1 + 0.8f, 1.6f, CZ0 + 3.4f));
        MapKit.Waypoints.Add(new Vector3(CX1 + 0.8f, 3.0f, CZ0 + 5.4f));
        MapKit.Waypoints.Add(new Vector3(CX1 + 0.8f, CH + 0.5f, CZ1 - 0.8f));
        // the steps down to the rocks, both gaps
        for (int i = 0; i < 2; i++)
        {
            float xc = i == 0 ? -34f : 22f;
            MapKit.Waypoints.Add(new Vector3(xc, 0.2f, WallZ + 0.6f));
            MapKit.Waypoints.Add(new Vector3(xc, -0.4f, WallZ - 1.2f));
            MapKit.Waypoints.Add(new Vector3(xc, -0.75f, WallZ - 2.2f));
        }
        MapKit.FlushCovers();
    }

    static void SpawnsAndMap()
    {
        // the places a fight happens: the cafe, the kiosk, the steps, the fish stall
        MapKit.Spawn(CX0 + 5f, CZ0 + 4f, 0.14f);
        MapKit.Spawn(CX0 + 12f, CZ0 + 6f, 0.14f);
        MapKit.Spawn(CX0 + 8f, CZ0 + 2.4f, CH + 0.4f);
        MapKit.Spawn(-2f, -11.6f, 0.12f);
        MapKit.Spawn(34f, -11.6f, 0.12f);
        MapKit.Spawn(14f, -11.2f, 0.12f);
        MapKit.Spawn(-34f, -14.4f, 0.12f);
        MapKit.Spawn(22f, -14.4f, 0.12f);
        MapKit.Spawn(-30f, -4f, 0.12f);
        MapKit.Spawn(6f, -3.6f, 0.12f);
        MapKit.Spawn(48f, -12f, 0.12f);
        MapKit.Spawn(-52f, -12.4f, 0.12f);

        // the map picture, in the order the minimap draws it: water, then the walk, then the blocks.
        // Everything here is the ground floor; the walk-ups and the terrace have floors of their own.
        MapKit.OnFloor(0, 0f, "GROUND");
        MapKit.MR(X0, X1, WallZ - 12f, WallZ - 1.4f, 9, "SEA");
        MapKit.MR(X0, X1, WallZ - 2.4f, PromZ, 1, null);   // the wall and the rocks under it
        MapKit.MR(X0, X1, PromZ, PromEndZ, 5, null);
        MapKit.MR(X0, X1, RoadZ0, RoadZ1, 1, null);
        MapKit.MR(X0, X1, KerbZ, BuildZ0, 1, null);
        MapKit.MR(X0 - 2f, -27f, BuildZ0, BuildZ1, 0, null);
        MapKit.MR(-24f, -8f, BuildZ0, BuildZ1, 0, null);
        MapKit.MR(-5f, 22f, BuildZ0, BuildZ1, 0, null);
        MapKit.MR(25f, 44f, BuildZ0, BuildZ1, 0, null);
        MapKit.MR(47f, X1, BuildZ0, BuildZ1, 0, null);
        MapKit.MR(CX0, CX1, CZ0, CZ1, 7, "CAFE");
        MapKit.MR(-3.6f, -0.4f, -11.8f, -9.4f, 7, null);
        MapKit.MR(32.4f, 35.6f, -11.8f, -9.4f, 7, null);
        MapKit.MR(12f, 16f, -11.5f, -10.1f, 6, null);
        // the terrace over the cafe is its own floor on the map, the way the building's floors are,
        // so standing up there shows the terrace and not the room below it
        MapKit.OnFloor(2, CH + 0.3f, "TERRACE");
        MapKit.MR(CX0, CX1, CZ0, CZ1, 5, "TERRACE");
    }
}
