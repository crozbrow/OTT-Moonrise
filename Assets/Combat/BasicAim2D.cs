using OttMoonrise.Movement;
using UnityEngine;
using UnityEngine.InputSystem;

namespace OttMoonrise.Combat
{
    [DisallowMultipleComponent]
    public sealed class BasicAim2D : MonoBehaviour
    {
        private PlayerCombat2D combat;
        private CombatInput input;
        private PlayerMotor2D motor;
        private MovementInput movement;
        private Camera aimCamera;
        private InputControl heldControl;
        private int? heldPointer;
        private Vector2 dragStart;
        private Vector2 dragPosition;
        private double pressedAt;

        private bool IsHeld => heldControl != null || heldPointer.HasValue;
        public bool IsAiming => IsHeld && Time.timeAsDouble - pressedAt >= combat.Profile.basicAimHoldTime;
        public Vector2 Direction => ResolveDirection();

        private void Awake()
        {
            combat = GetComponent<PlayerCombat2D>();
            input = GetComponent<CombatInput>();
            motor = GetComponent<PlayerMotor2D>();
            movement = GetComponent<MovementInput>();
        }

        private void OnEnable()
        {
            input.BasicChanged += ReadButton;
            input.AimCanceled += Cancel;
        }

        private void OnDisable()
        {
            input.BasicChanged -= ReadButton;
            input.AimCanceled -= Cancel;
            Cancel();
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused)
                Cancel();
        }

        private void ReadButton(InputControl control, bool pressed)
        {
            if (pressed)
            {
                if (!IsHeld && combat.CanAimBasic)
                {
                    heldControl = control;
                    pressedAt = Time.timeAsDouble;
                }
            }
            else if (control == heldControl)
                Release();
        }

        internal void BeginDrag(int pointer, Vector2 position)
        {
            if (IsHeld || !combat.CanAimBasic)
                return;

            heldPointer = pointer;
            dragStart = dragPosition = position;
            pressedAt = Time.timeAsDouble;
        }

        internal void MoveDrag(int pointer, Vector2 position)
        {
            if (heldPointer == pointer)
                dragPosition = position;
        }

        internal void EndDrag(int pointer, Vector2 position, bool canceled)
        {
            if (heldPointer != pointer)
                return;

            dragPosition = position;
            if (canceled)
                Cancel();
            else
                Release();
        }

        internal void CancelDrag()
        {
            if (heldPointer.HasValue)
                Cancel();
        }

        internal void Cancel()
        {
            heldControl = null;
            heldPointer = null;
        }

        private void Release()
        {
            Vector2 direction = ResolveDirection();
            Cancel();
            combat.QueueBasicShot(direction);
        }

        private Vector2 ResolveDirection()
        {
            int horizontal = movement.Horizontal.CompareTo(0f);
            Vector2 fallback = Vector2.right * (horizontal == 0 ? motor.FacingDirection : horizontal);
            if (!IsAiming)
                return fallback;

            Vector2 direction = Vector2.zero;
            if (heldPointer.HasValue)
            {
                float scale = combat.Profile.basicDragSensitivity / Mathf.Max(1, Mathf.Min(Screen.width, Screen.height));
                direction = (dragPosition - dragStart) * scale;
                float deadZone = combat.Profile.basicDragDeadZone;
                if (direction.sqrMagnitude <= deadZone * deadZone)
                    return fallback;
            }
            else if (heldControl?.device is Mouse mouse)
            {
                if (aimCamera == null)
                    aimCamera = Camera.main;
                if (aimCamera != null)
                {
                    Ray ray = aimCamera.ScreenPointToRay(mouse.position.ReadValue());
                    var plane = new Plane(Vector3.forward, transform.position);
                    if (plane.Raycast(ray, out float distance))
                        direction = (Vector2)ray.GetPoint(distance) - combat.BasicShotOrigin;
                }
            }

            return direction.sqrMagnitude > 0.000001f ? direction.normalized : fallback;
        }
    }
}
