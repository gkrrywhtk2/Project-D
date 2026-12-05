using UnityEngine;


namespace CardHandling
{
    //class used to hold all card images. modify this data to suit your needs, or replace it with a different data structure
    [CreateAssetMenu(menuName = "Card Handling/Card Visual Data")]
    public class CardVisualData : ScriptableObject
    {
        public Sprite cardBack;
        public Sprite[] cardImages;

        public Sprite GetFrontVisualForCard(CardSuit suit, CardValue value)
        {
            return cardImages[((int)suit * 13) + (int)value];
        }
    }
}