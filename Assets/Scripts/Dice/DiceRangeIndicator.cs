using DG.Tweening;
using UnityEngine;

namespace ProjectD.DicePlacement
{
    /// <summary>Shows a dice's current world-space range without scaling its circular rim.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class DiceRangeIndicator : MonoBehaviour
    {
        [SerializeField, Min(0.001f), Tooltip("Range border thickness in world units.")]
        private float borderWidth = 0.12f;
        [SerializeField, Range(0.05f, 1f)] private float popupStartScale = 0.7f;
        [SerializeField, Min(1f)] private float popupOvershootScale = 1.08f;
        [SerializeField, Min(0.01f)] private float popupDuration = 0.24f;

        private static readonly int BorderFractionId = Shader.PropertyToID("_BorderFraction");
        private static readonly int SpriteUvRectId = Shader.PropertyToID("_SpriteUvRect");

        private DiceUnit dice;
        private SpriteRenderer indicator;
        private MaterialPropertyBlock properties;
        private Sprite previousSprite;
        private float previousRadius = -1f;
        private float previousBorderWidth = -1f;
        private float visualScale = 1f;
        private float configuredStart = -1f;
        private float configuredOvershoot = -1f;
        private float configuredDuration = -1f;
        private Sequence popupTween;

        private void Awake()
        {
            dice = GetComponentInParent<DiceUnit>();
            indicator = GetComponent<SpriteRenderer>();
            properties = new MaterialPropertyBlock();
        }

        private void OnEnable()
        {
            PlayPopup();
            UpdateAppearance();
        }

        private void LateUpdate() => UpdateAppearance();

        private void PlayPopup()
        {
            float start = Mathf.Clamp(popupStartScale, 0.05f, 1f);
            float overshoot = Mathf.Max(1f, popupOvershootScale);
            float duration = Mathf.Max(0.01f, popupDuration);
            if (popupTween == null || !popupTween.IsActive() ||
                !Mathf.Approximately(configuredStart, start) ||
                !Mathf.Approximately(configuredOvershoot, overshoot) ||
                !Mathf.Approximately(configuredDuration, duration))
            {
                popupTween?.Kill();
                configuredStart = start;
                configuredOvershoot = overshoot;
                configuredDuration = duration;
                popupTween = DOTween.Sequence().SetAutoKill(false).SetUpdate(true).SetLink(gameObject).Pause();
                popupTween.Append(DOTween.To(() => visualScale, value => visualScale = value, overshoot,
                    duration * 0.7f).SetEase(Ease.OutCubic));
                popupTween.Append(DOTween.To(() => visualScale, value => visualScale = value, 1f,
                    duration * 0.3f).SetEase(Ease.InOutSine));
            }
            visualScale = start;
            popupTween.Restart();
        }

        private void UpdateAppearance()
        {
            if (dice == null || !dice.IsAlive || indicator == null || indicator.sprite == null ||
                dice.AttackRange <= 0f)
            {
                if (indicator != null)
                    indicator.enabled = false;
                return;
            }

            Sprite sprite = indicator.sprite;
            Vector3 spriteSize = sprite.bounds.size;
            if (spriteSize.x <= 0f || spriteSize.y <= 0f)
            {
                indicator.enabled = false;
                return;
            }

            float radius = dice.AttackRange * visualScale;
            // Counter the parent's summon/attack animation to keep the actual range fixed.
            Vector3 parentScale = transform.parent != null ? transform.parent.lossyScale : Vector3.one;
            transform.position = dice.transform.position;
            transform.rotation = Quaternion.identity;
            transform.localScale = new Vector3(
                radius * 2f / spriteSize.x / Mathf.Max(0.0001f, Mathf.Abs(parentScale.x)),
                radius * 2f / spriteSize.y / Mathf.Max(0.0001f, Mathf.Abs(parentScale.y)), 1f);

            if (previousSprite != sprite || !Mathf.Approximately(previousRadius, radius) ||
                !Mathf.Approximately(previousBorderWidth, borderWidth))
            {
                Rect textureRect = sprite.textureRect;
                Texture texture = sprite.texture;
                indicator.GetPropertyBlock(properties);
                properties.SetVector(SpriteUvRectId, new Vector4(
                    textureRect.x / texture.width, textureRect.y / texture.height,
                    textureRect.width / texture.width, textureRect.height / texture.height));
                properties.SetFloat(BorderFractionId, Mathf.Clamp(borderWidth / radius, 0.001f, 0.95f));
                indicator.SetPropertyBlock(properties);
                previousSprite = sprite;
                previousRadius = radius;
                previousBorderWidth = borderWidth;
            }
            indicator.enabled = true;
        }

        private void OnDisable()
        {
            popupTween?.Pause();
            visualScale = 1f;
        }

        private void OnDestroy() => popupTween?.Kill();
    }
}
