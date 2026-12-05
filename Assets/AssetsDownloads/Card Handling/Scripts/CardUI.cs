using UnityEngine;
using UnityEngine.Events;
using System.Collections.Generic;
using System.Linq;

namespace CardHandling
{
    public class CardUI : MonoBehaviour
    {
        //ui events for all things cards. add listeners to these to have scripts react to card movements
        [HideInInspector] public UnityEvent<Card, CardSlot> cardLeftSlotEvent;
        [HideInInspector] public UnityEvent<Card, CardSlot> cardEnteredSlotEvent;
        [HideInInspector] public UnityEvent<Card, PlayerHand> cardLeftHandEvent;
        [HideInInspector] public UnityEvent<Card, PlayerHand> cardEnteredHandEvent;
        [HideInInspector] public UnityEvent<Card> cardPickedUpEvent;
        [HideInInspector] public UnityEvent<Card> cardDroppedEvent;
        [HideInInspector] public UnityEvent<Card> cardCreatedEvent;
        [HideInInspector] public UnityEvent<Card> cardDestroyedEvent;
        [HideInInspector] public UnityEvent<bool> cardFlippedEvent;

        //sorting layer ranges to make sure cards are in the right order on screen. Adjust these to suit the maximum amount of cards you need in each category
        public const int slotsAndHandsSortingValue = 1;
        public const int droppedCardsSortingValue = 101;
        public const int movingCardsSortingValue = 201;
        public const int draggedCardSortingValue = 301;

        [Header("References")]
        [HideInInspector] public Card currentDraggedCard;
        [HideInInspector] public CardSlot currentHoveredCardSlot;
        [HideInInspector] public PlayerHand currentHoveredPlayerHand;

        public CardVisualData cardVisualData;
        [SerializeField] private GameObject cardPrefab;

        [HideInInspector] public List<Card> allCards;

        void Start()
        {
            allCards = FindObjectsByType<Card>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).ToList();
            UpdateAllCardSortingOrders();
        }

        public void UpdateAllCardSortingOrders()
        {
            if(currentDraggedCard != null)
            {
                allCards.Remove(currentDraggedCard);
                allCards.Add(currentDraggedCard);
            }

            int droppedCards = 0;
            int movingCards = 0;

            //make sure dropped cards, and any cards that are moving, are in the right order
            for (int i = 0; i < allCards.Count; i++)
            {
                if (allCards[i].currentSlot == null && allCards[i].currentHand == null && !allCards[i].IsMoving)
                {
                    allCards[i].sortingOrderWhenStationary = droppedCards + droppedCardsSortingValue;
                    droppedCards++;
                }

                if (allCards[i].IsMoving && allCards[i].hasPendingEnterEvent)
                {
                    allCards[i].Canvas.sortingOrder = movingCards + movingCardsSortingValue;
                    movingCards++;
                }
            }
        }

        public Card CreateCard(CardValue value, CardSuit suit, CardStyle style = CardStyle.normal, string name = "Card", bool faceUp = false, CardSlot slot = null, float xPositon = 0, float yPosition = 0)
        {
            Vector2 position;

            Card card = Instantiate(cardPrefab, transform).GetComponent<Card>();
            card.InitReferences();
            card.SetValue(value);
            card.SetSuit(suit);
            card.SetStyle(style);
            card.gameObject.name = name;
            card.SetFaceUp(faceUp);

            if (slot != null)
            {
                RectTransform anchor = slot.GetComponent<RectTransform>();
                position = anchor.position;
            }
            else
            {
                position = new Vector2(xPositon, yPosition);
            }

            card.GetComponent<RectTransform>().anchoredPosition = position;

            allCards.Add(card);
            UpdateAllCardSortingOrders();

            cardCreatedEvent.Invoke(card);
            Debug.Log("card created: " + name);

            if (slot != null)
            {
                slot.AddCardToSlot(card);
            }

            return card;
        }

        public void DestroyCard(Card card)
        {
            if(card.currentSlot != null)
            {
                card.currentSlot.RemoveCardFromSlot(card);
            }

            if(card.currentHand != null)
            {
                card.currentHand.RemoveCardFromHand(card);
            }

            cardDestroyedEvent.Invoke(card);
            Debug.Log("card destroyed: " + card.gameObject.name);
            allCards.Remove(card);
            Destroy(card.gameObject);
        }

        /// <summary>
        /// Move a card from anywhere into a specified hand
        /// </summary>
        /// <param name="card"></param>
        /// <param name="hand"></param>
        public void MoveCardToHand(Card card, PlayerHand hand)
        {
            if(hand.IsFull && !hand.cards.Contains(card))
            {
                return;
            }

            if (card.currentSlot != null)
            {
                card.currentSlot.RemoveCardFromSlot(card);
            }

            if (card.currentHand != null && card.currentHand != hand)
            {
                cardLeftHandEvent.Invoke(card, card.currentHand);
                Debug.Log("card left hand: " + card.gameObject.name);
                card.currentHand = null;
            }

            hand.AddCardToHand(card);
            card.currentHand = hand;
            card.cardShadow.enabled = false;
        }


        /// <summary>
        /// Move a card from anywhere into a specified slot
        /// </summary>
        /// <param name="card"></param>
        /// <param name="slot"></param>
        public void MoveCardToSlot(Card card, CardSlot slot)
        {
            if (slot.IsFull)
            {
                return;
            }

            if (card.currentSlot != null)
            {
                card.currentSlot.RemoveCardFromSlot(card);
            }

            if (card.currentHand != null)
            {
                cardLeftHandEvent.Invoke(card, card.currentHand);
                Debug.Log("card left hand: " + card.gameObject.name);
                card.currentHand = null;
            }

            if (card.currentSlot != slot)
            {
                card.hasPendingEnterEvent = true;
            }

            slot.AddCardToSlot(card);
        }
    }
}