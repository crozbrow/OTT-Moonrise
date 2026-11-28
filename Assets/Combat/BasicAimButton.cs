using UnityEngine;
using UnityEngine.EventSystems;

namespace OttMoonrise.Combat
{
    [DisallowMultipleComponent]
    public sealed class BasicAimButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler,
        IInitializePotentialDragHandler, IDragHandler
    {
        private BasicAim2D aim;

        internal void Bind(BasicAim2D target) => aim = target;

        public void OnPointerDown(PointerEventData data)
        {
            if (data.button == PointerEventData.InputButton.Left)
                aim.BeginDrag(data.pointerId, data.position);
        }

        public void OnInitializePotentialDrag(PointerEventData data) => data.useDragThreshold = false;

        public void OnDrag(PointerEventData data) => aim.MoveDrag(data.pointerId, data.position);

        public void OnPointerUp(PointerEventData data) =>
            aim.EndDrag(data.pointerId, data.position, DragAimButton.WasCanceled(data));

        private void OnDisable() => aim?.CancelDrag();
    }
}
