using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.OnScreen;
using UnityEngine.UI;

namespace OttMoonrise.Combat
{
    public enum CombatCommand
    {
        Basic,
        ShadowSlash,
        ScytheDance,
        FatalEclipse
    }

    [DisallowMultipleComponent]
    public sealed class CombatInput : MonoBehaviour
    {
        [SerializeField] private InputActionAsset actions;
        private InputActionAsset playerActions;
        private InputActionMap combat;
        private InputAction basic;
        private InputAction mouseBasic;
        private bool mouseBasicHeld;
        private bool gamepadBasicHeld;
        private EventSystem pointerEventSystem;
        private PointerEventData pointer;
        private readonly List<RaycastResult> pointerHits = new List<RaycastResult>(8);

        public event Action<CombatCommand> Pressed;
        public event Action<InputControl, bool> BasicChanged;
        public event Action<CombatCommand, InputControl, bool> SkillChanged;
        public event Action AimCanceled;
        private bool BasicHeld => gamepadBasicHeld || mouseBasicHeld;

        private void Awake()
        {
            // Each player owns its action state, including when class changes replace a live player.
            playerActions = InputActionAsset.FromJson(actions.ToJson());
            combat = playerActions.FindActionMap("Combat", true);
            basic = combat.FindAction("Basic", true);
            mouseBasic = combat.FindAction("MouseBasic", true);
        }

        private void OnEnable()
        {
            combat.actionTriggered += ForwardCommand;
            combat.Enable();
        }

        private void OnDisable()
        {
            combat.actionTriggered -= ForwardCommand;
            combat.Disable();
            mouseBasicHeld = gamepadBasicHeld = false;
        }

        private void OnDestroy() => Destroy(playerActions);

        private void ForwardCommand(InputAction.CallbackContext context)
        {
            if (context.action == mouseBasic || context.action == basic)
            {
                bool wasHeld = BasicHeld;
                bool isMouse = context.action == mouseBasic;
                if (context.canceled)
                {
                    bool sourceHeld = isMouse ? mouseBasicHeld : gamepadBasicHeld;
                    if (isMouse)
                        mouseBasicHeld = false;
                    else
                        gamepadBasicHeld = false;
                    if (sourceHeld)
                        BasicChanged?.Invoke(context.control, false);
                }
                else if (context.performed)
                {
                    if (isMouse)
                        mouseBasicHeld = context.control.device is Mouse mouse && !IsOverCombatUi(mouse);
                    else
                        gamepadBasicHeld = true;
                    if (isMouse ? mouseBasicHeld : gamepadBasicHeld)
                        BasicChanged?.Invoke(context.control, true);
                    if (!wasHeld && BasicHeld)
                        Pressed?.Invoke(CombatCommand.Basic);
                }

                return;
            }

            if (context.action.name == "CancelAim")
            {
                if (context.performed)
                    AimCanceled?.Invoke();
                return;
            }

            if (!context.performed && !context.canceled)
                return;

            CombatCommand command;
            switch (context.action.name)
            {
                case "ShadowSlash": command = CombatCommand.ShadowSlash; break;
                case "ScytheDance": command = CombatCommand.ScytheDance; break;
                case "FatalEclipse": command = CombatCommand.FatalEclipse; break;
                default: return;
            }
            SkillChanged?.Invoke(command, context.control, context.performed);
            if (context.performed)
                Pressed?.Invoke(command);
        }

        private bool IsOverCombatUi(Mouse mouse)
        {
            var events = EventSystem.current;
            if (events == null)
                return false;

            // The UI input module may not have processed this press yet.
            if (pointerEventSystem != events)
            {
                pointerEventSystem = events;
                pointer = new PointerEventData(events);
            }

            pointer.position = mouse.position.ReadValue();
            events.RaycastAll(pointer, pointerHits);
            var hit = pointerHits.Count > 0 ? pointerHits[0].gameObject : null;
            bool overTouchControl = hit != null && (hit.GetComponentInParent<OnScreenControl>() != null
                || hit.GetComponentInParent<DragAimButton>() != null
                || hit.GetComponentInParent<BasicAimButton>() != null
                || hit.GetComponentInParent<Button>() != null);
            pointerHits.Clear();
            return overTouchControl;
        }
    }
}
