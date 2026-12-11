using System.Reflection;
using UnityEngine;
#if UNITY_POST_PROCESSING_STACK_V2
using UnityEngine.Rendering.PostProcessing;
#endif

// THE BF3 OPERATION METRO GRADE, from the measured reference rather than from taste. Every number here is
// the one in Assets/Resources/Grade/BLACKOUT_BF3Metro_Grade.md, which was read off the reference frames.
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
        // dithering: this package exposes it on the layer, and the teal gradient bands on 8-bit without it
        Dithering(layer);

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

        // ---- colour grading: the measured numbers, then the LUT
        cg = p.AddSettings<ColorGrading>();
        cg.enabled.Override(true);
        cg.tonemapper.Override(Tonemapper.ACES);
        cg.postExposure.Override(-0.35f);
        cg.contrast.Override(14f);
        cg.colorFilter.Override(new Color(0.90f, 0.99f, 1.00f));
        cg.saturation.Override(-16f);
        cg.temperature.Override(-14f);
        cg.tint.Override(5f);
        // the fields below are the ones this package version keeps non-public, so they go in by name and
        // the report says which of them actually took. A missing name is a value that did not land, not a
        // build that does not start.
        LutNote = "";
        SetEnum(cg, "gradingMode", "HighDefinitionRange");
        SetFloat(cg, "mixerRedOutRedIn", 4f); SetFloat(cg, "mixerRedOutGreenIn", -3f); SetFloat(cg, "mixerRedOutBlueIn", -1f);
        SetFloat(cg, "mixerGreenOutRedIn", -2f); SetFloat(cg, "mixerGreenOutGreenIn", 3f); SetFloat(cg, "mixerGreenOutBlueIn", -1f);
        SetFloat(cg, "mixerBlueOutRedIn", -4f); SetFloat(cg, "mixerBlueOutGreenIn", 2f); SetFloat(cg, "mixerBlueOutBlueIn", 4f);
        SetWheel(cg, "shadows", Hex(0x7FC8EA), 22f);
        SetWheel(cg, "midtones", Hex(0xA9DCEC), 18f);
        SetWheel(cg, "highlights", Hex(0xF4EFE2), 8f);
        SetCurve(cg, "masterCurve", new[] { new Vector2(0f, 0.020f), new Vector2(0.12f, 0.100f), new Vector2(0.50f, 0.505f), new Vector2(1f, 0.880f) });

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

    // the LUT the spec asks for is baked into the profile by the inspector, and that bake does not exist
    // outside the editor. The delivered strip is exactly the layout this package samples, so it is handed
    // over directly; which field took it is written into LutNote and printed with the rest.
    static void ApplyLut()
    {
        lut = Resources.Load<Texture2D>("Grade/BLACKOUT_LUT_BF3Metro_32");
        if (lut == null) { LutNote = "LUT png missing from Resources/Grade"; return; }
        lut.wrapMode = TextureWrapMode.Clamp;
        lut.filterMode = FilterMode.Bilinear;
        bool a = SetTexture(cg, "ldrLut", lut);
        bool b = SetTexture(cg, "hdrLut", lut);
        bool c = SetTexture(cg, "externalLut", lut);
        LutNote = "lut " + lut.width + "x" + lut.height + " ldr=" + a + " hdr=" + b + " external=" + c;
    }
#endif

    // ---- reflection helpers: names this package version may or may not expose ----------------------
    static void SetFloat(object o, string name, float v)
    {
#if UNITY_POST_PROCESSING_STACK_V2
        var f = o.GetType().GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (f == null) { LutNote += " no " + name + ";"; return; }
        var p = f.GetValue(o);
        var val = p != null ? p.GetType().GetProperty("value") : null;
        if (val != null && val.CanWrite) { val.SetValue(p, v); LutNote += " " + name + " ok;"; }
        else LutNote += " " + name + " !;";
#endif
    }

    static void SetEnum(object o, string name, string valueName)
    {
#if UNITY_POST_PROCESSING_STACK_V2
        var f = o.GetType().GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (f == null) { LutNote += " no " + name + ";"; return; }
        var p = f.GetValue(o);
        if (p == null) { LutNote += " " + name + " null;"; return; }
        var vf = p.GetType().GetField("value", BindingFlags.Public | BindingFlags.Instance);
        if (vf == null) { LutNote += " " + name + " !;"; return; }
        var et = vf.FieldType;
        if (!et.IsEnum) { LutNote += " " + name + " notenum;"; return; }
        try { vf.SetValue(p, System.Enum.Parse(et, valueName)); LutNote += " " + name + " " + valueName + ";"; }
        catch { LutNote += " " + name + " novalue;"; }
#endif
    }

    static void SetWheel(object o, string name, Color c, float gain)
    {
#if UNITY_POST_PROCESSING_STACK_V2
        var f = o.GetType().GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (f == null) { LutNote += " no " + name + ";"; return; }
        var p = f.GetValue(o);
        if (p == null) { LutNote += " " + name + " null;"; return; }
        var vf = p.GetType().GetField("value", BindingFlags.Public | BindingFlags.Instance);
        if (vf == null) { LutNote += " " + name + " !;"; return; }
        // the wheel's colour in xyz and its slider as a fraction in w: this package has no per-wheel slider,
        // so 22 / 18 / 8 are carried as 0.22 / 0.18 / 0.08 of full lift
        vf.SetValue(p, new Vector4(c.r, c.g, c.b, gain / 100f));
        LutNote += " " + name + " " + gain.ToString("0") + "%;";
#endif
    }

    static void SetCurve(object o, string name, Vector2[] pts)
    {
#if UNITY_POST_PROCESSING_STACK_V2
        var f = o.GetType().GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (f == null) { LutNote += " no " + name + ";"; return; }
        var p = f.GetValue(o);
        if (p == null) { LutNote += " " + name + " null;"; return; }
        var vf = p.GetType().GetField("value", BindingFlags.Public | BindingFlags.Instance);
        if (vf == null) { LutNote += " " + name + " !;"; return; }
        var curve = new AnimationCurve();
        for (int i = 0; i < pts.Length; i++) curve.AddKey(new Keyframe(pts[i].x, pts[i].y));
        var tex = new Texture2D(256, 1, TextureFormat.RGBAFloat, false, true);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        var px = new Color[256];
        for (int i = 0; i < 256; i++) { float v = curve.Evaluate(i / 255f); px[i] = new Color(v, v, v, 1f); }
        tex.SetPixels(px); tex.Apply();
        try
        {
            // this package stores the curve as its own TextureCurve, which needs the same constructor the
            // inspector uses: the curve, its length, and whether it loops
            var t = vf.FieldType;
            var ctor = t.GetConstructor(new[] { typeof(AnimationCurve), typeof(int), typeof(bool), typeof(Vector2) });
            if (ctor != null) { vf.SetValue(p, ctor.Invoke(new object[] { curve, 256, false, Vector2.zero })); LutNote += " " + name + " ok;"; }
            else if (vf.FieldType == typeof(Texture2D)) { vf.SetValue(p, tex); LutNote += " " + name + " tex;"; }
            else LutNote += " " + name + " notexturecurve;";
        }
        catch { LutNote += " " + name + " throw;"; }
#endif
    }

    static bool SetTexture(object o, string name, Texture t)
    {
#if UNITY_POST_PROCESSING_STACK_V2
        var f = o.GetType().GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (f == null) return false;
        var p = f.GetValue(o);
        if (p == null) return false;
        var vf = p.GetType().GetField("value", BindingFlags.Public | BindingFlags.Instance);
        if (vf == null) return false;
        vf.SetValue(p, t);
        return true;
#else
        return false;
#endif
    }

    static void Dithering(object layer)
    {
#if UNITY_POST_PROCESSING_STACK_V2
        var t = layer.GetType();
        var f = t.GetField("dithering", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (f == null) { LutNote += " dithering NOFIELD;"; return; }
        try { f.SetValue(layer, true); LutNote += " dithering on;"; }
        catch { LutNote += " dithering throw;"; }
#endif
    }
}
