using UnityEngine;

namespace ProjectD.DicePlacement
{
    public enum DiceGridCellPreview
    {
        None,
        Valid,
        Invalid
    }

    public sealed class DiceGridCell : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer outline;
        [SerializeField] private SpriteRenderer highlight;
        [SerializeField] private SpriteRenderer stateOutline;
        [SerializeField] private Color outlineColor = new Color(0.8657751f, 1f, 0.8254717f, 1f);
        [SerializeField] private Color validColor = new Color(0.64f, 1f, 0.20f, 1f);
        [SerializeField] private Color invalidColor = new Color(1f, 0.20f, 0.20f, 1f);
        [SerializeField, Range(0f, 1f)] private float highlightOpacity = 0.3f;

        private bool occupiedBySceneMarker;
        private DiceUnit occupyingUnit;

        public bool IsOccupied => occupiedBySceneMarker || occupyingUnit != null;

        private void Awake()
        {
            SetPreview(false, 0f, DiceGridCellPreview.None);
        }

        public void ConfigureRenderers(SpriteRenderer outlineRenderer, SpriteRenderer highlightRenderer,
            SpriteRenderer stateOutlineRenderer = null)
        {
            outline = outlineRenderer;
            highlight = highlightRenderer;
            stateOutline = stateOutlineRenderer;
        }

        public void SetOccupied(bool occupied)
        {
            occupiedBySceneMarker = occupied;
        }

        public bool TryOccupy(DiceUnit unit)
        {
            if (unit == null || IsOccupied)
                return false;

            occupyingUnit = unit;
            return true;
        }

        public void Release(DiceUnit unit)
        {
            if (ReferenceEquals(occupyingUnit, unit))
                occupyingUnit = null;
        }

        public void SetPreview(bool visible, float pulse, DiceGridCellPreview state)
        {
            if (outline != null)
            {
                outline.enabled = visible;
                Color color = outlineColor;
                color.a = Mathf.Clamp01(pulse);
                outline.color = color;
            }

            if (highlight != null)
            {
                highlight.enabled = visible && state != DiceGridCellPreview.None;
                Color color = state == DiceGridCellPreview.Invalid ? invalidColor : validColor;
                color.a = highlightOpacity * Mathf.Clamp01(pulse);
                highlight.color = color;
            }

            if (stateOutline != null)
            {
                stateOutline.enabled = visible && state != DiceGridCellPreview.None;
                Color color = state == DiceGridCellPreview.Invalid ? invalidColor : validColor;
                color.a = Mathf.Clamp01(pulse);
                stateOutline.color = color;
            }
        }
    }
}
