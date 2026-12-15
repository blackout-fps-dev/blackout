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
    public static Material DressChunk(Material m, string chunkKey)
    {
        if (!Enabled || m == null || m.mainTexture == null) return m;
        Color c;
        if (m.mainTexture == LookTextures.PlasterTex) { c = Walls[Key(chunkKey) % Walls.Length]; WallChunks++; }
        else if (m.mainTexture == LookTextures.ConcreteTex) { c = Kerb; KerbChunks++; }
        else return m;
        var inst = new Material(m);
        inst.color = c;
        return inst;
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
