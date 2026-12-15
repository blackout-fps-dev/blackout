using UnityEngine;

// THE STREET'S COLOUR. Textures fixed the surface, not the palette: asphalt, plaster and concrete are
// all grey, so the frame came out grey in daylight and grey at night, which is why it still read as
// boxes. Alexandria is not grey - ochre, dusty yellow, faded teal, brick red, painted shutters - and
// all of that is free: it is a colour multiplied into the same texture, not another asset.
//
// The map merges its geometry per material and per 16 m chunk, so each chunk of wall is one renderer.
// Every wall chunk gets its own instance with a colour picked from where it stands, which is what makes
// one building ochre and the next one teal instead of the whole street one colour.
public static class LookPalette
{
    public static bool Enabled = true;
    static bool done;

    // a sun-bleached alexandrian street: ochre, dusty yellow, faded teal, brick red, sand, pale rose
    static readonly Color[] Walls =
    {
        new Color(0.86f, 0.66f, 0.40f),   // ochre
        new Color(0.90f, 0.79f, 0.55f),   // dusty yellow
        new Color(0.52f, 0.68f, 0.66f),   // faded teal
        new Color(0.76f, 0.44f, 0.34f),   // brick red
        new Color(0.85f, 0.76f, 0.62f),   // sand plaster
        new Color(0.80f, 0.60f, 0.54f),   // pale rose
        new Color(0.72f, 0.53f, 0.30f),   // deep ochre
        new Color(0.88f, 0.85f, 0.76f)    // lime wash
    };
    static readonly Color Kerb = new Color(0.78f, 0.72f, 0.62f);   // dusty concrete

    // called from MapKit.End for each merged chunk, BEFORE the mesh is made static: a static-batched
    // renderer keeps the material it was batched with, so a colour set after the map is up never reaches
    // the frame. This is the same colour, applied at the one moment it is guaranteed to be drawn.
    // THE COLOUR THAT GOES ON THE MATERIAL THE MAP ITSELF CACHES. Colouring the chunk after the mesh was
    // made did nothing to the frame - the log showed eight plaster chunks wearing the tinted texture and
    // the wall stayed grey - so the colour goes on the material MapKit.M returns, which is the one every
    // chunk of that key shares. Two wall keys in this map (plaster and brick) means two wall colours, and
    // a street that is ochre and brick red instead of grey.
    public static Color ColourFor(string key)
    {
        if (!Enabled || string.IsNullOrEmpty(key)) return Color.white;
        int hh = key.IndexOf('#');
        string b = hh > 0 ? key.Substring(0, hh) : key;
        switch (b)
        {
            case "Plaster": return new Color(0.92f, 0.74f, 0.46f);   // ochre over the plaster texture
            case "Brick": return new Color(0.80f, 0.46f, 0.36f);     // brick red
            case "Concrete": return new Color(0.86f, 0.80f, 0.70f);  // dusty concrete
            case "Concrete2": return new Color(0.82f, 0.76f, 0.66f);
            case "Glass": return new Color(0.30f, 0.52f, 0.50f);     // painted teal shutters
            case "Wood": return new Color(0.52f, 0.26f, 0.18f);      // painted wood
            case "Metal": return new Color(0.60f, 0.58f, 0.54f);
            case "Roof": return new Color(0.72f, 0.64f, 0.54f);
            default: return Color.white;
        }
    }

    public static Material DressChunk(Material m, string chunkKey)
    {
        if (!Enabled || m == null || m.mainTexture == null) return m;
        // the chunk key starts with the material key the map asked for, so the map's own word decides
        // what the face is: a wall gets a wall colour whether it was built as Plaster or as Brick, and
        // only the kerbs and the overpass get dust. Reading the texture alone was wrong - Brick shares
        // the concrete texture, so half the street was being dressed as pavement.
        Texture2D src; int idx; Color c;
        bool wall = chunkKey.StartsWith("Plaster") || chunkKey.StartsWith("Brick");
        bool kerb = chunkKey.StartsWith("Concrete");
        if (wall) { idx = Key(chunkKey) % Walls.Length; c = Walls[idx]; src = LookTextures.PlasterTex; WallChunks++; }
        else if (kerb) { idx = 100; c = Kerb; src = LookTextures.ConcreteTex; KerbChunks++; }
        else return m;
        // the colour is baked into the texture as well as set on the material: a material colour is the
        // cheap path and something in this build was ignoring it, a texture cannot be ignored. One 256px
        // copy per palette colour, shared by every chunk that uses it, so the cost is a few hundred KB.
        var inst = new Material(m);
        inst.color = Color.white;
        inst.mainTexture = Tinted(src, c, idx);
        if (WallChunks + KerbChunks == 1)
            Debug.Log("LOOKPALETTE: first chunk '" + chunkKey + "' -> colour " + c + " (texture " + inst.mainTexture.width + "px)");
        return inst;
    }

    static readonly System.Collections.Generic.Dictionary<int, Texture2D> tinted =
        new System.Collections.Generic.Dictionary<int, Texture2D>();

    static Texture2D Tinted(Texture2D src, Color c, int key)
    {
        Texture2D t;
        if (tinted.TryGetValue(key, out t) && t != null) return t;
        int w = Mathf.Min(256, src.width), h = Mathf.Min(256, src.height);
        var px = src.GetPixels32();
        var outp = new Color32[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                Color32 s = px[(y * src.height / h) * src.width + (x * src.width / w)];
                outp[y * w + x] = new Color32((byte)Mathf.Clamp(s.r * c.r, 0f, 255f),
                                              (byte)Mathf.Clamp(s.g * c.g, 0f, 255f),
                                              (byte)Mathf.Clamp(s.b * c.b, 0f, 255f), 255);
            }
        t = new Texture2D(w, h, TextureFormat.RGBA32, true);
        t.SetPixels32(outp);
        t.Apply(true);
        t.wrapMode = TextureWrapMode.Repeat;
        t.name = "Palette" + key;
        tinted[key] = t;
        return t;
    }

    static int Key(string k)
    {
        int h = 17;
        for (int i = 0; i < k.Length; i++) h = h * 31 + k[i];
        return Mathf.Abs(h) % 100003;
    }

    class Hook : MonoBehaviour
    {
        int tries;
        void LateUpdate()
        {
            if (Apply() || ++tries > 600) Destroy(this);
        }
    }

    public static int WallChunks, KerbChunks;
    public static string Summary { get { return WallChunks + " wall chunks in the palette, " + KerbChunks + " concrete faces in dust"; } }

    // nothing to arm: the colour is applied at build time by DressChunk, which is the only place a
    // static-batched renderer will still show it
    public static void Arm() { }

    // returns true once it has run, false while the map is not up yet
    public static bool Apply()
    {
        if (!Enabled || done) return true;
        var plaster = LookTextures.PlasterTex;
        var concrete = LookTextures.ConcreteTex;
        if (plaster == null) { done = true; return true; }
        int walls = 0, kerbs = 0;
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            var m = r.sharedMaterial;
            if (m == null || m.mainTexture == null) continue;
            Color c;
            if (m.mainTexture == plaster)
            {
                // the chunk's own position picks the building: neighbours never share a colour, and the
                // same building keeps it because its position does not move
                Vector3 p = r.transform.position;
                int h = Mathf.Abs(Mathf.RoundToInt(p.x / 17f)) * 7 + Mathf.Abs(Mathf.RoundToInt(p.z / 8f)) * 3
                        + Mathf.Abs(Mathf.RoundToInt(p.y));
                c = Walls[h % Walls.Length];
                walls++;
            }
            else if (m.mainTexture == concrete) { c = Kerb; kerbs++; }
            else continue;
            var inst = new Material(m);
            inst.color = c;
            r.sharedMaterial = inst;
        }
        if (walls + kerbs == 0) return false;
        done = true;
        Debug.Log("LOOKPALETTE: " + walls + " wall chunks tinted (ochre, dusty yellow, faded teal, brick red,"
                  + " sand, pale rose, deep ochre, lime wash), " + kerbs + " concrete faces in dust");
        return true;
    }
}
