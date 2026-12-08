namespace ProjectD.DicePlacement
{
    /// <summary>Stats belonging to one summoned dice, independent of its shared definition.</summary>
    public readonly struct DiceCombatStats
    {
        public float MaxHealth { get; }
        public float AttackPower { get; }
        public float AttackSpeed { get; }
        public float AttackRange { get; }
        public float CriticalChancePercent { get; }
        public float CriticalDamagePercent { get; }

        public DiceCombatStats(float maxHealth, float attackPower, float attackSpeed, float attackRange)
            : this(maxHealth, attackPower, attackSpeed, attackRange, 10f, 150f)
        {
        }

        public DiceCombatStats(float maxHealth, float attackPower, float attackSpeed, float attackRange,
            float criticalChancePercent, float criticalDamagePercent)
        {
            MaxHealth = maxHealth;
            AttackPower = attackPower;
            AttackSpeed = attackSpeed;
            AttackRange = attackRange;
            CriticalChancePercent = criticalChancePercent;
            CriticalDamagePercent = criticalDamagePercent;
        }

        public bool IsValid => IsFinite(MaxHealth) && MaxHealth >= 1f &&
            IsFinite(AttackPower) && AttackPower >= 0f &&
            IsFinite(AttackSpeed) && AttackSpeed > 0f &&
            IsFinite(AttackRange) && AttackRange >= 0f &&
            IsFinite(CriticalChancePercent) && CriticalChancePercent >= 0f && CriticalChancePercent <= 100f &&
            IsFinite(CriticalDamagePercent) && CriticalDamagePercent >= 100f;

        public static DiceCombatStats FromFace(DiceFaceData face) =>
            new DiceCombatStats(face.maxHealth, face.attackPower, face.attackSpeed, face.attackRange,
                face.criticalChancePercent, face.criticalDamagePercent);

        public DiceCombatStats WithCritical(float chancePercent, float damagePercent) =>
            new DiceCombatStats(MaxHealth, AttackPower, AttackSpeed, AttackRange, chancePercent, damagePercent);

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
