using System;
using OttMoonrise.Movement;
using UnityEngine;
using UnityEngine.Pool;
using UnityEngine.SceneManagement;

namespace OttMoonrise.Combat
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerCombat2D))]
    public sealed class RangedAttacks2D : MonoBehaviour
    {
        [SerializeField] private Material spriteMaterial;
        [SerializeField] private Sprite impactSprite;
        private ObjectPool<CombatProjectile2D> projectiles;
        private GameObject projectileRoot;
        private DamageReceiver2D owner;
        public event Action<int> HitsLanded;
        public uint ShotsFired { get; private set; }

        private void Awake()
        {
            owner = GetComponent<DamageReceiver2D>();
            projectileRoot = new GameObject($"{name} • Projéteis");
            SceneManager.MoveGameObjectToScene(projectileRoot, gameObject.scene);
            projectiles = new ObjectPool<CombatProjectile2D>(CreateProjectile,
                projectile => projectile.gameObject.SetActive(true),
                projectile => projectile.gameObject.SetActive(false),
                projectile => Destroy(projectile.gameObject));
        }

        internal void Launch(Vector2 origin, int facing, AttackSpec attack)
        {
            projectiles.Get().Launch(owner, origin, Vector2.right * facing, facing, attack, false);
            ShotsFired++;
        }

        internal void LaunchDirectional(Vector2 origin, Vector2 direction, int facing, AttackSpec attack)
        {
            projectiles.Get().Launch(owner, origin, direction, facing, attack, true);
            ShotsFired++;
        }

        internal void Recycle(CombatProjectile2D projectile) => projectiles.Release(projectile);

        internal void ReportHits(int count)
        {
            if (count > 0)
                HitsLanded?.Invoke(count);
        }

        private CombatProjectile2D CreateProjectile()
        {
            var shot = new GameObject("Projétil");
            shot.transform.SetParent(projectileRoot.transform, false);
            var projectile = shot.AddComponent<CombatProjectile2D>();
            projectile.Setup(this, spriteMaterial, impactSprite);
            return projectile;
        }

        private void OnDestroy()
        {
            if (projectileRoot != null)
                Destroy(projectileRoot);
        }
    }
}
