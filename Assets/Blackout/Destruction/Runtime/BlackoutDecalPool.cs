// BLACKOUT - pooled bullet impact decals. One pool for the whole scene.
// Decals are parented to the object they hit, so they stay put on moving props and cars.
using UnityEngine;
using UnityEngine.Rendering;

namespace Blackout.Destruction
{
    [DisallowMultipleComponent]
    public class BlackoutDecalPool : MonoBehaviour
    {
        public static BlackoutDecalPool Instance { get; private set; }

        [Header("Budget")]
        [Tooltip("Take the cap from BlackoutDestructionSettings (48 / 96 / 144 per tier).")]
        public bool useTierBudget = true;
        [Tooltip("Hard cap on live decals when useTierBudget is off. The oldest one is recycled when full.")]
        public int capacity = 96;
        [Tooltip("Seconds a decal stays fully visible. 0 = no fade, recycled only when the pool is full.")]
        public float fadeAfter = 30f;
        public float fadeTime = 3f;
        [Tooltip("Offset off the surface so it never z-fights.")]
        public float surfaceOffset = 0.012f;

        [Header("Content")]
        public BlackoutImpactSet impactSet;

        class Slot
        {
            public GameObject go;
            public MeshRenderer mr;
            public MaterialPropertyBlock mpb;
            public float born;
            public bool busy;
        }

        Slot[] _slots;
        Mesh _quad;
        int _cursor;
        static readonly int ColorId = Shader.PropertyToID("_Color");

        void Awake()
        {
            Instance = this;
            if (useTierBudget) capacity = BlackoutDestructionSettings.DecalBudget;
            _quad = BuildQuad();
            _slots = new Slot[Mathf.Max(1, capacity)];
            for (int i = 0; i < _slots.Length; i++)
            {
                var go = new GameObject("Decal_" + i);
                go.transform.SetParent(transform, false);
                var mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = _quad;
                var mr = go.AddComponent<MeshRenderer>();
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.lightProbeUsage = LightProbeUsage.Off;
                mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
                go.SetActive(false);
                _slots[i] = new Slot { go = go, mr = mr, mpb = new MaterialPropertyBlock() };
            }
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_quad != null) Destroy(_quad);
        }

        public static void SpawnImpact(Vector3 point, Vector3 normal, Collider hit, SurfaceType surface)
        {
            if (Instance != null) Instance.Spawn(point, normal, hit, surface);
        }

        public void Spawn(Vector3 point, Vector3 normal, Collider hit, SurfaceType surface)
        {
            if (impactSet == null) return;
            var entry = impactSet.Find(surface);
            if (entry == null || entry.decals == null || entry.decals.Length == 0) return;
            var mat = entry.decals[Random.Range(0, entry.decals.Length)];
            if (mat == null) return;

            var slot = GetSlot();
            var t = slot.go.transform;
            t.SetParent(hit != null ? hit.transform : transform, true);
            t.position = point + normal * surfaceOffset;
            // the quad faces -Z, so aim +Z into the surface
            t.rotation = Quaternion.LookRotation(-normal) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            float s = entry.size * Random.Range(0.85f, 1.2f);
            t.localScale = new Vector3(s, s, s);

            slot.mr.sharedMaterial = mat;
            slot.mpb.SetColor(ColorId, Color.white);
            slot.mr.SetPropertyBlock(slot.mpb);
            slot.born = Time.time;
            slot.busy = true;
            slot.go.SetActive(true);

            if (entry.particles != null)
            {
                var p = Instantiate(entry.particles, point, Quaternion.LookRotation(normal));
                Destroy(p, 2f);
            }
            if (entry.clip != null) AudioSource.PlayClipAtPoint(entry.clip, point, 0.55f);
        }

        Slot GetSlot()
        {
            for (int i = 0; i < _slots.Length; i++)
            {
                int idx = (_cursor + i) % _slots.Length;
                if (!_slots[idx].busy)
                {
                    _cursor = (idx + 1) % _slots.Length;
                    return _slots[idx];
                }
            }
            var oldest = _slots[_cursor];
            _cursor = (_cursor + 1) % _slots.Length;
            return oldest;
        }

        void Update()
        {
            if (fadeAfter <= 0f) return;
            float now = Time.time;
            for (int i = 0; i < _slots.Length; i++)
            {
                var s = _slots[i];
                if (!s.busy) continue;
                float age = now - s.born;
                if (age < fadeAfter) continue;
                float a = fadeTime <= 0f ? 0f : Mathf.Clamp01(1f - (age - fadeAfter) / fadeTime);
                s.mpb.SetColor(ColorId, new Color(1f, 1f, 1f, a));
                s.mr.SetPropertyBlock(s.mpb);
                if (a <= 0.001f)
                {
                    s.busy = false;
                    s.go.SetActive(false);
                }
            }
        }

        static Mesh BuildQuad()
        {
            var m = new Mesh { name = "BlackoutDecalQuad" };
            m.SetVertices(new[]
            {
                new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f),
                new Vector3(0.5f, 0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f)
            });
            m.SetUVs(0, new[]
            {
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f)
            });
            m.SetNormals(new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back });
            m.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
            m.RecalculateBounds();
            return m;
        }
    }
}
