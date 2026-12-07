using System.Collections.Generic;
using ProjectD.DicePlacement;
using ProjectD.Gameplay;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ProjectD.Shop
{
    public enum BattlePhase { Preparation, Combat }

    public struct ShopOffer
    {
        public DiceData Data { get; internal set; }
        public DiceUnit Prefab { get; internal set; }
        public int Pips { get; internal set; }
        public ShopRarity Rarity { get; internal set; }
        public int Price { get; internal set; }
        public int Revision { get; internal set; }
        public bool Available { get; internal set; }
    }

    public sealed class DiceShopController : MonoBehaviour
    {
        [Header("Data and placement")]
        [SerializeField] private DiceShopConfig config;
        [SerializeField] private GameSession gameSession;
        [SerializeField] private ShopLockToggle shopLock;
        [SerializeField] private BattleArea battleArea;
        [SerializeField] private ShopSlotView[] slots;
        [SerializeField] private SpriteRenderer dicePreview;
        [Header("HUD")]
        [SerializeField] private TMP_Text levelText;
        [SerializeField] private TMP_Text xpText;
        [SerializeField] private Image xpFill;
        [SerializeField] private TMP_Text goldText;
        [SerializeField] private TMP_Text[] rarityProbabilityTexts;
        [SerializeField] private Image[] rarityProbabilityMarks;
        [SerializeField] private Button xpButton;
        [SerializeField] private Button refreshButton;
        [SerializeField] private TMP_Text xpCostText;
        [SerializeField] private TMP_Text refreshCostText;
        [Header("Refresh Animation")]
        [SerializeField, Range(0.1f, 1f)] private float refreshStartScale = 0.88f;
        [SerializeField, Min(0f)] private float refreshPopDuration = 0.22f;
        [Header("Reusable drag visuals")]
        [SerializeField] private RectTransform dragLayer;
        [SerializeField] private ShopSlotView dragGhost;
        [SerializeField, Range(0.1f, 1f)] private float minimumDragScale = 0.5f;
        [SerializeField, Range(0f, 0.95f)] private float diceFadeStart = 0.45f;
        [SerializeField, Range(0.05f, 0.7f)] private float transformDistance = 0.2f;
        [Header("Temporary test controls")]
        [SerializeField] private Button addGoldButton;
        [SerializeField] private TMP_Text addGoldText;
        [SerializeField] private Button phaseButton;
        [SerializeField] private TMP_Text phaseText;
        [SerializeField, Min(1)] private int debugGoldAmount = 10;

        private ShopOffer[] offers;
        private ShopOffer[] rollBuffer;
        private readonly List<RaycastResult> raycastResults = new List<RaycastResult>(16);
        private PointerEventData raycastPointer;
        private EventSystem raycastEventSystem;
        private int revision;
        private int draggedIndex = -1;
        private int draggedRevision;
        private ShopSlotView sourceSlot;
        private float dragStartY;
        private Vector2 dragPosition;
        private Color previewColor = Color.white;
        private CanvasGroup ghostGroup;
        private bool initialized;
        private bool transactionInProgress;

        public DiceShopConfig Config => config;
        public int Gold => gameSession != null ? gameSession.Gold : 0;
        public int Level => gameSession != null ? gameSession.Level : 1;
        public int Experience => gameSession != null ? gameSession.Experience : 0;
        public BattlePhase Phase => gameSession != null ? gameSession.Phase : BattlePhase.Preparation;
        public int SlotCount => offers != null ? offers.Length : 0;
        public bool IsDragging => draggedIndex >= 0;
        public bool PreviewVisible => dicePreview != null && dicePreview.enabled;
        public ShopOffer GetOffer(int index) => offers != null && index >= 0 && index < offers.Length ? offers[index] : default;

        private void Awake()
        {
            if (xpButton != null) xpButton.onClick.AddListener(OnBuyXp);
            if (refreshButton != null) refreshButton.onClick.AddListener(OnRefresh);
            if (addGoldButton != null) addGoldButton.onClick.AddListener(AddDebugGold);
            if (phaseButton != null) phaseButton.onClick.AddListener(ToggleDebugPhase);
            if (dicePreview != null) previewColor = dicePreview.color;
            if (dragGhost != null) ghostGroup = dragGhost.GetComponent<CanvasGroup>();
            if (shopLock == null) shopLock = GetComponentInChildren<ShopLockToggle>(true);
            HideDragVisuals();
        }

        private void Start()
        {
            if (config == null || battleArea == null || slots == null || slots.Length == 0)
            { Debug.LogError("Dice shop is missing its config, battle area, or slots.", this); return; }
            if (gameSession == null) gameSession = GameSession.Active;
            if (gameSession == null) gameSession = gameObject.AddComponent<GameSession>();
            if (!gameSession.Initialize(config))
            { Debug.LogError("The game session needs the same economy configuration as the shop.", this); return; }
            gameSession.EconomyChanged += OnEconomyChanged;
            gameSession.PhaseChanged += OnPhaseChanged;
            gameSession.WaveCompleted += OnWaveCompleted;
            offers = new ShopOffer[slots.Length];
            rollBuffer = new ShopOffer[slots.Length];
            for (int i = 0; i < slots.Length; i++)
                if (slots[i] != null) slots[i].Bind(this, i);
            initialized = true;
            if (!config.Validate(out string error)) Debug.LogWarning("Dice shop configuration: " + error, config);
            FillOffers(); // The initial shop is free.
            UpdateHud();
        }

        public bool TryRefresh()
        {
            if (!initialized || transactionInProgress || Gold < config.RefreshCost || config.TotalWeight() <= 0) return false;
            // Roll all entries before changing money or invalidating the active drag.
            if (!RollOffers(out ShopOffer[] fresh)) return false;
            transactionInProgress = true;
            try
            {
                if (!gameSession.TrySpendGold(config.RefreshCost)) return false;
                CancelDrag();
                rollBuffer = offers;
                offers = fresh;
                RenderOffers();
                PlayRefreshPop();
                UpdateHud();
                return true;
            }
            finally { transactionInProgress = false; }
        }

        private bool FillOffers()
        {
            if (!RollOffers(out ShopOffer[] fresh)) { RenderOffers(); return false; }
            rollBuffer = offers;
            offers = fresh;
            RenderOffers();
            return true;
        }

        private bool RollOffers(out ShopOffer[] result)
        {
            result = null;
            if (config.TotalWeight() <= 0) return false;
            ShopOffer[] fresh = rollBuffer;
            int nextRevision = revision + 1;
            for (int i = 0; i < fresh.Length; i++)
            {
                // Random.value can be 1, which is outside the half-open weighted interval.
                double roll = Mathf.Min(UnityEngine.Random.value, 0.99999994f);
                if (!config.TryRoll(roll, out ShopCatalogEntry entry) || !entry.type.TryGetPrice(entry.Rarity, out int price)) return false;
                fresh[i] = new ShopOffer { Data = entry.type.DiceData, Prefab = entry.type.Prefab,
                    Pips = entry.pips, Rarity = entry.Rarity, Price = price, Revision = nextRevision, Available = true };
            }
            revision = nextRevision;
            result = fresh;
            return true;
        }

        public bool TryBuyExperience()
        {
            return initialized && !transactionInProgress && gameSession.TryBuyExperience();
        }

        public void AddGold(int amount)
        {
            if (!initialized || amount <= 0) return;
            gameSession.AddGold(amount);
            if (IsDragging) UpdatePreview(dragPosition, 1f);
        }
        public void AddDebugGold() { AddGold(Mathf.Max(1, debugGoldAmount)); }
        public void ToggleDebugPhase() { SetPhase(Phase == BattlePhase.Combat ? BattlePhase.Preparation : BattlePhase.Combat); }
        public void SetPhase(BattlePhase phase)
        {
            if (!initialized || Phase == phase || transactionInProgress) return;
            if (phase == BattlePhase.Combat) gameSession.StartWave();
            else if (phase == BattlePhase.Preparation) gameSession.CompleteWave();
        }

        public bool BeginDrag(int index, ShopSlotView source, Vector2 screenPosition, Camera eventCamera)
        {
            if (!initialized || IsDragging || source == null || dragGhost == null || dragLayer == null ||
                index < 0 || index >= offers.Length || slots[index] != source || !offers[index].Available) return false;
            draggedIndex = index;
            draggedRevision = offers[index].Revision;
            sourceSlot = source;
            dragStartY = screenPosition.y;
            source.SetSourceDragging(true);
            dragGhost.Render(offers[index], config.GetColor(offers[index].Rarity));
            // The panel may be scaled separately from the canvas-level drag layer.
            Vector3 sourceScale = source.Rect.lossyScale;
            Vector3 layerScale = dragLayer.lossyScale;
            Vector2 size = source.Rect.rect.size;
            dragGhost.Rect.sizeDelta = new Vector2(
                size.x * Mathf.Abs(sourceScale.x / Mathf.Max(Mathf.Abs(layerScale.x), 0.0001f)),
                size.y * Mathf.Abs(sourceScale.y / Mathf.Max(Mathf.Abs(layerScale.y), 0.0001f)));
            dragGhost.gameObject.SetActive(true);
            MoveDrag(screenPosition, eventCamera);
            return true;
        }

        public void MoveDrag(Vector2 screenPosition, Camera eventCamera)
        {
            if (!IsDragging) return;
            dragPosition = screenPosition;
            float distance = Mathf.Max(1f, Screen.height * transformDistance);
            float progress = Mathf.Clamp01((screenPosition.y - dragStartY) / distance);
            float eased = Mathf.SmoothStep(0f, 1f, progress);
            float scale = Mathf.Lerp(1f, minimumDragScale, eased);
            dragGhost.Rect.localScale = new Vector3(scale, scale, 1f);
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(dragLayer, screenPosition, eventCamera, out Vector2 point))
                dragGhost.Rect.localPosition = point;
            float blend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(diceFadeStart, 1f, progress));
            if (ghostGroup != null) ghostGroup.alpha = 1f - blend;
            UpdatePreview(screenPosition, blend);
        }

        public bool EndDrag(Vector2 screenPosition)
        {
            if (!IsDragging) return false;
            int index = draggedIndex;
            int expectedRevision = draggedRevision;
            bool placed = TryPlaceOffer(index, expectedRevision, screenPosition, out _);
            CancelDrag();
            return placed;
        }

        public void CancelDrag(ShopSlotView requester = null)
        {
            if (requester != null && requester != sourceSlot) return;
            if (sourceSlot != null) sourceSlot.SetSourceDragging(false);
            sourceSlot = null;
            draggedIndex = -1;
            HideDragVisuals();
        }

        public bool CanPlaceOffer(int index, int expectedRevision, Vector2 screenPosition, out Vector3 worldPosition)
        {
            worldPosition = default;
            if (!initialized || index < 0 || index >= offers.Length || Phase != BattlePhase.Preparation) return false;
            ShopOffer offer = offers[index];
            return offer.Available && offer.Revision == expectedRevision && Gold >= offer.Price &&
                !IsOverUI(screenPosition) && battleArea.TryGetWorldPositionAtScreen(screenPosition, out worldPosition) &&
                battleArea.CanPlaceAt(worldPosition, offer.Prefab, offer.Data, offer.Pips);
        }

        public bool TryPlaceOffer(int index, int expectedRevision, Vector2 screenPosition, out DiceUnit unit)
        {
            unit = null;
            if (transactionInProgress || !CanPlaceOffer(index, expectedRevision, screenPosition, out Vector3 worldPosition)) return false;
            transactionInProgress = true;
            try
            {
                ShopOffer offer = offers[index];
                if (!battleArea.TrySummonAt(worldPosition, offer.Prefab, offer.Data, offer.Pips, out unit)) return false;
                ShopOffer sold = offer;
                sold.Available = false;
                offers[index] = sold;
                if (!gameSession.TrySpendGold(offer.Price))
                {
                    offers[index] = offer;
                    Destroy(unit.gameObject);
                    unit = null;
                    return false;
                }
                RenderOffer(index);
                UpdateHud();
                return true;
            }
            finally { transactionInProgress = false; }
        }

        private bool IsOverUI(Vector2 screenPosition)
        {
            EventSystem system = EventSystem.current;
            if (system == null) return false;
            if (raycastPointer == null || raycastEventSystem != system)
            { raycastEventSystem = system; raycastPointer = new PointerEventData(system); }
            raycastPointer.position = screenPosition;
            raycastResults.Clear();
            system.RaycastAll(raycastPointer, raycastResults);
            return raycastResults.Count != 0;
        }

        private void UpdatePreview(Vector2 position, float alpha)
        {
            if (!IsDragging || dicePreview == null || alpha <= 0f ||
                !battleArea.TryGetWorldPositionAtScreen(position, out Vector3 world) ||
                !offers[draggedIndex].Data.TryGetFace(offers[draggedIndex].Pips, out DiceFaceData face) ||
                !battleArea.TryGetPreviewSize(world, offers[draggedIndex].Prefab, offers[draggedIndex].Data,
                    offers[draggedIndex].Pips, out Vector2 size))
            { if (dicePreview != null) dicePreview.enabled = false; return; }
            dicePreview.sprite = face.sprite;
            Vector3 spriteSize = face.sprite.bounds.size;
            if (spriteSize.x <= 0 || spriteSize.y <= 0) { dicePreview.enabled = false; return; }
            dicePreview.transform.position = world;
            dicePreview.transform.rotation = Quaternion.identity;
            dicePreview.transform.localScale = new Vector3(size.x / spriteSize.x, size.y / spriteSize.y, 1f);
            Color color = CanPlaceOffer(draggedIndex, draggedRevision, position, out _) ? battleArea.ValidColor : battleArea.InvalidColor;
            color.a *= previewColor.a * Mathf.Clamp01(alpha);
            dicePreview.color = color;
            dicePreview.enabled = true;
        }

        private void HideDragVisuals()
        {
            if (dragGhost != null) dragGhost.gameObject.SetActive(false);
            if (dicePreview != null) { dicePreview.enabled = false; dicePreview.color = previewColor; }
        }
        private void RenderOffers() { if (offers != null) for (int i = 0; i < offers.Length; i++) RenderOffer(i); }
        private void PlayRefreshPop()
        {
            for (int i = 0; i < slots.Length; i++)
                if (slots[i] != null)
                    slots[i].PlayRefreshPop(refreshStartScale, refreshPopDuration);
        }

        private void OnEconomyChanged() => UpdateHud();
        private void OnPhaseChanged(BattlePhase phase)
        {
            CancelDrag();
            UpdateHud();
        }

        private void OnWaveCompleted(int completedWave)
        {
            if (!initialized || transactionInProgress || (shopLock != null && shopLock.IsLocked) ||
                !RollOffers(out ShopOffer[] fresh)) return;
            CancelDrag();
            rollBuffer = offers;
            offers = fresh;
            RenderOffers();
            PlayRefreshPop();
            UpdateHud();
        }
        private void RenderOffer(int index)
        {
            if (slots[index] != null) slots[index].Render(offers[index], config.GetColor(offers[index].Rarity));
        }
        private void UpdateHud()
        {
            if (config == null) return;
            if (levelText != null) levelText.text = "LEVEL " + Level;
            int required = config.RequiredXp(Level);
            if (xpText != null) xpText.text = required > 0 ? Experience + " / " + required : "MAX";
            if (xpFill != null)
            {
                float progress = required > 0 ? Mathf.Clamp01((float)Experience / required) : 1f;
                // The bar also works with an untextured UI Image, whose fillAmount alone is ignored.
                xpFill.rectTransform.anchorMax = new Vector2(progress, 1f);
                xpFill.enabled = progress > 0f;
            }
            if (goldText != null) goldText.text = Gold.ToString();
            if (xpCostText != null) xpCostText.text = config.XpCost.ToString();
            if (refreshCostText != null) refreshCostText.text = config.RefreshCost.ToString();
            if (xpButton != null) xpButton.interactable = initialized && Gold >= config.XpCost && Level < config.MaxLevel;
            if (refreshButton != null) refreshButton.interactable = initialized && Gold >= config.RefreshCost && config.TotalWeight() > 0;
            if (phaseText != null) phaseText.text = Phase == BattlePhase.Combat ? "COMBAT" : "PREP";
            if (addGoldText != null) addGoldText.text = "+" + Mathf.Max(1, debugGoldAmount) + " GOLD";
            if (rarityProbabilityTexts != null)
                for (int i = 0; i < rarityProbabilityTexts.Length && i < 5; i++)
                    if (rarityProbabilityTexts[i] != null)
                    {
                        rarityProbabilityTexts[i].text = (config.RarityProbability((ShopRarity)i) * 100d).ToString("0.#") + "%";
                        Color rarityColor = config.GetColor((ShopRarity)i);
                        if (rarityProbabilityMarks != null && i < rarityProbabilityMarks.Length && rarityProbabilityMarks[i] != null)
                            rarityProbabilityMarks[i].color = rarityColor;
                        else
                            rarityProbabilityTexts[i].color = rarityColor;
                    }
        }
        private void OnBuyXp() { TryBuyExperience(); }
        private void OnRefresh() { TryRefresh(); }
        private void OnApplicationFocus(bool focus) { if (!focus) CancelDrag(); }
        private void OnDisable() { CancelDrag(); }
        private void OnDestroy()
        {
            if (gameSession != null)
            {
                gameSession.EconomyChanged -= OnEconomyChanged;
                gameSession.PhaseChanged -= OnPhaseChanged;
                gameSession.WaveCompleted -= OnWaveCompleted;
            }
            if (xpButton != null) xpButton.onClick.RemoveListener(OnBuyXp);
            if (refreshButton != null) refreshButton.onClick.RemoveListener(OnRefresh);
            if (addGoldButton != null) addGoldButton.onClick.RemoveListener(AddDebugGold);
            if (phaseButton != null) phaseButton.onClick.RemoveListener(ToggleDebugPhase);
        }
    }
}
