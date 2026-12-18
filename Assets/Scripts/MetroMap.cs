using System;
using System.Collections.Generic;
using UnityEngine;

// REFERENCE PROTOTYPE LEVEL - NOT FOR DISTRIBUTION.
// A subway-station level: street with buildings on top, escalators down, a big
// ticket concourse, a platform hall with tracks and a train, flanking passages.
// Geometry only, authored here from boxes. Materials are CC0 (ambientCG).
// This layout must be replaced with an original design before any release.
public class MapRect { public float x0, x1, z0, z1; public int kind; public bool under, both; public string label;
    // which floor of an interior this rect belongs to: 0 on every outdoor map, so nothing changes there.
    public int floor; }
public static class MetroMap
{
    public static List<MapRect> Map = new List<MapRect>();
    static void MR(float x0, float x1, float z0, float z1, int kind, bool under, string label = null, bool both = false)
    { Map.Add(new MapRect { x0 = x0, x1 = x1, z0 = z0, z1 = z1, kind = kind, under = under, label = label, both = both }); }
    static void MapData()
    {
        Map.Clear();
        MR(-72, 72, 18, 44, 1, false, "MAIN STREET"); MR(-72, 72, 58, 68, 1, false, "BACK STREET"); MR(-72, 72, -24, 6, 1, false, "SOUTH STREET");
        float[][] n1 = { new[] { -66f, -50f }, new[] { -44f, -28f }, new[] { -20f, -4f }, new[] { 4f, 20f }, new[] { 26f, 42f }, new[] { 56f, 68f } };
        float[][] n2 = { new[] { -66f, -50f }, new[] { -44f, -26f }, new[] { -20f, -2f }, new[] { 6f, 24f }, new[] { 30f, 44f }, new[] { 56f, 68f } };
        float[][] s1 = { new[] { -66f, -56f }, new[] { -44f, -22f }, new[] { -18f, -8f }, new[] { 8f, 24f }, new[] { 30f, 44f }, new[] { 56f, 68f } };
        float[][] s2 = { new[] { -66f, -50f }, new[] { -44f, -26f }, new[] { -20f, -4f }, new[] { 4f, 22f }, new[] { 28f, 44f }, new[] { 56f, 68f } };
        foreach (var h in n1) MR(h[0], h[1], 44, 58, 0, false);
        foreach (var h in n2) MR(h[0], h[1], 68, 79, 0, false);
        foreach (var h in s1) MR(h[0], h[1], 6, 18, 0, false);
        foreach (var h in s2) MR(h[0], h[1], -34, -24, 0, false);
        MR(-3, 3, 22, 28, 3, false, "ENTRANCE A", true); MR(-46, -40, -3, 3, 3, false, "ENTRANCE B", true); MR(40, 46, -3, 3, 3, false, "ENTRANCE C", true);
        MR(-2.8f, 2.8f, 12.5f, 25.5f, 3, true);
        MR(-16.3f, 16.3f, -18.5f, 12.5f, 2, true, "CONCOURSE");
        MR(-43.4f, -16.3f, -2.8f, 2.8f, 3, true); MR(16.3f, 43.4f, -2.8f, 2.8f, 3, true);
        MR(-6.5f, 6.5f, -17, -6, 3, true, "ESCALATORS");
        MR(-46.2f, 46.2f, -58, -4, 2, true, "PLATFORM HALL");
        MR(-37, 37, -42, -26, 4, true, "TRACKS");
        MR(-46.2f, -37, -58, -4, 3, true, "FLANK PASSAGE"); MR(37, 46.2f, -58, -4, 3, true, "FLANK PASSAGE");
    }

    public const string Note = "REFERENCE PROTOTYPE - NOT FOR DISTRIBUTION";

    // heights
    const float SlabT = 0.8f;
    const float CY = -8.8f;   // concourse floor top
    const float PY = -15.2f;  // platform floor top
    const float TY = -16.0f;  // track bed top
    const float CeilY = -0.8f;

    public static Vector3 PlayerStart = new Vector3(-58f, 0.1f, 32f);
    public static float PlayerYaw = 90f;
    public static List<Vector3> Spawns = new List<Vector3>();
    public static List<Vector3> Waypoints = new List<Vector3>();
    public static Bounds Walkable = new Bounds(Vector3.zero, new Vector3(150, 80, 160));

    // ------------------------------------------------------------ batching
    class MD { public List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); public List<Vector2> uv = new List<Vector2>(); public List<int> t = new List<int>(); public Material m; public int cx, cz; }
    static Dictionary<string, MD> md;
    static Transform root;
    static Dictionary<string, Material> mats;
    static Dictionary<string, float> tile;
    static Material Grey;

    static Texture2D TexFor(string key)
    {
        switch (key)
        {
            case "Plaster": return Resources.Load<Texture2D>("Tex/PaintedPlaster017.color");
            case "TileWall": return Resources.Load<Texture2D>("Tex/Tiles074.color");
            case "TileFloor": return Resources.Load<Texture2D>("Tex/Tiles138.color");
            case "Metal": return Resources.Load<Texture2D>("Tex/DiamondPlate009.color");
            case "Brick": return Resources.Load<Texture2D>("Tex/Bricks105.color");
            case "Concrete": return Resources.Load<Texture2D>("Tex/Concrete034.color");
            default: return null;
        }
    }

    static Texture2D NormalFor(string key)
    {
        switch (key)
        {
            case "Plaster": return Resources.Load<Texture2D>("Tex/PaintedPlaster017.normal");
            case "TileWall": return Resources.Load<Texture2D>("Tex/Tiles074.normal");
            case "TileFloor": return Resources.Load<Texture2D>("Tex/Tiles138.normal");
            case "Metal": return Resources.Load<Texture2D>("Tex/DiamondPlate009.normal");
            case "Brick": return Resources.Load<Texture2D>("Tex/Bricks105.normal");
            case "Concrete": return Resources.Load<Texture2D>("Tex/Concrete034.normal");
            default: return null;
        }
    }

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
        bool found = m != null;
        if (m == null) m = Resources.Load<Material>("FpsMats/Grey");
        // THE TEXTURES WERE ALWAYS IN THE PROJECT; THIS MAP NEVER ASKED FOR THEM. FpsMats has never existed
        // in this repository, so every surface fell through to a flat grey Standard material and the only
        // colour on the map was the hex tint. The ambientCG sheets have been sitting in Resources/Tex the
        // whole time, so each surface key now takes the sheet its name says it should: plaster walls get
        // painted plaster, tile walls get tiles, metal gets diamond plate, brick gets brick, concrete gets
        // concrete. A key with no honest match stays grey and says so in the log rather than being given
        // something that only looks like a texture from a distance.
        if (m == null)
        {
            var tex = TexFor(key);
            if (tex != null)
            {
                m = new Material(Shader.Find("Standard") ?? Shader.Find("Sprites/Default"));
                m.mainTexture = tex;
                float t = Tile(key);
                m.mainTextureScale = new Vector2(t, t);
                var nrm = NormalFor(key);
                if (nrm != null && m.HasProperty("_BumpMap"))
                {
                    m.SetTexture("_BumpMap", nrm);
                    m.EnableKeyword("_NORMALMAP");
                }
                if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.18f);
                if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", key.StartsWith("Metal") ? 0.65f : 0.0f);
            }
        }
        if (m == null) { m = new Material(Shader.Find("Standard") ?? Shader.Find("Sprites/Default")); m.color = Color.gray; }
        // WHAT THE MAP ACTUALLY ASKED FOR AND WHAT IT GOT. Every surface in this map comes through here, so
        // one line per key is the whole material story of the map: the name it wanted, whether that name
        // resolved to a real material, and whether the thing it fell back to has a texture on it at all.
        // A map that reads white is either a texture that did not load or a texture that was never asked for,
        // and these numbers tell the two apart without anyone looking at a picture.
        int keys = mats.Count + 1;
        int missing = 0;
        foreach (var kv in mats) if (kv.Value == null) missing++;
        Debug.Log("SHOTS: metro material " + key + " asked FpsMats/" + key + " resolved " + found
                  + " shader " + (m != null && m.shader != null ? m.shader.name : "none")
                  + " hasTexture " + (m != null && m.mainTexture != null)
                  + " colour " + (m != null ? m.color.ToString("F2") : "none")
                  + " | keys so far " + keys);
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

    // centre, size, material key, rotation. Geometry goes into a per-material chunk mesh,
    // the collider is a separate invisible BoxCollider.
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
        int lvl = c.y < -1f ? 1 : 0;
        string k = key + "|" + cx + "|" + cz + "|" + lvl;
        MD d;
        if (!md.TryGetValue(k, out d)) { d = new MD { m = mat, cx = cx, cz = cz }; md[k] = d; }
        float tl = Tile(key);
        Vector3 h = s * 0.5f;
        // local-space corners; UV from local+centre metres so textures keep a real-world scale
        Func<float, float, float, Vector3> P = (x, y, z) => c + q * new Vector3(x * h.x, y * h.y, z * h.z);
        Func<float, float, Vector2> U = (a, b) => new Vector2(a / tl, b / tl);
        Vector3 cc = c;
        // +X
        Quad(d, P(1, -1, -1), P(1, 1, -1), P(1, 1, 1), P(1, -1, 1), q * Vector3.right,
            U(cc.z - h.z, cc.y - h.y), U(cc.z - h.z, cc.y + h.y), U(cc.z + h.z, cc.y + h.y), U(cc.z + h.z, cc.y - h.y));
        // -X
        Quad(d, P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1), P(-1, -1, -1), q * Vector3.left,
            U(cc.z + h.z, cc.y - h.y), U(cc.z + h.z, cc.y + h.y), U(cc.z - h.z, cc.y + h.y), U(cc.z - h.z, cc.y - h.y));
        // +Y
        Quad(d, P(-1, 1, -1), P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1), q * Vector3.up,
            U(cc.x - h.x, cc.z - h.z), U(cc.x - h.x, cc.z + h.z), U(cc.x + h.x, cc.z + h.z), U(cc.x + h.x, cc.z - h.z));
        // -Y
        Quad(d, P(-1, -1, 1), P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), q * Vector3.down,
            U(cc.x - h.x, cc.z + h.z), U(cc.x - h.x, cc.z - h.z), U(cc.x + h.x, cc.z - h.z), U(cc.x + h.x, cc.z + h.z));
        // +Z
        Quad(d, P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), P(-1, -1, 1), q * Vector3.forward,
            U(cc.x + h.x, cc.y - h.y), U(cc.x + h.x, cc.y + h.y), U(cc.x - h.x, cc.y + h.y), U(cc.x - h.x, cc.y - h.y));
        // -Z
        Quad(d, P(-1, -1, -1), P(-1, 1, -1), P(1, 1, -1), P(1, -1, -1), q * Vector3.back,
            U(cc.x - h.x, cc.y - h.y), U(cc.x - h.x, cc.y + h.y), U(cc.x + h.x, cc.y + h.y), U(cc.x + h.x, cc.y - h.y));
    }

    static void B(float x0, float x1, float y0, float y1, float z0, float z1, string key, bool collide = true, bool render = true)
    {
        Box(new Vector3((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), new Vector3(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0), Mathf.Abs(z1 - z0)), key, Quaternion.identity, collide, render);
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
            var g = new GameObject("M_" + kv.Key);
            g.transform.SetParent(root, false);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = d.m;
            g.isStatic = true;
            // THE COLOUR EACH CHUNK IS ACTUALLY DRAWN WITH. Every surface in this map ends up as one of
            // these, so this list is the whole palette of the map: the key, the colour the material carries, and
            // whether it is wearing a texture. If the tints are arriving, the colours here will be the ones
            // the map authored. If every line is white or grey, the tint is lost before the draw.
            var mm = d.m;
            // THE TEXTURE MEAN, BECAUSE A TINT MULTIPLIES. A saturated blue multiplied into a dark concrete
            // sheet comes out near grey, and no amount of tint measurement shows that - so the sheet is
            // sampled here and printed beside the tint. Readable only on a texture the build kept readable,
            // which is why the catch is a word rather than a crash.
            string tmean = "no texture";
            if (mm != null && mm.mainTexture is Texture2D t2 && t2.isReadable)
            {
                float acc = 0f; int n2 = 0;
                for (int yy = 0; yy < t2.height; yy += Mathf.Max(1, t2.height / 16))
                    for (int xx = 0; xx < t2.width; xx += Mathf.Max(1, t2.width / 16))
                    { var cc = t2.GetPixel(xx, yy); acc += (cc.r + cc.g + cc.b) / 3f; n2++; }
                tmean = (n2 > 0 ? (acc / n2).ToString("F3") : "unreadable");
            }
            Debug.Log("SHOTS: metro chunk " + kv.Key + " verts " + d.v.Count
                      + " colour " + (mm != null ? mm.color.ToString("F3") : "no material")
                      + " texture " + (mm != null && mm.mainTexture != null ? mm.mainTexture.name : "none")
                      + " texmean " + tmean
                      + " staticBatched " + g.isStatic
                      + " shader " + (mm != null && mm.shader != null ? mm.shader.name : "none"));
        }
        md.Clear();
    }

    // ------------------------------------------------------------ helpers
    struct Op { public float c, w, sill, head; public Op(float c, float w, float sill, float head) { this.c = c; this.w = w; this.sill = sill; this.head = head; } }

    // wall running along X at z (thickness t) with openings
    static void WallX(float z, float x0, float x1, float t, float y0, float y1, string key, params Op[] ops)
    {
        Array.Sort(ops, (a, b) => a.c.CompareTo(b.c));
        float cur = x0;
        foreach (var o in ops)
        {
            float a = o.c - o.w / 2, b = o.c + o.w / 2;
            B(cur, a, y0, y1, z - t / 2, z + t / 2, key);
            if (o.sill > 0) B(a, b, y0, y0 + o.sill, z - t / 2, z + t / 2, key);
            if (o.head < y1 - y0) B(a, b, y0 + o.head, y1, z - t / 2, z + t / 2, key);
            cur = b;
        }
        B(cur, x1, y0, y1, z - t / 2, z + t / 2, key);
    }
    static void WallZ(float x, float z0, float z1, float t, float y0, float y1, string key, params Op[] ops)
    {
        Array.Sort(ops, (a, b) => a.c.CompareTo(b.c));
        float cur = z0;
        foreach (var o in ops)
        {
            float a = o.c - o.w / 2, b = o.c + o.w / 2;
            B(x - t / 2, x + t / 2, y0, y1, cur, a, key);
            if (o.sill > 0) B(x - t / 2, x + t / 2, y0, y0 + o.sill, a, b, key);
            if (o.head < y1 - y0) B(x - t / 2, x + t / 2, y0 + o.head, y1, a, b, key);
            cur = b;
        }
        B(x - t / 2, x + t / 2, y0, y1, cur, z1, key);
    }

    // flat slab with rectangular holes
    static void SlabHoles(float x0, float x1, float z0, float z1, float y0, float y1, string key, List<float[]> holes)
    {
        var xs = new SortedSet<float> { x0, x1 }; var zs = new SortedSet<float> { z0, z1 };
        foreach (var h in holes)
        {
            if (h[0] > x0 && h[0] < x1) xs.Add(h[0]); if (h[1] > x0 && h[1] < x1) xs.Add(h[1]);
            if (h[2] > z0 && h[2] < z1) zs.Add(h[2]); if (h[3] > z0 && h[3] < z1) zs.Add(h[3]);
        }
        var xl = new List<float>(xs); var zl = new List<float>(zs);
        for (int i = 0; i < xl.Count - 1; i++)
            for (int j = 0; j < zl.Count - 1; j++)
            {
                float cx = (xl[i] + xl[i + 1]) / 2, cz = (zl[j] + zl[j + 1]) / 2;
                bool inHole = false;
                foreach (var h in holes) if (cx > h[0] && cx < h[1] && cz > h[2] && cz < h[3]) { inHole = true; break; }
                if (!inHole) B(xl[i], xl[i + 1], y0, y1, zl[j], zl[j + 1], key);
            }
    }

    // real steps. top = centre of the top edge at landing height, dir = horizontal descent direction
    static void Stairs(Vector3 top, Vector3 dir, float width, float rise, float run, int n, float baseY, string key)
    {
        dir.y = 0; dir.Normalize();
        var q = Quaternion.LookRotation(dir, Vector3.up);
        for (int i = 0; i < n; i++)
        {
            float topY = top.y - (i + 1) * rise;
            float h = topY - baseY; if (h < 0.05f) h = 0.05f;
            var c = top + dir * (i * run + run / 2f); c.y = baseY + h / 2f;
            Box(c, new Vector3(width, h, run), key, q);
        }
    }

    // sloped walkable ramp (escalator body) descending along dir
    static void Ramp(Vector3 top, Vector3 dir, float width, float rise, float run, string key)
    {
        dir.y = 0; dir.Normalize();
        var fwd = (dir * run + Vector3.down * rise);
        float len = fwd.magnitude;
        var q = Quaternion.LookRotation(fwd.normalized, Vector3.up);
        float th = 0.3f;
        var c = top + dir * run / 2f + Vector3.down * rise / 2f;
        c += q * new Vector3(0, -th / 2f, 0);
        Box(c, new Vector3(width, th, len), "Metal#7B838A", q);
        // moving-stair look: dark steps strips + balustrades
        for (int i = 0; i < (int)(len / 0.45f); i++)
        {
            float f = (i + 0.5f) * 0.45f - len / 2f;
            Box(top + dir * run / 2f + Vector3.down * rise / 2f + q * new Vector3(0, 0.012f, f), new Vector3(width - 0.1f, 0.02f, 0.05f), "Dark", q, false);
        }
        foreach (float sx in new[] { -1f, 1f })
        {
            var cb = top + dir * run / 2f + Vector3.down * rise / 2f + q * new Vector3(sx * (width / 2f + 0.1f), 0.5f, 0);
            Box(cb, new Vector3(0.2f, 1.1f, len), "Metal#AEB6BD", q);
            Box(cb + q * new Vector3(0, 0.58f, 0), new Vector3(0.26f, 0.08f, len), "Dark", q, false);
        }
    }

    // ------------------------------------------------------------ palette
    static readonly string[] Facade = { "Plaster#EBD3A8", "Plaster#E8B9A0", "Plaster2#CFE0D6", "Plaster#F0E2B6", "Plaster2#B9CCE0", "Plaster#E3A98F", "Plaster2#D9C7E0", "Brick#C9876A" };
    static readonly string[] Trim = { "Plaster#1F5FA8", "Plaster#2E8B57", "Plaster#B3261E", "Plaster#E0A800", "Plaster#5B3A8C", "Plaster#1E6F8C" };
    static readonly string[] Neon = { "Lamp#FF2A6D", "Lamp#00E5FF", "Lamp#7CFF4D", "Lamp#FFB000" };
    static readonly string[] CarPaint = { "Car1#B3261E", "Car1#1F4E8C", "Car1#D8D8DC", "Car1#2B2B2E", "Car1#D9A400", "Car1#2E6B3F" };
    public static List<Light> Flicker = new List<Light>();
    static int neonLights;

    static void Bench(float cx, float y, float cz, float len, bool alongX)
    {
        float hl = len / 2f;
        if (alongX)
        {
            B(cx - hl, cx + hl, y + 0.42f, y + 0.5f, cz - 0.3f, cz + 0.3f, "Wood#8A5A2B", false);
            B(cx - hl, cx + hl, y + 0.5f, y + 0.9f, cz + 0.28f, cz + 0.34f, "Wood#8A5A2B", false);
            B(cx - hl + 0.1f, cx - hl + 0.18f, y, y + 0.42f, cz - 0.28f, cz + 0.34f, "Plaster#2A2F33", false);
            B(cx + hl - 0.18f, cx + hl - 0.1f, y, y + 0.42f, cz - 0.28f, cz + 0.34f, "Plaster#2A2F33", false);
            B(cx - hl, cx + hl, y, y + 0.9f, cz - 0.3f, cz + 0.34f, "Wood", true, false);
        }
        else
        {
            B(cx - 0.3f, cx + 0.3f, y + 0.42f, y + 0.5f, cz - hl, cz + hl, "Wood#8A5A2B", false);
            B(cx + 0.28f, cx + 0.34f, y + 0.5f, y + 0.9f, cz - hl, cz + hl, "Wood#8A5A2B", false);
            B(cx - 0.28f, cx + 0.34f, y, y + 0.42f, cz - hl + 0.1f, cz - hl + 0.18f, "Plaster#2A2F33", false);
            B(cx - 0.28f, cx + 0.34f, y, y + 0.42f, cz + hl - 0.18f, cz + hl - 0.1f, "Plaster#2A2F33", false);
            B(cx - 0.3f, cx + 0.34f, y, y + 0.9f, cz - hl, cz + hl, "Wood", true, false);
        }
    }

    // machine facing -z (face on its -z side)
    static void Machine(float cx, float y, float cz, float w, float h, string body, string screen, bool faceNeg)
    {
        float d = 0.7f, fz = faceNeg ? cz - d / 2 : cz + d / 2, dz = faceNeg ? -1f : 1f;
        B(cx - w / 2, cx + w / 2, y, y + h, cz - d / 2, cz + d / 2, body);
        B(cx - w / 2 + 0.1f, cx + w / 2 - 0.1f, y + h * 0.45f, y + h * 0.9f, fz, fz + dz * 0.04f, screen, false);
        B(cx - w / 2 + 0.1f, cx + w / 2 - 0.1f, y + h * 0.15f, y + h * 0.3f, fz, fz + dz * 0.05f, "Dark", false);
        B(cx - w / 2, cx + w / 2, y + h, y + h + 0.05f, cz - d / 2 - 0.02f, cz + d / 2 + 0.02f, "Dark", false);
    }

    static void Bin(float x, float y, float z)
    {
        B(x - 0.3f, x + 0.3f, y, y + 0.85f, z - 0.3f, z + 0.3f, "Plaster#2E6F4E");
        B(x - 0.34f, x + 0.34f, y + 0.85f, y + 0.92f, z - 0.34f, z + 0.34f, "Dark", false);
    }

    static void Turnstiles(float x0, float x1, float y, float z)
    {
        B(x0, x1, y, y + 1.1f, z - 0.2f, z + 0.2f, "Metal", true, false);  // collider only
        for (float x = x0 + 0.5f; x < x1; x += 1.1f)
        {
            B(x - 0.15f, x + 0.15f, y, y + 1.0f, z - 0.35f, z + 0.35f, "Plaster#2E8B57", false);
            B(x - 0.15f, x + 0.15f, y + 1.0f, y + 1.05f, z - 0.35f, z + 0.35f, "Metal#C0C4C8", false);
            B(x - 0.12f, x + 0.12f, y + 0.82f, y + 0.9f, z - 0.36f, z - 0.34f, "Lamp#44FF88", false);
            B(x + 0.15f, x + 0.55f, y + 0.8f, y + 0.84f, z - 0.03f, z + 0.03f, "Metal#C0C4C8", false);
        }
        B(x0 - 0.1f, x0 + 0.1f, y, y + 1.1f, z - 0.35f, z + 0.35f, "Plaster#2E8B57", false);
        B(x1 - 0.1f, x1 + 0.1f, y, y + 1.1f, z - 0.35f, z + 0.35f, "Plaster#2E8B57", false);
    }

    static void Sign(float cx, float y, float cz, float w, bool alongX, string col, string stripe)
    {
        if (alongX)
        {
            B(cx - w / 2, cx + w / 2, y, y + 0.5f, cz - 0.05f, cz + 0.05f, col, false);
            B(cx - w / 2, cx + w / 2, y + 0.5f, y + 0.58f, cz - 0.06f, cz + 0.06f, stripe, false);
            B(cx - w / 2 + 0.2f, cx - w / 2 + 0.26f, y + 0.58f, y + 1.2f, cz - 0.02f, cz + 0.02f, "Dark", false);
            B(cx + w / 2 - 0.26f, cx + w / 2 - 0.2f, y + 0.58f, y + 1.2f, cz - 0.02f, cz + 0.02f, "Dark", false);
        }
        else
        {
            B(cx - 0.05f, cx + 0.05f, y, y + 0.5f, cz - w / 2, cz + w / 2, col, false);
            B(cx - 0.06f, cx + 0.06f, y + 0.5f, y + 0.58f, cz - w / 2, cz + w / 2, stripe, false);
        }
    }

    static void Pillar(float x, float z, float y0, float y1, float w, string key)
    {
        B(x - w / 2, x + w / 2, y0 + 0.3f, y1 - 0.25f, z - w / 2, z + w / 2, "Plaster#E4DED0");
        B(x - w / 2 - 0.1f, x + w / 2 + 0.1f, y0, y0 + 0.3f, z - w / 2 - 0.1f, z + w / 2 + 0.1f, "Plaster#3A4046", false);
        B(x - w / 2 - 0.08f, x + w / 2 + 0.08f, y1 - 0.25f, y1, z - w / 2 - 0.08f, z + w / 2 + 0.08f, "Plaster#3A4046", false);
        B(x - w / 2 - 0.02f, x + w / 2 + 0.02f, y0 + 1.3f, y0 + 1.5f, z - w / 2 - 0.02f, z + w / 2 + 0.02f, "Plaster#E0A800", false);
        B(x - w / 2, x + w / 2, y0, y1, z - w / 2, z + w / 2, "Concrete", true, false);
    }

    static void LampStrip(float x, float y, float z, float lx, float lz) { B(x - lx / 2, x + lx / 2, y - 0.05f, y + 0.05f, z - lz / 2, z + lz / 2, "Lamp", false); }

    static List<GameObject> lights = new List<GameObject>();
    static void PointLight(Vector3 p, float range, float inten, Color c)
    {
        var g = new GameObject("L");
        g.transform.SetParent(root, false);
        g.transform.position = p;
        var l = g.AddComponent<Light>();
        l.type = LightType.Point; l.range = range; l.intensity = inten; l.color = c; l.shadows = LightShadows.None;
    }

    // ------------------------------------------------------------ houses
    static float W2(float a, float b) { return b - a; }
    static void House(float x0, float x1, float z0, float z1, int floors, string wall, int frontArg, int seed)
    {
        wall = Facade[(seed * 5 + 3) % Facade.Length]; string trim = Trim[seed % Trim.Length], trim2 = Trim[(seed * 3 + 1) % Trim.Length];
        // front: 0 = door on +z side (street to the south of the house is -z...) see calls: 1 = faces -z, 2 = faces +z
        var rng = new System.Random(seed);
        float fh = 3.3f, t = 0.3f;
        float W = x1 - x0, D = z1 - z0;
        float top = floors * fh;
        float cx = (x0 + x1) / 2, cz = (z0 + z1) / 2;
        try
        {
            Color ft = Color.white; int hx = wall.IndexOf('#'); if (hx >= 0 && ColorUtility.TryParseHtmlString("#" + wall.Substring(hx + 1), out ft)) ft = Color.Lerp(Color.white, ft, 0.75f);
            float fz = frontSide == 1 ? z0 : z1, bz = frontSide == 1 ? z1 : z0; float so = frontSide == 1 ? -1f : 1f;
            Bld.Facade(new Vector3(cx, 0f, fz), new Vector3(0, 0, so), W2(x0, x1), floors, fh, seed, 1.2f, ft);
            Bld.Facade(new Vector3(cx, 0f, bz), new Vector3(0, 0, -so), W2(x0, x1), floors, fh, seed + 1, -1.2f, ft);
        }
        catch (System.Exception ex) { Debug.LogWarning("Facade fallback: " + ex.Message); }
        // ground floor room, walls with door + windows
        var winsX = new List<Op>(); var winsX2 = new List<Op>();
        int nw = Mathf.Max(1, (int)(W / 4.5f));
        for (int i = 0; i < nw; i++) { float c = x0 + W * (i + 0.5f) / nw; winsX.Add(new Op(c, 1.6f, 1.0f, 2.3f)); winsX2.Add(new Op(c, 1.6f, 1.0f, 2.3f)); }
        // door on the street-facing wall (replace middle window), back door too
        float dc = cx + (rng.Next(2) == 0 ? -1.2f : 1.2f);
        var front = new List<Op>(); var back = new List<Op>();
        foreach (var o in winsX) if (Mathf.Abs(o.c - dc) > 2.0f) front.Add(o);
        front.Add(new Op(dc, 1.5f, 0f, 2.4f));
        foreach (var o in winsX2) if (Mathf.Abs(o.c - (cx - 2f)) > 2.0f) back.Add(o);
        back.Add(new Op(cx - 2f, 1.4f, 0f, 2.4f));
        bool southIsFront = (frontSide == 1);
        WallX(z0 + t / 2, x0, x1, t, 0, fh, wall, southIsFront ? front.ToArray() : back.ToArray());
        WallX(z1 - t / 2, x0, x1, t, 0, fh, wall, southIsFront ? back.ToArray() : front.ToArray());
        var sideWins = new List<Op>();
        int nd = Mathf.Max(1, (int)(D / 5f));
        for (int i = 0; i < nd; i++) sideWins.Add(new Op(z0 + D * (i + 0.5f) / nd, 1.4f, 1.1f, 2.3f));
        WallZ(x0 + t / 2, z0, z1, t, 0, fh, wall, sideWins.ToArray());
        WallZ(x1 - t / 2, z0, z1, t, 0, fh, wall, sideWins.ToArray());
        {
            float zf = southIsFront ? z0 : z1, dzf = southIsFront ? -1f : 1f;
            B(dc - 0.85f, dc - 0.7f, 0, 2.5f, zf, zf + dzf * 0.1f, trim, false); B(dc + 0.7f, dc + 0.85f, 0, 2.5f, zf, zf + dzf * 0.1f, trim, false);
            B(dc - 0.85f, dc + 0.85f, 2.4f, 2.55f, zf, zf + dzf * 0.1f, trim, false);
            B(dc - 1.2f, dc + 1.2f, 2.8f, 2.9f, zf, zf + dzf * 1.0f, trim2, false);
            B(dc - 0.35f, dc + 0.35f, 0.3f, 0.35f, zf + dzf * 0.02f, zf + dzf * 0.5f, "Concrete", false);
            if (seed % 3 == 0 && neonLights < 9)
            {
                string nc = Neon[(seed / 3) % Neon.Length];
                B(dc - 1.0f, dc + 1.0f, 3.1f, 3.6f, zf + dzf * 0.02f, zf + dzf * 0.14f, nc, false);
                PointLight(new Vector3(dc, 3.3f, zf + dzf * 1.2f), 7f, 1.0f, nc == Neon[0] ? new Color(1f, 0.2f, 0.45f) : nc == Neon[1] ? new Color(0f, 0.9f, 1f) : nc == Neon[2] ? new Color(0.5f, 1f, 0.3f) : new Color(1f, 0.7f, 0f));
                neonLights++;
            }
        }
        // interior partition with a doorway and some furniture
        float pz = cz + 0.5f;
        WallX(pz, x0 + t, x1 - t, 0.2f, 0, fh, "Plaster2", new Op(cx + 2.5f, 1.2f, 0, 2.2f));
        B(x0 + 0.8f, x0 + 2.4f, 0, 0.8f, z0 + 0.5f, z0 + 1.2f, "Wood");
        B(x1 - 2.4f, x1 - 0.8f, 0, 1.0f, z1 - 1.8f, z1 - 0.6f, "Wood");
        // ceiling slab over the room
        B(x0, x1, fh, fh + 0.3f, z0, z1, "Concrete");
        // upper floors: solid block with window recesses and balconies
        B(x0, x1, fh + 0.3f, top, z0, z1, wall);
        for (int f = 1; f < floors; f++)
        {
            float y = f * fh + 0.3f;
            for (int side = 0; side < 2; side++)
            {
                float zz = side == 0 ? z0 : z1; float dz = side == 0 ? -1f : 1f;
                for (int i = 0; i < nw; i++)
                {
                    float c = x0 + W * (i + 0.5f) / nw;
                    string gk = rng.Next(100) < 38 ? "Lamp#FFC46B" : "Glass";
                    B(c - 0.8f, c + 0.8f, y + 0.8f, y + 2.0f, zz + dz * 0.0f, zz + dz * 0.04f, gk, false);
                    B(c - 0.84f, c - 0.8f, y + 0.8f, y + 2.0f, zz, zz + dz * 0.07f, "Plaster#F4F1EA", false);
                    B(c + 0.8f, c + 0.84f, y + 0.8f, y + 2.0f, zz, zz + dz * 0.07f, "Plaster#F4F1EA", false);
                    B(c - 0.8f, c + 0.8f, y + 1.38f, y + 1.42f, zz, zz + dz * 0.07f, "Plaster#F4F1EA", false);
                    if (rng.Next(3) == 0)
                    {
                        string sc2 = Trim[(seed + i + f) % Trim.Length];
                        B(c - 1.45f, c - 0.86f, y + 0.8f, y + 2.0f, zz, zz + dz * 0.06f, sc2, false);
                        B(c + 0.86f, c + 1.45f, y + 0.8f, y + 2.0f, zz, zz + dz * 0.06f, sc2, false);
                    }
                    else if (rng.Next(4) == 0) B(c + 0.9f, c + 1.6f, y + 0.9f, y + 1.4f, zz, zz + dz * 0.5f, "Plaster#D9D9D9", false);
                    // lintel + sill ledges
                    B(c - 0.95f, c + 0.95f, y + 2.0f, y + 2.12f, zz, zz + dz * 0.12f, "Concrete", false);
                    B(c - 0.95f, c + 0.95f, y + 0.72f, y + 0.8f, zz, zz + dz * 0.2f, "Concrete", false);
                }
                if (side == 0 == (frontSide == 1) || side == 1 == (frontSide == 2))
                {
                    // balcony on the street side
                    float bc = x0 + W * 0.5f;
                    B(bc - 1.4f, bc + 1.4f, y, y + 0.15f, side == 0 ? zz - 1.2f : zz, side == 0 ? zz : zz + 1.2f, "Concrete");
                    B(bc - 1.4f, bc + 1.4f, y + 0.15f, y + 1.0f, side == 0 ? zz - 1.2f : zz + 1.15f, side == 0 ? zz - 1.15f : zz + 1.2f, "Metal");
                }
            }
        }
        // roof: parapet, water tank, stair hut
        B(x0, x1, top, top + 0.9f, z0, z0 + 0.25f, wall);
        B(x0, x1, top, top + 0.9f, z1 - 0.25f, z1, wall);
        B(x0, x0 + 0.25f, top, top + 0.9f, z0, z1, wall);
        B(x1 - 0.25f, x1, top, top + 0.9f, z0, z1, wall);
        B(cx - 1.2f, cx + 1.2f, top, top + 1.6f, cz - 1.2f, cz + 1.2f, "Concrete2");
        B(x1 - 2.2f, x1 - 0.8f, top + 0.2f, top + 1.6f, z0 + 0.8f, z0 + 2.2f, "Metal");
        // eaves slab above the ground floor door for a shaded entry
    }
    static int frontSide = 1;

    // ------------------------------------------------------------ street props
    static int carN;
    static readonly string[] CarModels = { "NormalCar1", "SportsCar", "SUV", "NormalCar2", "Taxi", "SportsCar2" };
    static void Car(float x, float z, float yawDeg, string body)
    {
        {
            Color paint = Color.white; int hx = body.IndexOf('#'); if (hx >= 0) ColorUtility.TryParseHtmlString("#" + body.Substring(hx + 1), out paint);
            GameObject cgo = null;
            try { cgo = Models.Car(CarModels[carN++ % CarModels.Length], new Vector3(x, 0f, z), yawDeg, paint, 4.3f, root); } catch (System.Exception ex) { Debug.LogWarning("Car fallback: " + ex.Message); }
            if (cgo != null) return;
        }
        var q = Quaternion.Euler(0, yawDeg, 0);
        Box(new Vector3(x, 0.55f, z), new Vector3(1.8f, 0.7f, 4.4f), body, q);
        Box(new Vector3(x, 1.2f, z) + q * new Vector3(0, 0, -0.2f), new Vector3(1.6f, 0.65f, 2.2f), "Glass", q);
        foreach (float sx in new[] { -0.6f, 0.6f })
        {
            Box(new Vector3(x, 0.62f, z) + q * new Vector3(sx, 0, 2.2f), new Vector3(0.4f, 0.16f, 0.06f), "Lamp#FFF2C0", q, false);
            Box(new Vector3(x, 0.62f, z) + q * new Vector3(sx, 0, -2.2f), new Vector3(0.4f, 0.14f, 0.06f), "Lamp#FF2020", q, false);
        }
        Box(new Vector3(x, 0.3f, z) + q * new Vector3(0, 0, 2.2f), new Vector3(1.8f, 0.2f, 0.12f), "Dark", q, false);
        Box(new Vector3(x, 0.3f, z) + q * new Vector3(0, 0, -2.2f), new Vector3(1.8f, 0.2f, 0.12f), "Dark", q, false);
        foreach (float sx in new[] { -0.85f, 0.85f }) foreach (float sz in new[] { -1.4f, 1.4f })
            Box(new Vector3(x, 0.32f, z) + q * new Vector3(sx, 0, sz), new Vector3(0.25f, 0.64f, 0.64f), "Dark", q, false);
    }

    static void Tree(float x, float z)
    {
        B(x - 0.2f, x + 0.2f, 0, 3.2f, z - 0.2f, z + 0.2f, "Wood");
        B(x - 1.4f, x + 1.4f, 3.0f, 5.4f, z - 1.4f, z + 1.4f, "Leaf", false);
        B(x - 0.9f, x + 0.9f, 5.2f, 6.6f, z - 0.9f, z + 0.9f, "Leaf", false);
    }

    static void Lamppost(float x, float z)
    {
        B(x - 0.15f, x + 0.15f, 0, 0.5f, z - 0.15f, z + 0.15f, "Plaster#2D3A40");
        B(x - 0.08f, x + 0.08f, 0.5f, 6f, z - 0.08f, z + 0.08f, "Plaster#2D3A40");
        B(x - 0.5f, x + 0.5f, 5.9f, 6.0f, z - 0.05f, z + 0.05f, "Plaster#2D3A40", false);
        B(x - 0.45f, x + 0.45f, 5.78f, 5.9f, z - 0.2f, z + 0.2f, "Lamp#FFB45A", false);
        PointLight(new Vector3(x, 5.5f, z), 13f, 1.5f, new Color(1f, 0.72f, 0.4f));
    }

    // ------------------------------------------------------------ small detail props
    // Cheap, deterministic clutter that makes the street read as a real place: bollards, manholes,
    // dumpsters, bins, benches, AC units on the facades, puddles, rubble, cables and awnings.
    static void DetailProps()
    {
        // bollards along both sidewalk edges of the avenue
        for (float x = -64f; x <= 64f; x += 6.5f)
        {
            if (Mathf.Abs(x) < 5f) continue;
            B(x - 0.11f, x + 0.11f, 0f, 0.86f, 26.3f, 26.55f, "Metal");
            B(x - 0.11f, x + 0.11f, 0f, 0.86f, 37.4f, 37.65f, "Metal");
        }
        // manhole covers and drain grates on the asphalt
        float[][] mh = { new[]{-46f,31f}, new[]{-18f,34f}, new[]{6f,30.5f}, new[]{28f,36f}, new[]{48f,31.5f}, new[]{-34f,-18f}, new[]{20f,-16f}, new[]{2f,62f} };
        foreach (var m in mh) { B(m[0] - 0.42f, m[0] + 0.42f, 0.02f, 0.05f, m[1] - 0.42f, m[1] + 0.42f, "Dark", false); }
        // puddles after rain, low and glossy
        float[][] pd = { new[]{-30f,33f,3.2f}, new[]{-6f,28f,2.4f}, new[]{22f,35.5f,3.6f}, new[]{44f,29f,2.2f}, new[]{-44f,-17f,2.8f}, new[]{12f,60f,3f} };
        foreach (var q in pd) { B(q[0] - q[2], q[0] + q[2], 0.02f, 0.035f, q[1] - q[2] * 0.45f, q[1] + q[2] * 0.45f, "Glass#1B2529", false); }
        // dumpsters and bins near the corners
        float[][] dp = { new[]{-52f,42.4f}, new[]{-14f,42.6f}, new[]{30f,42.2f}, new[]{58f,42.5f}, new[]{-40f,20f}, new[]{24f,20.4f} };
        foreach (var d in dp)
        {
            B(d[0] - 1.0f, d[0] + 1.0f, 0f, 1.05f, d[1] - 0.55f, d[1] + 0.55f, "Metal#2A3B33");
            B(d[0] - 1.02f, d[0] + 1.02f, 1.05f, 1.14f, d[1] - 0.58f, d[1] + 0.58f, "Dark");
        }
        // rubbish bags and rubble piles
        var rr = new System.Random(19);
        for (int i = 0; i < 22; i++)
        {
            float x = (float)(rr.NextDouble() * 128 - 64), z = (float)(rr.NextDouble() * 96 - 40);
            if (Mathf.Abs(x) < 8f && z > -4f && z < 28f) continue;
            float sz = 0.22f + (float)rr.NextDouble() * 0.34f;
            B(x - sz, x + sz, 0f, sz * 1.5f, z - sz, z + sz, i % 3 == 0 ? "Concrete#6B6A63" : "Dark#1E2224", false);
        }
        // benches along the plaza edge
        foreach (float bx in new[] { -16f, -7f, 7f, 16f })
        {
            B(bx - 1.1f, bx + 1.1f, 0.42f, 0.52f, 9.4f, 10.0f, "Wood");
            B(bx - 1.1f, bx + 1.1f, 0.0f, 0.42f, 9.55f, 9.85f, "Metal");
        }
        // overhead cables across the avenue
        for (float z = 30f; z <= 66f; z += 18f) B(-70f, 70f, 6.4f, 6.46f, z, z + 0.06f, "Dark", false);
        // awnings over two shopfronts on the north side
        foreach (float ax in new[] { -38f, 12f })
            B(ax - 3.4f, ax + 3.4f, 3.0f, 3.14f, 40.4f, 43.4f, "Brick#7A3B2E");
        // AC units and satellite dishes bolted to the facades
        float[][] ac = { new[]{-45f,4.6f,43.7f}, new[]{-16f,3.8f,43.7f}, new[]{18f,5.2f,43.7f}, new[]{34f,4.2f,43.7f}, new[]{-40f,4.4f,68.3f}, new[]{26f,3.9f,68.3f} };
        int k = 0;
        foreach (var a in ac)
        {
            var g = Bld.Place("Prop_ACUnit", new Vector3(a[0], a[1], a[2]), Quaternion.Euler(0f, a[2] > 50f ? 180f : 0f, 0f), 1f, 1f, 1f, Color.white, 900 + k, true);
            k++;
        }
        // graffiti and posters on the street-facing walls
        var gr = new System.Random(23);
        for (int i = 0; i < 26; i++)
        {
            float x = (float)(gr.NextDouble() * 130 - 65);
            float z = gr.Next(2) == 0 ? 43.85f : 6.15f;
            float w = 0.8f + (float)gr.NextDouble() * 1.8f, h = 0.7f + (float)gr.NextDouble() * 1.4f, y0 = 0.9f + (float)gr.NextDouble() * 2.4f;
            string col = gr.Next(3) == 0 ? "Brick#8E3A2A" : gr.Next(2) == 0 ? "Plaster#3C4A52" : "Lamp#C8B58A";
            B(x - w / 2, x + w / 2, y0, y0 + h, z, z + 0.03f, col, false);
        }
    }

    // ------------------------------------------------------------ build
    public static GameObject Build()
    {
        md = new Dictionary<string, MD>();
        mats = new Dictionary<string, Material>();
        tile = new Dictionary<string, float> {
            {"TileWall", 2.0f}, {"TileFloor", 2.5f}, {"Concrete", 4f}, {"Concrete2", 4f}, {"Plaster", 4f}, {"Plaster2", 4f},
            {"Brick", 3f}, {"Asphalt", 5f}, {"Metal", 2f}, {"Roof", 4f}, {"Wood", 2f}, {"Dark", 4f}, {"Lamp", 4f}, {"Leaf", 3f}, {"Glass", 4f}
        };
        var go = new GameObject("MetroLevel");
        root = go.transform;
        Bld.Root = new GameObject("Facades").transform; Bld.Root.SetParent(root, false); Bld.count = 0;
        Spawns.Clear(); Waypoints.Clear(); carN = 0;

        BuildUnderground();
        BuildSurface();
        DetailProps();
        BuildWaypoints();
        MapData();
        Flicker.Clear(); int fk = 0;
        for (int ci = 0; ci < root.childCount; ci++)
        {
            var ch = root.GetChild(ci);
            if (ch.name == "L" && ch.position.y < -1f && (fk++ % 6) == 3) { var lg = ch.GetComponent<Light>(); if (lg != null) Flicker.Add(lg); }
        }
        Flush();
        return go;
    }

    static void BuildUnderground()
    {
        // ---------------- concourse (ticket hall)
        // shell: floor/ceiling slab is shared with the platform hall roof
        var holes = new List<float[]>();
        holes.Add(new float[] { -6.5f, 6.5f, -18f, -6f });   // escalator + stair void
        SlabHoles(-46f, 46f, -58f, -4f, CY - SlabT, CY, "Concrete2", holes);
        SlabHoles(-16f, 16f, -4f, 12f, CY - SlabT, CY, "TileFloor#D9D3C3", new List<float[]>());
        // tile floor skin over concourse floor (visual only)
        B(-16f, 16f, CY, CY + 0.01f, -4f, 12f, "TileFloor#D9D3C3", false);
        // concourse walls (tile), openings: stairs A north (x +-2.5), west + east corridors (z +-2.5)
        WallX(12.25f, -16.5f, 16.5f, 0.5f, CY, CeilY, "TileWall#E9E0C6", new Op(0f, 5f, 0f, 20f));
        WallX(-18.25f, -16.5f, 16.5f, 0.5f, CY, CeilY, "TileWall#E9E0C6");
        WallZ(-16.25f, -18.5f, 12.5f, 0.5f, CY, CeilY, "TileWall#E9E0C6", new Op(0f, 5f, 0f, 4.6f));
        WallZ(16.25f, -18.5f, 12.5f, 0.5f, CY, CeilY, "TileWall#E9E0C6", new Op(0f, 5f, 0f, 4.6f));
        // darker band at the base and a lamp ceiling
        for (int i = -3; i <= 3; i++) LampStrip(i * 4.5f, CeilY - 0.06f, -3f, 0.5f, 26f);
        // pillars
        foreach (float px in new[] { -10f, 10f }) foreach (float pz in new[] { -13f, -2f, 8f }) Pillar(px, pz, CY, CeilY, 1.2f, "Concrete");
        // ticket gate line (low cover) with gaps near the escalators
        for (int i = 0; i < 2; i++)
        {
            float s = i == 0 ? -1 : 1;
            B(s * 7.2f - 0.1f + (s > 0 ? 0 : 0), s * 7.2f + 0.1f, CY, CY + 1.1f, -9f, -7.8f, "Metal");
        }
        Turnstiles(-16f, -8f, CY, -8f); Turnstiles(8f, 16f, CY, -8f);
        B(-12.4f, -11.6f, CY, CY + 1.1f, -8.2f, -7.8f, "Metal", true); // post
        // info kiosk and ticket machines
        B(-2.2f, 2.2f, CY, CY + 1.1f, 2f, 4.4f, "Plaster#1E6F8C");
        B(-2.3f, 2.3f, CY + 1.1f, CY + 1.2f, 1.9f, 4.5f, "Plaster#E9E0C6", false);
        B(-2.0f, 2.0f, CY + 1.2f, CY + 2.4f, 2.1f, 2.15f, "Glass", false);
        B(-2.2f, 2.2f, CY + 2.4f, CY + 2.6f, 2f, 4.4f, "Plaster#1E6F8C", false);
        B(-1.8f, 1.8f, CY + 2.65f, CY + 3.0f, 2.9f, 3.0f, "Lamp#FFF2C0", false);
        B(-2.0f, 2.0f, CY + 1.0f, CY + 1.1f, 1.95f, 2.0f, "Lamp#FFF2C0", false);
        for (int i = 0; i < 4; i++) { Machine(-14.3f + i * 1.4f, CY, 9.55f, 1.0f, 1.9f, "Plaster#0F5E8C", "Lamp#7FD6FF", true); Machine(11.1f + i * 1.4f, CY, 9.55f, 1.0f, 1.9f, "Plaster#0F5E8C", "Lamp#7FD6FF", true); }
        Machine(-15.4f, CY, -13f, 1.1f, 1.9f, "Plaster#C8102E", "Lamp#FFD27F", false); Machine(-15.4f, CY, -11.6f, 1.1f, 1.9f, "Plaster#1F5FA8", "Lamp#BFEFFF", false);
        Machine(15.4f, CY, -13f, 1.1f, 1.9f, "Plaster#C8102E", "Lamp#FFD27F", false);
        Bin(-15.5f, CY, 6f); Bin(15.5f, CY, 6f); Bin(-9f, CY, -15f); Bin(9f, CY, -15f);
        Sign(-4.5f, CY + 3.3f, -5.5f, 3.2f, true, "Plaster#1F5FA8", "Lamp#FFFFFF"); Sign(4.5f, CY + 3.3f, -5.5f, 3.2f, true, "Plaster#1F5FA8", "Lamp#FFFFFF"); Sign(0f, CY + 3.6f, -5.5f, 2.6f, true, "Plaster#2E8B57", "Lamp#FFFFFF");
        Sign(-10f, CY + 3.4f, 11.9f, 4f, true, "Plaster#E0A800", "Lamp#FFF2C0"); Sign(10f, CY + 3.4f, 11.9f, 4f, true, "Plaster#E0A800", "Lamp#FFF2C0");
        // benches
        Bench(-10.5f, CY, 5.15f, 5f, true); Bench(10.5f, CY, 5.15f, 5f, true);
        // shop booths on the sides = cover
        B(-14.8f, -12.2f, CY, CY + 2.4f, -1.2f, 1.2f, "Brick#B5603F"); B(-14.9f, -12.1f, CY + 2.4f, CY + 2.6f, -1.3f, 1.3f, "Plaster#C8102E", false); B(-12.2f, -12.15f, CY + 1.0f, CY + 2.0f, -0.9f, 0.9f, "Lamp#FFD070", false);  // note: leaves the west corridor mouth free (z +-2.5 is clear at x < -16)
        B(12.2f, 14.8f, CY, CY + 2.4f, -1.2f, 1.2f, "Brick#B5603F"); B(12.1f, 14.9f, CY + 2.4f, CY + 2.6f, -1.3f, 1.3f, "Plaster#C8102E", false); B(12.15f, 12.2f, CY + 1.0f, CY + 2.0f, -0.9f, 0.9f, "Lamp#FFD070", false);

        B(-16.0f, -15.96f, CY, CY + 1.2f, -18f, 12f, "Plaster#1E6F8C", false); B(15.96f, 16.0f, CY, CY + 1.2f, -18f, 12f, "Plaster#1E6F8C", false);
        B(-16f, 16f, CY, CY + 1.2f, -17.98f, -17.94f, "Plaster#1E6F8C", false);
        // stairs A (north) from street down into the concourse
        float sa = 25.2f;
        Stairs(new Vector3(0, 0, sa), Vector3.back, 5f, 0.4f, 0.6f, 22, CY - SlabT, "Concrete2");
        B(-2.8f, -2.5f, CY - SlabT, 0f, 12f, 25.6f, "Concrete2");
        B(2.5f, 2.8f, CY - SlabT, 0f, 12f, 25.6f, "Concrete2");
        // stairs B west, C east (descend toward the concourse)
        Stairs(new Vector3(-43f, 0, 0), Vector3.right, 5f, 0.4f, 0.6f, 22, CY - SlabT, "Concrete2");
        Stairs(new Vector3(43f, 0, 0), Vector3.left, 5f, 0.4f, 0.6f, 22, CY - SlabT, "Concrete2");
        foreach (float sg in new[] { -1f, 1f })
        {
            float xa = sg * 29.8f, xb = sg * 43.4f;
            B(Mathf.Min(xa, xb), Mathf.Max(xa, xb), CY - SlabT, 0f, -2.8f, -2.5f, "Concrete2");
            B(Mathf.Min(xa, xb), Mathf.Max(xa, xb), CY - SlabT, 0f, 2.5f, 2.8f, "Concrete2");
            // corridor from stair foot to concourse: walls + low ceiling
            float c0 = Mathf.Min(sg * 16.5f, sg * 29.8f), c1 = Mathf.Max(sg * 16.5f, sg * 29.8f);
            B(c0, c1, CY, -4.2f - 0.4f, -2.8f, -2.5f, "TileWall#E9E0C6");
            B(c0, c1, CY, -4.6f, 2.5f, 2.8f, "TileWall#E9E0C6");
            B(c0, c1, -4.6f, -4.2f, -2.8f, 2.8f, "Concrete");
            for (float lx = c0 + 2; lx < c1; lx += 4) LampStrip(lx, -4.65f, 0, 0.5f, 3f);
            B(Mathf.Min(sg * 16f, sg * 30f), Mathf.Max(sg * 16f, sg * 30f), CY - SlabT, CY, -2.8f, 2.8f, "TileFloor#D9D3C3");
        }
        // fix: wall rectangle above for the west/east corridor (already above)

        // ---------------- escalators and stair down to the platform hall
        float rise = CY - PY, run = 11.1f;
        Ramp(new Vector3(-4.5f, CY, -6f), Vector3.back, 2.6f, rise, run, "Metal");
        Ramp(new Vector3(4.5f, CY, -6f), Vector3.back, 2.6f, rise, run, "Metal");
        Stairs(new Vector3(0, CY, -6f), Vector3.back, 2.4f, 0.4f, 0.6f, 16, PY - 0.8f, "Concrete");
        // hole edges: low rails around the void on the concourse side
        B(-6.5f, -5.9f, CY, CY + 1.0f, -6f, -0.0f + 0.0f, "Metal", false);
        // ---------------- platform hall
        B(-45.96f, -45.92f, PY, PY + 1.3f, -58f, -4.5f, "Plaster#1F4E79", false); B(45.92f, 45.96f, PY, PY + 1.3f, -58f, -4.5f, "Plaster#1F4E79", false);
        B(-46f, 46f, PY, PY + 1.3f, -57.98f, -57.94f, "Plaster#1F4E79", false); B(-46f, 46f, PY, PY + 1.3f, -4.54f, -4.5f, "Plaster#1F4E79", false);
        for (float bx = -30f; bx <= 30f; bx += 20f) { Sign(bx, PY + 2.7f, -57.9f, 3.4f, true, "Plaster#1F5FA8", "Lamp#FFFFFF"); Sign(bx, PY + 2.7f, -4.6f, 3.4f, true, "Plaster#2E8B57", "Lamp#FFFFFF"); }
        Machine(-44f, PY, -8f, 1.1f, 1.9f, "Plaster#C8102E", "Lamp#FFD27F", false); Machine(44f, PY, -52f, 1.1f, 1.9f, "Plaster#1F5FA8", "Lamp#BFEFFF", true);
        Bin(-42f, PY, -20f); Bin(42f, PY, -20f); Bin(-20f, PY, -56f); Bin(20f, PY, -5.5f);
        // floor slabs (platform A, trench bed, platform B) spanning hall + passages
        B(-46f, 46f, PY - 1.8f, PY, -26f, -4f, "TileFloor#BCC3CA");
        B(-46f, 46f, PY - 1.8f, PY, -58f, -42f, "TileFloor#BCC3CA");
        B(-37f, 37f, TY - 1.0f, TY, -42f, -26f, "Concrete2");
        B(-46f, -37f, PY - 1.8f, PY, -42f, -26f, "TileFloor#BCC3CA"); B(37f, 46f, PY - 1.8f, PY, -42f, -26f, "TileFloor#BCC3CA");
        // hall walls (north z=-6 closes platform A; south z=-58; x=+-36 walls with doors; passages beyond to +-46)
        WallX(-4.25f, -46.5f, 46.5f, 0.5f, PY - 0.6f, CY - SlabT, "TileWall#CDE2EA");
        WallX(-58.25f, -46.5f, 46.5f, 0.5f, PY - 0.6f, CY - SlabT, "TileWall#CDE2EA");
        WallZ(-46.25f, -58.5f, -3.9f, 0.5f, PY - 0.6f, CY - SlabT, "TileWall#CDE2EA");
        WallZ(46.25f, -58.5f, -3.9f, 0.5f, PY - 0.6f, CY - SlabT, "TileWall#CDE2EA");
        // inner walls between hall and flank passages (x = +-37) with doors at both platform ends
        foreach (float sg in new[] { -1f, 1f })
        {
            float xw = sg * 37f;
            // door openings on platform A (z -20..-12) and platform B (z -52..-46); tunnel mouth in the middle at track level
            WallZ(xw, -58f, -4f, 0.5f, PY, CY - SlabT, "TileWall#CDE2EA", new Op(-16f, 5f, 0, 3.4f), new Op(-49f, 5f, 0, 3.4f), new Op(-34f, 11f, TY - PY, 4.6f));
            B(sg * 37f - 0.2f, sg * 37f + 0.2f, TY - 0.5f, PY + 4.6f, -39.5f, -28.5f, "Dark");
            // passage cross-walls: two rooms along it
            WallZ(sg * 41.5f, -58f, -4f, 0.3f, PY, CY - SlabT, "Plaster", new Op(-30f, 3f, 0, 2.6f), new Op(-9f, 3f, 0, 2.6f), new Op(-50f, 3f, 0, 2.6f));
        }
        // platform edge strips (yellow safety line) and trench walls
        B(-37f, 37f, PY, PY + 0.02f, -26.6f, -26f, "Lamp#F2C400", false);
        B(-37f, 37f, PY, PY + 0.02f, -42f, -41.4f, "Lamp#F2C400", false);
        B(-37f, 37f, TY - 1.0f, PY, -26.2f, -26f, "Concrete");
        B(-37f, 37f, TY - 1.0f, PY, -42f, -41.8f, "Concrete");
        // small step-downs so players can climb in and out of the trench
        foreach (float sx in new[] { -33f, 33f })
        {
            Stairs(new Vector3(sx, PY, -26f), Vector3.back, 3f, 0.4f, 0.6f, 2, TY - 1f, "Concrete");
            Stairs(new Vector3(sx, PY, -42f), Vector3.forward, 3f, 0.4f, 0.6f, 2, TY - 1f, "Concrete");
        }
        // clear the trench-wall strips where the stairs are: they are only visual-collider-free gaps, handled by removing collision on the wall segments
        // rails and sleepers
        foreach (float tz in new[] { -30f, -38f })
        {
            B(-37f, 37f, TY, TY + 0.15f, tz - 0.78f, tz - 0.68f, "Metal", false);
            B(-37f, 37f, TY, TY + 0.15f, tz + 0.68f, tz + 0.78f, "Metal", false);
            for (float sx = -36f; sx < 36f; sx += 1.4f) B(sx, sx + 0.3f, TY, TY + 0.08f, tz - 1.2f, tz + 1.2f, "Wood", false);
        }
        // the train on the far track: three cars with livery, windows, doors, bogies
        float tzc = -38f;
        B(-20f, 14f, TY + 0.5f, TY + 4.0f, tzc - 1.7f, tzc + 1.7f, "Metal", true, false);   // collider
        for (int car = 0; car < 3; car++)
        {
            float cx0 = -20f + car * 11.6f, cx1 = cx0 + 10.8f;
            B(cx0, cx1, TY + 0.9f, TY + 3.8f, tzc - 1.65f, tzc + 1.65f, "Plaster2#D5D8DC", false);
            B(cx0 + 0.3f, cx1 - 0.3f, TY + 3.8f, TY + 4.1f, tzc - 1.3f, tzc + 1.3f, "Plaster2#9AA0A6", false);
            B(cx0, cx1, TY + 0.45f, TY + 0.9f, tzc - 1.55f, tzc + 1.55f, "Dark", false);
            foreach (float zs in new[] { -1f, 1f })
            {
                float zf = tzc + zs * 1.65f, zo = zs * 0.03f;
                B(cx0, cx1, TY + 1.15f, TY + 1.45f, Mathf.Min(zf, zf + zo), Mathf.Max(zf, zf + zo), "Plaster#C8102E", false);
                B(cx0, cx1, TY + 1.45f, TY + 1.52f, Mathf.Min(zf, zf + zo), Mathf.Max(zf, zf + zo), "Plaster#F2C400", false);
                for (int w = 0; w < 6; w++)
                {
                    float wx = cx0 + 0.6f + w * 1.7f;
                    if (w == 1 || w == 4) { B(wx - 0.05f, wx + 1.15f, TY + 1.0f, TY + 3.4f, Mathf.Min(zf, zf + zo * 2), Mathf.Max(zf, zf + zo * 2), "Plaster#1F5FA8", false); continue; }
                    B(wx, wx + 1.3f, TY + 2.0f, TY + 3.2f, Mathf.Min(zf, zf + zo * 2), Mathf.Max(zf, zf + zo * 2), "Lamp#FFE2A0", false);
                }
            }
            foreach (float bx in new[] { cx0 + 1.8f, cx1 - 1.8f })
            {
                B(bx - 1.2f, bx + 1.2f, TY + 0.15f, TY + 0.55f, tzc - 1.3f, tzc + 1.3f, "Dark", false);
                foreach (float wx in new[] { -0.8f, 0.8f }) foreach (float wz in new[] { -1.45f, 1.45f }) B(bx + wx - 0.4f, bx + wx + 0.4f, TY + 0.0f, TY + 0.8f, tzc + wz - 0.08f, tzc + wz + 0.08f, "Metal#5A6168", false);
            }
        }
        B(14f, 14.1f, TY + 1.2f, TY + 3.6f, tzc - 1.5f, tzc + 1.5f, "Plaster#1F5FA8", false);
        B(14f, 14.15f, TY + 1.0f, TY + 1.3f, tzc - 1.2f, tzc - 0.6f, "Lamp#FFFFFF", false); B(14f, 14.15f, TY + 1.0f, TY + 1.3f, tzc + 0.6f, tzc + 1.2f, "Lamp#FFFFFF", false);
        PointLight(new Vector3(15f, TY + 1.2f, tzc), 12f, 1.2f, new Color(1f, 0.98f, 0.9f));
        // platform pillars, benches, kiosks, stair rails
        for (float px = -32f; px <= 32f; px += 8f) { Pillar(px, -23f, PY, CY - SlabT, 1.0f, "Concrete"); Pillar(px, -45f, PY, CY - SlabT, 1.0f, "Concrete"); }
        for (float px = -28f; px <= 28f; px += 14f) { Bench(px, PY, -14f, 3f, true); Bench(px, PY, -52.6f, 3f, true); }
        B(18f, 22f, PY, PY + 2.2f, -15f, -12f, "Brick");   // kiosk on platform A
        B(-26f, -22f, PY, PY + 2.2f, -54f, -51f, "Brick"); // kiosk on platform B
        B(20f, 23f, PY, PY + 1.2f, -36f, -34f, "Concrete", false);
        // crates/cover on the platforms
        B(26f, 27.4f, PY, PY + 1.4f, -20f, -18.6f, "Wood"); B(-27f, -25.6f, PY, PY + 1.4f, -49f, -47.6f, "Wood");
        B(-20f, -18.6f, PY, PY + 1.2f, -10f, -8.6f, "Wood"); B(5f, 6.4f, PY, PY + 1.2f, -52f, -50.6f, "Wood");
        // ceiling lamp strips
        for (float lx = -40f; lx <= 40f; lx += 8f) { LampStrip(lx, CY - SlabT - 0.06f, -15f, 0.5f, 18f); LampStrip(lx, CY - SlabT - 0.06f, -34f, 0.5f, 12f); LampStrip(lx, CY - SlabT - 0.06f, -50f, 0.5f, 10f); }
        // exit signs
        B(-6f, -3f, CY - 0.8f, CY - 0.4f, -6.1f, -6.0f, "Lamp", false);

        // lights (no shadows): a handful of point lights, Unity picks the nearest per pixel
        for (float lx = -24f; lx <= 24f; lx += 12f) { PointLight(new Vector3(lx, CeilY - 1.6f, 4f), 16f, 1.1f, new Color(1f, 0.93f, 0.8f)); PointLight(new Vector3(lx, CeilY - 1.6f, -10f), 14f, 1.0f, new Color(1f, 0.93f, 0.8f)); }
        for (float lx = -32f; lx <= 32f; lx += 16f) { PointLight(new Vector3(lx, CY - 2f, -15f), 15f, 1.1f, new Color(0.9f, 0.95f, 1f)); PointLight(new Vector3(lx, CY - 2f, -33f), 15f, 0.9f, new Color(0.9f, 0.95f, 1f)); PointLight(new Vector3(lx, CY - 2f, -50f), 14f, 1.0f, new Color(0.9f, 0.95f, 1f)); }
        PointLight(new Vector3(-23f, -4.5f, 0f), 9f, 1.0f, new Color(1f, 0.9f, 0.75f));
        PointLight(new Vector3(23f, -4.5f, 0f), 9f, 1.0f, new Color(1f, 0.9f, 0.75f));
        PointLight(new Vector3(0f, -5f, 20f), 9f, 1.0f, new Color(1f, 0.9f, 0.75f));

        // spawns for enemies underground
        Spawns.Add(new Vector3(-22f, CY, 4f));
        Spawns.Add(new Vector3(24f, PY, -16f));
        Spawns.Add(new Vector3(-20f, PY, -50f));
    }

    static void BuildSurface()
    {
        var holes = new List<float[]>();
        holes.Add(new float[] { -2.5f, 2.5f, 12f, 25.2f });
        holes.Add(new float[] { -43f, -29.8f, -2.5f, 2.5f });
        holes.Add(new float[] { 29.8f, 43f, -2.5f, 2.5f });
        // ground slab (sidewalk concrete), then street skins
        SlabHoles(-70f, 70f, -70f, 80f, -SlabT, 0f, "Concrete2", holes);
        B(-70f, 70f, 0f, 0.02f, 26f, 38f, "Asphalt", false);      // avenue
        B(-6f, 6f, 0f, 0.02f, 58f, 66f, "Asphalt", false);
        B(-70f, 70f, 0f, 0.02f, 58f, 66f, "Asphalt", false);      // rear lane
        B(-70f, 70f, 0f, 0.02f, -22f, -14f, "Asphalt", false);    // south street
        B(46f, 54f, 0f, 0.02f, -70f, 80f, "Asphalt", false);      // cross street east
        B(-54f, -46f, 0f, 0.02f, -70f, 80f, "Asphalt", false);    // cross street west
        // lane markings
        for (float x = -68f; x < 68f; x += 6f) B(x, x + 3f, 0.02f, 0.03f, 31.9f, 32.1f, "Lamp", false);
        // perimeter walls
        B(-70f, 70f, 0, 7f, 80f, 80.8f, "Brick"); B(-70f, 70f, 0, 7f, -70.8f, -70f, "Brick");
        B(-70.8f, -70f, 0, 7f, -70f, 80f, "Brick"); B(70f, 70.8f, 0, 7f, -70f, 80f, "Brick");

        // station entrance canopy over stairs A: pillars + roof, rails
        foreach (float px in new[] { -3f, 3f }) foreach (float pz in new[] { 14f, 24f }) B(px - 0.2f, px + 0.2f, 0, 3.6f, pz - 0.2f, pz + 0.2f, "Metal");
        B(-3.6f, 3.6f, 3.6f, 3.9f, 13.4f, 24.8f, "Roof");
        B(-3.6f, 3.6f, 3.9f, 4.4f, 24.4f, 24.8f, "Lamp", false);
        B(-2.9f, -2.7f, 0, 1.1f, 12.2f, 25.2f, "Metal"); B(2.7f, 2.9f, 0, 1.1f, 12.2f, 25.2f, "Metal");
        // entrance rails at stairs B and C
        foreach (float sg in new[] { -1f, 1f })
        {
            float xa = Mathf.Min(sg * 29.8f, sg * 43f), xb = Mathf.Max(sg * 29.8f, sg * 43f);
            B(xa, xb, 0, 1.1f, -2.9f, -2.7f, "Metal"); B(xa, xb, 0, 1.1f, 2.7f, 2.9f, "Metal");
            B(sg * 43f - 0.1f, sg * 43f + 0.1f, 0, 1.1f, -2.9f, 2.9f, "Metal", false);
            B(sg * 36f - 3f, sg * 36f + 3f, 3.6f, 3.9f, -3.4f, 3.4f, "Roof");
        }

        // houses. facing: 1 = street on -z side (south), 2 = street on +z side (north)
        frontSide = 1;
        float[][] north1 = { new[] { -66f, -50f }, new[] { -44f, -28f }, new[] { -20f, -4f }, new[] { 4f, 20f }, new[] { 26f, 42f }, new[] { 56f, 68f } };
        int[] fl1 = { 3, 4, 5, 3, 4, 3 };
        for (int i = 0; i < north1.Length; i++) { frontSide = 1; House(north1[i][0], north1[i][1], 44f, 58f, fl1[i], i % 2 == 0 ? "Plaster" : "Brick", 1, 11 + i); }
        float[][] north2 = { new[] { -66f, -50f }, new[] { -44f, -26f }, new[] { -20f, -2f }, new[] { 6f, 24f }, new[] { 30f, 44f }, new[] { 56f, 68f } };
        int[] fl2 = { 4, 3, 4, 5, 3, 4 };
        for (int i = 0; i < north2.Length; i++) { frontSide = 2; House(north2[i][0], north2[i][1], 68f, 79f, fl2[i], i % 2 == 0 ? "Brick" : "Plaster2", 2, 31 + i); }
        float[][] south1 = { new[] { -66f, -56f }, new[] { -44f, -22f }, new[] { -18f, -8f }, new[] { 8f, 24f }, new[] { 30f, 44f }, new[] { 56f, 68f } };
        int[] fl3 = { 3, 4, 3, 4, 3, 5 };
        for (int i = 0; i < south1.Length; i++) { frontSide = 2; House(south1[i][0], south1[i][1], 6f, 18f, fl3[i], i % 2 == 0 ? "Plaster2" : "Brick", 2, 51 + i); }
        // block south of the south street
        float[][] south2 = { new[] { -66f, -50f }, new[] { -44f, -26f }, new[] { -20f, -4f }, new[] { 4f, 22f }, new[] { 28f, 44f }, new[] { 56f, 68f } };
        int[] fl4 = { 3, 4, 3, 5, 3, 4 };
        for (int i = 0; i < south2.Length; i++) { frontSide = 2; House(south2[i][0], south2[i][1], -34f, -24f, fl4[i], i % 2 == 0 ? "Plaster" : "Brick", 2, 71 + i); }

        // street furniture: cars as cover, trees, lamps, shelters, low walls
        string[] cc = CarPaint;
        float[][] cars = { new[] { -40f, 29f, 0f }, new[] { -22f, 35f, 180f }, new[] { -8f, 29.5f, 0f }, new[] { 14f, 34f, 180f }, new[] { 30f, 29f, 4f }, new[] { 40f, 35f, 176f },
            new[] { -50f, 10f, 90f }, new[] { 50f, 5f, 90f }, new[] { -12f, -18f, 0f }, new[] { 22f, -18f, 180f }, new[] { 2f, 62f, 90f }, new[] { -30f, 62f, 90f }, new[] { 38f, 62f, 90f } };
        for (int i = 0; i < cars.Length; i++) Car(cars[i][0], cars[i][1], cars[i][2], cc[i % cc.Length]);
        for (float x = -62f; x <= 62f; x += 14f) { Lamppost(x, 39f); Lamppost(x + 7f, 25.5f); }
        float[][] trees = { new[] { -10f, 22f }, new[] { 10f, 22f }, new[] { -20f, 0f }, new[] { 20f, 0f }, new[] { -8f, -8f }, new[] { 8f, -8f }, new[] { -60f, 40f }, new[] { 60f, 40f }, new[] { -30f, -14f }, new[] { 34f, -12f } };
        foreach (var t in trees) Tree(t[0], t[1]);
        // plaza cover south of the entrance
        B(-10f, -4f, 0, 1.0f, 6f, 6.8f, "Concrete"); B(4f, 10f, 0, 1.0f, 6f, 6.8f, "Concrete");
        B(-14f, -13f, 0, 1.2f, -12f, -4f, "Concrete"); B(13f, 14f, 0, 1.2f, -12f, -4f, "Concrete");
        B(-26f, -22f, 0, 2.6f, -12f, -8f, "Brick");           // kiosk
        B(22f, 26f, 0, 2.6f, -12f, -8f, "Brick");
        B(-8f, 8f, 0, 1.0f, -30f, -29f, "Concrete");
        B(-40f, -34f, 0, 1.2f, -10f, -9f, "Concrete"); B(34f, 40f, 0, 1.2f, -10f, -9f, "Concrete");
        // bus shelter
        B(-24f, -18f, 0, 0.1f, 22f, 24f, "Concrete", false);
        B(-24f, -18f, 2.6f, 2.8f, 21.5f, 24.5f, "Roof"); B(-24f, -18f, 0, 2.6f, 24.3f, 24.5f, "Glass");
        // crates / dumpsters in alleys
        foreach (float ax in new[] { -47f, -23f, 0f, 23f, 49f }) { B(ax - 0.9f, ax + 0.9f, 0, 1.3f, 60f, 61.8f, "Metal"); B(ax + 1.5f, ax + 2.7f, 0, 1.0f, 52f, 53.2f, "Wood"); B(ax - 2.7f, ax - 1.6f, 0, 1.0f, 72f, 73.2f, "Wood"); }

        // real buildings beyond the walls (skyline) and street props
        try
        {
            string[] sk = { "Building_Large_2", "Building_Medium_2_001", "Building_Small_1" };
            for (int i = 0; i < 3; i++) { Bld.Skyline(new Vector3(-45f + i * 45f, 0f, 86f), 180f, sk[i], false); Bld.Skyline(new Vector3(-40f + i * 42f, 0f, -76f), 0f, sk[(i + 1) % 3], false); }
            for (float bx = -9f; bx <= 9.1f; bx += 3f) Bld.Prop("Prop_Bollard", new Vector3(bx, 0f, 5.2f), 0f);
            Bld.Finish();
        }
        catch (System.Exception ex) { Debug.LogWarning("Skyline fallback: " + ex.Message); }

        // enemy spawns on the surface
        Spawns.Add(new Vector3(30f, 0f, 31f));
        Spawns.Add(new Vector3(-22f, 0f, 61f));
        Spawns.Add(new Vector3(10f, 0f, -18f));
        Spawns.Add(new Vector3(56f, 0f, 20f));
        Spawns.Add(new Vector3(0f, 0f, 30f));
    }

    static void BuildWaypoints()
    {
        var w = Waypoints;
        // surface: avenue, plaza, lanes, alleys
        foreach (float x in new[] { -62f, -40f, -18f, 0f, 18f, 40f, 62f }) { w.Add(new Vector3(x, 0.1f, 31f)); w.Add(new Vector3(x, 0.1f, 62f)); w.Add(new Vector3(x, 0.1f, -18f)); }
        foreach (float x in new[] { -47f, -23f, 0f, 23f, 49f }) { w.Add(new Vector3(x, 0.1f, 52f)); w.Add(new Vector3(x, 0.1f, 40f)); w.Add(new Vector3(x, 0.1f, 22f)); }
        foreach (float x in new[] { -48f, -10f, 12f, 50f }) w.Add(new Vector3(x, 0.1f, 2f));
        w.Add(new Vector3(0, 0.1f, 28f)); w.Add(new Vector3(0, 0.1f, 26.5f)); w.Add(new Vector3(0, 0.1f, 8f)); w.Add(new Vector3(-24f, 0.1f, 8f)); w.Add(new Vector3(24f, 0.1f, 8f));
        w.Add(new Vector3(-24f, 0.1f, -4f)); w.Add(new Vector3(24f, 0.1f, -4f)); w.Add(new Vector3(0, 0.1f, -6f)); w.Add(new Vector3(0, 0.1f, -28f));
        // stairs A: top, mid, bottom
        w.Add(new Vector3(0, 0f, 24.5f)); w.Add(new Vector3(0, -4.4f, 18.6f)); w.Add(new Vector3(0, CY, 11f));
        // stairs B, C
        w.Add(new Vector3(-44f, 0f, 0f)); w.Add(new Vector3(-36.5f, -4.4f, 0f)); w.Add(new Vector3(-28.5f, CY, 0f)); w.Add(new Vector3(-20f, CY, 0f));
        w.Add(new Vector3(44f, 0f, 0f)); w.Add(new Vector3(36.5f, -4.4f, 0f)); w.Add(new Vector3(28.5f, CY, 0f)); w.Add(new Vector3(20f, CY, 0f));
        // concourse
        foreach (float x in new[] { -12f, -4f, 4f, 12f }) { w.Add(new Vector3(x, CY, 6f)); w.Add(new Vector3(x, CY, -4f)); }
        w.Add(new Vector3(0, CY, 8f)); w.Add(new Vector3(0, CY, -5f));
        w.Add(new Vector3(-4.5f, CY, -5f)); w.Add(new Vector3(4.5f, CY, -5f));
        // escalators and stair: mid and bottom
        foreach (float x in new[] { -4.5f, 0f, 4.5f }) { w.Add(new Vector3(x, (CY + PY) / 2f, -11.5f)); w.Add(new Vector3(x, PY, -17.5f)); }
        // platform A, trench, platform B, passages
        foreach (float x in new[] { -32f, -22f, -12f, 0f, 12f, 22f, 32f }) { w.Add(new Vector3(x, PY, -20f)); w.Add(new Vector3(x, PY, -9f)); }
        foreach (float x in new[] { -32f, -22f, -12f, 0f, 12f, 22f, 32f }) w.Add(new Vector3(x, PY, -50f));
        foreach (float x in new[] { -32f, -22f, -12f, 0f, 12f, 22f, 32f }) w.Add(new Vector3(x, PY, -46f));
        w.Add(new Vector3(-33f, TY, -34f)); w.Add(new Vector3(33f, TY, -34f)); w.Add(new Vector3(-33f, PY - 0.4f, -27f)); w.Add(new Vector3(33f, PY - 0.4f, -27f));
        w.Add(new Vector3(-33f, PY - 0.4f, -41.4f)); w.Add(new Vector3(33f, PY - 0.4f, -41.4f));
        foreach (float sg in new[] { -1f, 1f })
        {
            w.Add(new Vector3(sg * 39f, PY, -16f)); w.Add(new Vector3(sg * 39f, PY, -49f)); w.Add(new Vector3(sg * 39f, PY, -32f));
            w.Add(new Vector3(sg * 44f, PY, -16f)); w.Add(new Vector3(sg * 44f, PY, -49f)); w.Add(new Vector3(sg * 44f, PY, -32f));
            w.Add(new Vector3(sg * 39f, PY, -8f)); w.Add(new Vector3(sg * 39f, PY, -54f));
        }
    }
}
