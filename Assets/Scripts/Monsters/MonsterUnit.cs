using System.Collections;
using System.Collections.Generic;
using ProjectD.DicePlacement;
using ProjectD.Gameplay;
using UnityEngine;

namespace ProjectD.Monsters
{
    [DisallowMultipleComponent]
    public sealed class MonsterUnit : MonoBehaviour
    {
        private static readonly List<MonsterUnit> activeMonsters = new List<MonsterUnit>();
        private static int defenseSyncFrame = -1;

        [SerializeField] private MonsterData data;
        [Header("Shared Prefab")]
        [SerializeField] private Transform visualRoot;
        [SerializeField] private MonsterHitbox hitbox;
        [Tooltip("Optional visual already placed under the visual root for editing.")]
        [SerializeField] private GameObject preparedVisual;
        [SerializeField] private GameObject preparedVisualSource;
        [Header("Combat")]
        [Tooltip("The world X coordinate of the left defense line.")]
        [SerializeField] private float defenseLineX = -11.5f;
        [SerializeField] private Color hitFlashTint = new Color(1f, 0.2f, 0.2f, 1f);
        [SerializeField, Min(0.01f)] private float hitFlashDuration = 0.15f;

        private Animator animator;
        private SpriteRenderer[] spriteRenderers;
        private Color[] colorsBeforeFlash;
        private Coroutine hitFlashRoutine;
        private bool flashing;
        private bool dead;
        private bool walking;
        private bool waitingForDiceDeath;
        private bool combatSuspended;
        private bool initialized;
        private float baseAnimationSpeed;
        private float attackClipLength;
        private float attackElapsed;
        private float nextAttackHit;
        private float suspendedAnimatorSpeed;
        private MonsterPool pool;
        private bool inPool;
        private readonly List<RaycastHit2D> defenseHits = new List<RaycastHit2D>(16);

        public static IReadOnlyList<MonsterUnit> ActiveMonsters => activeMonsters;
        public MonsterData Data => data;
        public float CurrentHealth { get; private set; }
        public bool IsAlive => !dead && CurrentHealth > 0f;
        public uint LifeVersion { get; private set; }
        public DiceUnit DetectedDice { get; private set; }
        public MonsterHitbox Hitbox => hitbox != null ? hitbox : hitbox = GetComponentInChildren<MonsterHitbox>(true);
        public Vector3 AimPosition => visualRoot != null && Hitbox != null && Hitbox.Collider != null
            ? Hitbox.Collider.bounds.center
            : transform.position + Vector3.up * (0.5f * Mathf.Abs(transform.lossyScale.y));

        private void Awake()
        {
            hitbox = GetComponentInChildren<MonsterHitbox>(true);
            if (data != null)
                Initialize(data);
        }

        public bool Initialize(MonsterData definition)
        {
            if (definition == null)
                return false;
            if (initialized)
                return data == definition;

            GameObject visual = null;
            if (visualRoot != null)
            {
                if (preparedVisual != null && preparedVisualSource == definition.VisualPrefab)
                {
                    visual = preparedVisual;
                }
                else if (definition.VisualPrefab != null)
                {
                    if (preparedVisual != null)
                    {
                        preparedVisual.SetActive(false);
                        Destroy(preparedVisual);
                    }
                    visual = Instantiate(definition.VisualPrefab, visualRoot, false);
                }
                else
                {
                    Debug.LogWarning("The shared monster root needs a visual prefab in its MonsterData.", this);
                    return false;
                }

                visual.transform.localPosition = definition.VisualOffset;
                visual.transform.localScale = definition.VisualScale;
                if (Hitbox != null && Hitbox.Collider != null)
                {
                    Hitbox.Collider.offset = definition.HitboxOffset;
                    Hitbox.Collider.size = definition.HitboxSize;
                }
            }

            data = definition;
            animator = visual != null ? visual.GetComponentInChildren<Animator>(true) : GetComponent<Animator>();
            if (animator != null && visualRoot != null)
                animator.fireEvents = data.EnableVisualAnimationEvents;
            spriteRenderers = visual != null
                ? visual.GetComponentsInChildren<SpriteRenderer>(true)
                : GetComponentsInChildren<SpriteRenderer>(true);
            colorsBeforeFlash = new Color[spriteRenderers.Length];
            baseAnimationSpeed = animator != null ? Mathf.Max(0.01f, animator.speed) : 1f;
            attackClipLength = GetClipDuration("Attack", 1f);
            initialized = true;
            ResetLife();
            if (isActiveAndEnabled)
                ActivateLife();
            return true;
        }

        private void OnEnable()
        {
            if (initialized && IsAlive)
                ActivateLife();
        }

        private void Start()
        {
            // A monster already placed in the scene can join the same pool as spawned ones.
            if (pool == null && initialized && data != null && data.Prefab != null)
                MonsterPool.Instance.Adopt(this);
        }

        private void ActivateLife()
        {
            if (!activeMonsters.Contains(this))
                activeMonsters.Add(this);
            if (animator != null && animator.isActiveAndEnabled)
            {
                animator.Rebind();
                animator.Update(0f);
            }
            walking = false;
            combatSuspended = false;
            PlayBaseState("Idle");
            SetWalking(transform.position.x > defenseLineX && data.MoveSpeed > 0f);
            SetCombatSuspended(!GameSession.IsCombatRunning);
        }

        internal bool PrepareForSpawn(MonsterData definition)
        {
            if (!Initialize(definition))
                return false;
            ResetLife();
            return true;
        }

        private void ResetLife()
        {
            RestoreHitColors();
            StopAllCoroutines();
            hitFlashRoutine = null;
            dead = false;
            walking = false;
            waitingForDiceDeath = false;
            combatSuspended = false;
            suspendedAnimatorSpeed = baseAnimationSpeed;
            DetectedDice = null;
            attackElapsed = 0f;
            nextAttackHit = 0f;
            CurrentHealth = data.MaxHealth;
            LifeVersion++;
            if (LifeVersion == 0)
                LifeVersion = 1;
            if (Hitbox != null && Hitbox.Collider != null)
                Hitbox.Collider.enabled = true;
            if (animator != null)
                animator.speed = baseAnimationSpeed;
        }

        internal void AttachPool(MonsterPool owner, bool available)
        {
            pool = owner;
            inPool = available;
        }

        internal bool BelongsToPool(MonsterPool owner) => pool == owner;
        internal bool IsInPool => inPool;

        private void Update()
        {
            if (!IsAlive || data == null)
                return;
            if (!GameSession.IsCombatRunning)
            {
                SetCombatSuspended(true);
                return;
            }
            SetCombatSuspended(false);

            if (DetectedDice != null && DetectedDice.isActiveAndEnabled)
            {
                if (DetectedDice.IsAlive)
                    UpdateAttack();
                else if (!waitingForDiceDeath)
                {
                    waitingForDiceDeath = true;
                    PlayBaseState("Idle");
                }
                return;
            }

            DetectedDice = null;
            waitingForDiceDeath = false;
            Vector3 position = transform.position;
            float distance = Mathf.Min(Mathf.Max(0f, position.x - defenseLineX), data.MoveSpeed * Time.deltaTime);
            if (TryFindDefenseArea(distance, out DefenseArea area, out float distanceToArea))
            {
                position.x -= distanceToArea;
                transform.position = position;
                BeginAttack(area.DiceUnit);
                return;
            }

            position.x -= distance;
            transform.position = position;
            SetWalking(position.x > defenseLineX && data.MoveSpeed > 0f);
        }

        private void SetCombatSuspended(bool suspended)
        {
            if (combatSuspended == suspended)
                return;
            combatSuspended = suspended;
            if (animator == null)
                return;
            if (suspended)
            {
                suspendedAnimatorSpeed = animator.speed;
                animator.speed = 0f;
            }
            else
            {
                animator.speed = suspendedAnimatorSpeed;
            }
        }

        public void TakeDamage(float amount)
        {
            if (!IsAlive || amount <= 0f)
                return;

            CurrentHealth = Mathf.Max(0f, CurrentHealth - amount);
            ShowHitFlash();
            if (CurrentHealth <= 0f)
                Die();
        }

        private bool TryFindDefenseArea(float distance, out DefenseArea nearestArea, out float nearestDistance)
        {
            nearestArea = null;
            nearestDistance = distance;
            BoxCollider2D collider = Hitbox != null ? Hitbox.Collider : null;
            if (collider == null || !collider.isActiveAndEnabled)
                return false;

            SyncDefenseTransformsOncePerFrame();
            Bounds bounds = collider.bounds;
            ContactFilter2D filter = new ContactFilter2D { useTriggers = true };
            defenseHits.Clear();
            Physics2D.BoxCast(bounds.center, bounds.size, 0f, Vector2.left, filter, defenseHits, distance);
            float bestDistance = float.PositiveInfinity;
            foreach (RaycastHit2D hit in defenseHits)
            {
                if (hit.collider == null || !hit.collider.TryGetComponent(out DefenseArea area) || !area.CanBlock)
                    continue;
                if (hit.distance < bestDistance)
                {
                    bestDistance = hit.distance;
                    nearestArea = area;
                }
            }
            if (nearestArea == null)
                return false;

            nearestDistance = Mathf.Clamp(bestDistance, 0f, distance);
            return true;
        }

        private void BeginAttack(DiceUnit target)
        {
            DetectedDice = target;
            waitingForDiceDeath = false;
            attackElapsed = 0f;
            nextAttackHit = data.AttackHitMoment;
            SetWalking(false);
            if (target != null && target.IsAlive)
                PlayAttackAnimation();
        }

        // Dice cannot be repositioned during combat. All monster casts in this frame can
        // share the same pre-movement physics snapshot; explosions still sync independently.
        private static void SyncDefenseTransformsOncePerFrame()
        {
            if (defenseSyncFrame == Time.frameCount)
                return;
            Physics2D.SyncTransforms();
            defenseSyncFrame = Time.frameCount;
        }

        internal static void InvalidateDefenseSync() => defenseSyncFrame = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetDefenseSyncFrame() => defenseSyncFrame = -1;

        private void UpdateAttack()
        {
            if (animator != null)
                animator.speed = attackClipLength * data.AttackSpeed;

            attackElapsed += Time.deltaTime * data.AttackSpeed;
            while (DetectedDice != null && DetectedDice.IsAlive && attackElapsed >= nextAttackHit)
            {
                DetectedDice.TakeDamage(data.AttackDamage);
                nextAttackHit += 1f;
            }
            if (DetectedDice != null && !DetectedDice.IsAlive && !waitingForDiceDeath)
            {
                waitingForDiceDeath = true;
                PlayBaseState("Idle");
            }
        }

        private void PlayAttackAnimation()
        {
            if (animator == null || !animator.isActiveAndEnabled ||
                !animator.HasState(0, Animator.StringToHash("Attack")))
                return;
            animator.speed = attackClipLength * data.AttackSpeed;
            animator.Play("Attack", 0, Mathf.Repeat(attackElapsed, 1f));
        }

        private bool PlayBaseState(string state)
        {
            if (animator != null)
                animator.speed = baseAnimationSpeed;
            return PlayState(state);
        }

        private void SetWalking(bool isWalking)
        {
            if (walking == isWalking)
                return;
            walking = isWalking;
            PlayBaseState(walking ? "Walk" : "Idle");
        }

        private void ShowHitFlash()
        {
            if (!flashing)
            {
                for (int i = 0; i < spriteRenderers.Length; i++)
                {
                    if (spriteRenderers[i] != null)
                        colorsBeforeFlash[i] = spriteRenderers[i].color;
                }
                flashing = true;
            }

            for (int i = 0; i < spriteRenderers.Length; i++)
            {
                SpriteRenderer sprite = spriteRenderers[i];
                if (sprite == null || sprite.name == "Shadow")
                    continue;
                Color original = colorsBeforeFlash[i];
                sprite.color = new Color(original.r * hitFlashTint.r, original.g * hitFlashTint.g,
                    original.b * hitFlashTint.b, sprite.color.a);
            }

            if (hitFlashRoutine != null)
                StopCoroutine(hitFlashRoutine);
            hitFlashRoutine = StartCoroutine(RestoreHitColorsAfterDelay());
        }

        private IEnumerator RestoreHitColorsAfterDelay()
        {
            yield return new WaitForSeconds(Mathf.Max(0.01f, hitFlashDuration));
            hitFlashRoutine = null;
            RestoreHitColors();
        }

        private void RestoreHitColors()
        {
            if (hitFlashRoutine != null)
            {
                StopCoroutine(hitFlashRoutine);
                hitFlashRoutine = null;
            }
            if (!flashing)
                return;

            for (int i = 0; i < spriteRenderers.Length; i++)
            {
                SpriteRenderer sprite = spriteRenderers[i];
                if (sprite == null || sprite.name == "Shadow")
                    continue;
                Color original = colorsBeforeFlash[i];
                sprite.color = new Color(original.r, original.g, original.b, sprite.color.a);
            }
            flashing = false;
        }

        private void Die()
        {
            dead = true;
            DetectedDice = null;
            if (Hitbox != null && Hitbox.Collider != null)
                Hitbox.Collider.enabled = false;
            activeMonsters.Remove(this);
            StartCoroutine(PlayDeath());
        }

        private IEnumerator PlayDeath()
        {
            if (PlayBaseState("Dead"))
                yield return new WaitForSeconds(GetClipDuration("Dead", 1f) / baseAnimationSpeed);
            if (pool != null)
                pool.Return(this);
            else
                Destroy(gameObject);
        }

        private bool PlayState(string state)
        {
            if (animator == null || !animator.isActiveAndEnabled || !animator.HasState(0, Animator.StringToHash(state)))
                return false;
            animator.Play(state, 0, 0f);
            return true;
        }

        private float GetClipDuration(string state, float fallback)
        {
            if (animator != null && animator.runtimeAnimatorController != null)
            {
                foreach (AnimationClip clip in animator.runtimeAnimatorController.animationClips)
                {
                    if (clip != null && clip.name == state)
                        return Mathf.Max(0.01f, clip.length);
                }
            }
            return fallback;
        }

        private void OnDisable()
        {
            activeMonsters.Remove(this);
            DetectedDice = null;
            RestoreHitColors();
        }
    }
}
