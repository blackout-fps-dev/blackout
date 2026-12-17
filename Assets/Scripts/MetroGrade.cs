using UnityEngine;
// LightShadowResolution lives here, and the grade sets it on every lamp it makes
using UnityEngine.Rendering;
#if UNITY_POST_PROCESSING_STACK_V2
using UnityEngine.Rendering.PostProcessing;
#endif

// THE METRO GRADE. The default is the "B1" variant: the measured BF3 reference, darkened and leaned warm,
// chosen by the user. Every number here is the lean column of Assets/GradeAlternates/BLACKOUT_BF3Metro_Grade_variants.md.
// That file also holds the measured column this replaced, and the measured strip sits beside it in the same
// folder, unused: the look can be switched back by changing one path here and the numbers from the table.
//
// Two halves, and they live in one file because they are one look:
//  - the built-in pipeline: ambient trilight, fog, the moon, the practical lamps and their emissive, which
//    is what the bloom actually picks up;
//  - the post stack: colour grading with the LUT, bloom, vignette, grain and dithering.
//
// The stack is built at runtime because this game makes its camera in code and has no scene to put a
// volume in. What that costs: the LUT that the inspector would bake into the profile cannot be baked from
// code, so the delivered 1024x32 strip is handed to the shader directly and the fallback the spec names is
// the one that actually works here (see LutNote). Everything else is set exactly.
public static class MetroGrade
{
    // the spec's two densities: the street and the inside of the metro
    public const float FogStreet = 0.018f;
    public const float FogIndoor = 0.032f;

    static bool applied;
    static bool indoor;

    // THE HOUR IS NOT THE GRADE'S TO CHOOSE. 18 Dec 2026: Apply() wrote the whole night environment -
    // the ambient, the fog, the clear colour, the moon and every practical lamp - and it is called from
    // BuildPlayer, which runs AFTER BuildLighting has already set the day rig. So a build with the day
    // on had its light replaced a few lines later, on every launch, and the game came out black
    // whatever the setting said. The environment half now runs only for the night look; by day the
    // grade grades and nothing else, and BuildLighting is the one authority for the sun, the ambient,
    // the fog and the camera's clear colour.
    public static bool NightEnvironment { get { return !FpsGame.DayLight; } }

#if UNITY_POST_PROCESSING_STACK_V2
    static PostProcessVolume vol;
    // the one volume the look runs through: anything else that re-enables itself is a second grade
    public static PostProcessVolume Volume { get { return vol; } }
    static PostProcessProfile profile;
    static ColorGrading cg;
    static Bloom bloom;
    static Vignette vig;
    static Grain grain;
    static Texture2D lut;
#endif

    public static string Report = "not applied";
    public static string LutNote = "-";

    static Cubemap darkCube;
    // a one-pixel-per-face cube of the ambient ground colour: the reflection the grade was measured against
    // is a dark environment, and a flat colour is that environment without a texture budget
    static Cubemap DarkCube()
    {
        if (darkCube != null) return darkCube;
        darkCube = new Cubemap(1, TextureFormat.RGBA32, false);
        var px = new Color[1];
        for (int f = 0; f < 6; f++)
        {
            px[0] = Hex(0x0A0E12);
            darkCube.SetPixels(px, (CubemapFace)f);
        }
        darkCube.Apply();
        return darkCube;
    }

    static Color Hex(int rgb)
    {
        return new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f);
    }

    // ---- the built-in pipeline half ----------------------------------------------------------------
    public static void Apply(GameObject camGo)
    {
        if (camGo == null) return;
        var cam = camGo.GetComponent<Camera>();

        int lamps = 0, shadowed = 0, shafts = 0;
        if (!NightEnvironment)
        {
            // BY DAY THIS CLASS WRITES NO LIGHT VALUE AT ALL. The sun, the ambient, the fog and the clear
            // colour are BuildLighting's, set before this ran, and the only thing left to do with the
            // practical lamps is to leave them off: under a 1.12 sun they light nothing the eye can see
            // and every one of them is a light the phone still shades. They come back with the night.
            int off = 0;
            foreach (var pl in Object.FindObjectsOfType<Light>())
                if (pl != null && pl.type == LightType.Point && pl.enabled) { pl.enabled = false; off++; }
            Debug.Log("METROGRADE: day, the grade leaves the hour alone (sun, ambient, fog, clear from BuildLighting), "
                      + off + " practical lamps off");
        }
        else
        {
        // ambient: three colours, no skybox contribution. The reference is nearly monochrome and the
        // colour comes from the grade, so the ambient is a cold blue-grey and nothing warmer.
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        // 14 Dec 2026: the ambient was the light on the street, not the moon. At 0x24333F the sky
        // ambient alone put every flat wall at about two thirds brightness, so the moon could be set to
        // anything and the frame did not move - two renders from different sun values came out the same.
        // Night keeps a blue lean at a quarter of the old amount; day gets a sky blue with a warm bounce
        // off the ground, because a cold grey ambient under a white sky is what made the day read as
        // grey boxes, which is exactly what he said about it.
        if (FpsGame.DayLight)
        {
            RenderSettings.ambientSkyColor = Hex(0x1E2830);
            RenderSettings.ambientEquatorColor = Hex(0x1A1D20);
            RenderSettings.ambientGroundColor = Hex(0x14100C);
        }
        else
        {
            // 18 Dec 2026: at 0x0B1016 the facades were black silhouettes - the night frame had a blown
            // road and nothing readable between it and the dark. A night sky still puts light on a wall:
            // this is the same blue lean, lifted until a facade, a car roof and a kerb read without a lamp
            // pointing at them. The lamps stay the brightest thing in the frame.
            RenderSettings.ambientSkyColor = Hex(0x151D26);
            RenderSettings.ambientEquatorColor = Hex(0x0F1418);
            RenderSettings.ambientGroundColor = Hex(0x090A0C);
        }
        RenderSettings.ambientIntensity = 1f;
        // reflections: by day the sky is what a road and a painted wall reflect, so the reflection probe
        // comes from the sky itself and the sun is what glints off the asphalt. At night there is no
        // bright environment to reflect and a wet road under a black sky is a dim reflection, not a
        // bright one: one colour, made here rather than shipped.
        if (FpsGame.DayLight)
        {
            RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Skybox;
            RenderSettings.reflectionIntensity = 0.75f;
        }
        else
        {
            RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = DarkCube();
            RenderSettings.reflectionIntensity = 0.30f;
        }
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = FpsGame.DayLight ? Hex(0x7E93A6) : Hex(0x2C4450);
        RenderSettings.fogDensity = indoor ? FogIndoor : (FpsGame.DayLight ? FogStreet * 0.6f : FogStreet);
        // lights per object: the night street needs its lamp pool, the day does not
        QualitySettings.pixelLightCount = FpsGame.DayLight ? 4 : 6;

        if (cam != null)
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Hex(0x101820);
            cam.farClipPlane = 140f;
        }

        // the moon: one dim cold directional light, soft shadows at about a thousand pixels
        foreach (var l in Object.FindObjectsOfType<Light>())
        {
            if (l == null || l.type != LightType.Directional) continue;
            // the sun by day, the moon by night. 14 Dec 2026: this loop used to dim every directional
            // light to 0.10 and tint it cold whatever the hour was, which is why the day had no sun in
            // it at all. A day sun is warm, high enough to reach the far pavement and low enough to rake
            // the walls, so a textured face has something to catch.
            if (FpsGame.DayLight)
            {
                l.intensity = 0.42f;   // 14 Dec 2026: 1.0 clipped every sunlit face to white; 0.42 with shadows
                l.color = Hex(0xFFEFD2);
                l.transform.rotation = Quaternion.Euler(44f, 38f, 0f);
            }
            else
            {
                l.intensity = 0.12f;
                l.color = Hex(0x6E8FA8);
            }
            l.shadows = LightShadows.Soft;
            l.shadowResolution = LightShadowResolution.Medium;
            l.transform.position = new Vector3(l.transform.position.x, 40f, l.transform.position.z);
        }

        // the practical lamps: warm sodium points, and the emissive on the lamp itself is what the bloom
        // lifts. One shadow caster per group, because a shadow from every lamp is what the phone cannot pay.
        var warm = Hex(0xFFC98A);
        foreach (var l in Object.FindObjectsOfType<Light>())
        {
            if (l == null || l.type != LightType.Point) continue;
            lamps++;
            // the opening's practical carries its own numbers (Maps.StreetMap): it lights a film route the
            // player's pool does not follow, so it is not the grade's to retune
            if (l.name == "OpeningLamp") continue;
            // the day branch switched the practical lamps off; night is where they come back
            l.enabled = true;
            l.intensity = 1.6f;
            l.range = 7f;
            l.color = warm;
            l.shadows = LightShadows.None;
            if (shadowed == 0) { l.shadows = LightShadows.Soft; l.shadowResolution = LightShadowResolution.Low; shadowed++; }
            // the bulb itself: 4.0 HDR emission, which is what the bloom threshold of 0.95 picks up
            var rend = l.GetComponentInChildren<Renderer>();
            if (rend == null) continue;
            foreach (var m in rend.materials)
            {
                if (m == null || !m.HasProperty("_EmissionColor")) continue;
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", warm * 4f);
            }
        }

        // the shafts, one card per lamp, additive and depth tested: the spec forbids a volumetric pass and
        // this is what stands in for it at about 0.05 ms a card
        shafts = BuildShafts();
        }   // end of the night environment

#if UNITY_POST_PROCESSING_STACK_V2
        BuildStack(camGo);
        Report = (NightEnvironment ? "environment on, " + lamps + " lamps (" + shadowed + " casting), " + shafts + " shafts"
                                  : "day, grade only") + ", stack "
               + (vol != null ? "on" : "off") + ", lut " + (lut != null ? lut.width + "x" + lut.height : "none");
#else
        Report = "environment on, " + lamps + " lamps, NO POST STACK (package define missing)";
#endif
        applied = true;
        Debug.Log("METROGRADE: " + Report + " | " + LutNote);
    }

    // ---- light shafts as cards ----------------------------------------------------------------------
    // One quad per lamp, hanging from the lamp down the room, additive with no depth write so two shafts
    // crossing each other add up. The gradient and its noise are made in code: a texture file would have to
    // be imported with settings nobody can check from here, and a shaft is a gradient.
    static Texture2D shaftTex;
    static Material shaftMat;

    static Texture2D ShaftTexture()
    {
        if (shaftTex != null) return shaftTex;
        int w = 32, h = 128;
        shaftTex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        shaftTex.wrapMode = TextureWrapMode.Clamp;
        shaftTex.filterMode = FilterMode.Bilinear;
        var px = new Color[w * h];
        for (int y = 0; y < h; y++)
        {
            float v = y / (h - 1f);                 // 0 at the bottom, 1 at the lamp
            float fall = Mathf.Pow(v, 1.7f);        // brightest at the lamp, gone before it reaches the floor
            for (int x = 0; x < w; x++)
            {
                float u = x / (w - 1f);
                float edge = 1f - Mathf.Abs(u * 2f - 1f);
                edge = Mathf.Clamp01(edge * edge * (3f - 2f * edge));
                // a little horizontal noise so the card does not read as a printed rectangle
                float n = 0.72f + 0.28f * Mathf.PerlinNoise(u * 5f + 0.3f, v * 3f + 0.7f);
                float a = fall * edge * n;
                px[y * w + x] = new Color(1f, 1f, 1f, a);
            }
        }
        shaftTex.SetPixels(px);
        shaftTex.Apply();
        return shaftTex;
    }

    static int BuildShafts()
    {
        var sh = Shader.Find("Blackout/ShaftCard");
        if (sh == null) { Debug.LogWarning("METROGRADE: ShaftCard shader missing, no shafts"); return 0; }
        if (shaftMat == null)
        {
            shaftMat = new Material(sh);
            shaftMat.name = "ShaftCard";
            shaftMat.SetTexture("_MainTex", ShaftTexture());
            shaftMat.SetColor("_Tint", new Color(0.55f, 0.72f, 0.85f, 1f) * 0.5f);
            shaftMat.hideFlags = HideFlags.DontSave;
        }
        var root = GameObject.Find("Shafts");
        if (root == null) root = new GameObject("Shafts");
        int made = 0;
        foreach (var l in Object.FindObjectsOfType<Light>())
        {
            if (made >= 10) break;                    // the spec's ceiling per room
            if (l == null || l.type != LightType.Point) continue;
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = "Shaft_" + made;
            var col = q.GetComponent<Collider>();
            if (col != null) Object.Destroy(col);
            q.transform.SetParent(root.transform, false);
            q.transform.position = l.transform.position + Vector3.down * 1.9f;
            q.transform.rotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 180f), 0f);
            q.transform.localScale = new Vector3(1.5f, 3.6f, 1f);
            var r = q.GetComponent<Renderer>();
            r.sharedMaterial = shaftMat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            made++;
        }
        return made;
    }

    public static void SetIndoor(bool on)
    {
        if (indoor == on) return;
        indoor = on;
        // the fog belongs to the hour: by day it is BuildLighting's linear haze, and writing a density
        // here would replace it - the same override this class no longer does anywhere else
        if (NightEnvironment) RenderSettings.fogDensity = on ? FogIndoor : FogStreet;
    }

    // ---- the post half -----------------------------------------------------------------------------
#if UNITY_POST_PROCESSING_STACK_V2
    static void BuildStack(GameObject camGo)
    {
        // the stack is rebuilt when the hour changes (MetroGrade.Apply runs again), so an earlier volume
        // goes instead of a second one being stacked over the same frame
        if (vol != null) { Object.Destroy(vol.gameObject); vol = null; }
        var layer = camGo.GetComponent<PostProcessLayer>();
        if (layer == null) layer = camGo.AddComponent<PostProcessLayer>();
        layer.volumeTrigger = camGo.transform;
        layer.volumeLayer = ~0;
        layer.stopNaNPropagation = false;
        var res = Resources.Load<PostProcessResources>("PostProcessResources");
        if (res == null)
        {
            // the resources asset is copied out of the package by the build step; without it the layer
            // cannot render, so the stack stays off rather than throwing every frame
            Debug.LogWarning("METROGRADE: PostProcessResources missing, the stack stays off");
            return;
        }
        layer.Init(res);
        layer.antialiasingMode = PostProcessLayer.Antialiasing.FastApproximateAntialiasing;
        // DITHERING IS NOT A SWITCH IN THIS PACKAGE. PostProcessLayer keeps a private Dithering effect that
        // Init() creates and the render path runs unconditionally, so the teal gradients are already dithered
        // on 8-bit. There is nothing to turn on and nothing to turn off, which is why this is a comment and
        // not a line: an earlier attempt to set a "dithering" field by name was setting a bool into an
        // object field and could only throw.

        // one volume, global, on its own object. The night look's volume is switched off rather than
        // stacked on top: two grades over one frame is neither of the two looks.
        foreach (var other in Object.FindObjectsOfType<PostProcessVolume>())
        {
            if (other == null) continue;
            if (vol != null && other == vol) continue;
            other.enabled = false;
        }
        var go = new GameObject("MetroGradeVolume");
        Object.DontDestroyOnLoad(go);
        vol = go.AddComponent<PostProcessVolume>();
        vol.isGlobal = true;
        vol.priority = 10f;
        profile = BuildProfile();
        vol.sharedProfile = profile;
    }

    static PostProcessProfile BuildProfile()
    {
        var p = ScriptableObject.CreateInstance<PostProcessProfile>();
        p.hideFlags = HideFlags.DontSave;

        // ---- colour grading: the chosen variant's numbers, then the LUT
        cg = p.AddSettings<ColorGrading>();
        cg.enabled.Override(true);
        // THE MODE IS LDR ON PURPOSE, AND IT IS THE ONLY MODE THAT USES THE DELIVERED LUT. Read out of this
        // package's own ColorGrading.Render: externalLut is only read when the mode is External, and that
        // path needs 3D render textures plus compute shaders and is explicitly refused on OpenGLES3 - a
        // phone. The HDR path builds its own log LUT from these same parameters and never looks at a user
        // texture at all. Only the LDR path reads ldrLut, and it wants a strip whose width is the height
        // squared: 32 x 32 = 1024, which is exactly the file that was delivered.
        cg.gradingMode.Override(GradingMode.LowDefinitionRange);
        cg.tonemapper.Override(Tonemapper.None);   // LDR grading: ACES over an 8-bit input is not what the numbers were measured for
        // THE DAY GRADE AND THE NIGHT GRADE ARE TWO SETS OF NUMBERS, NOT ONE TUNED TWICE. 14 Dec 2026:
        // the day numbers below lift the black point (lift 0x5C3A2A at 0.16) and flatten the top (the
        // master curve ends at 0.862). That is right for a daylight frame and wrong for a night one:
        // seven times less scene light came out of it as a 23% darker picture, and a wall that no light
        // value could move. The night set has a real black point, a midtone that stays down, and a top
        // that stops short of white. Nothing in the day branch changed.
        // the exposure pull is a night number: by day the same -0.55 EV takes a third of a stop off a
        // sunlit street for no reason, which is one of the things that kept the day frames dark
        cg.postExposure.Override(FpsGame.DayLight ? 0f : -0.55f);
        if (FpsGame.DayLight)
        {
            // 14 Dec 2026: he looked at the day board and said it is not realistic - a sun, daylight and
            // sunlight reflection. The measured night variant was being used for noon: minus twelve
            // saturation, a warm-brown filter and a curve that flattened the top. A day grade keeps its
            // colour, keeps its contrast and lets the top of the frame be bright.
            cg.contrast.Override(10f);
            cg.colorFilter.Override(new Color(1.03f, 1.00f, 0.96f));
            cg.saturation.Override(8f);
            cg.temperature.Override(8f);
            cg.tint.Override(2f);
        }
        else
        {
            // 18 Dec 2026: 24 contrast over a near-black ambient is what turned the night into two
            // values - a white road and black buildings. And saturation 2 is why the frame measured
            // chroma 2.0 of 255: the map does carry colour (the brick texture's centre pixel is
            // RGBA(0.40,0.28,0.13)), the grade was taking it out. Both move, neither to an extreme.
            cg.contrast.Override(14f);
            cg.colorFilter.Override(new Color(1.00f, 0.98f, 0.95f));
            cg.saturation.Override(18f);
            cg.temperature.Override(4f);
            cg.tint.Override(2f);
        }
        // the channel mixer is a percentage here and 100 is neutral, so the variant's +7 / -4 / -3 are 107 / 96 / 97
        cg.mixerRedOutRedIn.Override(107f); cg.mixerRedOutGreenIn.Override(96f); cg.mixerRedOutBlueIn.Override(97f);
        cg.mixerGreenOutRedIn.Override(99f); cg.mixerGreenOutGreenIn.Override(102f); cg.mixerGreenOutBlueIn.Override(99f);
        cg.mixerBlueOutRedIn.Override(95f); cg.mixerBlueOutGreenIn.Override(102f); cg.mixerBlueOutBlueIn.Override(103f);
        // the three wheels. This package has no Shadows/Midtones/Highlights wheels; its three are Lift, Gamma
        // and Gain, which are the same three bands under the names it uses. The variant's slider (16, 18, 10)
        // has no field of its own either, so it is carried as how far each wheel is pulled off its neutral:
        // shadows lift off black, midtones and highlights off white.
        // night: a shadow colour near black instead of a lifted brown, a gentler midtone pull, and a
        // gain that stops short of white, so a lamp head is the brightest thing in the frame and not a
        // blown patch. The day values are the variant's own, untouched.
        Color sh = FpsGame.DayLight ? Hex(0x2A2A28) : Hex(0x120A06);
        Color mid = FpsGame.DayLight ? Hex(0x8A8070) : Hex(0x4A3C30);
        Color hi = FpsGame.DayLight ? Hex(0xFFF6E4) : Hex(0xFFD9A8);
        float shK = FpsGame.DayLight ? 0.06f : 0.05f;
        float midK = FpsGame.DayLight ? 0.10f : 0.10f;
        float hiK = FpsGame.DayLight ? 0.06f : 0.05f;
        cg.lift.Override(new Vector4(sh.r * shK, sh.g * shK, sh.b * shK, 0f));
        cg.gamma.Override(new Vector4(Mathf.Lerp(1f, mid.r, midK), Mathf.Lerp(1f, mid.g, midK), Mathf.Lerp(1f, mid.b, midK), 0f));
        cg.gain.Override(new Vector4(Mathf.Lerp(1f, hi.r, hiK), Mathf.Lerp(1f, hi.g, hiK), Mathf.Lerp(1f, hi.b, hiK), 0f));
        // the master curve: the variant's four points by day, and at night a black point at zero, a
        // midtone that stays down, and a top at 0.78 instead of clipping flat at 0.862
        var mc = FpsGame.DayLight
            // day: the top came down from 0.900 because 21.7% of the day frame sat above 200 - a
            // bleached street, not a sunlit one. night: the low end lifts and the mids rise so a
            // facade has a value between black and the road, which is what the frame was missing.
            ? new AnimationCurve(
                new Keyframe(0f, 0.020f), new Keyframe(0.12f, 0.100f),
                new Keyframe(0.50f, 0.460f), new Keyframe(1f, 0.840f))
            : new AnimationCurve(
                new Keyframe(0f, 0.012f), new Keyframe(0.10f, 0.075f),
                new Keyframe(0.45f, 0.400f), new Keyframe(1f, 0.840f));
        cg.masterCurve.Override(new Spline(mc, 0f, false, new Vector2(0f, 1f)));

        // ---- bloom: the lamps, not the sky
        bloom = p.AddSettings<Bloom>();
        bloom.enabled.Override(true);
        bloom.intensity.Override(0.55f);
        bloom.threshold.Override(0.95f);
        bloom.softKnee.Override(0f);
        bloom.diffusion.Override(0.70f);        // the spec's Scatter
        bloom.anamorphicRatio.Override(0f);
        bloom.color.Override(new Color(1f, 0.953f, 0.886f));   // #FFF3E2
        bloom.dirtIntensity.Override(0f);
        // THE HDR SETTING IS THE TIER OF THIS STACK, and it is set here because this is the one volume that
        // draws. 0 = no wide-range colour, no bloom, no grade (the cheap path); 1 = the fast bloom pyramid,
        // grade and vignette; 2 = the full bloom plus the occlusion pass. Tone mapping is the LDR grade's
        // own curve above, which is why there is no separate tonemapper to switch.
        bloom.fastMode.Override(NightFX.Tier < 2);

        // ---- vignette and grain, the two that cost nothing
        vig = p.AddSettings<Vignette>();
        vig.enabled.Override(true);
        vig.intensity.Override(0.38f);
        vig.smoothness.Override(0.42f);
        vig.roundness.Override(1f);
        vig.color.Override(new Color(0.0196f, 0.0275f, 0.0392f));   // #05070A

        // occlusion only on the top tier: the corners where a facade meets the pavement are what makes a
        // street look built rather than drawn, and it is the one effect that costs more than it looks
        var ao = p.AddSettings<AmbientOcclusion>();
        ao.enabled.Override(NightFX.Tier >= 2);
        ao.mode.Override(AmbientOcclusionMode.MultiScaleVolumetricObscurance);
        ao.intensity.Override(0.9f);
        ao.thicknessModifier.Override(1.2f);
        ao.ambientOnly.Override(false);

        grain = p.AddSettings<Grain>();
        grain.enabled.Override(true);
        grain.intensity.Override(0.15f);
        grain.size.Override(1.0f);
        grain.colored.Override(false);

        // the LUT last, because it is handed to the grading setting built above
        ApplyLut();

        // NO ambient occlusion, no screen-space reflections, no motion blur, no depth of field and no
        // contact shadows: the measurement puts them at 0.5 to 4 ms each and the frame is already 26 to
        // 45 ms. Occlusion is baked into the lightmaps and the vertex colour instead.
        return p;
    }

    // THE LUT, handed to the field this package actually reads. Not baked, not imported as a 3D texture, and
    // no editor step: ldrLut is a 2D strip and the delivered file is that strip.
    // A build machine that imports the strip at half size hands back a 512x16 table, and the post stack
    // refuses it: the LDR LUT path needs width == height squared. That refusal is silent - the grade just
    // stops colouring anything - so the strip is checked here and rebuilt slice by slice when it is wrong.
    // Every slice is a square block laid along the strip, so scaling each block on its own keeps the table
    // exact and never bleeds one slice into the next.
    static Texture2D FixLut(Texture2D src)
    {
        if (src == null) return null;
        int h = src.height;
        if (src.width == h * h) return src;
        int slices = Mathf.Max(1, src.width / h);
        int h2 = 32;
        var px = new Color32[h2 * h2 * slices];
        var all = src.GetPixels32();
        for (int s = 0; s < slices; s++)
            for (int y = 0; y < h2; y++)
                for (int x = 0; x < h2; x++)
                {
                    float u = (x + 0.5f) / h2 * h - 0.5f;
                    float v = (y + 0.5f) / h2 * h - 0.5f;
                    int x0 = Mathf.Clamp(Mathf.FloorToInt(u), 0, h - 1), x1 = Mathf.Clamp(x0 + 1, 0, h - 1);
                    int y0 = Mathf.Clamp(Mathf.FloorToInt(v), 0, h - 1), y1 = Mathf.Clamp(y0 + 1, 0, h - 1);
                    float fx = Mathf.Clamp01(u - x0), fy = Mathf.Clamp01(v - y0);
                    Color32 a = all[y0 * src.width + s * h + x0], b = all[y0 * src.width + s * h + x1];
                    Color32 c = all[y1 * src.width + s * h + x0], d = all[y1 * src.width + s * h + x1];
                    Color32 m = Color32.Lerp(Color32.Lerp(a, b, fx), Color32.Lerp(c, d, fx), fy);
                    px[y * h2 * slices + s * h2 + x] = m;
                }
        var fixedLut = new Texture2D(h2 * h2, h2, TextureFormat.RGBA32, false, true);
        fixedLut.SetPixels32(px);
        fixedLut.Apply(false);
        Debug.Log("METROGRADE: LUT rebuilt " + src.width + "x" + src.height + " -> " + fixedLut.width + "x" + fixedLut.height
                  + " (width==height^2 " + (fixedLut.width == fixedLut.height * fixedLut.height) + ")");
        return fixedLut;
    }

    static void ApplyLut()
    {
        lut = FixLut(Resources.Load<Texture2D>("Grade/BLACKOUT_LUT_MetroDarkWarmLean_32"));
        if (lut == null) { LutNote = "LUT png missing from Resources/Grade"; return; }
        lut.wrapMode = TextureWrapMode.Clamp;
        lut.filterMode = FilterMode.Bilinear;
        cg.ldrLut.Override(lut);
        // the LUT is a whole-frame colour map: at full strength it decides the picture and the curve
        // above cannot be felt. 1.0 by day; at night it is a warm lean at 0.45 and the night curve sets
        // the picture.
        // 15 Dec 2026: the LUT is where the colour in this frame comes from. At 0.35 the whole capture
        // came out neutral grey - the surfaces are grey textures and the grade without the LUT adds no
        // colour of its own - so it goes back to nearly full strength and the walls' own palette tints
        // ride on top of it.
        // TEST: the LUT off entirely. The walls carry a tinted texture and the frame still measures
        // neutral, and the LUT is the only thing between the lit surfaces and the screen, so this run
        // answers whether the table is what is pulling the colour out.
        // WHAT THE TABLE ACTUALLY DOES, MEASURED ON THE ONE THAT LOADED. 18 Dec 2026: a LUT that costs the
        // frame 60% of its light is a dimmer, not a grade, and the same PNG can become a dark table through
        // its import settings alone (GradeImport pins sRGB off, uncompressed, no mips, clamp, bilinear).
        // So the table is read here and the contribution follows what it is: a lifting table keeps its
        // strength, a dark one is held back instead of the picture going out, and the log carries the
        // number either way.
        float lutMean = LutMean(lut);
        float contrib = 0.85f;
        if (lutMean > 0f && lutMean < 0.25f)
        {
            contrib = 0.45f;
            Debug.LogWarning("METROGRADE: the LUT loaded dark (mean " + lutMean.ToString("F3")
                             + "), contribution held at " + contrib + " - check the import (GradeImport)");
        }
        cg.ldrLutContribution.Override(contrib);
        LutNote = "lut MetroDarkWarmLean " + lut.width + "x" + lut.height + " -> ldrLut, width==height^2 "
                + (lut.width == lut.height * lut.height) + ", table mean " + lutMean.ToString("F3")
                + ", contribution " + contrib;
    }

    // the mean of the table as it was imported: what it does to the frame, before the contribution decides
    // how much of it lands. 0 means it could not be read, and nothing is decided from that.
    static float LutMean(Texture2D t)
    {
        if (t == null) return 0f;
        try
        {
            var px = t.GetPixels32();
            if (px == null || px.Length == 0) return 0f;
            double sum = 0; int n = 0;
            for (int i = 0; i < px.Length; i += 8)
            {
                sum += (px[i].r + px[i].g + px[i].b) / 3.0;
                n++;
            }
            return n > 0 ? (float)(sum / n / 255.0) : 0f;
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("METROGRADE: the LUT is not readable (" + e.GetType().Name + "), no table check");
            return 0f;
        }
    }
#endif
}
