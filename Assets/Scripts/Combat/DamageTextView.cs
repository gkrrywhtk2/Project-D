using System;
using System.Globalization;
using TMPro;
using UnityEngine;

namespace ProjectD.Combat
{
    /// <summary>A pooled world-space damage number animated by its Unity Animator.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Animator))]
    public sealed class DamageTextView : MonoBehaviour
    {
        [SerializeField] private TMP_Text label;
        [SerializeField] private Animator animator;
        [SerializeField] private TMP_FontAsset normalFont;
        [SerializeField] private TMP_FontAsset criticalFont;
        [SerializeField, Min(1f)] private float normalFontSize = 46f;
        [SerializeField, Min(1f)] private float criticalFontSize = 60f;

        private static readonly int FloatUpState = Animator.StringToHash("FloatUp");
        // Large enough for every finite float displayed as an integer, including float.MaxValue.
        private readonly char[] numberBuffer = new char[48];
        private DamageTextPool owner;

        internal bool IsLeased => owner != null;

        internal bool Play(DamageTextPool pool, Vector3 worldPosition, float amount, bool isCritical)
        {
            if (pool == null || label == null || animator == null || normalFont == null || criticalFont == null ||
                float.IsNaN(amount) || float.IsInfinity(amount) || amount <= 0f)
                return false;

            double rounded = Math.Round((double)amount, MidpointRounding.AwayFromZero);
            if (!rounded.TryFormat(numberBuffer.AsSpan(), out int length, "0", CultureInfo.InvariantCulture))
                return false;

            owner = pool;
            transform.position = worldPosition;
            gameObject.SetActive(true);
            label.font = isCritical ? criticalFont : normalFont;
            label.fontSize = isCritical ? criticalFontSize : normalFontSize;
            label.SetCharArray(numberBuffer, 0, length);
            if (!animator.isActiveAndEnabled || !animator.HasState(0, FloatUpState))
                return false;
            animator.Play(FloatUpState, 0, 0f);
            animator.Update(0f);
            return true;
        }

        // Invoked by the final animation event in DamageTextFloatUp.anim.
        public void AnimationFinished()
        {
            if (owner != null)
                owner.Return(this);
        }

        internal void ClearOwner() => owner = null;

        private void OnDisable()
        {
            if (owner != null)
                owner.Return(this);
        }
    }
}
