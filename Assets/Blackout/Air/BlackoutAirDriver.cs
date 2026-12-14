// BLACKOUT - ties heat haze, god rays and smoke glow to the one atmosphere switch.
// Attach to the gameplay camera. It listens to BlackoutAtmosphere.OnPresetApplied.
using UnityEngine;
using Blackout.Atmosphere;

namespace Blackout.Air
{
    [RequireComponent(typeof(Camera))]
    public sealed class BlackoutAirDriver : MonoBehaviour
    {
        BlackoutHeatHaze _haze;
        BlackoutGodRays _rays;

        void OnEnable()
        {
            _haze = BlackoutHeatHaze.Attach(GetComponent<Camera>());
            _rays = BlackoutGodRays.Attach(GetComponent<Camera>());
            BlackoutAtmosphere.OnPresetApplied += Apply;
            if (BlackoutAtmosphere.Instance != null) Apply(BlackoutAtmosphere.Instance.Current);
        }

        void OnDisable()
        {
            BlackoutAtmosphere.OnPresetApplied -= Apply;
        }

        void Apply(Atmosphere.SkyPreset p)
        {
            var atmo = BlackoutAtmosphere.Instance;
            if (atmo == null) return;

            // Haze is heat: strongest in the desert day, a whisper at dawn, none at night.
            // God rays follow the sun by day and the nearest lamp at night.
            switch (atmo.Sky)
            {
                case Sky.Day:
                    SetHaze(0.006f, 0.55f);
                    SetGodRays(ResolveSun(), 0.35f);
                    break;
                case Sky.Dawn:
                    SetHaze(0.0025f, 0.35f);
                    SetGodRays(ResolveSun(), 0.75f);
                    break;
                case Sky.Overcast:
                    SetHaze(0.0008f, 0.45f);
                    SetGodRays(null, 0f);
                    break;
                default: // Night: lamp cones and moon shafts only
                    SetHaze(0f, 0.4f);
                    SetGodRays(ResolveBrightestLamp(), 0.45f);
                    break;
            }
        }

        static Light ResolveSun()
        {
            var all = FindObjectsByType<Light>(FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
                if (all[i].type == LightType.Directional) return all[i];
            return null;
        }

        static Light ResolveBrightestLamp()
        {
            var all = FindObjectsByType<Light>(FindObjectsSortMode.None);
            Light best = null;
            float bi = 0f;
            for (int i = 0; i < all.Length; i++)
            {
                var l = all[i];
                if (l.type == LightType.Directional || !l.enabled) continue;
                if (l.intensity > bi) { bi = l.intensity; best = l; }
            }
            return best;
        }

        public void SetHaze(float strength, float bandTop = 0.5f)
        {
            if (_haze == null) return;
            _haze.strength = Mathf.Clamp(strength, 0f, 0.02f);
            _haze.bandTop = bandTop;
        }

        public void SetGodRays(Light source, float intensity)
        {
            if (_rays == null) return;
            _rays.source = source;
            _rays.intensity = Mathf.Max(0f, intensity);
        }
    }
}
