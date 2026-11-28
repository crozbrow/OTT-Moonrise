using OttMoonrise.Movement;
using UnityEngine;

namespace OttMoonrise.Combat
{
    public enum EnemyPhase
    {
        Idle,
        Pursuing,
        Windup,
        Striking,
        Recovering,
        Defeated
    }

    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody2D), typeof(DamageReceiver2D), typeof(BoxCollider2D))]
    public sealed class TrainingEnemy2D : MonoBehaviour
    {
        [SerializeField] private DamageReceiver2D target;
        [SerializeField, Min(0f)] private float detectionRange = 6.5f;
        [SerializeField, Min(0f)] private float approachSpeed = 2.9f;
        [SerializeField] private AttackSpec attack;
        [SerializeField] private Transform visual;
        [SerializeField] private SpriteRenderer warningArea;

        private readonly CombatHitbox2D hitbox = new CombatHitbox2D();
        private DamageReceiver2D health;
        private Rigidbody2D body;
        private BoxCollider2D bodyCollider;
        private int facing = -1;
        private double attackStartedAt;
        private double recoveryEndsAt;
        private double slowEndsAt;
        private float slowFraction;
        private SpriteRenderer slowIndicator;

        public EnemyPhase Phase { get; private set; }
        public bool IsSlowed => Time.fixedTimeAsDouble < slowEndsAt;
        public float SpeedMultiplier => IsSlowed ? 1f - slowFraction : 1f;

        public void BindTarget(DamageReceiver2D receiver) => target = receiver;

        public bool ApplySlow(float fraction, float duration)
        {
            if (fraction <= 0f || duration <= 0f)
                return false;
            slowFraction = Mathf.Clamp01(fraction);
            slowEndsAt = Time.fixedTimeAsDouble + duration;
            if (slowIndicator == null)
            {
                var indicator = new GameObject("Prisão Elemental");
                indicator.transform.SetParent(transform, false);
                indicator.transform.localPosition = new Vector3(0f, 0.74f, 0f);
                slowIndicator = indicator.AddComponent<SpriteRenderer>();
                slowIndicator.sprite = warningArea.sprite;
                slowIndicator.sharedMaterial = warningArea.sharedMaterial;
                slowIndicator.sortingOrder = 30;
                slowIndicator.color = new Color32(92, 228, 255, 255);
                Vector3 size = slowIndicator.sprite.bounds.size;
                indicator.transform.localScale = new Vector3(0.56f / size.x, 0.09f / size.y, 1f);
            }
            slowIndicator.enabled = true;
            return true;
        }

        private void Awake()
        {
            health = GetComponent<DamageReceiver2D>();
            body = GetComponent<Rigidbody2D>();
            bodyCollider = GetComponent<BoxCollider2D>();
        }

        private void OnEnable() => health.Died += OnDefeated;
        private void OnDisable() => health.Died -= OnDefeated;

        private void Start()
        {
            // The player can dodge through the enemy while both still collide with the arena.
            if (target != null && target.TryGetComponent(out Collider2D targetCollider))
                Physics2D.IgnoreCollision(bodyCollider, targetCollider);
            SetPhase(EnemyPhase.Idle);
        }

        private void FixedUpdate()
        {
            if (!health.IsAlive)
                return;

            double now = Time.fixedTimeAsDouble;
            if (slowIndicator != null && slowIndicator.enabled && !IsSlowed)
                slowIndicator.enabled = false;
            if (health.IsStaggered)
            {
                if (Phase == EnemyPhase.Windup || Phase == EnemyPhase.Striking)
                    Recover(now);
                return;
            }

            if (Phase == EnemyPhase.Windup || Phase == EnemyPhase.Striking)
            {
                float elapsed = (float)(now - attackStartedAt);
                if (elapsed >= attack.windup + attack.active)
                    Recover(now);
                else if (attack.IsActive(elapsed))
                {
                    if (Phase != EnemyPhase.Striking)
                        SetPhase(EnemyPhase.Striking);
                    if (target != null && target.IsAlive)
                        hitbox.Strike(body.position, facing, attack, health, target);
                }
                return;
            }

            if (Phase == EnemyPhase.Recovering && now < recoveryEndsAt)
            {
                SetHorizontal(0f);
                return;
            }

            Vector2 toTarget = target != null ? (Vector2)target.transform.position - body.position : Vector2.zero;
            if (target == null || !target.IsAlive || toTarget.sqrMagnitude > detectionRange * detectionRange)
            {
                if (Phase != EnemyPhase.Idle)
                    SetPhase(EnemyPhase.Idle);
                SetHorizontal(0f);
                return;
            }

            int side = toTarget.x.CompareTo(0f);
            if (side != 0 && side != facing)
            {
                facing = side;
                visual.localScale = new Vector3(facing, 1f, 1f);
            }

            float reach = attack.offset.x + attack.size.x * 0.5f;
            if (Mathf.Abs(toTarget.x) <= reach && Mathf.Abs(toTarget.y - attack.offset.y) <= attack.size.y * 0.5f)
            {
                SetHorizontal(0f);
                hitbox.Reset();
                attackStartedAt = now;
                SetPhase(EnemyPhase.Windup);
                return;
            }

            if (Phase != EnemyPhase.Pursuing)
                SetPhase(EnemyPhase.Pursuing);
            SetHorizontal(Mathf.Abs(toTarget.x) > 0.35f ? facing * approachSpeed * SpeedMultiplier : 0f);
        }

        private void Recover(double now)
        {
            recoveryEndsAt = now + attack.recovery;
            SetPhase(EnemyPhase.Recovering);
        }

        private void SetHorizontal(float velocity) => body.linearVelocity = new Vector2(velocity, body.linearVelocity.y);

        private void SetPhase(EnemyPhase phase)
        {
            Phase = phase;
            warningArea.enabled = phase == EnemyPhase.Windup || phase == EnemyPhase.Striking;
            if (!warningArea.enabled)
                return;

            warningArea.transform.localPosition = new Vector2(attack.offset.x * facing, attack.offset.y);
            Vector3 spriteSize = warningArea.sprite.bounds.size;
            warningArea.transform.localScale = new Vector3(attack.size.x / spriteSize.x, attack.size.y / spriteSize.y, 1f);
            warningArea.color = phase == EnemyPhase.Windup
                ? new Color32(255, 188, 92, 101) : new Color32(255, 97, 110, 162);
        }

        private void OnDefeated()
        {
            SetPhase(EnemyPhase.Defeated);
            if (slowIndicator != null)
                slowIndicator.enabled = false;
            bodyCollider.enabled = false;
            body.simulated = false;
            Destroy(gameObject, 0.20f);
        }
    }
}
