#nullable disable

using System;
using EpochOfWar.Core;
using EpochOfWar.Player;
using UnityEngine;

namespace EpochOfWar.Combat
{
    public enum EnemyAiState
    {
        Idle,
        Patrol,
        Chase,
        Windup,
        Attack,
        Recover,
        Staggered,
        Dead
    }

    [DisallowMultipleComponent]
    public sealed class EnemyUnitController : MonoBehaviour, IDamageable
    {
        private const float PixelsPerUnit = 16f;
        private const int DevPhaseAttackDamage = 1;

        [SerializeField] private string enemyId = "enm_e1_sel_tower_shield";
        [SerializeField] private bool facingRight = true;
        [SerializeField] private Transform playerTarget;
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private AudioSource guardAudioSource;
        [SerializeField] private AudioClip guardRecoilClip;
        [SerializeField] private Color windupTint = new Color(1f, 0.66f, 0.42f);

        private readonly Collider2D[] playerHits = new Collider2D[16];
        private GameDataLoader database;
        private EnemyData data;
        private EnemyCombatRules rules;
        private Rigidbody2D body;
        private bool initiallySimulated;
        private Collider2D[] colliders;
        private bool[] initiallyEnabled;
        private Collider2D mainCollider;
        private MaterialPropertyBlock spriteProperties;
        private int hitFlashId;
        private Color normalTint;
        private ContactFilter2D playerFilter;
        private int groundMask;
        private int currentHp;
        private int currentPoise;
        private float spawnX;
        private bool patrolRight;
        private double stateEndsAt;
        private double recoilEndsAt;
        private double flashEndsAt;
        private bool flashing;

        public string EnemyId => enemyId;
        public EnemyAiState CurrentState { get; private set; }
        public bool FacingRight => facingRight;
        public int CurrentHp { get { EnsureInitialized(); return currentHp; } }
        public int CurrentPoise { get { EnsureInitialized(); return currentPoise; } }
        public int MaxHp { get { EnsureInitialized(); return data.maxHp; } }
        public int AttackDamage { get { EnsureInitialized(); return data.attackDamage; } }
        public bool IsAlive => CurrentHp > 0;

        private void Awake() => EnsureInitialized();

        private void Start()
        {
            if (!playerTarget)
            {
                var hero = FindAnyObjectByType<HeroVitalsAndFervor>();
                if (hero)
                    SetTarget(hero.transform);
            }
        }

        private void EnsureInitialized()
        {
            if (data == null)
                Initialize(enemyId);
        }

        public void Initialize(string enemyId)
        {
            database ??= GameDataLoader.LoadAll();
            EnemyData enemy = database.GetEnemy(enemyId);
            if (enemy == null)
                throw new ArgumentException($"Unknown enemy ID '{enemyId}'.", nameof(enemyId));
            if (enemy.attackDamage != DevPhaseAttackDamage)
                throw new InvalidOperationException($"Enemy '{enemyId}' violates the development attack damage lock.");

            if (colliders == null)
            {
                body = GetComponent<Rigidbody2D>();
                initiallySimulated = body && body.simulated;
                colliders = GetComponentsInChildren<Collider2D>(true);
                initiallyEnabled = new bool[colliders.Length];
                for (int i = 0; i < colliders.Length; i++)
                {
                    initiallyEnabled[i] = colliders[i].enabled;
                    if (!mainCollider && !colliders[i].isTrigger)
                        mainCollider = colliders[i];
                }

                if (!spriteRenderer)
                    spriteRenderer = GetComponentInChildren<SpriteRenderer>();
                if (spriteRenderer)
                    normalTint = spriteRenderer.color;
                spriteProperties = new MaterialPropertyBlock();
                hitFlashId = Shader.PropertyToID("_HitFlash");
                playerFilter = new ContactFilter2D { useTriggers = true };
                playerFilter.SetLayerMask(LayerMask.GetMask("Player"));
                groundMask = LayerMask.GetMask("Ground", "OneWayPlatform");
            }

            this.enemyId = enemyId;
            rules = database.Enemies.combatRules;
            data = enemy;
            currentHp = data.maxHp;
            currentPoise = data.poise;
            spawnX = transform.position.x;
            patrolRight = facingRight;
            recoilEndsAt = 0d;
            if (body)
                body.simulated = initiallySimulated;
            SetHorizontalSpeed(0f);
            SetHitFlash(false);
            SetFacing(facingRight);
            EnterState(EnemyAiState.Idle, Time.timeAsDouble);
            for (int i = 0; i < colliders.Length; i++)
            {
                if (colliders[i])
                    colliders[i].enabled = initiallyEnabled[i];
            }
        }

        public void SetTarget(Transform target) => playerTarget = target;

        private void FixedUpdate()
        {
            if (!IsAlive)
                return;

            double now = Time.timeAsDouble;
            switch (CurrentState)
            {
                case EnemyAiState.Windup:
                    if (now >= stateEndsAt)
                        EnterState(EnemyAiState.Attack, now);
                    return;
                case EnemyAiState.Attack:
                    AttackPlayer();
                    EnterState(EnemyAiState.Recover, now, rules.recoverSeconds);
                    return;
                case EnemyAiState.Recover:
                    if (now < stateEndsAt)
                        return;
                    break;
                case EnemyAiState.Staggered:
                    if (now < stateEndsAt)
                        return;
                    currentPoise = data.poise;
                    break;
            }

            if (now < recoilEndsAt)
                return;

            if (playerTarget)
            {
                Vector2 offset = playerTarget.position - transform.position;
                if (offset.sqrMagnitude <= rules.aggroRange * rules.aggroRange)
                {
                    Chase(offset, now);
                    return;
                }
            }

            Patrol(now);
        }

        private void Update()
        {
            if (flashing && Time.timeAsDouble >= flashEndsAt)
                SetHitFlash(false);
        }

        private void OnDisable()
        {
            if (flashing)
                SetHitFlash(false);
        }

        private void Patrol(double now)
        {
            if (rules.patrolRadius <= 0f)
            {
                EnterState(EnemyAiState.Idle, now);
                SetHorizontalSpeed(0f);
                return;
            }

            EnterState(EnemyAiState.Patrol, now);
            float offset = transform.position.x - spawnX;
            if (offset >= rules.patrolRadius)
                patrolRight = false;
            else if (offset <= -rules.patrolRadius)
                patrolRight = true;

            if (!TryMove(patrolRight))
                patrolRight = !patrolRight;
        }

        private void Chase(Vector2 offset, double now)
        {
            EnterState(EnemyAiState.Chase, now);
            if (offset.x != 0f)
                SetFacing(offset.x > 0f);

            if (Mathf.Abs(offset.x) <= rules.attackRange)
            {
                SetHorizontalSpeed(0f);
                if (Mathf.Abs(offset.y) <= BodyBounds.size.y)
                    EnterState(EnemyAiState.Windup, now, rules.windupSeconds);
                return;
            }

            TryMove(facingRight);
        }

        private Bounds BodyBounds => mainCollider ? mainCollider.bounds : new Bounds(transform.position, Vector3.one);

        private bool TryMove(bool right)
        {
            SetFacing(right);
            float speed = data.moveSpeedPx / PixelsPerUnit;
            float sign = right ? 1f : -1f;
            Bounds bounds = BodyBounds;
            // Probe one pixel beyond the leading edge and the next physics step.
            float pixel = 1f / PixelsPerUnit;
            Vector2 probe = new Vector2(bounds.center.x + sign * (bounds.extents.x + speed * Time.fixedDeltaTime + pixel),
                bounds.min.y + pixel);
            bool groundAhead = Physics2D.Raycast(probe, Vector2.down, 2f * pixel, groundMask).collider;
            SetHorizontalSpeed(groundAhead ? sign * speed : 0f);
            return groundAhead;
        }

        private void SetHorizontalSpeed(float speed)
        {
            if (body)
            {
                Vector2 velocity = body.linearVelocity;
                velocity.x = speed;
                body.linearVelocity = velocity;
            }
            else if (speed != 0f)
            {
                transform.position += Vector3.right * (speed * Time.fixedDeltaTime);
            }
        }

        private void SetFacing(bool right)
        {
            facingRight = right;
            if (spriteRenderer)
                spriteRenderer.flipX = !right;
        }

        private void EnterState(EnemyAiState state, double now, float duration = 0f)
        {
            if (spriteRenderer && CurrentState != state)
            {
                if (state == EnemyAiState.Windup)
                    spriteRenderer.color = normalTint * windupTint;
                else if (CurrentState == EnemyAiState.Windup)
                    spriteRenderer.color = normalTint;
            }

            CurrentState = state;
            stateEndsAt = now + duration;
        }

        private void AttackPlayer()
        {
            Vector2 direction = facingRight ? Vector2.right : Vector2.left;
            Bounds bounds = BodyBounds;
            Vector2 center = (Vector2)bounds.center + direction * rules.attackRange * 0.5f;
            var size = new Vector2(rules.attackRange, bounds.size.y);
            int count = Physics2D.OverlapBox(center, size, 0f, playerFilter, playerHits);
            var payload = new DamagePayload(data.attackDamage, 0, direction, rules.knockbackImpulse,
                false, 0, 0, gameObject, false);
            for (int i = 0; i < count; i++)
            {
                IDamageable target = playerHits[i].GetComponentInParent<IDamageable>();
                if (target != null && target.IsAlive)
                {
                    target.ApplyDamage(payload);
                    return;
                }
            }
        }

        public DamageResult ApplyDamage(in DamagePayload payload)
        {
            if (!IsAlive || payload.Amount <= 0)
                return default;

            float relativeDirection = payload.Direction.x * (facingRight ? 1f : -1f);
            double now = Time.timeAsDouble;
            if (data.frontShielded && relativeDirection < 0f && !payload.GuardBreak)
            {
                RecoilFromShield(now);
                return new DamageResult(false, true, false, false, false, 0);
            }

            bool guardBroken = data.frontShielded && (payload.GuardBreak || relativeDirection > 0f);
            int damage = Mathf.Min(currentHp, payload.Amount);
            currentHp -= damage;
            currentPoise -= Mathf.Clamp(payload.PoiseDamage, 0, currentPoise);
            bool killed = currentHp == 0;
            bool staggered = !killed && currentPoise <= 0;
            flashEndsAt = now + rules.hitFlashSeconds;
            SetHitFlash(true);
            if (killed)
            {
                Die(payload);
            }
            else
            {
                if (staggered && CurrentState != EnemyAiState.Staggered)
                {
                    SetHorizontalSpeed(0f);
                    EnterState(EnemyAiState.Staggered, now, rules.staggerSeconds);
                }

                if (body && payload.KnockbackImpulse > 0f)
                {
                    recoilEndsAt = now + rules.hurtRecoilSeconds;
                    body.AddForce(payload.Direction.normalized * payload.KnockbackImpulse, ForceMode2D.Impulse);
                }
            }

            return new DamageResult(true, false, guardBroken, staggered, killed, damage);
        }

        private void RecoilFromShield(double now)
        {
            if (CurrentState != EnemyAiState.Staggered)
            {
                SetHorizontalSpeed(0f);
                double existingRecovery = CurrentState == EnemyAiState.Recover ? stateEndsAt : now;
                EnterState(EnemyAiState.Recover, now, rules.guardRecoilSeconds);
                stateEndsAt = Math.Max(stateEndsAt, existingRecovery);
            }

            if (guardAudioSource && guardRecoilClip)
                guardAudioSource.PlayOneShot(guardRecoilClip);
        }

        private void Die(in DamagePayload payload)
        {
            EnterState(EnemyAiState.Dead, Time.timeAsDouble);
            if (body)
            {
                body.linearVelocity = Vector2.zero;
                body.angularVelocity = 0f;
                body.simulated = false;
            }
            foreach (Collider2D damageCollider in colliders)
            {
                if (damageCollider)
                    damageCollider.enabled = false;
            }

            if (payload.IsPlayerAttack && payload.Source &&
                payload.Source.GetComponentInParent<HeroVitalsAndFervor>() is HeroVitalsAndFervor hero)
                hero.Gold += data.goldFirstClear;
            CombatEventBus.RaiseEnemyKilled(enemyId, data.isElite, data.goldFirstClear);
        }

        private void SetHitFlash(bool active)
        {
            flashing = active;
            if (!spriteRenderer)
                return;

            spriteRenderer.GetPropertyBlock(spriteProperties);
            spriteProperties.SetFloat(hitFlashId, active ? 1f : 0f);
            spriteRenderer.SetPropertyBlock(spriteProperties);
        }
    }
}
