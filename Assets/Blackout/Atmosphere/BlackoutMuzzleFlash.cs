// BLACKOUT - pooled muzzle flash light. One flash lights the wall next to the shooter.
// No shadows on the flash light on purpose: a shadow-casting point light is a 6-face cube map
// and costs 3-6 ms on a phone. The flash lights the wall, it does not cast from it.
using UnityEngine;

namespace Blackout.Atmosphere
{
    public sealed class BlackoutMuzzleFlash : MonoBehaviour
    {
        public int poolSize = 4;
        public Color colour = new Color(1.00f, 0.72f, 0.38f);
        public float peakIntensity = 6.0f;
        public float range = 9.0f;
        public float life = 0.055f;
        public float decayPower = 2.0f;

        Light[] _lights;
        float[] _t;
        int _next;

        void Awake()
        {
            _lights = new Light[Mathf.Max(1, poolSize)];
            _t = new float[_lights.Length];
            for (int i = 0; i < _lights.Length; i++)
            {
                var go = new GameObject("MuzzleFlashLight_" + i);
                go.transform.SetParent(transform, false);
                var l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = colour;
                l.range = range;
                l.intensity = 0f;
                l.shadows = LightShadows.None;
                l.renderMode = LightRenderMode.Auto;
                l.enabled = false;
                _lights[i] = l;
            }
        }

        public void Flash(Vector3 worldPos)
        {
            if (_lights == null) return;
            var l = _lights[_next];
            l.transform.position = worldPos;
            l.color = colour;
            l.range = range;
            l.intensity = peakIntensity;
            l.enabled = true;
            _t[_next] = life;
            _next = (_next + 1) % _lights.Length;
        }

        void Update()
        {
            if (_lights == null) return;
            for (int i = 0; i < _lights.Length; i++)
            {
                if (_t[i] <= 0f) continue;
                _t[i] -= Time.deltaTime;
                if (_t[i] <= 0f) { _lights[i].enabled = false; _lights[i].intensity = 0f; continue; }
                float k = _t[i] / Mathf.Max(life, 0.0001f);
                _lights[i].intensity = peakIntensity * Mathf.Pow(k, decayPower);
            }
        }
    }
}
