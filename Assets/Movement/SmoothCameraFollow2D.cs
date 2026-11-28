using UnityEngine;

namespace OttMoonrise.Movement
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Camera))]
    public sealed class SmoothCameraFollow2D : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField] private Vector2 offset = new Vector2(1.8f, 1.2f);
        [SerializeField, Min(0f)] private float smoothTime = 0.18f;

        private Vector2 followVelocity;

        public void Follow(Transform subject) => target = subject;

        private void Start()
        {
            if (target != null)
                MoveCamera((Vector2)target.position + offset);
        }

        private void LateUpdate()
        {
            if (target == null)
                return;

            Vector2 destination = (Vector2)target.position + offset;
            MoveCamera(Vector2.SmoothDamp(transform.position, destination, ref followVelocity, smoothTime));
        }

        private void MoveCamera(Vector2 position)
        {
            transform.position = new Vector3(position.x, position.y, transform.position.z);
        }
    }
}
