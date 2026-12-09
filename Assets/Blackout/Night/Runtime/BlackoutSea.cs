// BLACKOUT - the sea in front of the corniche.
// One flat mesh with a scrolling normal map: waves move, nothing reflects, and
// there is no per frame C# work at all (the shader reads _Time itself).
// Low tier falls back to a still surface by zeroing the scroll speeds.
using UnityEngine;

namespace Blackout.Night
{
    public enum WaterMode { Still = 0, Scroll = 1 }

    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class BlackoutSea : MonoBehaviour
    {
        public WaterMode mode = WaterMode.Scroll;
        public Vector2 size = new Vector2(900f, 900f);
        [Tooltip("Metres per normal map repeat. Bigger = calmer water")]
        public float tileA = 14f;
        public float tileB = 31f;
        [Range(0f, 1f)] public float smoothness = 0.86f;
        [Range(0f, 2f)] public float waveStrength = 1f;

        Material _mat;
        Mesh _mesh;

        void OnEnable()
        {
            if (BlackoutNightSettings.Tier == NightTier.Low) mode = WaterMode.Still;
            Build();
        }

        public void Build()
        {
            Shader s = Resources.Load<Shader>("Blackout/Night/Shaders/BlackoutWater");
            if (s == null || !s.isSupported)
            {
                Debug.LogWarning("[BLACKOUT] water shader missing, using a flat Standard material");
                _mat = new Material(Shader.Find("Standard"));
                _mat.SetColor("_Color", new Color(0.012f, 0.020f, 0.030f, 1f));
                _mat.SetFloat("_Glossiness", smoothness);
            }
            else
            {
                _mat = new Material(s);
                _mat.name = "Blackout_Water";
                _mat.SetTexture("_NormalA", Resources.Load<Texture2D>("Blackout/Night/Textures/T_Water_Normal_A"));
                _mat.SetTexture("_NormalB", Resources.Load<Texture2D>("Blackout/Night/Textures/T_Water_Normal_B"));
                _mat.SetFloat("_TileA", tileA);
                _mat.SetFloat("_TileB", tileB);
                _mat.SetFloat("_Glossiness", smoothness);
                _mat.SetFloat("_WaveStrength", waveStrength);
                if (mode == WaterMode.Still)
                {
                    _mat.SetVector("_ScrollA", Vector4.zero);
                    _mat.SetVector("_ScrollB", Vector4.zero);
                }
            }

            MeshFilter mf = GetComponent<MeshFilter>();
            if (mf != null) mf.sharedMesh = PlaneMesh();

            MeshRenderer mr = GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = _mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            }
        }

        // A single quad in the XZ plane, centred on this transform.
        Mesh PlaneMesh()
        {
            if (_mesh != null) return _mesh;
            float hx = size.x * 0.5f;
            float hz = size.y * 0.5f;
            _mesh = new Mesh();
            _mesh.name = "BlackoutSea";
            _mesh.vertices = new Vector3[]
            {
                new Vector3(-hx, 0f, -hz),
                new Vector3(-hx, 0f,  hz),
                new Vector3( hx, 0f,  hz),
                new Vector3( hx, 0f, -hz)
            };
            _mesh.normals = new Vector3[]
            {
                Vector3.up, Vector3.up, Vector3.up, Vector3.up
            };
            _mesh.uv = new Vector2[]
            {
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f)
            };
            _mesh.triangles = new int[] { 0, 1, 2, 0, 2, 3 };
            _mesh.RecalculateBounds();
            return _mesh;
        }

        void OnDestroy()
        {
            if (_mat != null) Destroy(_mat);
            if (_mesh != null) Destroy(_mesh);
        }
    }
}
