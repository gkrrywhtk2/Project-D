using ProjectD.Shop;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace ProjectD.DicePlacement
{
    /// <summary>Routes mouse hover to the range display already on each dice prefab.</summary>
    [DisallowMultipleComponent]
    public sealed class DiceRangeHover : MonoBehaviour
    {
        [SerializeField] private BattleArea battleArea;
        [SerializeField] private DiceShopController shop;
        [SerializeField] private DiceDragController diceDrag;

        private DiceUnit hoveredDice;

        private void Awake()
        {
            if (battleArea == null)
                battleArea = FindFirstObjectByType<BattleArea>();
            if (shop == null)
                shop = FindFirstObjectByType<DiceShopController>();
            if (diceDrag == null)
                diceDrag = GetComponent<DiceDragController>();
        }

        private void LateUpdate()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null || !Application.isFocused || battleArea == null ||
                (shop != null && shop.IsDragging) || (diceDrag != null && diceDrag.IsDragging))
            {
                SetHoveredDice(null);
                return;
            }

            Vector2 pointer = mouse.position.ReadValue();
            if (!battleArea.ContainsScreenPosition(pointer) ||
                (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(mouse.deviceId)) ||
                !battleArea.TryGetWorldPositionAtScreen(pointer, out Vector3 worldPosition))
            {
                SetHoveredDice(null);
                return;
            }

            DiceUnit found = null;
            var dice = DiceUnit.ActiveDice;
            for (int i = 0; i < dice.Count; i++)
            {
                DiceUnit candidate = dice[i];
                if (candidate != null && candidate.IsAlive &&
                    candidate.GetPlacementBoundsAt(candidate.transform.position).Contains(worldPosition))
                {
                    found = candidate;
                    break;
                }
            }
            SetHoveredDice(found);
        }

        private void SetHoveredDice(DiceUnit dice)
        {
            if (hoveredDice == dice)
                return;
            if (hoveredDice != null)
            {
                hoveredDice.SetRangeIndicatorVisible(false);
                hoveredDice.SetHealthBarHovered(false);
            }
            hoveredDice = dice;
            if (hoveredDice != null)
            {
                hoveredDice.SetRangeIndicatorVisible(hoveredDice.AttackRange > 0f);
                hoveredDice.SetHealthBarHovered(true);
            }
        }

        private void OnDisable() => SetHoveredDice(null);
    }
}
