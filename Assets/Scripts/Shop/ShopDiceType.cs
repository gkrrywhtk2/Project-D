using ProjectD.DicePlacement;
using UnityEngine;

namespace ProjectD.Shop
{
    // One type can have different prices for each rarity, independent of face value.
    [CreateAssetMenu(fileName = "ShopDiceType", menuName = "Project D/Shop/Dice Type")]
    public sealed class ShopDiceType : ScriptableObject
    {
        [SerializeField] private DiceData diceData;
        [SerializeField] private DiceUnit prefab;
        [Tooltip("Prices in rarity order: Normal, Uncommon, Rare, Epic, Legendary.")]
        [SerializeField] private int[] rarityPrices = { 1, 2, 3, 4, 5 };

        public DiceData DiceData => diceData;
        public DiceUnit Prefab => prefab;
        public bool TryGetPrice(ShopRarity rarity, out int price)
        {
            int index = (int)rarity;
            price = 0;
            if (rarityPrices == null || index < 0 || index >= rarityPrices.Length || rarityPrices[index] < 0)
                return false;
            price = rarityPrices[index];
            return true;
        }
    }
}
