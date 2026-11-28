using OttMoonrise.Movement;
using UnityEngine;

namespace OttMoonrise.Combat
{
    public sealed class ScythePreview2D : MonoBehaviour
    {
        [SerializeField] private PlayerCombat2D combat;
        [SerializeField] private PlayerMotor2D motor;
        [SerializeField] private Transform bladePivot;
        [SerializeField] private SpriteRenderer swingEffect;
        [SerializeField] private SpriteRenderer accentEffect;
        [SerializeField] private Sprite slashArc;
        [SerializeField] private Sprite shadowTrail;
        [SerializeField] private Sprite spinRing;
        [SerializeField] private Sprite eclipseSeal;

        private static readonly Color Teal = new Color32(152, 255, 226, 255);
        private static readonly Color Lilac = new Color32(208, 184, 255, 255);
        private static readonly Color Blue = new Color32(129, 221, 255, 255);
        private static readonly Color Amber = new Color32(255, 207, 128, 255);
        private static readonly Color Rose = new Color32(255, 159, 213, 255);
        private float actionStartX;
        private float trailTravel;
        private bool hasAttackArt;

        private void Awake()
        {
            hasAttackArt = accentEffect != null && slashArc != null && shadowTrail != null
                && spinRing != null && eclipseSeal != null;
        }

        private void OnEnable() => combat.AttackStarted += OnAttackStarted;

        private void OnDisable()
        {
            combat.AttackStarted -= OnAttackStarted;
            HideEffects();
        }

        private void OnAttackStarted(CombatCommand command, int comboStep)
        {
            actionStartX = transform.position.x;
            trailTravel = 0f;
        }

        private void LateUpdate()
        {
            AttackSpec attack = combat.CurrentAttack;
            transform.localScale = new Vector3(attack == null ? motor.FacingDirection : combat.AttackFacing, 1f, 1f);
            if (attack == null)
            {
                bladePivot.localRotation = Quaternion.Euler(0f, 0f, 22f);
                bladePivot.localScale = Vector3.one;
                HideEffects();
                return;
            }

            float elapsed = combat.Elapsed;
            float activeEnd = attack.windup + attack.active;
            float sweep = Mathf.Clamp01((elapsed - attack.windup) / attack.active);
            bladePivot.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(attack.arcStart, attack.arcEnd, sweep));
            bladePivot.localScale = Vector3.one * Mathf.Clamp(attack.size.x / 1.65f, 0.85f, 1.7f);
            if (!hasAttackArt)
            {
                swingEffect.enabled = attack.IsActive(elapsed);
                return;
            }

            bool preparing = elapsed < attack.windup;
            float charge = preparing ? Mathf.Clamp01(elapsed / attack.windup) : 1f;
            float alpha = preparing ? Mathf.Lerp(.38f, .82f, charge)
                : Mathf.Sqrt(1f - Mathf.Clamp01((elapsed - activeEnd) / Mathf.Max(.001f, attack.recovery)));

            switch (combat.CurrentCommand)
            {
                case CombatCommand.Basic:
                    ShowBasic(combat.ComboStep, sweep, alpha);
                    break;
                case CombatCommand.ShadowSlash:
                    if (elapsed < activeEnd)
                        trailTravel = Mathf.Max(trailTravel, Mathf.Clamp((transform.position.x - actionStartX) * combat.AttackFacing, 0f, 3.5f));
                    Show(swingEffect, shadowTrail, new Vector2((.55f - trailTravel) * .5f, .16f),
                        new Vector2(2.65f + trailTravel, 1.17f), 0f, false, Lilac, alpha);
                    Show(accentEffect, slashArc, new Vector2(.98f, .18f), new Vector2(1.82f, 1.28f),
                        -18f, false, Blue, alpha * .8f);
                    break;
                case CombatCommand.ScytheDance:
                    Show(swingEffect, spinRing, new Vector2(0f, .19f), new Vector2(3.82f, 2.66f),
                        elapsed * 480f, false, Teal, alpha);
                    Show(accentEffect, slashArc, new Vector2(.03f, .22f), new Vector2(3.08f, 2.12f),
                        elapsed * 480f + 140f, false, Blue, alpha * .78f);
                    break;
                case CombatCommand.FatalEclipse:
                    if (preparing)
                    {
                        Show(swingEffect, eclipseSeal, new Vector2(0f, -.12f), new Vector2(4.72f, 2.18f) * Mathf.Lerp(.60f, 1f, charge),
                            0f, false, Rose, alpha);
                        Show(accentEffect, slashArc, new Vector2(.51f, .37f), new Vector2(2.38f, 1.82f),
                            35f, true, Amber, alpha * charge);
                    }
                    else
                    {
                        Show(swingEffect, slashArc, new Vector2(.32f, .38f), new Vector2(5.35f, 3.00f),
                            Mathf.Lerp(24f, -24f, sweep), true, Amber, alpha);
                        Show(accentEffect, spinRing, new Vector2(0f, .22f), new Vector2(5.15f, 2.70f),
                            0f, false, Rose, alpha * .84f);
                    }
                    break;
            }
        }

        private void ShowBasic(int step, float sweep, float alpha)
        {
            switch (step)
            {
                case 1:
                    Show(swingEffect, slashArc, new Vector2(.83f, .17f), new Vector2(2.62f, 1.67f),
                        Mathf.Lerp(-14f, 14f, sweep), false, Teal, alpha);
                    break;
                case 2:
                    Show(swingEffect, slashArc, new Vector2(.88f, .20f), new Vector2(2.80f, 1.74f),
                        Mathf.Lerp(20f, -20f, sweep), true, Lilac, alpha);
                    break;
                case 3:
                    Show(swingEffect, slashArc, new Vector2(.61f, .76f), new Vector2(2.75f, 1.53f),
                        Mathf.Lerp(49f, 77f, sweep), false, Blue, alpha);
                    break;
                default:
                    Show(swingEffect, slashArc, new Vector2(.89f, .31f), new Vector2(3.79f, 2.55f),
                        Mathf.Lerp(29f, -22f, sweep), true, Amber, alpha);
                    break;
            }

            var arc = swingEffect.transform;
            Vector2 accentSize = new Vector2(arc.localScale.x * slashArc.bounds.size.x, arc.localScale.y * slashArc.bounds.size.y);
            Show(accentEffect, slashArc, (Vector2)arc.localPosition - new Vector2(.17f, .09f), accentSize * .73f,
                arc.localEulerAngles.z - 16f, swingEffect.flipY, step == 4 ? Rose : Blue, alpha * .69f);
        }

        private void HideEffects()
        {
            swingEffect.enabled = false;
            if (accentEffect != null)
                accentEffect.enabled = false;
        }

        private static void Show(SpriteRenderer renderer, Sprite sprite, Vector2 position, Vector2 size,
            float angle, bool flipY, Color color, float alpha)
        {
            bool visible = alpha > .015f;
            if (renderer.enabled != visible)
                renderer.enabled = visible;
            if (renderer.sprite != sprite)
                renderer.sprite = sprite;
            if (renderer.flipY != flipY)
                renderer.flipY = flipY;
            color.a = alpha;
            renderer.color = color;
            var effect = renderer.transform;
            effect.localPosition = position;
            effect.localRotation = Quaternion.Euler(0f, 0f, angle);
            Vector3 naturalSize = sprite.bounds.size;
            effect.localScale = new Vector3(size.x / naturalSize.x, size.y / naturalSize.y, 1f);
        }
    }
}
