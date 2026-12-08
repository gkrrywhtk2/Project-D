using System.Collections.Generic;
using ProjectD.Monsters;
using UnityEngine;

namespace ProjectD.Combat
{
    public sealed class ProjectilePool : MonoBehaviour
    {
        private static ProjectilePool instance;
        private readonly Dictionary<ProjectileData, Stack<Projectile>> available =
            new Dictionary<ProjectileData, Stack<Projectile>>();
        private readonly Dictionary<MortarProjectileData, Stack<PooledImpactEffect>> impacts =
            new Dictionary<MortarProjectileData, Stack<PooledImpactEffect>>();

        public int ProjectileCreatedCount { get; private set; }
        public int ProjectilePoolMissCount { get; private set; }
        public int ProjectileActiveCount { get; private set; }
        public int PeakProjectileActiveCount { get; private set; }
        public int EffectCreatedCount { get; private set; }
        public int EffectPoolMissCount { get; private set; }
        public int EffectActiveCount { get; private set; }
        public int PeakEffectActiveCount { get; private set; }

        public static ProjectilePool Instance
        {
            get
            {
                if (instance == null)
                    instance = new GameObject("Projectile Pool").AddComponent<ProjectilePool>();
                return instance;
            }
        }

        private void Awake()
        {
            if (instance == null)
                instance = this;
        }

        public void Prewarm(ProjectileData data)
        {
            if (data == null || data.Prefab == null)
                return;

            if (!available.ContainsKey(data))
            {
                var stack = new Stack<Projectile>(data.InitialPoolSize);
                available.Add(data, stack);
                for (int i = 0; i < data.InitialPoolSize; i++)
                    stack.Push(Create(data));
            }
            if (data is MortarProjectileData mortar && mortar.ImpactEffect != null && !impacts.ContainsKey(mortar))
            {
                var impactStack = new Stack<PooledImpactEffect>(mortar.InitialEffectPoolSize);
                impacts.Add(mortar, impactStack);
                for (int i = 0; i < mortar.InitialEffectPoolSize; i++)
                    impactStack.Push(CreateImpact(mortar));
            }
        }

        public bool TryLaunch(ProjectileData data, Vector3 origin, MonsterUnit target, AttackSnapshot attack)
        {
            if (data == null || data.Prefab == null || target == null ||
                !target.IsAlive || !target.isActiveAndEnabled || !attack.IsValid)
                return false;

            Prewarm(data);
            Stack<Projectile> stack = available[data];
            Projectile projectile = null;
            while (stack.Count > 0 && projectile == null)
                projectile = stack.Pop();
            if (projectile == null)
            {
                ProjectilePoolMissCount++;
                projectile = Create(data);
            }
            ProjectileActiveCount++;
            PeakProjectileActiveCount = Mathf.Max(PeakProjectileActiveCount, ProjectileActiveCount);
            projectile.Launch(this, data, origin, target, attack);
            return true;
        }

        internal void Return(Projectile projectile, ProjectileData data)
        {
            if (projectile == null)
                return;

            ProjectileActiveCount = Mathf.Max(0, ProjectileActiveCount - 1);
            projectile.gameObject.SetActive(false);
            if (data == null || !available.TryGetValue(data, out Stack<Projectile> stack) ||
                stack.Count >= data.MaxRetained)
            {
                Destroy(projectile.gameObject);
                return;
            }
            stack.Push(projectile);
        }

        private Projectile Create(ProjectileData data)
        {
            Projectile projectile = Instantiate(data.Prefab, transform);
            projectile.gameObject.SetActive(false);
            ProjectileCreatedCount++;
            return projectile;
        }

        internal void PlayImpact(MortarProjectileData data, Vector3 position, float blastRadius)
        {
            if (data == null || data.ImpactEffect == null)
                return;
            Prewarm(data);
            if (!impacts.TryGetValue(data, out Stack<PooledImpactEffect> stack))
                return;
            PooledImpactEffect effect = null;
            while (stack.Count > 0 && effect == null)
                effect = stack.Pop();
            if (effect == null)
            {
                EffectPoolMissCount++;
                effect = CreateImpact(data);
            }
            EffectActiveCount++;
            PeakEffectActiveCount = Mathf.Max(PeakEffectActiveCount, EffectActiveCount);
            effect.Play(this, data, position, blastRadius);
        }

        internal void ReturnImpact(PooledImpactEffect effect, MortarProjectileData data)
        {
            if (effect == null)
                return;
            EffectActiveCount = Mathf.Max(0, EffectActiveCount - 1);
            effect.gameObject.SetActive(false);
            if (data == null || !impacts.TryGetValue(data, out Stack<PooledImpactEffect> stack) ||
                stack.Count >= data.MaxRetainedEffects)
            {
                Destroy(effect.gameObject);
                return;
            }
            stack.Push(effect);
        }

        private PooledImpactEffect CreateImpact(MortarProjectileData data)
        {
            GameObject instance = Instantiate(data.ImpactEffect, transform);
            instance.SetActive(false);
            EffectCreatedCount++;
            return instance.AddComponent<PooledImpactEffect>();
        }

        private void OnDestroy()
        {
            if (instance == this)
                instance = null;
        }
    }
}
