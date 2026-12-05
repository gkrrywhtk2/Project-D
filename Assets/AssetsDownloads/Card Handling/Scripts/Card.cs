using UnityEngine;
using UnityEngine.UI;
using System.Collections;

namespace CardHandling
{
    public class Card : MonoBehaviour
    {
        [SerializeField] private CardValue value;
        [SerializeField] private CardSuit suit;
        [SerializeField] private CardStyle style;

        public CardValue Value
        {
            get
            {
                return value;
            }
        }

        public CardSuit Suit
        {
            get
            {
                return suit;
            }
        }

        public CardStyle Style
        {
            get
            {
                return style;
            }
        }

        [Header("Hover")]
        [Tooltip("Maximum card tilt (x axis) when the mouse is at the top/bottom edge of the card")]
        [SerializeField] private float maxVerticalRotation;
        [Tooltip("Maximum card tilt (y axis) when the mouse is at the left/right edge of the card")]
        [SerializeField] private float maxHorizontalRotation;
        [Tooltip("How fast the card tilts towards the mouse position")]
        [SerializeField] private float rotationLerpSpeed;

        [Header("Drag")]
        [Tooltip("When disabled, cards will move back to their current holder (hand / slot) after being dragged")]
        [SerializeField] public bool canBeDroppedAnywhere;
        [Tooltip("How fast the card lerps towards the mouse position when dragged")]
        [SerializeField] private float dragLerpSpeed;
        [Tooltip("Cards are increased to this scale when picked up")]
        [SerializeField] private float scaleWhenDragged;
        [Tooltip("The shadow under the card is moved down by this amount when picked up (this helps to achieve a sense of depth)")]
        [SerializeField] private float shadowDragOffset;
        private float shadowStartY;

        [Header("Movement")]
        [Tooltip("How fast the card lerps towards its desired position")]
        [SerializeField] private float movementLerpSpeed;
        [Tooltip("How fast the card rotates (z axis) when moving or being dragged")]
        [SerializeField] private float rotationWhileMovingLerpSpeed;
        [Tooltip("Max rotation of the card (z axis) when moving")]
        [SerializeField] private float maxRotationWhileMoving;

        [Header("Flip")]
        [Tooltip("How long the card flip animation is")]
        [SerializeField] private float flipAnimationDuration;

        [Header("Visuals")]
        [SerializeField] private Material normalMaterial;
        [SerializeField] private Material holographicMaterial;
        [SerializeField] private Material foilMaterial;

        [Header("References")]
        [SerializeField] private Image hoverArea;
        [SerializeField] public Image cardShadow;
        [SerializeField] private Image cardVisual;
        [SerializeField] private RectTransform cardVisualParent;

        private CardUI cardUI;

        [HideInInspector] public CardSlot currentSlot;
        [HideInInspector] public PlayerHand currentHand;

        [HideInInspector] public Vector2 desiredPosition;
        [HideInInspector] public RectTransform anchor;

        private float xPosLastFrame;
        float xRot;
        float yRot;
        private float zRot;

        private Material mat;

        private bool isMousedOver;
        private bool isBeingDragged;

        private bool isFaceUp;
        private bool isInFlipAnimation;
        [HideInInspector] public bool canBeFlipped;                 //if true, allows the player to flip the card
        [HideInInspector] public bool canBeDragged;                 //if true, allows the player to drag the card

        [HideInInspector] public int sortingOrderWhenStationary;    //desired sorting order of the card when it reaches a stationary state
        [HideInInspector] public bool hasPendingEnterEvent;         //true if the card is still moving towards a slot or hand, which it will then enter
        
        public bool IsFaceUp
        {
            get
            {
                return isFaceUp;
            }
        }

        /// <summary>
        /// This is only used for setting the initial state of the card. To turn a card over, please use card.Flip()
        /// </summary>
        /// <param name="faceUp"></param>
        public void SetFaceUp(bool faceUp)
        {
            isFaceUp = faceUp;
        }

        public bool IsBeingDragged
        {
            get
            {
                return isBeingDragged;
            }
        }

        private Vector2 ActualAnchorPosition
        {
            get
            {
                if (anchor != null)
                {
                    return anchor.position;
                }
                else
                {
                    return desiredPosition;
                }
            }
        }

        public bool IsMoving
        {
            get
            {
                //numerical value here is the threshold at which cards are considered to have reached their desired position. Once they reach the position, events are fired and they revert to their sortingOrderWhenStationary
                return (ActualAnchorPosition - rt.anchoredPosition).magnitude > 170f && !IsBeingDragged && hasPendingEnterEvent;
            }
        }

        RectTransform rt;

        public RectTransform RT
        {
            get
            {
                return rt;
            }
        }

        Canvas canvas;

        public Canvas Canvas
        {
            get
            {
                if (canvas == null)
                {
                    canvas = GetComponent<Canvas>();
                }

                return canvas;
            }
        }

        void Start()
        {
            //card initialise
            InitReferences();

            shadowStartY = cardShadow.rectTransform.anchoredPosition.y;

            cardVisual.sprite = isFaceUp ? cardUI.cardVisualData.GetFrontVisualForCard(suit, value) : cardUI.cardVisualData.cardBack;
            cardVisual.rectTransform.localRotation = Quaternion.Euler(0, isFaceUp ? 180 : 0, 0);

            transform.localRotation = Quaternion.Euler(0, isFaceUp ? 180 : 0, 0);
            xPosLastFrame = rt.anchoredPosition.x;

            SetStyle(style);

            canBeDragged = true;
            canBeFlipped = true;
        }

        public void InitReferences()
        {
            cardUI = FindFirstObjectByType<CardUI>();

            rt = GetComponent<RectTransform>();
            canvas = GetComponent<Canvas>();
            desiredPosition = rt.anchoredPosition;
        }

        void Update()
        {
            if(anchor != null)
            {
                desiredPosition = anchor.position;
            }

            if (isMousedOver && !isInFlipAnimation)
            {
                //calculate card tilt as the mouse hovers over it
                xRot = Mathf.Lerp(xRot, (((Input.mousePosition.y - (Screen.height / 2f)) - rt.anchoredPosition.y) / (rt.sizeDelta.y / 2f)) * maxVerticalRotation, Time.deltaTime * rotationLerpSpeed);
                yRot = Mathf.Lerp(yRot, (((Input.mousePosition.x - (Screen.width / 2f)) - rt.anchoredPosition.x) / (rt.sizeDelta.x / 2f)) * -maxHorizontalRotation, Time.deltaTime * rotationLerpSpeed);
            }
            else
            {
                //rotate back to flat if the mouse is not over this card
                xRot = Mathf.Lerp(xRot, 0, Time.deltaTime * rotationLerpSpeed);
                yRot = Mathf.Lerp(yRot, 0, Time.deltaTime * rotationLerpSpeed);
            }

            //set tilt rotation
            cardVisualParent.localRotation = Quaternion.Euler(xRot, yRot * (isFaceUp ? -1 : 1), cardVisualParent.localEulerAngles.z);

            if (isBeingDragged)
            {
                //lerp the card towards the mouse if it is being dragged
                Vector2 screenSpace = new Vector2(Input.mousePosition.x, Input.mousePosition.y) - new Vector2(Screen.width / 2f, Screen.height / 2f);
                screenSpace /= new Vector2(Screen.width, Screen.height);

                screenSpace *= new Vector2(3840, 2160);

                rt.anchoredPosition = Vector2.Lerp(rt.anchoredPosition, screenSpace, Time.deltaTime * dragLerpSpeed);
            }
            else
            {
                //lerp the card towards its desired position
                rt.anchoredPosition = Vector2.Lerp(rt.anchoredPosition, ActualAnchorPosition, Time.deltaTime * movementLerpSpeed);
            }

            //if we are not dragging a card, enable hovering
            hoverArea.raycastTarget = cardUI.currentDraggedCard == null;

            //rotate card along the z axis as it moves
            float xDelta = Mathf.Clamp(xPosLastFrame - rt.anchoredPosition.x, -maxRotationWhileMoving, maxRotationWhileMoving);
            xDelta *= isFaceUp ? -1 : 1;

            zRot = Mathf.Lerp(zRot, xDelta, Time.deltaTime * rotationWhileMovingLerpSpeed);

            Vector3 euler = transform.localEulerAngles;
            euler.z = zRot;

            transform.localRotation = Quaternion.Euler(euler);

            xPosLastFrame = rt.anchoredPosition.x;

            //apply rotation values to the material, for shimmer effects
            if (mat != null)
            {
                mat.SetVector("_Rotation", new Vector4(xRot, yRot, 0, 0));
            }

            if (!IsMoving && !IsBeingDragged)
            {
                //card has reached its desired destination, so we set the sorting order appropriately
                canvas.sortingOrder = sortingOrderWhenStationary;

                if (hasPendingEnterEvent)
                {
                    //if we have reached the end of a movement, raise the required ui event
                    hasPendingEnterEvent = false;

                    if (currentSlot != null)
                    {
                        cardShadow.enabled = false;
                        cardUI.cardEnteredSlotEvent.Invoke(this, currentSlot);
                        Debug.Log("card entered slot: " + gameObject.name);
                    }
                    else if (currentHand != null)
                    {
                        cardShadow.enabled = false;
                        cardUI.cardEnteredHandEvent.Invoke(this, currentHand);
                        Debug.Log("card added to hand: " + gameObject.name);
                    }
                }
            }
        }


        public void SetValue(CardValue newValue)
        {
            value = newValue;
            cardVisual.sprite = isFaceUp ? cardUI.cardVisualData.GetFrontVisualForCard(suit, value) : cardUI.cardVisualData.cardBack;
        }

        public void SetSuit(CardSuit newSuit)
        {
            suit = newSuit;
            cardVisual.sprite = isFaceUp ? cardUI.cardVisualData.GetFrontVisualForCard(suit, value) : cardUI.cardVisualData.cardBack;
        }

        public void SetStyle(CardStyle style)
        {
            this.style = style;

            switch (style)
            {
                case CardStyle.normal:
                    mat = new Material(normalMaterial);
                    cardVisual.material = mat;
                    break;

                case CardStyle.holographic:
                    mat = new Material(holographicMaterial);
                    cardVisual.material = mat;
                    break;

                case CardStyle.foil:
                    mat = new Material(foilMaterial);
                    cardVisual.material = mat;
                    break;
            }
        }

        public void OnPointerEnter()
        {
            isMousedOver = true;
        }

        public void OnPointerExit()
        {
            isMousedOver = false;
        }

        public void OnPointerDown()
        {
            //cards that are moving to a desired position are prevented from being dragged
            if (isMousedOver && !isBeingDragged && !hasPendingEnterEvent)
            {
                if (Input.GetMouseButtonDown(0) && canBeDragged)
                {
                    //left mouse down to start dragging the card
                    cardUI.currentDraggedCard = this;
                    isBeingDragged = true;
                    canvas.sortingOrder = CardUI.draggedCardSortingValue;
                    hoverArea.raycastTarget = false;
                    cardShadow.enabled = true;
                    StartCoroutine(CardPickUpDownAnimation(true));
                    cardUI.cardPickedUpEvent.Invoke(this);
                    Debug.Log("card picked up: " + gameObject.name);
                }
                else if (Input.GetMouseButtonDown(1) && canBeFlipped)
                {
                    //right click to flip the card
                    Flip();
                }
            }
        }

        public void OnPointerUp()
        {
            if (isBeingDragged && Input.GetMouseButtonUp(0))
            {
                //we have let go of the card, drop it
                isBeingDragged = false;
                cardUI.cardDroppedEvent.Invoke(this);
                Debug.Log("card dropped: " + gameObject.name);
                hoverArea.raycastTarget = true;
                StartCoroutine(CardPickUpDownAnimation(false));

                if (cardUI.currentHoveredCardSlot != null && cardUI.currentHoveredCardSlot.acceptsDraggedCards && !cardUI.currentHoveredCardSlot.IsFull)
                {
                    //if we are over a slot, move the card to that slot
                    cardUI.MoveCardToSlot(this, cardUI.currentHoveredCardSlot);
                }
                else if (cardUI.currentHoveredPlayerHand != null && (!cardUI.currentHoveredPlayerHand.IsFull || cardUI.currentHoveredPlayerHand.cards.Contains(this)))
                {
                    //if we are over a hand, move the card to that hand
                    cardUI.MoveCardToHand(this, cardUI.currentHoveredPlayerHand);
                }
                else if (canBeDroppedAnywhere)
                {
                    //this card can be dropped anywhere, so remove it from the current hand or slot as needed

                    if (currentSlot != null && cardUI.currentHoveredCardSlot == null)
                    {
                        currentSlot.RemoveCardFromSlot(this);
                        desiredPosition = rt.anchoredPosition;
                    }
                    else if (currentHand != null && cardUI.currentHoveredPlayerHand == null)
                    {
                        cardUI.cardLeftHandEvent.Invoke(this, currentHand);
                        Debug.Log("card left hand: " + gameObject.name);
                        currentHand = null;
                        desiredPosition = rt.anchoredPosition;
                    }
                    else if(cardUI.currentHoveredCardSlot == null && cardUI.currentHoveredPlayerHand == null)
                    {
                        desiredPosition = rt.anchoredPosition;
                    }
                }
                else if (currentHand != null)
                {
                    //go back to the current hand if the card can't be dropped anywhere
                    cardUI.MoveCardToHand(this, currentHand);
                }

                //update sorting as needed
                if (currentSlot != null)
                {
                    currentSlot.UpdateCardSortingOrders();
                }

                if(!(canBeDroppedAnywhere && currentSlot == null && currentHand == null))
                {
                    cardShadow.enabled = false;
                }

                cardUI.UpdateAllCardSortingOrders();
                cardUI.currentDraggedCard = null;
            }
        }

        public void Flip()
        {
            if (!isInFlipAnimation)
            {
                StartCoroutine(FlipAnimation());
            }
        }

        private IEnumerator FlipAnimation()
        {
            float duration = flipAnimationDuration;

            float t = 0;
            float startRot = transform.localRotation.eulerAngles.y;
            //startRot = cardVisualParent.localRotation.eulerAngles.y;

            float targetRot = isFaceUp ? 0 : 180;

            bool changedFlag = false;
            isInFlipAnimation = true;

            while (t < duration)
            {

                transform.localRotation = Quaternion.Euler(transform.localEulerAngles.x, Mathf.Lerp(startRot, targetRot, t / duration), transform.localEulerAngles.z);
                //cardVisualParent.localRotation = Quaternion.Euler(cardVisualParent.localEulerAngles.x, Mathf.Lerp(startRot, targetRot, t / duration), cardVisualParent.localEulerAngles.z);

                //when we are halfway (card is exactly side-on to the camera), change the card sprite
                if (!changedFlag && t > duration / 2f)
                {
                    changedFlag = true;
                    isFaceUp = !isFaceUp;

                    cardVisual.sprite = isFaceUp ? cardUI.cardVisualData.GetFrontVisualForCard(suit, value) : cardUI.cardVisualData.cardBack;
                    cardVisual.rectTransform.localRotation = Quaternion.Euler(0, isFaceUp ? 180 : 0, 0);
                }

                t += Time.deltaTime;
                yield return null;
            }

            transform.localRotation = Quaternion.Euler(transform.localEulerAngles.x, targetRot, transform.localEulerAngles.z);
            //cardVisualParent.localRotation = Quaternion.Euler(cardVisualParent.localEulerAngles.x, targetRot, cardVisualParent.localEulerAngles.z);
            isInFlipAnimation = false;

            cardUI.cardFlippedEvent.Invoke(isFaceUp);
            Debug.Log("card flipped: " + gameObject.name);
        }

        private IEnumerator CardPickUpDownAnimation(bool pickedUp)
        {
            float duration = 0.1f;

            float t = 0;

            float startY = cardShadow.rectTransform.anchoredPosition.y;
            float target = pickedUp ? shadowDragOffset : shadowStartY;

            float startScale = transform.localScale.x;
            float targetScale = pickedUp ? scaleWhenDragged : 1;
            float scale = startScale;

            //move the card shadow, and increase scale
            while (t < duration)
            {
                cardShadow.rectTransform.anchoredPosition = new Vector2(0, Mathf.Lerp(startY, target, t / duration));
                scale = Mathf.Lerp(startScale, targetScale, t / duration);
                transform.localScale = new Vector3(scale, scale, scale);

                t += Time.deltaTime;
                yield return null;
            }

            cardShadow.rectTransform.anchoredPosition = new Vector2(0, target);
            transform.localScale = new Vector3(targetScale, targetScale, targetScale);
        }

        public void Shake()
        {
            StartCoroutine(ShakeAnimation());
        }

        private IEnumerator ShakeAnimation()
        {
            float duration = 0.5f;
            float shakeSpeed = 2000f;
            float shakeAmplitude = 10f;
            float t = 0;

            while(t < duration)
            {
                float multVal = t < duration / 2f ? Mathf.Clamp01(t / (duration / 2f)) : Mathf.Clamp01(1f - ((t - (duration / 2f)) / (duration / 2f)));
                float zRot = Mathf.Sin(Mathf.Deg2Rad * (t * shakeSpeed)) * shakeAmplitude * multVal;
                cardVisualParent.localRotation = Quaternion.Euler(new Vector3(cardVisualParent.localEulerAngles.x, cardVisualParent.localEulerAngles.y, zRot));
                t += Time.deltaTime;
                yield return null;
            }

            cardVisualParent.localRotation = Quaternion.Euler(new Vector3(cardVisualParent.localEulerAngles.x, cardVisualParent.localEulerAngles.y, 0));
        }
    }

    public enum CardValue
    {
        two,
        three,
        four,
        five,
        six,
        seven,
        eight,
        nine,
        ten,
        jack,
        queen,
        king,
        ace
    }

    public enum CardSuit
    {
        club,
        diamond,
        heart,
        spade
    }

    public enum CardStyle
    {
        normal,
        foil,
        holographic,
    }
}