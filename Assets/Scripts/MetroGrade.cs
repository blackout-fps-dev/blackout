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

#if UNITY_POST_PROCESSING_STACK_V2
    static PostProcessVolume vol;
    static PostProcessLayer layer;
    static PostProcessProfile profile;
    static ColorGrading cg;
    static Bloom bloom;
    static Vignette vig;
    static Grain grain;
    static Texture2D lut;
#endif

    public static string Report = "not applied";
    public static string LutNote = "-";
    // OUTSIDE THE #if ON PURPOSE. The editor assembly does not define the post-processing symbol, so a
    // field declared inside that block cannot be seen from the capture script - which is what stopped run
    // 185 compiling. The switch lives out here and the post code reads it from inside.
    public static bool LutOn = true;
    // CONTRAST IS THE NEXT SUSPECT, AND IT IS ONE NUMBER. Everything else in this grade is a modest
    // adjustment; 16 is not. The capture sets it flat for one frame and the frame says whether the colour
    // was being crushed into the midtones by it.
    static float contrastWanted = -999f;
    public static void SetContrast(float v) { contrastWanted = v; ApplyContrastNow(); }
    // THE THREE WHEELS ARE THE LAST BIG SUSPECT. A lift of a warm colour is added to every pixel including
    // the blacks, which is exactly what turns a coloured surface into a brown-grey one. Neutral wheels for
    // one frame, nothing else touched.
    static bool wheelsNeutral;
    public static void SetWheelsNeutral(bool on) { wheelsNeutral = on; ApplyWheelsNow(); }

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

        // ambient: three colours, no skybox contribution. The reference is nearly monochrome and the
        // colour comes from the grade, so the ambient is a cold blue-grey and nothing warmer.
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = Hex(0x24333F);
        RenderSettings.ambientEquatorColor = Hex(0x182430);
        RenderSettings.ambientGroundColor = Hex(0x0A0E12);
        RenderSettings.ambientIntensity = 1f;
        // reflections from a dark environment: a wet road under a black sky is a dim reflection, not a
        // bright one. The cubemap is made here rather than shipped, because the look only needs a colour.
        RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Custom;
        RenderSettings.customReflectionTexture = DarkCube();
        RenderSettings.reflectionIntensity = 0.30f;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = Hex(0x2C4450);
        RenderSettings.fogDensity = indoor ? FogIndoor : FogStreet;
        // four realtime lights per object is the cap the measurement allows on this phone
        QualitySettings.pixelLightCount = 4;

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
            l.intensity = 0.10f;
            l.color = Hex(0x6E8FA8);
            l.shadows = LightShadows.Soft;
            l.shadowResolution = LightShadowResolution.Medium;
            l.transform.position = new Vector3(l.transform.position.x, 40f, l.transform.position.z);
        }

        // the practical lamps: warm sodium points, and the emissive on the lamp itself is what the bloom
        // lifts. One shadow caster per group, because a shadow from every lamp is what the phone cannot pay.
        int lamps = 0, shadowed = 0;
        var warm = Hex(0xFFC98A);
        foreach (var l in Object.FindObjectsOfType<Light>())
        {
            if (l == null || l.type != LightType.Point) continue;
            lamps++;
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
        int shafts = BuildShafts();

#if UNITY_POST_PROCESSING_STACK_V2
        BuildStack(camGo);
        Report = "environment on, " + lamps + " lamps (" + shadowed + " casting), " + shafts + " shafts, stack "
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
        RenderSettings.fogDensity = on ? FogIndoor : FogStreet;
    }

    // ---- the post half -----------------------------------------------------------------------------
#if UNITY_POST_PROCESSING_STACK_V2
    static void BuildStack(GameObject camGo)
    {
        layer = camGo.GetComponent<PostProcessLayer>();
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
        cg.postExposure.Override(-0.55f);
        cg.contrast.Override(16f);
        cg.colorFilter.Override(new Color(1.02f, 0.97f, 0.90f));
        cg.saturation.Override(-12f);
        cg.temperature.Override(6f);
        cg.tint.Override(3f);
        // the channel mixer is a percentage here and 100 is neutral, so the variant's +7 / -4 / -3 are 107 / 96 / 97
        cg.mixerRedOutRedIn.Override(107f); cg.mixerRedOutGreenIn.Override(96f); cg.mixerRedOutBlueIn.Override(97f);
        cg.mixerGreenOutRedIn.Override(99f); cg.mixerGreenOutGreenIn.Override(102f); cg.mixerGreenOutBlueIn.Override(99f);
        cg.mixerBlueOutRedIn.Override(95f); cg.mixerBlueOutGreenIn.Override(102f); cg.mixerBlueOutBlueIn.Override(103f);
        // the three wheels. This package has no Shadows/Midtones/Highlights wheels; its three are Lift, Gamma
        // and Gain, which are the same three bands under the names it uses. The variant's slider (16, 18, 10)
        // has no field of its own either, so it is carried as how far each wheel is pulled off its neutral:
        // shadows lift off black, midtones and highlights off white.
        Color sh = Hex(0x5C3A2A), mid = Hex(0x8A6A50), hi = Hex(0xFFE2C0);
        cg.lift.Override(new Vector4(sh.r * 0.16f, sh.g * 0.16f, sh.b * 0.16f, 0f));
        cg.gamma.Override(new Vector4(Mathf.Lerp(1f, mid.r, 0.18f), Mathf.Lerp(1f, mid.g, 0.18f), Mathf.Lerp(1f, mid.b, 0.18f), 0f));
        cg.gain.Override(new Vector4(Mathf.Lerp(1f, hi.r, 0.10f), Mathf.Lerp(1f, hi.g, 0.10f), Mathf.Lerp(1f, hi.b, 0.10f), 0f));
        // the master curve, the variant's four points
        var mc = new AnimationCurve(
            new Keyframe(0f, 0.014f), new Keyframe(0.12f, 0.088f),
            new Keyframe(0.50f, 0.482f), new Keyframe(1f, 0.862f));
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

        // ---- vignette and grain, the two that cost nothing
        vig = p.AddSettings<Vignette>();
        vig.enabled.Override(true);
        vig.intensity.Override(0.38f);
        vig.smoothness.Override(0.42f);
        vig.roundness.Override(1f);
        vig.color.Override(new Color(0.0196f, 0.0275f, 0.0392f));   // #05070A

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

    static void ApplyWheelsNow()
    {
        if (cg == null || !wheelsNeutral) return;
        cg.lift.Override(Vector4.zero);
        cg.gamma.Override(new Vector4(1f, 1f, 1f, 0f));
        cg.gain.Override(new Vector4(1f, 1f, 1f, 0f));
        LutNote = "wheels neutral";
    }

    static void ApplyContrastNow()
    {
        if (cg != null && contrastWanted > -900f) { cg.contrast.Override(contrastWanted); LutNote = "contrast " + contrastWanted.ToString("F1"); }
    }

    // THE CAPTURE NEEDS TO SEE THE MAP WITHOUT THE GRADE AND WITH A GENTLER ONE. The LUT at full
    // contribution maps red, green and blue to the same warm grey - measured, not guessed - so three frames
    // are shot from the same camera: the grade as it is, the LUT off entirely, and the same warm lean at a
    // third of its strength so the mood survives and the hue survives with it. Nothing is deleted: this
    // takes a contribution and a saturation, and the look stays a setting.
    // THE WHOLE POST STACK, OFF FOR ONE FRAME. The map carries real tints - a third of its vertices are
    // strongly coloured at draw time - and the frame shows none of them, so the question is whether the
    // post stack is eating the colour or whether the colour never reaches the pixel. This switches the
    // whole layer off rather than the LUT, which is the only way to tell those two apart.
    public static void SetPost(bool on)
    {
        if (layer == null) { Report = "post toggle: no layer"; return; }
        layer.enabled = on;
        LutNote = "post " + (on ? "on" : "off");
    }

    public static void SetGrade(float lutContribution, float saturation)
    {
        if (cg == null) { Report = "grade override: no ColorGrading"; return; }
        // (stub in the #else below keeps the capture compiling without the post stack)
        cg.ldrLutContribution.Override(lutContribution);
        cg.saturation.Override(saturation);
        LutNote = "override lut contribution " + lutContribution.ToString("F2") + " saturation " + saturation.ToString("F1");
    }

    // THE LUT, handed to the field this package actually reads. Not baked, not imported as a 3D texture, and
    // no editor step: ldrLut is a 2D strip and the delivered file is that strip.
    static void ApplyLut()
    {
        // THE LUT CAN BE LEFT OFF ENTIRELY, WHICH IS NOT THE SAME AS SETTING ITS CONTRIBUTION TO ZERO.
        // Turning the contribution to zero changed nothing measurable, so either this package ignores it or
        // it is applied somewhere the parameter does not reach. This switch does not hand the texture to the
        // field at all, which is the only version of "off" that cannot be argued with.
        if (!LutOn) { LutNote = "lut left off (not handed to ldrLut)"; return; }
        lut = Resources.Load<Texture2D>("Grade/BLACKOUT_LUT_MetroDarkWarmLean_32");
        if (lut == null) { LutNote = "LUT png missing from Resources/Grade"; return; }
        lut.wrapMode = TextureWrapMode.Clamp;
        lut.filterMode = FilterMode.Bilinear;
        cg.ldrLut.Override(lut);
        cg.ldrLutContribution.Override(1.0f);
        LutNote = "lut MetroDarkWarmLean " + lut.width + "x" + lut.height + " -> ldrLut, width==height^2 "
                + (lut.width == lut.height * lut.height) + ", contribution 1.0";
    }
#else
    // NO POST STACK, NO GRADE TO OVERRIDE. The capture calls this either way, so the stub keeps it
    // compiling on a build without the package instead of taking the whole capture down with it.
    public static void SetGrade(float lutContribution, float saturation) { }
    public static void SetPost(bool on) { }
    static void ApplyWheelsNow()
    {
        if (cg == null || !wheelsNeutral) return;
        cg.lift.Override(Vector4.zero);
        cg.gamma.Override(new Vector4(1f, 1f, 1f, 0f));
        cg.gain.Override(new Vector4(1f, 1f, 1f, 0f));
        LutNote = "wheels neutral";
    }

    static void ApplyContrastNow() { }
    static void ApplyWheelsNow() { }
#endif
}
