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
        [SerializeField, Range(0.1f, 1f)] private float minimumDragScale = 0.5f;
        [SerializeField, Range(0f, 0.95f)] private float diceFadeStart = 0.62f;

        private RectTransform rect;
        private RectTransform parentRect;
        private CanvasGroup canvasGroup;
        private RectTransform anchor;
        private DiceHandController hand;
        private BattleArea battleArea;
        private Vector2 lastPointerPosition;
        private Vector3 initialScale;
        private float initialAlpha;
        private float dragStartScreenY;
        private float diceBlend;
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
            initialScale = rect.localScale;
            initialAlpha = canvasGroup.alpha;
        }

        public void Initialize(DiceHandController owner, BattleArea placementArea, RectTransform targetAnchor)
        {
            hand = owner;
            battleArea = placementArea;
            anchor = targetAnchor;
        }

        private void Update()
        {
            if (!holding && anchor != null)
            {
                float amount = 1f - Mathf.Exp(-movementSpeed * Time.unscaledDeltaTime);
                rect.position = Vector3.Lerp(rect.position, anchor.position, amount);
                rect.localScale = Vector3.Lerp(rect.localScale, initialScale, amount);
            }
            else if (holding && dragging && showingDice && hand != null && battleArea != null)
            {
                if (!hand.ShowDicePreview(lastPointerPosition, diceBlend))
                {
                    showingDice = false;
                    canvasGroup.alpha = initialAlpha;
                }
            }
        }

        public void OnInitializePotentialDrag(PointerEventData eventData)
        {
            eventData.useDragThreshold = false;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (holding || hand == null || battleArea == null || parentRect == null ||
                eventData.button != PointerEventData.InputButton.Left || !hand.TryBeginDrag(this))
                return;

            holding = true;
            dragging = false;
            activePointerId = eventData.pointerId;
            lastPointerPosition = eventData.position;
            dragStartScreenY = eventData.position.y;
            canvasGroup.blocksRaycasts = false;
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
            float progress = hand.GetDiceTransformProgress(lastPointerPosition.y, dragStartScreenY);
            float scale = Mathf.Lerp(1f, minimumDragScale, Mathf.SmoothStep(0f, 1f, progress));
            rect.localScale = new Vector3(initialScale.x * scale, initialScale.y * scale, initialScale.z);
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRect, eventData.position,
                    eventData.pressEventCamera, out Vector2 localPointer))
            {
                Vector3 centerOffset = rect.localRotation * Vector3.Scale(rect.rect.center, rect.localScale);
                Vector3 position = rect.localPosition;
                position.x = localPointer.x - centerOffset.x;
                position.y = localPointer.y - centerOffset.y;
                rect.localPosition = position;
            }

            float blend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(diceFadeStart, 1f, progress));
            showingDice = blend > 0f && hand.ShowDicePreview(lastPointerPosition, blend);
            diceBlend = showingDice ? blend : 0f;
            canvasGroup.alpha = initialAlpha * (1f - diceBlend);
            if (!showingDice)
                hand.HideDicePreview();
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
            if (allowConsume && dragging && battleArea != null)
                consume = battleArea.TrySummonAtScreen(screenPosition);

            holding = false;
            dragging = false;
            showingDice = false;
            diceBlend = 0f;
            canvasGroup.alpha = initialAlpha;
            canvasGroup.blocksRaycasts = !consume;
            if (hand != null)
                hand.FinishDrag(this, consume);
        }
    }
}
