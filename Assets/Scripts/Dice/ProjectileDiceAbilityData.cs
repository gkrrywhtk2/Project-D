using ProjectD.Combat;
using ProjectD.Monsters;
using UnityEngine;

namespace ProjectD.DicePlacement
{
    [CreateAssetMenu(fileName = "ProjectileDiceAbility", menuName = "Project D/Dice/Projectile Ability")]
    public sealed class ProjectileDiceAbilityData : DiceAbilityData
    {
        [SerializeField] private ProjectileData projectile;

        public ProjectileData Projectile => projectile;
        public override DiceAbility CreateRuntime(DiceUnit owner) =>
            new ProjectileDiceAbility(owner, projectile);
    }

    internal sealed class ProjectileDiceAbility : DiceAbility
    {
        private readonly ProjectileData projectile;

        internal ProjectileDiceAbility(DiceUnit owner, ProjectileData projectileData) : base(owner)
        {
            projectile = projectileData;
        }

        public override bool CanActivate => Owner != null && projectile != null && projectile.Prefab != null;

        public override void Prewarm()
        {
            if (CanActivate)
                ProjectilePool.Instance.Prewarm(projectile);
        }

        public override bool TryActivate(MonsterUnit target) =>
            CanActivate && target != null &&
            ProjectilePool.Instance.TryLaunch(projectile, Owner.transform.position, target, Owner.CreateAttackSnapshot());
    }
}
