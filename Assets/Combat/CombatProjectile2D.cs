using OttMoonrise.Movement;
using UnityEngine;

namespace OttMoonrise.Combat
{
    internal sealed class CombatProjectile2D : MonoBehaviour
    {
        private readonly RaycastHit2D[] collisions = new RaycastHit2D[24];
        private readonly CombatHitbox2D hitbox = new CombatHitbox2D();
        private SpriteRenderer visual;
        private SpriteRenderer impact;
        private RangedAttacks2D launcher;
        private DamageReceiver2D owner;
        private AttackSpec attack;
        private int facing;
        private Vector2 direction;
        private bool directionalBasic;
        private int targetsHit;
        private float remaining;
        private float impactRemaining;
        private Vector2 position;
        private ContactFilter2D filter;

        public void Setup(RangedAttacks2D source, Material material, Sprite impactSprite)
        {
            launcher = source;
            var projectileVisual = new GameObject("Forma");
            projectileVisual.transform.SetParent(transform, false);
            visual = projectileVisual.AddComponent<SpriteRenderer>();
            visual.sharedMaterial = material;
            visual.sortingOrder = 24;
            var burst = new GameObject("Impacto");
            burst.transform.SetParent(transform, false);
            impact = burst.AddComponent<SpriteRenderer>();
            impact.sharedMaterial = material;
            impact.sprite = impactSprite;
            impact.sortingOrder = 25;
        }

        public void Launch(DamageReceiver2D source, Vector2 origin, Vector2 shotDirection, int fallbackFacing,
            AttackSpec spec, bool isDirectionalBasic)
        {
            owner = source;
            attack = spec;
            direction = shotDirection.sqrMagnitude > 0f ? shotDirection.normalized : Vector2.right * fallbackFacing;
            facing = Mathf.Abs(direction.x) > 0.001f ? (direction.x < 0f ? -1 : 1) : fallbackFacing;
            directionalBasic = isDirectionalBasic;
            targetsHit = 0;
            hitbox.Reset();
            ProjectileSpec settings = spec.projectile;
            filter = new ContactFilter2D { useTriggers = false };
            filter.SetLayerMask(settings.collisionLayers);
            position = origin;
            remaining = settings.lifetime;
            impactRemaining = 0f;
            visual.sprite = settings.sprite;
            Vector3 size = visual.sprite.bounds.size;
            visual.transform.localScale = new Vector3(settings.visualSize.x / size.x, settings.visualSize.y / size.y, 1f);
            visual.flipX = !directionalBasic && facing < 0;
            float angle = directionalBasic ? Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg : 0f;
            visual.transform.localRotation = Quaternion.Euler(0f, 0f, angle);
            visual.color = settings.color;
            visual.enabled = true;
            impact.enabled = false;
            transform.position = position;
        }

        private void FixedUpdate()
        {
            float tick = Time.fixedDeltaTime;
            if (impactRemaining > 0f)
            {
                impactRemaining -= tick;
                if (impactRemaining <= 0f)
                    launcher.Recycle(this);
                else
                {
                    Color color = impact.color;
                    color.a = impactRemaining / 0.24f;
                    impact.color = color;
                }
                return;
            }

            var settings = attack.projectile;
            float distance = Mathf.Min(tick, remaining) * settings.speed;
            int count = Physics2D.CircleCast(position, settings.collisionRadius, direction, filter, collisions, distance);
            for (int index = 0; index < count; index++)
            {
                RaycastHit2D collision = collisions[index];
                if (directionalBasic && collision.collider.usedByEffector
                    && collision.collider.TryGetComponent(out PlatformEffector2D platform)
                    && platform.isActiveAndEnabled && platform.useOneWay)
                    continue;
                var target = collision.collider.GetComponentInParent<DamageReceiver2D>();
                if (target == owner || (target != null && !target.IsAlive))
                    continue;

                if (settings.blastRadius > 0f)
                {
                    hitbox.Reset();
                    launcher.ReportHits(hitbox.Blast(collision.point, settings.blastRadius, facing, attack, owner));
                    Finish(collision.point, settings.blastRadius * 2f);
                    return;
                }

                if (target != null)
                {
                    if (!hitbox.StrikeTarget(target, facing, attack))
                        continue;
                    launcher.ReportHits(1);
                    targetsHit++;
                    if (targetsHit < settings.maxTargets)
                        continue;
                }

                Finish(collision.point, 0.58f);
                return;
            }

            position += direction * distance;
            transform.position = position;
            remaining -= tick;
            if (remaining <= 0f)
                launcher.Recycle(this);
        }

        private void Finish(Vector2 point, float diameter)
        {
            transform.position = point;
            visual.enabled = false;
            impact.enabled = true;
            impact.color = attack.projectile.color;
            Vector3 size = impact.sprite.bounds.size;
            impact.transform.localScale = new Vector3(diameter / size.x, diameter / size.y, 1f);
            impactRemaining = 0.24f;
        }
    }
}
