using UnityEngine;

namespace ProjectD.Combat
{
    [CreateAssetMenu(fileName = "ProjectileData", menuName = "Project D/Projectile Data")]
    public sealed class ProjectileData : ScriptableObject
    {
        [SerializeField] private Projectile prefab;
        [SerializeField, Min(0.01f)] private float speed = 10f;
        [SerializeField, Min(0.01f)] private float hitRadius = 0.1f;
        [SerializeField, Min(0.05f)] private float lifetime = 3f;
        [SerializeField, Min(0.01f)] private float visualScale = 0.4f;
        [SerializeField, Min(0)] private int initialPoolSize = 8;
        [SerializeField, Min(1)] private int maxRetained = 32;

        public Projectile Prefab => prefab;
        public float Speed => Mathf.Max(0.01f, speed);
        public float HitRadius => Mathf.Max(0.01f, hitRadius);
        public float Lifetime => Mathf.Max(0.05f, lifetime);
        public float VisualScale => Mathf.Max(0.01f, visualScale);
        public int InitialPoolSize => Mathf.Min(Mathf.Max(0, initialPoolSize), MaxRetained);
        public int MaxRetained => Mathf.Max(1, maxRetained);
    }
}
