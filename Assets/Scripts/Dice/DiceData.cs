using System;
using ProjectD.Combat;
using ProjectD.Shop;
using UnityEngine;
using UnityEngine.Serialization;

namespace ProjectD.DicePlacement
{
    public enum DiceTargetPriority
    {
        First,
        Last,
        Strongest,
        Weakest,
        Closest
    }

    [Serializable]
    public struct DiceFaceData
    {
        [Range(1, 6)] public int pips;
        public Sprite sprite;
        [Min(1f)] public float maxHealth;
        [FormerlySerializedAs("damage")]
        [Min(0f)] public float attackPower;
        [Tooltip("Attacks per second. 1.00 is one attack per second.")]
        [Min(0.01f)] public float attackSpeed;
        [Min(0f)] public float attackRange;
        [Tooltip("Critical chance in percent: 10 means 10%.")]
        [Range(0f, 100f)] public float criticalChancePercent;
        [Tooltip("Critical damage in percent of normal damage: 150 means 1.5x.")]
        [Min(100f)] public float criticalDamagePercent;
        [HideInInspector] public float cooldown;
    }

    [CreateAssetMenu(fileName = "DiceData", menuName = "Project D/Dice Data")]
    public sealed class DiceData : ScriptableObject, ISerializationCallbackReceiver
    {
        [SerializeField] private string diceName = "Normal Dice";
        [SerializeField, HideInInspector] private string grade = "Normal";
        [SerializeField] private ShopRarity rarity;
        [SerializeField, HideInInspector] private int dataVersion;
        [SerializeField] private DiceTargetPriority targetPriority = DiceTargetPriority.First;
        [SerializeField, HideInInspector, Min(0f)] private float attackRange = 7.5f;
        [SerializeField, HideInInspector, Min(1f)] private float maxHealth = 3f;
        [SerializeField] private DiceFaceData[] faces = CreateDefaultFaces();
        [SerializeField] private DiceAbilityData ability;
        [SerializeField, HideInInspector] private ProjectileData projectile;
        [SerializeField] private AudioClip attackSound;
        [SerializeField, Range(0f, 1f)] private float attackSoundVolume = 0.12f;

        public string DiceName => diceName;
        public string Grade => rarity.ToString();
        public ShopRarity Rarity => rarity;
        public DiceTargetPriority TargetPriority => targetPriority;
        public float AttackRange => Mathf.Max(0f, attackRange);
        public float MaxHealth => Mathf.Max(1f, maxHealth);
        public DiceAbilityData Ability => ability;
        // Existing definitions without an ability asset continue to use their previous projectile.
        public ProjectileData Projectile => projectile;
        public AudioClip AttackSound => attackSound;
        public float AttackSoundVolume => Mathf.Clamp01(attackSoundVolume);

        public bool HasAllFaces()
        {
            for (int pips = 1; pips <= 6; pips++)
            {
                if (!TryGetFace(pips, out _))
                    return false;
            }
            return true;
        }

        public bool TryGetFace(int pips, out DiceFaceData face)
        {
            if (pips >= 1 && pips <= 6 && faces != null)
            {
                foreach (DiceFaceData candidate in faces)
                {
                    if (candidate.pips != pips)
                        continue;

                    DiceFaceData resolved = candidate;
                    // Older definitions stored health and range once and attack timing in seconds.
                    if (resolved.maxHealth <= 0f)
                    {
                        resolved.maxHealth = MaxHealth;
                        resolved.attackRange = AttackRange;
                    }
                    if (resolved.attackSpeed <= 0f && resolved.cooldown > 0f)
                        resolved.attackSpeed = 1f / resolved.cooldown;

                    if (resolved.sprite != null && resolved.maxHealth >= 1f &&
                        resolved.attackPower >= 0f && resolved.attackSpeed > 0f &&
                        resolved.attackRange >= 0f &&
                        IsFinite(resolved.criticalChancePercent) && resolved.criticalChancePercent >= 0f &&
                        resolved.criticalChancePercent <= 100f && IsFinite(resolved.criticalDamagePercent) &&
                        resolved.criticalDamagePercent >= 100f)
                    {
                        face = resolved;
                        return true;
                    }
                }
            }

            face = default;
            return false;
        }

        private static DiceFaceData[] CreateDefaultFaces()
        {
            var result = new DiceFaceData[6];
            for (int i = 0; i < result.Length; i++)
            {
                result[i].pips = i + 1;
                result[i].criticalChancePercent = 10f;
                result[i].criticalDamagePercent = 150f;
            }
            return result;
        }

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        public void OnBeforeSerialize() => MigrateSerializedData();

        public void OnAfterDeserialize() => MigrateSerializedData();

        private void MigrateSerializedData()
        {
            if (dataVersion >= 2)
                return;
            if (dataVersion == 0 && Enum.TryParse(grade, true, out ShopRarity legacyRarity))
                rarity = legacyRarity;
            if (faces != null)
            {
                for (int i = 0; i < faces.Length; i++)
                {
                    faces[i].criticalChancePercent = 10f;
                    faces[i].criticalDamagePercent = 150f;
                }
            }
            dataVersion = 2;
        }
    }
}
