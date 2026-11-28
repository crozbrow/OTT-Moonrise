using System;
using UnityEngine;

namespace OttMoonrise.Movement
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody2D), typeof(Collider2D), typeof(MovementInput))]
    public sealed class PlayerMotor2D : MonoBehaviour
    {
        private const float DashDistanceTolerance = 0.0001f;

        [SerializeField] private MovementSettings settings;
        [SerializeField] private LayerMask terrainLayers = ~0;
        [SerializeField] private Transform visual;

        private readonly ContactPoint2D[] contacts = new ContactPoint2D[16];
        private Rigidbody2D body;
        private Collider2D playerCollider;
        private MovementInput input;
        private Vector3 visualScale;

        private float coyoteRemaining;
        private float jumpBufferRemaining;
        private int bufferedWallJumpDirection;
        private float wallControlRemaining;
        private float wallCoyoteRemaining;
        private int wallJumpSide;
        private int spentWallSide;
        private double dashRechargeEndsAt;
        private double dashInvulnerabilityEndsAt;
        private float dashDistanceRemaining;
        private float dashStepStartX;
        private float dashStepDistance;
        private bool canCutJump;
        private int dashDirection;
        private double knockbackEndsAt;

        public bool IsGrounded { get; private set; }
        public bool IsWallSliding { get; private set; }
        public bool IsDashing { get; private set; }
        public int FacingDirection { get; private set; } = 1;
        public int MaxDashCharges { get; private set; }
        public int DashCharges { get; private set; }
        public bool IsDashRecharging => dashRechargeEndsAt > 0d;
        public float DashCooldownRemaining => (float)Math.Max(0d, dashRechargeEndsAt - Time.fixedTimeAsDouble);
        public bool IsDashInvulnerable => IsDashing && Time.fixedTimeAsDouble < dashInvulnerabilityEndsAt;
        public Func<bool> DashPermission { private get; set; }
        public float? HorizontalMotionOverride { private get; set; }

        public event Action DashStarted;
        public event Action DashEnded;
        public event Action DashRecharged;

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            playerCollider = GetComponent<Collider2D>();
            input = GetComponent<MovementInput>();
            MaxDashCharges = Mathf.Max(1, settings.maxDashCharges);
            DashCharges = MaxDashCharges;
            // The motor applies gravity so it can cap falling and wall-slide speeds.
            body.gravityScale = 0f;

            if (visual != null)
                visualScale = visual.localScale;
        }

        private void OnDisable()
        {
            if (!IsDashing)
                return;

            body.linearVelocity = Vector2.zero;
            EndDash();
        }

        private void FixedUpdate()
        {
            float deltaTime = Time.fixedDeltaTime;
            MovementCommands commands = input.Consume();
            Vector2 velocity = body.linearVelocity;
            int moveDirection = commands.Horizontal.CompareTo(0f);
            ReadContacts(velocity.y, out bool wallOnLeft, out bool wallOnRight);
            UpdateWallJumpContact(wallOnLeft, wallOnRight, deltaTime);

            coyoteRemaining = IsGrounded ? settings.coyoteTime : coyoteRemaining - deltaTime;
            jumpBufferRemaining = commands.JumpPressed
                ? settings.jumpBufferTime : jumpBufferRemaining - deltaTime;
            if (commands.JumpPressed)
                bufferedWallJumpDirection = commands.JumpDirection;

            // Reject only the wall attempt. The same press may still buffer a landing jump.
            if ((wallOnLeft && wallOnRight) || (wallJumpSide != 0 && bufferedWallJumpDirection != -wallJumpSide))
                bufferedWallJumpDirection = 0;

            wallControlRemaining -= deltaTime;
            IsWallSliding = false;
            RestoreDashCharges();

            float speed = commands.SprintHeld ? settings.runSpeed : settings.walkSpeed;
            if (IsDashing)
            {
                float advance = (body.position.x - dashStepStartX) * dashDirection;
                // Use the solved position and stop if a solid body cut the previous step short.
                dashDistanceRemaining -= Mathf.Max(0f, advance);
                if (dashDistanceRemaining > DashDistanceTolerance
                    && advance >= dashStepDistance - DashDistanceTolerance
                    && !HasWall(dashDirection, wallOnLeft, wallOnRight))
                {
                    AdvanceDash(deltaTime);
                    return;
                }

                velocity.x = 0f;
                body.linearVelocity = velocity;
                EndDash();
            }

            if (moveDirection != 0 && wallControlRemaining <= 0f)
                Face(moveDirection);

            int desiredDashDirection = moveDirection == 0 ? FacingDirection : moveDirection;
            if (commands.DashPressed && !HasWall(desiredDashDirection, wallOnLeft, wallOnRight)
                && TryStartDash(desiredDashDirection, deltaTime))
                return;

            if (wallControlRemaining <= 0f && Time.fixedTimeAsDouble >= knockbackEndsAt)
            {
                float targetSpeed = commands.Horizontal * speed;
                bool slowingDown = moveDirection == 0
                    || (Mathf.Sign(velocity.x) == moveDirection && Mathf.Abs(velocity.x) > Mathf.Abs(targetSpeed));
                float rate = slowingDown ? settings.deceleration : settings.acceleration;
                float control = IsGrounded ? 1f : settings.airControl;
                velocity.x = Mathf.MoveTowards(velocity.x, targetSpeed, rate * control * deltaTime);
                if (HorizontalMotionOverride.HasValue)
                    velocity.x = HorizontalMotionOverride.Value;
            }

            if (canCutJump && (commands.JumpReleased || !commands.JumpHeld))
            {
                if (velocity.y > 0f)
                    velocity.y *= settings.jumpReleaseMultiplier;

                canCutJump = false;
            }

            if (commands.JumpPressed || jumpBufferRemaining > 0f)
            {
                if (wallJumpSide != 0 && bufferedWallJumpDirection == -wallJumpSide)
                {
                    int jumpDirection = -wallJumpSide;
                    spentWallSide = wallJumpSide;
                    wallJumpSide = 0;
                    wallCoyoteRemaining = 0f;

                    velocity.x = jumpDirection * settings.wallJumpHorizontalSpeed;
                    wallControlRemaining = settings.wallJumpControlLock;
                    Face(jumpDirection);
                    BeginJump(ref velocity, settings.wallJumpVerticalSpeed, commands.JumpHeld);
                }
                else if (IsGrounded || coyoteRemaining > 0f)
                {
                    BeginJump(ref velocity, settings.jumpSpeed, commands.JumpHeld);
                }
            }

            float gravity = velocity.y > 0f ? settings.riseGravity : settings.fallGravity;
            IsWallSliding = !IsGrounded && velocity.y <= 0f && HasWall(moveDirection, wallOnLeft, wallOnRight);
            float fallLimit = IsWallSliding ? settings.wallSlideSpeed : settings.maxFallSpeed;
            velocity.y = Mathf.Max(velocity.y - gravity * deltaTime, -fallLimit);
            if (velocity.y <= 0f)
                canCutJump = false;

            body.linearVelocity = velocity;
        }

        private void ReadContacts(float verticalSpeed, out bool wallOnLeft, out bool wallOnRight)
        {
            IsGrounded = wallOnLeft = wallOnRight = false;
            var filter = new ContactFilter2D();
            filter.SetLayerMask(terrainLayers);
            int count = playerCollider.GetContacts(filter, contacts);
            for (int index = 0; index < count; index++)
            {
                Vector2 normal = contacts[index].normal;
                IsGrounded |= verticalSpeed <= 0f && normal.y >= 0.65f;
                wallOnLeft |= normal.x >= 0.85f;
                wallOnRight |= normal.x <= -0.85f;
            }
        }

        private static bool HasWall(int direction, bool wallOnLeft, bool wallOnRight)
        {
            return (direction < 0 && wallOnLeft) || (direction > 0 && wallOnRight);
        }

        private void UpdateWallJumpContact(bool wallOnLeft, bool wallOnRight, float deltaTime)
        {
            if (IsGrounded)
            {
                wallJumpSide = 0;
                spentWallSide = 0;
                wallCoyoteRemaining = 0f;
                return;
            }

            // A jump consumes that wall until the player breaks contact with it.
            if (!HasWall(spentWallSide, wallOnLeft, wallOnRight))
                spentWallSide = 0;

            if (wallOnLeft && wallOnRight)
            {
                wallJumpSide = 0;
                wallCoyoteRemaining = 0f;
                return;
            }

            bool leftAvailable = wallOnLeft && spentWallSide != -1;
            bool rightAvailable = wallOnRight && spentWallSide != 1;
            if (leftAvailable || rightAvailable)
            {
                wallJumpSide = leftAvailable ? -1 : 1;
                wallCoyoteRemaining = settings.wallCoyoteTime;
                return;
            }

            wallCoyoteRemaining -= deltaTime;
            if (wallCoyoteRemaining <= 0f)
                wallJumpSide = 0;
        }

        private void BeginJump(ref Vector2 velocity, float jumpSpeed, bool held)
        {
            velocity.y = held ? jumpSpeed : jumpSpeed * settings.jumpReleaseMultiplier;
            canCutJump = held;
            IsGrounded = false;
            coyoteRemaining = 0f;
            jumpBufferRemaining = 0f;
            bufferedWallJumpDirection = 0;
        }

        private bool TryStartDash(int direction, float deltaTime)
        {
            if (DashCharges == 0 || (DashPermission != null && !DashPermission()))
                return false;

            float distance = playerCollider.bounds.size.x * Mathf.Clamp(settings.dashDistanceMultiplier, 0f, 5f);
            if (distance <= DashDistanceTolerance || settings.dashSpeed <= 0f)
                return false;

            double now = Time.fixedTimeAsDouble;
            if (!IsDashRecharging)
                dashRechargeEndsAt = now + settings.dashCooldown;

            DashCharges--;
            IsDashing = true;
            dashDirection = direction;
            dashDistanceRemaining = distance;
            dashInvulnerabilityEndsAt = now + settings.dashInvulnerabilityDuration;
            wallControlRemaining = 0f;
            canCutJump = false;
            Face(direction);
            AdvanceDash(deltaTime);
            DashStarted?.Invoke();
            return true;
        }

        public void ApplyKnockback(Vector2 velocity, float duration)
        {
            body.linearVelocity = velocity;
            knockbackEndsAt = Time.fixedTimeAsDouble + duration;
        }

        private void AdvanceDash(float deltaTime)
        {
            dashStepStartX = body.position.x;
            float speed = Mathf.Min(settings.dashSpeed, Physics2D.maxTranslationSpeed);
            dashStepDistance = Mathf.Min(speed * deltaTime, dashDistanceRemaining);
            body.linearVelocity = new Vector2(dashDirection * dashStepDistance / deltaTime, 0f);
        }

        private void EndDash()
        {
            IsDashing = false;
            dashInvulnerabilityEndsAt = 0d;
            DashEnded?.Invoke();
        }

        private void RestoreDashCharges()
        {
            if (!IsDashRecharging || Time.fixedTimeAsDouble + 0.000001d < dashRechargeEndsAt)
                return;

            DashCharges = MaxDashCharges;
            dashRechargeEndsAt = 0d;
            DashRecharged?.Invoke();
        }

        private void Face(int direction)
        {
            if (FacingDirection == direction)
                return;

            FacingDirection = direction;
            if (visual != null)
                visual.localScale = new Vector3(visualScale.x * direction, visualScale.y, visualScale.z);
        }
    }
}
