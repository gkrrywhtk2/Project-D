using ProjectD.Monsters;
using UnityEngine;

namespace ProjectD.Combat
{
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class Projectile : MonoBehaviour
    {
        private ProjectilePool pool;
        private ProjectileData data;
        private MonsterUnit target;
        private float damage;
        private float elapsed;
        private bool inFlight;

        public bool IsInFlight => inFlight;
        public MonsterUnit Target => target;

        internal void Launch(ProjectilePool owner, ProjectileData projectileData, Vector3 origin,
            MonsterUnit targetMonster, float shotDamage)
        {
            pool = owner;
            data = projectileData;
            target = targetMonster;
            damage = shotDamage;
            elapsed = 0f;
            inFlight = true;
            transform.position = origin;
            transform.localScale = Vector3.one * data.VisualScale;
            gameObject.SetActive(true);
        }

        private void Update()
        {
            if (!inFlight)
                return;

            if (target == null || !target.IsAlive || !target.isActiveAndEnabled)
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
                float hitDamage = damage;
                ReturnToPool();
                if (hitTarget != null && hitTarget.IsAlive && hitTarget.isActiveAndEnabled)
                    hitTarget.TakeDamage(hitDamage);
                return;
            }

            transform.position = Vector3.MoveTowards(transform.position, destination, step);
        }

        private void ReturnToPool()
        {
            if (!inFlight)
                return;

            inFlight = false;
            ProjectilePool previousPool = pool;
            ProjectileData previousData = data;
            pool = null;
            data = null;
            target = null;
            damage = 0f;
            elapsed = 0f;
            if (previousPool != null)
                previousPool.Return(this, previousData);
            else if (gameObject.activeSelf)
                gameObject.SetActive(false);
        }

        private void OnDisable()
        {
            ReturnToPool();
        }
    }
}
