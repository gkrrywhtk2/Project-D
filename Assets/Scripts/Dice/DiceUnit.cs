using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using ProjectD.Combat;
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
        private bool dying;

        public static IReadOnlyList<DiceUnit> ActiveDice => activeDice;
        public DiceData Data => data;
        public int Pips { get; private set; }
        public float Damage => hasFace ? face.damage : 0f;
        public float Cooldown => hasFace ? face.cooldown : 0f;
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
            CurrentHealth = data != null ? data.MaxHealth : 0f;
            SetFace(initialPips);
        }

        private void OnEnable()
        {
            if (!activeDice.Contains(this))
                activeDice.Add(this);
        }

        private void Start()
        {
            if (data != null && data.Projectile != null)
                ProjectilePool.Instance.Prewarm(data.Projectile);
        }

        private void Update()
        {
            if (!IsCombatReady || summonRoutine != null || Time.time < nextAttackTime ||
                data.Projectile == null || data.Projectile.Prefab == null)
                return;

            MonsterUnit target = DiceTargeting.SelectTarget(transform.position, data.AttackRange,
                data.TargetPriority, MonsterUnit.ActiveMonsters);
            if (target == null)
                return;

            if (!ProjectilePool.Instance.TryLaunch(data.Projectile, transform.position, target, face.damage))
                return;

            ShowAttack();
            nextAttackTime = Time.time + face.cooldown;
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
            CurrentHealth = data.MaxHealth;
            dying = false;
            if (!SetFace(pips))
                throw new System.InvalidOperationException("The selected dice face is invalid.");

            if (summonRoutine != null)
                StopCoroutine(summonRoutine);
            StopAttackTween();
            settledScale = transform.localScale;
            restScale = settledScale;
            settledColor = body.color;
            nextAttackTime = Time.time + summonDuration;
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
                .OnComplete(() => Destroy(gameObject));
        }

        private bool SetFace(int pips)
        {
            hasFace = data != null && data.TryGetFace(pips, out face);
            if (!hasFace)
                return false;

            Pips = pips;
            body.sprite = face.sprite;
            return true;
        }

        private void ShowAttack()
        {
            if (attackTween == null || !attackTween.IsActive())
            {
                Vector3 expanded = new Vector3(restScale.x * attackPopScale, restScale.y * attackPopScale, restScale.z);
                attackTween = transform.DOScale(expanded, attackPopDuration * 0.5f)
                    .SetEase(Ease.OutQuad).SetLoops(2, LoopType.Yoyo).SetAutoKill(false)
                    .SetLink(gameObject).Pause();
            }
            transform.localScale = restScale;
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
            Color color = settledColor;
            color.a *= Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(progress / 0.4f));
            body.color = color;
        }

        private void OnDisable()
        {
            activeDice.Remove(this);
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
            if (body != null)
                body.color = settledColor;
        }

        private void OnDestroy()
        {
            if (occupiedCell != null)
                occupiedCell.Release(this);
        }
    }
}
