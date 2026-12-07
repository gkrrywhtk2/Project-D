using System;
using ProjectD.DicePlacement;
using UnityEngine;

namespace ProjectD.Shop
{
    public enum ShopRarity { Normal, Uncommon, Rare, Epic, Legendary }

    [Serializable]
    public struct ShopRarityStyle
    {
        public ShopRarity rarity;
        public Color color;
    }

    [Serializable]
    public struct ShopCatalogEntry
    {
        public ShopDiceType type;
        [Range(1, 6)] public int pips;
        [HideInInspector] public ShopRarity rarity;
        [Min(0f)] public float weight;

        public ShopRarity Rarity => type != null && type.DiceData != null ? type.DiceData.Rarity : rarity;
    }

    [CreateAssetMenu(fileName = "DiceShopConfig", menuName = "Project D/Shop/Shop Config")]
    public sealed class DiceShopConfig : ScriptableObject
    {
        [Header("Economy (temporary test settings)")]
        [SerializeField, Min(0)] private int startingGold = 10;
        [SerializeField, Min(0)] private int refreshCost = 2;
        [SerializeField, Min(0)] private int xpCost = 4;
        [SerializeField, Min(1)] private int xpPerPurchase = 4;
        [Tooltip("XP required to advance from each level. The last entry leads to the maximum level.")]
        [SerializeField] private int[] xpToNextLevel = { 2, 6, 10, 16, 24, 36, 50, 70 };
        [Header("Weighted offers")]
        [SerializeField] private ShopCatalogEntry[] entries;
        [SerializeField] private ShopRarityStyle[] rarityStyles;

        public int StartingGold => Mathf.Max(0, startingGold);
        public int RefreshCost => Mathf.Max(0, refreshCost);
        public int XpCost => Mathf.Max(0, xpCost);
        public int XpPerPurchase => Mathf.Max(1, xpPerPurchase);
        public int MaxLevel => (xpToNextLevel != null ? xpToNextLevel.Length : 0) + 1;
        public ShopCatalogEntry[] Entries => entries;
        public int RequiredXp(int level)
        {
            int index = level - 1;
            return xpToNextLevel != null && index >= 0 && index < xpToNextLevel.Length
                ? Mathf.Max(1, xpToNextLevel[index]) : 0;
        }

        public Color GetColor(ShopRarity rarity)
        {
            if (rarityStyles != null)
                foreach (ShopRarityStyle style in rarityStyles)
                    if (style.rarity == rarity) return style.color;
            return Color.white;
        }

        public bool IsEligible(ShopCatalogEntry entry)
        {
            return entry.type != null && entry.type.DiceData != null && entry.type.Prefab != null &&
                entry.type.DiceData.TryGetFace(entry.pips, out _) &&
                entry.type.TryGetPrice(entry.Rarity, out _) &&
                entry.weight > 0f && !float.IsNaN(entry.weight) && !float.IsInfinity(entry.weight);
        }

        public double TotalWeight()
        {
            double total = 0;
            if (entries != null)
                foreach (ShopCatalogEntry entry in entries)
                    if (IsEligible(entry)) total += entry.weight;
            return total;
        }

        public double RarityProbability(ShopRarity rarity)
        {
            double total = TotalWeight();
            if (total <= 0) return 0;
            double amount = 0;
            foreach (ShopCatalogEntry entry in entries)
                if (entry.Rarity == rarity && IsEligible(entry)) amount += entry.weight;
            return amount / total;
        }

        // unitValue is in [0,1); accepting it explicitly makes boundary testing deterministic.
        public bool TryRoll(double unitValue, out ShopCatalogEntry result)
        {
            result = default;
            double total = TotalWeight();
            if (total <= 0 || double.IsNaN(unitValue) || unitValue < 0 || unitValue >= 1) return false;
            double position = unitValue * total;
            foreach (ShopCatalogEntry entry in entries)
            {
                if (!IsEligible(entry)) continue;
                if (position < entry.weight) { result = entry; return true; }
                position -= entry.weight;
            }
            return false;
        }

        public bool Validate(out string message)
        {
            if (entries == null || entries.Length == 0) { message = "The shop catalog is empty."; return false; }
            for (int i = 0; i < entries.Length; i++)
            {
                // A zero weight is a supported way to disable an offer.
                ShopCatalogEntry e = entries[i];
                if (e.weight == 0f) continue;
                if (!IsEligible(e)) { message = "Invalid shop entry at index " + i + ". Check its type, prefab, face, rarity price, and weight."; return false; }
            }
            if (TotalWeight() <= 0) { message = "The shop needs at least one eligible offer with a positive weight."; return false; }
            if (xpToNextLevel == null || xpToNextLevel.Length == 0) { message = "At least one XP threshold is required."; return false; }
            foreach (int threshold in xpToNextLevel)
                if (threshold <= 0) { message = "XP thresholds must be positive."; return false; }
            if (startingGold < 0 || refreshCost < 0 || xpCost < 0 || xpPerPurchase <= 0)
            { message = "Gold costs must be non-negative and XP gain must be positive."; return false; }
            message = null;
            return true;
        }
    }
}
