// BLACKOUT - lit windows and shop fronts as emissive geometry, not lights.
// All patches of one temperature are merged into a single mesh, so a whole street
// of lit windows is two draw calls and zero lights.
using System.Collections.Generic;
using UnityEngine;

namespace Blackout.Night
{
    [System.Serializable]
    public class GlowPatch
    {
        public Vector3 position = Vector3.zero;
        public Vector3 euler = Vector3.zero;
        public Vector2 size = new Vector2(3f, 2f);
        public bool warm = false;
        public bool shop = false;
    }

    public class BlackoutWindowGlow : MonoBehaviour
    {
        public List<GlowPatch> patches = new List<GlowPatch>();

        bool _dirty = true;
        MeshFilter _warmFilter, _coolFilter, _shopFilter;
        MeshRenderer _warmRend, _coolRend, _shopRend;

        void Awake()
        {
            _warmFilter = MakeChild("Glow_Warm", BlackoutNightMaterials.WindowGlowWarm, out _warmRend);
            _coolFilter = MakeChild("Glow_Cool", BlackoutNightMaterials.WindowGlowCool, out _coolRend);
            _shopFilter = MakeChild("Glow_Shop", BlackoutNightMaterials.ShopGlowCool, out _shopRend);
        }

        MeshFilter MakeChild(string name, Material mat, out MeshRenderer rend)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(transform, false);
            MeshFilter mf = go.AddComponent<MeshFilter>();
            rend = go.AddComponent<MeshRenderer>();
            rend.sharedMaterial = mat;
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rend.receiveShadows = false;
            rend.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            rend.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return mf;
        }

        public void AddPatch(Vector3 pos, Vector3 euler, Vector2 size, bool warm, bool shop)
        {
            GlowPatch p = new GlowPatch();
            p.position = pos;
            p.euler = euler;
            p.size = size;
            p.warm = warm;
            p.shop = shop;
            patches.Add(p);
            _dirty = true;
        }

        void LateUpdate()
        {
            if (!_dirty) return;
            _dirty = false;
            Rebuild();
        }

        void Rebuild()
        {
            List<GlowPatch> warm = new List<GlowPatch>();
            List<GlowPatch> cool = new List<GlowPatch>();
            List<GlowPatch> shop = new List<GlowPatch>();
            int budget = BlackoutNightSettings.WindowGlowBudget;

            for (int i = 0; i < patches.Count && warm.Count + cool.Count + shop.Count < budget; i++)
            {
                GlowPatch p = patches[i];
                if (p == null) continue;
                if (p.shop) shop.Add(p);
                else if (p.warm) warm.Add(p);
                else cool.Add(p);
            }

            Apply(_warmFilter, warm);
            Apply(_coolFilter, cool);
            Apply(_shopFilter, shop);
        }

        void Apply(MeshFilter mf, List<GlowPatch> list)
        {
            if (mf == null) return;
            if (list.Count == 0)
            {
                mf.sharedMesh = null;
                return;
            }
            int n = list.Count;
            Vector3[] verts = new Vector3[n * 4];
            Vector2[] uvs = new Vector2[n * 4];
            Vector3[] normals = new Vector3[n * 4];
            int[] tris = new int[n * 6];

            for (int i = 0; i < n; i++)
            {
                GlowPatch p = list[i];
                Quaternion rot = Quaternion.Euler(p.euler);
                float hx = p.size.x * 0.5f;
                float hy = p.size.y * 0.5f;
                Vector3[] local =
                {
                    new Vector3(-hx, -hy, 0f),
                    new Vector3( hx, -hy, 0f),
                    new Vector3( hx,  hy, 0f),
                    new Vector3(-hx,  hy, 0f)
                };
                int b = i * 4;
                for (int k = 0; k < 4; k++)
                {
                    verts[b + k] = p.position + rot * local[k];
                    normals[b + k] = rot * Vector3.back;
                }
                uvs[b + 0] = new Vector2(0f, 0f);
                uvs[b + 1] = new Vector2(1f, 0f);
                uvs[b + 2] = new Vector2(1f, 1f);
                uvs[b + 3] = new Vector2(0f, 1f);

                int t = i * 6;
                tris[t + 0] = b + 0; tris[t + 1] = b + 2; tris[t + 2] = b + 1;
                tris[t + 3] = b + 0; tris[t + 4] = b + 3; tris[t + 5] = b + 2;
            }

            Mesh mesh = new Mesh();
            mesh.name = "BlackoutGlow_" + n;
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.normals = normals;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            mf.sharedMesh = mesh;
        }
    }
}
