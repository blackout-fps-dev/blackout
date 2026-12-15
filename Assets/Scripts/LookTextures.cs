using System.Collections.Generic;
using UnityEngine;

// THE STREET'S TWO SURFACES, AS TEXTURES INSTEAD OF FLAT COLOURS.
//
// The map draws every surface with one colour and no texture: MapKit.M falls back to a Standard
// material with a single tint because there are no material assets under Assets/Resources/FpsMats.
// That is why a lit wall was a white rectangle with nothing in it to catch the light, and why the
// grade had to be pushed so far to make a night out of it.
//
// Everything here is CC0 from Poly Haven, downloaded once and cut to 1024 so the walls and the road read at the distance he sees them from and still cost a phone little
// nothing: worn_asphalt (road), clay_plaster (walls), concrete_wall_001 (kerbs, pavements, the
// overpass). Each one brings colour, a normal map and a roughness map. The roughness map is turned
// into the metallic-gloss map the Standard shader actually reads (smoothness lives in its alpha), so
// the surface is matte where the road is worn and the lamp light does not smear off it.
//
// The UVs are the map's own: MapKit already repeats a texture every few metres per key, so nothing
// is stretched across a whole wall.
public static class LookTextures
{
    public static bool Enabled = true;

    struct Surf { public Texture2D albedo, normal, gloss; public float bump; }
    static Dictionary<string, Surf> map;

    // the palette pass needs to know which faces are plaster and which are concrete
    public static Texture2D PlasterTex, ConcreteTex, AsphaltTex;

    static Texture2D Load(string n)
    {
        var t = Resources.Load<Texture2D>("LookTex/" + n);
        if (t == null) Debug.LogWarning("LOOKTEX: missing LookTex/" + n);
        return t;
    }

    // roughness in, smoothness out: 1 - rough in the alpha of a black metallic-gloss map
    static Texture2D Gloss(Texture2D rough)
    {
        if (rough == null) return null;
        var src = rough.GetPixels32();
        var px = new Color32[src.Length];
        for (int i = 0; i < src.Length; i++) px[i] = new Color32(0, 0, 0, (byte)(255 - src[i].r));
        var g = new Texture2D(rough.width, rough.height, TextureFormat.RGBA32, true, true);
        g.SetPixels32(px);
        g.Apply(true);
        g.wrapMode = TextureWrapMode.Repeat;
        return g;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Install()
    {
        if (!Enabled) return;
        map = new Dictionary<string, Surf>();
        // the road is seen at a grazing angle down the whole street, so its relief is pushed harder
        // than the walls' or the asphalt reads as a grey sheet however good the texture is
        Add("Asphalt", "asphalt", 1.9f);
        Add("Concrete", "concrete", 1.2f);
        Add("Concrete2", "concrete", 1.2f);
        Add("Plaster", "plaster", 1.1f);
        Add("Brick", "concrete", 1.3f);
        Debug.Log("LOOKTEX: " + map.Count + " surfaces textured, CC0 Poly Haven, 1024px");
    }

    static void Add(string key, string tex, float bump)
    {
        var a = Load(tex + "_diff");
        if (a == null) return;
        map[key] = new Surf { albedo = a, normal = Load(tex + "_nor"), gloss = Gloss(Load(tex + "_rough")), bump = bump };
        if (tex == "plaster") PlasterTex = a;
        else if (tex == "concrete") ConcreteTex = a;
        else if (tex == "asphalt") AsphaltTex = a;
    }

    // called from MapKit.M for a material it has just built. A tinted key ("Plaster#6E6A63") keeps its
    // tint: the texture is the base and the colour multiplies it, which is how the map already thinks
    // about its surfaces.
    public static void Dress(Material m, string key)
    {
        if (!Enabled || map == null || m == null) return;
        int hh = key.IndexOf('#');
        Surf s;
        if (!map.TryGetValue(hh > 0 ? key.Substring(0, hh) : key, out s)) return;
        m.mainTexture = s.albedo;
        m.color = Color.white;
        if (s.gloss != null && m.HasProperty("_MetallicGlossMap"))
        {
            m.SetTexture("_MetallicGlossMap", s.gloss);
            m.EnableKeyword("_METALLICGLOSSMAP");
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 1f);   // the map owns it now
        }
        if (s.normal != null && m.HasProperty("_BumpMap"))
        {
            m.SetTexture("_BumpMap", s.normal);
            m.EnableKeyword("_NORMALMAP");
            if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", s.bump > 0f ? s.bump : 1.1f);
        }
    }
}
