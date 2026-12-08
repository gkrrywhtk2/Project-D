using UnityEngine;

namespace ProjectD.DicePlacement
{
    public sealed class BattleArea : MonoBehaviour
    {
        [SerializeField] private Camera sceneCamera;
        [SerializeField] private DiceUnit diceUnitPrefab;
        [SerializeField] private Transform summonedDiceParent;
        [SerializeField] private float bottomY = -4.65f;
        [SerializeField] private float topY = 2.1f;
        [SerializeField] private float playPlaneZ;
        [SerializeField] private Color validColor = new Color(0.64f, 1f, 0.2f, 1f);
        [SerializeField] private Color invalidColor = new Color(1f, 0.2f, 0.2f, 1f);

        private DiceUnit reservedDice;
        private Rect reservedBounds;

        public Color ValidColor => validColor;
        public Color InvalidColor => invalidColor;
        public float BottomY => bottomY;
        public float TopY => topY;

        public bool ContainsScreenPosition(Vector2 screenPosition)
        {
            return sceneCamera != null && sceneCamera.pixelRect.Contains(screenPosition);
        }

        public bool TryGetWorldPositionAtScreen(Vector2 screenPosition, out Vector3 worldPosition)
        {
            worldPosition = default;
            if (sceneCamera == null)
                return false;

            Ray ray = sceneCamera.ScreenPointToRay(screenPosition);
            Plane plane = new Plane(Vector3.forward, new Vector3(0f, 0f, playPlaneZ));
            if (!plane.Raycast(ray, out float distance))
                return false;

            worldPosition = ray.GetPoint(distance);
            return true;
        }

        public bool TryGetPreviewSize(Vector3 worldPosition, out Vector2 size)
        {
            return TryGetPreviewSize(worldPosition, diceUnitPrefab, null, 0, out size);
        }

        public bool TryGetPreviewSize(Vector3 worldPosition, DiceUnit prefab, DiceData data, int pips, out Vector2 size)
        {
            size = default;
            if (prefab == null)
                return false;
            Sprite sprite = null;
            if (data != null)
            {
                if (!data.TryGetFace(pips, out DiceFaceData face))
                    return false;
                sprite = face.sprite;
            }
            Rect bounds = prefab.GetPlacementBoundsAt(worldPosition, sprite);
            if (bounds.width <= 0f || bounds.height <= 0f)
                return false;

            size = bounds.size;
            return true;
        }

        public bool CanPlaceAt(Vector3 worldPosition)
        {
            return diceUnitPrefab != null && diceUnitPrefab.Data != null && diceUnitPrefab.Data.HasAllFaces() &&
                CanPlaceBounds(worldPosition, diceUnitPrefab, null);
        }

        public bool CanPlaceAt(Vector3 worldPosition, DiceUnit prefab, DiceData data, int pips)
        {
            if (prefab == null || data == null || !data.TryGetFace(pips, out DiceFaceData face))
                return false;

            return CanPlaceBounds(worldPosition, prefab, face.sprite);
        }

        internal bool TryReserveOrigin(DiceUnit dice)
        {
            if (dice == null || (reservedDice != null && reservedDice != dice))
                return false;
            Rect bounds = dice.GetPlacementBoundsAt(dice.transform.position);
            if (bounds.width <= 0f || bounds.height <= 0f)
                return false;
            reservedDice = dice;
            reservedBounds = bounds;
            return true;
        }

        internal void ReleaseOrigin(DiceUnit dice)
        {
            if (reservedDice == dice)
            {
                reservedDice = null;
                reservedBounds = default;
            }
        }

        public bool CanMoveAt(DiceUnit dice, Vector3 worldPosition)
        {
            return dice != null && dice.IsPlacementReady &&
                CanPlaceBounds(worldPosition, dice, null, dice);
        }

        public bool CanMergeAt(DiceUnit source, DiceUnit target)
        {
            return target != null && target.CanMergeFrom(source) &&
                target.Data.TryGetFace(target.Pips + 1, out DiceFaceData nextFace) &&
                CanPlaceBounds(target.transform.position, target, nextFace.sprite, target, source);
        }

        private bool CanPlaceBounds(Vector3 worldPosition, DiceUnit prefab, Sprite sprite,
            DiceUnit ignoreFirst = null, DiceUnit ignoreSecond = null)
        {
            if (sceneCamera == null || prefab == null || topY <= bottomY)
                return false;

            Rect candidate = prefab.GetPlacementBoundsAt(worldPosition, sprite);
            if (candidate.width <= 0f || candidate.height <= 0f ||
                candidate.yMin < bottomY || candidate.yMax > topY)
                return false;

            Vector3 lowerLeft = sceneCamera.WorldToViewportPoint(new Vector3(candidate.xMin, candidate.yMin, playPlaneZ));
            Vector3 upperRight = sceneCamera.WorldToViewportPoint(new Vector3(candidate.xMax, candidate.yMax, playPlaneZ));
            if (lowerLeft.z <= 0f || upperRight.z <= 0f || lowerLeft.x < 0f || upperRight.x > 1f ||
                lowerLeft.y < 0f || upperRight.y > 1f)
                return false;

            if (reservedDice != null && reservedDice != ignoreFirst && reservedDice != ignoreSecond &&
                candidate.Overlaps(reservedBounds))
                return false;

            var diceList = DiceUnit.ActiveDice;
            for (int i = 0; i < diceList.Count; i++)
            {
                DiceUnit dice = diceList[i];
                if (dice == ignoreFirst || dice == ignoreSecond)
                    continue;
                if (dice != null && dice.gameObject.activeInHierarchy &&
                    candidate.Overlaps(dice.GetPlacementBoundsAt(dice.transform.position)))
                    return false;
            }
            return true;
        }

        public bool TrySummonAtScreen(Vector2 screenPosition)
        {
            return TryGetWorldPositionAtScreen(screenPosition, out Vector3 worldPosition) && TrySummonAt(worldPosition);
        }

        public bool TrySummonAt(Vector3 worldPosition)
        {
            if (!CanPlaceAt(worldPosition))
                return false;

            DiceUnit unit = null;
            try
            {
                unit = Instantiate(diceUnitPrefab, worldPosition, diceUnitPrefab.transform.rotation, summonedDiceParent);
                unit.Summon();
                return true;
            }
            catch (System.Exception exception)
            {
                if (unit != null)
                    Destroy(unit.gameObject);
                Debug.LogException(exception, this);
                return false;
            }
        }

        public bool TrySummonAt(Vector3 worldPosition, DiceUnit prefab, DiceData data, int pips, out DiceUnit unit)
        {
            unit = null;
            if (!CanPlaceAt(worldPosition, prefab, data, pips))
                return false;

            try
            {
                unit = Instantiate(prefab, worldPosition, prefab.transform.rotation, summonedDiceParent);
                unit.Summon(data, pips);
                return true;
            }
            catch (System.Exception exception)
            {
                if (unit != null)
                {
                    unit.gameObject.SetActive(false);
                    Destroy(unit.gameObject);
                    unit = null;
                }
                Debug.LogException(exception, this);
                return false;
            }
        }
    }
}
