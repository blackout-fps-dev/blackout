using System.Collections.Generic;
using UnityEngine;

// ============================================================ MAP 1  STREET
// The corridor from the video: 120 x 26 m, one long open middle, cover hugging both walls, a cordon
// at the player's end and the overpass closing the far end. It is the map he already knows by eye.
public static class StreetMap
{
    public static Vector3 PlayerStart = new Vector3(-52f, 0.1f, 0f);
    public static float PlayerYaw = 90f;
    public static Bounds Walkable = new Bounds(Vector3.zero, new Vector3(128f, 26f, 34f));
    public static List<MapRect> Map { get { return MapKit.Map; } }
    public static List<Vector3> Spawns { get { return MapKit.Spawns; } }
    public static List<Vector3> Waypoints { get { return MapKit.Waypoints; } }
    public static List<Light> Flicker { get { return MapKit.Flicker; } }

    const float HX = 60f, HZ = 13f;

    public static GameObject Build()
    {
        MapKit.Begin("STREET");
        MapKit.Slab(-HX - 4f, HX + 4f, -HZ - 4f, HZ + 4f, "Asphalt");
        // kerbs and pavement either side, so the street has a section rather than being a flat box
        foreach (float s in new[] { -1f, 1f })
        {
            MapKit.B(-HX, HX, 0f, 0.16f, s * HZ - 2.2f, s * HZ, "Concrete2");
            MapKit.B(-HX, HX, 0.16f, 0.17f, s * HZ - 2.2f, s * HZ - 2.05f, "Lamp#C9B27A", false);
        }
        // building faces along both sides: seven blocks each, different heights, so the corridor is not
        // two flat walls and the skyline breaks up
        float[] hts = { 12f, 18f, 9f, 22f, 14f, 11f, 19f };
        for (int i = 0; i < 7; i++)
        {
            float x0 = -HX + i * 17f + 0.5f, x1 = x0 + 16f;
            MapKit.Building(x0, x1, HZ, HZ + 8f, hts[i], i % 2 == 0 ? "Plaster#6E6A63" : "Brick#6B4A3A");
            MapKit.Building(x0, x1, -HZ - 8f, -HZ, hts[(i + 3) % 7], i % 2 == 0 ? "Brick#6B4A3A" : "Plaster#6E6A63");
        }
        // the far end: the overpass deck closing the street, with a pier you can hide behind
        MapKit.B(-HX, HX, 0f, 6.4f, HZ + 1f, HZ + 12f, "Concrete");
        MapKit.B(-HX, HX, 6.4f, 7.6f, HZ - 1.5f, HZ + 12f, "Concrete2");
        MapKit.B(HX - 6f, HX - 2f, 0f, 6.4f, HZ - 6f, HZ + 1f, "Concrete");
        // the near end: a cordon, barriers across the road, one gap in the middle
        foreach (float bx in new[] { -30f, -20f, -10f, 6f, 16f, 26f })
            MapKit.Barrier(bx - 2.2f, bx + 2.2f, -HZ + 2f, -HZ + 2.8f);
        MapKit.B(-HX, -32f, 0f, 1.1f, -HZ + 2f, -HZ + 2.8f, "Concrete");
        MapKit.B(28f, HX, 0f, 1.1f, -HZ + 2f, -HZ + 2.8f, "Concrete");
        // parked cars along both kerbs: waist-high cover at a readable spacing
        for (int i = 0; i < 9; i++)
        {
            float x = -46f + i * 12f;
            MapKit.Car(x, HZ - 3.6f, 0f, i % 3 == 0 ? "Plaster#2E4A6B" : "Plaster#7A2E22");
            MapKit.Car(x + 6f, -HZ + 3.6f, 180f, i % 2 == 0 ? "Plaster#3A3A3A" : "Plaster#5E6B2E");
        }
        // a kiosk and a bus shelter mid-street, the two pieces of hard cover in the open
        MapKit.B(4f, 10f, 0f, 2.9f, -2.2f, 2.2f, "Plaster#CFE0D6");
        MapKit.B(3.6f, 10.4f, 2.9f, 3.2f, -2.6f, 2.6f, "Roof");
        MapKit.B(-26f, -18f, 2.6f, 2.8f, 2.4f, 3.2f, "Glass#22303C", false);
        foreach (float sx in new[] { -26f, -18f })
            MapKit.B(sx - 0.1f, sx + 0.1f, 0f, 2.6f, 2.4f, 2.6f, "Metal");
        // bins, tyres, rubble: soft cover in the middle where the fight actually happens
        for (int i = 0; i < 14; i++)
        {
            float x = -48f + i * 7.3f, z = (i % 2 == 0 ? 1f : -1f) * (3.5f + (i % 3) * 2.2f);
            MapKit.Crate(x, z, 0.55f + (i % 3) * 0.15f);
        }
        MapKit.Barrels(-40f, 6f, 4);
        MapKit.Barrels(34f, -6f, 3, false);
        // street lamps down the middle of the pavement
        for (float x = -48f; x <= 48f; x += 16f) { MapKit.Lamp(x, HZ - 1.2f); MapKit.Lamp(x + 8f, -HZ + 1.2f); }
        // lane markings: flat, no collision
        for (float x = -HX; x < HX; x += 8f) MapKit.B(x, x + 4f, 0.02f, 0.03f, -0.12f, 0.12f, "Lamp", false);

        MapKit.Grid(-HX + 2f, HX - 2f, -HZ + 2f, HZ - 2f, 10f);
        MapKit.MR(-HX, HX, -HZ, HZ, 1, "STREET");
        MapKit.MR(-HX, HX, HZ, HZ + 8f, 0, "BUILDINGS");
        MapKit.MR(-HX, HX, -HZ - 8f, -HZ, 0, "BUILDINGS");

        MapKit.Spawn(-40f, 9f); MapKit.Spawn(-24f, -9f); MapKit.Spawn(-8f, 9f);
        MapKit.Spawn(12f, -9f); MapKit.Spawn(30f, 9f); MapKit.Spawn(44f, -9f);
        return MapKit.End();
    }
}

// ============================================================ MAP 2  CITY SQUARE
// The open one: a 120 x 120 m plaza with a fountain in the middle and building blocks round the edge.
// Everything is visible from everywhere, so the fight is about the cover islands and the arcade.
public static class SquareMap
{
    public static Vector3 PlayerStart = new Vector3(0f, 0.1f, -52f);
    public static float PlayerYaw = 0f;
    public static Bounds Walkable = new Bounds(Vector3.zero, new Vector3(128f, 30f, 128f));
    public static List<MapRect> Map { get { return MapKit.Map; } }
    public static List<Vector3> Spawns { get { return MapKit.Spawns; } }
    public static List<Vector3> Waypoints { get { return MapKit.Waypoints; } }
    public static List<Light> Flicker { get { return MapKit.Flicker; } }

    const float H = 60f;

    public static GameObject Build()
    {
        MapKit.Begin("SQUARE");
        MapKit.Slab(-H - 10f, H + 10f, -H - 10f, H + 10f, "Concrete2");
        // paving in bands, so a 120 m slab does not read as a grey field
        for (float z = -H; z < H; z += 12f)
            MapKit.B(-H, H, 0f, 0.02f, z, z + 6f, "Concrete", false);
        // the fountain: a raised ring with a plinth, dead centre, the one piece of hard cover you can
        // circle. Built from boxes in a ring so it has no round-mesh cost.
        for (int i = 0; i < 16; i++)
        {
            float a = i * Mathf.PI * 2f / 16f;
            float x = Mathf.Cos(a) * 7.5f, z = Mathf.Sin(a) * 7.5f;
            MapKit.Box(new Vector3(x, 0.45f, z), new Vector3(3.1f, 0.9f, 1.2f), "Concrete", Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f));
        }
        MapKit.B(-1.6f, 1.6f, 0f, 3.4f, -1.6f, 1.6f, "Concrete");
        MapKit.B(-2.4f, 2.4f, 3.4f, 3.8f, -2.4f, 2.4f, "Concrete2", false);
        MapKit.B(-6.2f, 6.2f, 0.9f, 0.95f, -6.2f, 6.2f, "Lamp#2E6B8C", false);
        // eight cover islands: planters with a bench, evenly spread, so no lane is safe
        for (int i = 0; i < 8; i++)
        {
            float a = i * Mathf.PI * 2f / 8f + 0.39f;
            float x = Mathf.Cos(a) * 26f, z = Mathf.Sin(a) * 26f;
            MapKit.B(x - 3.2f, x + 3.2f, 0f, 0.9f, z - 3.2f, z + 3.2f, "Concrete");
            MapKit.B(x - 2.8f, x + 2.8f, 0.9f, 1.0f, z - 2.8f, z + 2.8f, "Brick#4A3B2E", false);
            MapKit.Crate(x - 1.6f, z + 4.6f, 0.7f);
            MapKit.Crate(x + 1.8f, z - 4.4f, 0.6f);
        }
        // the arcade: a colonnade round the whole square, walkable, and the only deep shade on the map
        for (int i = 0; i < 4; i++)
        {
            float s = (i % 2 == 0) ? 1f : -1f;
            bool ns = i < 2;
            for (float t = -52f; t <= 52f; t += 8f)
            {
                float x = ns ? t : s * 54f, z = ns ? s * 54f : t;
                MapKit.Column(x, z, 7.2f, 0.55f, "Plaster#9A958C");
            }
            if (ns) MapKit.B(-H, H, 7.2f, 7.9f, s * 54f - 3.5f, s * 54f + 3.5f, "Roof", false);
            else MapKit.B(s * 54f - 3.5f, s * 54f + 3.5f, 7.2f, 7.9f, -H, H, "Roof", false);
        }
        // building blocks outside the arcade: the boundary, four long facades with gaps at the corners
        for (int i = 0; i < 4; i++)
        {
            float s = (i % 2 == 0) ? 1f : -1f;
            bool ns = i < 2;
            for (float t = -52f; t < 52f; t += 26f)
            {
                float hh = 14f + ((int)(t + 52f) % 3) * 5f;
                if (ns) MapKit.Building(t + 0.6f, t + 25f, s * 62f, s * 74f, hh);
                else MapKit.Building(s * 62f, s * 74f, t + 0.6f, t + 25f, hh);
            }
        }
        // a bus shelter and two parked cars at the south edge, the approach he spawns on
        MapKit.B(-8f, -1f, 0f, 2.7f, -50f, -46f, "Glass#22303C");
        MapKit.B(-8.4f, -0.6f, 2.7f, 2.95f, -50.4f, -45.6f, "Roof", false);
        MapKit.Car(-18f, -48f, 90f); MapKit.Car(16f, 48f, 90f, "Plaster#2E4A6B");
        for (float x = -44f; x <= 44f; x += 22f) { MapKit.Lamp(x, -56f); MapKit.Lamp(x, 56f); }

        MapKit.Grid(-H + 4f, H - 4f, -H + 4f, H - 4f, 10f);
        MapKit.MR(-H, H, -H, H, 1, "PLAZA");
        MapKit.MR(-H, H, H, H + 14f, 0, "BLOCKS");
        MapKit.MR(-H, H, -H - 14f, -H, 0, "BLOCKS");
        MapKit.MR(-7.5f, 7.5f, -7.5f, 7.5f, 0, "FOUNTAIN");

        MapKit.Spawn(-30f, -40f); MapKit.Spawn(30f, -40f); MapKit.Spawn(-44f, 10f);
        MapKit.Spawn(44f, 10f); MapKit.Spawn(-20f, 40f); MapKit.Spawn(20f, 40f);
        return MapKit.End();
    }
}

// ============================================================ MAP 3  PORT
// The one he asked for: a long quay on the water, container alleys, gantry cranes overhead, a ship
// at one end. Open and long along the quay, close quarters inside the stacks, and the water is a
// real drop - the kill plane in Level is what makes it one.
public static class PortMap
{
    public static Vector3 PlayerStart = new Vector3(-56f, 0.1f, 6f);
    public static float PlayerYaw = 90f;
    public static Bounds Walkable = new Bounds(Vector3.zero, new Vector3(150f, 40f, 84f));
    public static List<MapRect> Map { get { return MapKit.Map; } }
    public static List<Vector3> Spawns { get { return MapKit.Spawns; } }
    public static List<Vector3> Waypoints { get { return MapKit.Waypoints; } }
    public static List<Light> Flicker { get { return MapKit.Flicker; } }

    const float HX = 70f;      // 140 m along the quay
    const float QZ = 20f;      // quay edge, water beyond
    const float BZ = -30f;     // warehouse wall inland

    public static GameObject Build()
    {
        MapKit.Begin("PORT");
        // the quay slab, and the water 2.6 m below it: the edge is the drop
        MapKit.Slab(-HX, HX, BZ - 2f, QZ, "Concrete2");
        MapKit.Water(-HX - 30f, HX + 30f, QZ, QZ + 60f, -2.6f);
        // the quay edge itself: a low kerb with a painted stripe, so the drop reads before you reach it
        MapKit.B(-HX, HX, -2.6f, 0.12f, QZ - 0.5f, QZ, "Concrete");
        MapKit.B(-HX, HX, 0.12f, 0.14f, QZ - 1.4f, QZ - 0.5f, "Lamp#D8B23A", false);
        for (float x = -HX + 8f; x < HX; x += 12f) MapKit.Bollard(x, QZ - 1.9f);
        // mooring lines from the bollards down to the water, so the edge is not bare
        for (float x = -HX + 8f; x < HX; x += 24f)
            MapKit.Box(new Vector3(x, -0.9f, QZ - 0.2f), new Vector3(0.1f, 3.4f, 0.1f), "Dark", Quaternion.Euler(34f, 0f, 0f), false);

        // the ship, moored along the eastern half of the quay
        MapKit.ShipHull(18f, HX - 2f, QZ + 3f, QZ + 17f, 3.4f);
        // its gangway: a ramp up to the deck, the high ground on this map
        MapKit.Ramp(HX - 22f, HX - 18f, QZ - 0.5f, QZ + 3.5f, 0f, 3.4f, "Metal#3A4A5C");

        // inland: the container terminal wall and a warehouse front, so the map has two hard edges
        MapKit.Building(-HX, HX, BZ - 10f, BZ, 16f, "Metal#3A4A5C", 4f);
        for (float x = -HX + 6f; x < HX; x += 18f) MapKit.B(x, x + 2.6f, 0f, 5.4f, BZ - 0.2f, BZ + 0.2f, "Metal#D08A2E", false);

        // the container stacks: two rows of four, alleys 9 m wide between them, 6 m lanes along them
        float[] stackZ = { 12f, 2f, -10f, -22f };
        for (int r = 0; r < 4; r++)
            for (int c = 0; c < 6; c++)
            {
                float x = -56f + c * 19f;
                if (r == 3 && c >= 4) continue;                     // leave the east corner open
                bool tall = ((r + c) % 3 == 0);
                if (tall) MapKit.ContainerStackModel(x, stackZ[r], 0f);
                else MapKit.ContainerModel(x, stackZ[r], 0f);
            }
        // three gantry cranes spanning the quay: silhouettes overhead and sightline breaks
        foreach (float cx in new[] { -40f, 0f, 40f }) MapKit.Crane(cx, 4f, 26f, 90f, 15f);

        // the yard clutter: pallets, barrels, crates, a reach stacker and two trucks
        MapKit.Truck(-24f, 16f, 90f, "Plaster#2E4A6B");
        MapKit.Truck(6f, -25f, 0f, "Plaster#7A2E22");
        MapKit.B(-34f, -30f, 0f, 3.2f, -18f, -14f, "Metal#D08A2E");     // reach stacker body
        MapKit.B(-33.4f, -30.6f, 3.2f, 3.9f, -17.6f, -14.4f, "Glass#1A2228", false);
        for (int i = 0; i < 12; i++)
        {
            float x = -60f + i * 10.5f, z = -2f + (i % 3) * 3f;
            MapKit.Pallet(x, z);
            if (i % 2 == 0) MapKit.Crate(x + 1.6f, z + 1.2f, 0.6f);
        }
        MapKit.Barrels(-64f, 14f, 5, false);
        MapKit.Barrels(52f, -26f, 4);
        // floodlight masts along the inland wall
        for (float x = -60f; x <= 60f; x += 24f)
        {
            MapKit.B(x - 0.14f, x + 0.14f, 0f, 12f, BZ + 1f, BZ + 1.3f, "Metal#2D3A40");
            MapKit.B(x - 0.8f, x + 0.8f, 11.6f, 12.4f, BZ + 0.7f, BZ + 1.4f, "Metal#2D3A40", false);
        }

        MapKit.Grid(-HX + 3f, HX - 3f, BZ + 2f, QZ - 2f, 10f);
        MapKit.MR(-HX, HX, BZ, QZ, 1, "QUAY");
        MapKit.MR(-HX, HX, QZ, QZ + 17f, 2, "WATER");
        MapKit.MR(-HX, HX, BZ - 10f, BZ, 0, "TERMINAL");

        MapKit.Spawn(-60f, -20f); MapKit.Spawn(-30f, 16f); MapKit.Spawn(4f, -18f);
        MapKit.Spawn(34f, 14f); MapKit.Spawn(58f, -8f); MapKit.Spawn(20f, -26f);
        return MapKit.End();
    }
}


// ============================================================ MAP 4  WAREHOUSE
// One big shed: 120 x 60 m, five racking rows making six aisles, a cross aisle in the middle, a
// catwalk along the west end and a loading door at each end. Long straight lanes, close cover.
public static class WarehouseMap
{
    public static Vector3 PlayerStart = new Vector3(-54f, 0.1f, 0f);
    public static float PlayerYaw = 90f;
    public static Bounds Walkable = new Bounds(Vector3.zero, new Vector3(128f, 24f, 68f));
    public static List<MapRect> Map { get { return MapKit.Map; } }
    public static List<Vector3> Spawns { get { return MapKit.Spawns; } }
    public static List<Vector3> Waypoints { get { return MapKit.Waypoints; } }
    public static List<Light> Flicker { get { return MapKit.Flicker; } }

    const float HX = 60f, HZ = 30f, HH = 9f;

    public static GameObject Build()
    {
        MapKit.Begin("WAREHOUSE");
        MapKit.Slab(-HX, HX, -HZ, HZ, "Concrete2");
        // the shell: four walls, a roof, and a door gap at each end
        MapKit.B(-HX, HX, 0f, HH, HZ, HZ + 0.6f, "Metal#3A4A5C");
        MapKit.B(-HX, HX, 0f, HH, -HZ - 0.6f, -HZ, "Metal#3A4A5C");
        MapKit.B(-HX - 0.6f, -HX, 0f, HH, -HZ, -8f, "Metal#3A4A5C");
        MapKit.B(-HX - 0.6f, -HX, 0f, HH, 8f, HZ, "Metal#3A4A5C");
        MapKit.B(-HX - 0.6f, -HX, 7f, HH, -8f, 8f, "Metal#3A4A5C");
        MapKit.B(HX, HX + 0.6f, 0f, HH, -HZ, -8f, "Metal#3A4A5C");
        MapKit.B(HX, HX + 0.6f, 0f, HH, 8f, HZ, "Metal#3A4A5C");
        MapKit.B(HX, HX + 0.6f, 7f, HH, -8f, 8f, "Metal#3A4A5C");
        MapKit.B(-HX, HX, HH, HH + 0.5f, -HZ - 0.6f, HZ + 0.6f, "Roof");
        // skylight strips in the roof, so the shed is not a black box
        for (float z = -24f; z <= 24f; z += 12f) MapKit.B(-HX + 4f, HX - 4f, HH + 0.5f, HH + 0.56f, z, z + 2.5f, "Lamp#CFE0E8", false);
        // five racking rows along the length, six aisles between them
        foreach (float z in new[] { -25f, -15f, -5f, 5f, 15f, 25f })
        {
            if (z > 20f || z < -20f) { MapKit.Rack(-HX + 8f, -6f, z - 1.3f, z + 1.3f, 4.6f); MapKit.Rack(6f, HX - 8f, z - 1.3f, z + 1.3f, 4.6f); }
            else MapKit.Rack(-HX + 8f, HX - 8f, z - 1.3f, z + 1.3f, 4.6f);
        }
        // the cross aisle in the middle stays clear: that is where the fight happens
        for (int i = 0; i < 10; i++)
        {
            float x = -48f + i * 10.6f;
            MapKit.Pallet(x, -10.4f); MapKit.Crate(x + 2f, -10.2f, 0.65f);
            MapKit.Pallet(x, 10.4f); MapKit.Crate(x + 2f, 10.2f, 0.6f);
        }
        MapKit.Barrels(-52f, -12f, 4); MapKit.Barrels(50f, 12f, 4, false);
        // the catwalk: a raised walkway along the west end, reached by stairs, looking down the aisles
        MapKit.B(-HX, -HX + 6f, 4.6f, 4.9f, -HZ, HZ, "Metal#3A4A5C");
        MapKit.B(-HX, -HX + 0.3f, 4.9f, 6f, -HZ, HZ, "Metal#3A4A5C", false);
        MapKit.Stairs(-HX + 2f, -HX + 5f, -HZ + 4f, -HZ + 12f, 0f, 4.6f, 12, "Metal#3A4A5C");
        MapKit.Stairs(-HX + 2f, -HX + 5f, HZ - 12f, HZ - 4f, 0f, 4.6f, 12, "Metal#3A4A5C");
        // a forklift and two trucks at the doors: cover where the entrances are
        MapKit.B(40f, 44f, 0f, 2.2f, 4f, 7f, "Metal#D08A2E");
        MapKit.B(40.2f, 43.8f, 2.2f, 2.5f, 4.2f, 6.8f, "Dark", false);
        MapKit.Truck(-20f, -24f, 90f, "Plaster#2E4A6B");
        MapKit.Truck(24f, 24f, 90f, "Plaster#7A2E22");
        MapKit.Grid(-HX + 3f, HX - 3f, -HZ + 3f, HZ - 3f, 7f);
        MapKit.GridAdd(-HX + 0.5f, -HX + 5.5f, -HZ + 2f, HZ - 2f, 6f, 5f);
        MapKit.MR(-HX, HX, -HZ, HZ, 1, "SHED");
        MapKit.MR(-HX, HX, HZ, HZ + 0.6f, 0, "WALL");
        MapKit.MR(-HX, HX, -HZ - 0.6f, -HZ, 0, "WALL");
        MapKit.Spawn(-HX + 10f, -20f); MapKit.Spawn(-HX + 10f, 20f); MapKit.Spawn(-20f, -12f);
        MapKit.Spawn(0f, 12f); MapKit.Spawn(24f, -12f); MapKit.Spawn(HX - 10f, 18f);
        return MapKit.End();
    }
}

// ============================================================ MAP 5  MARKET ALLEY
// A zigzag: 140 x 80 m, buildings down both sides, one long wall splitting the space into two
// alleys joined at alternate ends. Short sightlines, stalls as cover, a well at the crossing.
public static class MarketMap
{
    public static Vector3 PlayerStart = new Vector3(-62f, 0.1f, -24f);
    public static float PlayerYaw = 90f;
    public static Bounds Walkable = new Bounds(Vector3.zero, new Vector3(148f, 26f, 88f));
    public static List<MapRect> Map { get { return MapKit.Map; } }
    public static List<Vector3> Spawns { get { return MapKit.Spawns; } }
    public static List<Vector3> Waypoints { get { return MapKit.Waypoints; } }
    public static List<Light> Flicker { get { return MapKit.Flicker; } }

    const float HX = 70f, HZ = 40f;

    public static GameObject Build()
    {
        MapKit.Begin("MARKET");
        MapKit.Slab(-HX, HX, -HZ, HZ, "Concrete");
        for (float z = -HZ; z < HZ; z += 8f) MapKit.B(-HX, HX, 0f, 0.02f, z, z + 4f, "Concrete2", false);
        // buildings down both long sides: the edges of the market
        for (float x = -HX; x < HX; x += 20f)
        {
            MapKit.Building(x + 0.5f, x + 19f, HZ - 8f, HZ, 13f + ((int)(x + HX) % 3) * 4f, "Plaster#8A7E6E");
            MapKit.Building(x + 0.5f, x + 19f, -HZ, -HZ + 8f, 12f + ((int)(x + HX) % 2) * 6f, "Brick#6B4A3A");
        }
        // the splitting wall, with a 14 m gap at alternate ends so the map zigzags
        MapKit.Wall(-HX, -8f, -1.6f, 1.6f, 5.5f, "Brick#5E4A3E");
        MapKit.Wall(8f, HX, -1.6f, 1.6f, 5.5f, "Brick#5E4A3E");
        MapKit.B(-HX, -8f, 5.5f, 6.1f, -1.8f, 1.8f, "Roof", false);
        MapKit.B(8f, HX, 5.5f, 6.1f, -1.8f, 1.8f, "Roof", false);
        // the well at the crossing: the one round piece, and the map's centre
        for (int i = 0; i < 12; i++)
        {
            float a = i * Mathf.PI * 2f / 12f;
            MapKit.Box(new Vector3(Mathf.Cos(a) * 3.4f, 0.4f, Mathf.Sin(a) * 3.4f), new Vector3(1.9f, 0.8f, 1.0f), "Concrete", Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f));
        }
        // stalls: a counter with an awning, in rows down both alleys
        for (int i = 0; i < 9; i++)
        {
            float x = -60f + i * 13f;
            foreach (float s in new[] { -1f, 1f })
            {
                float z = s * (12f + (i % 2) * 5f);
                MapKit.B(x - 2.4f, x + 2.4f, 0f, 1.05f, z - 1.2f, z + 1.2f, "Wood");
                MapKit.B(x - 2.2f, x + 2.2f, 1.05f, 1.15f, z - 1.0f, z + 1.0f, "Brick#4A3B2E", false);
                foreach (float px in new[] { x - 2.2f, x + 2.2f })
                    MapKit.B(px - 0.08f, px + 0.08f, 1.15f, 2.9f, z - 0.08f, z + 0.08f, "Metal");
                MapKit.B(x - 2.6f, x + 2.6f, 2.9f, 3.05f, z - 1.5f, z + 1.5f, (i % 3 == 0) ? "Metal#8C3A2E" : (i % 3 == 1 ? "Metal#2E6B3F" : "Metal#2E4A6B"), false);
                if (i % 2 == 0) MapKit.Crate(x + 3.4f, z + 2.2f, 0.55f);
            }
        }
        // hanging cables across the alleys and lamp posts: the market's ceiling
        for (float x = -56f; x <= 56f; x += 14f)
        {
            MapKit.B(x - 0.05f, x + 0.05f, 6.2f, 6.3f, -HZ + 8f, HZ - 8f, "Dark", false);
            MapKit.Lamp(x, -6f, 6f);
        }
        MapKit.Barrels(-64f, 6f, 4, false); MapKit.Barrels(62f, -6f, 4, false);
        MapKit.Grid(-HX + 3f, HX - 3f, -HZ + 9f, HZ - 9f, 8f);
        MapKit.MR(-HX, HX, -HZ + 8f, HZ - 8f, 1, "MARKET");
        MapKit.MR(-HX, HX, HZ - 8f, HZ, 0, "BUILDINGS");
        MapKit.MR(-HX, HX, -HZ, -HZ + 8f, 0, "BUILDINGS");
        MapKit.Spawn(-64f, 22f); MapKit.Spawn(-40f, -22f); MapKit.Spawn(-16f, 24f);
        MapKit.Spawn(12f, -24f); MapKit.Spawn(40f, 22f); MapKit.Spawn(64f, -20f);
        return MapKit.End();
    }
}

// ============================================================ MAP 6  PARKING GARAGE
// A column grid with cars in the bays, 110 x 70 m, and a ramp up to a partial upper deck. Ground
// floor is open and fast; the deck is high ground over the middle of the map.
public static class GarageMap
{
    public static Vector3 PlayerStart = new Vector3(-50f, 0.1f, 0f);
    public static float PlayerYaw = 90f;
    public static Bounds Walkable = new Bounds(Vector3.zero, new Vector3(118f, 30f, 78f));
    public static List<MapRect> Map { get { return MapKit.Map; } }
    public static List<Vector3> Spawns { get { return MapKit.Spawns; } }
    public static List<Vector3> Waypoints { get { return MapKit.Waypoints; } }
    public static List<Light> Flicker { get { return MapKit.Flicker; } }

    const float HX = 55f, HZ = 35f, DECK = 4.2f;

    public static GameObject Build()
    {
        MapKit.Begin("GARAGE");
        MapKit.Slab(-HX, HX, -HZ, HZ, "Concrete2");
        // perimeter: a low wall you can shoot over, not a building
        MapKit.B(-HX, HX, 0f, 1.1f, HZ - 0.4f, HZ, "Concrete");
        MapKit.B(-HX, HX, 0f, 1.1f, -HZ, -HZ + 0.4f, "Concrete");
        MapKit.B(-HX, -HX + 0.4f, 0f, 1.1f, -HZ, HZ, "Concrete");
        MapKit.B(HX - 0.4f, HX, 0f, 1.1f, -HZ, HZ, "Concrete");
        // the column grid: 12 m bays, the shape you read a garage by
        for (float x = -48f; x <= 48f; x += 12f)
            for (float z = -30f; z <= 30f; z += 12f)
                MapKit.Column(x, z, 3.9f, 0.4f);
        // parked cars in the bays, most bays filled, gaps you can run through
        for (int i = 0; i < 9; i++)
        {
            float x = -48f + i * 12f;
            foreach (float s in new[] { -1f, 1f })
                for (int k = 0; k < 2; k++)
                {
                    if ((i + k + (s > 0 ? 1 : 0)) % 3 == 0) continue;
                    MapKit.Car(x, s * (24f - k * 6f), 90f, k == 0 ? "Plaster#2E4A6B" : "Plaster#7A2E22");
                }
        }
        // the upper deck over the north half, with a parapet and the ramp up to it
        MapKit.B(-HX, HX, DECK - 0.35f, DECK, -HZ, 6f, "Concrete2");
        // the parapet along the deck edge stops either side of the ramp, or it would wall the ramp off
        MapKit.B(-HX, -12f, DECK, DECK + 1.1f, 5.6f, 6f, "Concrete");
        MapKit.B(12f, HX, DECK, DECK + 1.1f, 5.6f, 6f, "Concrete");
        MapKit.B(-HX, -HX + 0.4f, DECK, DECK + 1.1f, -HZ, 6f, "Concrete");
        MapKit.B(HX - 0.4f, HX, DECK, DECK + 1.1f, -HZ, 6f, "Concrete");
        MapKit.Ramp(-12f, 12f, 20f, 6f, 0f, DECK, "Concrete2");
        MapKit.B(-12.6f, -12f, 0f, DECK + 1.1f, 6f, 20f, "Concrete");
        MapKit.B(12f, 12.6f, 0f, DECK + 1.1f, 6f, 20f, "Concrete");
        MapKit.Stairs(-HX + 4f, -HX + 9f, -HZ + 6f, -HZ + 15f, 0f, DECK, 14, "Concrete");
        // on the deck: a few cars and columns, so the high ground has cover of its own
        for (float x = -40f; x <= 40f; x += 16f) { MapKit.Car(x, -18f, 90f, "Plaster#3A3A3A"); MapKit.Column(x + 8f, -6f, DECK + 3.4f, 0.4f); }
        // the stairwell block and the lift core: the only full-height mass on the floor
        MapKit.B(30f, 40f, 0f, DECK + 3.4f, -34f, -26f, "Concrete");
        MapKit.B(44f, 50f, 0f, DECK + 3.4f, -34f, -28f, "Concrete");
        // road markings and ceiling lamps
        for (float x = -50f; x < 50f; x += 6f) MapKit.B(x, x + 3f, 0.02f, 0.03f, -0.1f, 0.1f, "Lamp", false);
        MapKit.Grid(-HX + 4f, HX - 4f, -HZ + 4f, HZ - 4f, 9f);
        MapKit.GridAdd(-HX + 6f, HX - 6f, -HZ + 3f, 3f, 9f, DECK + 0.1f);
        MapKit.MR(-HX, HX, -HZ, HZ, 1, "GARAGE");
        MapKit.MR(-HX, HX, -HZ, 6f, 1, "UPPER DECK");
        MapKit.Spawn(-46f, -26f); MapKit.Spawn(-30f, 26f); MapKit.Spawn(-6f, -26f);
        MapKit.Spawn(18f, 26f); MapKit.Spawn(40f, -22f); MapKit.Spawn(50f, 14f);
        return MapKit.End();
    }
}


// ============================================================ MAP 7  ROOFTOP
// A roof deck: 110 x 80 m at one height, parapet round the edge, AC units and ducts as cover, a
// stairwell penthouse, and two open light wells in the deck. The wells are real drops - there is no
// floor under them and the kill height is what catches you.
public static class RooftopMap
{
    public static Vector3 PlayerStart = new Vector3(-46f, 0.1f, 0f);
    public static float PlayerYaw = 90f;
    public static Bounds Walkable = new Bounds(Vector3.zero, new Vector3(118f, 26f, 88f));
    public static List<MapRect> Map { get { return MapKit.Map; } }
    public static List<Vector3> Spawns { get { return MapKit.Spawns; } }
    public static List<Vector3> Waypoints { get { return MapKit.Waypoints; } }
    public static List<Light> Flicker { get { return MapKit.Flicker; } }

    const float HX = 55f, HZ = 40f;

    public static GameObject Build()
    {
        MapKit.Begin("ROOFTOP");
        // the deck, built as four slabs so the two light wells are holes rather than painted squares
        MapKit.Slab(-HX, -8f, -HZ, HZ, "Concrete2");
        MapKit.Slab(8f, HX, -HZ, HZ, "Concrete2");
        MapKit.Slab(-8f, 8f, -HZ, -10f, "Concrete2");
        MapKit.Slab(-8f, 8f, 10f, HZ, "Concrete2");
        // the void under the wells: nothing to stand on, and the drop below reads as a drop
        MapKit.Water(-8f, 8f, -10f, 10f, -40f);
        // parapet: 1.2 m all the way round, so you can crouch behind the edge but not fall off it
        MapKit.B(-HX, HX, 0f, 1.2f, HZ - 0.35f, HZ, "Concrete");
        MapKit.B(-HX, HX, 0f, 1.2f, -HZ, -HZ + 0.35f, "Concrete");
        MapKit.B(-HX, -HX + 0.35f, 0f, 1.2f, -HZ, HZ, "Concrete");
        MapKit.B(HX - 0.35f, HX, 0f, 1.2f, -HZ, HZ, "Concrete");
        // a lip round each well, so the hole reads before you reach it
        foreach (float s2 in new[] { -1f, 1f })
        {
            MapKit.B(s2 * 8f - 0.3f, s2 * 8f + 0.3f, 0f, 0.5f, -10f, 10f, "Concrete");
            MapKit.B(-8f, 8f, 0f, 0.5f, s2 * 10f - 0.3f, s2 * 10f + 0.3f, "Concrete");
        }
        // the stairwell penthouse: a room you can go into, with one door
        MapKit.B(30f, 46f, 0f, 3.4f, -HZ + 6f, -HZ + 20f, "Plaster#8A7E6E");
        MapKit.B(30f, 46f, 3.4f, 3.7f, -HZ + 5.6f, -HZ + 20.4f, "Roof");
        MapKit.B(37f, 40f, 0f, 2.4f, -HZ + 20f, -HZ + 20.4f, "Dark", false);
        // AC units and ducts: the cover. Low boxes you can shoot over and tall ones you cannot.
        for (int i = 0; i < 7; i++)
        {
            float x = -44f + i * 14f;
            MapKit.B(x - 2.4f, x + 2.4f, 0f, 1.5f, -24f, -20f, "Metal#B8BCC0");
            MapKit.B(x - 2f, x + 2f, 1.5f, 1.6f, -23.6f, -20.4f, "Dark", false);
            MapKit.B(x - 1.2f, x + 1.2f, 0f, 2.6f, 22f, 26f, "Metal#8A9098");
            MapKit.B(x - 1.6f, x + 1.6f, 2.6f, 2.8f, 21.6f, 26.4f, "Dark", false);
        }
        // ducting runs: long low boxes that break a sightline without blocking a lane
        foreach (float z in new[] { -14f, 14f })
            MapKit.B(-HX + 6f, HX - 6f, 0f, 0.9f, z - 0.6f, z + 0.6f, "Metal#8A9098");
        // a water tank at the west end and skylights in the deck
        MapKit.B(-50f, -44f, 0f, 3.2f, 30f, 36f, "Metal#3A4A5C");
        for (int i = 0; i < 5; i++) MapKit.B(-40f + i * 16f, -36f + i * 16f, 0f, 0.2f, 4f, 8f, "Glass#22303C", false);
        MapKit.Grid(-HX + 3f, -10f, -HZ + 3f, HZ - 3f, 10f);
        MapKit.GridAdd(10f, HX - 3f, -HZ + 3f, HZ - 3f, 10f, 0.1f);
        MapKit.GridAdd(-7f, 7f, -HZ + 3f, -12f, 10f, 0.1f);
        MapKit.GridAdd(-7f, 7f, 12f, HZ - 3f, 10f, 0.1f);
        MapKit.MR(-HX, HX, -HZ, HZ, 1, "ROOF");
        MapKit.MR(-8f, 8f, -10f, 10f, 2, "LIGHT WELL");
        MapKit.Spawn(-50f, -30f); MapKit.Spawn(-20f, 30f); MapKit.Spawn(20f, -30f);
        MapKit.Spawn(50f, 24f); MapKit.Spawn(0f, 34f); MapKit.Spawn(34f, 0f);
        return MapKit.End();
    }
}

// ============================================================ MAP 8  DEPOT YARD
// The container yard: 110 x 80 m, containers in rows with 8 m alleys, a gate at one end, a kiosk,
// two trucks and a reach stacker. Open ground between the rows, close quarters inside them.
public static class DepotMap
{
    public static Vector3 PlayerStart = new Vector3(-50f, 0.1f, 0f);
    public static float PlayerYaw = 90f;
    public static Bounds Walkable = new Bounds(Vector3.zero, new Vector3(118f, 26f, 88f));
    public static List<MapRect> Map { get { return MapKit.Map; } }
    public static List<Vector3> Spawns { get { return MapKit.Spawns; } }
    public static List<Vector3> Waypoints { get { return MapKit.Waypoints; } }
    public static List<Light> Flicker { get { return MapKit.Flicker; } }

    const float HX = 55f, HZ = 40f;

    public static GameObject Build()
    {
        MapKit.Begin("DEPOT");
        MapKit.Slab(-HX, HX, -HZ, HZ, "Asphalt");
        // the perimeter: a fence on three sides and a wall with the gate on the west
        MapKit.Fence(-HX, HX, HZ - 0.4f, 2.4f);
        MapKit.Fence(-HX, HX, -HZ + 0.4f, 2.4f);
        MapKit.Fence(HX - 0.4f, HX, 0f, 2.4f);
        MapKit.B(-HX, -HX + 0.6f, 0f, 2.6f, -HZ, -8f, "Brick");
        MapKit.B(-HX, -HX + 0.6f, 0f, 2.6f, 8f, HZ, "Brick");
        // the gate: a header beam over the opening and a post either side
        MapKit.B(-HX, -HX + 0.6f, 2.6f, 4.2f, -8f, 8f, "Metal#D08A2E", false);
        MapKit.B(-HX + 0.2f, -HX + 0.9f, 0f, 2.6f, -8.4f, -7.8f, "Metal#3A4A5C");
        MapKit.B(-HX + 0.2f, -HX + 0.9f, 0f, 2.6f, 7.8f, 8.4f, "Metal#3A4A5C");
        // four rows of containers, stacked where the row and column say so
        for (int r = 0; r < 4; r++)
        {
            float z = -26f + r * 16f;
            for (int c = 0; c < 7; c++)
            {
                float x = -42f + c * 14f;
                if (r == 1 && c == 3) continue;                 // one hole in the rows, so there is a way through
                if ((r + c) % 3 == 0) MapKit.ContainerStack(x, z, 0f, (r + c) % 2 == 0 ? "Metal#2E6B3F" : "Metal#8C3A2E");
                else MapKit.Container(x, z, 0f, (r + c) % 2 == 0 ? "Metal#8C3A2E" : "Metal#2E6B3F");
            }
        }
        // the kiosk: a small room by the gate, one door
        MapKit.B(-46f, -40f, 0f, 2.9f, -34f, -28f, "Plaster#CFE0D6");
        MapKit.B(-46.4f, -39.6f, 2.9f, 3.2f, -34.4f, -27.6f, "Roof");
        MapKit.B(-43f, -41f, 0f, 2.2f, -28f, -27.6f, "Dark", false);
        // trucks and a reach stacker: hard cover with a shape you read across the yard
        MapKit.Truck(-20f, 6f, 90f, "Plaster#2E4A6B");
        MapKit.Truck(24f, -10f, 0f, "Plaster#7A2E22");
        MapKit.B(36f, 40f, 0f, 3.4f, 24f, 28f, "Metal#D08A2E");
        MapKit.B(36.4f, 39.6f, 3.4f, 4.1f, 24.4f, 27.6f, "Glass#1A2228", false);
        // clutter: pallets, barrels, tyres
        for (int i = 0; i < 10; i++) { MapKit.Pallet(-44f + i * 9f, 32f); MapKit.Crate(-43f + i * 9f, -33f, 0.6f); }
        MapKit.Barrels(46f, 34f, 5); MapKit.Barrels(-4f, -36f, 4, false);
        // floodlights on the fence line
        foreach (float x in new[] { -40f, -10f, 20f, 48f }) MapKit.Lamp(x, HZ - 1.6f, 7.5f);
        MapKit.Grid(-HX + 4f, HX - 4f, -HZ + 4f, HZ - 4f, 10f);
        MapKit.MR(-HX, HX, -HZ, HZ, 1, "DEPOT");
        MapKit.Spawn(-46f, -20f); MapKit.Spawn(-24f, 30f); MapKit.Spawn(0f, -30f);
        MapKit.Spawn(26f, 30f); MapKit.Spawn(46f, -30f); MapKit.Spawn(48f, 6f);
        return MapKit.End();
    }
}

// ============================================================ MAP 9  APARTMENT BLOCK
// Rooms and corridors at game scale: 100 x 70 m, rooms 9 to 14 m, corridors 6 m, doorways 3 m. A
// real flat is 4 m across and the squad's navigation grid would put every node inside a wall, so the
// rooms are bigger than a real flat on purpose. It still reads as rooms, corridors and a stairwell.
public static class ApartmentMap
{
    public static Vector3 PlayerStart = new Vector3(-44f, 0.1f, 0f);
    public static float PlayerYaw = 90f;
    public static Bounds Walkable = new Bounds(Vector3.zero, new Vector3(108f, 26f, 78f));
    public static List<MapRect> Map { get { return MapKit.Map; } }
    public static List<Vector3> Spawns { get { return MapKit.Spawns; } }
    public static List<Vector3> Waypoints { get { return MapKit.Waypoints; } }
    public static List<Light> Flicker { get { return MapKit.Flicker; } }

    const float HX = 50f, HZ = 35f;

    // a wall with a doorway in the middle: two boxes and a gap, so every room has one way in
    static void DoorWallX(float x0, float x1, float z, float door = 3f, float h = 3.2f)
    {
        float m = (x0 + x1) * 0.5f;
        MapKit.B(x0, m - door * 0.5f, 0f, h, z - 0.35f, z + 0.35f, "Plaster#B8AFA2");
        MapKit.B(m + door * 0.5f, x1, 0f, h, z - 0.35f, z + 0.35f, "Plaster#B8AFA2");
        MapKit.B(m - door * 0.5f, m + door * 0.5f, 2.4f, h, z - 0.35f, z + 0.35f, "Plaster#B8AFA2", false);
    }

    public static GameObject Build()
    {
        MapKit.Begin("APARTMENT");
        MapKit.Slab(-HX, HX, -HZ, HZ, "Wood");
        // outer shell
        MapKit.B(-HX, HX, 0f, 3.6f, HZ - 0.5f, HZ, "Brick");
        MapKit.B(-HX, HX, 0f, 3.6f, -HZ, -HZ + 0.5f, "Brick");
        MapKit.B(-HX, -HX + 0.5f, 0f, 3.6f, -HZ, HZ, "Brick");
        MapKit.B(HX - 0.5f, HX, 0f, 3.6f, -HZ, HZ, "Brick");
        MapKit.B(-HX, HX, 3.6f, 3.9f, -HZ, HZ, "Roof");
        // the spine corridor, 6 m wide: the main route through the block
        MapKit.Wall(-HX, -6f, -3.5f, -3f, 3.2f, "Plaster#B8AFA2");
        MapKit.Wall(-HX, -6f, 3f, 3.5f, 3.2f, "Plaster#B8AFA2");
        MapKit.Wall(6f, HX, -3.5f, -3f, 3.2f, "Plaster#B8AFA2");
        MapKit.Wall(6f, HX, 3f, 3.5f, 3.2f, "Plaster#B8AFA2");
        // rooms: three on each side of each corridor half, each with one doorway
        foreach (float side in new[] { -1f, 1f })
            for (int i = 0; i < 3; i++)
            {
                float x0 = -HX + 1f + i * 15f, x1 = x0 + 14f;
                if (side < 0)
                {
                    DoorWallX(x0, x1, -12f);
                    DoorWallX(x0, x1, -24f);
                    MapKit.B(x0, x0 + 0.7f, 0f, 3.2f, -HZ, -12f, "Plaster#B8AFA2");
                }
                else
                {
                    DoorWallX(x0, x1, 12f);
                    DoorWallX(x0, x1, 24f);
                    MapKit.B(x0, x0 + 0.7f, 0f, 3.2f, 12f, HZ, "Plaster#B8AFA2");
                }
                // furniture: a bed-sized block and a table, cover in every room
                MapKit.B(x0 + 1.5f, x0 + 4.5f, 0f, 0.6f, side * 15f, side * 17f, "Wood");
                MapKit.B(x0 + 8f, x0 + 10f, 0f, 0.8f, side * 20f, side * 21.5f, "Wood");
            }
        // the stairwell at the east end: a walled landing and a flight of stairs
        MapKit.B(38f, 44f, 0f, 3.2f, -HZ + 2f, -3.5f, "Plaster#B8AFA2");
        MapKit.Stairs(40f, 43f, -6f, 2f, 0f, 3.2f, 10, "Concrete");
        MapKit.B(44f, HX - 1f, 0f, 3.2f, -HZ + 2f, -12f, "Plaster#B8AFA2");
        // furniture barricades in the corridor: the middle of the map is the fight
        MapKit.B(-2f, 4f, 0f, 1.1f, -2.4f, 2.4f, "Wood");
        MapKit.B(-14f, -10f, 0f, 1.0f, -2f, 2f, "Wood");
        MapKit.B(12f, 16f, 0f, 1.0f, -2f, 2f, "Wood");
        MapKit.Grid(-HX + 2f, HX - 2f, -HZ + 2f, HZ - 2f, 4f);
        MapKit.MR(-HX, HX, -3.5f, 3.5f, 1, "CORRIDOR");
        MapKit.MR(-HX, HX, -HZ, -3.5f, 1, "ROOMS");
        MapKit.MR(-HX, HX, 3.5f, HZ, 1, "ROOMS");
        MapKit.Spawn(-44f, 20f); MapKit.Spawn(-30f, -18f); MapKit.Spawn(-12f, 22f);
        MapKit.Spawn(6f, -20f); MapKit.Spawn(24f, 18f); MapKit.Spawn(44f, -26f);
        return MapKit.End();
    }
}

// ============================================================ MAP 10  HIGHWAY BRIDGE
// The long one: 200 x 24 m of elevated deck, four spans with real gaps between them, barriers along
// both edges, cable pylons. Long-range fights down the deck, and gaps you have to go round.
public static class BridgeMap
{
    public static Vector3 PlayerStart = new Vector3(-94f, 0.1f, 0f);
    public static float PlayerYaw = 90f;
    public static Bounds Walkable = new Bounds(Vector3.zero, new Vector3(210f, 40f, 34f));
    public static List<MapRect> Map { get { return MapKit.Map; } }
    public static List<Vector3> Spawns { get { return MapKit.Spawns; } }
    public static List<Vector3> Waypoints { get { return MapKit.Waypoints; } }
    public static List<Light> Flicker { get { return MapKit.Flicker; } }

    const float HZ = 12f;

    public static GameObject Build()
    {
        MapKit.Begin("BRIDGE");
        // four spans: three gaps of 12 m between them
        float[][] spans = { new[] { -100f, -52f }, new[] { -40f, -2f }, new[] { 10f, 58f }, new[] { 70f, 100f } };
        for (int i = 0; i < spans.Length; i++)
        {
            float x0 = spans[i][0], x1 = spans[i][1];
            MapKit.B(x0, x1, -1.2f, 0f, -HZ, HZ, "Concrete2");
            // barriers along both edges, waist high, with a rail above them
            MapKit.B(x0, x1, 0f, 1.0f, HZ - 0.5f, HZ, "Concrete");
            MapKit.B(x0, x1, 0f, 1.0f, -HZ, -HZ + 0.5f, "Concrete");
            MapKit.B(x0, x1, 1.0f, 1.15f, HZ - 0.2f, HZ - 0.1f, "Metal", false);
            MapKit.B(x0, x1, 1.0f, 1.15f, -HZ + 0.1f, -HZ + 0.2f, "Metal", false);
            // lane markings
            for (float x = x0; x < x1 - 4f; x += 8f) MapKit.B(x, x + 4f, 0.02f, 0.03f, -0.1f, 0.1f, "Lamp", false);
            // the piers under each span: the bridge has a body, not just a deck
            for (float x = x0 + 6f; x < x1 - 4f; x += 16f)
            {
                MapKit.B(x - 1.4f, x + 1.4f, -22f, -1.2f, -3f, 3f, "Concrete");
                MapKit.B(x - 2.6f, x + 2.6f, -22f, -20.8f, -5f, 5f, "Concrete");
            }
        }
        // the gaps: nothing at all, and the drop below
        MapKit.Water(-60f, 80f, -HZ, HZ, -26f);
        // cable pylons over the two middle spans, with the stays running down to the deck
        foreach (float px in new[] { -30f, 40f })
        {
            foreach (float s in new[] { -1f, 1f })
                MapKit.B(px - 0.5f, px + 0.5f, 0f, 22f, s * HZ - 0.6f, s * HZ - 0.1f, "Concrete");
            MapKit.B(px - 1.2f, px + 1.2f, 21f, 22.4f, -HZ + 0.6f, HZ - 0.6f, "Concrete", false);
            for (int c = -3; c <= 3; c++)
                MapKit.B(px - 0.06f, px + 0.06f, 1.15f, 21f, c * 3.2f - 0.06f, c * 3.2f + 0.06f, "Dark", false);
        }
        // cover on the deck: a burnt-out car on each span, barriers staggered so no lane is straight
        MapKit.Car(-80f, 3f, 90f, "Plaster#3A3A3A");
        MapKit.Car(-20f, -3f, 90f, "Plaster#5E4A3A");
        MapKit.Car(30f, 3f, 90f, "Plaster#2E4A6B");
        MapKit.Car(86f, -3f, 90f, "Plaster#3A3A3A");
        for (int i = 0; i < 10; i++)
        {
            float x = -90f + i * 19f;
            MapKit.Barrier(x, x + 3.4f, 2.4f, 3.2f);
            MapKit.Barrier(x + 6f, x + 9.4f, -3.2f, -2.4f);
        }
        MapKit.Barrels(52f, 8f, 4);
        // the squad only gets nodes where there is deck under them: one grid per span
        MapKit.Grid(-98f, -54f, -HZ + 2f, HZ - 2f, 10f);
        MapKit.GridAdd(-38f, -4f, -HZ + 2f, HZ - 2f, 10f, 0.1f);
        MapKit.GridAdd(12f, 56f, -HZ + 2f, HZ - 2f, 10f, 0.1f);
        MapKit.GridAdd(72f, 98f, -HZ + 2f, HZ - 2f, 10f, 0.1f);
        MapKit.MR(-100f, 100f, -HZ, HZ, 1, "DECK");
        MapKit.MR(-52f, -40f, -HZ, HZ, 2, "GAP");
        MapKit.MR(-2f, 10f, -HZ, HZ, 2, "GAP");
        MapKit.MR(58f, 70f, -HZ, HZ, 2, "GAP");
        MapKit.Spawn(-88f, 6f); MapKit.Spawn(-70f, -6f); MapKit.Spawn(-30f, 6f);
        MapKit.Spawn(0f, -6f); MapKit.Spawn(40f, 6f); MapKit.Spawn(90f, -6f);
        return MapKit.End();
    }
}

// ============================================================ the map list
// One entry per map that exists and builds. Level reads this, and the map select screen is this list
// in order, so adding a map is one entry here and one class above.
public static class Maps
{
    public struct Info
    {
        public string name, tagline;
        public System.Func<GameObject> build;
        public System.Func<Vector3> start;
        public System.Func<float> yaw;
        public System.Func<List<Vector3>> spawns, waypoints;
        public System.Func<List<MapRect>> map;
        public System.Func<List<Light>> flicker;
        public System.Func<Bounds> walkable;
        public float killY;
        public bool underground;
    }

    static Info I(string name, string tagline, System.Func<GameObject> build, System.Func<Vector3> start, System.Func<float> yaw,
        System.Func<List<Vector3>> spawns, System.Func<List<Vector3>> waypoints, System.Func<List<MapRect>> map,
        System.Func<List<Light>> flicker, System.Func<Bounds> walkable, float killY, bool underground = false)
    {
        return new Info { name = name, tagline = tagline, build = build, start = start, yaw = yaw, spawns = spawns, waypoints = waypoints, map = map, flicker = flicker, walkable = walkable, killY = killY, underground = underground };
    }

    public static readonly Info[] All = new Info[]
    {
        I("PORT", "quay, container alleys, cranes, a ship", PortMap.Build,
          () => PortMap.PlayerStart, () => PortMap.PlayerYaw, () => PortMap.Spawns, () => PortMap.Waypoints,
          () => PortMap.Map, () => PortMap.Flicker, () => PortMap.Walkable, -2f),
        I("STREET", "the corridor from the video", StreetMap.Build,
          () => StreetMap.PlayerStart, () => StreetMap.PlayerYaw, () => StreetMap.Spawns, () => StreetMap.Waypoints,
          () => StreetMap.Map, () => StreetMap.Flicker, () => StreetMap.Walkable, -2f),
        // the Poly Haven block the editor builds and publishes into Resources, not a box map
        I("EGYPT", "the Egyptian block: real facade, shutters, AC units", EgyptMap.Build,
          () => EgyptMap.PlayerStart, () => EgyptMap.PlayerYaw, () => EgyptMap.Spawns, () => EgyptMap.Waypoints,
          () => EgyptMap.Map, () => EgyptMap.Flicker, () => EgyptMap.Walkable, -2f),
        I("YARD", "72 x 72 m, every lane crosses the middle", YardMap.Build,
          () => YardMap.PlayerStart, () => YardMap.PlayerYaw, () => YardMap.Spawns, () => YardMap.Waypoints,
          () => YardMap.Map, () => YardMap.Flicker, () => YardMap.Walkable, -2f),
        I("METRO", "two levels, concourse and platform", MetroMap.Build,
          () => MetroMap.PlayerStart, () => MetroMap.PlayerYaw, () => MetroMap.Spawns, () => MetroMap.Waypoints,
          () => MetroMap.Map, () => MetroMap.Flicker, () => MetroMap.Walkable, -24f, true),
        I("SQUARE", "open plaza, fountain in the middle", SquareMap.Build,
          () => SquareMap.PlayerStart, () => SquareMap.PlayerYaw, () => SquareMap.Spawns, () => SquareMap.Waypoints,
          () => SquareMap.Map, () => SquareMap.Flicker, () => SquareMap.Walkable, -2f),
        I("WAREHOUSE", "one shed, six aisles, a catwalk", WarehouseMap.Build,
          () => WarehouseMap.PlayerStart, () => WarehouseMap.PlayerYaw, () => WarehouseMap.Spawns, () => WarehouseMap.Waypoints,
          () => WarehouseMap.Map, () => WarehouseMap.Flicker, () => WarehouseMap.Walkable, -2f),
        I("MARKET", "zigzag alleys, stalls, a well", MarketMap.Build,
          () => MarketMap.PlayerStart, () => MarketMap.PlayerYaw, () => MarketMap.Spawns, () => MarketMap.Waypoints,
          () => MarketMap.Map, () => MarketMap.Flicker, () => MarketMap.Walkable, -2f),
        I("GARAGE", "column grid, cars, a ramp to the deck", GarageMap.Build,
          () => GarageMap.PlayerStart, () => GarageMap.PlayerYaw, () => GarageMap.Spawns, () => GarageMap.Waypoints,
          () => GarageMap.Map, () => GarageMap.Flicker, () => GarageMap.Walkable, -2f),
        I("ROOFTOP", "a roof deck, AC units, two open wells", RooftopMap.Build,
          () => RooftopMap.PlayerStart, () => RooftopMap.PlayerYaw, () => RooftopMap.Spawns, () => RooftopMap.Waypoints,
          () => RooftopMap.Map, () => RooftopMap.Flicker, () => RooftopMap.Walkable, -2f),
        I("DEPOT", "container rows, a gate, a kiosk", DepotMap.Build,
          () => DepotMap.PlayerStart, () => DepotMap.PlayerYaw, () => DepotMap.Spawns, () => DepotMap.Waypoints,
          () => DepotMap.Map, () => DepotMap.Flicker, () => DepotMap.Walkable, -2f),
        I("APARTMENT", "rooms, corridors, a stairwell", ApartmentMap.Build,
          () => ApartmentMap.PlayerStart, () => ApartmentMap.PlayerYaw, () => ApartmentMap.Spawns, () => ApartmentMap.Waypoints,
          () => ApartmentMap.Map, () => ApartmentMap.Flicker, () => ApartmentMap.Walkable, -2f),
        I("BRIDGE", "200 m of deck with gaps you can fall in", BridgeMap.Build,
          () => BridgeMap.PlayerStart, () => BridgeMap.PlayerYaw, () => BridgeMap.Spawns, () => BridgeMap.Waypoints,
          () => BridgeMap.Map, () => BridgeMap.Flicker, () => BridgeMap.Walkable, -2f),
        I("DISTRICT", "egyptian neighbourhood, shops you can walk into", DistrictMap.Build,
          () => DistrictMap.PlayerStart, () => DistrictMap.PlayerYaw, () => DistrictMap.Spawns, () => DistrictMap.Waypoints,
          () => DistrictMap.Map, () => DistrictMap.Flicker, () => DistrictMap.Walkable, -2f),
    };

    public static int Count { get { return All.Length; } }
    public static string Name(int i) { return All[Mathf.Clamp(i, 0, All.Length - 1)].name; }
}
