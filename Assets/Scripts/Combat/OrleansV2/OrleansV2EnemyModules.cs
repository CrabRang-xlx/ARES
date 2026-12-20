#nullable disable

using EpochOfWar.Combat.Modular;
using EpochOfWar.Core;
using UnityEngine;

namespace EpochOfWar.Combat.OrleansV2
{
    /// <summary>
    /// 1) PowderPorter: Scurries in -> kneels & ignites 1.4s fuse telegraph -> chain-blast (radius 2.8u,
    /// deals DEC-005 1 dmg to Hero AND 38 dmg to nearby enemies). Arbalest shot to PowderJar detonates early!
    /// </summary>
    public sealed class PowderPorterModule : IEnemyBehaviorModule
    {
        private readonly ModularEnemyAnimator anim;
        private readonly float aggroRange;
        private bool priming;
        private float primeTimer;
        private bool detonated;

        public string ModuleName => "OrleansV2.PowderPorter";

        public PowderPorterModule(ModularEnemyAnimator animator, float aggro = 15f)
        {
            anim = animator;
            aggroRange = aggro;
        }

        public void Attach(ModularEnemyActor actor) { }
        public void Detach(ModularEnemyActor actor) { }

        public void Tick(ModularEnemyActor actor, float dt)
        {
            if (detonated || !actor.IsAlive)
                return;

            Transform target = actor.PlayerTarget;
            if (!target)
                return;

            float dx = target.position.x - actor.transform.position.x;
            float dy = Mathf.Abs(target.position.y - actor.transform.position.y);
            float dist = Mathf.Abs(dx);
            if (!priming)
            {
                if (dist > aggroRange || dy > 2.2f)
                {
                    anim?.PlayIdle();
                    return;
                }
                if (Mathf.Abs(dx) > 0.35f)
                    actor.Face(dx >= 0f);
                if (dist <= 2.35f)
                {
                    priming = true;
                    primeTimer = 1.40f;
                    actor.BeginTelegraph(1.40f);
                    anim?.PlayAttack(1.40f);
                    EncounterSignalBus.Publish(new EncounterSignal("orleans.fuse_ignite", actor.transform.position, 2.5f, actor.gameObject));
                }
                else if (actor.MoveGroundedHorizontal(2.65f, dx, dt))
                {
                    anim?.PlayWalk();
                }
                else
                {
                    anim?.PlayIdle();
                }
            }
            else
            {
                primeTimer -= dt;
                if (actor.Renderer)
                {
                    float pulse = 0.5f + 0.5f * Mathf.Sin((1.40f - primeTimer) * 24f);
                    actor.Renderer.color = Color.Lerp(Color.white, new Color(1f, 0.78f, 0.48f, 1f), pulse * 0.42f);
                }
                if (primeTimer <= 0f)
                    Detonate(actor, actor.gameObject);
            }
        }

        public void OnSignal(ModularEnemyActor actor, in EncounterSignal signal)
        {
            if (!detonated && signal.Kind == "orleans.explosion" &&
                Vector2.Distance(signal.Position, actor.transform.position) <= signal.Radius + 1.5f)
            {
                Detonate(actor, signal.Sender);
            }
        }

        public bool OnWeakPointTriggered(ModularEnemyActor actor, WeakPointTag tag, MechanismTriggerKind trigger,
            Vector2 hitPoint, Vector2 dir, GameObject instigator)
        {
            if (detonated || tag != WeakPointTag.PowderJar)
                return false;
            // Crossbow shot or explosion triggers immediate chain detonation!
            if (trigger is MechanismTriggerKind.CrossbowShot or MechanismTriggerKind.ExplosionBlast or MechanismTriggerKind.WarhammerSlam)
            {
                Detonate(actor, instigator);
                return true;
            }
            return false;
        }

        private void Detonate(ModularEnemyActor actor, GameObject instigator)
        {
            if (detonated)
                return;
            detonated = true;
            if (actor.Renderer)
                actor.Renderer.color = Color.white;

            Vector2 center = (Vector2)actor.transform.position + new Vector2(0f, 0.9f);
            const float radius = 2.85f;
            WaterShockwaveBus.EmitShockwave(center.x, 5.2f, 0.72f);
            WaterShockwaveBus.RaiseHeavyImpact(0.45f, Vector2.down);

            // DEC-005 strictly 1 damage to Hero if inside blast radius
            if (actor.PlayerTarget && Vector2.Distance(center, actor.PlayerTarget.position) <= radius)
            {
                if (actor.PlayerTarget.TryGetComponent(out IDamageable heroDmg))
                {
                    Vector2 push = ((Vector2)actor.PlayerTarget.position - center).normalized;
                    DamageRules.ApplyHostileDamage(heroDmg, push, 7.5f, actor.gameObject, poiseDamage: 12, hitstopFrames: 3, damage: actor.AttackDamage, attackId: actor.CurrentAttackId);
                }
            }

            // Friendly-fire blast rewards tactical weak-point sniping!
            Collider2D[] hits = Physics2D.OverlapCircleAll(center, radius);
            for (int i = 0; i < hits.Length; i++)
            {
                ModularEnemyActor other = hits[i].GetComponentInParent<ModularEnemyActor>();
                if (!other || other == actor || !other.IsAlive)
                    continue;
                Vector2 dir = ((Vector2)other.transform.position - center).normalized;
                other.ApplyDamage(new DamagePayload(38, 24, dir, 6f, true, 0, 2, instigator ? instigator : actor.gameObject, false));
            }

            Vector2 groundCenter = new Vector2(actor.transform.position.x, actor.transform.position.y);
            EncounterSignalBus.Publish(new EncounterSignal("orleans.explosion", groundCenter, radius, instigator));
            anim?.PlayDeath();
            if (actor.IsAlive)
                actor.ApplyDamage(new DamagePayload(actor.MaxHp + 99, 99, Vector2.up, 0f, true, 0, 1, instigator, false));
        }
    }

    /// <summary>
    /// 2) ChainGrappler: Hangs from overhead bridge/tower iron rail, glides to align above Hero,
    /// telegraphs 0.55s then pendulum-sweeps downward; whiffs leave 1.4s vulnerable crouch.
    /// Shooting ChainAnchor severs the pulley and drops him straight into the Loire (theater.splashdown)!
    /// </summary>
    public sealed class ChainGrapplerModule : IEnemyBehaviorModule
    {
        private readonly ModularEnemyAnimator anim;
        private readonly float minX;
        private readonly float maxX;
        private readonly float aggroRange;
        private float railY;
        private float stateTimer;
        private int state; // 0=Glide, 1=Telegraph, 2=Sweep, 3=Recover, 4=FallingToRiver
        private bool struckThisSwing;

        public string ModuleName => "OrleansV2.ChainGrappler";

        public ChainGrapplerModule(ModularEnemyAnimator animator, float railMinX, float railMaxX, float aggro = 16f)
        {
            anim = animator;
            minX = Mathf.Min(railMinX, railMaxX);
            maxX = Mathf.Max(railMinX, railMaxX);
            aggroRange = aggro;
        }

        public void Attach(ModularEnemyActor actor)
        {
            railY = actor.transform.position.y;
            if (actor.TryGetComponent(out Rigidbody2D rb))
                rb.gravityScale = 0f;
        }

        public void Detach(ModularEnemyActor actor) { }

        public void Tick(ModularEnemyActor actor, float dt)
        {
            if (state == 4)
            {
                Vector3 p = actor.transform.position;
                float step = 11.5f * dt;
                p.y -= step;
                const int walkableMask = (1 << 10) | (1 << 11);
                RaycastHit2D floorHit = Physics2D.Raycast(new Vector2(p.x, p.y + step + 0.25f), Vector2.down, step + 0.55f, walkableMask);
                if (floorHit.collider && floorHit.collider.enabled && p.y <= floorHit.point.y + 0.12f)
                {
                    p.y = floorHit.point.y;
                    actor.transform.position = p;
                    WaterShockwaveBus.RaiseHeavyImpact(0.28f, Vector2.down);
                    anim?.PlayDeath();
                    actor.ApplyDamage(new DamagePayload(actor.MaxHp + 50, 50, Vector2.down, 0f, true, 0, 1, actor.gameObject, false));
                    return;
                }
                actor.transform.position = p;
                if (p.y <= -3.50f)
                {
                    EncounterSignalBus.Publish(new EncounterSignal("theater.splashdown", p, 4f, actor.gameObject));
                    anim?.PlayDeath();
                    actor.MarkCorpseSplashed();
                    actor.ApplyDamage(new DamagePayload(actor.MaxHp + 50, 50, Vector2.down, 0f, true, 0, 1, actor.gameObject, false));
                    if (actor.Renderer)
                        actor.Renderer.enabled = false;
                    actor.gameObject.SetActive(false);
                }
                return;
            }

            Transform target = actor.PlayerTarget;
            if (!target)
                return;

            Vector3 pos = actor.transform.position;
            float dx = target.position.x - pos.x;
            bool targetInVerticalBand = target.position.y >= railY - 2.4f && target.position.y <= railY + 2.2f;
            switch (state)
            {
                case 0: // Glide along overhead rail (trolley stays pixel-locked to railY!)
                    if (Mathf.Abs(dx) > aggroRange || !targetInVerticalBand)
                    {
                        anim?.PlayIdle();
                        return;
                    }
                    if (Mathf.Abs(dx) > 0.35f)
                        actor.Face(dx >= 0f);
                    float nextX = Mathf.Clamp(pos.x + Mathf.Sign(dx) * 3.1f * dt, minX, maxX);
                    bool moved = Mathf.Abs(nextX - pos.x) > 0.001f;
                    pos.x = nextX;
                    pos.y = railY;
                    actor.transform.position = pos;
                    if (moved) anim?.PlayWalk();
                    else anim?.PlayIdle();
                    if (Mathf.Abs(target.position.x - pos.x) <= 2.45f)
                    {
                        state = 1;
                        stateTimer = 0.45f;
                        struckThisSwing = false;
                        actor.BeginTelegraph(0.45f);
                        anim?.PlayAttack();
                    }
                    break;

                case 1: // Backward coil windup (trolley stays locked on railY!)
                    stateTimer -= dt;
                    pos.y = railY;
                    actor.transform.position = pos;
                    if (stateTimer <= 0f)
                    {
                        state = 2;
                        stateTimer = 0.44f;
                    }
                    break;

                case 2: // Forward pendulum boarding-hook whip (stays locked on railY; hook sweep hits standing Hero!)
                    stateTimer -= dt;
                    float sign = actor.FacingRight ? 1f : -1f;
                    pos.x = Mathf.Clamp(pos.x + sign * 1.4f * dt, minX, maxX);
                    pos.y = railY;
                    actor.transform.position = pos;
                    if (!struckThisSwing)
                    {
                        Vector2 hitPos = new Vector2(pos.x + sign * 1.15f, pos.y + 0.15f);
                        if (actor.TryStrikeHero(hitPos, new Vector2(2.8f, 2.7f), new Vector2(sign, 0.25f), 6.2f))
                            struckThisSwing = true;
                    }
                    if (stateTimer <= 0f)
                    {
                        actor.ClearTelegraph();
                        state = 3;
                        stateTimer = struckThisSwing ? 0.90f : 1.35f; // Whiff = generous punish window!
                        anim?.PlayIdle();
                    }
                    break;

                case 3: // Recovery sway on rail
                    stateTimer -= dt;
                    pos.y = railY;
                    actor.transform.position = pos;
                    if (stateTimer <= 0f)
                        state = 0;
                    break;
            }
        }

        public void OnSignal(ModularEnemyActor actor, in EncounterSignal signal) { }

        public bool OnWeakPointTriggered(ModularEnemyActor actor, WeakPointTag tag, MechanismTriggerKind trigger,
            Vector2 hitPoint, Vector2 dir, GameObject instigator)
        {
            if (tag != WeakPointTag.ChainAnchor || state == 4)
                return false;
            if (trigger is MechanismTriggerKind.CrossbowShot or MechanismTriggerKind.WarhammerSlam or MechanismTriggerKind.ExplosionBlast)
            {
                actor.ClearTelegraph();
                state = 4; // Severed chain: play snapped-chain fall animation while plunging into Loire!
                anim?.PlayDeath();
                return true;
            }
            return false;
        }
    }

    /// <summary>
    /// 3) OilCart: Rolling wheeled boiling-oil cauldron. Rolls forward, splashes amber molten oil
    /// after 0.70s telegraph. Weak to Crossbow shot on OilValve OR Warhammer heavy slam (overturns & staggers!).
    /// </summary>
    public sealed class OilCartModule : IEnemyBehaviorModule
    {
        private readonly ModularEnemyAnimator anim;
        private readonly float aggroRange;
        private float attackCooldown = 1.2f;
        private float windupTimer;
        private float followThroughTimer;
        private float overturnRecoverTimer;
        private bool windingUp;
        private bool overturned;

        public string ModuleName => "OrleansV2.OilCart";

        public OilCartModule(ModularEnemyAnimator animator, float aggro = 16f)
        {
            anim = animator;
            aggroRange = aggro;
        }

        public void Attach(ModularEnemyActor actor) { }
        public void Detach(ModularEnemyActor actor) { }

        public void Tick(ModularEnemyActor actor, float dt)
        {
            if (overturned)
            {
                overturnRecoverTimer -= dt;
                if (overturnRecoverTimer <= 0f)
                {
                    overturned = false;
                    attackCooldown = 1.2f;
                    actor.ResetWeakPoint();
                    anim?.PlayIdle();
                }
                return;
            }
            Transform target = actor.PlayerTarget;
            if (!target)
                return;

            float dx = target.position.x - actor.transform.position.x;
            float dy = Mathf.Abs(target.position.y - actor.transform.position.y);
            float dist = Mathf.Abs(dx);
            attackCooldown = Mathf.Max(0f, attackCooldown - dt);

            if (windingUp)
            {
                windupTimer -= dt;
                if (windupTimer <= 0f)
                {
                    windingUp = false;
                    float sign = actor.FacingRight ? 1f : -1f;
                    Vector2 splashCenter = (Vector2)actor.transform.position + new Vector2(sign * 2.1f, 0.85f);
                    actor.TryStrikeHero(splashCenter, new Vector2(2.8f, 1.8f), new Vector2(sign, 0.3f), 7.0f);
                    actor.ClearTelegraph();
                    followThroughTimer = 0.42f;
                    attackCooldown = 2.0f;
                }
                return;
            }

            if (followThroughTimer > 0f)
            {
                followThroughTimer -= dt;
                if (followThroughTimer <= 0f)
                    anim?.PlayIdle();
                return;
            }

            if (dist > aggroRange || dy > 2.2f)
            {
                anim?.PlayIdle();
                return;
            }

            if (Mathf.Abs(dx) > 0.35f)
                actor.Face(dx >= 0f);
            if (dist <= 3.1f && attackCooldown <= 0f)
            {
                windingUp = true;
                windupTimer = 0.52f;
                actor.BeginTelegraph(0.52f);
                anim?.PlayAttack();
            }
            else if (dist > 2.75f && actor.MoveGroundedHorizontal(1.65f, dx, dt))
            {
                anim?.PlayWalk();
            }
            else
            {
                anim?.PlayIdle();
            }
        }

        public void OnSignal(ModularEnemyActor actor, in EncounterSignal signal) { }

        public bool OnWeakPointTriggered(ModularEnemyActor actor, WeakPointTag tag, MechanismTriggerKind trigger,
            Vector2 hitPoint, Vector2 dir, GameObject instigator)
        {
            if (tag != WeakPointTag.OilValve || overturned)
                return false;
            if (trigger is MechanismTriggerKind.CrossbowShot or MechanismTriggerKind.WarhammerSlam or MechanismTriggerKind.ExplosionBlast)
            {
                overturned = true;
                overturnRecoverTimer = 3.2f;
                windingUp = false;
                followThroughTimer = 0f;
                actor.ClearTelegraph();
                // ApplyDamage triggers OnDamaged -> PlayHurt cleanly without doubling stagger duration to 5.8s!
                actor.ApplyDamage(new DamagePayload(28, 30, dir, 4f, true, 0, 2, instigator, false));
                return true;
            }
            return false;
        }
    }

    /// <summary>
    /// 4) BridgeSapper: Low-profile crawling saboteur who scurries to chisel collapsing bridge planks
    /// or delivers low lunging pickaxe thrusts with 0.45s telegraph.
    /// </summary>
    public sealed class BridgeSapperModule : IEnemyBehaviorModule
    {
        private readonly ModularEnemyAnimator anim;
        private readonly float aggroRange;
        private float cooldown;
        private float windup;
        private float lungeTimer;
        private float followThrough;
        private bool winding;
        private bool struckThisLunge;

        public string ModuleName => "OrleansV2.BridgeSapper";

        public BridgeSapperModule(ModularEnemyAnimator animator, float aggro = 15f)
        {
            anim = animator;
            aggroRange = aggro;
        }

        public void Attach(ModularEnemyActor actor) { }
        public void Detach(ModularEnemyActor actor) { }

        public void Tick(ModularEnemyActor actor, float dt)
        {
            Transform target = actor.PlayerTarget;
            if (!target)
                return;

            cooldown = Mathf.Max(0f, cooldown - dt);
            float dx = target.position.x - actor.transform.position.x;
            float dy = Mathf.Abs(target.position.y - actor.transform.position.y);
            float dist = Mathf.Abs(dx);

            if (winding)
            {
                windup -= dt;
                if (windup <= 0f)
                {
                    winding = false;
                    lungeTimer = 0.16f;
                    struckThisLunge = false;
                }
                return;
            }

            if (lungeTimer > 0f)
            {
                lungeTimer -= dt;
                float sign = actor.FacingRight ? 1f : -1f;
                actor.MoveGroundedHorizontal(3.4f, sign, dt, checkLedge: true);
                if (!struckThisLunge)
                {
                    Vector3 p = actor.transform.position;
                    if (actor.TryStrikeHero(new Vector2(p.x + sign * 1.15f, p.y + 0.65f), new Vector2(2.0f, 1.4f), new Vector2(sign, 0.2f), 5.8f))
                        struckThisLunge = true;
                }
                if (lungeTimer <= 0f)
                {
                    actor.ClearTelegraph();
                    followThrough = 0.34f;
                    cooldown = 1.40f;
                }
                return;
            }

            if (followThrough > 0f)
            {
                followThrough -= dt;
                if (followThrough <= 0f)
                    anim?.PlayIdle();
                return;
            }

            if (dist > aggroRange || dy > 2.2f)
            {
                anim?.PlayIdle();
                return;
            }

            if (Mathf.Abs(dx) > 0.35f)
                actor.Face(dx >= 0f);
            if (dist <= 2.30f && cooldown <= 0f)
            {
                winding = true;
                windup = 0.45f;
                actor.BeginTelegraph(0.45f);
                anim?.PlayAttack();
            }
            else if (dist > 2.05f && actor.MoveGroundedHorizontal(1.75f, dx, dt))
            {
                anim?.PlayWalk();
            }
            else
            {
                anim?.PlayIdle();
            }
        }

        public void OnSignal(ModularEnemyActor actor, in EncounterSignal signal) { }
        public bool OnWeakPointTriggered(ModularEnemyActor actor, WeakPointTag tag, MechanismTriggerKind trigger,
            Vector2 hitPoint, Vector2 dir, GameObject instigator) => false;
    }

    /// <summary>
    /// 5) OilGateMaster (Stage-End System Elite): Boiler-Pressure state machine (0..100).
    /// Sweeps molten ladle after 0.65s telegraph; arena Oil Valves spike Boiler Pressure to 100,
    /// triggering a 4.0s Venting Stagger (exposed furnace core!) and firing orleans_gate_breached on defeat!
    /// </summary>
    public sealed class OilGateMasterModule : IEnemyBehaviorModule
    {
        private readonly ModularEnemyAnimator anim;
        private readonly float aggroRange;
        private float boilerPressure = 25f;
        private float ventTimer;
        private float attackCooldown = 1.1f;
        private float windup;
        private float followThrough;
        private bool winding;
        private ModularEnemyActor attachedActor;
        private bool breachedPublished;

        public string ModuleName => "OrleansV2.OilGateMaster";
        public float PressureNormalized => Mathf.Clamp01(boilerPressure / 100f);
        public bool IsVenting => ventTimer > 0f;

        public OilGateMasterModule(ModularEnemyAnimator animator, float aggro = 22f)
        {
            anim = animator;
            aggroRange = aggro;
        }

        public void Attach(ModularEnemyActor actor)
        {
            attachedActor = actor;
            CombatEventBus.OnHeroRespawned += OnHeroRespawned;
            actor.Killed += () =>
            {
                if (breachedPublished)
                    return;
                breachedPublished = true;
                EncounterSignalBus.Publish(new EncounterSignal("theater.milestone", actor.transform.position, 0f, actor.gameObject, "orleans_gate_breached"));
            };
        }

        public void Detach(ModularEnemyActor actor)
        {
            CombatEventBus.OnHeroRespawned -= OnHeroRespawned;
            if (!breachedPublished && !actor.IsAlive)
            {
                breachedPublished = true;
                EncounterSignalBus.Publish(new EncounterSignal("theater.milestone", actor.transform.position, 0f, actor.gameObject, "orleans_gate_breached"));
            }
        }

        private void OnHeroRespawned(string checkpointId, Vector3 pos)
        {
            if (!attachedActor || !attachedActor.IsAlive)
                return;
            boilerPressure = 25f;
            ventTimer = 0f;
            winding = false;
            followThrough = 0f;
            attachedActor.ClearTelegraph();
            attachedActor.ResetWeakPoint();
            anim?.PlayIdle(force: true);
        }

        public void Tick(ModularEnemyActor actor, float dt)
        {
            if (!actor.IsAlive)
            {
                if (!breachedPublished)
                {
                    breachedPublished = true;
                    anim?.PlayDeath();
                    EncounterSignalBus.Publish(new EncounterSignal("theater.milestone", actor.transform.position, 0f, actor.gameObject, "orleans_gate_breached"));
                }
                return;
            }

            if (ventTimer > 0f)
            {
                ventTimer -= dt;
                boilerPressure = Mathf.Max(0f, (ventTimer / 4.0f) * 100f);
                if (ventTimer <= 0f)
                {
                    actor.ResetWeakPoint();
                    anim?.EndVent();
                }
                return;
            }

            Transform target = actor.PlayerTarget;
            if (!target)
                return;

            float dx = target.position.x - actor.transform.position.x;
            float dist = Mathf.Abs(dx);
            attackCooldown = Mathf.Max(0f, attackCooldown - dt);

            if (winding)
            {
                windup -= dt;
                if (windup <= 0f)
                {
                    winding = false;
                    float sign = actor.FacingRight ? 1f : -1f;
                    Vector2 strikePos = (Vector2)actor.transform.position + new Vector2(sign * 2.3f, 1.3f);
                    actor.TryStrikeHero(strikePos, new Vector2(3.4f, 2.4f), new Vector2(sign, 0.35f), 8.0f);
                    WaterShockwaveBus.RaiseHeavyImpact(0.32f, Vector2.down);
                    actor.ClearTelegraph();
                    boilerPressure = Mathf.Min(100f, boilerPressure + 18f);
                    attackCooldown = 1.45f;
                    if (boilerPressure >= 100f)
                        TriggerOverpressureVent(actor);
                    else
                        followThrough = 0.62f;
                }
                return;
            }

            if (followThrough > 0f)
            {
                followThrough -= dt;
                if (followThrough <= 0f)
                    anim?.PlayIdle();
                return;
            }

            if (dist > aggroRange)
            {
                anim?.PlayIdle();
                return;
            }

            if (Mathf.Abs(dx) > 0.35f)
                actor.Face(dx >= 0f);
            if (dist <= 3.45f && attackCooldown <= 0f)
            {
                winding = true;
                windup = 0.58f;
                actor.BeginTelegraph(0.58f);
                anim?.PlayAttack();
            }
            else if (dist > 2.95f && actor.MoveGroundedHorizontal(2.10f, dx, dt))
            {
                anim?.PlayWalk();
            }
            else
            {
                anim?.PlayIdle();
            }
        }

        public void OnSignal(ModularEnemyActor actor, in EncounterSignal signal)
        {
            if (signal.Kind == "orleans.oil_valve_divert" && actor.IsAlive &&
                Vector2.Distance(signal.Position, actor.transform.position) <= Mathf.Max(22f, signal.Radius))
            {
                boilerPressure = Mathf.Min(100f, boilerPressure + 55f);
                if (boilerPressure >= 100f)
                    TriggerOverpressureVent(actor);
            }
        }

        public bool OnWeakPointTriggered(ModularEnemyActor actor, WeakPointTag tag, MechanismTriggerKind trigger,
            Vector2 hitPoint, Vector2 dir, GameObject instigator)
        {
            if (tag != WeakPointTag.FurnaceCore)
                return false;
            boilerPressure = Mathf.Min(100f, boilerPressure + 40f);
            int coreDmg = IsVenting ? 34 : 20;
            actor.ApplyDamage(new DamagePayload(coreDmg, 28, dir, 3f, true, 6, 3, instigator, true));
            if (actor.IsAlive && boilerPressure >= 100f && !IsVenting)
                TriggerOverpressureVent(actor);
            return true;
        }

        private void TriggerOverpressureVent(ModularEnemyActor actor)
        {
            winding = false;
            followThrough = 0f;
            actor.ClearTelegraph();
            ventTimer = 4.0f;
            actor.ApplyStagger(0.45f);
            WaterShockwaveBus.EmitShockwave(actor.transform.position.x, 6.0f, 0.78f);
            anim?.PlayVent();
        }
    }
}
