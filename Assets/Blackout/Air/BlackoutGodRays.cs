// BLACKOUT - screen-space god rays from one light (the sun through dust, or a lamp cone).
// Half resolution, 12 samples, one additive pass. Cost at 720p: 0.6-1.0 ms.
// Quarter resolution (halfRes = false) is 0.35-0.6 ms and visibly chunkier.
using UnityEngine;

namespace Blackout.Air
{
    [RequireComponent(typeof(Camera))]
    public sealed class BlackoutGodRays : MonoBehaviour
    {
        public Light source;
        public float intensity = 0.9f;
        public float threshold = 0.75f;
        public float decay = 0.94f;
        public float spread = 0.9f;
        public Color tint = new Color(1f, 0.92f, 0.80f);
        public bool halfRes = true;

        Material _mat;
        Camera _cam;

        public static BlackoutGodRays Attach(Camera cam)
        {
            if (cam == null) return null;
            var g = cam.GetComponent<BlackoutGodRays>();
            return g != null ? g : cam.gameObject.AddComponent<BlackoutGodRays>();
        }

        void OnEnable()
        {
            _cam = GetComponent<Camera>();
            var sh = Shader.Find("Blackout/GodRays");
            if (sh == null) { Debug.LogWarning("[BlackoutGodRays] shader not found"); enabled = false; return; }
            _mat = new Material(sh) { hideFlags = HideFlags.DontSave };
        }

        void OnRenderImage(RenderTexture src, RenderTexture dst)
        {
            if (_mat == null || source == null || intensity <= 0.0001f || !source.enabled)
            {
                Graphics.Blit(src, dst);
                return;
            }

            Vector3 worldPt = source.type == LightType.Directional
                ? source.transform.position - source.transform.forward * 50f
                : source.transform.position;
            Vector3 vp = _cam.WorldToViewportPoint(worldPt);
            if (vp.z < 0f)
            {
                Graphics.Blit(src, dst);
                return;
            }

            _mat.SetVector("_LightPos", new Vector4(vp.x, vp.y, 0f, 0f));
            _mat.SetFloat("_Intensity", intensity);
            _mat.SetFloat("_Threshold", threshold);
            _mat.SetFloat("_Decay", decay);
            _mat.SetFloat("_Spread", spread);
            _mat.SetColor("_Tint", tint);

            int div = halfRes ? 2 : 4;
            var rt = RenderTexture.GetTemporary(src.width / div, src.height / div, 0, src.format);
            rt.filterMode = FilterMode.Bilinear;
            Graphics.Blit(src, rt, _mat);
            Graphics.Blit(src, dst);
            Graphics.Blit(rt, dst, _mat);
            RenderTexture.ReleaseTemporary(rt);
        }
    }
}
