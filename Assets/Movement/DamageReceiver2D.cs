using System;
using UnityEngine;

namespace OttMoonrise.Movement
{
    public enum DamageResult
    {
        Ignored,
        Applied,
        Evaded
    }

    [DisallowMultipleComponent]
    public sealed class DamageReceiver2D : MonoBehaviour
    {
        [SerializeField, Min(1)] private int maxHealth = 5;

        private PlayerMotor2D motor;
        private Rigidbody2D body;
        private double staggerEndsAt;

        public int Health { get; private set; }
        public int MaxHealth => maxHealth;
        public bool IsAlive => Health > 0;
        public bool IsStaggered => Time.fixedTimeAsDouble < staggerEndsAt;
        public event Action<DamageResult> DamageResolved;
        public event Action Died;

        private void Awake()
        {
            motor = GetComponent<PlayerMotor2D>();
            body = GetComponent<Rigidbody2D>();
            Health = maxHealth;
        }

        public DamageResult ApplyDamage(int amount) => ApplyDamage(amount, Vector2.zero, 0f);

        public DamageResult ApplyDamage(int amount, Vector2 knockback, float staggerDuration)
        {
            if (amount <= 0 || Health == 0 || !isActiveAndEnabled)
                return DamageResult.Ignored;

            if (motor != null && motor.IsDashInvulnerable)
            {
                DamageResolved?.Invoke(DamageResult.Evaded);
                return DamageResult.Evaded;
            }

            Health = Mathf.Max(0, Health - amount);
            if (IsAlive && staggerDuration > 0f)
            {
                staggerEndsAt = Time.fixedTimeAsDouble + staggerDuration;
                if (motor != null)
                    motor.ApplyKnockback(knockback, staggerDuration);
                else if (body != null)
                    body.linearVelocity = knockback;
            }

            DamageResolved?.Invoke(DamageResult.Applied);
            if (!IsAlive)
                Died?.Invoke();
            return DamageResult.Applied;
        }
    }
}
