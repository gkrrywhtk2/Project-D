using System.Collections;
using System.Collections.Generic;
using ProjectD.Combat;
using ProjectD.DicePlacement;
using ProjectD.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;

namespace ProjectD.Monsters
{
    [DisallowMultipleComponent]
    public sealed class MonsterUnit : MonoBehaviour
    {
        private struct VisualTransformState
        {
            public Transform Transform;
            public Vector3 LocalPosition;
            public Quaternion LocalRotation;
            public Vector3 LocalScale;
            public bool Active;
        }

        private struct VisualRendererState
        {
            public SpriteRenderer Renderer;
            public Sprite Sprite;
            public Color Color;
            public bool Enabled;
            public bool FlipX;
            public bool FlipY;
            public int SortingLayer;
            public int SortingOrder;
        }

        private static readonly List<MonsterUnit> activeMonsters = new List<MonsterUnit>();
        private static readonly int attackStateHash = Animator.StringToHash("Attack");
        private static int defenseSyncFrame = -1;

        [SerializeField] private MonsterData data;
        [Header("Shared Prefab")]
        [SerializeField] private Transform visualRoot;
        [Tooltip("Groups the monster's visual parts into one depth-sorted unit.")]
        [SerializeField] private SortingGroup visualSortingGroup;
        [SerializeField] private MonsterHitbox hitbox;
        [SerializeField] private MonsterHealthBar healthBar;
        [Tooltip("Optional visual already placed under the visual root for editing.")]
        [SerializeField] private GameObject preparedVisual;
        [SerializeField] private GameObject preparedVisualSource;
        [Header("Combat")]
        [Tooltip("The world X coordinate of the left defense line.")]
        [SerializeField] private float defenseLineX = -11.5f;
        [SerializeField] private Color hitFlashTint = new Color(1f, 0.2f, 0.2f, 1f);
        [SerializeField, Min(0.01f)] private float hitFlashDuration = 0.15f;

        private Animator animator;
        private AnimatorControllerParameter[] animatorParameters;
        private SpriteRenderer[] spriteRenderers;
        private Color[] colorsBeforeFlash;
        private GameObject currentVisual;
        private GameObject currentVisualSource;
        private VisualTransformState[] visualTransforms;
        private VisualRendererState[] visualRenderers;
        private Coroutine hitFlashRoutine;
        private bool flashing;
        private bool dead;
        private bool walking;
        private bool attackInProgress;
        private bool finishingAttack;
        private bool hasAttackFinishTime;
        private bool waitingForDiceDeath;
        private bool combatSuspended;
        private bool initialized;
        private bool baseAnimatorEnabled;
        private float lastSortingRootY = float.NaN;
        private RuntimeAnimatorController baseAnimatorController;
        private float baseAnimationSpeed;
        private float attackClipLength;
        private WaitForSeconds deathAnimationWait;
        private float attackElapsed;
        private float nextAttackHit;
        private float attackFinishTime;
        private float fallbackAttackFinishTime;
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
            if (visualSortingGroup == null && visualRoot != null)
                visualSortingGroup = visualRoot.GetComponent<SortingGroup>();
            if (healthBar == null)
                healthBar = GetComponentInChildren<MonsterHealthBar>(true);
            if (data != null)
                Initialize(data);
        }

        public bool Initialize(MonsterData definition)
        {
            if (definition == null)
                return false;

            bool sameVisual = initialized && (visualRoot == null ||
                (currentVisual != null && currentVisualSource == definition.VisualPrefab));
            if (initialized && isActiveAndEnabled && (data != definition || !sameVisual))
                return false;
            if (sameVisual)
            {
                data = definition;
                ApplyDefinition();
                return true;
            }

            if (visualRoot != null && definition.VisualPrefab == null)
            {
                Debug.LogWarning("The shared monster root needs a visual prefab in its MonsterData.", this);
                return false;
            }

            RestoreHitColors();
            StopAllCoroutines();
            if (initialized)
                RestoreVisualState();

            GameObject visual = null;
            if (visualRoot != null)
            {
                if (preparedVisual != null && preparedVisualSource == definition.VisualPrefab)
                {
                    visual = preparedVisual;
                }
                else
                    visual = Instantiate(definition.VisualPrefab, visualRoot, false);
            }

            GameObject previousVisual = currentVisual != null ? currentVisual : preparedVisual;
            if (previousVisual != null && previousVisual != visual)
            {
                previousVisual.SetActive(false);
                if (preparedVisual == previousVisual)
                    preparedVisual = null;
                Destroy(previousVisual);
            }
            currentVisual = visual;
            currentVisualSource = definition.VisualPrefab;
            data = definition;
            animator = visual != null ? visual.GetComponentInChildren<Animator>(true) : GetComponent<Animator>();
            animatorParameters = animator != null ? animator.parameters : null;
            spriteRenderers = visual != null
                ? visual.GetComponentsInChildren<SpriteRenderer>(true)
                : GetComponentsInChildren<SpriteRenderer>(true);
            colorsBeforeFlash = new Color[spriteRenderers.Length];
            baseAnimatorEnabled = animator != null && animator.enabled;
            baseAnimatorController = animator != null ? animator.runtimeAnimatorController : null;
            baseAnimationSpeed = animator != null ? Mathf.Max(0.01f, animator.speed) : 1f;
            attackClipLength = GetClipDuration("Attack", 1f);
            deathAnimationWait = new WaitForSeconds(GetClipDuration("Dead", 1f) / baseAnimationSpeed);
            ApplyDefinition();
            CaptureVisualState();
            initialized = true;
            ResetLife();
            if (isActiveAndEnabled)
                ActivateLife();
            return true;
        }

        private void ApplyDefinition()
        {
            if (currentVisual != null)
            {
                currentVisual.transform.localPosition = data.VisualOffset;
                currentVisual.transform.localScale = data.VisualScale;
            }
            if (Hitbox != null && Hitbox.Collider != null)
            {
                Hitbox.Collider.offset = data.HitboxOffset;
                Hitbox.Collider.size = data.HitboxSize;
            }
            if (animator != null && visualRoot != null)
                animator.fireEvents = data.EnableVisualAnimationEvents;
        }

        private void CaptureVisualState()
        {
            Transform visualTransform = currentVisual != null ? currentVisual.transform : transform;
            Transform[] transforms = visualTransform.GetComponentsInChildren<Transform>(true);
            int start = visualTransform == transform ? 1 : 0;
            Transform hitboxTransform = Hitbox != null ? Hitbox.transform : null;
            bool captureVisualRoot = currentVisual != null && visualRoot != null && visualRoot != transform &&
                visualRoot != visualTransform;
            bool captureHitbox = currentVisual != null && hitboxTransform != null && hitboxTransform != transform &&
                hitboxTransform != visualRoot && !hitboxTransform.IsChildOf(visualTransform);
            int extra = (captureVisualRoot ? 1 : 0) + (captureHitbox ? 1 : 0);
            visualTransforms = new VisualTransformState[transforms.Length - start + extra];
            int index = 0;
            if (captureVisualRoot)
                visualTransforms[index++] = CaptureTransform(visualRoot);
            if (captureHitbox)
                visualTransforms[index++] = CaptureTransform(hitboxTransform);
            for (int i = start; i < transforms.Length; i++)
                visualTransforms[index++] = CaptureTransform(transforms[i]);

            visualRenderers = new VisualRendererState[spriteRenderers.Length];
            for (int i = 0; i < spriteRenderers.Length; i++)
            {
                SpriteRenderer item = spriteRenderers[i];
                visualRenderers[i] = new VisualRendererState
                {
                    Renderer = item,
                    Sprite = item.sprite,
                    Color = item.color,
                    Enabled = item.enabled,
                    FlipX = item.flipX,
                    FlipY = item.flipY,
                    SortingLayer = item.sortingLayerID,
                    SortingOrder = item.sortingOrder
                };
            }
        }

        private static VisualTransformState CaptureTransform(Transform item) => new VisualTransformState
        {
            Transform = item,
            LocalPosition = item.localPosition,
            LocalRotation = item.localRotation,
            LocalScale = item.localScale,
            Active = item.gameObject.activeSelf
        };

        private void RestoreVisualState()
        {
            if (visualTransforms != null)
            {
                for (int i = 0; i < visualTransforms.Length; i++)
                {
                    VisualTransformState state = visualTransforms[i];
                    if (state.Transform == null)
                        continue;
                    state.Transform.SetLocalPositionAndRotation(state.LocalPosition, state.LocalRotation);
                    state.Transform.localScale = state.LocalScale;
                    if (state.Transform.gameObject.activeSelf != state.Active)
                        state.Transform.gameObject.SetActive(state.Active);
                }
            }
            if (visualRenderers == null)
                return;
            for (int i = 0; i < visualRenderers.Length; i++)
            {
                VisualRendererState state = visualRenderers[i];
                if (state.Renderer == null)
                    continue;
                state.Renderer.sprite = state.Sprite;
                state.Renderer.color = state.Color;
                state.Renderer.enabled = state.Enabled;
                state.Renderer.flipX = state.FlipX;
                state.Renderer.flipY = state.FlipY;
                state.Renderer.sortingLayerID = state.SortingLayer;
                state.Renderer.sortingOrder = state.SortingOrder;
            }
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
                ResetAnimatorParameters();
            }
            walking = false;
            combatSuspended = false;
            PlayBaseState("Idle");
            SetWalking(transform.position.x > defenseLineX && data.MoveSpeed > 0f);
            if (animator != null && animator.isActiveAndEnabled)
                animator.Update(0f);
            SetCombatSuspended(!GameSession.IsCombatRunning);
        }

        private void ResetAnimatorParameters()
        {
            if (animatorParameters == null)
                return;
            for (int i = 0; i < animatorParameters.Length; i++)
            {
                AnimatorControllerParameter parameter = animatorParameters[i];
                switch (parameter.type)
                {
                    case AnimatorControllerParameterType.Float:
                        animator.SetFloat(parameter.nameHash, parameter.defaultFloat);
                        break;
                    case AnimatorControllerParameterType.Int:
                        animator.SetInteger(parameter.nameHash, parameter.defaultInt);
                        break;
                    case AnimatorControllerParameterType.Bool:
                        animator.SetBool(parameter.nameHash, parameter.defaultBool);
                        break;
                    case AnimatorControllerParameterType.Trigger:
                        animator.ResetTrigger(parameter.nameHash);
                        break;
                }
            }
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
            RestoreVisualState();
            ApplyDefinition();
            RefreshSortingOrder();
            hitFlashRoutine = null;
            dead = false;
            walking = false;
            attackInProgress = false;
            finishingAttack = false;
            hasAttackFinishTime = false;
            waitingForDiceDeath = false;
            combatSuspended = false;
            suspendedAnimatorSpeed = baseAnimationSpeed;
            DetectedDice = null;
            attackElapsed = 0f;
            nextAttackHit = 0f;
            attackFinishTime = 0f;
            fallbackAttackFinishTime = 0f;
            defenseHits.Clear();
            CurrentHealth = data.MaxHealth;
            LifeVersion++;
            if (LifeVersion == 0)
                LifeVersion = 1;
            if (Hitbox != null)
            {
                if (!Hitbox.gameObject.activeSelf)
                    Hitbox.gameObject.SetActive(true);
                if (Hitbox.Collider != null)
                    Hitbox.Collider.enabled = true;
            }
            if (healthBar != null)
                healthBar.ResetForSpawn(transform, Hitbox != null ? Hitbox.Collider : null);
            if (animator != null)
            {
                if (animator.runtimeAnimatorController != baseAnimatorController)
                    animator.runtimeAnimatorController = baseAnimatorController;
                animator.enabled = baseAnimatorEnabled;
                animator.speed = baseAnimationSpeed;
            }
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
            if (transform.position.y != lastSortingRootY)
                RefreshSortingOrder();
            if (!GameSession.IsCombatRunning)
            {
                SetCombatSuspended(true);
                return;
            }
            SetCombatSuspended(false);

            if (finishingAttack)
            {
                if (IsFinishingAttack())
                    return;

                finishingAttack = false;
                waitingForDiceDeath = true;
                PlayBaseState("Idle");
            }

            if (attackInProgress)
            {
                if (DetectedDice != null && DetectedDice.IsAlive)
                {
                    UpdateAttack();
                    if (DetectedDice != null && DetectedDice.IsAlive)
                        return;
                }

                attackInProgress = false;
                BeginFinishingAttack();
                if (finishingAttack)
                    return;
            }

            if (DetectedDice != null && DetectedDice.isActiveAndEnabled)
            {
                if (DetectedDice.IsAlive)
                    BeginAttack(DetectedDice);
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

        private void RefreshSortingOrder()
        {
            lastSortingRootY = transform.position.y;
            if (visualSortingGroup == null)
                return;

            BoxCollider2D collider = Hitbox != null ? Hitbox.Collider : null;
            float bottomY = lastSortingRootY;
            if (collider != null)
            {
                // The collider can be disabled while rented from the pool; its transform is
                // available immediately, without waiting for Physics2D to synchronize bounds.
                Matrix4x4 matrix = collider.transform.localToWorldMatrix;
                Vector3 center = matrix.MultiplyPoint3x4(collider.offset);
                float halfHeight = Mathf.Abs(matrix.m10 * collider.size.x * 0.5f) +
                    Mathf.Abs(matrix.m11 * collider.size.y * 0.5f);
                bottomY = center.y - halfHeight;
            }

            int order = MonsterDepthOrdering.FromBottomY(bottomY);
            if (visualSortingGroup.sortingOrder != order)
                visualSortingGroup.sortingOrder = order;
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

        public void TakeDamage(float amount) => ApplyDamage(amount, false);

        private void ApplyDamage(float amount, bool isCritical)
        {
            if (!IsAlive || amount <= 0f)
                return;

            if (DamageTextPool.Active != null)
                DamageTextPool.Active.TryShow(GetDamageTextPosition(), amount, isCritical);
            CurrentHealth = Mathf.Max(0f, CurrentHealth - amount);
            ShowHitFlash();
            if (CurrentHealth <= 0f)
                Die();
            else if (healthBar != null)
                healthBar.ShowHealth(CurrentHealth, data.MaxHealth);
        }

        /// <summary>Resolves one dice attack for this monster. Area attacks call this per target.</summary>
        public DamageResult TakeAttack(AttackSnapshot attack)
        {
            if (!isActiveAndEnabled || !IsAlive || !attack.IsValid)
                return default;
            DamageResult result = DamageCalculator.Resolve(attack);
            ApplyDamage(result.Amount, result.IsCritical);
            return result;
        }

        private Vector3 GetDamageTextPosition()
        {
            if (healthBar != null && healthBar.TryGetDamageTextAnchor(out Vector3 anchor))
                return anchor;
            BoxCollider2D collider = Hitbox != null ? Hitbox.Collider : null;
            if (collider == null)
                return transform.position;

            // Read the transformed hitbox directly so a monster moved this frame needs no physics sync.
            Matrix4x4 localToWorld = collider.transform.localToWorldMatrix;
            Vector3 center = localToWorld.MultiplyPoint3x4(collider.offset);
            float halfHeight = Mathf.Abs(localToWorld.m10 * collider.size.x * 0.5f) +
                Mathf.Abs(localToWorld.m11 * collider.size.y * 0.5f);
            return new Vector3(center.x, center.y + halfHeight, center.z);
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
            attackInProgress = target != null && target.IsAlive;
            if (attackInProgress)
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
        }

        private void BeginFinishingAttack()
        {
            if (animator == null || !animator.isActiveAndEnabled || !animator.HasState(0, attackStateHash))
                return;

            finishingAttack = true;
            fallbackAttackFinishTime = Mathf.Floor(attackElapsed) + 1f;
            AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
            hasAttackFinishTime = state.shortNameHash == attackStateHash;
            if (hasAttackFinishTime)
                attackFinishTime = Mathf.Floor(state.normalizedTime) + 1f;
        }

        private bool IsFinishingAttack()
        {
            if (animator == null || !animator.isActiveAndEnabled)
                return false;

            animator.speed = attackClipLength * data.AttackSpeed;
            AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
            if (state.shortNameHash == attackStateHash)
            {
                if (!hasAttackFinishTime)
                {
                    hasAttackFinishTime = true;
                    attackFinishTime = Mathf.Floor(state.normalizedTime) + 1f;
                }
                return state.normalizedTime < attackFinishTime;
            }

            // Animator.Play may not have entered the attack state until the next frame.
            if (hasAttackFinishTime)
                return false;
            attackElapsed += Time.deltaTime * data.AttackSpeed;
            return attackElapsed < fallbackAttackFinishTime;
        }

        private void PlayAttackAnimation()
        {
            if (animator == null || !animator.isActiveAndEnabled ||
                !animator.HasState(0, attackStateHash))
                return;
            animator.speed = attackClipLength * data.AttackSpeed;
            animator.Play(attackStateHash, 0, Mathf.Repeat(attackElapsed, 1f));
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
            if (healthBar != null)
                healthBar.Hide();
            DetectedDice = null;
            if (Hitbox != null && Hitbox.Collider != null)
                Hitbox.Collider.enabled = false;
            activeMonsters.Remove(this);
            StartCoroutine(PlayDeath());
        }

        private IEnumerator PlayDeath()
        {
            if (PlayBaseState("Dead"))
                yield return deathAnimationWait;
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
            attackInProgress = false;
            finishingAttack = false;
            hasAttackFinishTime = false;
            waitingForDiceDeath = false;
            if (healthBar != null && gameObject.activeInHierarchy)
                healthBar.Hide();
            RestoreHitColors();
            if (pool != null && !inPool)
                pool.ReturnFromDisable(this);
        }
    }
}
