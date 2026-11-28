using OttMoonrise.Movement;
using UnityEngine;

namespace OttMoonrise.Combat
{
    [RequireComponent(typeof(DamageReceiver2D))]
    public sealed class ImpactFlash2D : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer[] sprites;
        [SerializeField] private SpriteRenderer hitMarker;
        [SerializeField, Min(0f)] private float flashDuration = 0.12f;

        private DamageReceiver2D health;
        private Color[] originalColors;
        private float flashEndsAt;
        private bool flashing;
        private Vector3 markerScale;

        private void Awake()
        {
            health = GetComponent<DamageReceiver2D>();
            originalColors = new Color[sprites.Length];
            for (int index = 0; index < sprites.Length; index++)
                originalColors[index] = sprites[index].color;
            if (hitMarker != null)
            {
                markerScale = hitMarker.transform.localScale;
                hitMarker.enabled = false;
            }
        }

        private void OnEnable() => health.DamageResolved += OnDamage;

        private void OnDisable()
        {
            health.DamageResolved -= OnDamage;
            RestoreColors();
        }

        private void LateUpdate()
        {
            if (!flashing)
                return;

            if (Time.time >= flashEndsAt)
            {
                RestoreColors();
                return;
            }

            if (hitMarker != null)
            {
                float remaining = Mathf.Clamp01((flashEndsAt - Time.time) / flashDuration);
                hitMarker.color = new Color(1f, .94f, .66f, Mathf.Sqrt(remaining));
                hitMarker.transform.localScale = markerScale * Mathf.Lerp(1.40f, .80f, remaining);
            }
        }

        private void OnDamage(DamageResult result)
        {
            if (result != DamageResult.Applied)
                return;

            flashing = true;
            flashEndsAt = Time.time + flashDuration;
            foreach (var sprite in sprites)
                sprite.color = new Color32(255, 235, 181, 255);
            if (hitMarker != null)
            {
                hitMarker.transform.localScale = markerScale * .80f;
                hitMarker.color = new Color(1f, .94f, .66f, 1f);
                hitMarker.enabled = true;
            }
        }

        private void RestoreColors()
        {
            for (int index = 0; index < sprites.Length; index++)
                sprites[index].color = originalColors[index];
            if (hitMarker != null)
                hitMarker.enabled = false;
            flashing = false;
        }
    }
}
