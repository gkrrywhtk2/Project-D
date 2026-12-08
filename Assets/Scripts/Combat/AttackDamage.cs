using System;

namespace ProjectD.Combat
{
    /// <summary>Values captured when an attack is launched, independent of the attacker lifetime.</summary>
    public readonly struct AttackSnapshot
    {
        public float BaseDamage { get; }
        public float CriticalChancePercent { get; }
        public float CriticalDamagePercent { get; }

        public AttackSnapshot(float baseDamage, float criticalChancePercent, float criticalDamagePercent)
        {
            BaseDamage = baseDamage;
            CriticalChancePercent = criticalChancePercent;
            CriticalDamagePercent = criticalDamagePercent;
        }

        public bool IsValid => IsFinite(BaseDamage) && BaseDamage >= 0f &&
            IsFinite(CriticalChancePercent) && CriticalChancePercent >= 0f && CriticalChancePercent <= 100f &&
            IsFinite(CriticalDamagePercent) && CriticalDamagePercent >= 100f;

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }

    public readonly struct DamageResult
    {
        public float Amount { get; }
        public bool IsCritical { get; }

        public DamageResult(float amount, bool isCritical)
        {
            Amount = amount;
            IsCritical = isCritical;
        }
    }

    public static class DamageCalculator
    {
        // Keep combat rolls independent of the shop's UnityEngine.Random sequence.
        private static System.Random criticalRandom = new System.Random();

        /// <summary>Call once per monster hit, including each target of an area attack.</summary>
        public static DamageResult Resolve(AttackSnapshot attack)
        {
            if (!attack.IsValid)
                return default;

            bool isCritical = attack.CriticalChancePercent >= 100f ||
                (attack.CriticalChancePercent > 0f && criticalRandom.NextDouble() * 100d < attack.CriticalChancePercent);
            double damage = isCritical
                ? (double)attack.BaseDamage * attack.CriticalDamagePercent / 100d
                : attack.BaseDamage;
            return new DamageResult((float)Math.Min(float.MaxValue, damage), isCritical);
        }
    }
}
