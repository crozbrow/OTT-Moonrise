using UnityEngine;

namespace OttMoonrise.Combat
{
    [CreateAssetMenu(menuName = "OTT Moonrise/Projectile")]
    public sealed class ProjectileSpec : ScriptableObject
    {
        public Sprite sprite;
        public Color color = Color.white;
        public Vector2 visualSize = new Vector2(0.6f, 0.2f);
        [Min(0.1f)] public float speed = 16f;
        [Min(0.02f)] public float lifetime = 1f;
        [Min(0.01f)] public float collisionRadius = 0.09f;
        [Min(1)] public int maxTargets = 1;
        [Min(0f)] public float blastRadius;
        public LayerMask collisionLayers = Physics2D.DefaultRaycastLayers;
    }
}
