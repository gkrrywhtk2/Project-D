using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;
using System.Linq;

namespace CardHandling
{
    public class PlayerHand : MonoBehaviour
    {
        [Header("Cards")]
        [Tooltip("How many cards this hand can hold")]
        public int handSize;

        [Header("Hover")]
        [SerializeField] private Color baseColour;
        [SerializeField] private Color hoverColour;

        [Space(20)]
        [SerializeField] private GameObject cardAnchorPrefab;

        private HorizontalLayoutGroup layout;
        private Image image;

        private CardUI cardUI;

        [HideInInspector] public List<Card> cards;
        private List<CardAnchor> cardAnchors;
        private CardAnchor temporaryCardAnchor;

        public bool IsFull
        {
            get
            {
                return cards.Count == handSize;
            }
        }

        void Start()
        {
            cardUI = FindFirstObjectByType<CardUI>();
            cards = new List<Card>();
            cardAnchors = new List<CardAnchor>();

            layout = GetComponent<HorizontalLayoutGroup>();
            image = GetComponent<Image>();
        }

        void Update()
        {
            if (cardUI.currentHoveredPlayerHand == this)
            {
                UpdateCardAnchors();
            }

            if (cardUI.currentDraggedCard == null)
            {
                image.color = baseColour;
            }
        }

        private void UpdateCardAnchors()
        {
            //recalculate anchor positions, and refresh the horizontal layout group

            layout.CalculateLayoutInputVertical();
            layout.CalculateLayoutInputHorizontal();
            layout.SetLayoutVertical();
            layout.SetLayoutHorizontal();

            cards = cards.OrderBy(x => x.RT.anchoredPosition.x).ToList();

            for (int i = 0; i < cards.Count; i++)
            {
                if (!cards[i].IsBeingDragged)
                {
                    cards[i].anchor = cardAnchors[i].RT;
                    cards[i].sortingOrderWhenStationary = i + CardUI.slotsAndHandsSortingValue;
                }
            }
        }

        public void OnPointerEnter()
        {
            cardUI.currentHoveredPlayerHand = this;

            if (cardUI.currentDraggedCard != null)
            {
                image.color = hoverColour;
            }

            //create a new temporary anchor for the (potential) new card
            if (cardUI.currentDraggedCard != null && !cards.Contains(cardUI.currentDraggedCard))
            {
                if (!IsFull)
                {
                    cards.Add(cardUI.currentDraggedCard);
                    temporaryCardAnchor = Instantiate(cardAnchorPrefab, transform).GetComponent<CardAnchor>();
                    cardAnchors.Add(temporaryCardAnchor);

                    UpdateCardAnchors();
                }
            }
        }

        public void OnPointerExit()
        {
            cardUI.currentHoveredPlayerHand = null;

            if (cardUI.currentDraggedCard != null)
            {
                image.color = baseColour;
                cardUI.currentDraggedCard.anchor = null;
            }

            //remove the card that is (potentially) leaving the hand, and its anchor
            if (cardUI.currentDraggedCard != null && cards.Contains(cardUI.currentDraggedCard))
            {
                if (temporaryCardAnchor != null)
                {
                    cardAnchors.Remove(temporaryCardAnchor);
                    Destroy(temporaryCardAnchor.gameObject);
                }
                else
                {
                    CardAnchor anchorToDestroy = null;
                    int index = 0;

                    for (int i = 0; i < cards.Count; i++)
                    {
                        if (cards[i] == cardUI.currentDraggedCard)
                        {
                            anchorToDestroy = cardAnchors[i];
                            index = i;
                        }
                    }

                    cardAnchors.RemoveAt(index);
                    Destroy(anchorToDestroy.gameObject);
                }

                cards.Remove(cardUI.currentDraggedCard);

                UpdateCardAnchors();
            }
        }


        /// <summary>
        /// This is a helper function for the card ui only. To move cards, please use MoveCardToHand
        /// </summary>
        /// <param name="card"></param>
        public void AddCardToHand(Card card)
        {
            if (!cards.Contains(card))
            {
                cards.Add(card);
            }

            if (card.currentHand != this)
            {
                card.hasPendingEnterEvent = true;
            }

            if (card.currentHand != this || card.anchor == null)
            {
                if (temporaryCardAnchor == null)
                {
                    temporaryCardAnchor = Instantiate(cardAnchorPrefab, transform).GetComponent<CardAnchor>();
                    cardAnchors.Add(temporaryCardAnchor);
                }
            }

            card.currentHand = this;

            temporaryCardAnchor = null;

            UpdateCardAnchors();
        }

        public void RemoveCardFromHand(Card card)
        {
            if(cards.Count > 0 && cards.Contains(card))
            {
                CardAnchor anchorToDestroy = null;
                int index = 0;

                for(int i = 0; i < cards.Count; i++)
                {
                    if(cards[i] == card)
                    {
                        anchorToDestroy = cardAnchors[i];
                        index = i;
                    }
                }

                cardAnchors.RemoveAt(index);
                Destroy(anchorToDestroy.gameObject);

                cards.Remove(card);
                card.currentHand = null;
                card.cardShadow.enabled = true;

                UpdateCardAnchors();

                cardUI.cardLeftHandEvent.Invoke(card, this);
                Debug.Log("card left slot: " + card.gameObject.name);
            }
        }
    }
}