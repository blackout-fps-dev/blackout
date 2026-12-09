// BLACKOUT - night materials built at runtime from Resources, so nothing needs
// an editor step. Textures live in Resources/Blackout/Night/Textures.
using UnityEngine;

namespace Blackout.Night
{
    public static class BlackoutNightMaterials
    {
        const string TexRoot = "Blackout/Night/Textures/";
        const string ShaderRoot = "Blackout/Night/Shaders/";

        static Material _wetPavers, _wetConcrete, _puddle, _glowWarm, _glowCool, _shop, _foliage, _cloth, _rain;
        static Shader _foliageShader, _rainShader;

        static Texture2D Tex(string name)
        {
            Texture2D t = Resources.Load<Texture2D>(TexRoot + name);
            if (t == null) Debug.LogWarning("[BLACKOUT] night texture missing: " + TexRoot + name);
            return t;
        }

        static Shader LoadShader(string name)
        {
            Shader s = Resources.Load<Shader>(ShaderRoot + name);
            if (s == null) Debug.LogWarning("[BLACKOUT] night shader missing: " + ShaderRoot + name);
            return s;
        }

        // Wet variant of an existing library material. Same maps, darker albedo and
        // the smoothness already baked into the mask, so it costs nothing extra to draw.
        public static Material WetPavers
        {
            get { if (_wetPavers == null) _wetPavers = MakeWet("Blackout_WetPavers", "T_Wet_Pavers"); return _wetPavers; }
        }

        public static Material WetConcrete
        {
            get { if (_wetConcrete == null) _wetConcrete = MakeWet("Blackout_WetConcrete", "T_Wet_Concrete"); return _wetConcrete; }
        }

        static Material MakeWet(string name, string tex)
        {
            Material m = new Material(Shader.Find("Standard"));
            m.name = name;
            m.mainTexture = Tex(tex + "_Albedo");
            Texture2D nrm = Tex(tex + "_Normal");
            if (nrm != null) { m.SetTexture("_BumpMap", nrm); m.EnableKeyword("_NORMALMAP"); }
            Texture2D mask = Tex(tex + "_Mask");
            if (mask != null) { m.SetTexture("_MetallicGlossMap", mask); m.EnableKeyword("_METALLICGLOSSMAP"); }
            m.SetFloat("_GlossMapScale", 1f);
            m.SetFloat("_Glossiness", 1f);
            m.SetFloat("_Metallic", 0f);
            m.SetColor("_Color", new Color(0.88f, 0.90f, 0.95f, 1f));
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            return m;
        }

        public static Material Puddle
        {
            get { if (_puddle == null) _puddle = MakePuddle(); return _puddle; }
        }

        static Material MakePuddle()
        {
            Material m = new Material(Shader.Find("Standard"));
            m.name = "Blackout_Puddle";
            m.mainTexture = Tex("T_Puddle_Albedo");
            Texture2D mask = Tex("T_Puddle_Mask");
            if (mask != null) { m.SetTexture("_MetallicGlossMap", mask); m.EnableKeyword("_METALLICGLOSSMAP"); }
            m.SetFloat("_GlossMapScale", 1f);
            m.SetFloat("_Glossiness", 1f);
            m.SetFloat("_Metallic", 0f);
            m.SetColor("_Color", new Color(1f, 1f, 1f, 0.9f));
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            SetFade(m);
            return m;
        }

        // Emissive facade glow. No light, no GI: it is a texture, so a lit shop window
        // costs nothing beyond its two triangles.
        public static Material WindowGlowWarm
        {
            get { if (_glowWarm == null) _glowWarm = MakeGlow("Blackout_GlowWarm", "T_Window_Glow_Warm", new Color(1.00f, 0.72f, 0.40f), 1.6f); return _glowWarm; }
        }

        public static Material WindowGlowCool
        {
            get { if (_glowCool == null) _glowCool = MakeGlow("Blackout_GlowCool", "T_Window_Glow_Cool", new Color(0.66f, 0.84f, 1.00f), 1.5f); return _glowCool; }
        }

        public static Material ShopGlowCool
        {
            get { if (_shop == null) _shop = MakeGlow("Blackout_ShopGlow", "T_Shop_Glow_Cool", new Color(0.70f, 0.88f, 1.00f), 1.9f); return _shop; }
        }

        static Material MakeGlow(string name, string tex, Color tint, float intensity)
        {
            Material m = new Material(Shader.Find("Standard"));
            m.name = name;
            m.mainTexture = Tex(tex);
            m.SetColor("_Color", Color.black);
            m.SetTexture("_EmissionMap", Tex(tex));
            m.SetColor("_EmissionColor", new Color(tint.r * intensity, tint.g * intensity, tint.b * intensity, 1f));
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            m.SetFloat("_Glossiness", 0.1f);
            return m;
        }

        public static Material Foliage
        {
            get { if (_foliage == null) _foliage = MakeWind("Blackout_Foliage", "T_Leaf_Cluster", 0.35f, 0.12f, 1.10f, 0.18f); return _foliage; }
        }

        public static Material Cloth
        {
            get { if (_cloth == null) _cloth = MakeWind("Blackout_Cloth", "T_Cloth_Awning", 0.02f, 0.20f, 2.60f, 0.25f); return _cloth; }
        }

        static Material MakeWind(string name, string tex, float cutoff, float bend, float bendHeight, float smoothness)
        {
            if (_foliageShader == null) _foliageShader = LoadShader("BlackoutFoliage");
            Material m = new Material(_foliageShader != null ? _foliageShader : Shader.Find("Standard"));
            m.name = name;
            m.mainTexture = Tex(tex);
            m.SetColor("_Color", Color.white);
            m.SetFloat("_Cutoff", cutoff);
            m.SetFloat("_BendAmount", bend);
            m.SetFloat("_BendHeight", bendHeight);
            m.SetFloat("_Glossiness", smoothness);
            m.SetFloat("_Metallic", 0f);
            return m;
        }

        public static Material RainStreak
        {
            get
            {
                if (_rain == null)
                {
                    if (_rainShader == null) _rainShader = LoadShader("BlackoutRainStreak");
                    _rain = new Material(_rainShader != null ? _rainShader : Shader.Find("Standard"));
                    _rain.name = "Blackout_RainStreak";
                    _rain.mainTexture = Tex("T_Rain_Streak");
                }
                return _rain;
            }
        }

        static void SetFade(Material m)
        {
            m.SetFloat("_Mode", 3f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
            m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.DisableKeyword("_ALPHATEST_ON");
            m.DisableKeyword("_ALPHABLEND_ON");
            m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            m.renderQueue = 3000;
        }
    }
}
