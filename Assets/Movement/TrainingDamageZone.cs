using UnityEngine;

namespace OttMoonrise.Movement
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider2D))]
    public sealed class TrainingDamageZone : MonoBehaviour
    {
        [SerializeField, Min(1)] private int damage = 1;

        private void Reset()
        {
            GetComponent<BoxCollider2D>().isTrigger = true;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            var receiver = other.GetComponentInParent<DamageReceiver2D>();
            if (receiver != null)
                receiver.ApplyDamage(damage);
        }
    }
}
