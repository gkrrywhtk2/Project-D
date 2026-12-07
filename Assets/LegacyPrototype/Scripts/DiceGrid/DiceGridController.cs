using UnityEngine;

namespace ProjectD.DicePlacement
{
    public sealed class DiceGridController : MonoBehaviour
    {
        [SerializeField] private Camera sceneCamera;
        [SerializeField] private DiceGridCell[] cells;
        [SerializeField] private int columns = 12;
        [SerializeField] private int rows = 3;
        [SerializeField] private Vector2 cellSpacing = new Vector2(1.57994f, 1.61f);
        [SerializeField, Min(0.1f)] private float pulsePeriod = 2f;
        [Tooltip("Scene dice that already occupy grid cells at the start.")]
        [SerializeField] private Transform[] initialOccupiedObjects;
        [SerializeField] private DiceUnit diceUnitPrefab;
        [SerializeField] private Transform summonedDiceParent;

        private bool previewVisible;
        private Vector2 pointerScreenPosition;
        private float pulseTime;
        private DiceGridCell hoveredCell;

        public bool IsPreviewVisible => previewVisible;
        public DiceGridCell HoveredCell => hoveredCell;
        public Vector2 CellSpacing => cellSpacing;

        private void Awake()
        {
            if (initialOccupiedObjects == null)
                return;

            foreach (Transform occupiedObject in initialOccupiedObjects)
            {
                if (occupiedObject != null && TryGetCellAtWorldPosition(occupiedObject.position, out DiceGridCell cell))
                    cell.SetOccupied(true);
            }
        }

        private void Update()
        {
            if (!previewVisible)
                return;

            pulseTime += Time.unscaledDeltaTime;
            UpdateHoveredCell();
            float phase = (1f - Mathf.Cos(2f * Mathf.PI * pulseTime / Mathf.Max(0.1f, pulsePeriod))) * 0.5f;
            DrawPreview(phase);
        }

        private void OnDisable()
        {
            EndPreview();
        }

        public void Configure(Camera cameraToUse, DiceGridCell[] gridCells, int columnCount, int rowCount,
            Vector2 spacing, Transform[] occupiedObjects)
        {
            sceneCamera = cameraToUse;
            cells = gridCells;
            columns = columnCount;
            rows = rowCount;
            cellSpacing = spacing;
            initialOccupiedObjects = occupiedObjects;
        }

        public void ConfigureDiceSpawning(DiceUnit prefab, Transform parent)
        {
            diceUnitPrefab = prefab;
            summonedDiceParent = parent;
        }

        public bool TrySummonDice(DiceGridCell cell)
        {
            if (cell == null || cell.IsOccupied || diceUnitPrefab == null || cells == null ||
                System.Array.IndexOf(cells, cell) < 0)
                return false;

            DiceUnit unit = null;
            try
            {
                unit = Instantiate(diceUnitPrefab, cell.transform.position, transform.rotation, summonedDiceParent);
                if (!cell.TryOccupy(unit))
                {
                    if (unit != null)
                        Destroy(unit.gameObject);
                    return false;
                }

                unit.SummonInto(cell);
                return true;
            }
            catch (System.Exception exception)
            {
                cell.Release(unit);
                if (unit != null)
                    Destroy(unit.gameObject);
                Debug.LogException(exception, this);
                return false;
            }
        }

        public void BeginPreview(Vector2 screenPosition)
        {
            pointerScreenPosition = screenPosition;
            pulseTime = 0f;
            previewVisible = true;
            UpdateHoveredCell();
            DrawPreview(0f);
        }

        public void MovePreview(Vector2 screenPosition)
        {
            if (!previewVisible)
                return;

            pointerScreenPosition = screenPosition;
            UpdateHoveredCell();
        }

        public void EndPreview()
        {
            previewVisible = false;
            hoveredCell = null;
            DrawPreview(0f);
        }

        public bool TryGetCellAtWorldPosition(Vector3 worldPosition, out DiceGridCell cell)
        {
            cell = null;
            if (cells == null || cells.Length == 0 || cells[0] == null || columns <= 0 || rows <= 0 ||
                cellSpacing.x <= 0f || cellSpacing.y <= 0f)
                return false;

            Vector3 local = transform.InverseTransformPoint(worldPosition);
            Vector3 origin = cells[0].transform.localPosition;
            int column = Mathf.FloorToInt((local.x - origin.x) / cellSpacing.x + 0.5f);
            int row = Mathf.FloorToInt((origin.y - local.y) / cellSpacing.y + 0.5f);
            if (column < 0 || column >= columns || row < 0 || row >= rows)
                return false;

            int index = row * columns + column;
            if (index >= cells.Length || cells[index] == null)
                return false;

            cell = cells[index];
            return true;
        }

        public bool TryGetWorldPositionAtScreen(Vector2 screenPosition, out Vector3 worldPosition)
        {
            worldPosition = default;
            if (sceneCamera == null)
                return false;

            Ray ray = sceneCamera.ScreenPointToRay(screenPosition);
            Plane plane = new Plane(transform.forward, transform.position);
            if (!plane.Raycast(ray, out float distance))
                return false;

            worldPosition = ray.GetPoint(distance);
            return true;
        }

        private void UpdateHoveredCell()
        {
            hoveredCell = null;
            if (TryGetWorldPositionAtScreen(pointerScreenPosition, out Vector3 worldPosition))
                TryGetCellAtWorldPosition(worldPosition, out hoveredCell);
        }

        private void DrawPreview(float pulse)
        {
            if (cells == null)
                return;

            foreach (DiceGridCell cell in cells)
            {
                if (cell == null)
                    continue;

                DiceGridCellPreview state = DiceGridCellPreview.None;
                if (cell == hoveredCell)
                    state = cell.IsOccupied ? DiceGridCellPreview.Invalid : DiceGridCellPreview.Valid;
                cell.SetPreview(previewVisible, pulse, state);
            }
        }
    }
}
