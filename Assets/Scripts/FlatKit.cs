using System.Collections.Generic;
using UnityEngine;

// ============================================================ FLAT KIT
// One builder for an Egyptian flat, so every house in every map is furnished from the same parts
// with a different arrangement and a different palette. Nothing here is a new model: it is all
// boxes from MapKit, batched the same way the walls are, so a street of flats costs what the walls
// cost and not a draw call per chair.
//
// A flat is: a corridor off the stair, a kitchen and a bath at the back of it, and rooms in front.
// Which room is the living room, which way the sofa faces, whether there is a rug, a ceiling fan, a
// water heater on the bath wall or a balcony on the street, all come out of the seed, so two flats
// in the same block are never the same flat.
public struct FlatStyle
{
    public string KitchenBody, KitchenTop, KitchenFloor, BathTile, BathFloor;
    public string Sofa, SofaCover, Rug, Curtain, Bed, BedCloth, Wardrobe, Fridge, Tap;
    public bool HasRug, HasFan, HasHeater, HasBalcony, HasCurtain, BathFirst;
    public int Living;          // which room off the corridor is the living room
    public int Burners;         // four or five, the way Egyptian stoves come
    public int SofaWall;        // 0: the sofa backs onto the outer wall, 1: onto the corridor wall
}

public static class FlatKit
{
    // the palettes. Egyptian flats are painted in these, not in grey.
    static readonly string[] KitchenBodies = { "Wood#7A5B39", "Metal#9AA0A6", "Wood#5E4630", "Metal#C4C0B8", "Wood#8A6A44" };
    static readonly string[] KitchenTops = { "Trim#D8D2C4", "Dark#3A3A38", "Trim#E4DED0", "Dark#4A4640", "Trim#C8C0B0" };
    static readonly string[] KitchenFloors = { "Tile#8E8878", "Tile#9A9484", "Tile#A8A090" };
    static readonly string[] BathTiles = { "Tile#9AA6AA", "Tile#8EA0A8", "Tile#A8B0A6", "Tile#B0A89A", "Tile#8A9AA6" };
    static readonly string[] BathFloors = { "Tile#7E8A8E", "Tile#8A9498", "Tile#6E7A7E" };
    static readonly string[] Sofas = { "Cloth#3E5B7A", "Cloth#8A4A3A", "Cloth#4A6B4A", "Cloth#6B5A7A", "Cloth#A08A5A" };
    static readonly string[] Covers = { "Cloth#C7C3B6", "Cloth#B9A87E", "Cloth#D8D2C4", "Cloth#8E8A7A" };
    static readonly string[] Rugs = { "Cloth#8A3A3A", "Cloth#2E4A5A", "Cloth#5A4A2E", "Cloth#3A5A46", "Cloth#6B3A5A" };
    static readonly string[] Curtains = { "Cloth#B9A87E", "Cloth#7A8A9A", "Cloth#A85A3A", "Cloth#C7C3B6" };
    static readonly string[] Beds = { "Wood#7A5B39", "Wood#6B4E33", "Metal#8A8A80" };
    static readonly string[] BedCloths = { "Cloth#B8B2A0", "Cloth#C7C3B6", "Cloth#9AB0C0", "Cloth#C0A88A" };
    static readonly string[] Wardrobes = { "Wood#6B4E33", "Wood#7A5B39", "Metal#9AA0A6" };
    static readonly string[] Fridges = { "Trim#A8A092", "Trim#E4E2DC", "Metal#B0B4B8" };

    static int Pick(ref uint s, int n)
    {
        s = s * 1664525u + 1013904223u;
        return (int)((s >> 16) % (uint)n);
    }

    // Everything that makes one flat different from the next, from one number.
    public static FlatStyle Style(int seed)
    {
        uint s = (uint)seed * 2654435761u + 12345u;
        var st = new FlatStyle();
        st.KitchenBody = KitchenBodies[Pick(ref s, KitchenBodies.Length)];
        st.KitchenTop = KitchenTops[Pick(ref s, KitchenTops.Length)];
        st.KitchenFloor = KitchenFloors[Pick(ref s, KitchenFloors.Length)];
        st.BathTile = BathTiles[Pick(ref s, BathTiles.Length)];
        st.BathFloor = BathFloors[Pick(ref s, BathFloors.Length)];
        st.Sofa = Sofas[Pick(ref s, Sofas.Length)];
        st.SofaCover = Covers[Pick(ref s, Covers.Length)];
        st.Rug = Rugs[Pick(ref s, Rugs.Length)];
        st.Curtain = Curtains[Pick(ref s, Curtains.Length)];
        st.Bed = Beds[Pick(ref s, Beds.Length)];
        st.BedCloth = BedCloths[Pick(ref s, BedCloths.Length)];
        st.Wardrobe = Wardrobes[Pick(ref s, Wardrobes.Length)];
        st.Fridge = Fridges[Pick(ref s, Fridges.Length)];
        st.Tap = Pick(ref s, 3) == 0 ? "Metal#C8A24A" : "Metal#B8B8AE";     // brass on some
        st.HasRug = Pick(ref s, 3) != 0;
        st.HasFan = Pick(ref s, 2) == 0;
        st.HasHeater = Pick(ref s, 3) != 2;
        st.HasBalcony = Pick(ref s, 2) == 0;
        st.HasCurtain = Pick(ref s, 3) != 0;
        st.BathFirst = Pick(ref s, 2) == 0;
        st.Living = Pick(ref s, 3);
        st.Burners = Pick(ref s, 2) == 0 ? 5 : 4;
        st.SofaWall = Pick(ref s, 2);
        return st;
    }

    // ---------------------------------------------------------------- helpers
    static void B(float xa, float xb, float ya, float yb, float za, float zb, string key, bool col = true)
    {
        MapKit.B(Mathf.Min(xa, xb), Mathf.Max(xa, xb), Mathf.Min(ya, yb), Mathf.Max(ya, yb),
                 Mathf.Min(za, zb), Mathf.Max(za, zb), key, col);
    }

    // The same door the district and the souq use: a real leaf on a pivot, with its sound.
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

    // A doorway in the corridor wall: the two wall pieces either side, the lintel, and the door.
    static void CorridorDoor(float c1, int dir, float y, float top, float za, float zb)
    {
        float dz = (za + zb) * 0.5f;
        float xa = Mathf.Min(c1, c1 + dir * 0.12f), xb = Mathf.Max(c1, c1 + dir * 0.12f);
        B(xa, xb, y, top, za, dz - 0.55f, "Wall#D8CEB4", true);
        B(xa, xb, y, top, dz + 0.55f, zb, "Wall#D8CEB4", true);
        B(xa, xb, y + 2.1f, top, dz - 0.55f, dz + 0.55f, "Wall#D8CEB4", false);
        Door(c1, dz - 0.55f, 270f, 1.0f, 2.1f, dir > 0 ? 96f : -96f, y);
        // A node on each side of the opening, on the door's own centre line. The room grid the map lays
        // down is 2.6 m and the doors are 3.6 m apart, so without these a man in a room has no node he
        // can see the corridor from, and a man who cannot see a node walks at the player through the
        // wall. Two nodes 0.45 m apart either side of the opening give PathStep a clear line through it.
        MapKit.RoomNodes.Add(new Vector3(c1 - dir * 0.45f, y + 0.1f, dz));
        MapKit.RoomNodes.Add(new Vector3(c1 + dir * 0.45f, y + 0.1f, dz));
    }

    // A window in the outer wall, with its sill and, on some flats, a curtain beside it.
    static void OuterWindow(float outer, float wt, float y, float wz, float half, FlatStyle st)
    {
        float wa = outer < 0f ? outer - wt : outer, wb = outer < 0f ? outer : outer + wt;
        B(wa, wb, y + 0.95f, y + 2.05f, wz - half, wz + half, "Glass#22343D", false);
        B(wa, wb, y + 0.90f, y + 0.95f, wz - half - 0.06f, wz + half + 0.06f, "Trim#D8D2C4", false);
        if (st.HasCurtain)
        {
            B(wa, wb, y + 0.90f, y + 2.10f, wz - half - 0.12f, wz - half - 0.04f, st.Curtain, false);
            B(wa, wb, y + 0.90f, y + 2.10f, wz + half + 0.04f, wz + half + 0.12f, st.Curtain, false);
            B(wa, wb, y + 2.06f, y + 2.10f, wz - half - 0.16f, wz + half + 0.16f, "Metal#6A6A60", false);
        }
        // A node inside the window. With only the doorways and the corridor in a flat the peek test has
        // nothing to prefer and every man posts beside his own door; this gives him a real window to
        // shoot from. The inside is the side the wall is not on, which the outer face already says.
        float inX = outer < 0f ? outer + wt + 0.6f : outer - wt - 0.6f;
        MapKit.RoomNodes.Add(new Vector3(inX, y + 0.1f, wz));
    }

    // ---------------------------------------------------------------- the flat
    public static void Build(float xWall, float xOut, float z0, float z1, float y, float fh, float wt, int seed)
    {
        var st = Style(seed);
        int dir = (int)Mathf.Sign(xOut - xWall);
        float c0 = xWall, c1 = xWall + dir * 1.45f;         // the corridor
        float r0 = c1, r1 = xOut - dir * wt;                // the rooms' outer wall
        float top = y + fh;
        float D = z1 - z0;
        // the back band of the flat is the kitchen and the bath; the rest of the depth is rooms
        float KB = Mathf.Clamp(D * 0.31f, 3.0f, 4.4f);
        float roomsD = D - KB;
        int rooms = Mathf.Max(1, Mathf.RoundToInt(roomsD / 3.6f));
        float step = roomsD / rooms;
        float kz = z0 + KB * 0.5f;
        // the wall across the back band, and the one between the band and the first room
        B(r0, r1, y, top, kz - 0.10f, kz + 0.10f, "Wall#D8CEB4", true);
        B(r0, r1, y, top, z0 + KB - 0.12f, z0 + KB + 0.12f, "Wall#D8CEB4", true);
        if (st.BathFirst)
        {
            Bath(r0, r1, z0, kz, y, wt, st);
            Kitchen(r0, r1, kz, z0 + KB, y, wt, st);
        }
        else
        {
            Kitchen(r0, r1, z0, kz, y, wt, st);
            Bath(r0, r1, kz, z0 + KB, y, wt, st);
        }
        CorridorDoor(c1, dir, y, top, z0, kz);
        CorridorDoor(c1, dir, y, top, kz, z0 + KB);
        for (int i = 0; i < rooms; i++)
        {
            float za = z0 + KB + i * step, zb = za + step;
            // the partition between rooms, with a 1 m doorway
            if (i > 0)
            {
                B(r0, r1, y, top, za - 0.12f, za + 0.12f, "Wall#D8CEB4", true);
                B(r0, r0 + 0.9f, y, y + 2.1f, za - 0.12f, za + 0.12f, "Wall#D8CEB4", false);
            }
            CorridorDoor(c1, dir, y, top, za, zb);
            bool living = (i == st.Living % rooms);
            MapKit.MR(Mathf.Min(c1, r1), Mathf.Max(c1, r1), za + 0.14f, zb - 0.14f, 2, living ? "LIVING" : "ROOM");
            Room(r0, r1, za, zb, y, wt, st, living);
        }
        // the corridor floor is tiled, and a bulb over it
        B(c0, c1, y, y + 0.02f, z0, z1, "Tile#9A9484", false);
        // Nodes down the flat's own corridor, which is the only way out of any room in it, and the
        // anchor a man waits on. A man needs a node in the room he is standing in for the path solver to
        // have anything to aim at, and the corridor is where those paths meet.
        MapKit.RoomNodes.Add(new Vector3((c0 + c1) * 0.5f, y + 0.1f, z0 + 1.2f));
        MapKit.RoomNodes.Add(new Vector3((c0 + c1) * 0.5f, y + 0.1f, (z0 + z1) * 0.5f));
        MapKit.RoomNodes.Add(new Vector3((c0 + c1) * 0.5f, y + 0.1f, z1 - 1.2f));
        MapKit.SpawnIn((c0 + c1) * 0.5f, (z0 + z1) * 0.5f, y + 0.1f);
        B(c0 + dir * 0.1f, c1 - dir * 0.1f, y + 2.45f, y + 2.6f, (z0 + z1) * 0.5f - 0.1f, (z0 + z1) * 0.5f + 0.1f, "Lamp#FFD9A0", false);
        MapKit.Point(new Vector3((c0 + c1) * 0.5f, y + 2.3f, (z0 + z1) * 0.5f), 7f, 0.8f, new Color(1f, 0.86f, 0.66f));
        MapKit.MR(Mathf.Min(c0, c1), Mathf.Max(c0, c1), z0, z1, 3, null);
    }

    // ---------------------------------------------------------------- kitchen
    // A galley kitchen: cupboards along the outer wall with their doors on, a granite top, a
    // stainless sink, a stove at the end of the run, a fridge, shelves, and the window over the top.
    static void Kitchen(float x0, float x1, float z0, float z1, float y, float wt, FlatStyle st)
    {
        float od = Mathf.Sign(x1 - x0);                 // points at the outer wall
        float inner = x0, outer = x1;
        float wz = (z0 + z1) * 0.5f;
        B(x0, x1, y, y + 0.02f, z0, z1, st.KitchenFloor, false);
        OuterWindow(outer, wt, y, wz, 0.55f, st);
        // the cupboards, their doors, their handles, and the granite top over them
        float cIn = outer - od * 0.62f;
        B(cIn, outer, y, y + 0.88f, z0 + 0.16f, z1 - 0.16f, st.KitchenBody, true);
        B(outer - od * 0.66f, outer, y + 0.88f, y + 0.94f, z0 + 0.10f, z1 - 0.10f, st.KitchenTop, true);
        int doors = Mathf.Max(2, Mathf.RoundToInt((z1 - z0) / 0.65f));
        float dw = (z1 - z0 - 0.32f) / doors;
        for (int d = 0; d < doors; d++)
        {
            float za = z0 + 0.16f + d * dw;
            B(cIn + od * 0.02f, cIn - od * 0.02f, y + 0.06f, y + 0.84f, za + 0.03f, za + dw - 0.03f, st.KitchenBody, false);
            B(cIn + od * 0.05f, cIn - od * 0.01f, y + 0.66f, y + 0.70f, za + dw * 0.5f - 0.12f, za + dw * 0.5f + 0.12f, st.Tap, false);
        }
        // the sink sunk into the top, and the tap behind it
        B(outer - od * 0.54f, outer - od * 0.12f, y + 0.80f, y + 0.90f, wz - 0.34f, wz + 0.34f, "Metal#8E8E84", false);
        B(outer - od * 0.52f, outer - od * 0.44f, y + 0.94f, y + 1.22f, wz - 0.03f, wz + 0.03f, st.Tap, false);
        B(outer - od * 0.50f, outer - od * 0.30f, y + 1.18f, y + 1.22f, wz - 0.15f, wz + 0.15f, st.Tap, false);
        // the stove at the far end of the run: four or five burners under a hood
        float ez = z1 - 0.78f;
        B(outer - od * 0.64f, outer, y + 0.94f, y + 0.99f, ez - 0.36f, ez + 0.36f, "Metal#3A3A36", false);
        int n = st.Burners;
        for (int b = 0; b < n; b++)
        {
            float bx = outer - od * (0.20f + 0.20f * (b % 2));
            float bzz = ez - 0.22f + (n == 5 ? 0.22f * (b / 2) : 0.28f * (b / 2));
            B(bx - 0.07f, bx + 0.07f, y + 0.99f, y + 1.01f, bzz - 0.07f, bzz + 0.07f, "Dark#141210", false);
        }
        B(outer - od * 0.66f, outer - od * 0.10f, y + 1.95f, y + 2.10f, ez - 0.34f, ez + 0.34f, "Metal#8A8A80", false);
        // the fridge against the corridor wall, the shelves over the top, a bin in the corner
        B(inner + od * 0.16f, inner + od * 0.86f, y, y + 1.78f, z1 - 0.86f, z1 - 0.16f, st.Fridge, true);
        B(inner + od * 0.18f, inner + od * 0.84f, y + 1.78f, y + 1.82f, z1 - 0.84f, z1 - 0.18f, "Metal#6A6A60", false);
        B(inner + od * 0.18f, inner + od * 0.24f, y + 0.90f, y + 1.50f, z1 - 0.80f, z1 - 0.24f, "Metal#8A8A80", false);
        for (int sh = 0; sh < 2; sh++)
            B(outer - od * 0.36f, outer - od * 0.06f, y + 1.52f + sh * 0.42f, y + 1.57f + sh * 0.42f,
              z0 + 0.24f, z1 - 0.95f, "Wood#6B4E33", false);
        B(inner + od * 0.18f, inner + od * 0.50f, y, y + 0.55f, z0 + 0.16f, z0 + 0.48f, "Metal#5A5A52", true);
        MapKit.Point(new Vector3((x0 + x1) * 0.5f, y + 2.35f, wz), 5f, 0.75f, new Color(1f, 0.9f, 0.72f));
        MapKit.MR(Mathf.Min(x0, x1), Mathf.Max(x0, x1), z0, z1, 2, "KITCHEN");
    }

    // ---------------------------------------------------------------- bath
    // The bath: tiled to shoulder height, a toilet and a basin with its mirror, a shower in the far
    // corner, a small water heater on the wall, a towel, and a window.
    static void Bath(float x0, float x1, float z0, float z1, float y, float wt, FlatStyle st)
    {
        float od = Mathf.Sign(x1 - x0);
        float inner = x0, outer = x1;
        B(x0, x1, y, y + 0.02f, z0, z1, st.BathFloor, false);
        OuterWindow(outer, wt, y, (z0 + z1) * 0.5f, 0.40f, st);
        B(inner + od * 0.10f, inner + od * 0.14f, y, y + 1.90f, z0 + 0.10f, z1 - 0.10f, st.BathTile, false);
        // the toilet
        float tz = z0 + 0.62f;
        B(inner + od * 0.14f, inner + od * 0.34f, y + 0.32f, y + 0.92f, tz - 0.22f, tz + 0.22f, "Trim#E6E2D6", true);
        B(inner + od * 0.30f, inner + od * 0.82f, y, y + 0.40f, tz - 0.21f, tz + 0.21f, "Trim#E6E2D6", true);
        B(inner + od * 0.28f, inner + od * 0.86f, y + 0.40f, y + 0.45f, tz - 0.23f, tz + 0.23f, "Trim#F2EEE2", false);
        // the basin, its tap, and the mirror over it
        float bz = z0 + 1.42f;
        B(inner + od * 0.14f, inner + od * 0.60f, y + 0.76f, y + 0.88f, bz - 0.30f, bz + 0.30f, "Trim#E6E2D6", true);
        B(inner + od * 0.20f, inner + od * 0.52f, y + 0.88f, y + 0.93f, bz - 0.17f, bz + 0.17f, "Metal#B8B8AE", false);
        B(inner + od * 0.16f, inner + od * 0.20f, y + 0.93f, y + 1.12f, bz - 0.02f, bz + 0.02f, st.Tap, false);
        B(inner + od * 0.12f, inner + od * 0.16f, y + 1.30f, y + 1.80f, bz - 0.26f, bz + 0.26f, "Glass#9AB0B8", false);
        // the shower in the far corner: a tray, a glass screen and a head
        B(outer - od * 1.00f, outer, y, y + 0.06f, z1 - 1.00f, z1, "Tile#6E7A7E", false);
        B(outer - od * 1.00f, outer - od * 0.94f, y + 0.06f, y + 1.95f, z1 - 1.00f, z1, "Glass#8FA8B0", false);
        B(outer - od * 0.94f, outer - od * 0.06f, y + 0.06f, y + 1.95f, z1 - 1.00f, z1 - 0.94f, "Glass#8FA8B0", false);
        B(outer - od * 0.30f, outer - od * 0.20f, y + 1.85f, y + 2.02f, z1 - 0.65f, z1 - 0.55f, "Metal#B8B8AE", false);
        // the water heater on the wall, and a towel on its rail
        if (st.HasHeater)
        {
            B(inner + od * 0.14f, inner + od * 0.42f, y + 1.60f, y + 2.15f, z1 - 0.62f, z1 - 0.16f, "Trim#E4E2DC", false);
            B(inner + od * 0.14f, inner + od * 0.20f, y + 2.15f, y + 2.45f, z1 - 0.44f, z1 - 0.38f, "Metal#8A8A80", false);
        }
        B(inner + od * 0.12f, inner + od * 0.16f, y + 1.55f, y + 1.58f, z1 - 1.35f, z1 - 0.70f, "Metal#6A6A60", false);
        B(inner + od * 0.16f, inner + od * 0.24f, y + 1.05f, y + 1.55f, z1 - 1.28f, z1 - 0.78f, st.SofaCover, false);
        MapKit.Point(new Vector3((x0 + x1) * 0.5f, y + 2.35f, (z0 + z1) * 0.5f), 4f, 0.7f, new Color(1f, 0.95f, 0.85f));
        MapKit.MR(Mathf.Min(x0, x1), Mathf.Max(x0, x1), z0, z1, 2, "BATH");
    }

    // ---------------------------------------------------------------- a room
    // A bedroom: the bed against the outer wall, a wardrobe at the back. The living room: a sofa
    // with its covers, a table in the middle, the television opposite, and on some flats a rug and
    // a ceiling fan. The window, and what is behind the furniture, is the same either way.
    static void Room(float x0, float x1, float z0, float z1, float y, float wt, FlatStyle st, bool living)
    {
        float od = Mathf.Sign(x1 - x0);
        float inner = x0, outer = x1;
        float wOut = outer - od * 0.05f;
        if (!living)
        {
            // the bed along the outer wall, the wardrobe at the back of the room
            B(wOut, outer - od * 1.05f, y, y + 0.55f, z0 + 0.30f, z0 + 2.30f, st.Bed, true);
            B(wOut, outer - od * 1.00f, y + 0.55f, y + 0.68f, z0 + 0.35f, z0 + 2.25f, st.BedCloth, false);
            B(wOut, outer - od * 0.95f, y + 0.68f, y + 0.78f, z0 + 0.40f, z0 + 0.95f, "Cloth#F2EEE2", false);
            B(outer - od * 1.15f, outer - od * 1.85f, y, y + 1.90f, z1 - 1.10f, z1 - 0.25f, st.Wardrobe, true);
            B(outer - od * 1.18f, outer - od * 1.82f, y + 0.95f, y + 1.00f, z1 - 1.05f, z1 - 0.30f, "Metal#8A8A80", false);
            if (st.HasRug)
                B(inner + od * 1.0f, outer - od * 1.3f, y + 0.02f, y + 0.04f, z0 + 0.55f, z1 - 0.45f, st.Rug, false);
        }
        else
        {
            // the sofa: on the outer wall or on the corridor wall, depending on the flat
            float sOut = st.SofaWall == 0 ? outer : inner;
            float sIn = st.SofaWall == 0 ? outer - od * 0.95f : inner + od * 0.95f;
            // a sofa against the corridor wall stops short of the door, or nobody could get in
            float sa = z0 + 0.40f, sb = st.SofaWall == 0 ? z1 - 0.40f : (z0 + z1) * 0.5f - 0.85f;
            B(sIn, sOut, y, y + 0.45f, sa, sb, st.Sofa, true);
            B(sIn, sOut, y + 0.45f, y + 0.85f, sa, sa + 0.40f, st.Sofa, false);
            // the covers thrown over it, the way every Egyptian sofa has them
            B(sIn + od * 0.05f, sOut - od * 0.05f, y + 0.45f, y + 0.50f, sa + 0.45f, sb - 0.45f, st.SofaCover, false);
            B(sIn + od * 0.10f, sIn + od * 0.55f, y + 0.50f, y + 0.78f, sa + 0.50f, sa + 1.00f, st.SofaCover, false);
            B(sIn + od * 0.10f, sIn + od * 0.55f, y + 0.50f, y + 0.78f, sb - 1.00f, sb - 0.50f, st.SofaCover, false);
            // the table in the middle, and the television on its stand opposite
            float tz = (z0 + z1) * 0.5f;
            float tMid = (inner + outer) * 0.5f;
            B(tMid - od * 0.45f, tMid + od * 0.45f, y, y + 0.42f, tz - 0.60f, tz + 0.60f, "Wood#8E6A44", true);
            float vWall = st.SofaWall == 0 ? inner : outer;
            float vIn = st.SofaWall == 0 ? inner + od * 0.15f : outer - od * 0.15f;
            float vOut = st.SofaWall == 0 ? inner + od * 0.50f : outer - od * 0.50f;
            B(vIn, vOut, y, y + 0.50f, z1 - 1.40f, z1 - 0.40f, "Wood#6B4E33", true);
            B(vIn + od * 0.05f, vOut - od * 0.05f, y + 0.50f, y + 1.10f, z1 - 1.30f, z1 - 0.50f, "Glass#1E2A32", false);
            if (st.HasRug)
                B(tMid - od * 1.1f, tMid + od * 1.1f, y + 0.02f, y + 0.04f, tz - 1.5f, tz + 1.5f, st.Rug, false);
            if (st.HasFan)
            {
                // a ceiling fan, still: the blades are part of the batch, so it costs nothing
                float fx = tMid, fz = tz;
                B(fx - 0.06f, fx + 0.06f, y + 2.30f, y + 2.52f, fz - 0.06f, fz + 0.06f, "Metal#8A8A80", false);
                for (int b = 0; b < 3; b++)
                {
                    float a = b * 2.0944f;
                    float dx = Mathf.Cos(a) * 0.55f, dz = Mathf.Sin(a) * 0.55f;
                    B(fx + dx - 0.16f, fx + dx + 0.16f, y + 2.30f, y + 2.33f, fz + dz - 0.16f, fz + dz + 0.16f, "Wood#6B4E33", false);
                }
            }
        }
        // the window in the outer wall, and the cover in the corner
        OuterWindow(outer, wt, y, (z0 + z1) * 0.5f, 0.85f, st);
        MapKit.Cover(inner + od * 1.6f, z1 - 0.8f, y + 0.1f);
        MapKit.Cover(inner + od * 2.2f, z0 + 1.2f, y + 0.1f);
    }
}
