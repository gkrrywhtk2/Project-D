using ProjectD.DicePlacement;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ProjectD.Cards
{
    [RequireComponent(typeof(RectTransform), typeof(CanvasGroup))]
    public sealed class DiceHandCard : MonoBehaviour, IPointerDownHandler, IPointerUpHandler,
        IInitializePotentialDragHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        [SerializeField, Min(0.1f)] private float movementSpeed = 12f;

        private RectTransform rect;
        private RectTransform parentRect;
        private CanvasGroup canvasGroup;
        private RectTransform anchor;
        private DiceHandController hand;
        private DiceGridController grid;
        private Vector2 lastPointerPosition;
        private int activePointerId;
        private bool holding;
        private bool dragging;
        private bool showingDice;

        public RectTransform Anchor => anchor;
        public bool IsHolding => holding;
        public bool IsShowingDice => showingDice;

        private void Awake()
        {
            rect = (RectTransform)transform;
            parentRect = rect.parent as RectTransform;
            canvasGroup = GetComponent<CanvasGroup>();
        }

        public void Initialize(DiceHandController owner, DiceGridController gridController, RectTransform targetAnchor)
        {
            hand = owner;
            grid = gridController;
            anchor = targetAnchor;
        }

        private void Update()
        {
            if (!holding && anchor != null)
            {
                float amount = 1f - Mathf.Exp(-movementSpeed * Time.unscaledDeltaTime);
                rect.position = Vector3.Lerp(rect.position, anchor.position, amount);
            }
            else if (holding && dragging && showingDice && hand != null && grid != null)
            {
                grid.MovePreview(lastPointerPosition);
                hand.ShowDicePreview(lastPointerPosition);
            }
        }

        public void OnInitializePotentialDrag(PointerEventData eventData)
        {
            eventData.useDragThreshold = false;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (holding || hand == null || grid == null || parentRect == null ||
                eventData.button != PointerEventData.InputButton.Left || !hand.TryBeginDrag(this))
                return;

            holding = true;
            dragging = false;
            activePointerId = eventData.pointerId;
            lastPointerPosition = eventData.position;
            canvasGroup.blocksRaycasts = false;
            grid.BeginPreview(lastPointerPosition);
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (holding && eventData.pointerId == activePointerId)
                dragging = true;
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!holding || eventData.pointerId != activePointerId)
                return;

            dragging = true;
            lastPointerPosition = eventData.position;
            grid.MovePreview(lastPointerPosition);
            showingDice = hand.ShouldShowDice(lastPointerPosition) && hand.ShowDicePreview(lastPointerPosition);
            canvasGroup.alpha = showingDice ? 0f : 1f;
            if (showingDice)
                return;

            hand.HideDicePreview();
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRect, eventData.position,
                    eventData.pressEventCamera, out Vector2 localPointer))
            {
                Vector3 centerOffset = rect.localRotation * Vector3.Scale(rect.rect.center, rect.localScale);
                Vector3 position = rect.localPosition;
                position.x = localPointer.x - centerOffset.x;
                position.y = localPointer.y - centerOffset.y;
                rect.localPosition = position;
            }
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (holding && eventData.pointerId == activePointerId)
                Finish(eventData.position, true);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (holding && eventData.pointerId == activePointerId)
                Finish(eventData.position, true);
        }

        private void OnDisable()
        {
            if (holding)
                Finish(lastPointerPosition, false);
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus && holding)
                Finish(lastPointerPosition, false);
        }

        private void Finish(Vector2 screenPosition, bool allowConsume)
        {
            bool consume = false;
            if (allowConsume && dragging && grid != null)
            {
                grid.MovePreview(screenPosition);
                DiceGridCell cell = grid.HoveredCell;
                consume = cell != null && !cell.IsOccupied;
            }

            holding = false;
            dragging = false;
            showingDice = false;
            canvasGroup.alpha = 1f;
            canvasGroup.blocksRaycasts = !consume;
            if (hand != null)
                hand.FinishDrag(this, consume);
        }
    }
}
