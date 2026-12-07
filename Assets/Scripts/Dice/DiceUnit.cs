using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using ProjectD.Gameplay;
using ProjectD.Monsters;
using UnityEngine;

namespace ProjectD.DicePlacement
{
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class DiceUnit : MonoBehaviour
    {
        private static readonly List<DiceUnit> activeDice = new List<DiceUnit>();

        [SerializeField] private DiceData data;
        [SerializeField, Range(1, 6)] private int initialPips = 2;
        [SerializeField, Min(0.01f)] private float summonDuration = 0.35f;
        [SerializeField, Range(0f, 1f)] private float initialScale = 0.2f;
        [SerializeField, Min(1f)] private float overshootScale = 1.12f;
        [SerializeField, Min(1f)] private float attackPopScale = 1.15f;
        [SerializeField, Min(0.01f)] private float attackPopDuration = 0.18f;
        [SerializeField, Min(0.01f)] private float deathDuration = 0.3f;

        private SpriteRenderer body;
        private DiceGridCell occupiedCell;
        private Coroutine summonRoutine;
        private Vector3 settledScale;
        private Color settledColor;
        private DiceFaceData face;
        private bool hasFace;
        private float nextAttackTime;
        private Vector3 restScale;
        private Tween attackTween;
        private Tween deathTween;
        private AudioSource audioSource;
        private DiceAbility ability;
        private bool abilityEnabled;
        private bool unitEnabled;
        private bool started;
        private bool dying;

        public static IReadOnlyList<DiceUnit> ActiveDice => activeDice;
        public DiceData Data => data;
        public int Pips { get; private set; }
        public DiceCombatStats BaseStats { get; private set; }
        public DiceCombatStats CurrentStats { get; private set; }
        public float AttackPower => hasFace ? CurrentStats.AttackPower : 0f;
        public float AttackSpeed => hasFace ? CurrentStats.AttackSpeed : 0f;
        public float AttackRange => hasFace ? CurrentStats.AttackRange : 0f;
        public float MaxHealth => hasFace ? CurrentStats.MaxHealth : 0f;
        public float Damage => AttackPower;
        public float Cooldown => AttackSpeed > 0f ? 1f / AttackSpeed : 0f;
        public float CurrentHealth { get; private set; }
        public bool IsAlive => !dying && CurrentHealth > 0f && isActiveAndEnabled;
        public bool IsDying => dying && isActiveAndEnabled;
        public bool IsCombatReady => IsAlive && data != null && hasFace;

        public Rect GetPlacementBoundsAt(Vector3 worldPosition, Sprite faceSprite = null)
        {
            SpriteRenderer renderer = body != null ? body : GetComponent<SpriteRenderer>();
            Sprite sprite = faceSprite != null ? faceSprite : (renderer != null ? renderer.sprite : null);
            if (renderer == null || sprite == null)
                return default;

            Vector3 scale = body != null ? restScale : transform.localScale;
            if (transform.parent != null)
                scale = Vector3.Scale(scale, transform.parent.lossyScale);
            Bounds spriteBounds = sprite.bounds;
            Vector3 center = worldPosition + transform.rotation * Vector3.Scale(spriteBounds.center, scale);
            Vector3 xAxis = transform.rotation * new Vector3(spriteBounds.extents.x * Mathf.Abs(scale.x), 0f, 0f);
            Vector3 yAxis = transform.rotation * new Vector3(0f, spriteBounds.extents.y * Mathf.Abs(scale.y), 0f);
            float halfWidth = Mathf.Abs(xAxis.x) + Mathf.Abs(yAxis.x);
            float halfHeight = Mathf.Abs(xAxis.y) + Mathf.Abs(yAxis.y);
            return Rect.MinMaxRect(center.x - halfWidth, center.y - halfHeight,
                center.x + halfWidth, center.y + halfHeight);
        }

        private void Awake()
        {
            body = GetComponent<SpriteRenderer>();
            restScale = transform.localScale;
            SetFace(initialPips);
            CurrentHealth = MaxHealth;
            ConfigureAbility();
        }

        private void OnEnable()
        {
            unitEnabled = true;
            if (!activeDice.Contains(this))
                activeDice.Add(this);
            EnableAbility();
        }

        private void Start()
        {
            started = true;
            ability?.Prewarm();
        }

        private void Update()
        {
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
            ConfigureAbility();

            if (summonRoutine != null)
                StopCoroutine(summonRoutine);
            StopAttackTween();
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
        }

        /// <summary>Changes only this dice's combat stats; shared SO data remains unchanged.</summary>
        public bool SetCurrentStats(DiceCombatStats stats)
        {
            if (!hasFace || !stats.IsValid)
                return false;
            CurrentStats = stats;
            CurrentHealth = Mathf.Min(CurrentHealth, stats.MaxHealth);
            return true;
        }

        public void RestoreBaseStats() => SetCurrentStats(BaseStats);

        private void Die()
        {
            dying = true;
            if (summonRoutine != null)
            {
                StopCoroutine(summonRoutine);
                summonRoutine = null;
            }

            StopAttackTween();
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
            body.sprite = face.sprite;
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
            activeDice.Remove(this);
            DisableAbility();
            unitEnabled = false;
            StopAttackTween();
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
