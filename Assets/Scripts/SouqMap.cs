using System.Collections.Generic;
using UnityEngine;

// ============================================================ MAP 5  THE SOUQ
// A working Egyptian market, built to be fought in: four covered alleys under tarpaulin and
// string lights, a shed of vegetable and meat stalls down the middle, shops you can walk into
// on the ground floor of the block all round, balconies with laundry and satellite dishes
// overhead, and fire stairs up to the roofs, which run the length of the block.
// Invented district, not a copy of one street: the local feel of a market on the Borg El Arab road.
public static class SouqMap
{
    // ---------------------------------------------------------------- footprint
    const float MinX = -52f, MaxX = 52f, MinZ = -36f, MaxZ = 36f;
    const float A1a = -24f, A1b = -19f;      // alley 1, along the north shops
    const float B1a = -19f, B1b = -9f;       // stall band 1 (workshops in the middle of it)
    const float A2a = -9f, A2b = -4f;        // alley 2
    const float HLa = -4f, HLb = 4f;         // the covered hall, the spine of the market
    const float A3a = 4f, A3b = 9f;          // alley 3
    const float B3a = 9f, B3b = 19f;         // stall band 3
    const float A4a = 19f, A4b = 24f;        // alley 4, along the south shops
    const float XW0 = -18f, XW1 = -14f;      // the two cross alleys that cut the bands
    const float XE0 = 14f, XE1 = 18f;
    const float NF = -24f, NB = -36f;        // north block: facade line, back wall
    const float SF = 24f, SB = 36f;          // south block
    const float NH = 14f, SH = 15f;          // one height per row, so the roofs run
    const float GH = 4.0f;                   // ground floor height: the shops
    const float FL = 3.1f;                   // the floors above

    public static Vector3 PlayerStart { get { return new Vector3(-45f, 0.2f, 0f); } }
    public static float PlayerYaw { get { return 90f; } }
    public static List<Vector3> Spawns { get { return MapKit.Spawns; } }
    public static List<Vector3> Waypoints { get { return MapKit.Waypoints; } }
    public static List<Light> Flicker { get { return MapKit.Flicker; } }
    public static List<MapRect> Map { get { return MapKit.Map; } }
    public static Bounds Walkable
    {
        get { return new Bounds(new Vector3(0f, 3f, 0f), new Vector3(MaxX - MinX, 9f, MaxZ - MinZ)); }
    }

    static Dictionary<string, Material> signMats;
    static Mesh quad;
    static int seed;
    static float stairArriveX;

    // ---------------------------------------------------------------- build
    public static GameObject Build()
    {
        MapKit.Begin("SOUQ");
        DistrictDoor.Clear();
        seed = 0;
        Textures();
        Ground();
        EdgeWalls();
        Block(NF, NB, NH, -1f, 21);          // the north block, facing the market
        Block(SF, SB, SH, 1f, 47);           // the south block
        Hall();
        StallRows();
        WallCover();
        BackAlleys();
        CrossAlleys();
        Cars();
        Lights();
        Nav();
        SpawnPoints();
        CinemaAnchors();
        return MapKit.End();
    }

    // The textures the repo already ships (ambientCG sets under Resources/Tex), wired onto the
    // box materials. Keys stay the same, so anything already using "Wall" picks the map up.
    static void Textures()
    {
        MapKit.SetTexture("Ground", Tex("Asphalt031"));
        MapKit.SetTexture("Pave", Tex("Concrete034"));
        MapKit.SetTexture("Dirt", Tex("Plaster003"));
        MapKit.SetTexture("Wall", Tex("PaintedPlaster017"));
        MapKit.SetTexture("Brick", Tex("Bricks105"));
        MapKit.SetTexture("Trim", Tex("Concrete031"));
        MapKit.SetTexture("Tile", Tex("Tiles074"));
        MapKit.SetTexture("Metal", Tex("DiamondPlate009"));
    }

    static Texture2D Tex(string name)
    {
        var t = Resources.Load<Texture2D>("Tex/" + name + ".color");
        if (t == null) Debug.LogWarning("SOUQ: texture missing Tex/" + name);
        return t;
    }

    // ---------------------------------------------------------------- ground
    static void Ground()
    {
        MapKit.Slab(MinX, MaxX, MinZ, MaxZ, "Dirt", 0f, 0.5f);
        // the alleys are paved, the stall bands are packed earth
        MapKit.B(MinX + 3f, MaxX - 3f, 0f, 0.05f, A1a, A1b, "Ground", false);
        MapKit.B(MinX + 3f, MaxX - 3f, 0f, 0.05f, A2a, A2b, "Ground", false);
        MapKit.B(MinX + 3f, MaxX - 3f, 0f, 0.05f, A3a, A3b, "Ground", false);
        MapKit.B(MinX + 3f, MaxX - 3f, 0f, 0.05f, A4a, A4b, "Ground", false);
        MapKit.B(XW0, XW1, 0f, 0.05f, A1a, A4b, "Ground", false);
        MapKit.B(XE0, XE1, 0f, 0.05f, A1a, A4b, "Ground", false);
        MapKit.B(MinX + 3f, MaxX - 3f, 0f, 0.04f, B1a, B1b, "Dirt", false);
        MapKit.B(MinX + 3f, MaxX - 3f, 0f, 0.04f, B3a, B3b, "Dirt", false);
        // the hall floor: worn tiles, with a step up at each end
        MapKit.B(-50f, 50f, 0f, 0.06f, HLa, HLb, "Pave", false);
        // puddles where the drainage fails, and the old drains themselves
        for (int i = 0; i < 9; i++)
        {
            float px = -44f + i * 10.5f, pz = (i % 2 == 0) ? A1a + 2.2f : A3b - 2.0f;
            MapKit.B(px, px + 2.6f, 0.05f, 0.07f, pz, pz + 1.5f, "Water", false);
        }
        for (float x = -40f; x < 48f; x += 12f)
            MapKit.B(x, x + 0.5f, 0.04f, 0.1f, -1.2f, 1.2f, "Metal#3A3A34", false);
    }

    // ---------------------------------------------------------------- the map edge
    // The alleys and the covered hall run right out to the edge of the ground slab at x = +-52, and
    // nothing was ever built there: walk to the end of a lane and the floor simply stops, which is
    // how he ended up under the map. Four walls close the box, sitting inside the slab edge so the
    // geometry now matches what the map claims is walkable. Six metres, twice the height a jump
    // reaches, so it cannot be climbed either.
    static void EdgeWalls()
    {
        const float h = 6f, t = 0.6f;
        BB(MaxX - t, MaxX, 0f, h, MinZ, MaxZ, "Wall#B6AB93");
        BB(MinX, MinX + t, 0f, h, MinZ, MaxZ, "Wall#B6AB93");
        BB(MinX, MaxX, 0f, h, MaxZ - t, MaxZ, "Wall#B6AB93");
        BB(MinX, MaxX, 0f, h, MinZ, MinZ + t, "Wall#B6AB93");
    }

    // ---------------------------------------------------------------- the blocks
    static void Block(float zF, float zB, float h, float outward, int seed0)
    {
        float[] xs = { MinX, -26f, 0f, 26f, MaxX };
        for (int b = 0; b < 4; b++)
            House(xs[b], xs[b + 1], zF, zB, h, outward, seed0 + b * 17, b);
    }

    // One building: shops you can walk into on the ground floor, flats above, a roof you can
    // reach, and the market's clutter on the facade.
    static void House(float x0, float x1, float zF, float zB, float h, float outward, int sd, int bidx)
    {
        float inw = Mathf.Sign(zB - zF);
        float zShop = zF + inw * 3.4f;
        int bays = Mathf.Max(3, Mathf.RoundToInt((x1 - x0) / 6.5f));
        float bw = (x1 - x0) / bays;
        string wall = (sd % 3 == 0) ? "Wall#C8BDA4" : (sd % 3 == 1) ? "Wall#BFB49B" : "Wall#D2C7AE";

        // the mass above the shops, and the solid part behind them
        BB(x0, x1, GH, h, zF, zB, wall);
        BB(x0, x1, 0f, GH, zShop, zB, "Wall#B6AB93");
        // piers between the bays
        for (int k = 0; k <= bays; k++)
        {
            float px = x0 + bw * k;
            BB(Mathf.Max(x0, px - 0.4f), Mathf.Min(x1, px + 0.4f), 0f, GH, zF, zShop, "Wall#D6CBB2");
        }
        int shopNo = 0;
        for (int k = 0; k < bays; k++)
        {
            float cx = x0 + bw * (k + 0.5f);
            float a = cx - bw * 0.5f + 0.4f, b = cx + bw * 0.5f - 0.4f;
            // the ceiling over the shop is the floor of the flat above
            BB(a, b, 3.1f, GH, zF, zShop, wall, false);
            // the shutter, rolled up into its box
            BB(a, b, 2.95f, 3.12f, zF - outward * 0.08f, zF + outward * 0.1f, "Metal#6A6A62", false);
            // the shop floor, a step above the alley
            BB(a, b, 0f, 0.16f, zF, zShop, "Tile#8E8878", false);
            Shop(a, b, cx, zF, zShop, inw, outward, sd + k, shopNo);
            // a shop you can walk into shows as a bright bay on the block
            MapKit.MR(a, b, zF, zShop, 7, null);
            shopNo++;
            // the sign over the opening
            Sign(cx, 3.42f, zF, outward, SignTex[(sd + k * 5) % SignTex.Length], Mathf.Min(bw - 0.9f, 3.4f), 0.82f);
        }
        // flats above: windows, shutters, balconies, AC units, dishes
        int floors = Mathf.Max(2, Mathf.FloorToInt((h - GH) / FL));
        for (int f = 0; f < floors; f++)
        {
            float y = GH + f * FL;
            for (int k = 0; k < bays; k++)
            {
                float cx = x0 + bw * (k + 0.5f);
                float ww = Mathf.Min(1.9f, bw * 0.44f);
                bool shut = ((k * 3 + f * 5 + sd) % 4) == 0;
                // the reveal, the pane, and the wooden shutters
                BB(cx - ww / 2f - 0.12f, cx + ww / 2f + 0.12f, y + 0.78f, y + 2.16f, zF, zF + outward * 0.1f, "Trim#B4A98F", false);
                BB(cx - ww / 2f, cx + ww / 2f, y + 0.9f, y + 2.04f, zF - outward * 0.02f, zF + outward * 0.04f, shut ? "Wood#5B4327" : "Glass#22343D", false);
                if (!shut)
                {
                    BB(cx - ww / 2f, cx - ww / 2f + 0.16f, y + 0.9f, y + 2.04f, zF, zF + outward * 0.07f, "Wood#5B4327", false);
                    BB(cx + ww / 2f - 0.16f, cx + ww / 2f, y + 0.9f, y + 2.04f, zF, zF + outward * 0.07f, "Wood#5B4327", false);
                }
                // a balcony on every other bay of the lower two floors
                if (f < 2 && ((k + f + sd) % 2) == 0)
                    Balcony(cx, zF, outward, y, Mathf.Min(2.9f, bw - 0.7f), sd + k + f);
                // an air conditioner, or a satellite dish, on the sill
                else if (((k + f + sd) % 3) == 0)
                {
                    BB(cx + 0.5f, cx + 1.25f, y + 0.6f, y + 1.05f, zF + outward * 0.1f, zF + outward * 0.55f, "Trim#A9A08A", true);
                    BB(cx + 1.1f, cx + 1.2f, y + 0.6f, y + 1.0f, zF + outward * 0.52f, zF + outward * 0.56f, "Metal#4A4A42", false);
                }
                else if (((k + 2 * f + sd) % 5) == 0)
                    Dish(cx - 0.9f, y + 1.1f, zF + outward * 0.35f);
            }
        }
        // the roof
        Roof(x0, x1, zF, zB, h, outward, sd, bidx);
        // the fire stair up the facade, one per building
        float sx = x0 + (x1 - x0) * ((bidx % 2 == 0) ? 0.28f : 0.72f);
        int stFlights = Mathf.Max(2, Mathf.CeilToInt(h / 3.6f));
        stairArriveX = (stFlights % 2 == 0) ? sx - 2.3f : sx + 2.3f;
        FireStair(sx, zF, outward, h, sd);
        // the shop row's own clutter, at ground level
        Clutter(x0, x1, zF, outward, sd);
    }

    // Inside one shop: a counter, shelves, stock, a light, and something to hide behind.
    static void Shop(float a, float b, float cx, float zF, float zShop, float inw, float outward, int sd, int no)
    {
        float zc = zF + inw * 1.1f;             // the counter line
        float zb = zShop - inw * 0.5f;
        BB(a + 0.1f, b - 0.1f, 0.16f, 1.05f, zc, zc + inw * 0.62f, "Wood#7A5B39");
        BB(a + 0.05f, b - 0.05f, 1.05f, 1.12f, zc - inw * 0.05f, zc + inw * 0.66f, "Wood#8B6A42");
        // shelves along the back wall
        for (int s = 0; s < 3; s++)
            BB(a + 0.2f, b - 0.2f, 0.55f + s * 0.55f, 0.6f + s * 0.55f, zb, zb + inw * 0.42f, "Wood#6B4E33", false);
        // stock on the shelves, in the shop's own colour
        string goods = Stock(no);
        for (int s = 0; s < 3; s++)
            for (int i = 0; i < 3; i++)
                BB(a + 0.35f + i * ((b - a - 0.7f) / 3f), a + 0.35f + i * ((b - a - 0.7f) / 3f) + 0.42f,
                   0.6f + s * 0.55f, 0.95f + s * 0.55f, zb + inw * 0.06f, zb + inw * 0.4f, goods, false);
        // crates on the floor, cover you can crouch behind
        BB(a + 0.25f, a + 1.0f, 0.16f, 0.9f, zc + inw * 1.1f, zc + inw * 1.9f, "Crate#8A6B3F");
        BB(a + 0.3f, a + 0.95f, 0.9f, 1.5f, zc + inw * 1.2f, zc + inw * 1.85f, "Crate#7B5E36");
        // one bare bulb in every shop, and a real light in every fourth one so the alley glows
        BB(cx - 0.06f, cx + 0.06f, 2.55f, 2.75f, zc + inw * 0.2f, zc + inw * 0.32f, "Lamp#FFC98A", false);
        if (no % 4 == 0)
            MapKit.Point(new Vector3(cx, 2.5f, zc + inw * 0.6f), 7f, 0.85f, new Color(1f, 0.82f, 0.6f));
    }

    static string Stock(int no)
    {
        string[] s = { "Crate#A8402A", "Crate#3E6B24", "Crate#C08A2A", "Crate#8E3A4A", "Crate#2E4A6B", "Crate#6B4E33" };
        return s[no % s.Length];
    }

    // A balcony: the slab, the railing, the washing, the chair nobody sits in any more.
    static void Balcony(float cx, float zF, float outward, float y, float w, int sd)
    {
        float d = 0.95f;
        float z0 = zF, z1 = zF + outward * d;
        BB(cx - w / 2f, cx + w / 2f, y, y + 0.16f, z0, z1, "Trim#B7AC92");
        // rails: top, bottom, and the uprights
        BB(cx - w / 2f, cx + w / 2f, y + 1.0f, y + 1.08f, Mathf.Min(z0, z1) + (outward > 0 ? d - 0.1f : 0f), Mathf.Max(z0, z1) - (outward < 0 ? d - 0.1f : 0f), "Metal#4C4C46", false);
        for (float x = cx - w / 2f; x <= cx + w / 2f + 0.01f; x += 0.42f)
            BB(x - 0.03f, x + 0.03f, y + 0.16f, y + 1.0f, z1 - 0.06f, z1 + 0.06f, "Metal#4C4C46", false);
        BB(cx - w / 2f - 0.04f, cx - w / 2f + 0.04f, y + 0.16f, y + 1.02f, z0, z1, "Metal#4C4C46", false);
        BB(cx + w / 2f - 0.04f, cx + w / 2f + 0.04f, y + 0.16f, y + 1.02f, z0, z1, "Metal#4C4C46", false);
        // the washing line under the balcony above, with a shirt and a pair of trousers
        float ly = y + 2.1f;
        BB(cx - w / 2f, cx + w / 2f, ly, ly + 0.02f, z1 - 0.3f, z1 - 0.26f, "Metal#3A3A34", false);
        string[] cloth = { "Cloth#C7C3B6", "Cloth#3E5B7A", "Cloth#8C3A3A", "Cloth#B9A87E", "Cloth#4A6B4A" };
        int n = 2 + (sd % 2);
        for (int i = 0; i < n; i++)
        {
            float x = cx - w / 2f + 0.35f + i * (w - 0.7f) / Mathf.Max(1, n - 1);
            float hh = 0.5f + ((sd + i) % 3) * 0.18f;
            BB(x - 0.22f, x + 0.22f, ly - hh, ly, z1 - 0.32f, z1 - 0.26f, cloth[(sd + i) % cloth.Length], false);
        }
        // a plastic chair left out on the slab
        if (sd % 3 == 0)
        {
            float px = cx + w * 0.3f;
            BB(px - 0.24f, px + 0.24f, y + 0.16f, y + 0.62f, z1 - 0.5f, z1 - 0.1f, "Cloth#2E6B4A", true);
        }
    }

    // A satellite dish, the way they hang off every second balcony in the city.
    static void Dish(float x, float y, float z)
    {
        BB(x - 0.03f, x + 0.03f, y - 0.7f, y, z - 0.03f, z + 0.03f, "Metal#54544C", false);
        BB(x - 0.42f, x + 0.42f, y - 0.16f, y + 0.42f, z - 0.06f, z + 0.06f, "Trim#A8A092", false);
        BB(x - 0.1f, x + 0.1f, y + 0.02f, y + 0.2f, z - 0.18f, z - 0.04f, "Metal#3A3A34", false);
    }

    // The roof: parapet, water tanks, the stair head, and the washing that lives up there.
    static void Roof(float x0, float x1, float zF, float zB, float h, float outward, int sd, int bidx)
    {
        // the parapet on the market side only: the block is one continuous roof behind it
        float zP = zF;
        for (float x = x0; x < x1 - 0.5f; x += 3f)
        {
            float a = x, b = Mathf.Min(x + 3f, x1);
            // leave a gap where the fire stair arrives
            if (b > stairArriveX - 1.3f && a < stairArriveX + 1.3f) continue;
            BB(a, b, h, h + 0.8f, zP - (outward > 0 ? 0.25f : 0f), zP + (outward < 0 ? 0.25f : 0f), "Trim#ADA38C");
        }
        // end walls only on the outer buildings
        if (bidx == 0) BB(x0, x0 + 0.25f, h, h + 0.8f, zF, zB, "Trim#ADA38C");
        if (bidx == 3) BB(x1 - 0.25f, x1, h, h + 0.8f, zF, zB, "Trim#ADA38C");
        // two water tanks and an AC condenser
        float zc = (zF + zB) * 0.5f;
        for (int i = 0; i < 2; i++)
        {
            float x = x0 + 3.5f + i * 5.5f + (sd % 3);
            BB(x - 0.7f, x + 0.7f, h, h + 1.5f, zc - 0.7f, zc + 0.7f, "Trim#9A9078", true);
            BB(x - 0.75f, x + 0.75f, h + 1.5f, h + 1.58f, zc - 0.75f, zc + 0.75f, "Metal#5A5A52", false);
        }
        BB(x1 - 4.5f, x1 - 2.6f, h, h + 1.05f, zB + 2f, zB + 3.4f, "Trim#A9A08A", true);
        // a washing line between two poles
        BB(x0 + 1.5f, x0 + 1.58f, h, h + 1.9f, zB + 2.5f, zB + 2.58f, "Metal#4A4A42", false);
        BB(x0 + 6.5f, x0 + 6.58f, h, h + 1.9f, zB + 2.5f, zB + 2.58f, "Metal#4A4A42", false);
        BB(x0 + 1.5f, x0 + 6.58f, h + 1.86f, h + 1.88f, zB + 2.52f, zB + 2.56f, "Metal#3A3A34", false);
        string[] cloth = { "Cloth#C7C3B6", "Cloth#4A6B8A", "Cloth#A85A3A" };
        for (int i = 0; i < 3; i++)
            BB(x0 + 2.1f + i * 1.6f, x0 + 2.6f + i * 1.6f, h + 1.1f, h + 1.86f, zB + 2.5f, zB + 2.58f, cloth[i % cloth.Length], false);
    }

    // A metal stair up the facade in switchback flights, wide enough to run up under fire.
    static void FireStair(float x, float zF, float outward, float h, int sd)
    {
        float zc = zF + outward * 0.78f;
        int flights = Mathf.Max(2, Mathf.CeilToInt(h / 3.6f));
        float rise = h / flights, run = 4.6f;
        float y = 0f;
        for (int i = 0; i < flights; i++)
        {
            float xa = (i % 2 == 0) ? x - run * 0.5f : x + run * 0.5f;
            float xb = (i % 2 == 0) ? x + run * 0.5f : x - run * 0.5f;
            RampX(xa, xb, zc, 1.3f, y, y + rise);
            y += rise;
            float lx = xb;
            BB(lx - 0.7f, lx + 0.7f, y - 0.1f, y, zc - 0.75f, zc + 0.75f, "Metal#454842");
            // the outer rail of each flight
            BB(Mathf.Min(xa, xb), Mathf.Max(xa, xb), y + 0.9f, y + 1.0f, zc + outward * 0.62f, zc + outward * 0.68f, "Metal#3E4146", false);
        }
        // the last landing meets the roof: a short bridge over the parapet gap
        BB(stairArriveX - 1.3f, stairArriveX + 1.3f, h - 0.05f, h + 0.05f, zc - 0.7f, zF - outward * 0.2f, "Metal#454842");
    }

    // The street clutter that makes a market read as lived in.
    static void Clutter(float x0, float x1, float zF, float outward, int sd)
    {
        float z = zF + outward * 1.1f;
        // a plastic chair and a crate by the shop doors
        for (float x = x0 + 2f; x < x1 - 1f; x += 7.5f)
        {
            int k = Mathf.RoundToInt(x);
            if ((k + sd) % 3 == 0)
                BB(x - 0.26f, x + 0.26f, 0f, 0.5f, z - 0.26f, z + 0.26f, "Cloth#B24A2A", true);
            else if ((k + sd) % 3 == 1)
            {
                BB(x - 0.45f, x + 0.45f, 0f, 0.55f, z - 0.35f, z + 0.35f, "Crate#8A6B3F", true);
                BB(x - 0.4f, x + 0.4f, 0.55f, 1.05f, z - 0.3f, z + 0.3f, "Crate#7B5E36", false);
            }
            else
                // a gas cylinder, waiting to be changed
                BB(x - 0.22f, x + 0.22f, 0f, 0.85f, z - 0.22f, z + 0.22f, "Metal#8A6A3A", true);
        }
        // a hanging shop banner, faded
        float bx = x0 + (x1 - x0) * 0.62f;
        BB(bx, bx + 1.6f, 2.3f, 2.34f, zF + outward * 0.9f, zF + outward * 0.94f, "Metal#3A3A34", false);
        BB(bx + 0.1f, bx + 1.5f, 1.35f, 2.3f, zF + outward * 0.9f, zF + outward * 0.94f, "Cloth#8C7A4A", false);
    }

    // ---------------------------------------------------------------- the hall
    static void Hall()
    {
        float x0 = -50f, x1 = 50f;
        // columns down both sides
        for (float x = x0 + 2f; x <= x1 - 1f; x += 5f)
        {
            BB(x - 0.24f, x + 0.24f, 0f, 4.5f, HLa + 0.35f, HLa + 0.83f, "Trim#B2A78F", true);
            BB(x - 0.24f, x + 0.24f, 0f, 4.5f, HLb - 0.83f, HLb - 0.35f, "Trim#B2A78F", true);
        }
        // the roof, with a skylight strip down the middle
        BB(x0, x1, 4.5f, 4.72f, HLa, -0.9f, "Metal#6E6A5E");
        BB(x0, x1, 4.5f, 4.72f, 0.9f, HLb, "Metal#6E6A5E");
        BB(x0, x1, 4.5f, 4.56f, -0.9f, 0.9f, "Glass#2C3C44", false);
        for (float x = x0 + 1f; x < x1; x += 6f)
            BB(x - 0.06f, x + 0.06f, 4.4f, 4.52f, -0.9f, 0.9f, "Metal#55554C", false);
        // two strip lights that flicker
        for (int i = 0; i < 2; i++)
        {
            float x = -24f + i * 48f;
            BB(x - 1.4f, x + 1.4f, 3.95f, 4.02f, -0.22f, 0.22f, "Lamp#DCE8F0", false);
            var l = MapKit.Point(new Vector3(x, 3.7f, 0f), 16f, 1.15f, new Color(0.86f, 0.93f, 1f));
            MapKit.Flicker.Add(l);
        }
    }

    // ---------------------------------------------------------------- stalls
    static void StallRows()
    {
        Row(B1a, -1f, 0, 11);       // facing alley 1
        Row(B1b, 1f, 1, 29);        // facing alley 2
        Row(B3a, -1f, 2, 53);       // facing alley 3
        Row(B3b, 1f, 3, 71);        // facing alley 4
        Row(HLa + 0.9f, -1f, 4, 97);   // inside the hall, against the columns
        Row(HLb - 0.9f, 1f, 5, 113);
    }

    static void Row(float zFront, float face, int rowIdx, int sd0)
    {
        int n = 0;
        for (float x = -49f; x <= 49f; x += 9f)
        {
            // the cross alleys stay open
            if (x > XW0 - 1.6f && x < XW1 + 1.6f) continue;
            if (x > XE0 - 1.6f && x < XE1 + 1.6f) continue;
            // the well keeps its own square in the hall
            if (rowIdx >= 4 && Mathf.Abs(x) < 4.5f) continue;
            Stall(x, zFront, face, sd0 + n * 7, (rowIdx * 2 + n) % 6, sd0 + n);
            // a seller on every fourth stall: part of the street, not a target
            if (n % 4 == 2)
                Figure(x + 0.4f, zFront - face * 0.95f, face, sd0 + n);
            n++;
        }
    }

    // One stall: counter on the alley side, the seller behind it, the stock at the back.
    static void Stall(float x, float zFront, float face, int sd, int type, int no)
    {
        float w = 2.1f, xa = x - w / 2f, xb = x + w / 2f;
        float zb = zFront - face * 2.0f;          // the back of the stall, away from the customer
        // counter and its top board
        BB(xa, xb, 0f, 0.92f, zFront, zFront - face * 0.62f, "Wood#7A5B39", true);
        BB(xa - 0.05f, xb + 0.05f, 0.92f, 1.0f, zFront + face * 0.06f, zFront - face * 0.66f, "Wood#8E6A44", true);
        // the canopy: canvas over four poles, the back edge lower than the front
        BB(xa - 0.1f, xb + 0.1f, 2.18f, 2.26f, zFront, zb, Tarp(sd), false);
        BB(xa - 0.1f, xb + 0.1f, 2.0f, 2.18f, zb + face * 0.35f, zb, Tarp(sd), false);
        for (int i = 0; i < 2; i++)
        {
            float px = (i == 0) ? xa : xb;
            BB(px - 0.04f, px + 0.04f, 0f, 2.18f, zFront - 0.02f, zFront + 0.02f, "Metal#4A4A42", false);
            BB(px - 0.04f, px + 0.04f, 0f, 2.0f, zb - 0.02f, zb + 0.02f, "Metal#4A4A42", false);
        }
        // the shelf at the back
        BB(xa + 0.1f, xb - 0.1f, 0.35f, 1.55f, zb + face * 0.4f, zb, "Wood#6B4E33", true);
        Goods(x, zFront, face, sd, type);
        // crates and a sack on the ground, cover you can crouch behind
        if (no % 2 == 0)
        {
            BB(xb + 0.1f, xb + 0.85f, 0f, 0.6f, zFront - face * 0.2f, zFront - face * 1.0f, "Crate#8A6B3F", true);
            BB(xb + 0.15f, xb + 0.8f, 0.6f, 1.1f, zFront - face * 0.25f, zFront - face * 0.95f, "Crate#7B5E36", false);
        }
        else
            BB(xa - 0.8f, xa - 0.1f, 0f, 0.7f, zFront - face * 0.3f, zFront - face * 1.2f, "Cloth#9A8B62", true);
        // cover: the two long sides of the stall, so a fighter has something to get behind
        MapKit.CoverFrontBack(x - 1.05f, x + 1.05f, zFront, zb);
        // on the map picture a stall is one coloured square, and MapKit merges the stalls that share a
        // row into one rectangle, so a market of fifty kiosks is a clean band and not fifty squares
        MapKit.Stall(x - 1.05f, x + 1.05f, zFront, zb, 6);
        // the seller's stool, behind the counter
        BB(x + 0.6f, x + 1.0f, 0f, 0.42f, zFront - face * 1.35f, zFront - face * 1.75f, "Metal#5A5A52", false);
    }

    static string Tarp(int sd)
    {
        string[] t = { "Tarp#3E6B4E", "Tarp#8A5A3A", "Tarp#2E5A72", "Tarp#7A2E2E", "Tarp#6E6A3A" };
        return t[sd % t.Length];
    }

    // What the stall is selling. Six trades, each with its own colours on the counter.
    static void Goods(float x, float zFront, float face, int sd, int type)
    {
        float z = zFront - face * 0.34f;
        switch (type)
        {
            case 0: // vegetables: crates of tomatoes, cucumber, aubergine, pepper
            {
                string[] c = { "Crate#B3311E", "Crate#3E6B24", "Crate#3A2148", "Crate#A8261C" };
                for (int i = 0; i < 4; i++)
                {
                    float cx = x - 0.75f + i * 0.5f;
                    BB(cx - 0.22f, cx + 0.22f, 1.0f, 1.22f, z - 0.22f, z + 0.22f, "Wood#9A7A4A", false);
                    BB(cx - 0.19f, cx + 0.19f, 1.16f, 1.24f, z - 0.19f, z + 0.19f, c[i], false);
                }
                break;
            }
            case 1: // fruit: oranges, bananas, dates, grapes
            {
                string[] c = { "Crate#D2741C", "Crate#C9A227", "Crate#6B3B1E", "Crate#4B2E52" };
                for (int i = 0; i < 4; i++)
                {
                    float cx = x - 0.75f + i * 0.5f;
                    BB(cx - 0.23f, cx + 0.23f, 1.0f, 1.26f, z - 0.23f, z + 0.23f, "Wood#9A7A4A", false);
                    BB(cx - 0.2f, cx + 0.2f, 1.2f, 1.28f, z - 0.2f, z + 0.2f, c[i], false);
                }
                break;
            }
            case 2: // spices: sacks with the tops rolled down, and jars
            {
                for (int i = 0; i < 4; i++)
                {
                    float cx = x - 0.78f + i * 0.52f;
                    BB(cx - 0.24f, cx + 0.24f, 1.0f, 1.3f, z - 0.24f, z + 0.24f, "Cloth#B8A878", true);
                    BB(cx - 0.2f, cx + 0.2f, 1.24f, 1.34f, z - 0.2f, z + 0.2f, Spice(i), false);
                }
                break;
            }
            case 3: // meat: a white tiled counter, hanging cuts, a scale
            {
                BB(x - 1.0f, x + 1.0f, 1.0f, 1.08f, z - 0.3f, z + 0.3f, "Tile#C8C4B8", false);
                for (int i = 0; i < 3; i++)
                {
                    float cx = x - 0.7f + i * 0.7f;
                    BB(cx - 0.04f, cx + 0.04f, 1.75f, 2.16f, z - 0.04f, z + 0.04f, "Metal#8A8A80", false);
                    BB(cx - 0.2f, cx + 0.2f, 1.35f, 1.75f, z - 0.12f, z + 0.12f, "Cloth#8E2E2E", false);
                }
                BB(x + 0.55f, x + 0.85f, 1.08f, 1.35f, z - 0.14f, z + 0.14f, "Metal#6A6A60", false);
                break;
            }
            case 4: // bread: a tray of rounds and a sack of flour
            {
                BB(x - 1.0f, x + 1.0f, 1.0f, 1.06f, z - 0.35f, z + 0.35f, "Metal#9A9A8E", false);
                for (int i = 0; i < 6; i++)
                {
                    float cx = x - 0.8f + (i % 3) * 0.42f, cz = z - 0.16f + (i / 3) * 0.3f;
                    BB(cx - 0.16f, cx + 0.16f, 1.06f, 1.13f, cz - 0.13f, cz + 0.13f, "Cloth#C9A46A", false);
                }
                BB(x + 0.75f, x + 1.05f, 0f, 0.8f, z - 0.2f, z + 0.3f, "Cloth#C8BFA0", true);
                break;
            }
            default: // fried food and junk: a glass case with a lamp in it
            {
                BB(x - 1.0f, x + 1.0f, 1.0f, 1.06f, z - 0.32f, z + 0.32f, "Metal#8A8A7E", false);
                BB(x - 0.95f, x + 0.95f, 1.06f, 1.6f, z - 0.3f, z + 0.3f, "Glass#B8C6C4", false);
                BB(x - 0.5f, x + 0.5f, 1.12f, 1.28f, z - 0.18f, z + 0.18f, "Cloth#C08A2A", false);
                BB(x - 0.12f, x + 0.12f, 1.5f, 1.58f, z - 0.1f, z + 0.1f, "Lamp#FFE0A0", false);
                // the gas cylinder under the counter
                BB(x + 0.55f, x + 0.95f, 0f, 0.8f, z - 0.2f, z + 0.2f, "Metal#9A6A3A", true);
                break;
            }
        }
    }

    static string Spice(int i)
    {
        string[] s = { "Cloth#B3541E", "Cloth#C8A62A", "Cloth#6B2E2E", "Cloth#8A7A3A" };
        return s[i % s.Length];
    }

    // A seller standing behind the stall: built from the same boxes as everything else, so he
    // costs one draw group, never moves, and cannot be shot, hurt or killed.
    static void Figure(float x, float z, float face, int sd)
    {
        string[] shirt = { "Cloth#4A6B8A", "Cloth#8A6B4A", "Cloth#C7C3B6", "Cloth#5A6B4A", "Cloth#7A3A3A", "Cloth#2E4A5A" };
        string s = shirt[sd % shirt.Length];
        BB(x - 0.16f, x - 0.03f, 0f, 0.8f, z - 0.1f, z + 0.1f, "Cloth#2E2E33", true);
        BB(x + 0.03f, x + 0.16f, 0f, 0.8f, z - 0.1f, z + 0.1f, "Cloth#2E2E33", true);
        BB(x - 0.23f, x + 0.23f, 0.8f, 1.42f, z - 0.14f, z + 0.14f, s, true);
        BB(x - 0.31f, x - 0.23f, 0.84f, 1.4f, z - 0.1f, z + 0.1f, s, false);
        BB(x + 0.23f, x + 0.31f, 0.84f, 1.4f, z - 0.1f, z + 0.1f, s, false);
        BB(x - 0.11f, x + 0.11f, 1.42f, 1.49f, z - 0.11f, z + 0.11f, "Cloth#8A6A50", false);
        BB(x - 0.12f, x + 0.12f, 1.49f, 1.73f, z - 0.12f, z + 0.12f, "Cloth#8A6A50", false);
        BB(x - 0.13f, x + 0.13f, 1.66f, 1.77f, z - 0.13f, z + 0.13f, "Cloth#C7C3B6", false);
        // and the apron, because he is working
        BB(x - 0.2f, x + 0.2f, 0.62f, 1.0f, z + face * 0.13f, z + face * 0.16f, "Cloth#B8B2A0", false);
    }

    // ---------------------------------------------------------------- the rest of the street
    // The service strip behind each stall row: stacked crates, a skip, drums, a cart, a pickup
    // nobody has unloaded. It gives the middle of the market a flanking route with cover in it.
    static void BackAlleys()
    {
        BackStrip(B1a, B1b, 31);
        BackStrip(B3a, B3b, 63);
    }

    static void BackStrip(float za, float zb, int sd)
    {
        float zc = (za + zb) * 0.5f;
        for (float x = -47f; x < 48f; x += 6.5f)
        {
            int k = Mathf.RoundToInt((x + 100f) * 0.37f) + sd;
            switch (k % 5)
            {
                case 0:   // crates stacked three high, the best cover in the strip
                    BB(x - 0.6f, x + 0.6f, 0f, 0.62f, zc - 0.55f, zc + 0.55f, "Crate#8A6B3F", true);
                    BB(x - 0.55f, x + 0.55f, 0.62f, 1.2f, zc - 0.5f, zc + 0.5f, "Crate#7B5E36", true);
                    BB(x - 0.45f, x + 0.45f, 1.2f, 1.7f, zc - 0.42f, zc + 0.42f, "Crate#8F7040", false);
                    break;
                case 1:   // a skip, lid open
                    BB(x - 1.1f, x + 1.1f, 0f, 1.15f, zc - 0.75f, zc + 0.75f, "Metal#5A6A52", true);
                    BB(x - 1.0f, x + 1.0f, 1.0f, 1.2f, zc - 0.85f, zc - 0.7f, "Metal#4A5A44", false);
                    break;
                case 2:   // two drums and a sack
                    BB(x - 0.75f, x - 0.25f, 0f, 0.95f, zc - 0.3f, zc + 0.2f, "Metal#6A5A3A", true);
                    BB(x + 0.1f, x + 0.6f, 0f, 0.95f, zc - 0.1f, zc + 0.4f, "Metal#3A4A6A", true);
                    BB(x + 0.7f, x + 1.3f, 0f, 0.7f, zc - 0.35f, zc + 0.25f, "Cloth#9A8B62", true);
                    break;
                case 3:   // a pallet with a sheet over it
                    BB(x - 0.9f, x + 0.9f, 0f, 0.18f, zc - 0.7f, zc + 0.7f, "Wood#7A5B39", true);
                    BB(x - 0.85f, x + 0.85f, 0.18f, 0.85f, zc - 0.65f, zc + 0.65f, "Cloth#8A7A5A", true);
                    break;
                default:  // an empty stall frame, its canvas gone
                    BB(x - 1.0f, x + 1.0f, 1.9f, 1.96f, zc - 0.9f, zc + 0.9f, "Metal#4A4A42", false);
                    BB(x - 1.0f, x - 0.94f, 0f, 1.9f, zc - 0.9f, zc - 0.84f, "Metal#4A4A42", true);
                    BB(x + 0.94f, x + 1.0f, 0f, 1.9f, zc - 0.9f, zc - 0.84f, "Metal#4A4A42", true);
                    break;
            }
        }
        // one pickup left in the strip, half loaded
        Car(za < 0 ? -8f : 30f, zc, 90f, "NormalCar2", new Color(0.62f, 0.6f, 0.52f), 4.4f);
    }

    // The walls of the two blocks are cover too: a node every eight metres along each shop front,
    // close enough to the wall to be behind it, clear enough to step out from.
    static void WallCover()
    {
        for (float x = -46f; x <= 46f; x += 8f)
        {
            MapKit.Cover(x, A1a + 0.95f);
            MapKit.Cover(x, A4b - 0.95f);
        }
        // the well in the middle of the hall
        MapKit.CoverBox(-1.05f, 1.05f, -1.05f, 1.05f, 0.1f, 1.5f);
    }

    static void CrossAlleys()
    {
        // the well: the one landmark the market is known by, in the middle of the hall
        float wx = 0f, wz = 0f, wr = 1.05f;
        for (int i = 0; i < 10; i++)
        {
            float a = i * 36f * Mathf.Deg2Rad;
            float px = wx + Mathf.Cos(a) * wr, pz = wz + Mathf.Sin(a) * wr;
            BB(px - 0.2f, px + 0.2f, 0f, 1.0f, pz - 0.2f, pz + 0.2f, "Trim#9A9078", true);
        }
        BB(wx - wr, wx + wr, 0.9f, 1.0f, wz - wr, wz + wr, "Trim#8E846C", true);
        BB(wx - 0.75f, wx + 0.75f, 1.0f, 2.6f, wz - 0.08f, wz + 0.08f, "Metal#4A4A42", false);
        BB(wx - 0.75f, wx + 0.75f, 2.5f, 2.58f, wz - 0.75f, wz + 0.75f, "Metal#5A5A50", false);
        // a handcart left in the west cross, and a tuk-tuk in the east one
        Cart(-16f, -12f, 90f);
        TukTuk(16f, 14f, 96f);
    }

    // A handcart: two wheels, a plank bed, a load of crates.
    static void Cart(float x, float z, float yaw)
    {
        BB(x - 0.9f, x + 0.9f, 0.42f, 0.52f, z - 0.55f, z + 0.55f, "Wood#8A6B3F", true);
        BB(x - 0.85f, x - 0.7f, 0f, 0.42f, z - 0.5f, z + 0.5f, "Metal#4A4A42", false);
        BB(x + 0.7f, x + 0.85f, 0f, 0.42f, z - 0.5f, z + 0.5f, "Metal#4A4A42", false);
        BB(x - 0.6f, x + 0.6f, 0.52f, 0.95f, z - 0.4f, z + 0.4f, "Crate#8A6B3F", true);
        BB(x - 0.2f, x + 0.3f, 0.95f, 1.3f, z - 0.3f, z + 0.3f, "Crate#7B5E36", false);
        BB(x + 0.9f, x + 1.7f, 0.5f, 0.58f, z - 0.5f, z + 0.5f, "Wood#7A5B39", false);
    }

    static void TukTuk(float x, float z, float yaw)
    {
        var q = Quaternion.Euler(0f, yaw, 0f);
        Vector3 fwd = q * Vector3.forward, right = q * Vector3.right;
        System.Action<float, float, float, float, float, float, string, bool> part = (a, b, y0, y1, c, d, key, col) =>
        {
            MapKit.Box(new Vector3(x, 0f, z) + fwd * ((a + b) * 0.5f) + right * ((c + d) * 0.5f) + Vector3.up * ((y0 + y1) * 0.5f),
                new Vector3(Mathf.Abs(d - c), Mathf.Abs(y1 - y0), Mathf.Abs(b - a)), key, q, col);
        };
        part(-1.35f, 1.35f, 0.35f, 0.95f, -0.62f, 0.62f, "Cloth#B24A2A", true);
        part(-1.3f, 0.5f, 0.95f, 1.55f, -0.6f, 0.6f, "Metal#3A5A6A", true);
        part(0.5f, 1.3f, 0.3f, 1.0f, -0.55f, 0.55f, "Cloth#B24A2A", true);
        part(1.3f, 1.45f, 0.25f, 0.7f, -0.3f, 0.3f, "Metal#2A2A26", false);
        part(-0.9f, -0.3f, 0.95f, 1.3f, -0.62f, -0.56f, "Glass#22343D", false);
    }

    // Cars that are really there: the repo's own CC0 car models, parked where a market's would be.
    static void Cars()
    {
        Car(-47.5f, -21.5f, 12f, "NormalCar1", new Color(0.72f, 0.71f, 0.66f), 4.2f);
        Car(-41f, 21.6f, -8f, "Taxi", new Color(0.9f, 0.9f, 0.88f), 4.4f);
        Car(46f, -6.5f, 94f, "SUV", new Color(0.2f, 0.24f, 0.3f), 4.7f);
        Car(44.5f, 21.4f, 188f, "NormalCar2", new Color(0.55f, 0.2f, 0.18f), 4.3f);
        Car(-44f, 6.6f, 88f, "SportsCar", new Color(0.15f, 0.3f, 0.5f), 4.4f);
        Car(15.6f, -21.4f, 176f, "NormalCar1", new Color(0.35f, 0.45f, 0.35f), 4.2f);
        // the two that stand all day shouting for passengers: a microbus in the north alley and a
        // tuk-tuk in the south one. Each carries its own voice, so the call comes from the vehicle.
        StreetVehicles.Microbus(-38f, -21.5f);
        StreetVehicles.Tuktuk(-30f, 21.5f);
        // the traffic call crosses the market lane, the way a van squeezing through would
        StreetCall.SpawnPatrol("traffic", new Vector3(-30f, 1.4f, 6.5f), new Vector3(30f, 1.4f, 6.5f));
    }

    static void Car(float x, float z, float yaw, string model, Color paint, float len)
    {
        var c = Models.Car(model, new Vector3(x, 0.02f, z), yaw, paint, len, MapKit.Root);
        MapKit.CoverBox(x - len * 0.5f, x + len * 0.5f, z - 1.1f, z + 1.1f, 0.1f);
        if (c == null) Debug.LogWarning("SOUQ: car model missing " + model);
    }

    // ---------------------------------------------------------------- lights
    static void Lights()
    {
        // string lights down every alley: the market's own ceiling
        StringLights(-21.5f, MinX + 5f, MaxX - 5f);
        StringLights(-6.5f, MinX + 5f, MaxX - 5f);
        StringLights(6.5f, MinX + 5f, MaxX - 5f);
        StringLights(21.5f, MinX + 5f, MaxX - 5f);
        StringLights(0f, XW0, XW1);
        // a few real lights so the alleys are not flat: one per alley, two in the hall
        MapKit.Point(new Vector3(-14f, 3.6f, -21.5f), 30f, 1.1f, new Color(1f, 0.78f, 0.5f));
        MapKit.Point(new Vector3(30f, 3.6f, -6.5f), 30f, 1.1f, new Color(1f, 0.78f, 0.5f));
        MapKit.Point(new Vector3(-30f, 3.6f, 6.5f), 30f, 1.0f, new Color(1f, 0.78f, 0.5f));
        MapKit.Point(new Vector3(20f, 3.6f, 21.5f), 30f, 1.0f, new Color(1f, 0.78f, 0.5f));
        // the street lamps at the two entrances
        MapKit.Lamp(-50.5f, -6.5f);
        MapKit.Lamp(50.5f, 6.5f);
    }

    static void StringLights(float z, float x0, float x1)
    {
        BB(x0, x1, 3.52f, 3.56f, z - 0.02f, z + 0.02f, "Metal#2A2A26", false);
        int i = 0;
        for (float x = x0 + 1.4f; x < x1; x += 3.1f, i++)
            BB(x - 0.07f, x + 0.07f, 3.32f, 3.48f, z - 0.07f, z + 0.07f, (i % 4 == 0) ? "Lamp#FFD08A" : "Lamp#FFB45A", false);
    }

    // ---------------------------------------------------------------- nav, spawns, minimap
    static void Nav()
    {
        // Grid clears the list: the alleys and the hall are the ground floor of the fight
        MapKit.Grid(MinX + 4f, MaxX - 4f, A1a, A4b, 4f, 0.2f);
        MapKit.GridAdd(-49f, 49f, HLa + 0.6f, HLb - 0.6f, 4f, 0.2f);
        MapKit.GridAdd(XW0 + 0.5f, XW1 - 0.5f, A1a, A4b, 3f, 0.2f);
        MapKit.GridAdd(XE0 + 0.5f, XE1 - 0.5f, A1a, A4b, 3f, 0.2f);
        // the roofs, which run the length of each block
        MapKit.GridAdd(MinX + 4f, MaxX - 4f, NB + 2.5f, NF - 1.5f, 5f, NH + 0.2f);
        MapKit.GridAdd(MinX + 4f, MaxX - 4f, SF + 1.5f, SB - 2.5f, 5f, SH + 0.2f);
        // the cover spots collected during the build become navigation nodes the squad can use
        MapKit.FlushCovers();
        // the stair chains, so a squad can come over the top and drop into the market
        StairChain(MinX + 26f * 0.28f, NF, -1f, NH, 21);
        StairChain(0f + 26f * 0.28f, SF, 1f, SH, 47);
    }

    static void StairChain(float x, float zF, float outward, float h, int sd)
    {
        float zc = zF + outward * 0.78f;
        int flights = Mathf.Max(2, Mathf.CeilToInt(h / 3.6f));
        float rise = h / flights, run = 4.6f, y = 0f;
        MapKit.Waypoints.Add(new Vector3(x, 0.25f, zF + outward * 1.6f));
        for (int i = 0; i < flights; i++)
        {
            float xa = (i % 2 == 0) ? x - run * 0.5f : x + run * 0.5f;
            float xb = (i % 2 == 0) ? x + run * 0.5f : x - run * 0.5f;
            for (int k = 1; k <= 2; k++)
                MapKit.Waypoints.Add(new Vector3(Mathf.Lerp(xa, xb, k / 3f), y + rise * k / 3f + 0.3f, zc));
            y += rise;
            MapKit.Waypoints.Add(new Vector3(xb, y + 0.3f, zc));
        }
        // onto the roof proper, at the point the stair actually arrives
        float arr = (flights % 2 == 0) ? x - run * 0.5f : x + run * 0.5f;
        MapKit.Waypoints.Add(new Vector3(arr, h + 0.3f, zF - outward * 1.2f));
    }

    static void SpawnPoints()
    {
        // four engagement areas: the west entrance, the middle of the market, the east cross, the east end
        MapKit.Spawn(-46f, -21.5f); MapKit.Spawn(-40f, -6.5f); MapKit.Spawn(-46f, 0f);
        MapKit.Spawn(-2f, -21.5f); MapKit.Spawn(2f, -6.5f); MapKit.Spawn(0f, 21.5f);
        MapKit.Spawn(16f, -1.5f); MapKit.Spawn(-16f, 21.5f); MapKit.Spawn(-16f, -6.5f);
        MapKit.Spawn(44f, -21.5f); MapKit.Spawn(44f, 6.5f); MapKit.Spawn(40f, 21.5f);
        // the minimap: alleys and hall open, the blocks solid
        MapKit.MR(MinX + 3f, MaxX - 3f, A1a, A1b, 1, "MARKET");
        MapKit.MR(MinX + 3f, MaxX - 3f, A2a, A2b, 1, "MARKET");
        MapKit.MR(MinX + 3f, MaxX - 3f, A3a, A3b, 1, "MARKET");
        MapKit.MR(MinX + 3f, MaxX - 3f, A4a, A4b, 1, "MARKET");
        MapKit.MR(XW0, XW1, A1a, A4b, 1, "MARKET");
        MapKit.MR(XE0, XE1, A1a, A4b, 1, "MARKET");
        MapKit.MR(-50f, 50f, HLa, HLb, 2, "MARKET");
        MapKit.MR(MinX, MaxX, NB, NF, 0, "MARKET");
        MapKit.MR(MinX, MaxX, SF, SB, 0, "MARKET");
        MapKit.MR(MinX + 3f, MaxX - 3f, B1a, B1b, 5, "MARKET");
        MapKit.MR(MinX + 3f, MaxX - 3f, B3a, B3b, 5, "MARKET");
    }

    // ---------------------------------------------------------------- small helpers
    // A box written by two corners in any order, which is most of what a market is made of.
    static void BB(float xa, float xb, float ya, float yb, float za, float zb, string key, bool col = true)
    {
        MapKit.B(Mathf.Min(xa, xb), Mathf.Max(xa, xb), Mathf.Min(ya, yb), Mathf.Max(ya, yb), Mathf.Min(za, zb), Mathf.Max(za, zb), key, col);
    }

    // A ramp that climbs along X, for the fire stairs.
    static void RampX(float x0, float x1, float zc, float width, float y0, float y1, string key = "Metal#454842")
    {
        float dx = x1 - x0, dy = y1 - y0;
        float len = Mathf.Sqrt(dx * dx + dy * dy);
        float ang = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
        MapKit.Box(new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f - 0.09f, zc),
            new Vector3(len, 0.18f, width), key, Quaternion.Euler(0f, 0f, ang));
    }

    // ---------------------------------------------------------------- signs
    static readonly string[] SignTex =
    {
        "souq_01", "souq_02", "souq_03", "souq_04", "souq_05", "souq_06",
        "souq_07", "souq_08", "souq_09", "souq_10", "souq_11", "souq_12"
    };

    static void Sign(float x, float y, float zF, float outward, string tex, float w, float h)
    {
        if (MapKit.Root == null) return;
        var g = new GameObject("Sign_" + tex);
        g.transform.SetParent(MapKit.Root, false);
        g.transform.position = new Vector3(x, y, zF + outward * 0.09f);
        g.transform.rotation = Quaternion.LookRotation(new Vector3(0f, 0f, -outward), Vector3.up);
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

    // ---------------------------------------------------------------- cinematics
    // The five points chapter one's cutscene stands on. Nothing is drawn here: they are empty
    // transforms the camera visits, named so the shot list in Resources/Cinematics can find them.
    static void CinemaAnchors()
    {
        Anchor("CS1_A1", new Vector3(-50f, 0.2f, -21.5f));    // mouth of alley 1 at the west street end
        Anchor("CS1_A2", new Vector3(0f, 0.2f, -21.5f));      // middle of alley 1, the fountain spot
        Anchor("CS1_A3", new Vector3(12f, 0.2f, -22f));       // two metres off a north block shop window
        Anchor("CS1_A4", new Vector3(-44.7f, 0.2f, -22f));    // foot of the fire stairs up to the vegetable roof
        Anchor("CS1_A5", new Vector3(-20f, 14.2f, -30f));     // north block roof, over the alley and the city
    }

    static void Anchor(string name, Vector3 p)
    {
        var go = new GameObject(name);
        go.transform.SetParent(MapKit.Root, false);
        go.transform.position = p;
        Debug.Log("SOUQ: anchor " + name + " at " + p.x.ToString("F1") + ", " + p.y.ToString("F1") + ", " + p.z.ToString("F1"));
    }
}
