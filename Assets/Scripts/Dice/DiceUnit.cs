using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using ProjectD.Combat;
using ProjectD.Gameplay;
using ProjectD.Monsters;
using ProjectD.Shop;
using UnityEngine;

namespace ProjectD.DicePlacement
{
    public sealed class DiceUnit : MonoBehaviour
    {
        private static readonly List<DiceUnit> activeDice = new List<DiceUnit>();

        [SerializeField] private DiceData data;
        [SerializeField, Range(1, 6)] private int initialPips = 2;
        [SerializeField, Min(0.01f)] private float summonDuration = 0.35f;
        [SerializeField, Range(0f, 1f)] private float initialScale = 0.2f;
        [SerializeField, Min(1f)] private float overshootScale = 1.12f;
        [SerializeField, Min(0.01f)] private float landingWidthScale = 1.04f;
        [SerializeField, Min(0.01f)] private float landingHeightScale = 0.94f;
        [SerializeField, Min(0.01f)] private float landingDuration = 0.18f;
        [SerializeField, Min(1f)] private float attackPopScale = 1.15f;
        [SerializeField, Min(0.01f)] private float attackPopDuration = 0.18f;
        [SerializeField, Min(1f)] private float mergePopScale = 1.18f;
        [SerializeField, Min(0.01f)] private float mergePopDuration = 0.24f;
        [SerializeField, Min(0.01f)] private float deathDuration = 0.3f;
        [SerializeField] private SpriteRenderer body;
        [SerializeField] private DiceRangeIndicator rangeIndicator;
        [SerializeField] private DiceHealthBar healthBar;

        private DiceGridCell occupiedCell;
        private Coroutine summonRoutine;
        private Vector3 settledScale;
        private Color settledColor;
        private DiceFaceData face;
        private bool hasFace;
        private float nextAttackTime;
        private Vector3 restScale;
        private Tween attackTween;
        private Tween mergeTween;
        private Tween placementTween;
        private bool placementVisualActive;
        private bool hasRestScale;
        private Vector3 visualRestLocalPosition;
        private Quaternion visualRestLocalRotation;
        private Vector3 visualRestLocalScale;
        private Matrix4x4 visualRestToRoot;
        private Tween deathTween;
        private AudioSource audioSource;
        private DiceAbility ability;
        private bool abilityEnabled;
        private bool unitEnabled;
        private bool started;
        private bool dying;
        private bool healthBarHovered;
        private GameSession healthBarSession;
        private float criticalChanceBonusPercentPoints;
        private float criticalDamageBonusPercentPoints;

        public static IReadOnlyList<DiceUnit> ActiveDice => activeDice;
        public DiceData Data => data;
        public int Pips { get; private set; }
        public DiceCombatStats BaseStats { get; private set; }
        public DiceCombatStats CurrentStats { get; private set; }
        public float AttackPower => hasFace ? CurrentStats.AttackPower : 0f;
        public float AttackSpeed => hasFace ? CurrentStats.AttackSpeed : 0f;
        public float AttackRange => hasFace ? CurrentStats.AttackRange : 0f;
        public float CriticalChancePercent => hasFace ? CurrentStats.CriticalChancePercent : 0f;
        public float CriticalDamagePercent => hasFace ? CurrentStats.CriticalDamagePercent : 0f;
        public float MaxHealth => hasFace ? CurrentStats.MaxHealth : 0f;
        public float Damage => AttackPower;
        public float Cooldown => AttackSpeed > 0f ? 1f / AttackSpeed : 0f;
        public float CurrentHealth { get; private set; }
        public bool IsAlive => !dying && CurrentHealth > 0f && isActiveAndEnabled;
        public bool IsDying => dying && isActiveAndEnabled;
        public bool IsCombatReady => IsAlive && data != null && hasFace;
        public bool IsPlacementReady => IsCombatReady && summonRoutine == null;
        public SpriteRenderer Body => body != null ? body : GetComponent<SpriteRenderer>();

        public void SetRangeIndicatorVisible(bool visible)
        {
            if (rangeIndicator != null && rangeIndicator.gameObject.activeSelf != visible)
                rangeIndicator.gameObject.SetActive(visible);
        }

        internal void SetHealthBarHovered(bool hovered)
        {
            if (healthBarHovered == hovered)
                return;
            healthBarHovered = hovered;
            RefreshHealthBar();
        }

        private void BindHealthBarSession()
        {
            if (healthBar == null)
                return;
            GameSession current = GameSession.Active;
            if (healthBarSession == current)
                return;
            if (healthBarSession != null)
                healthBarSession.PhaseChanged -= OnHealthBarPhaseChanged;
            healthBarSession = current;
            if (healthBarSession != null)
                healthBarSession.PhaseChanged += OnHealthBarPhaseChanged;
        }

        private void OnHealthBarPhaseChanged(BattlePhase phase) => RefreshHealthBar();

        private void RefreshHealthBar()
        {
            if (healthBar == null)
                return;
            bool show = IsAlive && MaxHealth > 0f &&
                (GameSession.IsPreparation ? healthBarHovered :
                    GameSession.IsCombatRunning && (healthBarHovered || CurrentHealth < MaxHealth));
            if (show)
                healthBar.ShowHealth(CurrentHealth, MaxHealth);
            else
                healthBar.Hide();
        }

        public Rect GetPlacementBoundsAt(Vector3 worldPosition, Sprite faceSprite = null)
        {
            SpriteRenderer renderer = Body;
            Sprite sprite = faceSprite != null ? faceSprite : (renderer != null ? renderer.sprite : null);
            if (renderer == null || sprite == null)
                return default;

            Vector3 scale = hasRestScale ? restScale : transform.localScale;
            if (transform.parent != null)
                scale = Vector3.Scale(scale, transform.parent.lossyScale);
            Bounds spriteBounds = sprite.bounds;
            Matrix4x4 relativeVisual = hasRestScale ? visualRestToRoot :
                transform.worldToLocalMatrix * renderer.transform.localToWorldMatrix;
            Matrix4x4 visualToWorld = Matrix4x4.TRS(worldPosition, transform.rotation, scale) * relativeVisual;
            Vector3 center = visualToWorld.MultiplyPoint3x4(spriteBounds.center);
            Vector3 xAxis = visualToWorld.MultiplyVector(new Vector3(spriteBounds.extents.x, 0f, 0f));
            Vector3 yAxis = visualToWorld.MultiplyVector(new Vector3(0f, spriteBounds.extents.y, 0f));
            float halfWidth = Mathf.Abs(xAxis.x) + Mathf.Abs(yAxis.x);
            float halfHeight = Mathf.Abs(xAxis.y) + Mathf.Abs(yAxis.y);
            return Rect.MinMaxRect(center.x - halfWidth, center.y - halfHeight,
                center.x + halfWidth, center.y + halfHeight);
        }

        private void Awake()
        {
            if (body == null)
                body = GetComponent<SpriteRenderer>();
            if (body == null)
            {
                Debug.LogError("DiceUnit needs a visual SpriteRenderer.", this);
                enabled = false;
                return;
            }
            restScale = transform.localScale;
            visualRestToRoot = transform.worldToLocalMatrix * body.transform.localToWorldMatrix;
            visualRestLocalPosition = body.transform.localPosition;
            visualRestLocalRotation = body.transform.localRotation;
            visualRestLocalScale = body.transform.localScale;
            hasRestScale = true;
            SetFace(initialPips);
            CurrentHealth = MaxHealth;
            ConfigureAbility();
        }

        private void OnEnable()
        {
            unitEnabled = true;
            RefreshCriticalStats();
            BindHealthBarSession();
            RefreshHealthBar();
            if (!activeDice.Contains(this))
                activeDice.Add(this);
            EnableAbility();
        }

        private void Start()
        {
            started = true;
            RefreshCriticalStats();
            BindHealthBarSession();
            RefreshHealthBar();
            ability?.Prewarm();
        }

        private void Update()
        {
            if (healthBar != null && healthBarSession == null && GameSession.Active != null)
            {
                BindHealthBarSession();
                RefreshHealthBar();
            }
            if (!GameSession.IsCombatRunning || !IsCombatReady || summonRoutine != null ||
                GameSession.CurrentCombatTime < nextAttackTime ||
                ability == null || !ability.CanActivate)
                return;

            MonsterUnit target = ability.RequiresTarget
                ? DiceTargeting.SelectTarget(transform.position, AttackRange, data.TargetPriority, MonsterUnit.ActiveMonsters)
                : null;
            if (ability.RequiresTarget && target == null)
                return;

            if (!ability.TryActivate(target))
                return;

            ShowAttack();
            nextAttackTime = GameSession.CurrentCombatTime + 1f / AttackSpeed;
        }

        public void SummonInto(DiceGridCell cell)
        {
            occupiedCell = cell;
            Summon();
        }

        public void Summon()
        {
            Summon(data, initialPips);
        }

        // The shop passes its already chosen definition and face; no second roll happens here.
        public void Summon(DiceData definition, int pips)
        {
            if (definition == null || !definition.TryGetFace(pips, out _))
                throw new System.InvalidOperationException("The selected dice definition must contain a valid face before summoning.");

            data = definition;
            dying = false;
            if (!SetFace(pips))
                throw new System.InvalidOperationException("The selected dice face is invalid.");
            CurrentHealth = MaxHealth;
            RefreshHealthBar();
            ConfigureAbility();

            if (summonRoutine != null)
                StopCoroutine(summonRoutine);
            StopAttackTween();
            StopMergeTween();
            StopPlacementTween();
            settledScale = transform.localScale;
            restScale = settledScale;
            settledColor = body.color;
            nextAttackTime = GameSession.CurrentCombatTime;
            summonRoutine = StartCoroutine(AnimateSummon());
        }

        public void TakeDamage(float amount)
        {
            if (!IsAlive || amount <= 0f)
                return;

            CurrentHealth = Mathf.Max(0f, CurrentHealth - amount);
            if (CurrentHealth <= 0f)
                Die();
            RefreshHealthBar();
        }

        public void RecoverFullHealth()
        {
            if (IsAlive)
            {
                CurrentHealth = MaxHealth;
                RefreshHealthBar();
            }
        }

        public bool CanMergeFrom(DiceUnit source)
        {
            return GameSession.IsPreparation && source != null && source != this &&
                IsPlacementReady && source.IsPlacementReady && data == source.data &&
                Pips == source.Pips && Pips < 6 && data.TryGetFace(Pips + 1, out _);
        }

        public bool TryMergeFrom(DiceUnit source)
        {
            if (!CanMergeFrom(source))
                return false;

            StopAttackTween();
            StopMergeTween();
            StopPlacementTween();
            if (!SetFace(Pips + 1))
                return false;
            CurrentHealth = MaxHealth;
            RefreshHealthBar();

            // A consumed dice must stop participating in placement immediately.
            source.gameObject.SetActive(false);
            Destroy(source.gameObject);
            PlayMergePop();
            return true;
        }

        internal void PrepareForPlacementDrag()
        {
            StopAttackTween();
            StopMergeTween();
            StopPlacementTween();
            SetRangeIndicatorVisible(false);
        }

        internal void PlayPlacementLanding()
        {
            if (!IsPlacementReady || body == null || body.sprite == null || body.transform == transform)
                return;

            StopAttackTween();
            StopMergeTween();
            StopPlacementTween();
            Transform visual = body.transform;
            float widthScale = Mathf.Max(0.01f, landingWidthScale);
            float heightScale = Mathf.Max(0.01f, landingHeightScale);
            float bottomOffset = body.sprite.bounds.min.y * visualRestLocalScale.y * (1f - heightScale);
            placementVisualActive = true;
            visual.localScale = new Vector3(visualRestLocalScale.x * widthScale,
                visualRestLocalScale.y * heightScale, visualRestLocalScale.z);
            // Keep the bottom of the sprite anchored while its height changes.
            visual.localPosition = visualRestLocalPosition + visualRestLocalRotation * new Vector3(0f, bottomOffset, 0f);
            float duration = Mathf.Max(0.01f, landingDuration);
            placementTween = DOTween.Sequence()
                .Append(visual.DOScale(visualRestLocalScale, duration).SetEase(Ease.OutQuad))
                .Join(visual.DOLocalMove(visualRestLocalPosition, duration).SetEase(Ease.OutQuad))
                .SetLink(gameObject)
                .OnComplete(() =>
                {
                    placementTween = null;
                    RestorePlacementVisual();
                });
        }

        /// <summary>Changes this dice's combat stats without changing its SO. Critical stats use the bonus APIs.</summary>
        public bool SetCurrentStats(DiceCombatStats stats)
        {
            if (!hasFace || !stats.IsValid)
                return false;
            CurrentStats = stats;
            RefreshCriticalStats();
            CurrentHealth = Mathf.Min(CurrentHealth, stats.MaxHealth);
            if (healthBarHovered)
                SetRangeIndicatorVisible(AttackRange > 0f);
            RefreshHealthBar();
            return true;
        }

        public void RestoreBaseStats() => SetCurrentStats(BaseStats);

        /// <summary>Sets this dice's total local bonuses in percentage points, without changing its SO.</summary>
        public bool SetCriticalBonuses(float chanceBonusPercentPoints, float damageBonusPercentPoints)
        {
            if (!IsFinite(chanceBonusPercentPoints) || !IsFinite(damageBonusPercentPoints))
                return false;
            criticalChanceBonusPercentPoints = chanceBonusPercentPoints;
            criticalDamageBonusPercentPoints = damageBonusPercentPoints;
            RefreshCriticalStats();
            return true;
        }

        /// <summary>Captures attack values at launch. Resolve the snapshot separately for each monster hit.</summary>
        public AttackSnapshot CreateAttackSnapshot() => CreateAttackSnapshot(AttackPower);

        public AttackSnapshot CreateAttackSnapshot(float baseDamage) =>
            new AttackSnapshot(baseDamage, CriticalChancePercent, CriticalDamagePercent);

        internal void RefreshCriticalStats()
        {
            if (!hasFace)
                return;
            GameSession session = GameSession.Active;
            double chance = (double)BaseStats.CriticalChancePercent + criticalChanceBonusPercentPoints +
                (session != null ? session.GlobalCriticalChanceBonusPercentPoints : 0f);
            double damage = (double)BaseStats.CriticalDamagePercent + criticalDamageBonusPercentPoints +
                (session != null ? session.GlobalCriticalDamageBonusPercentPoints : 0f);
            CurrentStats = CurrentStats.WithCritical((float)System.Math.Max(0d, System.Math.Min(100d, chance)),
                (float)System.Math.Max(100d, System.Math.Min(float.MaxValue, damage)));
        }

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        private void Die()
        {
            dying = true;
            if (summonRoutine != null)
            {
                StopCoroutine(summonRoutine);
                summonRoutine = null;
            }

            StopAttackTween();
            StopMergeTween();
            StopPlacementTween();
            Vector3 endScale = new Vector3(0f, 0f, transform.localScale.z);
            deathTween = transform.DOScale(endScale, deathDuration)
                .SetEase(Ease.InQuad)
                .SetLink(gameObject)
                .OnUpdate(MonsterUnit.InvalidateDefenseSync)
                .OnComplete(() => Destroy(gameObject));
        }

        private bool SetFace(int pips)
        {
            hasFace = data != null && data.TryGetFace(pips, out face);
            if (!hasFace)
                return false;

            Pips = pips;
            BaseStats = DiceCombatStats.FromFace(face);
            CurrentStats = BaseStats;
            RefreshCriticalStats();
            body.sprite = face.sprite;
            if (healthBar != null)
                healthBar.Configure(body.sprite, visualRestToRoot);
            if (healthBarHovered)
                SetRangeIndicatorVisible(AttackRange > 0f);
            return true;
        }

        private void ConfigureAbility()
        {
            DisableAbility();
            ability?.Dispose();
            ability = data == null ? null : data.Ability != null
                ? data.Ability.CreateRuntime(this)
                : data.Projectile != null ? new ProjectileDiceAbility(this, data.Projectile) : null;
            if (unitEnabled)
                EnableAbility();
            if (started)
                ability?.Prewarm();
        }

        private void EnableAbility()
        {
            if (ability == null || abilityEnabled)
                return;
            abilityEnabled = true;
            ability.OnEnable();
        }

        private void DisableAbility()
        {
            if (ability == null || !abilityEnabled)
                return;
            abilityEnabled = false;
            ability.OnDisable();
        }

        private void ShowAttack()
        {
            StopPlacementTween();
            if (attackTween == null || !attackTween.IsActive())
            {
                Vector3 expanded = new Vector3(restScale.x * attackPopScale, restScale.y * attackPopScale, restScale.z);
                attackTween = transform.DOScale(expanded, attackPopDuration * 0.5f)
                    .SetEase(Ease.OutQuad).SetLoops(2, LoopType.Yoyo).SetAutoKill(false)
                    .SetLink(gameObject).OnUpdate(MonsterUnit.InvalidateDefenseSync).Pause();
            }
            transform.localScale = restScale;
            MonsterUnit.InvalidateDefenseSync();
            attackTween.Restart();

            if (data.AttackSound != null)
            {
                if (audioSource == null)
                {
                    audioSource = gameObject.AddComponent<AudioSource>();
                    audioSource.playOnAwake = false;
                    audioSource.spatialBlend = 0f;
                }
                audioSource.PlayOneShot(data.AttackSound, data.AttackSoundVolume);
            }
        }

        private void StopAttackTween()
        {
            if (attackTween == null)
                return;
            attackTween.Kill();
            attackTween = null;
            transform.localScale = restScale;
            MonsterUnit.InvalidateDefenseSync();
        }

        private void PlayMergePop()
        {
            Vector3 expanded = new Vector3(restScale.x * mergePopScale, restScale.y * mergePopScale, restScale.z);
            mergeTween = transform.DOScale(expanded, mergePopDuration * 0.5f)
                .SetEase(Ease.OutQuad).SetLoops(2, LoopType.Yoyo).SetLink(gameObject)
                .OnUpdate(MonsterUnit.InvalidateDefenseSync)
                .OnComplete(() => mergeTween = null);
        }

        private void StopMergeTween()
        {
            if (mergeTween == null)
                return;
            mergeTween.Kill();
            mergeTween = null;
            transform.localScale = restScale;
            MonsterUnit.InvalidateDefenseSync();
        }

        private void StopPlacementTween()
        {
            if (placementTween != null)
            {
                placementTween.Kill();
                placementTween = null;
            }
            RestorePlacementVisual();
        }

        private void RestorePlacementVisual()
        {
            if (!placementVisualActive)
                return;
            placementVisualActive = false;
            if (body == null)
                return;
            body.transform.localPosition = visualRestLocalPosition;
            body.transform.localScale = visualRestLocalScale;
        }

        private IEnumerator AnimateSummon()
        {
            float elapsed = 0f;
            ApplySummonVisual(0f);
            while (elapsed < summonDuration)
            {
                yield return null;
                elapsed += Time.deltaTime;
                ApplySummonVisual(Mathf.Clamp01(elapsed / summonDuration));
            }

            transform.localScale = settledScale;
            MonsterUnit.InvalidateDefenseSync();
            body.color = settledColor;
            summonRoutine = null;
        }

        private void ApplySummonVisual(float progress)
        {
            float scale;
            if (progress < 0.7f)
            {
                float t = progress / 0.7f;
                float eased = 1f - Mathf.Pow(1f - t, 3f);
                scale = Mathf.Lerp(initialScale, overshootScale, eased);
            }
            else
            {
                float t = Mathf.SmoothStep(0f, 1f, (progress - 0.7f) / 0.3f);
                scale = Mathf.Lerp(overshootScale, 1f, t);
            }

            transform.localScale = new Vector3(settledScale.x * scale, settledScale.y * scale, settledScale.z);
            MonsterUnit.InvalidateDefenseSync();
            Color color = settledColor;
            color.a *= Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(progress / 0.4f));
            body.color = color;
        }

        private void OnDisable()
        {
            SetRangeIndicatorVisible(false);
            healthBarHovered = false;
            if (healthBar != null)
                healthBar.Hide();
            if (healthBarSession != null)
                healthBarSession.PhaseChanged -= OnHealthBarPhaseChanged;
            healthBarSession = null;
            activeDice.Remove(this);
            DisableAbility();
            unitEnabled = false;
            StopAttackTween();
            StopMergeTween();
            StopPlacementTween();
            if (deathTween != null)
            {
                deathTween.Kill();
                deathTween = null;
            }
            if (summonRoutine == null)
                return;

            StopCoroutine(summonRoutine);
            summonRoutine = null;
            transform.localScale = settledScale;
            MonsterUnit.InvalidateDefenseSync();
            if (body != null)
                body.color = settledColor;
        }

        private void OnDestroy()
        {
            ability?.Dispose();
            ability = null;
            if (occupiedCell != null)
                occupiedCell.Release(this);
        }
    }
}
