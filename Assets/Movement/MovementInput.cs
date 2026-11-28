using UnityEngine;
using UnityEngine.InputSystem;

namespace OttMoonrise.Movement
{
    [DisallowMultipleComponent]
    public sealed class MovementInput : MonoBehaviour
    {
        [SerializeField] private InputActionAsset actions;

        private InputActionAsset playerActions;
        private InputActionMap movement;
        private InputAction move;
        private InputAction sprint;
        private InputAction jump;
        private InputAction dash;
        private bool jumpPressed;
        private int jumpDirection;
        private bool jumpReleased;
        private bool dashPressed;
        public float Horizontal => move?.ReadValue<float>() ?? 0f;

        private void Awake()
        {
            // Disabling one player must not disable the shared action asset.
            playerActions = Instantiate(actions);
            movement = playerActions.FindActionMap("Movement", throwIfNotFound: true);
            move = movement.FindAction("Move", throwIfNotFound: true);
            sprint = movement.FindAction("Sprint", throwIfNotFound: true);
            jump = movement.FindAction("Jump", throwIfNotFound: true);
            dash = movement.FindAction("Dash", throwIfNotFound: true);
        }

        private void OnEnable()
        {
            jump.performed += OnJumpPressed;
            jump.canceled += OnJumpReleased;
            dash.performed += OnDashPressed;
            movement.Enable();
        }

        private void OnDisable()
        {
            jump.performed -= OnJumpPressed;
            jump.canceled -= OnJumpReleased;
            dash.performed -= OnDashPressed;
            movement.Disable();
            jumpPressed = jumpReleased = dashPressed = false;
        }

        private void OnDestroy()
        {
            Destroy(playerActions);
        }

        internal MovementCommands Consume()
        {
            var commands = new MovementCommands(
                Horizontal, sprint.IsPressed(), jump.IsPressed(),
                jumpPressed, jumpDirection, jumpReleased, dashPressed);
            jumpPressed = jumpReleased = dashPressed = false;
            return commands;
        }

        private void OnJumpPressed(InputAction.CallbackContext context)
        {
            jumpPressed = true;
            jumpDirection = move.ReadValue<float>().CompareTo(0f);
        }

        private void OnJumpReleased(InputAction.CallbackContext context) => jumpReleased = true;
        private void OnDashPressed(InputAction.CallbackContext context) => dashPressed = true;
    }

    internal readonly struct MovementCommands
    {
        public readonly float Horizontal;
        public readonly bool SprintHeld;
        public readonly bool JumpHeld;
        public readonly bool JumpPressed;
        public readonly int JumpDirection;
        public readonly bool JumpReleased;
        public readonly bool DashPressed;

        public MovementCommands(float horizontal, bool sprintHeld, bool jumpHeld,
            bool jumpPressed, int jumpDirection, bool jumpReleased, bool dashPressed)
        {
            Horizontal = Mathf.Clamp(horizontal, -1f, 1f);
            SprintHeld = sprintHeld;
            JumpHeld = jumpHeld;
            JumpPressed = jumpPressed;
            JumpDirection = jumpDirection;
            JumpReleased = jumpReleased;
            DashPressed = dashPressed;
        }
    }
}
