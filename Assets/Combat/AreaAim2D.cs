using System;
using OttMoonrise.Movement;
using UnityEngine;
using UnityEngine.InputSystem;

namespace OttMoonrise.Combat
{
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(25)]
    [RequireComponent(typeof(PlayerCombat2D))]
    public sealed class AreaAim2D : MonoBehaviour
    {
        [SerializeField] private Material previewMaterial;
        [SerializeField] private Sprite markerSprite;
        [SerializeField, Min(0.1f)] private float dragSensitivity = 2.2f;

        private enum Source { None, Cursor, Drag, Direction }
        public enum Outcome { Canceled, Confirmed, Unavailable }

        private PlayerCombat2D combat;
        private CombatInput input;
        private DamageReceiver2D health;
        private PlayerMotor2D motor;
        private Camera aimCamera;
        private Source source;
        private CombatCommand command;
        private InputControl heldControl;
        private Vector2 pointerStart;
        private Vector2 pointerPosition;
        private Vector2 dragOrigin;
        private AimAreaPreview2D preview;

        public bool IsAiming => source != Source.None;
        public bool IsDragging => source == Source.Drag;
        public bool AtMaximumRange { get; private set; }
        public bool OverCancelZone { get; private set; }
        public Vector2 Target { get; private set; }
        public AttackSpec AimedSkill { get; private set; }
        public event Action<Outcome> Ended;

        private void Awake()
        {
            combat = GetComponent<PlayerCombat2D>();
            input = GetComponent<CombatInput>();
            motor = GetComponent<PlayerMotor2D>();
            health = GetComponent<DamageReceiver2D>();
            preview = new AimAreaPreview2D(transform, previewMaterial, markerSprite);
        }

        private void OnEnable()
        {
            input.SkillChanged += ReadSkill;
            input.AimCanceled += Cancel;
            health.Died += Cancel;
        }

        private void OnDisable()
        {
            input.SkillChanged -= ReadSkill;
            input.AimCanceled -= Cancel;
            health.Died -= Cancel;
            Cancel();
            preview.Hide();
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused)
                Cancel();
        }

        private void ReadSkill(CombatCommand slot, InputControl control, bool pressed)
        {
            if (pressed)
            {
                if (Begin(slot, control.device is Keyboard ? Source.Cursor : Source.Direction))
                    heldControl = control;
            }
            else if (IsAiming && heldControl == control && slot == command)
            {
                Confirm();
            }
        }

        public bool BeginDrag(CombatCommand slot, Vector2 screenPoint)
        {
            if (IsAiming)
                return false;
            pointerStart = pointerPosition = screenPoint;
            return Begin(slot, Source.Drag);
        }

        public void MoveDrag(Vector2 screenPoint, bool overCancelZone)
        {
            if (!IsDragging)
                return;
            pointerPosition = screenPoint;
            OverCancelZone = overCancelZone;
            RefreshTarget();
        }

        public void EndDrag()
        {
            if (IsDragging)
                Confirm();
        }

        public void Cancel()
        {
            combat.DiscardConfirmedTarget();
            if (IsAiming)
                End(Outcome.Canceled);
        }

        private bool Begin(CombatCommand slot, Source origin)
        {
            if (IsAiming || combat.Profile.GetSkill(slot) is not { IsTargeted: true } spec)
                return false;
            if (!combat.CanAim(slot))
                return false;
            if (aimCamera == null)
                aimCamera = Camera.main;
            if (aimCamera == null)
                return false;

            command = slot;
            AimedSkill = spec;
            source = origin;
            dragOrigin = (Vector2)transform.position + new Vector2(spec.offset.x * motor.FacingDirection, spec.offset.y);
            combat.PrepareAim();
            RefreshTarget();
            return true;
        }

        private void Confirm()
        {
            if (OverCancelZone)
            {
                End(Outcome.Canceled);
                return;
            }

            RefreshTarget();
            bool confirmed = combat.ConfirmTargetedAttack(command, Target);
            End(confirmed ? Outcome.Confirmed : Outcome.Unavailable);
        }

        private void End(Outcome outcome)
        {
            source = Source.None;
            heldControl = null;
            AimedSkill = null;
            OverCancelZone = false;
            AtMaximumRange = false;
            preview.Hide();
            Ended?.Invoke(outcome);
        }

        private void LateUpdate()
        {
            if (IsAiming)
            {
                RefreshTarget();
                preview.ShowAim(transform.position, Target, AimedSkill, AtMaximumRange, OverCancelZone);
            }
            else if (combat.CurrentAttack is { IsTargeted: true } spec && combat.Elapsed < spec.Preparation + spec.active)
            {
                preview.ShowCommitted(combat.AttackTarget, spec, spec.IsActive(combat.Elapsed));
            }
            else
            {
                preview.Hide();
            }
        }

        private void RefreshTarget()
        {
            Vector2 desired = dragOrigin;
            if (source == Source.Cursor && Mouse.current != null)
                desired = WorldPoint(Mouse.current.position.ReadValue());
            else if (IsDragging)
                desired += (WorldPoint(pointerPosition) - WorldPoint(pointerStart)) * dragSensitivity;

            Vector2 center = transform.position;
            Vector2 offset = desired - center;
            float radius = AimedSkill.aimRange;
            AtMaximumRange = offset.sqrMagnitude >= radius * radius;
            Target = center + Vector2.ClampMagnitude(offset, radius);
        }

        private Vector2 WorldPoint(Vector2 screenPoint)
        {
            // World positions come from the gameplay plane, independent of the camera's distance.
            Ray ray = aimCamera.ScreenPointToRay(screenPoint);
            var plane = new Plane(Vector3.forward, transform.position);
            return plane.Raycast(ray, out float distance) ? ray.GetPoint(distance) : transform.position;
        }
    }
}
