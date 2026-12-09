using UnityEngine;

namespace Blackout.Destruction
{
    // The destruction pack ships as code plus a menu item that builds its materials and impact set in
    // the editor and drops two components into the open scene. This project has no scene to drop them
    // into - the map is built from code at run time and the build machine never opens the editor - so
    // the same setup runs here instead: the two pools, and the five impact sets made from the textures
    // the pack brings, which now sit under Resources because that is the only way to reach them from a
    // build.
    //
    // The caps come from the look table, so the one switch that turns the frame effects off on a weak
    // phone also takes the decals and the debris down with it.
    public static class DestructionBoot
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void Boot()
        {
            // the tier is read here, before the pools exist, so the caps are right the first time: a
            // pool builds its slots in Awake, and a cap set after that changes nothing
            Look.SetTierFromPreset(FpsSettings.preset);
            // the pack keeps its own tier for the budgets it decides, so it is told the same thing: one
            // switch, one tier, and the two tables cannot drift apart. The caps below are the numbers the
            // user settled on and they win where the two disagree.
            BlackoutDestructionSettings.Tier = Look.Tier >= 2 ? DestructionTier.High
                                              : Look.Tier <= 0 ? DestructionTier.Low : DestructionTier.Medium;

            var go = new GameObject("BlackoutDestruction");
            // inactive while it is dressed: AddComponent runs Awake immediately, and Awake is where both
            // pools build their slots from the cap
            go.SetActive(false);
            Object.DontDestroyOnLoad(go);

            var decals = go.AddComponent<BlackoutDecalPool>();
            // sixteen, thirty-two, sixty-four by tier. Every decal is its own renderer, so the cap is a
            // draw call budget, not a taste: sixty-four is the ceiling even on the top tier.
            decals.capacity = Look.Tier <= 0 ? 16 : Look.Tier >= 2 ? 64 : 32;
            decals.fadeAfter = 30f;
            decals.impactSet = BuildImpactSet();

            var debris = go.AddComponent<BlackoutDebrisPool>();
            debris.capacity = Look.Tier <= 0 ? 12 : Look.Tier >= 2 ? 48 : 24;
            go.SetActive(true);

            Debug.Log("DESTRUCTION: pools up, decals=" + decals.capacity + " debris=" + debris.capacity +
                      " impactSets=" + (decals.impactSet != null ? decals.impactSet.entries.Length : 0));
        }

        static BlackoutImpactSet BuildImpactSet()
        {
            var set = ScriptableObject.CreateInstance<BlackoutImpactSet>();
            set.entries = new[]
            {
                Entry(SurfaceType.Concrete, "impact_concrete", 0.17f),
                Entry(SurfaceType.Metal, "impact_metal", 0.14f),
                Entry(SurfaceType.Wood, "impact_wood", 0.16f),
                Entry(SurfaceType.Tile, "impact_tile", 0.15f),
                Entry(SurfaceType.Glass, "impact_glass", 0.15f),
            };
            return set;
        }

        static ImpactEntry Entry(SurfaceType surface, string tex, float size)
        {
            var t = Resources.Load<Texture2D>("Destruction/Decals/" + tex);
            var e = new ImpactEntry { surface = surface, size = size };
            if (t == null) return e;
            // Standard in Fade mode, set the same way the pack's editor tool sets it, because there is no
            // editor here to tick the box
            var m = new Material(Shader.Find("Standard"));
            m.SetTexture("_MainTex", t);
            m.SetColor("_Color", Color.white);
            m.SetFloat("_Mode", 2f);
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.DisableKeyword("_ALPHATEST_ON");
            m.EnableKeyword("_ALPHABLEND_ON");
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.renderQueue = 3000;
            m.SetFloat("_Glossiness", 0.12f);
            m.SetFloat("_Metallic", 0f);
            e.decals = new[] { m };
            return e;
        }
    }
}
