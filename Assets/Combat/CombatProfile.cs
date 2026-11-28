using System;
using UnityEngine;

namespace OttMoonrise.Combat
{
    public enum BasicAttackMode { Combo, Directional }

    [Serializable]
    public sealed class AttackSpec
    {
        public string title;
        public string touchTitle;
        [Min(0)] public int damage;
        [Min(0f)] public float windup;
        [Min(0.02f)] public float active;
        [Min(0f)] public float recovery;
        [Range(0f, 1f)] public float cancelFrom;
        [Range(0f, 1f)] public float cancelUntil = 1f;
        public Vector2 offset;
        public Vector2 size;
        public Vector2 knockback;
        [Min(0f)] public float stagger;
        [Min(0f)] public float repeatHitInterval;
        [Min(0f)] public float cooldown;
        [Min(0f)] public float lungeSpeed;
        public bool allowInAir = true;
        public float arcStart;
        public float arcEnd;
        public ProjectileSpec projectile;
        [Range(0f, 1f)] public float slowFraction;
        [Min(0f)] public float slowDuration;
        public bool anchorArea;
        [Header("Área direcionável")]
        [Min(0f)] public float aimRange;
        [Min(0f)] public float impactRadius;
        public bool instantAreaImpact;
        [Min(0f)] public float meteorHeight;
        [Min(0.1f)] public float meteorSpeed = 14f;

        public bool IsTargeted => aimRange > 0f;
        public bool IsTargetedBurst => IsTargeted && instantAreaImpact;
        public bool DropsMeteor => IsTargeted && meteorHeight > 0f;
        public float Preparation => DropsMeteor ? meteorHeight / Mathf.Max(0.1f, meteorSpeed) : windup;
        public float Duration => Preparation + active + recovery;
        public bool IsActive(float time) => time >= Preparation && time < Preparation + active;

        public bool CanCancel(float time)
        {
            return time >= Duration * cancelFrom && time <= Duration * cancelUntil;
        }
    }

    [CreateAssetMenu(menuName = "OTT Moonrise/Combat Profile")]
    public sealed class CombatProfile : ScriptableObject
    {
        [Min(0f)] public float attackBuffer = 0.20f;
        [Min(0f)] public float comboWindow = 0.38f;
        public AttackSpec[] basicCombo;
        public AttackSpec shadowSlash;
        public AttackSpec scytheDance;
        public AttackSpec fatalEclipse;
        public BasicAttackMode basicMode;
        [Header("Ataque básico direcionável")]
        [Min(0f)] public float basicAimHoldTime = 0.15f;
        [Min(0f)] public float basicMinimumInterval = 0.25f;
        [Min(0.01f)] public float basicDragSensitivity = 1f;
        [Range(0f, 0.25f)] public float basicDragDeadZone = 0.035f;
        [Min(0.1f)] public float basicAimPreviewLength = 1.8f;

        // Both serialized ranged modes from v0.4.2 use the new gesture.
        public bool UsesDirectionalBasic => basicMode != BasicAttackMode.Combo;

        public AttackSpec GetSkill(CombatCommand command)
        {
            switch (command)
            {
                case CombatCommand.ShadowSlash: return shadowSlash;
                case CombatCommand.ScytheDance: return scytheDance;
                case CombatCommand.FatalEclipse: return fatalEclipse;
                default: return null;
            }
        }
    }
}
