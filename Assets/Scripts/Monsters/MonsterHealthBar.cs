using UnityEngine;
using UnityEngine.UI;

namespace ProjectD.Monsters
{
    /// <summary>A pre-placed world-space health bar, reused with its monster root.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform), typeof(Canvas))]
    public sealed class MonsterHealthBar : MonoBehaviour
    {
        [SerializeField] private Slider slider;
        [Tooltip("Height in the monster root's local units.")]
        [SerializeField, Min(0.01f)] private float barHeight = 0.24f;
        [Tooltip("Space above the HITBOX in the monster root's local units.")]
        [SerializeField, Min(0f)] private float gapAboveHitbox = 0.12f;
        [SerializeField, Min(1f)] private float pixelsPerUnit = 100f;

        private RectTransform barRect;
        private RectTransform sliderRect;
        private bool hasLayout;

        /// <summary>Configure once per spawn, after the monster's HITBOX has been restored.</summary>
        internal void ResetForSpawn(Transform monsterRoot, BoxCollider2D hitbox)
        {
            Hide();
            hasLayout = false;
            if (monsterRoot == null || hitbox == null || slider == null)
                return;

            if (barRect == null)
                barRect = (RectTransform)transform;
            if (sliderRect == null)
                sliderRect = slider.transform as RectTransform;
            if (sliderRect == null)
                return;

            Matrix4x4 hitboxToRoot = monsterRoot.worldToLocalMatrix * hitbox.transform.localToWorldMatrix;
            Vector3 center = hitboxToRoot.MultiplyPoint3x4(hitbox.offset);
            Vector3 xAxis = hitboxToRoot.MultiplyVector(new Vector3(hitbox.size.x * 0.5f, 0f, 0f));
            Vector3 yAxis = hitboxToRoot.MultiplyVector(new Vector3(0f, hitbox.size.y * 0.5f, 0f));
            float halfWidth = Mathf.Abs(xAxis.x) + Mathf.Abs(yAxis.x);
            float halfHeight = Mathf.Abs(xAxis.y) + Mathf.Abs(yAxis.y);
            float height = Mathf.Max(0.01f, barHeight);
            float units = Mathf.Max(1f, pixelsPerUnit);
            Vector2 size = new Vector2(Mathf.Max(0.01f, 2f * halfWidth) * units, height * units);

            barRect.localRotation = Quaternion.identity;
            barRect.localScale = Vector3.one / units;
            barRect.localPosition = new Vector3(center.x, center.y + halfHeight + Mathf.Max(0f, gapAboveHitbox) + height * 0.5f, center.z);
            barRect.sizeDelta = size;
            sliderRect.sizeDelta = size;
            slider.SetValueWithoutNotify(slider.maxValue);
            hasLayout = true;
        }

        internal void ShowHealth(float current, float maximum)
        {
            if (!hasLayout || slider == null || maximum <= 0f || current <= 0f)
            {
                Hide();
                return;
            }
            if (!gameObject.activeSelf)
                gameObject.SetActive(true);
            slider.SetValueWithoutNotify(Mathf.Lerp(slider.minValue, slider.maxValue, Mathf.Clamp01(current / maximum)));
        }

        internal void Hide()
        {
            if (gameObject.activeSelf)
                gameObject.SetActive(false);
        }

        internal bool TryGetDamageTextAnchor(out Vector3 worldPosition)
        {
            if (!hasLayout || barRect == null)
            {
                worldPosition = default;
                return false;
            }
            worldPosition = barRect.TransformPoint(new Vector3(0f, barRect.rect.height * 0.5f, 0f));
            return true;
        }
    }
}
