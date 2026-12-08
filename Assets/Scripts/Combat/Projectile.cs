using ProjectD.Monsters;
using ProjectD.Gameplay;
using UnityEngine;

namespace ProjectD.Combat
{
    [RequireComponent(typeof(SpriteRenderer))]
    public class Projectile : MonoBehaviour
    {
        protected ProjectilePool pool;
        protected ProjectileData data;
        protected MonsterUnit target;
        protected AttackSnapshot attack;
        protected float elapsed;
        protected bool inFlight;
        private uint targetLifeVersion;

        public bool IsInFlight => inFlight;
        public MonsterUnit Target => target;

        internal virtual void Launch(ProjectilePool owner, ProjectileData projectileData, Vector3 origin,
            MonsterUnit targetMonster, AttackSnapshot shotAttack)
        {
            pool = owner;
            data = projectileData;
            target = targetMonster;
            targetLifeVersion = targetMonster.LifeVersion;
            attack = shotAttack;
            elapsed = 0f;
            inFlight = true;
            transform.position = origin;
            transform.localScale = Vector3.one * data.VisualScale;
            gameObject.SetActive(true);
        }

        protected virtual void Update()
        {
            if (!inFlight || !GameSession.IsCombatRunning)
                return;

            if (target == null || !target.IsAlive || !target.isActiveAndEnabled ||
                target.LifeVersion != targetLifeVersion)
            {
                ReturnToPool();
                return;
            }

            elapsed += Time.deltaTime;
            if (elapsed >= data.Lifetime)
            {
                ReturnToPool();
                return;
            }

            Vector3 destination = target.AimPosition;
            float step = data.Speed * Time.deltaTime;
            float hitDistance = Mathf.Max(data.HitRadius, step);
            if ((destination - transform.position).sqrMagnitude <= hitDistance * hitDistance)
            {
                transform.position = destination;
                MonsterUnit hitTarget = target;
                AttackSnapshot hitAttack = attack;
                uint hitLifeVersion = targetLifeVersion;
                ReturnToPool();
                if (hitTarget != null && hitTarget.IsAlive && hitTarget.isActiveAndEnabled &&
                    hitTarget.LifeVersion == hitLifeVersion)
                    hitTarget.TakeAttack(hitAttack);
                return;
            }

            transform.position = Vector3.MoveTowards(transform.position, destination, step);
        }

        protected void ReturnToPool()
        {
            if (!inFlight)
                return;

            inFlight = false;
            ProjectilePool previousPool = pool;
            ProjectileData previousData = data;
            pool = null;
            data = null;
            target = null;
            targetLifeVersion = 0;
            attack = default;
            elapsed = 0f;
            if (previousPool != null)
                previousPool.Return(this, previousData);
            else if (gameObject.activeSelf)
                gameObject.SetActive(false);
        }

        protected virtual void OnDisable()
        {
            ReturnToPool();
        }
    }
}
