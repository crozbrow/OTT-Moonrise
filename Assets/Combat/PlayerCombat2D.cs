using System;
using OttMoonrise.Movement;
using UnityEngine;

namespace OttMoonrise.Combat
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CombatInput), typeof(PlayerMotor2D), typeof(DamageReceiver2D))]
    [DefaultExecutionOrder(10)]
    public sealed class PlayerCombat2D : MonoBehaviour
    {
        [SerializeField] private CombatProfile profile;

        private readonly CombatHitbox2D hitbox = new CombatHitbox2D();
        private readonly double[] cooldownEnds = new double[4];
        private PlayerMotor2D motor;
        private CombatInput input;
        private DamageReceiver2D health;
        private Rigidbody2D body;
        private RangedAttacks2D ranged;
        private AreaAim2D aim;
        private CombatCommand? bufferedCommand;
        private Vector2? bufferedTarget;
        private Vector2 bufferedShotDirection;
        private Vector2 shotDirection;
        private double bufferExpiresAt;
        private double comboExpiresAt;
        private double actionStartedAt;
        private double nextDirectionalBasicAt;
        private int nextBasic;
        private bool attackDelivered;

        public CombatProfile Profile => profile;
        public AttackSpec CurrentAttack { get; private set; }
        public CombatCommand CurrentCommand { get; private set; }
        public int ComboStep { get; private set; }
        public int AttackFacing { get; private set; }
        public Vector2 AttackOrigin { get; private set; }
        public Vector2 AttackTarget { get; private set; }
        public AreaAim2D Aim => aim;
        public BasicAim2D BasicAim { get; private set; }
        public Vector2 BasicShotOrigin => body.position + Vector2.up * profile.basicCombo[0].offset.y;
        internal bool CanAimBasic => isActiveAndEnabled && health.IsAlive && !motor.IsDashing
            && (aim == null || !aim.IsAiming);
        public float Elapsed => (float)(Time.fixedTimeAsDouble - actionStartedAt);
        public event Action<CombatCommand, int> AttackStarted;
        public event Action<int> HitsLanded;
        public event Action<CombatCommand> SkillOnCooldown;

        private void Awake()
        {
            motor = GetComponent<PlayerMotor2D>();
            input = GetComponent<CombatInput>();
            health = GetComponent<DamageReceiver2D>();
            body = GetComponent<Rigidbody2D>();
            ranged = GetComponent<RangedAttacks2D>();
            aim = GetComponent<AreaAim2D>();
            if (profile.UsesDirectionalBasic)
                BasicAim = gameObject.AddComponent<BasicAim2D>();
        }

        private void OnEnable()
        {
            input.Pressed += Buffer;
            if (ranged != null)
                ranged.HitsLanded += ReportHits;
            motor.DashPermission = CanDash;
            motor.DashStarted += OnDashStarted;
            motor.DashEnded += ExtendCombo;
            health.Died += OnDefeated;
        }

        private void OnDisable()
        {
            input.Pressed -= Buffer;
            if (ranged != null)
                ranged.HitsLanded -= ReportHits;
            motor.DashPermission = null;
            motor.DashStarted -= OnDashStarted;
            motor.DashEnded -= ExtendCombo;
            health.Died -= OnDefeated;
            FinishAttack();
            bufferedCommand = null;
            bufferedTarget = null;
            BasicAim?.Cancel();
        }

        public float CooldownRemaining(CombatCommand command)
        {
            return (float)Math.Max(0d, cooldownEnds[(int)command] - Time.fixedTimeAsDouble);
        }

        private void Buffer(CombatCommand command)
        {
            if (!health.IsAlive || bufferedTarget.HasValue || (aim != null && aim.IsAiming)
                || profile.GetSkill(command) is { IsTargeted: true })
                return;
            if (command == CombatCommand.Basic && profile.UsesDirectionalBasic)
                return;

            if (CooldownRemaining(command) > 0f)
            {
                SkillOnCooldown?.Invoke(command);
                return;
            }

            bufferedCommand = command;
            bufferExpiresAt = Time.timeAsDouble + profile.attackBuffer;
        }

        internal bool CanAim(CombatCommand command)
        {
            if (!isActiveAndEnabled || !health.IsAlive)
                return false;
            if (CooldownRemaining(command) > 0f)
            {
                SkillOnCooldown?.Invoke(command);
                return false;
            }
            return profile.GetSkill(command).allowInAir || motor.IsGrounded;
        }

        internal void PrepareAim()
        {
            BasicAim?.Cancel();
            if (bufferedCommand == CombatCommand.Basic)
                bufferedCommand = null;
        }

        internal bool ConfirmTargetedAttack(CombatCommand command, Vector2 target)
        {
            if (!CanAim(command) || motor.IsDashing || !CanStart(command))
                return false;
            bufferedCommand = command;
            bufferedTarget = target;
            bufferExpiresAt = Time.timeAsDouble + profile.attackBuffer;
            // Commit the burst on release, before another input can cancel or replace the target.
            if (profile.GetSkill(command).IsTargetedBurst)
                TryStartAttack(command, Time.timeAsDouble);
            return true;
        }

        internal void DiscardConfirmedTarget()
        {
            if (!bufferedTarget.HasValue)
                return;
            bufferedCommand = null;
            bufferedTarget = null;
        }

        internal void QueueBasicShot(Vector2 direction)
        {
            if (!CanAimBasic || (bufferedCommand.HasValue && bufferedCommand != CombatCommand.Basic))
                return;
            bufferedCommand = CombatCommand.Basic;
            bufferedShotDirection = direction;
            bufferExpiresAt = Time.timeAsDouble + profile.attackBuffer;
        }

        private bool CanDash()
        {
            return health.IsAlive && (CurrentAttack == null || Elapsed >= CurrentAttack.Duration || CurrentAttack.CanCancel(Elapsed));
        }

        private void FixedUpdate()
        {
            if (!health.IsAlive)
                return;

            if (CurrentAttack != null && Elapsed >= CurrentAttack.Duration)
                FinishAttack();

            double now = Time.fixedTimeAsDouble;
            if (bufferedCommand.HasValue && now > bufferExpiresAt)
            {
                bufferedCommand = null;
                bufferedTarget = null;
            }

            if (motor.IsDashing)
                return;

            if (bufferedCommand.HasValue)
                TryStartAttack(bufferedCommand.Value, now);

            bool active = CurrentAttack != null && CurrentAttack.IsActive(Elapsed);
            motor.HorizontalMotionOverride = active && CurrentAttack.lungeSpeed > 0f
                ? AttackFacing * CurrentAttack.lungeSpeed : null;
            if (!active)
                return;

            ResolveAttack();
        }

        private void ResolveAttack()
        {
            AttackSpec attack = CurrentAttack;
            Vector2 origin = attack.anchorArea ? AttackOrigin : body.position;
            if (attack.IsTargeted)
            {
                if ((attack.DropsMeteor || attack.IsTargetedBurst) && attackDelivered)
                    return;
                attackDelivered = true;
                int hits = attack.impactRadius > 0f
                    ? hitbox.Blast(AttackTarget, attack.impactRadius, AttackFacing, attack, health)
                    : hitbox.StrikeBox(AttackTarget, AttackTarget, AttackFacing, attack, health);
                ReportHits(hits);
            }
            else if (attack.projectile == null)
                ReportHits(hitbox.Strike(origin, AttackFacing, attack, health));
            else if (!attackDelivered)
            {
                attackDelivered = true;
                if (CurrentCommand == CombatCommand.Basic && profile.UsesDirectionalBasic)
                    ranged.LaunchDirectional(BasicShotOrigin, shotDirection, AttackFacing, attack);
                else
                    ranged.Launch(origin + new Vector2(0f, attack.offset.y), AttackFacing, attack);
            }
        }

        private void ReportHits(int hits)
        {
            if (hits > 0)
                HitsLanded?.Invoke(hits);
        }

        private void TryStartAttack(CombatCommand command, double now)
        {
            bool basic = command == CombatCommand.Basic;
            bool directional = basic && profile.UsesDirectionalBasic;
            if (!CanStart(command))
                return;
            if (directional && now < nextDirectionalBasicAt)
                return;

            if (CurrentAttack == null && now > comboExpiresAt)
                nextBasic = 0;

            if (basic && (profile.basicCombo == null || profile.basicCombo.Length == 0))
                return;

            AttackSpec attack = basic
                ? profile.basicCombo[directional ? 0 : nextBasic]
                : profile.GetSkill(command);
            if (attack == null || (!attack.allowInAir && !motor.IsGrounded))
                return;
            if (attack.IsTargeted && !bufferedTarget.HasValue)
                return;

            if (CurrentAttack != null)
                FinishAttack();

            bufferedCommand = null;
            AttackTarget = bufferedTarget.GetValueOrDefault();
            bufferedTarget = null;
            attackDelivered = false;
            if (!basic)
                BasicAim?.Cancel();
            if (directional)
            {
                shotDirection = bufferedShotDirection;
                nextDirectionalBasicAt = now + profile.basicMinimumInterval;
            }
            CurrentAttack = attack;
            CurrentCommand = command;
            actionStartedAt = now;
            AttackFacing = motor.FacingDirection;
            AttackOrigin = body.position;
            hitbox.Reset();
            ComboStep = basic ? nextBasic + 1 : 0;
            if (basic)
                nextBasic = (nextBasic + 1) % profile.basicCombo.Length;
            else
                cooldownEnds[(int)command] = now + attack.cooldown;

            AttackStarted?.Invoke(command, ComboStep);
        }

        private bool CanStart(CombatCommand command) => CurrentAttack == null || Elapsed >= CurrentAttack.Duration
            || (command != CombatCommand.Basic && CurrentCommand == CombatCommand.Basic && CurrentAttack.CanCancel(Elapsed));

        private void FinishAttack()
        {
            if (CurrentAttack != null)
                ExtendCombo();
            CurrentAttack = null;
            ComboStep = 0;
            motor.HorizontalMotionOverride = null;
        }

        private void ExtendCombo() => comboExpiresAt = Time.fixedTimeAsDouble + profile.comboWindow;

        private void OnDashStarted()
        {
            DiscardConfirmedTarget();
            if (BasicAim != null)
                PrepareAim();
            if (CurrentAttack == null && Time.fixedTimeAsDouble > comboExpiresAt)
                nextBasic = 0;
            FinishAttack();
        }

        private void OnDefeated()
        {
            BasicAim?.Cancel();
            FinishAttack();
            bufferedCommand = null;
            bufferedTarget = null;
            motor.enabled = false;
            body.linearVelocity = Vector2.zero;
        }
    }
}
