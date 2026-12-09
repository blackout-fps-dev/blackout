// BLACKOUT - local fog near the sea.
// A height + distance fog that thickens toward the water and stays thin inland,
// as one full screen pass. Far cheaper than a volumetric, and the cost does not
// grow with the city.
using UnityEngine;

namespace Blackout.Night
{
    [RequireComponent(typeof(Camera))]
    public class BlackoutSeaFog : MonoBehaviour
    {
        [Tooltip("Direction toward the water, world space")]
        public Vector3 seaDirection = new Vector3(0f, 0f, 1f);
        [Tooltip("Metres along seaDirection where the fog starts to thicken")]
        public float seaStart = 55f;
        [Tooltip("Metres of ramp from thin to full sea fog")]
        public float seaFalloff = 45f;
        public Color fogColor = new Color(0.055f, 0.085f, 0.115f, 1f);
        [Range(0f, 1f)] public float maxFog = 0.85f;
        [Range(0f, 1f)] public float skyAmount = 0.35f;

        public float density = -1f;
        public float heightScale = -1f;

        Material _mat;

        void OnEnable()
        {
            Shader s = Resources.Load<Shader>("Blackout/Night/Shaders/BlackoutSeaFog");
            if (s == null || !s.isSupported)
            {
                Debug.LogWarning("[BLACKOUT] sea fog shader missing or unsupported, fog off");
                enabled = false;
                return;
            }
            _mat = new Material(s);
            _mat.hideFlags = HideFlags.HideAndDontSave;
            Camera cam = GetComponent<Camera>();
            if (cam != null) cam.depthTextureMode |= DepthTextureMode.Depth;
        }

        void OnDisable()
        {
            if (_mat != null) DestroyImmediate(_mat);
            _mat = null;
        }

        void OnRenderImage(RenderTexture src, RenderTexture dst)
        {
            if (_mat == null) { Graphics.Blit(src, dst); return; }

            float d = density >= 0f ? density : BlackoutNightSettings.SeaFogDensity;
            float hs = heightScale >= 0f ? heightScale : BlackoutNightSettings.SeaFogHeight;

            Vector3 dir = seaDirection.sqrMagnitude < 0.0001f ? Vector3.forward : seaDirection.normalized;
            _mat.SetMatrix("_BlackoutCamToWorld", transform.localToWorldMatrix);
            _mat.SetVector("_BlackoutSeaDir", new Vector4(dir.x, dir.y, dir.z, 0f));
            _mat.SetFloat("_BlackoutDensity", d);
            _mat.SetFloat("_BlackoutHeightScale", hs);
            _mat.SetFloat("_BlackoutSeaStart", seaStart);
            _mat.SetFloat("_BlackoutSeaFalloff", seaFalloff);
            _mat.SetFloat("_BlackoutMaxFog", maxFog);
            _mat.SetFloat("_BlackoutSkyAmount", skyAmount);
            _mat.SetVector("_BlackoutFogColor", fogColor);
            Graphics.Blit(src, dst, _mat);
        }
    }
}
