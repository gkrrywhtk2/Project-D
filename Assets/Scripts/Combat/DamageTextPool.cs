using System.Collections.Generic;
using UnityEngine;

namespace ProjectD.Combat
{
    /// <summary>Scene-owned pool for floating damage numbers. No pool object is created at runtime.</summary>
    [DisallowMultipleComponent]
    public sealed class DamageTextPool : MonoBehaviour
    {
        [SerializeField] private DamageTextView prefab;
        [SerializeField, Min(0)] private int initialCapacity = 32;
        [SerializeField, Min(1)] private int maxRetained = 128;
        [Tooltip("World-space distance above the supplied damage text anchor.")]
        [SerializeField] private float heightOffset = 0.3f;
        [Tooltip("Small alternating offsets help simultaneous numbers remain legible.")]
        [SerializeField, Min(0f)] private float horizontalSpacing = 0.15f;

        private static readonly int[] HorizontalOffsets = { 0, 1, -1, 2, -2 };
        private readonly Stack<DamageTextView> available = new Stack<DamageTextView>();
        private int offsetIndex;

        public static DamageTextPool Active { get; private set; }
        public int CreatedCount { get; private set; }
        public int ActiveCount { get; private set; }
        public int AvailableCount => available.Count;

        private void Awake()
        {
            if (Active != null && Active != this)
            {
                Debug.LogError("Only one damage text pool is supported per scene.", this);
                enabled = false;
                return;
            }
            Active = this;
            if (prefab == null)
            {
                Debug.LogWarning("Damage text pool needs a prefab.", this);
                return;
            }

            int count = Mathf.Clamp(initialCapacity, 0, Mathf.Max(1, maxRetained));
            for (int i = 0; i < count; i++)
                available.Push(Create());
        }

        private void OnEnable()
        {
            if (Active == null)
                Active = this;
        }

        public bool TryShow(Vector3 anchor, float amount, bool isCritical)
        {
            if (!isActiveAndEnabled || prefab == null || amount <= 0f || float.IsNaN(amount) || float.IsInfinity(amount))
                return false;

            DamageTextView view = null;
            while (available.Count > 0 && view == null)
                view = available.Pop();
            if (view == null)
                view = Create();

            Vector3 position = anchor;
            position.x += HorizontalOffsets[offsetIndex] * Mathf.Max(0f, horizontalSpacing);
            position.y += heightOffset;
            offsetIndex = (offsetIndex + 1) % HorizontalOffsets.Length;
            ActiveCount++;
            if (view.Play(this, position, amount, isCritical))
                return true;

            // A malformed prefab can fail before it has taken ownership.
            if (view.IsLeased)
                Return(view);
            else
            {
                ActiveCount = Mathf.Max(0, ActiveCount - 1);
                available.Push(view);
            }
            return false;
        }

        internal void Return(DamageTextView view)
        {
            if (view == null || !view.IsLeased)
                return;
            view.ClearOwner();
            ActiveCount = Mathf.Max(0, ActiveCount - 1);
            if (view.gameObject.activeSelf)
                view.gameObject.SetActive(false);
            if (available.Count < Mathf.Max(1, maxRetained))
                available.Push(view);
            else
                Destroy(view.gameObject);
        }

        private DamageTextView Create()
        {
            DamageTextView view = Instantiate(prefab, transform);
            view.gameObject.SetActive(false);
            CreatedCount++;
            return view;
        }

        private void OnDisable()
        {
            if (Active == this)
                Active = null;
        }
    }
}
