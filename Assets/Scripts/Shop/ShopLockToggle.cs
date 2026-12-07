using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectD.Shop
{
    /// <summary>Controls whether a completed wave replaces the current shop offers.</summary>
    [RequireComponent(typeof(Toggle))]
    public sealed class ShopLockToggle : MonoBehaviour
    {
        [SerializeField] private Toggle toggle;
        [SerializeField] private Image background;
        [SerializeField] private Image icon;
        [SerializeField] private Sprite unlockedSprite;
        [SerializeField] private Sprite lockedSprite;
        [SerializeField] private TMP_Text stateText;
        [SerializeField] private Color unlockedBackground = new Color(0.07f, 0.27f, 0.25f);
        [SerializeField] private Color lockedBackground = new Color(0.15f, 0.43f, 0.33f);
        [SerializeField] private Color unlockedIcon = new Color(0.72f, 0.83f, 0.78f);
        [SerializeField] private Color lockedIcon = new Color(1f, 0.83f, 0.36f);
        [SerializeField] private string unlockedLabel = "OFF";
        [SerializeField] private string lockedLabel = "ON";
        [Header("Sliding Thumb")]
        [SerializeField] private Image thumb;
        [SerializeField] private Color unlockedThumb = new Color32(174, 206, 179, 255);
        [SerializeField] private Color lockedThumb = new Color32(255, 207, 101, 255);
        [SerializeField, Min(0f)] private float slideDuration = 0.15f;

        private Tween slide;

        public bool IsLocked => toggle != null && toggle.isOn;

        private void OnEnable()
        {
            if (toggle == null) toggle = GetComponent<Toggle>();
            if (toggle == null) return;
            UpdateVisual(toggle.isOn);
            if (thumb != null)
            {
                SetThumbPosition(toggle.isOn ? 1f : 0f);
                if (slideDuration > 0f)
                {
                    slide = DOVirtual.Float(0f, 1f, slideDuration, SetThumbPosition)
                        .SetEase(Ease.InOutSine).SetUpdate(true).SetAutoKill(false).Pause();
                    slide.Goto(toggle.isOn ? slideDuration : 0f);
                }
            }
            toggle.onValueChanged.AddListener(OnToggled);
        }

        private void OnDisable()
        {
            if (toggle != null) toggle.onValueChanged.RemoveListener(OnToggled);
            slide?.Kill();
            slide = null;
        }

        private void OnToggled(bool locked)
        {
            UpdateVisual(locked);
            if (slide == null)
            {
                if (thumb != null) SetThumbPosition(locked ? 1f : 0f);
                return;
            }
            if (locked) slide.PlayForward();
            else slide.PlayBackwards();
        }

        private void SetThumbPosition(float progress) => PlaceInTrack(thumb.rectTransform, progress * 0.5f);

        private static void PlaceInTrack(RectTransform rect, float left)
        {
            rect.anchorMin = new Vector2(left, 0f);
            rect.anchorMax = new Vector2(left + 0.5f, 1f);
        }

        private void UpdateVisual(bool locked)
        {
            if (background != null) background.color = locked ? lockedBackground : unlockedBackground;
            if (thumb != null) thumb.color = locked ? lockedThumb : unlockedThumb;
            if (icon != null)
            {
                icon.overrideSprite = locked ? lockedSprite : unlockedSprite;
                icon.color = locked ? lockedIcon : unlockedIcon;
            }
            if (stateText != null)
            {
                stateText.text = locked ? lockedLabel : unlockedLabel;
                if (thumb != null) PlaceInTrack(stateText.rectTransform, locked ? 0f : 0.5f);
                else stateText.color = locked ? lockedIcon : unlockedIcon;
            }
        }
    }
}
