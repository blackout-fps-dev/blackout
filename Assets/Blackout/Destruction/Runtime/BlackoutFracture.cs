// BLACKOUT - break a prop into pre-made shards instead of hiding it.
// Shards come either from a fragment prefab or straight from Resources (the shard sets shipped
// with the pack). No editor step is needed for the Resources route.
using UnityEngine;

namespace Blackout.Destruction
{
    [RequireComponent(typeof(BlackoutHealth))]
    public class BlackoutFracture : MonoBehaviour
    {
        [Header("Shards")]
        [Tooltip("Resources folder with the shard meshes, e.g. Blackout/Shards/Barrier")]
        public string shardResourceFolder = "Blackout/Shards/Barrier";
        [Tooltip("Optional: prefab with one child mesh per shard. Used when set, instead of Resources.")]
        public GameObject fragmentPrefab;
        [Tooltip("Material for the shards. Leave empty to keep the prop's own material.")]
        public Material shardMaterial;
        [Range(1, 12)] public int shardsPerBreak = 6;

        [Header("Force")]
        public float impulse = 2.2f;
        public float spread = 1.5f;
        public float upward = 0.8f;
        public float randomSpin = 6f;

        [Header("FX")]
        public GameObject breakVfx;
        public AudioClip breakClip;
        public float destroyDelay = 0.05f;

        Mesh[] _shards;
        BlackoutHealth _health;
        bool _broken;

        void Awake()
        {
            _health = GetComponent<BlackoutHealth>();
            _health.Died += OnDied;

            if (fragmentPrefab == null && !string.IsNullOrEmpty(shardResourceFolder))
            {
                _shards = Resources.LoadAll<Mesh>(shardResourceFolder);
                if (_shards == null || _shards.Length == 0)
                {
                    Debug.LogWarning("[Blackout] no shard meshes in Resources/" + shardResourceFolder +
                                     " - this prop will just disappear. Check the folder name.", this);
                    _shards = null;
                }
                else
                {
                    System.Array.Sort(_shards, (a, b) => string.CompareOrdinal(a.name, b.name));
                }
            }
        }

        void OnDestroy()
        {
            if (_health != null) _health.Died -= OnDied;
        }

        void OnDied(DamageInfo info)
        {
            Break(info);
        }

        public void Break(DamageInfo info)
        {
            if (_broken) return;
            _broken = true;

            Vector3 dir = info.direction.sqrMagnitude > 1e-4f ? info.direction.normalized : transform.up;
            var mat = shardMaterial != null ? shardMaterial : DebrisMaterial();
            var pool = BlackoutDebrisPool.Instance;

            if (pool != null && mat != null)
            {
                if (_shards != null)
                {
                    // shard meshes live in the prop's own space: spawn them all at the prop transform
                    int n = Mathf.Min(shardsPerBreak, _shards.Length);
                    for (int i = 0; i < n; i++)
                        SpawnShard(pool, _shards[i], mat, dir, Vector3.zero, info.point);
                }
                else if (fragmentPrefab != null)
                {
                    var meshes = fragmentPrefab.GetComponentsInChildren<MeshFilter>(true);
                    int spawned = 0;
                    for (int i = 0; i < meshes.Length && spawned < shardsPerBreak; i++)
                    {
                        var mf = meshes[i];
                        if (mf.sharedMesh == null) continue;
                        var mr = mf.GetComponent<MeshRenderer>();
                        var m = shardMaterial != null ? shardMaterial : (mr != null ? mr.sharedMaterial : mat);
                        if (m == null) continue;
                        Transform c = mf.transform;
                        // c belongs to the prefab asset, not to the scene, so its position is its place
                        // inside the prefab, which is the prop's own space. It goes through the prop's
                        // transform once, and SpawnShard puts the shard at transform.position plus the
                        // offset below, so the two cancel back to this same world point.
                        Vector3 worldPos = transform.TransformPoint(c.position);
                        Vector3 worldScale = Vector3.Scale(transform.lossyScale, c.lossyScale);
                        SpawnShard(pool, mf.sharedMesh, m, dir, worldPos - transform.position,
                                   info.point, transform.rotation * c.rotation, worldScale);
                        spawned++;
                    }
                }
            }

            var renderers = GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++) renderers[i].enabled = false;
            var colliders = GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < colliders.Length; i++) colliders[i].enabled = false;

            if (breakVfx != null)
            {
                var v = Instantiate(breakVfx, transform.position, Quaternion.identity);
                Destroy(v, 3f);
            }
            if (breakClip != null) AudioSource.PlayClipAtPoint(breakClip, transform.position, 0.8f);

            Destroy(gameObject, Mathf.Max(0.01f, destroyDelay));
        }

        void SpawnShard(BlackoutDebrisPool pool, Mesh mesh, Material mat, Vector3 dir,
                        Vector3 localOffset, Vector3 hitPoint,
                        Quaternion? rotation = null, Vector3? scale = null)
        {
            Quaternion rot = rotation.HasValue ? rotation.Value : transform.rotation;
            Vector3 scl = scale.HasValue ? scale.Value : transform.lossyScale;
            Vector3 pos = transform.position + localOffset;

            Vector3 away = pos - hitPoint;
            if (away.sqrMagnitude < 1e-4f) away = Random.insideUnitSphere;
            away.Normalize();

            Vector3 vel = dir * impulse + away * spread + Vector3.up * upward + Random.insideUnitSphere * 0.6f;
            Vector3 spin = Random.insideUnitSphere * randomSpin;

            BlackoutDebrisPool.Spawn(mesh, mat, pos, rot, scl, vel, spin);
        }

        Material DebrisMaterial()
        {
            var r = GetComponentInChildren<Renderer>();
            return r != null ? r.sharedMaterial : null;
        }
    }
}
