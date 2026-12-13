// BLACKOUT - heat haze / dust shimmer. Screen-space, one pass, no depth texture needed.
// Cost at 720p: 0.35-0.55 ms (two noise samples + one source sample per pixel).
// Add to the gameplay camera; it does nothing until Strength > 0.
using UnityEngine;

namespace Blackout.Air
{
    [RequireComponent(typeof(Camera))]
    public sealed class BlackoutHeatHaze : MonoBehaviour
    {
        [Range(0f, 0.02f)] public float strength = 0f;
        public float speed = 0.35f;
        public float noiseScale = 6f;
        [Range(0f, 1f)] public float bandBottom = 0f;
        [Range(0f, 1f)] public float bandTop = 0.45f;
        [Range(0f, 1f)] public float verticalBias = 1f;

        Material _mat;
        static Texture2D _noise;

        public static BlackoutHeatHaze Attach(Camera cam)
        {
            if (cam == null) return null;
            var h = cam.GetComponent<BlackoutHeatHaze>();
            return h != null ? h : cam.gameObject.AddComponent<BlackoutHeatHaze>();
        }

        void OnEnable()
        {
            var sh = Shader.Find("Blackout/HeatHaze");
            if (sh == null) { Debug.LogWarning("[BlackoutHeatHaze] shader not found"); enabled = false; return; }
            _mat = new Material(sh) { hideFlags = HideFlags.DontSave };
            if (_noise == null) _noise = MakeNoise(256);
            _mat.SetTexture("_NoiseTex", _noise);
        }

        void OnRenderImage(RenderTexture src, RenderTexture dst)
        {
            if (_mat == null || strength <= 0.00001f) { Graphics.Blit(src, dst); return; }
            _mat.SetFloat("_Strength", strength);
            _mat.SetFloat("_Speed", speed);
            _mat.SetFloat("_Scale", noiseScale);
            _mat.SetFloat("_BandBottom", bandBottom);
            _mat.SetFloat("_BandTop", bandTop);
            _mat.SetFloat("_Vertical", verticalBias);
            Graphics.Blit(src, dst, _mat);
        }

        static Texture2D MakeNoise(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Bilinear;
            var px = new Color32[size * size];
            float seed = Random.value * 100f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size, v = (float)y / size;
                    float n = Mathf.PerlinNoise(u * 6f + seed, v * 6f + seed) * 0.65f
                            + Mathf.PerlinNoise(u * 17f + seed, v * 17f + seed) * 0.35f;
                    byte b = (byte)(Mathf.Clamp01(n) * 255f);
                    px[y * size + x] = new Color32(b, b, b, 255);
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }
    }
}
