using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace OttMoonrise.Combat
{
    [DisallowMultipleComponent]
    public sealed class DragAimButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler,
        IInitializePotentialDragHandler, IDragHandler
    {
        private AreaAim2D aim;
        private CombatCommand command;
        private RectTransform cancelZone;
        private int? heldPointer;

        public void Bind(AreaAim2D targeter, CombatCommand slot, RectTransform cancelArea)
        {
            aim = targeter;
            command = slot;
            cancelZone = cancelArea;
            aim.Ended += ClearPointer;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (!heldPointer.HasValue && eventData.button == PointerEventData.InputButton.Left
                && aim.BeginDrag(command, eventData.position))
                heldPointer = eventData.pointerId;
        }

        public void OnInitializePotentialDrag(PointerEventData eventData) => eventData.useDragThreshold = false;

        public void OnDrag(PointerEventData eventData)
        {
            if (heldPointer == eventData.pointerId)
                UpdateDrag(eventData);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (heldPointer != eventData.pointerId)
                return;
            heldPointer = null;
            if (WasCanceled(eventData))
            {
                aim.Cancel();
                return;
            }

            UpdateDrag(eventData);
            aim.EndDrag();
        }

        private void OnDisable()
        {
            if (!heldPointer.HasValue)
                return;
            heldPointer = null;
            if (aim != null && aim.IsDragging)
                aim.Cancel();
        }

        private void OnDestroy()
        {
            if (aim != null)
                aim.Ended -= ClearPointer;
        }

        private void ClearPointer(AreaAim2D.Outcome _) => heldPointer = null;

        private void UpdateDrag(PointerEventData data)
        {
            bool inside = RectTransformUtility.RectangleContainsScreenPoint(cancelZone, data.position, data.pressEventCamera);
            aim.MoveDrag(data.position, inside);
        }

        internal static bool WasCanceled(PointerEventData data)
        {
            if (data is ExtendedPointerEventData extended && extended.device is Touchscreen touch)
            {
                foreach (var contact in touch.touches)
                    if (contact.touchId.ReadValue() == extended.touchId)
                        return contact.phase.ReadValue() == TouchPhase.Canceled;
            }
            return false;
        }
    }
}
