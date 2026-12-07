using UnityEngine;

namespace ProjectD.Monsters
{
    [CreateAssetMenu(fileName = "MonsterData", menuName = "Project D/Monster Data")]
    public sealed class MonsterData : ScriptableObject
    {
        [SerializeField] private string monsterName = "Monster";
        [Tooltip("The shared MonsterRoot prefab used to spawn this monster.")]
        [SerializeField] private MonsterUnit prefab;
        [Header("Visual")]
        [Tooltip("An animated visual prefab from the monster asset pack.")]
        [SerializeField] private GameObject visualPrefab;
        [Tooltip("Enable valid visual animation events. Attack damage is handled by the monster root.")]
        [SerializeField] private bool enableVisualAnimationEvents;
        [SerializeField] private Vector3 visualOffset = Vector3.zero;
        [SerializeField] private Vector3 visualScale = Vector3.one;
        [Header("Hitbox")]
        [SerializeField] private Vector2 hitboxOffset = new Vector2(0.065f, 0.91f);
        [SerializeField] private Vector2 hitboxSize = new Vector2(1.48f, 2.01f);
        [Header("Stats")]
        [SerializeField, Min(1f)] private float maxHealth = 100f;
        [SerializeField, Min(0f)] private float moveSpeed = 0.8f;
        [SerializeField, Min(0f)] private float detectionRange = 6f;
        [SerializeField, Min(0f)] private float attackDamage = 1f;
        [Tooltip("Attacks per second. 1.00 is one attack per second.")]
        [SerializeField, Min(0.01f)] private float attackSpeed = 1f;
        [Tooltip("The point in each attack animation at which damage is applied.")]
        [SerializeField, Range(0f, 1f)] private float attackHitMoment = 0.42f;
        [Header("Pooling")]
        [SerializeField, Min(0)] private int initialPoolSize = 4;
        [SerializeField, Min(1)] private int maxRetained = 64;

        public string MonsterName => monsterName;
        public MonsterUnit Prefab => prefab;
        public GameObject VisualPrefab => visualPrefab;
        public bool EnableVisualAnimationEvents => enableVisualAnimationEvents;
        public Vector3 VisualOffset => visualOffset;
        public Vector3 VisualScale => visualScale;
        public Vector2 HitboxOffset => hitboxOffset;
        public Vector2 HitboxSize => new Vector2(Mathf.Max(0.01f, hitboxSize.x), Mathf.Max(0.01f, hitboxSize.y));
        public float MaxHealth => Mathf.Max(1f, maxHealth);
        public float MoveSpeed => Mathf.Max(0f, moveSpeed);
        public float DetectionRange => Mathf.Max(0f, detectionRange);
        public float AttackDamage => Mathf.Max(0f, attackDamage);
        public float AttackSpeed => Mathf.Max(0.01f, attackSpeed);
        public float AttackHitMoment => Mathf.Clamp01(attackHitMoment);
        public int InitialPoolSize => Mathf.Min(Mathf.Max(0, initialPoolSize), MaxRetained);
        public int MaxRetained => Mathf.Max(1, maxRetained);
    }
}
