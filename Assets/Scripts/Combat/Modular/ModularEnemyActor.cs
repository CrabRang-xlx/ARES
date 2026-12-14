#nullable disable

using System;
using System.Collections.Generic;
using EpochOfWar.Core;
using EpochOfWar.Player;
using UnityEngine;

namespace EpochOfWar.Combat.Modular
{
    public enum EnemyMotorKind
    {
        Walk,
        Crawl,
        ClimbWall,
        PendulumRail,
        RollCart,
        CanopyAnchor,
        Stationary
    }

    public interface IEnemyBehaviorModule
    {
        string ModuleName { get; }
        void Attach(ModularEnemyActor actor);
        void Tick(ModularEnemyActor actor, float dt);
        void OnSignal(ModularEnemyActor actor, in EncounterSignal signal);
        bool OnWeakPointTriggered(ModularEnemyActor actor, WeakPointTag tag, MechanismTriggerKind trigger, Vector2 hitPoint, Vector2 dir, GameObject instigator);
        void Detach(ModularEnemyActor actor);
    }

    /// <summary>
    /// Reusable, data-composable Era 2+ enemy host replacing hardcoded 4-move templates.
    /// Enforces DEC-005 (all damage to hero routes through DamageRules.ApplyHostileDamage == 1),
    /// guarantees Telegraph-before-Hitbox discipline, and supports weak-point tags & encounter signals.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ModularEnemyActor : MonoBehaviour, IDamageable, INavalVolleyTarget, IWeakPointTarget
    {
        [SerializeField] private string enemyId = "enm_e2_modular";
        [SerializeField] private EnemyMotorKind motorKind = EnemyMotorKind.Walk;
        [SerializeField] private int maxHp = 60;
        [SerializeField] private int goldReward = 18;
        [SerializeField] private bool isElite;
        [SerializeField] private bool directionalFrontShield;
        [SerializeField] private WeakPointTag weakPointTag = WeakPointTag.None;
        [SerializeField] private Transform playerTarget;
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private float telegraphMinSec = 0.40f;

        private readonly List<IEnemyBehaviorModule> modules = new List<IEnemyBehaviorModule>(6);
        private BoxCollider2D bodyCollider;

        /// <summary>Raised after a hit lands (not raised for frontal shield blocks).</summary>
        public event Action<DamageResult> Damaged;
        /// <summary>Raised once when HP reaches zero.</summary>
        public event Action Killed;
        private HeroVitalsAndFervor cachedHero;
        private int currentHp;
        private bool facingRight = true;
        private float staggerRemaining;
        private float hurtFlashRemaining;
        private float telegraphStartedAt = float.NegativeInfinity;
        private float telegraphElapsed;
        private float telegraphDuration;
        private bool telegraphActive;
        private bool weakPointConsumed;

        public string EnemyId => enemyId;
        public EnemyMotorKind MotorKind => motorKind;
        public int CurrentHp => currentHp;
        public int MaxHp => Mathf.Max(1, maxHp);
        public bool IsAlive => currentHp > 0;
        public bool IsElite => isElite;
        public bool FacingRight => facingRight;
        public bool IsStaggered => staggerRemaining > 0f;
        public bool IsTelegraphReady => telegraphActive &&
            (telegraphElapsed + 0.001f >= Mathf.Max(telegraphMinSec, telegraphDuration) ||
             (Time.time - telegraphStartedAt + 0.001f) >= Mathf.Max(telegraphMinSec, telegraphDuration));
        public Transform PlayerTarget => playerTarget;
        public SpriteRenderer Renderer => spriteRenderer;
        public Bounds BodyBounds => bodyCollider ? bodyCollider.bounds : new Bounds(transform.position + Vector3.up, new Vector3(1.2f, 2.0f, 0.2f));
        public WeakPointTag Tag => weakPointTag;
        public bool IsWeakPointActive => IsAlive && weakPointTag != WeakPointTag.None && !weakPointConsumed;
        public int ModuleCount => modules.Count;

        public void Configure(string id, EnemyMotorKind motor, int hp, int reward, bool elite,
            WeakPointTag weakPoint = WeakPointTag.None, bool frontShield = false, Transform target = null)
        {
            enemyId = id;
            motorKind = motor;
            maxHp = Mathf.Max(1, hp);
            currentHp = maxHp;
            goldReward = Mathf.Max(0, reward);
            isElite = elite;
            weakPointTag = weakPoint;
            directionalFrontShield = frontShield;
            weakPointConsumed = false;
            if (target)
                playerTarget = target;
        }

        public void AddModule(IEnemyBehaviorModule module)
        {
            if (module == null || modules.Contains(module))
                return;
            modules.Add(module);
            module.Attach(this);
        }

        public void ClearModules()
        {
            for (int i = 0; i < modules.Count; i++)
                modules[i].Detach(this);
            modules.Clear();
        }

        private void Awake()
        {
            currentHp = Mathf.Max(1, maxHp);
            bodyCollider = GetComponent<BoxCollider2D>();
            if (!spriteRenderer)
                spriteRenderer = GetComponent<SpriteRenderer>() ?? GetComponentInChildren<SpriteRenderer>();
        }

        private void OnEnable()
        {
            EncounterSignalBus.OnSignalPublished += HandleEncounterSignal;
        }

        private void OnDisable()
        {
            EncounterSignalBus.OnSignalPublished -= HandleEncounterSignal;
        }

        private void OnDestroy()
        {
            ClearModules();
        }

        private void Update()
        {
            StepTick(Time.deltaTime);
        }

        public void StepTick(float dt)
        {
            if (!IsAlive || dt <= 0f)
                return;

            if (hurtFlashRemaining > 0f)
                hurtFlashRemaining = Mathf.Max(0f, hurtFlashRemaining - dt);
            if (staggerRemaining > 0f)
                staggerRemaining = Mathf.Max(0f, staggerRemaining - dt);
            if (telegraphActive)
                telegraphElapsed += dt;

            if (spriteRenderer)
                spriteRenderer.color = hurtFlashRemaining > 0f ? new Color(1f, 0.52f, 0.46f, 1f) : Color.white;

            if (IsStaggered)
                return;

            for (int i = 0; i < modules.Count; i++)
                modules[i].Tick(this, dt);
        }

        public void Face(bool right)
        {
            facingRight = right;
            if (spriteRenderer)
                spriteRenderer.flipX = !right;
        }

        public void BeginTelegraph(float durationSec)
        {
            telegraphStartedAt = Time.time;
            telegraphElapsed = 0f;
            telegraphDuration = Mathf.Max(telegraphMinSec, durationSec);
            telegraphActive = true;
        }

        public void ClearTelegraph()
        {
            telegraphActive = false;
            telegraphStartedAt = float.NegativeInfinity;
            telegraphElapsed = 0f;
            telegraphDuration = 0f;
        }

        public void ApplyStagger(float seconds)
        {
            ClearTelegraph();
            staggerRemaining = Mathf.Max(staggerRemaining, Mathf.Max(0.1f, seconds));
        }

        /// <summary>
        /// Enforces Telegraph-before-Hitbox and DEC-005 (damage == 1) on every modular enemy strike!
        /// Returns false if called without a completed telegraph (preventing unfair un-telegraphed hits).
        /// </summary>
        public bool TryStrikeHero(Vector2 worldCenter, Vector2 boxSize, Vector2 knockbackDir, float knockbackImpulse = 6.5f)
        {
            if (!IsAlive || !IsTelegraphReady)
                return false;

            HeroVitalsAndFervor hero = ResolveHero();
            if (!hero || !hero.IsAlive)
                return false;

            Collider2D heroCol = hero.GetComponent<Collider2D>();
            Bounds hb = heroCol ? heroCol.bounds : new Bounds(hero.transform.position + Vector3.up, new Vector3(0.9f, 2.1f, 0.2f));
            var strikeBounds = new Bounds(worldCenter, new Vector3(boxSize.x, boxSize.y, 1f));
            if (!strikeBounds.Intersects(hb))
                return false;

            DamageRules.ApplyHostileDamage(hero, knockbackDir, knockbackImpulse, gameObject);
            return true;
        }

        public DamageResult ApplyDamage(in DamagePayload payload)
        {
            if (!IsAlive)
                return default;

            // Directional shield (NO percentage damage reduction!): blocks frontal non-guard-breaking hits only.
            if (directionalFrontShield && !IsStaggered && !payload.GuardBreak && payload.Direction.sqrMagnitude > 0.001f)
            {
                bool hitFromFront = (facingRight && payload.Direction.x < -0.1f) || (!facingRight && payload.Direction.x > 0.1f);
                if (hitFromFront)
                    return new DamageResult(false, true, false, false, false, 0);
            }

            bool brokeGuard = directionalFrontShield && payload.GuardBreak;
            if (brokeGuard)
                ApplyStagger(1.35f);

            int applied = Mathf.Max(1, payload.Amount);
            currentHp = Mathf.Max(0, currentHp - applied);
            hurtFlashRemaining = 0.12f;

            bool killed = currentHp <= 0;
            if (killed)
            {
                ClearTelegraph();
                if (bodyCollider)
                    bodyCollider.enabled = false;
                // Keep the corpse resting on the deck: with its collider gone a dynamic body would drop through the bridge.
                if (TryGetComponent(out Rigidbody2D body))
                {
                    body.linearVelocity = Vector2.zero;
                    body.bodyType = RigidbodyType2D.Kinematic;
                }
                CombatEventBus.RaiseEnemyKilled(enemyId, isElite, goldReward);
            }
            var result = new DamageResult(true, false, brokeGuard, brokeGuard, killed, applied);
            Damaged?.Invoke(result);
            if (killed)
                Killed?.Invoke();
            return result;
        }

        public bool OnWeakPointTriggered(MechanismTriggerKind trigger, Vector2 hitPoint, Vector2 direction, GameObject instigator)
        {
            if (!IsWeakPointActive)
                return false;

            bool handled = false;
            for (int i = 0; i < modules.Count; i++)
            {
                if (modules[i].OnWeakPointTriggered(this, weakPointTag, trigger, hitPoint, direction, instigator))
                    handled = true;
            }
            if (handled)
                weakPointConsumed = true;
            return handled;
        }

        public void ReceiveSignal(in EncounterSignal signal)
        {
            if (!IsAlive)
                return;
            for (int i = 0; i < modules.Count; i++)
                modules[i].OnSignal(this, signal);
        }

        private void HandleEncounterSignal(EncounterSignal signal) => ReceiveSignal(signal);

        private HeroVitalsAndFervor ResolveHero()
        {
            if (cachedHero && cachedHero.gameObject)
                return cachedHero;
            if (playerTarget && playerTarget.TryGetComponent(out HeroVitalsAndFervor v))
            {
                cachedHero = v;
                return cachedHero;
            }
            cachedHero = FindAnyObjectByType<HeroVitalsAndFervor>();
            if (cachedHero && !playerTarget)
                playerTarget = cachedHero.transform;
            return cachedHero;
        }
    }
}
