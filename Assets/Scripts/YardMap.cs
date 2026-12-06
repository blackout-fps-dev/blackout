using System.Collections.Generic;
using UnityEngine;

// YARD - the map he picked. 72 x 72 m, one level, three lanes, five hard cover blocks and a bus in
// the middle. The point of it is geometric: the space is small and every lane crosses the centre, so
// an enemy cannot stand a street away and be invisible, which is what the metro let happen.
// Everything is batched the same way the metro is: one mesh per material per 16 m cell, so the whole
// yard is a couple of dozen draw calls and a single shadow pass.
public static class YardMap
{
    public static List<MapRect> Map = new List<MapRect>();
    public static Vector3 PlayerStart = new Vector3(-28f, 0.1f, 0f);
    public static float PlayerYaw = 90f;
    public static List<Vector3> Spawns = new List<Vector3>();
    public static List<Vector3> Waypoints = new List<Vector3>();
    public static Bounds Walkable = new Bounds(Vector3.zero, new Vector3(76f, 24f, 76f));
    public static List<Light> Flicker = new List<Light>();

    const float Half = 36f;   // the yard runs -36 .. 36 on both axes
    // He asked for the yard in daylight, so the lamp posts stay as props but carry no light: six
    // point lights are six extra shading passes on a phone and in daylight they buy nothing.
    const bool Daylight = true;

    class MD { public List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); public List<Vector2> uv = new List<Vector2>(); public List<int> t = new List<int>(); public Material m; public int cx, cz; }
    static Dictionary<string, MD> md;
    static Transform root;
    static Dictionary<string, Material> mats;
    static Dictionary<string, float> tile;

    static void MR(float x0, float x1, float z0, float z1, int kind, string label = null)
    { Map.Add(new MapRect { x0 = x0, x1 = x1, z0 = z0, z1 = z1, kind = kind, under = false, label = label, both = false }); }

    static Material M(string key)
    {
        Material m;
        if (mats.TryGetValue(key, out m)) return m;
        int hh = key.IndexOf('#');
        if (hh > 0)
        {
            m = new Material(M(key.Substring(0, hh)));
            Color tc;
            if (ColorUtility.TryParseHtmlString(key.Substring(hh), out tc))
            {
                m.color = tc;
                if (key.StartsWith("Lamp") && m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", tc * 2.0f);
            }
            mats[key] = m; return m;
        }
        m = Resources.Load<Material>("FpsMats/" + key);
        if (m == null) m = Resources.Load<Material>("FpsMats/Grey");
        if (m == null) { var sh = Shader.Find("Standard"); if (sh == null) sh = Shader.Find("Sprites/Default"); m = new Material(sh); m.color = Color.gray; }
        mats[key] = m;
        return m;
    }

    static float Tile(string key) { int hh = key.IndexOf('#'); if (hh > 0) key = key.Substring(0, hh); float t; return tile.TryGetValue(key, out t) ? t : 3f; }

    static void Quad(MD d, Vector3 a, Vector3 b, Vector3 c, Vector3 e, Vector3 nrm, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ue)
    {
        int i = d.v.Count;
        d.v.Add(a); d.v.Add(b); d.v.Add(c); d.v.Add(e);
        d.n.Add(nrm); d.n.Add(nrm); d.n.Add(nrm); d.n.Add(nrm);
        d.uv.Add(ua); d.uv.Add(ub); d.uv.Add(uc); d.uv.Add(ue);
        d.t.Add(i); d.t.Add(i + 1); d.t.Add(i + 2); d.t.Add(i); d.t.Add(i + 2); d.t.Add(i + 3);
    }

    static void Box(Vector3 c, Vector3 s, string key, Quaternion q, bool collide = true, bool render = true)
    {
        if (s.x <= 0.001f || s.y <= 0.001f || s.z <= 0.001f) return;
        if (collide)
        {
            var g = new GameObject("c");
            g.transform.SetParent(root, false);
            g.transform.position = c; g.transform.rotation = q;
            g.AddComponent<BoxCollider>().size = s;
            g.isStatic = true;
        }
        if (!render) return;
        var mat = M(key);
        int cx = Mathf.FloorToInt(c.x / 16f), cz = Mathf.FloorToInt(c.z / 16f);
        string k = key + "|" + cx + "|" + cz;
        MD d;
        if (!md.TryGetValue(k, out d)) { d = new MD { m = mat, cx = cx, cz = cz }; md[k] = d; }
        float tl = Tile(key);
        Vector3 h = s * 0.5f;
        System.Func<float, float, float, Vector3> P = (x, y, z) => c + q * new Vector3(x * h.x, y * h.y, z * h.z);
        System.Func<float, float, Vector2> U = (a, b) => new Vector2(a / tl, b / tl);
        Vector3 cc = c;
        Quad(d, P(1, -1, -1), P(1, 1, -1), P(1, 1, 1), P(1, -1, 1), q * Vector3.right,
            U(cc.z - h.z, cc.y - h.y), U(cc.z - h.z, cc.y + h.y), U(cc.z + h.z, cc.y + h.y), U(cc.z + h.z, cc.y - h.y));
        Quad(d, P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1), P(-1, -1, -1), q * Vector3.left,
            U(cc.z + h.z, cc.y - h.y), U(cc.z + h.z, cc.y + h.y), U(cc.z - h.z, cc.y + h.y), U(cc.z - h.z, cc.y - h.y));
        Quad(d, P(-1, 1, -1), P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1), q * Vector3.up,
            U(cc.x - h.x, cc.z - h.z), U(cc.x - h.x, cc.z + h.z), U(cc.x + h.x, cc.z + h.z), U(cc.x + h.x, cc.z - h.z));
        Quad(d, P(-1, -1, 1), P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), q * Vector3.down,
            U(cc.x - h.x, cc.z + h.z), U(cc.x - h.x, cc.z - h.z), U(cc.x + h.x, cc.z - h.z), U(cc.x + h.x, cc.z + h.z));
        Quad(d, P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), P(-1, -1, 1), q * Vector3.forward,
            U(cc.x + h.x, cc.y - h.y), U(cc.x + h.x, cc.y + h.y), U(cc.x - h.x, cc.y + h.y), U(cc.x - h.x, cc.y - h.y));
        Quad(d, P(-1, -1, -1), P(-1, 1, -1), P(1, 1, -1), P(1, -1, -1), q * Vector3.back,
            U(cc.x - h.x, cc.y - h.y), U(cc.x - h.x, cc.y + h.y), U(cc.x + h.x, cc.y + h.y), U(cc.x + h.x, cc.y - h.y));
    }

    static void B(float x0, float x1, float y0, float y1, float z0, float z1, string key, bool collide = true, bool render = true)
    {
        Box(new Vector3((x0 + x1) / 2f, (y0 + y1) / 2f, (z0 + z1) / 2f), new Vector3(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0), Mathf.Abs(z1 - z0)), key, Quaternion.identity, collide, render);
    }

    static void Flush()
    {
        foreach (var kv in md)
        {
            var d = kv.Value;
            var mesh = new Mesh();
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(d.v); mesh.SetNormals(d.n); mesh.SetUVs(0, d.uv); mesh.SetTriangles(d.t, 0);
            mesh.RecalculateBounds();
            var g = new GameObject("Y_" + kv.Key);
            g.transform.SetParent(root, false);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = d.m;
            g.isStatic = true;
        }
        md.Clear();
    }

    static void PointLight(Vector3 p, float range, float inten, Color c)
    {
        if (Daylight) return;
        var g = new GameObject("L");
        g.transform.SetParent(root, false);
        g.transform.position = p;
        var l = g.AddComponent<Light>();
        l.type = LightType.Point; l.range = range; l.intensity = inten; l.color = c; l.shadows = LightShadows.None;
    }

    static void Lamp(float x, float z)
    {
        B(x - 0.15f, x + 0.15f, 0f, 0.5f, z - 0.15f, z + 0.15f, "Plaster#2D3A40");
        B(x - 0.08f, x + 0.08f, 0.5f, 6.2f, z - 0.08f, z + 0.08f, "Plaster#2D3A40");
        B(x - 0.5f, x + 0.5f, 6.1f, 6.25f, z - 0.05f, z + 0.05f, "Plaster#2D3A40", false);
        B(x - 0.45f, x + 0.45f, 5.98f, 6.1f, z - 0.22f, z + 0.22f, "Lamp#FFB45A", false);
        PointLight(new Vector3(x, 5.6f, z), 16f, 1.5f, new Color(1f, 0.72f, 0.4f));
    }

    // A shipping container: the cheapest tall cover there is, and it reads as a container yard.
    static void Container(float x, float z, float yawDeg, string key)
    {
        var q = Quaternion.Euler(0f, yawDeg, 0f);
        Box(new Vector3(x, 1.3f, z), new Vector3(6.0f, 2.6f, 2.44f), key, q);
        // the corrugation ribs, so a flat box does not read as a flat box
        for (int i = -2; i <= 2; i++)
        {
            var off = q * new Vector3(i * 1.15f, 0f, 0f);
            Box(new Vector3(x, 1.3f, z) + off + q * new Vector3(0f, 0f, 1.23f), new Vector3(0.10f, 2.5f, 0.06f), "Dark", q, false);
            Box(new Vector3(x, 1.3f, z) + off - q * new Vector3(0f, 0f, 1.23f), new Vector3(0.10f, 2.5f, 0.06f), "Dark", q, false);
        }
    }

    static void Bus(float x, float z)
    {
        B(x - 6f, x + 6f, 0.55f, 3.15f, z - 1.3f, z + 1.3f, "Plaster#1F4E8C");
        B(x - 5.6f, x + 5.6f, 1.9f, 2.6f, z + 1.28f, z + 1.34f, "Glass", false);
        B(x - 5.6f, x + 5.6f, 1.9f, 2.6f, z - 1.34f, z - 1.28f, "Glass", false);
        B(x - 6f, x + 6f, 3.15f, 3.35f, z - 1.3f, z + 1.3f, "Dark", false);
        foreach (float wx in new[] { x - 4f, x + 3.4f })
            foreach (float wz in new[] { z - 1.25f, z + 1.25f })
                B(wx - 0.55f, wx + 0.55f, 0f, 1.1f, wz - 0.18f, wz + 0.18f, "Dark", false);
        B(x - 6.05f, x - 6f, 0.9f, 1.2f, z - 1.1f, z - 0.4f, "Lamp#FFF2C0", false);
        B(x - 6.05f, x - 6f, 0.9f, 1.2f, z + 0.4f, z + 1.1f, "Lamp#FFF2C0", false);
    }

    static void Ground()
    {
        // one slab, the yard floor
        B(-Half, Half, -0.4f, 0f, -Half, Half, "Concrete2");
        // three lanes of asphalt, running the length of the yard
        B(-Half, Half, 0f, 0.02f, 16f, 24f, "Asphalt", false);
        B(-Half, Half, 0f, 0.02f, -4f, 4f, "Asphalt", false);
        B(-Half, Half, 0f, 0.02f, -24f, -16f, "Asphalt", false);
        // a cross lane, so the three are joined in the middle as well as at the ends
        B(-4f, 4f, 0f, 0.02f, -Half, Half, "Asphalt", false);
        for (float x = -34f; x < 34f; x += 6f)
        {
            B(x, x + 3f, 0.02f, 0.03f, 19.9f, 20.1f, "Lamp", false);
            B(x, x + 3f, 0.02f, 0.03f, -0.1f, 0.1f, "Lamp", false);
            B(x, x + 3f, 0.02f, 0.03f, -20.1f, -19.9f, "Lamp", false);
        }
    }

    static void Walls()
    {
        const float t = 0.8f;
        B(-Half, Half, 0f, 7f, Half, Half + t, "Brick");
        B(-Half, Half, 0f, 7f, -Half - t, -Half, "Brick");
        B(-Half - t, -Half, 0f, 7f, -Half, Half, "Brick");
        B(Half, Half + t, 0f, 7f, -Half, Half, "Brick");
        // a lit coping along the top of each wall
        B(-Half, Half, 7f, 7.12f, Half, Half + t, "Plaster#2D3A40", false);
        B(-Half, Half, 7f, 7.12f, -Half - t, -Half, "Plaster#2D3A40", false);
    }

    static void Cover()
    {
        // five hard cover blocks. Two are containers, three are cast concrete: different heights and
        // widths so no two fights read the same, and none of them can be shot through.
        Container(-16f, -10f, 90f, "Metal#2E6B3F");
        Container(16f, 14f, 0f, "Metal#8C3A2E");
        B(-3f, 3f, 0f, 3.2f, -26f, -20f, "Concrete");            // north of the centre lane
        B(-3f, 3f, 0f, 3.2f, 20f, 26f, "Concrete");
        B(11f, 17f, 0f, 2.4f, -6f, -1f, "Concrete");             // low block, chest height
        // crates and rubble: soft cover that costs nothing to draw
        foreach (float cx in new[] { -24f, -6f, 8f, 22f })
            foreach (float cz in new[] { -30f, -13f, 7f, 28f })
                if ((cx + cz) % 3f == 0f || Mathf.Abs(cx) > 20f)
                {
                    B(cx - 0.9f, cx + 0.9f, 0f, 1.1f, cz - 0.9f, cz + 0.9f, "Wood");
                    B(cx + 1.0f, cx + 2.2f, 0f, 0.9f, cz + 0.2f, cz + 1.4f, "Wood");
                }
        Bus(0f, 0f);
        // perimeter clutter, so the walls are not one long empty face
        Container(-30f, 33f, 0f, "Metal#3A4A5C");
        Container(30f, -33f, 0f, "Metal#3A4A5C");
        Container(-33f, 6f, 90f, "Metal#4A4436");
        Container(33f, -6f, 90f, "Metal#4A4436");
        foreach (float z in new[] { -33f, 33f }) { B(-20f, -14f, 0f, 2.2f, z - 1f, z + 1f, "Brick"); B(14f, 20f, 0f, 2.2f, z - 1f, z + 1f, "Brick"); }
    }

    // More of the yard, in the same layout: he said the map is nicer but needs developing. Everything
    // here is a box or a cylinder of the same batched materials, so the whole set adds a handful of
    // draw calls and no new textures.
    static void Props()
    {
        // jersey barriers: waist-high cover you can shoot over, laid along the lane edges
        foreach (float x in new[] { -26f, -20f, -8f, 2f, 14f, 24f })
        {
            B(x - 1.5f, x + 1.5f, 0f, 0.95f, 12.4f, 13.2f, "Concrete");
            B(x - 1.5f, x + 1.5f, 0f, 0.95f, -13.2f, -12.4f, "Concrete");
        }
        foreach (float z in new[] { -28f, -10f, 8f, 26f })
        {
            B(6.4f, 7.2f, 0f, 0.95f, z - 1.5f, z + 1.5f, "Concrete");
            B(-7.2f, -6.4f, 0f, 0.95f, z - 1.5f, z + 1.5f, "Concrete");
        }
        // a chain-link fence line with posts, splitting the north lane from the yard floor
        for (float x = -30f; x <= 6f; x += 6f)
        {
            B(x - 0.08f, x + 0.08f, 0f, 2.3f, 29.9f, 30.1f, "Metal");
            if (x < 6f) B(x, x + 6f, 0.35f, 2.2f, 29.95f, 30.05f, "Glass", false);
        }
        // tyre stacks and pallets: soft cover, and the kind of clutter a yard is full of
        foreach (float[] t in new[] { new[] { -13f, 5f }, new[] { -12.4f, 6.2f }, new[] { 9f, -14f }, new[] { 19f, 9f }, new[] { -21f, -18f } })
            for (int i = 0; i < 3; i++)
                B(t[0] - 0.42f, t[0] + 0.42f, i * 0.26f, (i + 1) * 0.26f, t[1] - 0.42f, t[1] + 0.42f, "Dark", i == 0);
        foreach (float[] pl in new[] { new[] { -18f, 18f }, new[] { 4f, -28f }, new[] { 22f, -20f }, new[] { -28f, -6f } })
        {
            B(pl[0] - 0.8f, pl[0] + 0.8f, 0f, 0.16f, pl[1] - 0.6f, pl[1] + 0.6f, "Wood");
            B(pl[0] - 0.8f, pl[0] + 0.8f, 0.16f, 0.32f, pl[1] - 0.6f, pl[1] + 0.6f, "Wood");
        }
        // barrels along the west wall
        for (float z = -24f; z <= -14f; z += 2.2f) B(-31.6f, -30.8f, 0f, 0.92f, z - 0.4f, z + 0.4f, "Metal#8C6A2E");
        // a flatbed truck as a piece of hard cover with a shape you can read at a glance
        {
            const float tx = 18f, tz = -30f;
            B(tx - 2.4f, tx + 2.4f, 0.6f, 1.6f, tz - 1.2f, tz + 1.2f, "Plaster#7A2E22");
            B(tx - 2.2f, tx + 0.6f, 1.6f, 2.5f, tz - 1.1f, tz + 1.1f, "Plaster#7A2E22");
            B(tx + 0.7f, tx + 2.4f, 1.6f, 1.75f, tz - 1.15f, tz + 1.15f, "Dark", false);
            foreach (float wx in new[] { tx - 1.6f, tx + 1.6f })
                foreach (float wz in new[] { tz - 1.15f, tz + 1.15f })
                    B(wx - 0.45f, wx + 0.45f, 0f, 0.9f, wz - 0.18f, wz + 0.18f, "Dark", false);
        }
        // a guard hut at the north-east corner: a room you can go into, one door, two windows
        {
            const float hx = 26f, hz = 30f;
            B(hx - 2.6f, hx + 2.6f, 0f, 2.8f, hz - 2.2f, hz - 1.9f, "Plaster#CFE0D6");
            B(hx - 2.6f, hx + 2.6f, 0f, 2.8f, hz + 1.9f, hz + 2.2f, "Plaster#CFE0D6");
            B(hx - 2.6f, hx - 2.3f, 0f, 2.8f, hz - 2.2f, hz + 2.2f, "Plaster#CFE0D6");
            B(hx + 2.3f, hx + 2.6f, 0f, 2.8f, hz - 2.2f, hz + 2.2f, "Plaster#CFE0D6");
            B(hx - 2.8f, hx + 2.8f, 2.8f, 3.1f, hz - 2.4f, hz + 2.4f, "Roof");
            B(hx - 1.4f, hx + 1.4f, 2.9f, 3.0f, hz - 1.2f, hz + 1.2f, "Lamp#FFF2C0", false);
        }
        // gantry frames over the centre lane: high steel you walk under, and a sightline break
        foreach (float gx in new[] { -12f, 12f })
        {
            foreach (float gz in new[] { -1.6f, 1.6f }) B(gx - 0.16f, gx + 0.16f, 0f, 5.2f, gz - 0.16f, gz + 0.16f, "Metal#3A4A5C");
            B(gx - 0.2f, gx + 0.2f, 5.0f, 5.4f, -1.9f, 1.9f, "Metal#3A4A5C", false);
        }
        // floodlight masts at the corners: silhouette, no light in daylight
        foreach (float[] m in new[] { new[] { -32f, -32f }, new[] { 32f, 32f }, new[] { -32f, 32f }, new[] { 32f, -32f } })
        {
            B(m[0] - 0.12f, m[0] + 0.12f, 0f, 7.5f, m[1] - 0.12f, m[1] + 0.12f, "Metal#2D3A40");
            B(m[0] - 0.7f, m[0] + 0.7f, 7.3f, 7.9f, m[1] - 0.35f, m[1] + 0.35f, "Metal#2D3A40", false);
        }
        // painted arrows and hatching on the ground: flat quads, no collision, reads as a real yard
        for (float x = -30f; x <= 30f; x += 12f)
        {
            B(x, x + 2.4f, 0.03f, 0.035f, 19.6f, 19.9f, "Lamp", false);
            B(x + 0.6f, x + 1.2f, 0.03f, 0.035f, 19.9f, 20.6f, "Lamp", false);
        }
    }

    static void Lamps()
    {
        Lamp(-30f, -30f); Lamp(30f, -30f); Lamp(-30f, 30f); Lamp(30f, 30f);
        Lamp(0f, -30f); Lamp(0f, 30f);
    }

    static void WaypointGrid()
    {
        Waypoints.Clear();
        int mask = ~((1 << 8) | (1 << 2));
        // colliders made a moment ago are not in the physics world until the transforms are synced,
        // and a grid built against an empty world would put nodes inside the containers
        Physics.SyncTransforms();
        for (float x = -30f; x <= 30.1f; x += 10f)
            for (float z = -30f; z <= 30.1f; z += 10f)
            {
                var p = new Vector3(x, 0.1f, z);
                // the probe sits above the floor slab: a sphere that reaches y=0 touches the ground
                // everywhere and would reject every node on the map
                if (Physics.CheckSphere(p + Vector3.up * 1.0f, 0.45f, mask, QueryTriggerInteraction.Ignore)) continue;
                Waypoints.Add(p);
            }
        // if the probe rejected everything, fall back to the lane centres rather than leave the
        // squad with no graph at all: a straight line down an open lane is better than no path
        if (Waypoints.Count == 0)
            foreach (float x in new[] { -28f, -14f, 0f, 14f, 28f })
                foreach (float z in new[] { -20f, -8f, 0f, 8f, 20f })
                    Waypoints.Add(new Vector3(x, 0.1f, z));
        Debug.Log("YARD: waypoints=" + Waypoints.Count);
    }

    static void MapData()
    {
        Map.Clear();
        MR(-Half, Half, 16f, 24f, 1, "NORTH LANE");
        MR(-Half, Half, -4f, 4f, 1, "CENTRE LANE");
        MR(-Half, Half, -24f, -16f, 1, "SOUTH LANE");
        MR(-4f, 4f, -Half, Half, 1, "CROSS LANE");
        MR(-Half, Half, Half, Half + 1f, 0);
        MR(-Half, Half, -Half - 1f, -Half, 0);
        MR(-Half - 1f, -Half, -Half, Half, 0);
        MR(Half, Half + 1f, -Half, Half, 0);
        MR(-19f, -13f, -11.3f, -8.7f, 0);
        MR(13f, 19f, 12.8f, 15.2f, 0);
        MR(-3f, 3f, -26f, -20f, 0);
        MR(-3f, 3f, 20f, 26f, 0);
        MR(11f, 17f, -6f, -1f, 0);
        MR(-6f, 6f, -1.4f, 1.4f, 0, "BUS");
    }

    public static GameObject Build()
    {
        md = new Dictionary<string, MD>();
        mats = new Dictionary<string, Material>();
        tile = new Dictionary<string, float> {
            {"Concrete", 4f}, {"Concrete2", 4f}, {"Asphalt", 5f}, {"Brick", 3f}, {"Metal", 2f},
            {"Wood", 2f}, {"Dark", 4f}, {"Lamp", 4f}, {"Glass", 4f}, {"Plaster", 4f}, {"Roof", 4f}
        };
        var go = new GameObject("YardLevel");
        root = go.transform;
        Spawns.Clear(); Waypoints.Clear(); Flicker.Clear();

        Ground();
        Walls();
        Cover();
        Props();
        Lamps();
        WaypointGrid();
        MapData();
        Flush();

        // where the rival squad starts: spread round the yard so a match is a fight, not a queue
        Spawns.Add(new Vector3(-10f, 0.1f, 26f));
        Spawns.Add(new Vector3(26f, 0.1f, 24f));
        Spawns.Add(new Vector3(24f, 0.1f, -24f));
        Spawns.Add(new Vector3(-24f, 0.1f, -26f));
        Spawns.Add(new Vector3(0f, 0.1f, 30f));
        Spawns.Add(new Vector3(30f, 0.1f, 2f));
        return go;
    }
}
