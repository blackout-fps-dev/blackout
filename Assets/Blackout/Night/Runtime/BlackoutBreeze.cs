// BLACKOUT - sea breeze on plants and hanging fabric.
// Pushes one global vector that Blackout/Foliage reads in its vertex stage.
// Subtle and constant, not gusty; vertex only, so it adds no draw calls.
using UnityEngine;

namespace Blackout.Night
{
    public class BlackoutBreeze : MonoBehaviour
    {
        public static BlackoutBreeze Instance;

        public Vector3 direction = new Vector3(1f, 0f, 0.35f);
        [Range(0f, 3f)] public float strength = 1f;
        [Tooltip("How much the strength breathes. Keep small: constant breeze, not gusts")]
        [Range(0f, 1f)] public float breath = 0.15f;
        [Range(0.01f, 2f)] public float breathPeriod = 9f;

        void OnEnable() { Instance = this; Push(0f); }
        void OnDisable() { if (Instance == this) Instance = null; }
        void Update() { Push(Time.time); }

        void Push(float t)
        {
            Vector3 d = direction.sqrMagnitude < 0.0001f ? Vector3.right : direction.normalized;
            float s = strength;
            if (BlackoutNightSettings.BreezeEnabled && breath > 0f && t > 0f)
                s *= 1f + breath * Mathf.Sin(t * (Mathf.PI * 2f / Mathf.Max(breathPeriod, 0.01f)));
            Shader.SetGlobalVector("_BlackoutWind", new Vector4(d.x, d.z, s, 0f));
        }
    }
}
