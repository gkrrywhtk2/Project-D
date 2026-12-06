using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectD.Shop
{
    /// <summary>A visual toggle only. A future wave system can read IsLocked.</summary>
    [RequireComponent(typeof(Toggle))]
    public sealed class ShopLockToggle : MonoBehaviour
    {
        [SerializeField] private Toggle toggle;
        [SerializeField] private Image background;
        [SerializeField] private Image icon;
        [SerializeField] private TMP_Text stateText;
        [SerializeField] private Color unlockedBackground = new Color(0.07f, 0.27f, 0.25f);
        [SerializeField] private Color lockedBackground = new Color(0.15f, 0.43f, 0.33f);
        [SerializeField] private Color unlockedIcon = new Color(0.72f, 0.83f, 0.78f);
        [SerializeField] private Color lockedIcon = new Color(1f, 0.83f, 0.36f);
        [SerializeField] private string unlockedLabel = "OFF";
        [SerializeField] private string lockedLabel = "ON";

        public bool IsLocked => toggle != null && toggle.isOn;

        private void Awake()
        {
            if (toggle == null) toggle = GetComponent<Toggle>();
        }

        private void OnEnable()
        {
            if (toggle == null) toggle = GetComponent<Toggle>();
            if (toggle == null) return;
            toggle.onValueChanged.AddListener(UpdateVisual);
            UpdateVisual(toggle.isOn);
        }

        private void OnDisable()
        {
            if (toggle != null) toggle.onValueChanged.RemoveListener(UpdateVisual);
        }

        private void UpdateVisual(bool locked)
        {
            if (background != null) background.color = locked ? lockedBackground : unlockedBackground;
            if (icon != null) icon.color = locked ? lockedIcon : unlockedIcon;
            if (stateText != null)
            {
                stateText.text = locked ? lockedLabel : unlockedLabel;
                stateText.color = locked ? lockedIcon : unlockedIcon;
            }
        }
    }
}
