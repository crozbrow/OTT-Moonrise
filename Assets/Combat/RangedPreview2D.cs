using UnityEngine;

namespace OttMoonrise.Combat
{
    [DisallowMultipleComponent]
    public sealed class RangedPreview2D : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer handEffect;
        [SerializeField] private SpriteRenderer field;
        [SerializeField] private SpriteRenderer[] fallingArrows;
        [SerializeField] private SpriteRenderer meteor;
        [SerializeField] private SpriteRenderer meteorTrail;
        [SerializeField] private Color accent = Color.cyan;
        private PlayerCombat2D combat;
        private LineRenderer basicAimLine;
        private float drawnAimLength;

        private void Awake()
        {
            combat = GetComponent<PlayerCombat2D>();
            if (!combat.Profile.UsesDirectionalBasic)
                return;

            basicAimLine = new GameObject("Direção do ataque").AddComponent<LineRenderer>();
            basicAimLine.transform.SetParent(transform, false);
            basicAimLine.sharedMaterial = handEffect.sharedMaterial;
            basicAimLine.useWorldSpace = false;
            basicAimLine.positionCount = 5;
            basicAimLine.widthMultiplier = .065f;
            basicAimLine.sortingOrder = 30;
            basicAimLine.startColor = basicAimLine.endColor = accent;
            basicAimLine.enabled = false;
        }

        private void OnDisable()
        {
            if (basicAimLine != null)
                basicAimLine.enabled = false;
        }

        private void LateUpdate()
        {
            RefreshBasicAim();
            AttackSpec attack = combat.CurrentAttack;
            float elapsed = combat.Elapsed;
            bool preparing = attack != null && elapsed < attack.Preparation;
            bool projectile = attack != null && attack.projectile != null;
            bool meteorAttack = attack != null && attack.DropsMeteor;
            bool muzzleFlash = projectile && elapsed >= attack.windup && elapsed < attack.windup + 0.12f;
            handEffect.enabled = (projectile && preparing) || muzzleFlash;
            if (handEffect.enabled)
            {
                float strength = preparing ? Mathf.Clamp01(elapsed / attack.windup) : 1f;
                Color color = accent;
                color.a = 0.45f + strength * 0.55f;
                handEffect.color = color;
                Fit(handEffect, Vector2.one * (0.28f + strength * 0.56f));
                handEffect.transform.Rotate(0f, 0f, 190f * Time.deltaTime);
            }

            field.enabled = attack != null && !projectile && (attack.IsActive(elapsed) || (preparing && !meteorAttack));
            if (field.enabled)
            {
                Vector2 origin = attack.anchorArea ? combat.AttackOrigin : (Vector2)transform.position;
                Vector2 center = attack.IsTargeted ? combat.AttackTarget
                    : origin + new Vector2(attack.offset.x * combat.AttackFacing, attack.offset.y);
                field.transform.position = center;
                float impactProgress = Mathf.Clamp01((elapsed - attack.Preparation) / attack.active);
                if (meteorAttack)
                    field.color = new Color(1f, .60f, .36f, 1f - impactProgress);
                else if (attack.IsTargetedBurst && !preparing)
                {
                    Color burst = Color.Lerp(Color.white, accent, impactProgress);
                    burst.a = Mathf.Lerp(.95f, .35f, impactProgress);
                    field.color = burst;
                }
                else
                    field.color = new Color(accent.r, accent.g, accent.b, preparing ? 0.30f : 0.70f);
                bool circularImpact = (meteorAttack || attack.IsTargetedBurst) && attack.impactRadius > 0f;
                Fit(field, circularImpact ? Vector2.one * attack.impactRadius * 2f : attack.size);
            }

            if (meteor != null)
                RefreshMeteor(attack, elapsed, meteorAttack && preparing);

            bool rain = field.enabled && !preparing && attack.repeatHitInterval > 0f;
            for (int index = 0; index < fallingArrows.Length; index++)
            {
                SpriteRenderer arrow = fallingArrows[index];
                arrow.enabled = rain;
                if (!rain)
                    continue;
                float t = Mathf.Repeat((elapsed - attack.Preparation) * 3.4f + index * 0.39f, 1f);
                float x = ((index + 0.5f) / fallingArrows.Length - 0.5f) * attack.size.x;
                float height = Mathf.Lerp(attack.size.y * 0.5f + 1.8f, -attack.size.y * 0.5f, t);
                arrow.transform.position = field.transform.position + new Vector3(x, height);
                arrow.color = new Color(accent.r, accent.g, accent.b, Mathf.Min(1f, (1f - t) * 3f));
            }
        }

        private void RefreshBasicAim()
        {
            if (basicAimLine == null)
                return;

            var basicAim = combat.BasicAim;
            basicAimLine.enabled = basicAim != null && basicAim.IsAiming;
            if (!basicAimLine.enabled)
                return;

            float length = combat.Profile.basicAimPreviewLength;
            if (drawnAimLength != length)
            {
                drawnAimLength = length;
                float head = Mathf.Min(.24f, length * .3f);
                basicAimLine.SetPosition(0, Vector3.zero);
                basicAimLine.SetPosition(1, new Vector3(length, 0f));
                basicAimLine.SetPosition(2, new Vector3(length - head, head * .65f));
                basicAimLine.SetPosition(3, new Vector3(length, 0f));
                basicAimLine.SetPosition(4, new Vector3(length - head, -head * .65f));
            }

            Vector2 direction = basicAim.Direction;
            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            basicAimLine.transform.SetPositionAndRotation(combat.BasicShotOrigin, Quaternion.Euler(0f, 0f, angle));
        }

        private void RefreshMeteor(AttackSpec attack, float elapsed, bool falling)
        {
            meteor.enabled = meteorTrail.enabled = falling;
            if (!falling)
                return;
            float height = Mathf.Max(0f, attack.meteorHeight - attack.meteorSpeed * elapsed);
            Vector2 point = combat.AttackTarget + Vector2.up * height;
            meteor.transform.position = point;
            meteorTrail.transform.position = point + Vector2.up * .77f;
        }

        private static void Fit(SpriteRenderer renderer, Vector2 size)
        {
            Vector3 bounds = renderer.sprite.bounds.size;
            renderer.transform.localScale = new Vector3(size.x / bounds.x, size.y / bounds.y, 1f);
        }
    }
}
