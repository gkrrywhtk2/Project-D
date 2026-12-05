using System.Collections.Generic;
using ProjectD.DicePlacement;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectD.Cards
{
    public sealed class DiceHandController : MonoBehaviour
    {
        [SerializeField] private RectTransform handArea;
        [SerializeField] private RectTransform cardLayer;
        [SerializeField] private DiceHandCard cardPrefab;
        [SerializeField] private Button drawButton;
        [SerializeField] private DiceGridController grid;
        [SerializeField] private SpriteRenderer dicePreview;
        [SerializeField, Min(1)] private int maxCards = 10;
        [SerializeField] private Vector2 cardSize = new Vector2(210f, 250f);
        [SerializeField, Min(0f)] private float cardGap = 18f;
        [SerializeField, Range(0f, 1f)] private float dicePreviewSize = 0.82f;
        [SerializeField, Range(0f, 1f)] private float transformScreenHeight = 0.30f;

        private readonly List<DiceHandCard> cards = new List<DiceHandCard>();
        private readonly List<RectTransform> anchors = new List<RectTransform>();
        private DiceHandCard activeCard;
        private float lastHandWidth = -1f;

        public int CardCount => cards.Count;
        public int MaxCards => maxCards;
        public IReadOnlyList<DiceHandCard> Cards => cards;
        public bool IsDicePreviewVisible => dicePreview != null && dicePreview.enabled;

        private void Awake()
        {
            if (drawButton != null)
                drawButton.onClick.AddListener(DrawCard);
            HideDicePreview();
            UpdateDrawButton();
        }

        private void OnDestroy()
        {
            if (drawButton != null)
                drawButton.onClick.RemoveListener(DrawCard);
        }

        private void LateUpdate()
        {
            if (handArea != null && !Mathf.Approximately(lastHandWidth, handArea.rect.width))
                UpdateAnchors();
        }

        public void Configure(RectTransform area, RectTransform layer, DiceHandCard prefab, Button button,
            DiceGridController gridController, SpriteRenderer preview)
        {
            handArea = area;
            cardLayer = layer;
            cardPrefab = prefab;
            drawButton = button;
            grid = gridController;
            dicePreview = preview;
        }

        public void DrawCard()
        {
            if (cards.Count >= maxCards || handArea == null || cardLayer == null || cardPrefab == null || grid == null)
                return;

            GameObject anchorObject = new GameObject("Card Anchor", typeof(RectTransform));
            RectTransform anchor = (RectTransform)anchorObject.transform;
            anchor.SetParent(handArea, false);
            anchor.anchorMin = anchor.anchorMax = new Vector2(0.5f, 0f);
            anchor.pivot = new Vector2(0.5f, 0.5f);
            anchor.sizeDelta = cardSize;

            DiceHandCard card = Instantiate(cardPrefab, cardLayer);
            card.name = "Normal Dice Card";
            card.Initialize(this, grid, anchor);
            if (drawButton != null && drawButton.transform is RectTransform buttonRect)
                card.transform.position = buttonRect.TransformPoint(buttonRect.rect.center);
            cards.Add(card);
            anchors.Add(anchor);
            UpdateAnchors();
            UpdateCardOrder();
            UpdateDrawButton();
        }

        public bool TryBeginDrag(DiceHandCard card)
        {
            if (activeCard != null || !cards.Contains(card))
                return false;
            activeCard = card;
            card.transform.SetAsLastSibling();
            return true;
        }

        public bool ShouldShowDice(Vector2 screenPosition)
        {
            return Screen.height > 0 && screenPosition.y >= Screen.height * transformScreenHeight;
        }

        public bool ShowDicePreview(Vector2 screenPosition)
        {
            if (dicePreview == null || dicePreview.sprite == null || grid == null ||
                !grid.TryGetWorldPositionAtScreen(screenPosition, out Vector3 worldPosition))
            {
                HideDicePreview();
                return false;
            }

            Vector2 gridSpacing = grid.CellSpacing;
            Vector3 spriteSize = dicePreview.sprite.bounds.size;
            if (spriteSize.x <= 0f || spriteSize.y <= 0f)
            {
                HideDicePreview();
                return false;
            }

            float localSize = Mathf.Min(gridSpacing.x / spriteSize.x, gridSpacing.y / spriteSize.y) * dicePreviewSize;
            Vector3 worldScale = grid.transform.lossyScale;
            dicePreview.transform.rotation = grid.transform.rotation;
            dicePreview.transform.localScale = new Vector3(localSize * Mathf.Abs(worldScale.x),
                localSize * Mathf.Abs(worldScale.y), 1f);
            dicePreview.transform.position = worldPosition;
            dicePreview.enabled = true;
            return true;
        }

        public void HideDicePreview()
        {
            if (dicePreview != null)
                dicePreview.enabled = false;
        }

        public void FinishDrag(DiceHandCard card, bool consume)
        {
            if (activeCard != card)
                return;

            activeCard = null;
            HideDicePreview();
            if (grid != null)
                grid.EndPreview();

            if (consume)
            {
                int index = cards.IndexOf(card);
                if (index >= 0)
                {
                    RectTransform anchor = anchors[index];
                    cards.RemoveAt(index);
                    anchors.RemoveAt(index);
                    Destroy(anchor.gameObject);
                    Destroy(card.gameObject);
                    UpdateAnchors();
                    UpdateDrawButton();
                }
            }

            UpdateCardOrder();
        }

        private void UpdateAnchors()
        {
            if (handArea == null)
                return;

            lastHandWidth = handArea.rect.width;
            int count = anchors.Count;
            float available = Mathf.Max(0f, handArea.rect.width - cardSize.x);
            float step = count > 1 ? Mathf.Min(cardSize.x + cardGap, available / (count - 1)) : 0f;
            for (int i = 0; i < count; i++)
                anchors[i].anchoredPosition = new Vector2((i - (count - 1) * 0.5f) * step, cardSize.y * 0.5f);
        }

        private void UpdateCardOrder()
        {
            foreach (DiceHandCard card in cards)
            {
                if (card != null && card != activeCard)
                    card.transform.SetAsLastSibling();
            }
            if (activeCard != null)
                activeCard.transform.SetAsLastSibling();
        }

        private void UpdateDrawButton()
        {
            if (drawButton != null)
                drawButton.interactable = cards.Count < maxCards;
        }
    }
}
