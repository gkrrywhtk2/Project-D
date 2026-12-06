using UnityEngine;

namespace ProjectD.Monsters
{
    [CreateAssetMenu(fileName = "MonsterData", menuName = "Project D/Monster Data")]
    public sealed class MonsterData : ScriptableObject
    {
        [SerializeField] private string monsterName = "Monster";
        [SerializeField] private MonsterUnit prefab;
        [SerializeField, Min(1f)] private float maxHealth = 100f;
        [SerializeField, Min(0f)] private float moveSpeed = 0.8f;
        [SerializeField, Min(0f)] private float detectionRange = 6f;
        [SerializeField, Min(0f)] private float attackDamage = 1f;
        [Tooltip("Attack animation speed multiplier. 1 uses the original speed; 2 attacks twice as fast.")]
        [SerializeField, Min(0.01f)] private float attackSpeed = 1f;
        [Tooltip("The point in each attack animation at which damage is applied.")]
        [SerializeField, Range(0f, 1f)] private float attackHitMoment = 0.42f;

        public string MonsterName => monsterName;
        public MonsterUnit Prefab => prefab;
        public float MaxHealth => Mathf.Max(1f, maxHealth);
        public float MoveSpeed => Mathf.Max(0f, moveSpeed);
        public float DetectionRange => Mathf.Max(0f, detectionRange);
        public float AttackDamage => Mathf.Max(0f, attackDamage);
        public float AttackSpeed => Mathf.Max(0.01f, attackSpeed);
        public float AttackHitMoment => Mathf.Clamp01(attackHitMoment);
    }
}
