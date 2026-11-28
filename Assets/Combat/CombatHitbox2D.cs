using System.Collections.Generic;
using OttMoonrise.Movement;
using UnityEngine;

namespace OttMoonrise.Combat
{
    internal sealed class CombatHitbox2D
    {
        private readonly Collider2D[] overlaps = new Collider2D[32];
        private readonly Dictionary<DamageReceiver2D, double> nextHitAt = new Dictionary<DamageReceiver2D, double>(8);

        public void Reset() => nextHitAt.Clear();

        public int Strike(Vector2 origin, int facing, AttackSpec attack, DamageReceiver2D owner,
            DamageReceiver2D onlyTarget = null)
        {
            Vector2 center = origin + new Vector2(attack.offset.x * facing, attack.offset.y);
            return StrikeBox(center, origin, facing, attack, owner, onlyTarget);
        }

        public int StrikeBox(Vector2 center, Vector2 origin, int facing, AttackSpec attack,
            DamageReceiver2D owner, DamageReceiver2D onlyTarget = null)
        {
            int count = Physics2D.OverlapBox(center, attack.size, 0f, new ContactFilter2D(), overlaps);
            return StrikeOverlaps(count, origin, facing, attack, owner, onlyTarget);
        }

        public int Blast(Vector2 center, float radius, int facing, AttackSpec attack, DamageReceiver2D owner)
        {
            int count = Physics2D.OverlapCircle(center, radius, new ContactFilter2D(), overlaps);
            return StrikeOverlaps(count, center, facing, attack, owner, null);
        }

        private int StrikeOverlaps(int count, Vector2 origin, int facing, AttackSpec attack,
            DamageReceiver2D owner, DamageReceiver2D onlyTarget)
        {
            int landed = 0;
            for (int index = 0; index < count; index++)
            {
                var target = overlaps[index].GetComponentInParent<DamageReceiver2D>();
                if (target == null || target == owner || !target.IsAlive || (onlyTarget != null && target != onlyTarget))
                    continue;
                int push = attack.offset.x != 0f || target.transform.position.x == origin.x
                    ? facing : target.transform.position.x.CompareTo(origin.x);
                if (StrikeTarget(target, push, attack))
                    landed++;
            }

            return landed;
        }

        public bool StrikeTarget(DamageReceiver2D target, int facing, AttackSpec attack)
        {
            double now = Time.fixedTimeAsDouble;
            if (nextHitAt.TryGetValue(target, out double next) && now + 0.000001d < next)
                return false;
            nextHitAt[target] = attack.repeatHitInterval > 0f
                ? now + attack.repeatHitInterval : double.PositiveInfinity;

            bool dealtDamage = target.ApplyDamage(attack.damage,
                new Vector2(attack.knockback.x * facing, attack.knockback.y), attack.stagger) == DamageResult.Applied;
            bool slowed = attack.slowDuration > 0f && target.IsAlive
                && target.TryGetComponent(out TrainingEnemy2D enemy)
                && enemy.ApplySlow(attack.slowFraction, attack.slowDuration);
            return dealtDamage || slowed;
        }
    }
}
