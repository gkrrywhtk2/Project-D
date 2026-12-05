using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

namespace CardHandling
{
    public class CardSlot : MonoBehaviour
    {
        [Header("Cards")]
        [Tooltip("How many cards this slot can hold")]
        [SerializeField] private int capacity;
        [Tooltip("Can the player manually drag and drop cards into this slot?")]
        public bool acceptsDraggedCards;

        [Header("Hover")]
        [SerializeField] private Color baseColour;
        [SerializeField] private Color hoverColour;

        [HideInInspector] public List<Card> cards;

        private RectTransform rt;
        private Image image;

        private CardUI cardUI;

        public RectTransform RT
        {
            get
            {
                return rt;
            }
        }

        public bool IsFull
        {
            get
            {
                return cards.Count >= capacity;
            }
        }

        public Card TopCard
        {
            get
            {
                if (cards.Count > 0)
                {
                    return cards[cards.Count - 1];
                }

                return null;
            }
        }

        void Start()
        {
            rt = GetComponent<RectTransform>();
            cardUI = FindFirstObjectByType<CardUI>();
            image = GetComponent<Image>();

            cards = new List<Card>();
        }

        void Update()
        {
            if (cardUI.currentDraggedCard == null)
            {
                image.color = baseColour;
            }
        }

        public void OnPointerEnter()
        {
            if (cardUI.currentDraggedCard != null)
            {
                image.color = hoverColour;
            }

            cardUI.currentHoveredCardSlot = this;
        }

        public void OnPointerExit()
        {
            if (cardUI.currentDraggedCard != null)
            {
                image.color = baseColour;
            }

            cardUI.currentHoveredCardSlot = null;
        }

        public void AddCardToSlot(Card card)
        {
            if (!IsFull)
            {
                cards.Add(card);

                card.cardShadow.enabled = true;
                card.currentSlot = this;
                card.anchor = GetComponent<RectTransform>();

                UpdateCardSortingOrders();
            }
        }

        public void RemoveCardFromSlot(Card card)
        {
            if (cards.Count > 0 && cards.Contains(card))
            {
                cards.Remove(card);

                UpdateCardSortingOrders();

                card.currentSlot = null;
                card.anchor = null;
                card.cardShadow.enabled = true;

                cardUI.cardLeftSlotEvent.Invoke(card, this);
                Debug.Log("card left slot: " + card.gameObject.name);
            }
        }

        public void UpdateCardSortingOrders()
        {
            for (int i = 0; i < cards.Count; i++)
            {
                cards[i].sortingOrderWhenStationary = i + CardUI.slotsAndHandsSortingValue;
            }
        }
    }
}