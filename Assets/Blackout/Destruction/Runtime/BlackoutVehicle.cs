// BLACKOUT - damageable car: takes hits, explodes once, leaves a burnt wreck in place.
using UnityEngine;

namespace Blackout.Destruction
{
    [RequireComponent(typeof(BlackoutHealth))]
    public class BlackoutVehicle : MonoBehaviour
    {
        [Header("Explosion")]
        public float explosionRadius = 5f;
        public float explosionDamage = 140f;
        public float explosionForce = 900f;
        public GameObject explosionVfx;
        public AudioClip explosionClip;
        public Vector3 explosionOffset = new Vector3(0f, 0.6f, 0f);

        [Header("Wreck")]
        [Tooltip("Optional burnt shell prefab. Without it the car just switches to the burnt material.")]
        public GameObject burntShell;
        public Material burntMaterial;
        [Tooltip("Optional fire/smoke that keeps playing on the wreck.")]
        public GameObject fireVfx;

        BlackoutHealth _health;
        bool _exploded;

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
            if (_exploded) return;
            _exploded = true;
            Explode(info);
        }

        public void Explode(DamageInfo info)
        {
            Vector3 pos = transform.position + explosionOffset;
            BlackoutDamage.Explode(pos, explosionRadius, explosionDamage, explosionForce,
                                   gameObject, explosionVfx, explosionClip);
            MakeWreck();
        }

        void MakeWreck()
        {
            if (burntShell != null)
            {
                var shell = Instantiate(burntShell, transform.position, transform.rotation);
                shell.transform.localScale = transform.localScale;
                var h = shell.GetComponent<BlackoutHealth>();
                if (h != null) h.invulnerable = true;
            }
            else if (burntMaterial != null)
            {
                var rs = GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < rs.Length; i++)
                {
                    var mats = rs[i].sharedMaterials;
                    for (int m = 0; m < mats.Length; m++) mats[m] = burntMaterial;
                    rs[i].sharedMaterials = mats;
                }
            }

            if (fireVfx != null)
                Instantiate(fireVfx, transform.position + explosionOffset, Quaternion.identity, transform);

            var rb = GetComponent<Rigidbody>();
            if (rb != null) rb.isKinematic = true;

            // the wreck stays where it is: colliders stay on, this component switches off
            enabled = false;
        }
    }
}
