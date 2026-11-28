using UnityEngine;

namespace OttMoonrise.Movement
{
    [CreateAssetMenu(menuName = "OTT Moonrise/Movement Settings")]
    public sealed class MovementSettings : ScriptableObject
    {
        [Header("Horizontal Movement")]
        [Min(0f)] public float walkSpeed = 5.5f;
        [Min(0f)] public float runSpeed = 8.5f;
        [Min(0f)] public float acceleration = 75f;
        [Min(0f)] public float deceleration = 95f;
        [Range(0f, 1f)] public float airControl = 0.78f;

        [Header("Jump")]
        [Min(0f)] public float jumpSpeed = 12.8f;
        [Min(0f)] public float riseGravity = 32f;
        [Min(0f)] public float fallGravity = 45f;
        [Min(0f)] public float maxFallSpeed = 19f;
        [Range(0f, 1f)] public float jumpReleaseMultiplier = 0.45f;
        [Min(0f)] public float coyoteTime = 0.1f;
        [Min(0f)] public float jumpBufferTime = 0.12f;

        [Header("Wall Movement")]
        [Min(0f)] public float wallSlideSpeed = 2.8f;
        [Min(0f)] public float wallJumpHorizontalSpeed = 10f;
        [Min(0f)] public float wallJumpVerticalSpeed = 12.5f;
        [Min(0f)] public float wallJumpControlLock = 0.14f;
        [Min(0f)] public float wallCoyoteTime = 0.1f;

        [Header("Dash")]
        [Min(1)] public int maxDashCharges = 2;
        [Min(0.01f)] public float dashCooldown = 2f;
        [Range(0.1f, 5f)] public float dashDistanceMultiplier = 5f;
        [Min(0.01f)] public float dashSpeed = 19f;
        [Min(0f)] public float dashInvulnerabilityDuration = 0.17f;
    }
}
