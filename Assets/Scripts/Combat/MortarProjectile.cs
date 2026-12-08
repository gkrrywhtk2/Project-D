using System.Collections.Generic;
using ProjectD.Monsters;
using ProjectD.Gameplay;
using UnityEngine;

namespace ProjectD.Combat
{
    public sealed class MortarProjectile : Projectile
    {
        private readonly List<Collider2D> overlaps = new List<Collider2D>(16);
        private readonly HashSet<MonsterUnit> damagedMonsters = new HashSet<MonsterUnit>();
        private Vector3 launchPosition;
        private Vector3 landingPosition;
        private MortarProjectileData mortarData;

        internal override void Launch(ProjectilePool owner, ProjectileData projectileData, Vector3 origin,
            MonsterUnit targetMonster, AttackSnapshot shotAttack)
        {
            mortarData = projectileData as MortarProjectileData;
            launchPosition = origin;
            landingPosition = targetMonster.AimPosition;
            base.Launch(owner, projectileData, origin, targetMonster, shotAttack);
        }

        protected override void Update()
        {
            if (!inFlight || !GameSession.IsCombatRunning)
                return;
            if (mortarData == null)
            {
                ReturnToPool();
                return;
            }

            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / mortarData.FlightDuration);
            float height = 4f * mortarData.ArcHeight * progress * (1f - progress);
            transform.position = Vector3.Lerp(launchPosition, landingPosition, progress) + Vector3.up * height;
            if (progress < 1f)
                return;

            Explode();
            ReturnToPool();
        }

        private void Explode()
        {
            float blastRadius = mortarData.BlastRadius;
            Physics2D.SyncTransforms();
            var filter = new ContactFilter2D { useTriggers = true };
            overlaps.Clear();
            damagedMonsters.Clear();
            Physics2D.OverlapCircle(landingPosition, blastRadius, filter, overlaps);
            foreach (Collider2D overlap in overlaps)
            {
                if (overlap == null || !overlap.TryGetComponent(out MonsterHitbox hitbox) ||
                    !hitbox.IsDamageable || !damagedMonsters.Add(hitbox.Owner))
                    continue;
                hitbox.TakeAttack(attack);
            }
            pool.PlayImpact(mortarData, landingPosition, blastRadius);
            overlaps.Clear();
            damagedMonsters.Clear();
        }

        protected override void OnDisable()
        {
            overlaps.Clear();
            damagedMonsters.Clear();
            mortarData = null;
            base.OnDisable();
        }
    }
}
