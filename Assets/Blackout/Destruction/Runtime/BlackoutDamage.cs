// BLACKOUT - single entry point for weapon hits and explosions.
// The weapon code only needs one line: BlackoutDamage.Apply(hit, damage, impulse, gameObject);
using System.Collections.Generic;
using UnityEngine;

namespace Blackout.Destruction
{
    public static class BlackoutDamage
    {
        /// Bullet (or any raycast) hit: spawns the impact decal for that surface, pushes the rigidbody
        /// and forwards the damage. Returns true when something took damage.
        public static bool Apply(RaycastHit hit, float damage, float impulse = 0f, GameObject source = null)
        {
            if (!hit.collider) return false;

            Vector3 dir = hit.point - (source != null ? source.transform.position : hit.point - hit.normal);
            if (dir.sqrMagnitude < 1e-6f) dir = -hit.normal;
            dir.Normalize();

            var info = new DamageInfo(damage, hit.point, hit.normal, dir, impulse, DamageKind.Bullet, source);
            var surface = BlackoutSurface.Resolve(hit.collider);
            BlackoutDecalPool.SpawnImpact(hit.point, hit.normal, hit.collider, surface);

            if (hit.rigidbody != null && impulse > 0f)
                hit.rigidbody.AddForceAtPosition(dir * impulse, hit.point, ForceMode.Impulse);

            var target = hit.collider.GetComponentInParent<IDamageable>();
            if (target == null) return false;
            target.ApplyDamage(info);
            return true;
        }

        /// Radial damage with distance falloff, plus a physics push and a short light flash.
        public static int Explode(Vector3 position, float radius, float damage, float force,
                                  GameObject source = null, GameObject vfx = null, AudioClip clip = null)
        {
            if (radius <= 0f) return 0;

            var hits = Physics.OverlapSphere(position, radius, ~0, QueryTriggerInteraction.Ignore);
            var seen = new HashSet<BlackoutHealth>();
            int damaged = 0;

            for (int i = 0; i < hits.Length; i++)
            {
                var c = hits[i];
                if (c == null) continue;

                Vector3 closest = c.ClosestPoint(position);
                float falloff = Mathf.Clamp01(1f - Vector3.Distance(closest, position) / radius);
                if (falloff <= 0f) continue;

                var rb = c.attachedRigidbody;
                if (rb != null) rb.AddExplosionForce(force * falloff, position, radius, 0.4f, ForceMode.Impulse);

                var hp = c.GetComponentInParent<BlackoutHealth>();
                if (hp == null || !seen.Add(hp)) continue;

                Vector3 d = hp.transform.position - position;
                if (d.sqrMagnitude < 1e-6f) d = Vector3.up;
                d.Normalize();
                hp.ApplyDamage(new DamageInfo(damage * falloff, closest, d, d, 0f, DamageKind.Explosion, source));
                damaged++;
            }

            if (vfx != null)
            {
                var p = Object.Instantiate(vfx, position, Quaternion.identity);
                Object.Destroy(p, 4f);
            }
            if (clip != null) AudioSource.PlayClipAtPoint(clip, position, 1f);
            ExplosionFlash.Spawn(position, radius);
            return damaged;
        }
    }

    /// One short light pop per explosion, destroyed by itself.
    public class ExplosionFlash : MonoBehaviour
    {
        const float Duration = 0.12f;
        Light _light;
        float _t;

        public static void Spawn(Vector3 position, float radius)
        {
            var go = new GameObject("ExplosionFlash");
            go.transform.position = position + Vector3.up * 0.4f;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.range = Mathf.Max(6f, radius * 2f);
            l.intensity = 8f;
            l.color = new Color(1f, 0.72f, 0.42f);
            l.shadows = LightShadows.None;
            var f = go.AddComponent<ExplosionFlash>();
            f._light = l;
        }

        void Update()
        {
            if (_light == null) { Destroy(gameObject); return; }
            _t += Time.deltaTime;
            _light.intensity = Mathf.Lerp(8f, 0f, _t / Duration);
            if (_t >= Duration) Destroy(gameObject);
        }
    }
}
