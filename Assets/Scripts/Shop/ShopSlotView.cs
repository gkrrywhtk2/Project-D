using DG.Tweening;
using ProjectD.DicePlacement;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ProjectD.Shop
{
    [RequireComponent(typeof(RectTransform), typeof(CanvasGroup))]
    public sealed class ShopSlotView : MonoBehaviour, IInitializePotentialDragHandler,
        IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField] private Image rarityBorder;
        [SerializeField] private Image artworkBackground;
        [SerializeField] private Image nameplate;
        [SerializeField] private Image diceFace;
        [SerializeField] private TMP_Text diceName;
        [SerializeField] private TMP_Text price;
        [SerializeField] private TMP_Text pipLabel;
        [SerializeField] private GameObject offerContent;
        [SerializeField] private GameObject emptyContent;
        [SerializeField] private CanvasGroup visualGroup;
        [Header("Card Finish")]
        [SerializeField] private Color artworkTint = new Color32(227, 236, 222, 255);
        [SerializeField, Range(0f, 1f)] private float artworkRarityBlend = 0.29f;
        [SerializeField] private Color nameplateTint = new Color32(32, 60, 54, 255);
        [SerializeField, Range(0f, 1f)] private float nameplateRarityBlend = 0.30f;
        [SerializeField] private Color emptyBorder = new Color32(70, 106, 88, 255);
        [Header("Hover Color")]
        [SerializeField] private Color hoverColor = new Color(0.84f, 0.92f, 0.89f, 1f);
        [SerializeField, Min(0f)] private float hoverFadeDuration = 0.12f;

        private DiceShopController owner;
        private int slotIndex;
        private int pointerId;
        private bool dragging;
        private bool sourceDragging;
        private bool hasOffer;
        private bool hovering;
        private Tween refreshTween;
        private Vector3 refreshRestScale;
        private bool refreshPopping;

        public RectTransform Rect => (RectTransform)transform;
        public Image FaceImage => diceFace;
        public TMP_Text NameText => diceName;
        public TMP_Text PriceText => price;
        public Image Border => rarityBorder;

        public void Bind(DiceShopController shop, int index) { owner = shop; slotIndex = index; }

        public void Render(ShopOffer offer, Color color)
        {
            if (visualGroup != null) visualGroup.alpha = 1f;
            bool visible = offer.Available && offer.Data != null && offer.Data.TryGetFace(offer.Pips, out _);
            if (!visible)
            {
                StopRefreshPop();
                SetHover(false, true);
            }
            hasOffer = visible;
            if (offerContent != null) offerContent.SetActive(visible);
            if (emptyContent != null) emptyContent.SetActive(!visible);
            if (rarityBorder != null) rarityBorder.color = visible ? color : emptyBorder;
            if (!visible) return;

            offer.Data.TryGetFace(offer.Pips, out DiceFaceData face);
            if (diceFace != null) diceFace.sprite = face.sprite;
            if (diceName != null) diceName.text = offer.Data.DiceName;
            if (price != null) price.text = offer.Price.ToString();
            if (pipLabel != null) pipLabel.SetText(offer.Pips == 1 ? "{0} PIP" : "{0} PIPS", offer.Pips);
            if (nameplate != null) nameplate.color = Color.Lerp(nameplateTint, color, nameplateRarityBlend);
            if (artworkBackground != null) artworkBackground.color = Color.Lerp(artworkTint, color, artworkRarityBlend);
        }

        public void SetSourceDragging(bool active)
        {
            sourceDragging = active;
            if (active)
            {
                StopRefreshPop();
                SetHover(false, true);
            }
            if (visualGroup != null) visualGroup.alpha = active ? 0.52f : 1f;
        }

        public void PlayRefreshPop(float startScale, float duration)
        {
            StopRefreshPop();
            if (!hasOffer || !isActiveAndEnabled || duration <= 0f) return;

            refreshRestScale = Rect.localScale;
            refreshPopping = true;
            float scale = Mathf.Clamp(startScale, 0.1f, 1f);
            Rect.localScale = new Vector3(refreshRestScale.x * scale, refreshRestScale.y * scale, refreshRestScale.z);
            refreshTween = Rect.DOScale(refreshRestScale, duration)
                .SetEase(Ease.OutBack)
                .SetUpdate(true)
                .SetRecyclable(true)
                .OnComplete(FinishRefreshPop);
        }

        private void FinishRefreshPop()
        {
            refreshTween = null;
            refreshPopping = false;
        }

        private void StopRefreshPop()
        {
            if (!refreshPopping) return;
            refreshTween?.Kill();
            refreshTween = null;
            Rect.localScale = refreshRestScale;
            refreshPopping = false;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (!hasOffer || owner == null || owner.IsDragging || sourceDragging || dragging) return;
            SetHover(true);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (hovering) SetHover(false);
        }

        private void SetHover(bool active, bool instant = false)
        {
            hovering = active;
            Color tint = active ? hoverColor : Color.white;
            float duration = instant ? 0f : Mathf.Max(0f, hoverFadeDuration);
            FadeGraphic(rarityBorder, tint, duration);
            FadeGraphic(artworkBackground, tint, duration);
            FadeGraphic(nameplate, tint, duration);
        }

        private static void FadeGraphic(Graphic graphic, Color color, float duration)
        {
            if (graphic != null) graphic.CrossFadeColor(color, duration, true, true);
        }

        public void OnInitializePotentialDrag(PointerEventData eventData) { eventData.useDragThreshold = false; }
        public void OnBeginDrag(PointerEventData eventData)
        {
            if (owner == null || eventData.button != PointerEventData.InputButton.Left) return;
            pointerId = eventData.pointerId;
            dragging = owner.BeginDrag(slotIndex, this, eventData.position, eventData.pressEventCamera);
        }
        public void OnDrag(PointerEventData eventData)
        {
            if (dragging && eventData.pointerId == pointerId && owner != null)
                owner.MoveDrag(eventData.position, eventData.pressEventCamera);
        }
        public void OnEndDrag(PointerEventData eventData)
        {
            if (dragging && eventData.pointerId == pointerId && owner != null)
                owner.EndDrag(eventData.position);
            dragging = false;
        }
        private void OnDisable()
        {
            StopRefreshPop();
            SetHover(false, true);
            if (dragging && owner != null) owner.CancelDrag(this);
            dragging = false;
            sourceDragging = false;
        }
    }
}
