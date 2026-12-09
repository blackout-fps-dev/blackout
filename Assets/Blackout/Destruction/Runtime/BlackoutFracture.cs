// BLACKOUT - break a prop into pre-fractured pieces instead of hiding it.
// Pieces come from a fragment prefab (Blackout/Destruction/Fracture Selected Mesh builds one).
using UnityEngine;

namespace Blackout.Destruction
{
    [RequireComponent(typeof(BlackoutHealth))]
    public class BlackoutFracture : MonoBehaviour
    {
        [Header("Pieces")]
        [Tooltip("Prefab whose children are the pre-fractured meshes.")]
        public GameObject fragmentPrefab;
        [Tooltip("Optional override; otherwise each piece keeps its own material.")]
        public Material debrisMaterial;
        public int maxPieces = 6;

        [Header("Force")]
        public float impulse = 2.2f;
        public float spread = 1.5f;
        public float upward = 0.8f;
        public float randomSpin = 6f;

        [Header("FX")]
        public GameObject breakVfx;
        public AudioClip breakClip;
        public float destroyDelay = 0.05f;

        BlackoutHealth _health;
        bool _broken;

        void Awake()
        {
            _health = GetComponent<BlackoutHealth>();
            _health.Died += OnDied;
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

            if (fragmentPrefab != null && BlackoutDebrisPool.Instance != null)
            {
                Vector3 dir = info.direction.sqrMagnitude > 1e-4f ? info.direction.normalized : transform.up;
                var meshes = fragmentPrefab.GetComponentsInChildren<MeshFilter>(true);
                int spawned = 0;

                for (int i = 0; i < meshes.Length && spawned < maxPieces; i++)
                {
                    var mf = meshes[i];
                    if (mf.sharedMesh == null) continue;

                    var mr = mf.GetComponent<MeshRenderer>();
                    var mat = debrisMaterial != null ? debrisMaterial : (mr != null ? mr.sharedMaterial : null);
                    if (mat == null) continue;

                    Transform c = mf.transform;
                    Vector3 worldPos = transform.TransformPoint(c.position);
                    Quaternion worldRot = transform.rotation * c.rotation;
                    Vector3 worldScale = Vector3.Scale(transform.lossyScale, c.lossyScale);

                    Vector3 away = worldPos - info.point;
                    if (away.sqrMagnitude < 1e-4f) away = Random.insideUnitSphere;
                    away.Normalize();

                    Vector3 vel = dir * impulse + away * spread + Vector3.up * upward
                                  + Random.insideUnitSphere * 0.6f;
                    Vector3 spin = Random.insideUnitSphere * randomSpin;

                    BlackoutDebrisPool.Spawn(mf.sharedMesh, mat, worldPos, worldRot, worldScale, vel, spin);
                    spawned++;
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
    }
}
