using UnityEngine;
#if UNITY_POST_PROCESSING_STACK_V2
using UnityEngine.Rendering.PostProcessing;
#endif

// The night look for the game camera: bloom, ambient occlusion, vignette, a cold ACES grade and light
// grain, all built at runtime because this game makes its camera in code rather than in a scene.
//
// Three tiers, because he asked for quality settings that can turn the heavy parts off on a phone:
//   0 off     - the layer stays attached but the volume is disabled, so nothing but the game's own pass
//   1 medium  - bloom, grade, vignette, FXAA, no occlusion, short shadows
//   2 high    - the lot: multi-scale occlusion, SMAA, bloom, grade, grain, long shadows
// The A/B switch in the pause menu flips 2 <-> 0 without touching anything else, which is how a
// before/after pair can be taken from one camera without moving it.
public static class NightFX
{
    public static bool Active { get; private set; }
    public static int Tier { get; private set; }

    static bool abOff;

    // what the rest of the game reads: is the stack actually drawing this frame
    public static bool EffectiveOn { get { return Active && !abOff && Tier > 0; } }
    public static bool ABOff { get { return abOff; } }

#if UNITY_POST_PROCESSING_STACK_V2
    static PostProcessLayer layer;
    static PostProcessVolume vol;
    static PostProcessProfile profile;
    static Bloom bloom;
    static AmbientOcclusion ao;
    static Vignette vig;
    static ColorGrading cg;
    static Grain grain;
#endif

    public static void Attach(GameObject camGo)
    {
#if UNITY_POST_PROCESSING_STACK_V2
        if (camGo == null) return;
        var cam = camGo.GetComponent<Camera>();
        if (cam == null) return;

        layer = camGo.GetComponent<PostProcessLayer>();
        if (layer == null) layer = camGo.AddComponent<PostProcessLayer>();
        layer.volumeTrigger = cam.transform;
        layer.volumeLayer = ~0;                 // one global volume, so no custom layer to set up in TagManager
        if (layer.subpixelMorphologicalAntialiasing == null)
            layer.subpixelMorphologicalAntialiasing = new SubpixelMorphologicalAntialiasing();
        layer.subpixelMorphologicalAntialiasing.quality = SubpixelMorphologicalAntialiasing.Quality.High;
        layer.stopNaNPropagation = false;
        // a script-created layer has no resource asset of its own, so it loads the one the build step
        // copies out of the package into Resources. Without it the layer cannot render and would only
        // throw every frame, so the whole stack stays off instead and the log says why.
        var res = Resources.Load<PostProcessResources>("PostProcessResources");
        if (res == null)
        {
            Debug.LogWarning("GFX: PostFX resources missing from Resources, the stack stays off");
            Object.Destroy(layer);
            layer = null; vol = null;
            Active = false;
            return;
        }
        layer.Init(res);

        var go = new GameObject("NightFX Volume");
        go.transform.SetParent(cam.transform, false);
        vol = go.AddComponent<PostProcessVolume>();
        vol.isGlobal = true;
        vol.priority = 10f;
        vol.weight = 1f;
        profile = BuildProfile();
        vol.sharedProfile = profile;

        Active = true;
        SetTier(2);
        Debug.Log("GFX: post stack attached (bloom, occlusion, ACES grade, vignette, grain, SMAA)");
#else
        Active = false;
        Debug.LogWarning("GFX: Post Processing package not present, the game's own PostFX pass stays on");
#endif
    }

    public static void SetTier(int tier)
    {
        Tier = Mathf.Clamp(tier, 0, 2);
        Apply();
    }

    // the pause-menu switch: same camera, same frame, the stack on or off
    public static void ToggleAB()
    {
        abOff = !abOff;
        Apply();
        Debug.Log("GFX: A/B " + (abOff ? "stack OFF" : "stack ON") + " tier=" + Tier);
    }

    static void Apply()
    {
#if UNITY_POST_PROCESSING_STACK_V2
        if (layer == null || vol == null) return;
        bool on = EffectiveOn;
        vol.enabled = on;
        // antialiasing belongs to the layer, not to the volume, so it is switched here
        layer.antialiasingMode = !on ? PostProcessLayer.Antialiasing.None
            : Tier >= 2 ? PostProcessLayer.Antialiasing.SubpixelMorphologicalAntialiasing
                        : PostProcessLayer.Antialiasing.FastApproximateAntialiasing;
        if (bloom != null)
        {
            bloom.enabled.Override(on);
            // the bloom is the expensive part of the stack, so its cost is the tier's. This package
            // (post processing 3.4) has no resolution or iteration count on Bloom: the cheap path is
            // its fast mode, which is the half-resolution pyramid, and the full path is the wide one.
            bloom.fastMode.Override(Tier < 2);
        }
        if (cg != null)
        {
            cg.enabled.Override(on);
            // one grade, two maps: the cold night numbers are wrong in daylight, where the same ACES
            // curve with a neutral white balance and a little more contrast is what a lit street wants
            if (FpsGame.DayLight)
            {
                cg.temperature.Override(2f); cg.tint.Override(0f);
                cg.saturation.Override(6f); cg.contrast.Override(14f);
                cg.postExposure.Override(0.05f);
            }
            else
            {
                cg.temperature.Override(-10f); cg.tint.Override(3f);
                cg.saturation.Override(-8f); cg.contrast.Override(10f);
                cg.postExposure.Override(0.15f);
            }
        }
        if (vig != null) vig.enabled.Override(on);
        if (grain != null) grain.enabled.Override(on && Tier >= 2);
        if (ao != null) ao.enabled.Override(on && Tier >= 2);
        Debug.Log("GFX: stack " + (on ? "on" : "off") + " tier=" + Tier
            + " ao=" + (ao != null && ao.enabled.value)
            + " aa=" + layer.antialiasingMode);
#endif
    }

#if UNITY_POST_PROCESSING_STACK_V2
    static PostProcessProfile BuildProfile()
    {
        var p = ScriptableObject.CreateInstance<PostProcessProfile>();
        p.hideFlags = HideFlags.DontSave;

        // ---- Bloom: a night street is mostly small bright lights, and this is what carries them
        bloom = p.AddSettings<Bloom>();
        bloom.enabled.Override(true);
        bloom.intensity.Override(1.35f);
        bloom.threshold.Override(0.95f);
        bloom.softKnee.Override(0.6f);
        bloom.diffusion.Override(7.5f);
        bloom.anamorphicRatio.Override(0f);
        bloom.color.Override(new Color(1f, 0.97f, 0.92f));
        bloom.dirtIntensity.Override(0f);

        // ---- Ambient occlusion: the corners where the facade meets the pavement and the shutters
        // meet the wall are what make a flat-shaded street read as solid
        ao = p.AddSettings<AmbientOcclusion>();
        ao.enabled.Override(true);
        ao.mode.Override(AmbientOcclusionMode.MultiScaleVolumetricObscurance);
        ao.intensity.Override(1.1f);
        ao.thicknessModifier.Override(1.4f);
        ao.color.Override(new Color(0.04f, 0.05f, 0.07f));
        ao.ambientOnly.Override(false);

        // ---- Vignette
        vig = p.AddSettings<Vignette>();
        vig.enabled.Override(true);
        vig.intensity.Override(0.38f);
        vig.smoothness.Override(0.45f);
        vig.roundness.Override(1f);
        vig.color.Override(Color.black);

        // ---- Cold night grade, ACES so the highlights roll off instead of clipping to white
        cg = p.AddSettings<ColorGrading>();
        cg.enabled.Override(true);
        cg.tonemapper.Override(Tonemapper.ACES);
        cg.postExposure.Override(0.15f);
        cg.contrast.Override(10f);
        cg.saturation.Override(-8f);
        cg.temperature.Override(-10f);
        cg.tint.Override(3f);
        cg.colorFilter.Override(new Color(0.93f, 0.97f, 1.05f));

        // ---- Very light grain, high tier only: it hides the banding a dark sky shows on a phone
        grain = p.AddSettings<Grain>();
        grain.enabled.Override(true);
        grain.intensity.Override(0.18f);
        grain.size.Override(1.2f);
        grain.colored.Override(false);

        return p;
    }
#endif
}
