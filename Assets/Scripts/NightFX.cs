using UnityEngine;
#if UNITY_POST_PROCESSING_STACK_V2
using UnityEngine.Rendering.PostProcessing;
#endif

// The night look for the game camera: bloom, vignette, a cold ACES grade and light grain, built at
// runtime because this game makes its camera in code rather than in the scene, so an editor-time
// attachment would have nothing to attach to. The whole body is compiled only when the Post
// Processing package is present, so a project without it still builds and still plays.
public static class NightFX
{
    public static bool Active { get; private set; }

    public static void Attach(GameObject camGo)
    {
#if UNITY_POST_PROCESSING_STACK_V2
        if (camGo == null) return;
        var cam = camGo.GetComponent<Camera>();
        if (cam == null) return;

        var layer = camGo.GetComponent<PostProcessLayer>();
        if (layer == null) layer = camGo.AddComponent<PostProcessLayer>();
        layer.volumeTrigger = cam.transform;
        layer.volumeLayer = ~0;                     // no custom layer needed, so nothing to set up in TagManager
        // SMAA instead of FXAA: it costs more but it is the single biggest edge win on a phone screen,
        // and the jaggies are what makes this look cheap. The sub-object is created here because a
        // layer added from script does not come with one.
        layer.antialiasingMode = PostProcessLayer.Antialiasing.SubpixelMorphologicalAntialiasing;
        if (layer.subpixelMorphologicalAntialiasing == null)
            layer.subpixelMorphologicalAntialiasing = new SubpixelMorphologicalAntialiasing();
        layer.subpixelMorphologicalAntialiasing.quality = SubpixelMorphologicalAntialiasing.Quality.High;
        layer.dithering = true;
        layer.stopNaNPropagation = false;
        // a script-created layer has no resource asset of its own, so it is loaded from Resources where
        // the build step copies the one that ships with the package
        var res = Resources.Load<PostProcessResources>("PostProcessResources");
        if (res != null) layer.Init(res);
        else Debug.LogWarning("GFX: PostFX resources missing, bloom will not render");

        var go = new GameObject("NightFX Volume");
        go.transform.SetParent(cam.transform, false);
        var vol = go.AddComponent<PostProcessVolume>();
        vol.isGlobal = true;
        vol.priority = 10f;
        vol.weight = 1f;
        vol.sharedProfile = BuildProfile();

        Active = true;
        Debug.Log("GFX: PostFX v2 attached (bloom 1.6, vignette 0.42, ACES grade, grain 0.22)");
#else
        Active = false;
        Debug.LogWarning("GFX: Post Processing package not present, the night grade is off and the game's own PostFX stays on");
#endif
    }

#if UNITY_POST_PROCESSING_STACK_V2
    static PostProcessProfile BuildProfile()
    {
        var p = ScriptableObject.CreateInstance<PostProcessProfile>();
        p.hideFlags = HideFlags.DontSave;

        // ---- Bloom: this is a night scene, so it carries the look
        var bloom = p.AddSettings<Bloom>();
        bloom.enabled.Override(true);
        bloom.intensity.Override(1.6f);
        bloom.threshold.Override(1f);
        bloom.softKnee.Override(0.6f);
        bloom.diffusion.Override(7.5f);
        bloom.anamorphic.Override(0f);
        bloom.color.Override(new Color(1f, 0.97f, 0.92f));
        bloom.dirtIntensity.Override(0f);

        // ---- Vignette
        var vig = p.AddSettings<Vignette>();
        vig.enabled.Override(true);
        vig.intensity.Override(0.42f);
        vig.smoothness.Override(0.45f);
        vig.roundness.Override(1f);
        vig.color.Override(Color.black);

        // ---- Cold night grade
        var cg = p.AddSettings<ColorGrading>();
        cg.enabled.Override(true);
        cg.gradingMode.Override(GradingMode.HighDefinition);
        cg.tonemapper.Override(Tonemapper.ACES);
        cg.postexposure.Override(0f);
        cg.contrast.Override(8f);
        cg.saturation.Override(-10f);
        cg.temperature.Override(-12f);
        cg.tint.Override(4f);
        cg.colorFilter.Override(new Color(0.92f, 0.97f, 1.06f));
        cg.lift.Override(new Vector4(0.98f, 1f, 1.05f, 0f));
        cg.gain.Override(new Vector4(1.04f, 1f, 0.96f, 0f));

        // ---- Very light grain
        var grain = p.AddSettings<Grain>();
        grain.enabled.Override(true);
        grain.intensity.Override(0.22f);
        grain.size.Override(1.2f);
        grain.colored.Override(false);

        return p;
    }
#endif
}
