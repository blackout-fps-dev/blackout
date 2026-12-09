// BLACKOUT - damage model shared by props, breakables and vehicles.
using System;
using UnityEngine;

namespace Blackout.Destruction
{
    public enum DamageKind { Bullet, Explosion, Melee, Fall, Script }

    public struct DamageInfo
    {
        public float amount;
        public Vector3 point;
        public Vector3 normal;
        public Vector3 direction;
        public float impulse;
        public DamageKind kind;
        public GameObject source;

        public DamageInfo(float amount, Vector3 point, Vector3 normal, Vector3 direction,
                          float impulse, DamageKind kind, GameObject source)
        {
            this.amount = amount;
            this.point = point;
            this.normal = normal;
            this.direction = direction;
            this.impulse = impulse;
            this.kind = kind;
            this.source = source;
        }
    }

    public interface IDamageable
    {
        void ApplyDamage(DamageInfo info);
    }

    [DisallowMultipleComponent]
    public class BlackoutHealth : MonoBehaviour, IDamageable
    {
        [Tooltip("Health at spawn.")]
        public float maxHealth = 100f;
        [Tooltip("Leave at 0 to start full.")]
        public float health = 0f;
        public bool invulnerable;
        public float damageMultiplier = 1f;

        public event Action<DamageInfo> Damaged;
        public event Action<DamageInfo> Died;

        public bool IsDead { get; private set; }
        public float Normalized { get { return maxHealth <= 0f ? 0f : Mathf.Clamp01(health / maxHealth); } }

        void Awake()
        {
            if (health <= 0f) health = maxHealth;
        }

        public void ApplyDamage(DamageInfo info)
        {
            if (invulnerable || IsDead) return;
            float amount = info.amount * damageMultiplier;
            if (amount <= 0f) return;
            health -= amount;
            if (Damaged != null) Damaged(info);
            if (health <= 0f) Die(info);
        }

        public void Die(DamageInfo info)
        {
            if (IsDead) return;
            IsDead = true;
            health = 0f;
            if (Died != null) Died(info);
        }

        public void Restore()
        {
            IsDead = false;
            health = maxHealth;
        }
    }
}
