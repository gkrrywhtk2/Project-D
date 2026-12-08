using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectD.DicePlacement
{
    /// <summary>Pre-placed world-space health bar for a dice's resting visual bounds.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform), typeof(Canvas))]
    public sealed class DiceHealthBar : MonoBehaviour
    {
        private static readonly Dictionary<Sprite, Rect> spriteBounds = new Dictionary<Sprite, Rect>();
        private static readonly List<Vector2> outlinePoints = new List<Vector2>(16);

        [SerializeField] private Slider slider;
        [Tooltip("Height in the dice root's local units.")]
        [SerializeField, Min(0.01f)] private float barHeight = 0.16f;
        [Tooltip("Space above the dice visual in the dice root's local units.")]
        [SerializeField, Min(0f)] private float gapAboveDice = 0.1f;
        [SerializeField, Min(1f)] private float pixelsPerUnit = 100f;

        private RectTransform barRect;
        private RectTransform sliderRect;
        private bool hasLayout;

        internal void Configure(Sprite sprite, Matrix4x4 visualToRoot)
        {
            hasLayout = false;
            if (sprite == null || slider == null)
            {
                Hide();
                return;
            }

            if (barRect == null)
                barRect = (RectTransform)transform;
            if (sliderRect == null)
                sliderRect = slider.transform as RectTransform;
            if (sliderRect == null)
            {
                Hide();
                return;
            }

            Rect bounds = GetVisualBounds(sprite);
            Vector3 center = visualToRoot.MultiplyPoint3x4(bounds.center);
            Vector3 xAxis = visualToRoot.MultiplyVector(new Vector3(bounds.width * 0.5f, 0f, 0f));
            Vector3 yAxis = visualToRoot.MultiplyVector(new Vector3(0f, bounds.height * 0.5f, 0f));
            float halfWidth = Mathf.Abs(xAxis.x) + Mathf.Abs(yAxis.x);
            float halfHeight = Mathf.Abs(xAxis.y) + Mathf.Abs(yAxis.y);
            float height = Mathf.Max(0.01f, barHeight);
            float units = Mathf.Max(1f, pixelsPerUnit);
            Vector2 size = new Vector2(Mathf.Max(0.01f, 2f * halfWidth) * units, height * units);

            barRect.localRotation = Quaternion.identity;
            barRect.localScale = Vector3.one / units;
            barRect.localPosition = new Vector3(center.x,
                center.y + halfHeight + Mathf.Max(0f, gapAboveDice) + height * 0.5f, center.z);
            barRect.sizeDelta = size;
            sliderRect.sizeDelta = size;
            hasLayout = true;
        }

        private static Rect GetVisualBounds(Sprite sprite)
        {
            if (spriteBounds.TryGetValue(sprite, out Rect cached))
                return cached;

            float minX = float.PositiveInfinity;
            float minY = float.PositiveInfinity;
            float maxX = float.NegativeInfinity;
            float maxY = float.NegativeInfinity;
            int shapeCount = sprite.GetPhysicsShapeCount();
            for (int i = 0; i < shapeCount; i++)
            {
                outlinePoints.Clear();
                sprite.GetPhysicsShape(i, outlinePoints);
                for (int j = 0; j < outlinePoints.Count; j++)
                {
                    Vector2 point = outlinePoints[j];
                    minX = Mathf.Min(minX, point.x);
                    minY = Mathf.Min(minY, point.y);
                    maxX = Mathf.Max(maxX, point.x);
                    maxY = Mathf.Max(maxY, point.y);
                }
            }

            // The generated sprite outline excludes transparent padding without reading
            // texture pixels at runtime. Sprites without one use their mesh instead.
            if (minX >= maxX || minY >= maxY)
            {
                Vector2[] vertices = sprite.vertices;
                for (int i = 0; i < vertices.Length; i++)
                {
                    Vector2 point = vertices[i];
                    minX = Mathf.Min(minX, point.x);
                    minY = Mathf.Min(minY, point.y);
                    maxX = Mathf.Max(maxX, point.x);
                    maxY = Mathf.Max(maxY, point.y);
                }
            }

            if (minX >= maxX || minY >= maxY)
            {
                Bounds fallback = sprite.bounds;
                cached = Rect.MinMaxRect(fallback.min.x, fallback.min.y, fallback.max.x, fallback.max.y);
            }
            else
                cached = Rect.MinMaxRect(minX, minY, maxX, maxY);
            spriteBounds.Add(sprite, cached);
            return cached;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSpriteBounds()
        {
            spriteBounds.Clear();
            outlinePoints.Clear();
        }

        internal void ShowHealth(float current, float maximum)
        {
            if (!hasLayout || slider == null || maximum <= 0f || current <= 0f)
            {
                Hide();
                return;
            }

            slider.SetValueWithoutNotify(Mathf.Lerp(slider.minValue, slider.maxValue,
                Mathf.Clamp01(current / maximum)));
            if (!gameObject.activeSelf)
                gameObject.SetActive(true);
        }

        internal void Hide()
        {
            if (gameObject.activeSelf)
                gameObject.SetActive(false);
        }
    }
}
