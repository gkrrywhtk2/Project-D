using System.Collections.Generic;
using DG.Tweening;
using ProjectD.Gameplay;
using ProjectD.Monsters;
using ProjectD.Shop;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace ProjectD.DicePlacement
{
    /// <summary>Moves and merges already summoned dice during preparation.</summary>
    [DisallowMultipleComponent]
    public sealed class DiceDragController : MonoBehaviour
    {
        [SerializeField] private BattleArea battleArea;
        [SerializeField] private DiceShopController shop;
        [SerializeField] private GameSession gameSession;
        [SerializeField, Min(0f)] private float dragThresholdPixels = 6f;
        [SerializeField, Min(0.01f)] private float returnDuration = 0.28f;
        [SerializeField, Range(0f, 1f)] private float feedbackStrength = 0.65f;
        [SerializeField] private Color mergeTargetColor = new Color(1f, 0.85f, 0.3f, 1f);

        private enum DropState { Invalid, Move, Merge }

        private readonly List<RaycastResult> uiResults = new List<RaycastResult>(16);
        private EventSystem cachedEventSystem;
        private PointerEventData uiPointer;
        private GameSession subscribedSession;
        private DiceUnit pressedDice;
        private DiceUnit draggedDice;
        private DiceUnit returningDice;
        private DiceUnit highlightedDice;
        private DiceUnit mergeTarget;
        private SpriteRenderer draggedRenderer;
        private SpriteRenderer highlightedRenderer;
        private Color draggedColor;
        private Color highlightedColor;
        private Vector2 pressPosition;
        private Vector3 grabOffset;
        private Vector3 dragOrigin;
        private DropState dropState;
        private Tween returnTween;

        public bool IsDragging => draggedDice != null;
        public bool IsReturning => returningDice != null;

        private void Awake()
        {
            if (battleArea == null)
                battleArea = FindFirstObjectByType<BattleArea>();
            if (shop == null)
                shop = FindFirstObjectByType<DiceShopController>();
        }

        private void OnEnable() => BindSession();
        private void Start() => BindSession();

        private void BindSession()
        {
            GameSession current = gameSession != null ? gameSession : GameSession.Active;
            if (current == subscribedSession)
                return;
            if (subscribedSession != null)
                subscribedSession.PhaseChanged -= OnPhaseChanged;
            subscribedSession = current;
            if (subscribedSession != null)
                subscribedSession.PhaseChanged += OnPhaseChanged;
        }

        private void Update()
        {
            if (subscribedSession == null)
                BindSession();

            Mouse mouse = Mouse.current;
            if (mouse == null || !Application.isFocused || !GameSession.IsPreparation ||
                battleArea == null || (shop != null && shop.IsDragging))
            {
                CancelImmediately();
                return;
            }

            if (returningDice != null)
            {
                if (!returningDice.IsAlive)
                    CancelImmediately();
                return;
            }

            Vector2 pointer = mouse.position.ReadValue();
            if (draggedDice != null)
            {
                if (!draggedDice.IsPlacementReady)
                {
                    CancelImmediately();
                    return;
                }
                if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                {
                    ReturnToOrigin();
                    return;
                }
                if (mouse.leftButton.isPressed || mouse.leftButton.wasReleasedThisFrame)
                {
                    UpdateDrag(pointer);
                    if (mouse.leftButton.wasReleasedThisFrame)
                        FinishDrag();
                }
                else
                {
                    ReturnToOrigin();
                }
                return;
            }

            if (pressedDice != null)
            {
                if (!pressedDice.IsPlacementReady || !mouse.leftButton.isPressed)
                {
                    pressedDice = null;
                    return;
                }
                float threshold = Mathf.Max(0f, dragThresholdPixels);
                if ((pointer - pressPosition).sqrMagnitude >= threshold * threshold && BeginDrag(pressedDice))
                    UpdateDrag(pointer);
                return;
            }

            if (!mouse.leftButton.wasPressedThisFrame || !battleArea.ContainsScreenPosition(pointer) ||
                IsOverUI(pointer) || !battleArea.TryGetWorldPositionAtScreen(pointer, out Vector3 world))
                return;

            DiceUnit selected = FindDiceAt(world, null);
            if (selected == null || !selected.IsPlacementReady)
                return;
            pressedDice = selected;
            pressPosition = pointer;
            dragOrigin = selected.transform.position;
            grabOffset = dragOrigin - world;
        }

        private bool BeginDrag(DiceUnit dice)
        {
            if (dice == null || !dice.IsPlacementReady || !GameSession.IsPreparation ||
                !battleArea.TryReserveOrigin(dice))
            {
                pressedDice = null;
                return false;
            }

            dice.PrepareForPlacementDrag();
            draggedDice = dice;
            pressedDice = null;
            draggedRenderer = dice.Body;
            draggedColor = draggedRenderer != null ? draggedRenderer.color : Color.white;
            dropState = DropState.Invalid;
            return true;
        }

        private void UpdateDrag(Vector2 pointer)
        {
            if (draggedDice == null)
                return;

            bool hasWorld = battleArea.TryGetWorldPositionAtScreen(pointer, out Vector3 world);
            if (hasWorld)
            {
                Vector3 position = world + grabOffset;
                position.z = dragOrigin.z;
                if ((draggedDice.transform.position - position).sqrMagnitude > 0.00000001f)
                {
                    draggedDice.transform.position = position;
                    MonsterUnit.InvalidateDefenseSync();
                }
            }

            mergeTarget = null;
            dropState = DropState.Invalid;
            if (hasWorld && battleArea.ContainsScreenPosition(pointer) && !IsOverUI(pointer))
            {
                DiceUnit target = FindDiceAt(world, draggedDice);
                if (target != null)
                {
                    if (battleArea.CanMergeAt(draggedDice, target))
                    {
                        mergeTarget = target;
                        dropState = DropState.Merge;
                    }
                }
                else if (battleArea.CanMoveAt(draggedDice, draggedDice.transform.position))
                {
                    dropState = DropState.Move;
                }
            }

            SetHighlight(mergeTarget);
            if (draggedRenderer != null)
            {
                Color tint = dropState == DropState.Invalid ? battleArea.InvalidColor : battleArea.ValidColor;
                Color feedback = BlendTint(draggedColor, tint);
                if (draggedRenderer.color != feedback)
                    draggedRenderer.color = feedback;
            }
        }

        private void FinishDrag()
        {
            if (draggedDice == null)
                return;

            DiceUnit source = draggedDice;
            DiceUnit target = mergeTarget;
            DropState state = dropState;
            RestoreFeedback();

            if (state == DropState.Merge && target != null &&
                battleArea.CanMergeAt(source, target) && target.TryMergeFrom(source))
            {
                battleArea.ReleaseOrigin(source);
                draggedDice = null;
                draggedRenderer = null;
                return;
            }

            if (state == DropState.Move && GameSession.IsPreparation &&
                battleArea.CanMoveAt(source, source.transform.position))
            {
                battleArea.ReleaseOrigin(source);
                draggedDice = null;
                draggedRenderer = null;
                source.PlayPlacementLanding();
                return;
            }
            ReturnToOrigin();
        }

        private void ReturnToOrigin()
        {
            pressedDice = null;
            RestoreFeedback();
            if (draggedDice == null)
                return;

            returningDice = draggedDice;
            draggedDice = null;
            draggedRenderer = null;
            returnTween = returningDice.transform.DOMove(dragOrigin, Mathf.Max(0.01f, returnDuration))
                .SetEase(Ease.OutCubic).SetUpdate(true).SetLink(returningDice.gameObject)
                .OnUpdate(MonsterUnit.InvalidateDefenseSync).OnComplete(CompleteReturn);
        }

        private void CompleteReturn()
        {
            if (returningDice != null)
                returningDice.transform.position = dragOrigin;
            if (battleArea != null)
                battleArea.ReleaseOrigin(returningDice);
            returningDice = null;
            returnTween = null;
            MonsterUnit.InvalidateDefenseSync();
        }

        private void CancelImmediately()
        {
            if (pressedDice == null && draggedDice == null && returningDice == null &&
                returnTween == null && highlightedDice == null)
                return;
            pressedDice = null;
            RestoreFeedback();
            if (returnTween != null)
            {
                returnTween.Kill();
                returnTween = null;
            }
            DiceUnit source = draggedDice != null ? draggedDice : returningDice;
            if (source != null)
                source.transform.position = dragOrigin;
            if (battleArea != null)
                battleArea.ReleaseOrigin(source);
            draggedDice = null;
            returningDice = null;
            draggedRenderer = null;
            if (source != null)
                MonsterUnit.InvalidateDefenseSync();
        }

        private DiceUnit FindDiceAt(Vector3 worldPosition, DiceUnit ignore)
        {
            var dice = DiceUnit.ActiveDice;
            for (int i = dice.Count - 1; i >= 0; i--)
            {
                DiceUnit candidate = dice[i];
                if (candidate != null && candidate != ignore && candidate.IsAlive &&
                    candidate.GetPlacementBoundsAt(candidate.transform.position).Contains(worldPosition))
                    return candidate;
            }
            return null;
        }

        private bool IsOverUI(Vector2 pointer)
        {
            EventSystem system = EventSystem.current;
            if (system == null)
                return false;
            if (uiPointer == null || cachedEventSystem != system)
            {
                cachedEventSystem = system;
                uiPointer = new PointerEventData(system);
            }
            uiPointer.position = pointer;
            uiResults.Clear();
            system.RaycastAll(uiPointer, uiResults);
            return uiResults.Count != 0;
        }

        private Color BlendTint(Color original, Color tint)
        {
            Color multiplied = new Color(original.r * tint.r, original.g * tint.g,
                original.b * tint.b, original.a);
            return Color.Lerp(original, multiplied, Mathf.Clamp01(feedbackStrength));
        }

        private void SetHighlight(DiceUnit dice)
        {
            if (highlightedDice == dice)
                return;
            if (highlightedRenderer != null)
                highlightedRenderer.color = highlightedColor;
            highlightedDice = dice;
            highlightedRenderer = dice != null ? dice.Body : null;
            if (highlightedRenderer != null)
            {
                highlightedColor = highlightedRenderer.color;
                highlightedRenderer.color = BlendTint(highlightedColor, mergeTargetColor);
            }
        }

        private void RestoreFeedback()
        {
            SetHighlight(null);
            if (draggedRenderer != null)
                draggedRenderer.color = draggedColor;
            mergeTarget = null;
            dropState = DropState.Invalid;
        }

        private void OnPhaseChanged(BattlePhase phase)
        {
            if (phase != BattlePhase.Preparation)
                CancelImmediately();
        }

        private void OnApplicationFocus(bool focus)
        {
            if (!focus)
                CancelImmediately();
        }

        private void OnDisable()
        {
            CancelImmediately();
            if (subscribedSession != null)
                subscribedSession.PhaseChanged -= OnPhaseChanged;
            subscribedSession = null;
        }
    }
}
