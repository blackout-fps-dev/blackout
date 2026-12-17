using System.Collections.Generic;
using UnityEngine;

// MAP KIT - the shared box of parts every map after the yard is built from.
//
// The yard and the metro each carry their own private copy of the batching code. This is the same
// idea in one place, so eleven maps do not mean eleven copies: boxes are batched into one mesh per
// material per 32 m cell, colliders are separate static GameObjects, and the whole map lands in a
// couple of dozen draw calls.
//
// Everything a map needs to hand back to Level lives on this class while the map is being built:
// Map (the flat rectangles the minimap and the AI use), Spawns, Waypoints and Flicker.
public static class MapKit
{
    public static List<MapRect> Map = new List<MapRect>();
    public static List<Vector3> Spawns = new List<Vector3>();
    // the anchors inside rooms, kept apart from Spawns: the deploy pool for the street is filtered by
    // distance from the player and a room is always close to him, so an anchor in there would never be
    // chosen. A map fills this from FlatKit, one per flat.
    public static List<Vector3> InteriorSpawns = new List<Vector3>();
    // nodes inside rooms. Kept out of Waypoints until the map is finished, because MapKit.Grid empties
    // Waypoints and the flats are built before the navigation is laid: a node added straight into the
    // list would be wiped by the grid that follows it.
    public static List<Vector3> RoomNodes = new List<Vector3>();
    public static List<Vector3> Waypoints = new List<Vector3>();
    public static List<Light> Flicker = new List<Light>();
    // Lamp head positions, so StreetLights can put a pool of point lights on the nearest posts.
    public static List<Vector3> Lamps = new List<Vector3>();
    // Cover spots, collected while a map is built and merged into the navigation nodes at the end.
    // The squad's cover search already walks those nodes and keeps the ones the threat cannot see
    // into, so a node behind a stall IS the cover: nothing else has to be registered for the AI.
    public static List<Vector3> Covers = new List<Vector3>();
    // Floors, for a map you walk up inside: which floor is being drawn right now, where each floor
    // sits and what it is called. The minimap turns this into one picture per floor.
    public static int Floor;
    public static List<float> FloorY = new List<float>();
    public static List<string> FloorName = new List<string>();
    // Door hinges, so the minimap can show where a door is on the floor he is standing on.
    public static List<Vector3> Doors = new List<Vector3>();

    public static void OnFloor(int i, float y, string name = null)
    {
        Floor = i;
        while (FloorY.Count <= i) { FloorY.Add(y); FloorName.Add(name); }
        FloorY[i] = y; FloorName[i] = name;
    }

    public static void DoorMark(float x, float z) { Doors.Add(new Vector3(x, Floor, z)); }

    public static int FloorAt(float y)
    {
        int best = 0;
        for (int i = 0; i < FloorY.Count; i++) if (y >= FloorY[i] - 0.7f) best = i;
        return best;
    }

    class MD { public List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); public List<Vector2> uv = new List<Vector2>(); public List<Vector4> reg = new List<Vector4>(); public List<Color> col = new List<Color>(); public List<int> t = new List<int>(); public Material m; }
    static Dictionary<string, MD> md;
    static int builtVerts, builtTris, builtGroups, builtCols, builtLights;
    static Transform root;
    static Dictionary<string, Material> mats;
    static Dictionary<string, Texture2D> texOf;
    static Dictionary<string, float> tile;
    static string tagName = "MAP";

    // ---- the batching cell, in metres: one mesh per (material, cell). This is the draw-call lever,
    // because a group costs a draw call whenever its cell is in the frustum, so the cell size sets the
    // floor a map can reach. Raml Station (293,204 m2, 668 cells at 16 m) measured 365 draw calls in
    // view at the median and 553 at p90 with 16 m; at 32 m the same capture route measures 87 and 125
    // (tools/story_map/budget.py, same data, same geometry - only the batching changed). The cost is
    // coarser culling: a cell appears as a whole, which a 12 m street does not show.
    public const float Chunk = 32f;

    // ---------------------------------------------------------------- lifecycle
    public static void Begin(string name)
    {
        tagName = name;
        md = new Dictionary<string, MD>();
        builtVerts = 0; builtTris = 0; builtGroups = 0; builtCols = 0; builtLights = 0;
        mats = new Dictionary<string, Material>();
        AtlasGroups = 0;
        texOf = new Dictionary<string, Texture2D>();
        tile = new Dictionary<string, float> {
            {"Concrete", 4f}, {"Concrete2", 4f}, {"Asphalt", 5f}, {"Brick", 3f}, {"Metal", 2f},
            {"Wood", 2f}, {"Dark", 4f}, {"Lamp", 4f}, {"Glass", 4f}, {"Plaster", 4f}, {"Roof", 4f}
        };
        Map.Clear(); Spawns.Clear(); InteriorSpawns.Clear(); RoomNodes.Clear(); Waypoints.Clear(); Flicker.Clear(); Covers.Clear(); Lamps.Clear();
        Blackout.Destruction.BlackoutGlass.Clear();
        Floor = 0; FloorY.Clear(); FloorName.Clear(); Doors.Clear();
        var go = new GameObject(name + "Level");
        root = go.transform;
    }

    public static GameObject End()
    {
        // the rooms' nodes join the navigation last, after every grid has cleared and rebuilt the list
        Waypoints.AddRange(RoomNodes);
        MergeStalls();
        Flush();
        var go = root.gameObject;
        // the numbers the build log needs to answer "did the district cost us the frame budget":
        // one draw group per material per 32 m cell, one collider object per solid box
        Debug.Log("LEVEL " + tagName + ": spawns=" + Spawns.Count + " indoor=" + InteriorSpawns.Count + " waypoints=" + Waypoints.Count
                  + " rects=" + Map.Count + " drawgroups=" + builtGroups + " verts=" + builtVerts
                  + " tris=" + builtTris + " colliders=" + builtCols + " lights=" + builtLights);
        return go;
    }

    public static Transform Root { get { return root; } }

    // ---------------------------------------------------------------- materials
    // A texture for one material key, registered before the geometry goes up. The key keeps its
    // name, so a map can dress "Wall" or "Ground" without changing anything that already uses it.
    public static void SetTexture(string key, Texture2D t)
    {
        if (texOf == null) texOf = new Dictionary<string, Texture2D>();
        if (t != null) texOf[key] = t;
    }

    // ---------------------------------------------------------------- the map atlas
    // A story map is dressed by tinted keys: Concrete#B5AE9E, Plaster#8E8367, Metal#4C4A46. Every one
    // of those used to be its own material, and a material is a draw group, so a cell of a street
    // carried five or six and a city map reached 1,676 groups over 668 cells. Now every box rides one
    // material, one colour sheet and one normal sheet: the box carries its family's rectangle in UV2
    // and UV3 and its tint in the vertex colour, and Blackout/MapAtlas tiles the surface inside that
    // rectangle (tools/story_map/build_atlas.py builds the sheets and the table).
    //
    // The old path still stands for anything this atlas must not touch: Lamp# heads (emissive), and
    // any key whose family already has a texture registered through SetTexture - BuildingMap dresses
    // itself as Wall#B9AE95 over a real Wall texture, and that map keeps exactly what it had.
    [System.Serializable] public class AtlasRect { public string name; public float x, y, w, h; }
    [System.Serializable] public class AtlasFile { public int size; public AtlasRect[] entries; }

    static Material atlasMat;
    // what the capture can read: whether the atlas path was taken at all, and how many groups rode it
    public static bool AtlasActive { get { return atlasMat != null; } }
    // what the atlas actually loaded, for the capture log: the sheet it is sampling, its size, and one
    // rectangle as the shader receives it. A uniform colour over a whole street is a texture that did not
    // load or a rectangle that did not arrive, and these three numbers tell the two apart.

    // the sheet's own colour in the middle of a rectangle: white here means the sheet is a placeholder and
    // the map's colour can only come from the tint, which is a different bug from a rectangle that is wrong
    static string PixelProbe(Texture2D t, Vector4 r)
    {
        if (t == null) return "no sheet";
        try
        {
            int px = Mathf.Clamp((int)((r.x + r.z * 0.5f) * t.width), 0, t.width - 1);
            int py = Mathf.Clamp((int)((r.y + r.w * 0.5f) * t.height), 0, t.height - 1);
            var c = t.GetPixel(px, py);
            return px + "," + py + " " + c.ToString("F2");
        }
        catch (System.Exception e) { return "unreadable (" + e.GetType().Name + ")"; }
    }
    public static string AtlasReport()
    {
        if (atlasMat == null) return "atlas: no material";
        var ct = atlasMat.mainTexture as Texture2D;
        string bump = "none";
        if (atlasMat.HasProperty("_BumpMap") && atlasMat.GetTexture("_BumpMap") != null) bump = atlasMat.GetTexture("_BumpMap").name;
        string rect = "none";
        Vector4 r = Vector4.zero;
        if (atlasRect != null && atlasRect.TryGetValue("Concrete", out r)) rect = r.ToString();
        return "atlas: sheet " + (ct != null ? ct.name + " " + ct.width + "x" + ct.height : "NONE")
             + " bump " + bump + " useNormal " + (atlasMat.HasProperty("_UseNormalMap") ? atlasMat.GetFloat("_UseNormalMap").ToString("F1") : "?")
             + " tint " + (atlasMat.HasProperty("_TintStrength") ? atlasMat.GetFloat("_TintStrength").ToString("F2") : "?")
             + " concreteRect " + rect + " rects " + (atlasRect != null ? atlasRect.Count : 0)
             + " pixelAtConcrete " + PixelProbe(ct, r);
    }
    public static bool AtlasEnabled = false;
    public static int AtlasGroups;
    static Dictionary<string, Vector4> atlasRect;      // family -> (x, y, w, h), normalised
    static bool atlasLoaded;

    static void LoadAtlas()
    {
        if (atlasLoaded) return;
        atlasLoaded = true;
        // THE ATLAS IS OFF BY DEFAULT, BY THE OWNER'S DECISION ON 17 DEC. It is a draw-call optimisation and
        // it currently costs the map itself: the atlas path draws 307 renderers and 30 submeshes where the
        // plain per-key path draws 1,759 and 282, and the frame comes out a single flat colour. A game that
        // renders slowly beats a game that does not render at all, so the plain path is what ships until the
        // atlas is its own piece of work with its own budget. Flip AtlasEnabled to true, or put the word
        // atlas in Resources/Story/capture_flags, to work on it.
        if (!AtlasEnabled && !FlagsSay("atlas"))
        {
            Debug.Log("ATLAS: off by default, the per-key materials stand");
            return;
        }
        // THE A/B SWITCH. A frame that is one flat colour cannot say whether the sheet, the rectangle or the
        // tint is wrong, but the same camera with the old per-key material can: if that frame shows a street
        // and the atlas frame does not, the fault is in the atlas path and nowhere else. Off unless asked.

        atlasRect = new Dictionary<string, Vector4>();
        var ta = Resources.Load<TextAsset>("Story/map_atlas");
        if (ta != null)
        {
            var f = JsonUtility.FromJson<AtlasFile>(ta.text);
            if (f != null && f.entries != null)
                for (int i = 0; i < f.entries.Length; i++)
                {
                    var e = f.entries[i];
                    if (e != null && !string.IsNullOrEmpty(e.name))
                        atlasRect[e.name] = new Vector4(e.x, e.y, e.w, e.h);
                }
        }
        var sh = Shader.Find("Blackout/MapAtlas");
        if (sh == null || atlasRect.Count == 0) return;    // no sheet or no shader: the old path stands
        atlasMat = new Material(sh);
        // THE SHEET IS LOADED AT ITS OWN SIZE, NOT THE PRESET'S. The quality preset drops texture mip levels
        // (FpsSettings.texLimit), and a texture loaded under that limit arrives at half or a quarter of what
        // the importer produced: the log showed the same sheet landing 2048 on one import and 512 on the
        // next. One texture in the whole game carries the entire city's surface, so it is loaded full size.
        int mipBefore = QualitySettings.globalTextureMipmapLimit;
        QualitySettings.globalTextureMipmapLimit = 0;
        var ct = Resources.Load<Texture2D>("Tex/MapAtlasColor");
        var nt = Resources.Load<Texture2D>("Tex/MapAtlasNormal");
        QualitySettings.globalTextureMipmapLimit = mipBefore;
        if (ct != null) atlasMat.mainTexture = ct;
        if (nt != null && atlasMat.HasProperty("_BumpMap")) atlasMat.SetTexture("_BumpMap", nt);
        if (atlasMat.HasProperty("_Glossiness")) atlasMat.SetFloat("_Glossiness", 0.12f);
        if (atlasMat.HasProperty("_Metallic")) atlasMat.SetFloat("_Metallic", 0f);
    }

    static bool FlagsSay(string word)
    {
        var flags = Resources.Load<TextAsset>("Story/capture_flags");
        return flags != null && flags.text != null && flags.text.ToLowerInvariant().Contains(word);
    }

    // -1: build the material the old way. 1: this box rides the atlas, with this rectangle and tint.
    static int AtlasBox(string key, out Vector4 rect, out Color tint)
    {
        rect = Vector4.zero; tint = Color.white;
        if (key == null) return -1;
        LoadAtlas();
        if (atlasMat == null) return -1;
        if (key.StartsWith("Lamp")) return -1;
        int hh = key.IndexOf('#');
        string family = hh > 0 ? key.Substring(0, hh) : key;
        if (texOf != null && (texOf.ContainsKey(key) || texOf.ContainsKey(family))) return -1;
        Color tc = Color.white;
        bool tinted = false;
        if (hh > 0 && ColorUtility.TryParseHtmlString(key.Substring(hh), out tc)) tinted = true;
        if (atlasRect.TryGetValue(family, out rect))
        {
            // a sheet is already mid grey, so the tint lands as written; the old flat path darkened by
            // 0.80 to stop the sun clipping a pure colour to white, and that only applies without a sheet
            tint = tinted ? tc : Color.white;
            return 1;
        }
        if (tinted && atlasRect.TryGetValue("Flat", out rect))
        {
            tint = new Color(tc.r * 0.80f, tc.g * 0.80f, tc.b * 0.80f, 1f);
            return 1;
        }
        return -1;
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
                // There are no material assets under Assets/Resources/FpsMats, so a tinted key is the
                // Standard shader with a flat colour and no texture. At the authored colour under the
                // sun those faces clipped to white; a step darker and matte keeps a lit face reading as
                // wood or cloth instead of a light box.
                m.color = new Color(tc.r * 0.80f, tc.g * 0.80f, tc.b * 0.80f, 1f);
                if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.12f);
                if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
                if (key.StartsWith("Lamp") && m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", tc * 2.0f);
            }
            mats[key] = m; return m;
        }
        m = Resources.Load<Material>("FpsMats/" + key);
        if (m == null) m = Resources.Load<Material>("FpsMats/Grey");
        if (m == null)
        {
            // an untinted key with no asset (MapKit.Crate asks for "Wood", MapKit.Barrier for
            // "Concrete") used to land on mid grey, which the sun and the bloom blew to white. A dark
            // warm grey reads as a prop in shadow instead of a light box.
            var sh = Shader.Find("Standard"); if (sh == null) sh = Shader.Find("Sprites/Default");
            m = new Material(sh); m.color = new Color(0.30f, 0.27f, 0.24f, 1f);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.10f);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
        }
        Texture2D tx;
        if (texOf != null && texOf.TryGetValue(key, out tx) && tx != null)
        {
            m = new Material(m);            // never write into a material another map is using
            m.mainTexture = tx;
            m.color = Color.white;
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.12f);
        }
        mats[key] = m;
        return m;
    }

    static float Tile(string key) { int hh = key.IndexOf('#'); if (hh > 0) key = key.Substring(0, hh); float t; return tile.TryGetValue(key, out t) ? t : 3f; }

    // ---------------------------------------------------------------- batching
    // what the box being built contributes to every vertex of its six quads
    static Vector4 curRect;                 // (x, y, w, h) of the family's rectangle, normalised
    static Color curTint = Color.white;

    static void Quad(MD d, Vector3 a, Vector3 b, Vector3 c, Vector3 e, Vector3 nrm, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ue)
    {
        int i = d.v.Count;
        d.v.Add(a); d.v.Add(b); d.v.Add(c); d.v.Add(e);
        d.n.Add(nrm); d.n.Add(nrm); d.n.Add(nrm); d.n.Add(nrm);
        d.uv.Add(ua); d.uv.Add(ub); d.uv.Add(uc); d.uv.Add(ue);
        d.reg.Add(curRect); d.reg.Add(curRect); d.reg.Add(curRect); d.reg.Add(curRect);
        d.col.Add(curTint); d.col.Add(curTint); d.col.Add(curTint); d.col.Add(curTint);
        d.t.Add(i); d.t.Add(i + 1); d.t.Add(i + 2); d.t.Add(i); d.t.Add(i + 2); d.t.Add(i + 3);
    }

    public static void Box(Vector3 c, Vector3 s, string key, Quaternion q, bool collide = true, bool render = true)
    {
        if (s.x <= 0.001f || s.y <= 0.001f || s.z <= 0.001f) return;
        if (collide)
        {
            builtCols++;
            var g = new GameObject("c");
            g.transform.SetParent(root, false);
            g.transform.position = c; g.transform.rotation = q;
            g.AddComponent<BoxCollider>().size = s;
            g.isStatic = true;
        }
        if (!render) return;
        Vector4 rect; Color tint;
        int atlas = AtlasBox(key, out rect, out tint);
        var mat = atlas > 0 ? atlasMat : M(key);
        int cx = Mathf.FloorToInt(c.x / Chunk), cz = Mathf.FloorToInt(c.z / Chunk);
        string k = (atlas > 0 ? "atlas" : key) + "|" + cx + "|" + cz;
        if (atlas > 0) AtlasGroups++;
        MD d;
        if (!md.TryGetValue(k, out d)) { d = new MD { m = mat }; md[k] = d; }
        float tl = Tile(key);
        curRect = rect;
        curTint = tint;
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

    public static void B(float x0, float x1, float y0, float y1, float z0, float z1, string key, bool collide = true, bool render = true)
    {
        Box(new Vector3((x0 + x1) / 2f, (y0 + y1) / 2f, (z0 + z1) / 2f), new Vector3(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0), Mathf.Abs(z1 - z0)), key, Quaternion.identity, collide, render);
        // every pane of glass in every map is registered here, from the one place all of them are built.
        // It is a rectangle, not a collider: the demolition system tests a round against the rectangles,
        // so a street of windows costs no colliders and still breaks where the round went through.
        if (render && key != null && key.StartsWith("Glass"))
        {
            float dx = Mathf.Abs(x1 - x0), dz = Mathf.Abs(z1 - z0), dy = Mathf.Abs(y1 - y0);
            if (dy > 0.25f)
            {
                if (dz <= dx && dz <= 0.4f) Blackout.Destruction.BlackoutGlass.Band(1, (z0 + z1) * 0.5f, x0, x1, y0, y1, M(key));
                else if (dx <= dz && dx <= 0.4f) Blackout.Destruction.BlackoutGlass.Band(0, (x0 + x1) * 0.5f, z0, z1, y0, y1, M(key));
            }
        }
    }

    static void Flush()
    {
        foreach (var kv in md)
        {
            var d = kv.Value;
            if (d.v.Count == 0) continue;
            var mesh = new Mesh();
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(d.v); mesh.SetNormals(d.n); mesh.SetUVs(0, d.uv); mesh.SetTriangles(d.t, 0);
            if (d.col.Count > 0)
            {
                // the atlas rectangle rides in UV2/UV3 and the tint in the colours; the normal sheet
                // needs tangents, and hand-built geometry has none
                mesh.SetUVs(1, d.reg);
                mesh.SetColors(d.col);
                mesh.RecalculateTangents();
            }
            mesh.RecalculateBounds();
            var g = new GameObject(tagName.Substring(0, 1) + "_" + kv.Key);
            g.transform.SetParent(root, false);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            builtVerts += mesh.vertexCount;
            builtTris += (int)(mesh.GetIndexCount(0) / 3);
            builtGroups++;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = d.m;
            g.isStatic = true;
        }
        md.Clear();
    }

    // ---------------------------------------------------------------- data
    // Kiosks and stalls: the builder registers every single one and the rows are merged here, so a
    // market with fifty kiosks still gives a clean two-rectangle minimap instead of noise.
    static List<MapRect> stalls = new List<MapRect>();

    public static void Stall(float x0, float x1, float z0, float z1, int kind)
    { stalls.Add(new MapRect { x0 = x0, x1 = x1, z0 = z0, z1 = z1, kind = kind }); }

    static void MergeStalls()
    {
        if (stalls.Count == 0) return;
        stalls.Sort((a, b) =>
        {
            int c = Mathf.RoundToInt(a.z0).CompareTo(Mathf.RoundToInt(b.z0));
            return c != 0 ? c : a.x0.CompareTo(b.x0);
        });
        int i = 0;
        while (i < stalls.Count)
        {
            MapRect row = stalls[i];
            float x0 = row.x0, x1 = row.x1, z0 = row.z0, z1 = row.z1;
            int j = i + 1;
            // a row is the kiosks sharing the same z band that also touch: merging across the gaps turned
            // a whole alley into one solid band, so the map read as coloured stripes instead of a market
            while (j < stalls.Count
                   && Mathf.Abs(stalls[j].z0 - z0) < 0.6f
                   && Mathf.Abs(stalls[j].z1 - z1) < 0.6f
                   && stalls[j].x0 - x1 < 0.8f)
            {
                x0 = Mathf.Min(x0, stalls[j].x0);
                x1 = Mathf.Max(x1, stalls[j].x1);
                j++;
            }
            Map.Add(new MapRect { x0 = x0, x1 = x1, z0 = z0, z1 = z1, kind = row.kind });
            i = j;
        }
        stalls.Clear();
    }

    public static void MR(float x0, float x1, float z0, float z1, int kind, string label = null)
    { Map.Add(new MapRect { x0 = x0, x1 = x1, z0 = z0, z1 = z1, kind = kind, under = false, label = label, both = false, floor = Floor }); }

    // A navigation grid for the squad. Every map calls this after its colliders exist: step is the
    // probe spacing, and it has to match the map. Ten metres is right in the open; interiors need
    // four or the nodes land in walls and the squad stands still.
    public static void Grid(float x0, float x1, float z0, float z1, float step = 10f, float y = 0.1f)
    {
        Waypoints.Clear();
        int mask = ~((1 << 8) | (1 << 2));
        Physics.SyncTransforms();
        for (float x = x0; x <= x1 + 0.01f; x += step)
            for (float z = z0; z <= z1 + 0.01f; z += step)
            {
                var p = new Vector3(x, y, z);
                if (Physics.CheckSphere(p + Vector3.up * 1.0f, 0.45f, mask, QueryTriggerInteraction.Ignore)) continue;
                Waypoints.Add(p);
            }
        if (Waypoints.Count == 0)
        {
            Debug.Log("GRID: probe rejected every node, using the open fallback");
            for (float x = x0 + step; x < x1; x += step * 2f)
                for (float z = z0 + step; z < z1; z += step * 2f)
                    Waypoints.Add(new Vector3(x, y, z));
        }
    }

    // add nodes at another height without clearing the ones already there: a ramp up to a deck needs
    // the squad on both levels
    public static void GridAdd(float x0, float x1, float z0, float z1, float step, float y)
    {
        int mask = ~((1 << 8) | (1 << 2));
        Physics.SyncTransforms();
        int before = Waypoints.Count;
        for (float x = x0; x <= x1 + 0.01f; x += step)
            for (float z = z0; z <= z1 + 0.01f; z += step)
            {
                var p = new Vector3(x, y, z);
                if (Physics.CheckSphere(p + Vector3.up * 1.0f, 0.45f, mask, QueryTriggerInteraction.Ignore)) continue;
                Waypoints.Add(p);
            }
        Debug.Log("GRIDADD y=" + y + " nodes=" + (Waypoints.Count - before));
    }

    // ---------------------------------------------------------------- ground and walls
    public static void Slab(float x0, float x1, float z0, float z1, string key, float top = 0f, float thick = 0.4f)
    { B(x0, x1, top - thick, top, z0, z1, key); }

    public static void Wall(float x0, float x1, float z0, float z1, float h, string key = "Brick", float y0 = 0f)
    { B(x0, x1, y0, y0 + h, z0, z1, key); }

    // a building mass with a window band per floor and a parapet: the edge of a street or a plaza
    public static void Building(float x0, float x1, float z0, float z1, float h, string key = "Plaster#6E6A63", float floorH = 3.4f)
    {
        B(x0, x1, 0f, h, z0, z1, key);
        for (float y = floorH * 0.45f; y < h - 1.2f; y += floorH)
        {
            B(x0 + 0.1f, x1 - 0.1f, y, y + 1.25f, z0 - 0.06f, z0, "Glass#22303C", false);
            B(x0 + 0.1f, x1 - 0.1f, y, y + 1.25f, z1, z1 + 0.06f, "Glass#22303C", false);
            B(x0 - 0.06f, x0, y, y + 1.25f, z0 + 0.1f, z1 - 0.1f, "Glass#22303C", false);
            B(x1, x1 + 0.06f, y, y + 1.25f, z0 + 0.1f, z1 - 0.1f, "Glass#22303C", false);
        }
        B(x0 - 0.15f, x1 + 0.15f, h, h + 0.7f, z0 - 0.15f, z1 + 0.15f, "Concrete");
    }

    // ---------------------------------------------------------------- kit pieces
    public static void Container(float x, float z, float yawDeg, string key = "Metal#2E6B3F", float y = 0f)
    {
        var q = Quaternion.Euler(0f, yawDeg, 0f);
        Box(new Vector3(x, y + 1.3f, z), new Vector3(6.0f, 2.6f, 2.44f), key, q);
        for (int i = -2; i <= 2; i++)
        {
            var off = q * new Vector3(i * 1.15f, 0f, 0f);
            Box(new Vector3(x, y + 1.3f, z) + off + q * new Vector3(0f, 0f, 1.23f), new Vector3(0.10f, 2.5f, 0.06f), "Dark", q, false);
            Box(new Vector3(x, y + 1.3f, z) + off - q * new Vector3(0f, 0f, 1.23f), new Vector3(0.10f, 2.5f, 0.06f), "Dark", q, false);
        }
    }

    // a stacked pair: tall cover you cannot shoot over and cannot climb
    public static void ContainerStack(float x, float z, float yawDeg, string key = "Metal#8C3A2E")
    { Container(x, z, yawDeg, key, 0f); Container(x, z, yawDeg, "Metal#4A4436", 2.6f); }

    // The quay's containers are real CC0 models now (tevy, 20 ft and 40 ft). The collision box stays
    // exactly the box the map has always used, so the AI, the minimap and the cover all read the same
    // thing they read before; only what you see changed. Falls back to the old box and ribs if the
    // model is not there, so a missing import costs a plain container, not a hole in the map.
    public static void ContainerModel(float x, float z, float yawDeg, float y = 0f, bool forty = false)
    {
        var q = Quaternion.Euler(0f, yawDeg, 0f);
        var pf = Resources.Load<GameObject>(forty ? "Models/Containers/container_40" : "Models/Containers/container_20");
        if (pf == null) { Container(x, z, yawDeg, "Metal#2E6B3F", y); return; }
        float len = forty ? 12.19f : 6.0f;
        Box(new Vector3(x, y + 1.3f, z), new Vector3(len, 2.6f, 2.44f), "Metal#2E6B3F", q, true, false);
        // the model runs along its own Z with the origin at the base centre, the map's container runs
        // along X, so it takes a quarter turn to sit in the same footprint
        var go = Object.Instantiate(pf, new Vector3(x, y, z), q * Quaternion.Euler(0f, 90f, 0f), root);
        go.name = "Container";
    }

    public static void ContainerStackModel(float x, float z, float yawDeg)
    { ContainerModel(x, z, yawDeg, 0f); ContainerModel(x, z, yawDeg, 2.6f); }

    public static void Barrier(float x0, float x1, float z0, float z1)
    {
        B(x0, x1, 0f, 0.95f, z0, z1, "Concrete");
        B(x0 + 0.1f, x1 - 0.1f, 0.95f, 1.05f, z0 + 0.08f, z1 - 0.08f, "Concrete", false);
    }

    public static void Crate(float x, float z, float s = 0.9f, float y = 0f)
    {
        B(x - s, x + s, y, y + s * 1.2f, z - s, z + s, "Wood");
        B(x - s - 0.02f, x + s + 0.02f, y + s * 1.2f, y + s * 1.22f, z - s - 0.02f, z + s + 0.02f, "Dark", false);
    }

    public static void Pallet(float x, float z)
    {
        B(x - 0.8f, x + 0.8f, 0f, 0.16f, z - 0.6f, z + 0.6f, "Wood");
        B(x - 0.8f, x + 0.8f, 0.16f, 0.32f, z - 0.6f, z + 0.6f, "Wood");
    }

    public static void Barrels(float x, float z, int n = 5, bool alongX = true)
    {
        for (int i = 0; i < n; i++)
        {
            float ox = alongX ? i * 1.1f : 0f, oz = alongX ? 0f : i * 1.1f;
            B(x + ox - 0.4f, x + ox + 0.4f, 0f, 0.92f, z + oz - 0.4f, z + oz + 0.4f, "Metal#8C6A2E");
        }
    }

    // a parked car: 4.4 x 1.8 m, waist-high cover you can shoot over
    // Cars carry a Car_ holder so the rest of the game can find one: the capture rig frames the
    // nearest car to blow it up, and the damage code walks up to a Car_ before it burns.
    // Map geometry is batched into chunk meshes, so the holder is a marker with one box collider
    // and the visible car is drawn by the batch with collide=false.
    static int carN;
    public static void Car(float x, float z, float yawDeg, string key = "Plaster#7A2E22")
    {
        var q = Quaternion.Euler(0f, yawDeg, 0f);
        var holder = new GameObject("Car_" + (carN++));
        holder.transform.SetParent(root, false);
        holder.transform.position = new Vector3(x, 0.9f, z);
        holder.transform.rotation = q;
        var hc = holder.AddComponent<BoxCollider>();
        hc.size = new Vector3(4.4f, 1.8f, 1.8f);
        holder.isStatic = true;
        Box(new Vector3(x, 0.62f, z), new Vector3(4.4f, 0.8f, 1.8f), key, q, false);
        Box(new Vector3(x - 0.15f, 1.28f, z), new Vector3(2.2f, 0.62f, 1.62f), key, q, false);
        Box(new Vector3(x - 0.15f, 1.28f, z), new Vector3(2.1f, 0.5f, 1.66f), "Glass#1A2228", q, false);
        foreach (float wx in new[] { -1.45f, 1.45f })
            foreach (float wz in new[] { -0.85f, 0.85f })
            {
                var w = q * new Vector3(wx, 0f, wz);
                Box(new Vector3(x, 0.33f, z) + w, new Vector3(0.62f, 0.66f, 0.24f), "Dark", q, false);
            }
        var f = q * new Vector3(2.2f, 0f, 0f);
        Box(new Vector3(x, 0.72f, z) + f, new Vector3(0.06f, 0.22f, 1.3f), "Lamp#FFF2C0", q, false);

        // and the car becomes something a round can destroy. The holder is the only collider on the car,
        // so the pack's health and vehicle go there: BlackoutVehicle asks for the health itself, and the
        // health is added first so the two hundred and forty points are set before it reads them.
        var hp = holder.AddComponent<Blackout.Destruction.BlackoutHealth>();
        hp.maxHealth = 240f;
        holder.AddComponent<Blackout.Destruction.BlackoutVehicle>();
    }

    public static void Truck(float x, float z, float yawDeg = 0f, string key = "Plaster#7A2E22")
    {
        var q = Quaternion.Euler(0f, yawDeg, 0f);
        Box(new Vector3(x, 1.1f, z), new Vector3(4.8f, 1.0f, 2.4f), key, q);
        Box(new Vector3(x, 2.05f, z) + q * new Vector3(-1.4f, 0f, 0f), new Vector3(2.0f, 0.9f, 2.2f), key, q);
        Box(new Vector3(x, 2.05f, z) + q * new Vector3(-1.4f, 0f, 0f), new Vector3(1.9f, 0.7f, 2.26f), "Glass#1A2228", q, false);
        Box(new Vector3(x, 1.75f, z) + q * new Vector3(1.4f, 0f, 0f), new Vector3(2.0f, 0.3f, 2.3f), "Dark", q, false);
        foreach (float wx in new[] { -1.6f, 1.6f })
            foreach (float wz in new[] { -1.15f, 1.15f })
                Box(new Vector3(x, 0.45f, z) + q * new Vector3(wx, 0f, wz), new Vector3(0.9f, 0.9f, 0.3f), "Dark", q, false);
    }

    // warehouse racking: uprights plus three shelf levels, an aisle either side
    public static void Rack(float x0, float x1, float z0, float z1, float h = 4.6f)
    {
        B(x0, x1, 0f, h, z0, z0 + 0.14f, "Metal#3A4A5C");
        B(x0, x1, 0f, h, z1 - 0.14f, z1, "Metal#3A4A5C");
        for (float y = 1.1f; y < h; y += 1.5f) B(x0, x1, y, y + 0.12f, z0, z1, "Metal#3A4A5C");
        for (float x = x0 + 1.5f; x < x1; x += 2.6f)
        {
            B(x - 0.07f, x + 0.07f, 0f, h, z0, z0 + 0.14f, "Metal#2D3A40", false);
            B(x - 0.07f, x + 0.07f, 0f, h, z1 - 0.14f, z1, "Metal#2D3A40", false);
        }
        for (float x = x0 + 0.4f; x < x1 - 0.6f; x += 2.4f)
            B(x, x + 1.6f, 1.22f, 2.2f, z0 + 0.2f, z1 - 0.2f, "Wood", false);
    }

    public static void Column(float x, float z, float h, float r = 0.45f, string key = "Concrete")
    {
        B(x - r, x + r, 0f, h, z - r, z + r, key);
        B(x - r - 0.1f, x + r + 0.1f, 0f, 0.25f, z - r - 0.1f, z + r + 0.1f, key, false);
    }

    // a daylight lamp post: silhouette only, no light, because a phone pays for every point light
    public static void Lamp(float x, float z, float h = 6.2f)
    {
        B(x - 0.15f, x + 0.15f, 0f, 0.5f, z - 0.15f, z + 0.15f, "Plaster#2D3A40");
        B(x - 0.08f, x + 0.08f, 0.5f, h, z - 0.08f, z + 0.08f, "Plaster#2D3A40");
        B(x - 0.5f, x + 0.5f, h - 0.1f, h + 0.05f, z - 0.05f, z + 0.05f, "Plaster#2D3A40", false);
        B(x - 0.45f, x + 0.45f, h - 0.22f, h - 0.1f, z - 0.22f, z + 0.22f, "Lamp#FFB45A", false);
        // the head is drawn, but nothing lit the street under it: StreetLights reads this list
        var head = new Vector3(x, h - 0.16f, z);
        Lamps.Add(head);
        // and the head is an object of its own with a collider, so it can be shot out: the demolition
        // system drops the fixture, it lands on the street and stays there, and the light goes with it
        Blackout.Destruction.BlackoutDemolition.MakeLamp(head, M("Lamp#FFB45A"), new Vector3(0.9f, 0.16f, 0.44f));
    }

    public static void Fence(float x0, float x1, float z, float h = 2.3f)
    {
        for (float x = x0; x <= x1 + 0.01f; x += 6f)
            B(x - 0.08f, x + 0.08f, 0f, h, z - 0.1f, z + 0.1f, "Metal");
        if (x1 > x0) B(x0, x1, 0.35f, h - 0.1f, z - 0.05f, z + 0.05f, "Glass", false);
    }

    // a ramp: a sloped slab you can walk up. The character controller already allows 50 degrees.
    public static void Ramp(float x0, float x1, float z0, float z1, float y0, float y1, string key = "Concrete", float thick = 0.35f)
    {
        // accept the two ends in either order: a ramp written downhill is the same ramp
        if (z1 < z0) { float t = z0; z0 = z1; z1 = t; t = y0; y0 = y1; y1 = t; }
        float dz = z1 - z0, dy = y1 - y0;
        float len = Mathf.Sqrt(dz * dz + dy * dy);
        float ang = Mathf.Atan2(dy, dz) * Mathf.Rad2Deg;
        var c = new Vector3((x0 + x1) / 2f, (y0 + y1) / 2f - thick * 0.5f, (z0 + z1) / 2f);
        Box(c, new Vector3(Mathf.Abs(x1 - x0), thick, len), key, Quaternion.Euler(-ang, 0f, 0f));
    }

    // stairs: n solid steps, each one under the step limit of the controller
    public static void Stairs(float x0, float x1, float z0, float z1, float y0, float y1, int n = 14, string key = "Concrete")
    {
        float dz = (z1 - z0) / n, dy = (y1 - y0) / n;
        for (int i = 0; i < n; i++)
            B(x0, x1, y0, y0 + dy * (i + 1), z0 + dz * i, z0 + dz * (i + 1), key);
    }

    // a gantry crane spanning a quay: two legs, a beam, a trolley and a hook. The beam is high enough
    // to walk under, so the crane is a sightline break and a silhouette, not a wall.
    public static void Crane(float x, float z, float span, float yawDeg = 0f, float h = 14f)
    {
        var q = Quaternion.Euler(0f, yawDeg, 0f);
        foreach (float s in new[] { -1f, 1f })
        {
            var leg = q * new Vector3(0f, 0f, s * span * 0.5f);
            for (int k = -1; k <= 1; k += 2)
            {
                var f = q * new Vector3(k * 2.2f, 0f, 0f);
                Box(new Vector3(x, h * 0.5f, z) + leg + f, new Vector3(0.5f, h, 0.5f), "Metal#D08A2E", q);
            }
            Box(new Vector3(x, h * 0.55f, z) + leg, new Vector3(4.6f, 0.4f, 0.4f), "Metal#D08A2E", q, false);
        }
        Box(new Vector3(x, h + 0.5f, z), new Vector3(1.6f, 1.0f, span + 4f), "Metal#D08A2E", q, false);
        Box(new Vector3(x, h - 0.3f, z), new Vector3(2.4f, 0.8f, 3.2f), "Metal#3A4A5C", q, false);
        Box(new Vector3(x, h - 6f, z), new Vector3(0.16f, 11f, 0.16f), "Dark", q, false);
        Box(new Vector3(x, h - 11.6f, z), new Vector3(1.0f, 0.7f, 1.0f), "Metal#3A4A5C", q, false);
    }

    // a moored hull along the quay: one long box with a bow taper, a deck lip and a superstructure
    public static void ShipHull(float x0, float x1, float z0, float z1, float deckY = 3.2f)
    {
        B(x0, x1, -1.6f, deckY, z0, z1, "Metal#2E3A44");
        B(x0, x1, deckY, deckY + 0.5f, z0 - 0.3f, z1 + 0.3f, "Metal#8C3A2E", false);
        // bow: three steps in, so the end reads as a point from the quay
        float w = z1 - z0;
        for (int i = 0; i < 3; i++)
            B(x1 - 2f * (i + 1), x1 - 2f * i, -1.6f, deckY, z0 + w * 0.12f * i, z1 - w * 0.12f * i, "Metal#2E3A44", i == 0);
        // superstructure aft, and a funnel
        float sx = x0 + 14f;
        B(sx - 7f, sx + 7f, deckY, deckY + 11f, z0 + 1.5f, z1 - 1.5f, "Plaster#D8DCE0");
        for (float y = deckY + 3f; y < deckY + 10f; y += 2.6f)
            B(sx - 7.1f, sx + 7.1f, y, y + 1.1f, z0 + 1.6f, z1 - 1.6f, "Glass#1A2228", false);
        B(sx - 2f, sx + 2f, deckY + 11f, deckY + 15f, z0 + 4f, z1 - 4f, "Metal#8C3A2E");
        B(sx - 1.6f, sx + 1.6f, deckY + 15f, deckY + 15.4f, z0 + 4.4f, z1 - 4.4f, "Dark", false);
    }

    public static void Bollard(float x, float z)
    {
        B(x - 0.28f, x + 0.28f, 0f, 0.85f, z - 0.28f, z + 0.28f, "Metal#3A4A5C");
        B(x - 0.42f, x + 0.42f, 0.85f, 1.0f, z - 0.42f, z + 0.42f, "Metal#3A4A5C", false);
    }

    // the water itself: a flat emissive-dark slab with a slow-moving tint, no collision
    public static void Water(float x0, float x1, float z0, float z1, float y = -2.6f)
    {
        B(x0, x1, y - 0.1f, y, z0, z1, "Lamp#16333F", false, true);
    }

    // A place to stand that something solid is between you and the open side. Builders call this
    // anywhere during the build, at any height; FlushCovers() folds them into the navigation nodes.
    public static void Cover(float x, float z, float y = 0.1f)
    {
        for (int i = 0; i < Covers.Count; i++)
        {
            var c = Covers[i];
            if (Mathf.Abs(c.y - y) < 0.6f && (c.x - x) * (c.x - x) + (c.z - z) * (c.z - z) < 2.25f) return;
        }
        Covers.Add(new Vector3(x, y, z));
    }

    // Cover on all four sides of a box: a car, a crate stack, a counter, a wall pier.
    public static void CoverBox(float x0, float x1, float z0, float z1, float y = 0.1f, float gap = 0.9f)
    {
        float cx = (x0 + x1) * 0.5f, cz = (z0 + z1) * 0.5f;
        Cover(cx, Mathf.Min(z0, z1) - gap, y);
        Cover(cx, Mathf.Max(z0, z1) + gap, y);
        Cover(Mathf.Min(x0, x1) - gap, cz, y);
        Cover(Mathf.Max(x0, x1) + gap, cz, y);
    }

    // Two sides of a box, the long way round: the front and the back of a stall.
    public static void CoverFrontBack(float x0, float x1, float z0, float z1, float y = 0.1f, float gap = 0.9f)
    {
        float cx = (x0 + x1) * 0.5f;
        Cover(cx, Mathf.Min(z0, z1) - gap, y);
        Cover(cx, Mathf.Max(z0, z1) + gap, y);
    }

    // Fold the cover spots into the navigation nodes the squad reads. Call it at the end of a map,
    // after its Grid/GridAdd passes, which clear the node list.
    public static void FlushCovers()
    {
        int added = 0;
        for (int i = 0; i < Covers.Count; i++)
        {
            var c = Covers[i];
            bool near = false;
            for (int k = 0; k < Waypoints.Count && !near; k++)
            {
                var w = Waypoints[k];
                if (Mathf.Abs(w.y - c.y) < 0.7f && (w.x - c.x) * (w.x - c.x) + (w.z - c.z) * (w.z - c.z) < 2.56f) near = true;
            }
            if (!near) { Waypoints.Add(c); added++; }
        }
        Debug.Log("COVER nodes=" + Covers.Count + " added=" + added + " total=" + Waypoints.Count);
    }

    // ---------------------------------------------------------------- lighting
    public static Light Point(Vector3 p, float range, float intensity, Color c)
    {
        builtLights++;
        var g = new GameObject("L");
        g.transform.SetParent(root, false);
        g.transform.position = p;
        var l = g.AddComponent<Light>();
        l.type = LightType.Point; l.range = range; l.intensity = intensity; l.color = c; l.shadows = LightShadows.None;
        return l;
    }

    public static void Spawn(float x, float z, float y = 0.1f) { Spawns.Add(new Vector3(x, y, z)); }
    public static void SpawnIn(float x, float z, float y) { InteriorSpawns.Add(new Vector3(x, y, z)); }
}
