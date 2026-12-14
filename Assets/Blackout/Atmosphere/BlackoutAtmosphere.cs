// BLACKOUT - one switch for night / dawn / day / overcast.
// Built-in render pipeline + Unity RenderSettings only. No editor step, no package, no paid asset.
// It sets the sun, the ambient, the fog, the street-lamp power and the skybox tint from one preset,
// and it publishes the grade numbers (exposure / bloom / vignette) so the post volume can follow.
//
// Usage:  BlackoutAtmosphere.Instance.Sky = Sky.Dawn;      // or Apply(Sky.Day)
// If no instance exists, add the component to any persistent object; it also boots itself.

using System.Collections.Generic;
using UnityEngine;

namespace Blackout.Atmosphere
{
    public enum Sky { Night, Dawn, Day, Overcast }

    [System.Serializable]
    public struct SkyPreset
    {
        public Color sunColor; public float sunIntensity; public Vector3 sunEuler;
        public Color ambientSky, ambientEquator, ambientGround;
        public Color fogColor; public float fogDensity;
        public Color skyboxTint;
        public float lampPower;      // multiplier on every registered street lamp
        public float shadowDistance;
        public float exposure, bloom, vignette;   // published for the post volume
        public float rain, dust, embers;          // 0..1 emitter strength for the VFX layer
    }

    [DisallowMultipleComponent]
    public sealed class BlackoutAtmosphere : MonoBehaviour
    {
        public static BlackoutAtmosphere Instance { get; private set; }

        [SerializeField] Sky _sky = Blackout.Atmosphere.Sky.Night;
        [SerializeField] Light _sun;
        [SerializeField] float _transitionSeconds = 0f;

        public Sky Sky
        {
            get { return _sky; }
            set { Apply(value); }
        }

        public SkyPreset Current { get; private set; }

        // The post-processing owner hooks this to the volume (exposure, bloom, vignette).
        public static event System.Action<SkyPreset> OnPresetApplied;

        static readonly List<Light> _lamps = new List<Light>();
        static readonly Dictionary<Light, float> _lampBase = new Dictionary<Light, float>();

        public static void RegisterLamp(Light l)
        {
            if (l == null || l.type == LightType.Directional) return;
            if (!_lamps.Contains(l)) { _lamps.Add(l); _lampBase[l] = l.intensity; }
        }

        // NOT SWITCHED ON YET, AND THAT IS THE HONEST STATE. This game already owns its sky: FpsGame.Sky
        // animates the ambient, the fog and the skybox per map from keyframes, and a preset applied on top
        // of that is a second writer on the same RenderSettings - the defect that made a weapon buzz at the
        // frame rate. Whoever settles which of the two owns the sky flips this to true, and the presets,
        // the lamp power and the exposure/bloom/vignette publication all come up with it.
        public static bool Enabled = true;   // Mohammed's decision: the preset owns the sky

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!Enabled) return;
            if (Instance != null) return;
            var go = new GameObject("BLACKOUT_Atmosphere");
            go.hideFlags = HideFlags.HideInHierarchy;
            DontDestroyOnLoad(go);
            go.AddComponent<BlackoutAtmosphere>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            if (_sun == null) _sun = FindSun();
            AutoRegisterLamps();
            Apply(_sky);
        }

        static Light FindSun()
        {
            var all = FindObjectsByType<Light>(FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
                if (all[i].type == LightType.Directional) return all[i];
            return null;
        }

        static void AutoRegisterLamps()
        {
            var all = FindObjectsByType<Light>(FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
            {
                var l = all[i];
                if (l.type == LightType.Directional) continue;
                if (l.name.ToLowerInvariant().Contains("lamp")) RegisterLamp(l);
            }
        }

        // ------------------------------------------------------------------ presets
        public static SkyPreset Get(Sky sky)
        {
            SkyPreset p = new SkyPreset();
            switch (sky)
            {
                case Blackout.Atmosphere.Sky.Dawn:
                    p.sunColor = new Color(1.00f, 0.62f, 0.40f); p.sunIntensity = 0.85f;
                    p.sunEuler = new Vector3(14f, 96f, 0f);
                    p.ambientSky = new Color(0.155f, 0.170f, 0.240f);
                    p.ambientEquator = new Color(0.110f, 0.105f, 0.120f);
                    p.ambientGround = new Color(0.050f, 0.045f, 0.045f);
                    p.fogColor = new Color(0.255f, 0.235f, 0.255f); p.fogDensity = 0.016f;
                    p.skyboxTint = new Color(0.72f, 0.55f, 0.52f);
                    p.lampPower = 0.22f; p.shadowDistance = 26f;
                    p.exposure = 1.35f; p.bloom = 0.42f; p.vignette = 0.34f;
                    p.rain = 0f; p.dust = 0.15f; p.embers = 0f;
                    break;
                case Blackout.Atmosphere.Sky.Day:
                    p.sunColor = new Color(1.00f, 0.96f, 0.88f); p.sunIntensity = 1.30f;
                    p.sunEuler = new Vector3(53f, 140f, 0f);
                    p.ambientSky = new Color(0.30f, 0.36f, 0.48f);
                    p.ambientEquator = new Color(0.26f, 0.26f, 0.26f);
                    p.ambientGround = new Color(0.18f, 0.16f, 0.13f);
                    p.fogColor = new Color(0.60f, 0.66f, 0.72f); p.fogDensity = 0.0035f;
                    p.skyboxTint = Color.white;
                    p.lampPower = 0f; p.shadowDistance = 45f;
                    p.exposure = 1.05f; p.bloom = 0.20f; p.vignette = 0.26f;
                    p.rain = 0f; p.dust = 0.55f; p.embers = 0f;
                    break;
                case Blackout.Atmosphere.Sky.Overcast:
                    p.sunColor = new Color(0.82f, 0.84f, 0.86f); p.sunIntensity = 0.65f;
                    p.sunEuler = new Vector3(49f, 130f, 0f);
                    p.ambientSky = new Color(0.55f, 0.57f, 0.60f);
                    p.ambientEquator = new Color(0.45f, 0.45f, 0.46f);
                    p.ambientGround = new Color(0.30f, 0.30f, 0.30f);
                    p.fogColor = new Color(0.66f, 0.68f, 0.70f); p.fogDensity = 0.014f;
                    p.skyboxTint = new Color(0.86f, 0.88f, 0.90f);
                    p.lampPower = 0f; p.shadowDistance = 30f;
                    p.exposure = 0.95f; p.bloom = 0.18f; p.vignette = 0.24f;
                    p.rain = 0f; p.dust = 0.10f; p.embers = 0f;
                    break;
                default: // Night - the default look of the game
                    // 14 Dec 2026: the moon came down from 0.35. At 0.35 the moon lit the asphalt as
                    // hard as a lamp head does (both land within a few percent on these flat surfaces),
                    // so every lamp pool was invisible and the street read as a dim day. At 0.10 the
                    // lamps are the light on the road and the moon only picks out the upper walls.
                    p.sunColor = new Color(0.40f, 0.56f, 0.82f); p.sunIntensity = 0.10f;
                    p.sunEuler = new Vector3(38f, 128f, 0f);
                    p.ambientSky = new Color(0.044f, 0.066f, 0.098f);
                    p.ambientEquator = new Color(0.030f, 0.040f, 0.055f);
                    p.ambientGround = new Color(0.012f, 0.015f, 0.019f);
                    p.fogColor = new Color(0.030f, 0.048f, 0.066f); p.fogDensity = 0.014f;
                    p.skyboxTint = new Color(0.35f, 0.42f, 0.55f);
                    p.lampPower = 1f; p.shadowDistance = 22f;
                    p.exposure = 2.05f; p.bloom = 0.55f; p.vignette = 0.46f;
                    p.rain = 0f; p.dust = 0.05f; p.embers = 0.25f;
                    break;
            }
            return p;
        }

        public void Apply(Sky sky)
        {
            _sky = sky;
            Current = Get(sky);

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Current.ambientSky;
            RenderSettings.ambientEquatorColor = Current.ambientEquator;
            RenderSettings.ambientGroundColor = Current.ambientGround;

            RenderSettings.fog = Current.fogDensity > 0.0001f;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = Current.fogColor;
            RenderSettings.fogDensity = Current.fogDensity;

            if (RenderSettings.skybox != null && RenderSettings.skybox.HasProperty("_Tint"))
                RenderSettings.skybox.SetColor("_Tint", Current.skyboxTint);

            if (_sun == null) _sun = FindSun();
            if (_sun != null)
            {
                _sun.color = Current.sunColor;
                _sun.intensity = Current.sunIntensity;
                _sun.transform.rotation = Quaternion.Euler(Current.sunEuler);
            }

            QualitySettings.shadowDistance = Current.shadowDistance;

            if (_lamps.Count == 0) AutoRegisterLamps();
            for (int i = 0; i < _lamps.Count; i++)
            {
                var l = _lamps[i];
                if (l == null) continue;
                float b;
                if (!_lampBase.TryGetValue(l, out b)) { b = l.intensity; _lampBase[l] = b; }
                l.intensity = b * Current.lampPower;
                l.enabled = Current.lampPower > 0.001f;
            }

            if (OnPresetApplied != null) OnPresetApplied(Current);
        }
    }
}
