// BLACKOUT - two temperature street lighting.
// Warm sodium lamps (street) + cool shop-front spill, both from a small pool of
// real lights that follow the player. The number of real lights never changes,
// so the lighting cost does not grow with the size of the city.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Blackout.Night
{
    [System.Serializable]
    public class LampAnchor
    {
        public Vector3 position = Vector3.zero;
        [Tooltip("true = warm sodium street lamp, false = cool shop front")]
        public bool warm = true;
        public float range = 15f;
        [Range(0f, 4f)] public float intensity = 1f;
    }

    [DisallowMultipleComponent]
    public class BlackoutStreetLights : MonoBehaviour
    {
        public static BlackoutStreetLights Instance;

        [Header("Who the lamps follow (usually the player)")]
        public Transform follow;

        [Header("Hand placed lamps from the map builder")]
        public List<LampAnchor> anchors = new List<LampAnchor>();

        [Header("Night ambient")]
        public bool applyAmbient = true;
        public Color ambientSky = new Color(0.055f, 0.078f, 0.115f, 1f);
        public Color ambientEquator = new Color(0.036f, 0.045f, 0.058f, 1f);
        public Color ambientGround = new Color(0.014f, 0.016f, 0.020f, 1f);
        [Range(0f, 1f)] public float reflectionIntensity = 0.30f;

        [Header("Cool moon")]
        public bool tintMoon = true;
        public Color moonColor = new Color(0.42f, 0.58f, 0.84f, 1f);
        public float moonIntensity = 0.34f;
        public bool moonShadows = true;

        public static readonly Color WarmSodium = new Color(1.00f, 0.62f, 0.26f, 1f);
        public static readonly Color CoolShop = new Color(0.64f, 0.84f, 1.00f, 1f);

        const float ScanInterval = 0.5f;

        Light[] _pool;
        float _nextScan;

        void Awake()
        {
            Instance = this;
            BuildPool();
            ApplyQuality();
            if (applyAmbient) ApplyAmbientColors();
            if (tintMoon) ApplyMoon();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void AddAnchor(Vector3 pos, bool warm, float range, float intensity)
        {
            LampAnchor a = new LampAnchor();
            a.position = pos;
            a.warm = warm;
            a.range = range;
            a.intensity = intensity;
            anchors.Add(a);
            _nextScan = 0f;
        }

        void BuildPool()
        {
            int n = BlackoutNightSettings.RealLampBudget;
            _pool = new Light[n];
            for (int i = 0; i < n; i++)
            {
                GameObject go = new GameObject("Lamp_" + i);
                go.transform.SetParent(transform, false);
                Light l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.shadows = LightShadows.None;      // no shadow maps: this is the phone budget
                l.renderMode = LightRenderMode.Auto;
                l.range = 15f;
                l.intensity = 0f;
                l.enabled = false;
                _pool[i] = l;
            }
        }

        void ApplyQuality()
        {
            QualitySettings.pixelLightCount = Mathf.Max(QualitySettings.pixelLightCount > 0 ? 0 : 0,
                BlackoutNightSettings.PixelLightCap);
        }

        void ApplyAmbientColors()
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = ambientSky;
            RenderSettings.ambientEquatorColor = ambientEquator;
            RenderSettings.ambientGroundColor = ambientGround;
            RenderSettings.reflectionIntensity = reflectionIntensity;

            // the sea fog image effect replaces the built in fog; running both is
            // wasted fill rate, so switch the built in one off when it is present.
            Camera cam = Camera.main;
            if (cam != null && cam.GetComponent<BlackoutSeaFog>() != null) RenderSettings.fog = false;
        }

        void ApplyMoon()
        {
            Light moon = null;
            Light[] all = FindObjectsOfType<Light>();
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].type == LightType.Directional) { moon = all[i]; break; }
            }
            if (moon == null)
            {
                GameObject go = new GameObject("Moon");
                go.transform.SetParent(transform, false);
                go.transform.rotation = Quaternion.Euler(52f, -38f, 0f);
                moon = go.AddComponent<Light>();
                moon.type = LightType.Directional;
            }
            moon.color = moonColor;
            moon.intensity = moonIntensity;
            moon.shadows = moonShadows && BlackoutNightSettings.Tier != NightTier.Low
                ? LightShadows.Soft : LightShadows.None;
        }

        void Update()
        {
            if (Time.time < _nextScan) return;
            _nextScan = Time.time + ScanInterval;
            Reassign();
        }

        // Pick the nearest anchors for the pool. Anchors are static; this runs twice a
        // second and touches at most a few hundred entries, never once per frame.
        void Reassign()
        {
            if (_pool == null || _pool.Length == 0) return;
            Vector3 at = follow != null ? follow.position : transform.position;

            int n = _pool.Length;
            int[] best = new int[n];
            float[] bestD = new float[n];
            for (int i = 0; i < n; i++) { best[i] = -1; bestD[i] = float.MaxValue; }

            for (int a = 0; a < anchors.Count; a++)
            {
                if (anchors[a] == null) continue;
                float d = (anchors[a].position - at).sqrMagnitude;
                // insertion into the small sorted list of nearest
                for (int i = 0; i < n; i++)
                {
                    if (d >= bestD[i]) continue;
                    for (int j = n - 1; j > i; j--) { bestD[j] = bestD[j - 1]; best[j] = best[j - 1]; }
                    bestD[i] = d;
                    best[i] = a;
                    break;
                }
            }

            for (int i = 0; i < n; i++)
            {
                Light l = _pool[i];
                if (best[i] < 0)
                {
                    l.enabled = false;
                    l.intensity = 0f;
                    continue;
                }
                LampAnchor an = anchors[best[i]];
                l.transform.position = an.position;
                l.color = an.warm ? WarmSodium : CoolShop;
                l.range = an.range;
                l.intensity = an.intensity * (an.warm ? 1.5f : 1.0f);
                l.enabled = true;
            }
        }
    }
}
