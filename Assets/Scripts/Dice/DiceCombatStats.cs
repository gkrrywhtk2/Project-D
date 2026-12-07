namespace ProjectD.DicePlacement
{
    /// <summary>Stats belonging to one summoned dice, independent of its shared definition.</summary>
    public readonly struct DiceCombatStats
    {
        public float MaxHealth { get; }
        public float AttackPower { get; }
        public float AttackSpeed { get; }
        public float AttackRange { get; }

        public DiceCombatStats(float maxHealth, float attackPower, float attackSpeed, float attackRange)
        {
            MaxHealth = maxHealth;
            AttackPower = attackPower;
            AttackSpeed = attackSpeed;
            AttackRange = attackRange;
        }

        public bool IsValid => IsFinite(MaxHealth) && MaxHealth >= 1f &&
            IsFinite(AttackPower) && AttackPower >= 0f &&
            IsFinite(AttackSpeed) && AttackSpeed > 0f &&
            IsFinite(AttackRange) && AttackRange >= 0f;

        public static DiceCombatStats FromFace(DiceFaceData face) =>
            new DiceCombatStats(face.maxHealth, face.attackPower, face.attackSpeed, face.attackRange);

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
