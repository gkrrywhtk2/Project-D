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
            if (data == null || data.Prefab == null || available.ContainsKey(data))
                return;

            var stack = new Stack<Projectile>(data.InitialPoolSize);
            available.Add(data, stack);
            for (int i = 0; i < data.InitialPoolSize; i++)
                stack.Push(Create(data));
        }

        public bool TryLaunch(ProjectileData data, Vector3 origin, MonsterUnit target, float damage)
        {
            if (data == null || data.Prefab == null || target == null ||
                !target.IsAlive || !target.isActiveAndEnabled || damage < 0f)
                return false;

            Prewarm(data);
            Stack<Projectile> stack = available[data];
            Projectile projectile = null;
            while (stack.Count > 0 && projectile == null)
                projectile = stack.Pop();
            if (projectile == null)
                projectile = Create(data);
            projectile.Launch(this, data, origin, target, damage);
            return true;
        }

        internal void Return(Projectile projectile, ProjectileData data)
        {
            if (projectile == null)
                return;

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
            return projectile;
        }

        private void OnDestroy()
        {
            if (instance == this)
                instance = null;
        }
    }
}
