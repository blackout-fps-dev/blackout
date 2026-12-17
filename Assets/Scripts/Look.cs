#if UNITY_POST_PROCESSING_STACK_V2
using UnityEngine.Rendering.PostProcessing;
#endif
using UnityEngine;

// One place for the look of the frame, and one switch that turns the lot off.
//
// The reference is Battlefield 3: a cold desaturated grade, light bloom, a vignette, a little grain,
// and fog in the depth so a street has air in it. None of that is free on a phone, so every part of it
// has a tier instead of an on/off: 0 is the weakest phone with all of it off and the game still
// playable, 1 is the middle device, 2 is the top. FpsSettings.preset picks the tier; Look.Enabled is
// the one switch that kills everything regardless of tier.
//
// The night stack (NightFX, the post processing package) already owns bloom, occlusion, SMAA, vignette
// and grain at its own tiers. What this class adds is the part the package does not do - fog in the
// depth, and the cold grade in the daylight path, where the game draws its own pass - and the one
// table that says what each tier gets, so a value is changed in one place and not in four.
public static class Look
{
    public static bool Enabled = true;
    public static int Tier = 1;

    // ---- post-processing ----------------------------------------------------
    public static bool Grade { get { return Enabled && Tier >= 1; } }
    public static int Bloom { get { return !Enabled ? 0 : Tier >= 2 ? 2 : 1; } }
    public static float Vignette { get { return !Enabled ? 0f : Tier >= 2 ? 0.70f : 0.52f; } }
    public static float Grain { get { return !Enabled || Tier < 2 ? 0f : 0.028f; } }
    public static float Contrast { get { return Enabled ? 1.10f : 1.06f; } }
    public static float Saturation { get { return Enabled ? (Tier >= 2 ? 0.94f : 1.00f) : 1.06f; } }
    // the shader reads tint as -1 cold .. +1 warm, so the cold grade is a negative number
    public static float Tint { get { return Enabled ? -0.42f : 0.03f; } }

    // ---- fog in the depth ---------------------------------------------------
    // The fog colour is the sky's colour, not a grey of its own: a grey fog over a coloured sky is what
    // makes a street read flat, because the distance goes lighter than everything in front of it. Two
    // sets, day and night, both finished, so the map's own switch picks one and nothing else changes.
    public static bool Fog { get { return Enabled && Tier >= 1; } }
    public static float FogDensity { get { return FpsGame.DayLight ? (Tier >= 2 ? 0.010f : 0.007f) : (Tier >= 2 ? 0.026f : 0.018f); } }
    public static Color FogColor
    {
        get
        {
            // day: the sky's own grey-blue, a touch warmer at the horizon so the depth is not a flat wall
            if (FpsGame.DayLight) return Tier >= 2 ? new Color(0.60f, 0.65f, 0.73f) : new Color(0.64f, 0.68f, 0.74f);
            // night: near-black blue. Anything lighter and the far end of the street glows like a wall.
            return Tier >= 2 ? new Color(0.030f, 0.040f, 0.058f) : new Color(0.040f, 0.050f, 0.070f);
        }
    }

    // ---- shadows: the buildings and the vehicles, not the whole scene --------
    // Shadow maps are the expensive part of the light, and a street lamp does not need to cast one from a
    // bin. The tier sets the resolution and the cascade count; ShadowPropsOnce() below is the pass that
    // takes the cast away from the small stuff, once, when the level is up.
    public static int ShadowMapSize { get { return !Enabled || Tier < 1 ? 0 : Tier >= 2 ? 1024 : 512; } }
    public static int ShadowCascades { get { return Tier >= 2 ? 4 : 1; } }
    static bool propsTrimmed;
    public static void TrimSmallShadowCasters()
    {
        if (propsTrimmed) return;
        propsTrimmed = true;
        int off = 0, kept = 0;
        foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if (r == null || r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.Off) continue;
            // 1.6 m: a person is a shadow caster, a bin, a chair, a crate and a lamp head are not
            float size = r.bounds.size.magnitude;
            if (size < 1.6f) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; off++; }
            else kept++;
        }
        Debug.Log("LOOK: shadow casters trimmed, off=" + off + " kept=" + kept);
    }

    // ---- the street light: what the map's lamp posts put on the pavement ----
    // The map draws a lamp post with an emissive head and nothing under it; StreetLights pools six
    // point lights on the nearest posts. In daylight that pool was decoration next to the sun. At
    // night it is the street: without it the ground is one black band and the frame reads as daylight
    // with the exposure turned down, which is the thing he did not want. Six lights, no shadows.
    // 5.2 on the post itself blew every flat wall to white: these surfaces are one flat colour with no
    // texture to break the light, so the pool has to be aimed at the road (StreetLights.Inset) and kept
    // modest. The first night capture without any pool was a black band; this is the middle.
    // 18 Dec 2026: at 4.2 in an 11 m range the pool was a spotlight with no falloff on a flat road -
    // the bottom half of the night frame was one blown polygon. Half the strength in a shorter range
    // reads as a pool of light on a street instead of a lit plane.
    public static float LampIntensity { get { return !Enabled ? 0f : FpsGame.DayLight ? 1.7f : (Tier >= 2 ? 2.2f : 1.9f); } }
    public static float LampRange { get { return FpsGame.DayLight ? 11f : (Tier >= 2 ? 10f : 9f); } }
    public static float LampInset { get { return FpsGame.DayLight ? 0f : 3.2f; } }

    // The pool is driven from the play loop, which a capture camera does not run the same way. This
    // keeps the look's own light on whatever camera is drawing the game, and it is the one place that
    // holds the night light budget, so the numbers above are the only place to change them.
    class Driver : MonoBehaviour
    {
        float t;
        bool logged;
        void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null) return;
            StreetLights.Attach();
            StreetLights.Intensity = LampIntensity;
            StreetLights.Range = LampRange;
            StreetLights.Inset = LampInset;
            StreetLights.Tick(Time.unscaledDeltaTime, cam.transform.position);
            // the preset can put the pixel light budget at 4, which drops the pool off the pavement
            if (QualitySettings.pixelLightCount < 6) QualitySettings.pixelLightCount = 6;
            t += Time.unscaledDeltaTime;
            if (logged || t < 1.5f) return;
            logged = true;
            int on = 0;
            foreach (var l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.enabled && l.type == LightType.Point) on++;
            Debug.Log("LOOK: night lamps on=" + on + " lamps=" + MapKit.Lamps.Count + " intensity=" + LampIntensity
                + " range=" + LampRange + " pixelLights=" + QualitySettings.pixelLightCount);
        }
    }

    // ---- particles and weapon feel, read by the other two passes ------------
    public static bool MuzzleLight { get { return Enabled && Tier >= 1; } }
    public static bool ImpactDecals { get { return Enabled && Tier >= 1; } }
    public static bool Tracers { get { return Enabled; } }
    public static int CasingCap { get { return !Enabled ? 0 : Tier >= 2 ? 24 : 12; } }
    public static float Sway { get { return !Enabled ? 0f : Tier >= 2 ? 1f : 0.7f; } }
    public static float Recoil { get { return !Enabled ? 0f : 1f; } }

    // the tier follows the quality preset, which is the switch the player already has
    public static void SetTierFromPreset(int preset)
    {
        Tier = preset <= 0 ? 0 : preset == 1 ? 1 : 2;
    }

    // The game's own pass is only drawn in daylight; at night NightFX draws instead. Everything set
    // here is a value the pass already had a field for, so nothing new runs on the GPU.
    public static void Apply(PostFX p)
    {
        RenderSettings.fog = Fog;
        if (Fog)
        {
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = FogDensity;
            RenderSettings.fogColor = FogColor;
        }
        // the shadow map's size is a quality setting, not a constant: one cascade at 512 on the middle
        // tier is a third of the cost of four at 1024, and the difference on a phone is not visible
        if (Enabled && Tier >= 1)
        {
            QualitySettings.shadowResolution = ShadowMapSize >= 1024 ? UnityEngine.ShadowResolution.High : UnityEngine.ShadowResolution.Medium;
            QualitySettings.shadowCascades = ShadowCascades;
            QualitySettings.shadowProjection = ShadowProjection.StableFit;
        }
        TrimSmallShadowCasters();
        if (!FpsGame.DayLight && Enabled && GameObject.Find("LookDriver") == null)
            new GameObject("LookDriver").AddComponent<Driver>();
        // the walls get their alexandrian colours once the map is up: a colour into the same texture
        // the wall palette and its textures stay on hdr-quality: this branch carries the light and the
        // grade, not the colour pass, and LookPalette needs LookTextures to exist
        // ONE GRADE, NOT TWO. NightFX re-enables its own volume every time the tier changes, and a second
        // global volume at the same priority is blended with MetroGrade's: the frame comes out at half of
        // each grade, which is how a street with warm walls was measuring neutral. This runs after every
        // path that could switch a volume back on.
#if UNITY_POST_PROCESSING_STACK_V2
        var mine = MetroGrade.Volume;
        if (mine != null)
            foreach (var v in UnityEngine.Object.FindObjectsByType<PostProcessVolume>(FindObjectsSortMode.None))
                if (v != null && v != mine && v.enabled) { v.enabled = false; Debug.Log("LOOK: second post volume '" + v.name + "' switched off, one grade only"); }
#endif
        if (p == null) return;
        p.bloom = Bloom;
        p.grade = Grade;
        p.vignette = Vignette;
        p.contrast = Contrast;
        p.saturation = Saturation;
        p.tint = Tint;
    }
}
