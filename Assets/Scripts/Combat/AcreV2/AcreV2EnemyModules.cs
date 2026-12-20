#nullable disable

using EpochOfWar.Combat.Modular;
using EpochOfWar.Combat.OrleansV2;
using EpochOfWar.Core;
using UnityEngine;

namespace EpochOfWar.Combat.AcreV2
{
    public enum AcreV2EnemyArchetype
    {
        CliffAssassin,
        BarrelRoller,
        FireCage,
        SiphonCrew,
        ChainWarden
    }

    /// <summary>
    /// 1) CliffAssassin (1191 Levantine wall-climber): clings to limestone wall anchor, telegraphs 0.60s,
    /// dives onto standing Hero (2.8x3.4 hitbox, damage == 1), recovers 1.20s, climbs back.
    /// Crossbow shot to ChainAnchor severs hold and drops corpse to sea (-2.35u).
    /// </summary>
    public sealed class AcreAssassinModule : IEnemyBehaviorModule
    {
        private readonly ModularEnemyAnimator anim;
        private readonly AcreV2RulesData rules;
        private readonly float aggroRange;
        private Vector3 anchorPos;
        private Vector3 diveTarget;
        private int state; // 0=Clung, 1=Warn, 2=Dive, 3=Recover, 4=ClimbBack, 5=Severed
        private float stateTimer;
        private float followThrough;
        private bool struckThisDive;

        public string ModuleName => "AcreV2.CliffAssassin";
        public int State => state;

        public AcreAssassinModule(ModularEnemyAnimator animator, float aggro = 15f)
        {
            anim = animator;
            rules = AcreV2RulesData.Load();
            aggroRange = aggro;
        }

        public void Attach(ModularEnemyActor actor)
        {
            anchorPos = actor.transform.position;
            actor.SinkWorldY = rules.sinkWorldY;
            if (actor.TryGetComponent(out Rigidbody2D rb))
                rb.gravityScale = 0f;
        }

        public void Detach(ModularEnemyActor actor) { }

        public void Tick(ModularEnemyActor actor, float dt)
        {
            if (!actor.IsAlive)
                return;
            if (followThrough > 0f)
                followThrough = Mathf.Max(0f, followThrough - dt);

            if (state == 5)
            {
                Vector3 p = actor.transform.position;
                float step = 12f * dt;
                p.y -= step;
                // Stop cleanly on solid stone decks instead of ghosting through castle floors!
                const int walkableMask = (1 << 10) | (1 << 11);
                RaycastHit2D floorHit = Physics2D.Raycast(new Vector2(p.x, p.y + step + 0.25f), Vector2.down, step + 0.55f, walkableMask);
                if (floorHit.collider && floorHit.collider.enabled && p.y <= floorHit.point.y + 0.12f)
                {
                    p.y = floorHit.point.y;
                    actor.transform.position = p;
                    WaterShockwaveBus.RaiseHeavyImpact(0.30f, Vector2.down);
                    anim?.PlayDeath();
                    actor.ApplyDamage(new DamagePayload(actor.MaxHp + 99, 99, Vector2.down, 0f, true, 0, 1, actor.gameObject, false));
                    return;
                }
                actor.transform.position = p;
                if (p.y <= rules.sinkWorldY)
                {
                    WaterShockwaveBus.EmitShockwave(p.x, 4.4f, 0.55f);
                    EncounterSignalBus.Publish(new EncounterSignal("theater.splashdown", p, 4f, actor.gameObject));
                    anim?.PlayDeath();
                    actor.MarkCorpseSplashed();
                    actor.ApplyDamage(new DamagePayload(actor.MaxHp + 99, 99, Vector2.down, 0f, true, 0, 1, actor.gameObject, false));
                    if (actor.Renderer)
                        actor.Renderer.enabled = false;
                    actor.gameObject.SetActive(false);
                }
                return;
            }

            Transform target = actor.PlayerTarget;
            if (!target)
                return;

            float dx = target.position.x - actor.transform.position.x;
            float dist = Vector2.Distance(target.position, actor.transform.position);

            switch (state)
            {
                case 0: // Clung
                    if (Mathf.Abs(dx) > 0.25f)
                        actor.Face(dx >= 0f);
                    if (followThrough <= 0f)
                        anim?.PlayIdle();
                    if (dist <= aggroRange && Mathf.Abs(dx) <= 7.5f)
                    {
                        state = 1;
                        stateTimer = rules.assassinWarnSec;
                        diveTarget = new Vector3(target.position.x, target.position.y, actor.transform.position.z);
                        struckThisDive = false;
                        actor.BeginTelegraph(rules.assassinWarnSec);
                        followThrough = Mathf.Max(rules.assassinWarnSec + 0.42f, anim ? anim.PlayAttack(rules.assassinWarnSec + 0.42f) : 1.02f);
                    }
                    break;
                case 1: // Warn
                    stateTimer -= dt;
                    if (stateTimer <= 0f && actor.IsTelegraphReady)
                    {
                        state = 2;
                        stateTimer = 0.42f;
                    }
                    break;
                case 2: // Dive
                    actor.transform.position = Vector3.MoveTowards(actor.transform.position, diveTarget, 14f * dt);
                    if (!struckThisDive)
                    {
                        Vector2 hitCenter = new Vector2(actor.transform.position.x, actor.transform.position.y + 1.15f);
                        if (actor.TryStrikeHero(hitCenter, new Vector2(2.8f, 3.4f), new Vector2(dx >= 0f ? 1f : -1f, 0.2f), 6.2f))
                            struckThisDive = true;
                    }
                    stateTimer -= dt;
                    if (stateTimer <= 0f || Vector2.Distance(actor.transform.position, diveTarget) <= 0.35f)
                    {
                        actor.ClearTelegraph();
                        state = 3;
                        stateTimer = rules.assassinRecoverSec;
                    }
                    break;
                case 3: // Recover
                    if (followThrough <= 0f)
                        anim?.PlayIdle();
                    stateTimer -= dt;
                    if (stateTimer <= 0f)
                    {
                        state = 4;
                        stateTimer = 1.10f;
                    }
                    break;
                case 4: // ClimbBack
                    actor.transform.position = Vector3.MoveTowards(actor.transform.position, anchorPos, 8.5f * dt);
                    anim?.PlayWalk();
                    stateTimer -= dt;
                    if (stateTimer <= 0f || Vector2.Distance(actor.transform.position, anchorPos) <= 0.2f)
                    {
                        actor.transform.position = anchorPos;
                        state = 0;
                    }
                    break;
            }
        }

        public void OnSignal(ModularEnemyActor actor, in EncounterSignal signal) { }

        public bool OnWeakPointTriggered(ModularEnemyActor actor, WeakPointTag tag, MechanismTriggerKind trigger,
            Vector2 hitPoint, Vector2 dir, GameObject instigator)
        {
            if (state == 5 || tag != WeakPointTag.ChainAnchor)
                return false;
            if (trigger is MechanismTriggerKind.CrossbowShot or MechanismTriggerKind.WarhammerSlam or MechanismTriggerKind.ExplosionBlast)
            {
                state = 5;
                actor.ClearTelegraph();
                anim?.PlayDeath();
                actor.transform.position += new Vector3(actor.FacingRight ? -0.55f : 0.55f, 0f, 0f);
                return true;
            }
            return false;
        }
    }

    /// <summary>
    /// 2) BarrelRoller (1191 flaming tar-pitch barrel pusher): advances grounded with ledge/wall checks,
    /// shoves flaming barrel on telegraph; shooting PowderJar weak-point triggers chain blast (1 hero dmg, 38 enemy dmg).
    /// </summary>
    public sealed class AcreBarrelPusherModule : IEnemyBehaviorModule
    {
        private readonly ModularEnemyAnimator anim;
        private readonly AcreV2RulesData rules;
        private readonly float aggroRange;
        private int state; // 0=Push, 1=Windup, 2=Shove, 3=Reload
        private float stateTimer;
        private float followThrough;
        private float fuseTimer;
        private GameObject fuseInstigator;
        private bool struckThisShove;
        private bool blasted;

        public string ModuleName => "AcreV2.BarrelRoller";

        public AcreBarrelPusherModule(ModularEnemyAnimator animator, float aggro = 15f)
        {
            anim = animator;
            rules = AcreV2RulesData.Load();
            aggroRange = aggro;
        }

        public void Attach(ModularEnemyActor actor) => actor.SinkWorldY = rules.sinkWorldY;
        public void Detach(ModularEnemyActor actor) { }

        public void Tick(ModularEnemyActor actor, float dt)
        {
            if (blasted || !actor.IsAlive)
                return;
            if (fuseTimer > 0f)
            {
                fuseTimer -= dt;
                if (fuseTimer <= 0f)
                    Detonate(actor, fuseInstigator);
                return;
            }
            if (followThrough > 0f)
                followThrough = Mathf.Max(0f, followThrough - dt);

            Transform target = actor.PlayerTarget;
            if (!target)
                return;

            float dx = target.position.x - actor.transform.position.x;
            float dist = Mathf.Abs(dx);

            switch (state)
            {
                case 0: // Push
                    if (dist > aggroRange)
                    {
                        if (followThrough <= 0f) anim?.PlayIdle();
                        return;
                    }
                    if (Mathf.Abs(dx) > 0.35f)
                        actor.Face(dx >= 0f);
                    if (dist <= 3.1f && Mathf.Abs(target.position.y - actor.transform.position.y) <= 2.4f)
                    {
                        state = 1;
                        stateTimer = 0.55f;
                        struckThisShove = false;
                        actor.BeginTelegraph(0.55f);
                        followThrough = Mathf.Max(0.95f, anim ? anim.PlayAttack(0.95f) : 0.95f);
                    }
                    else if (actor.MoveGroundedHorizontal(rules.barrelPushSpeed, dx, dt, checkLedge: true))
                    {
                        if (followThrough <= 0f) anim?.PlayWalk();
                    }
                    else if (followThrough <= 0f)
                    {
                        anim?.PlayIdle();
                    }
                    break;
                case 1: // Windup
                    stateTimer -= dt;
                    if (stateTimer <= 0f && actor.IsTelegraphReady)
                    {
                        state = 2;
                        stateTimer = 0.38f;
                    }
                    break;
                case 2: // Shove
                    actor.MoveGroundedHorizontal(rules.barrelRollSpeed, actor.FacingRight ? 1f : -1f, dt, checkLedge: true);
                    if (!struckThisShove)
                    {
                        Vector2 hitCenter = (Vector2)actor.transform.position + new Vector2(actor.FacingRight ? 1.55f : -1.55f, 1.0f);
                        if (actor.TryStrikeHero(hitCenter, new Vector2(2.6f, 2.2f), new Vector2(actor.FacingRight ? 1f : -1f, 0.25f), 7f))
                            struckThisShove = true;
                    }
                    stateTimer -= dt;
                    if (stateTimer <= 0f)
                    {
                        actor.ClearTelegraph();
                        state = 3;
                        stateTimer = 2.0f;
                    }
                    break;
                case 3: // Reload (vulnerable window)
                    if (followThrough <= 0f) anim?.PlayIdle();
                    stateTimer -= dt;
                    if (stateTimer <= 0f)
                        state = 0;
                    break;
            }
        }

        public void OnSignal(ModularEnemyActor actor, in EncounterSignal signal)
        {
            if (!blasted && signal.Kind == "acre.barrel_blast" &&
                Vector2.Distance(signal.Position, actor.transform.position) <= 3.0f)
            {
                Detonate(actor, signal.Sender);
            }
        }

        public bool OnWeakPointTriggered(ModularEnemyActor actor, WeakPointTag tag, MechanismTriggerKind trigger,
            Vector2 hitPoint, Vector2 dir, GameObject instigator)
        {
            if (blasted || tag != WeakPointTag.PowderJar)
                return false;
            if (trigger is MechanismTriggerKind.CrossbowShot or MechanismTriggerKind.ExplosionBlast)
            {
                Detonate(actor, instigator);
                return true;
            }
            if (trigger is MechanismTriggerKind.WarhammerSlam or MechanismTriggerKind.HeavyMelee)
            {
                // Brief 0.45s sparking fuse lets melee Warhammer players dash clear instead of eating forced self-damage.
                if (fuseTimer <= 0f)
                {
                    fuseTimer = 0.45f;
                    fuseInstigator = instigator;
                    actor.BeginTelegraph(0.45f);
                }
                return true;
            }
            return false;
        }

        private void Detonate(ModularEnemyActor actor, GameObject instigator)
        {
            if (blasted) return;
            blasted = true;
            Vector2 center = (Vector2)actor.transform.position + new Vector2(0f, 1.0f);
            float radius = rules.barrelBlastRadius;
            WaterShockwaveBus.EmitShockwave(center.x, 5.0f, 0.65f);
            WaterShockwaveBus.RaiseHeavyImpact(0.4f, Vector2.down);

            if (actor.PlayerTarget && Vector2.Distance(center, actor.PlayerTarget.position) <= radius &&
                actor.PlayerTarget.TryGetComponent(out IDamageable heroDmg))
            {
                Vector2 push = ((Vector2)actor.PlayerTarget.position - center).normalized;
                DamageRules.ApplyHostileDamage(heroDmg, push, 7.2f, actor.gameObject, damage: rules.previewBarrelBlast);
            }

            Collider2D[] hits = Physics2D.OverlapCircleAll(center, radius);
            for (int i = 0; i < hits.Length; i++)
            {
                ModularEnemyActor other = hits[i].GetComponentInParent<ModularEnemyActor>();
                if (!other || other == actor || !other.IsAlive) continue;
                Vector2 dir = ((Vector2)other.transform.position - center).normalized;
                other.ApplyDamage(new DamagePayload(rules.barrelEnemyBlastDamage, 24, dir, 6f, true, 0, 2, instigator ? instigator : actor.gameObject, false));
            }

            EncounterSignalBus.Publish(new EncounterSignal("acre.barrel_blast", center, radius, instigator));
            anim?.PlayDeath();
            if (actor.IsAlive)
                actor.ApplyDamage(new DamagePayload(actor.MaxHp + 99, 99, Vector2.up, 0f, true, 0, 1, instigator, false));
        }
    }

    /// <summary>
    /// 3) FireCage (1191 hanging wrought-iron coal cresset): 2.2s deterministic dt-driven pendulum swing around fixed overhead beam pivot.
    /// Shooting CagePin severs the pin, dropping the cage smoothly onto the deck below (1 dmg to hero, 999 to enemies underneath).
    /// </summary>
    public sealed class AcreCagePendulumModule : IEnemyBehaviorModule
    {
        private readonly ModularEnemyAnimator anim;
        private readonly AcreV2RulesData rules;
        private readonly float swingAmplitudeDeg;
        private readonly float phaseOffsetRad;
        private readonly float chainLength;
        private readonly float deckLandY;
        private readonly Transform chainVisual;
        private Vector3 pivotPos;
        private float phaseTime;
        private float fallSpeed;
        private float coalCooldown;
        private bool coalStrikePending;
        private bool severed;
        private bool landed;

        public string ModuleName => "AcreV2.FireCage";
        public bool IsSevered => severed;
        public bool IsLanded => landed;
        public float CurrentAngleDeg { get; private set; }
        public Vector3 PivotWorldPos => pivotPos;

        public AcreCagePendulumModule(ModularEnemyAnimator animator, float amplitudeDeg = 14f, float phaseSec = 0f, float chainLen = 3.5f, float landY = 7.6f, Transform chainVis = null)
        {
            anim = animator;
            rules = AcreV2RulesData.Load();
            swingAmplitudeDeg = Mathf.Clamp(amplitudeDeg, 6f, 28f);
            phaseOffsetRad = (phaseSec / Mathf.Max(0.5f, rules.cageSwingPeriodSec)) * Mathf.PI * 2f;
            chainLength = Mathf.Max(2.0f, chainLen);
            deckLandY = landY;
            chainVisual = chainVis;
        }

        public void Attach(ModularEnemyActor actor)
        {
            pivotPos = actor.transform.position + new Vector3(0f, chainLength, 0f);
            actor.SinkWorldY = rules.sinkWorldY;
            if (actor.TryGetComponent(out Rigidbody2D rb))
                rb.gravityScale = 0f;
            actor.Killed += () =>
            {
                if (!severed)
                {
                    severed = true;
                    fallSpeed = 2.5f;
                    if (chainVisual) chainVisual.gameObject.SetActive(false);
                }
                if (!landed)
                {
                    landed = true;
                    Vector3 impactPos = new Vector3(actor.transform.position.x, deckLandY, actor.transform.position.z);
                    OnCageImpact(actor, impactPos);
                }
            };
        }

        public void Detach(ModularEnemyActor actor) { }

        public void Tick(ModularEnemyActor actor, float dt)
        {
            if (landed)
                return;

            if (severed)
            {
                if (chainVisual) chainVisual.gameObject.SetActive(false);
                fallSpeed = Mathf.Min(20f, fallSpeed + 26f * dt);
                Vector3 pos = actor.transform.position;
                pos.y -= fallSpeed * dt;
                if (pos.y <= deckLandY)
                {
                    pos.y = deckLandY;
                    landed = true;
                    actor.transform.position = pos;
                    OnCageImpact(actor, pos);
                }
                else
                {
                    actor.transform.position = pos;
                }
                return;
            }

            phaseTime += dt;
            float period = Mathf.Max(0.5f, rules.cageSwingPeriodSec);
            CurrentAngleDeg = swingAmplitudeDeg * Mathf.Sin((phaseTime / period) * Mathf.PI * 2f + phaseOffsetRad);
            float rad = CurrentAngleDeg * Mathf.Deg2Rad;
            Vector3 cagePos = new Vector3(
                pivotPos.x + Mathf.Sin(rad) * chainLength,
                pivotPos.y - Mathf.Cos(rad) * chainLength,
                actor.transform.position.z);
            actor.transform.position = cagePos;
            UpdateChainVisual(cagePos);
            anim?.PlayWalk();

            if (coalStrikePending && actor.IsTelegraphReady)
            {
                coalStrikePending = false;
                // Swinging fire-cage coal shower hits Hero directly beneath or inside cage arc (strictly DEC-005 damage == 1).
                float dropHeight = Mathf.Max(2.2f, cagePos.y - deckLandY + 1.2f);
                Vector2 coalCenter = new Vector2(cagePos.x, (cagePos.y + deckLandY) * 0.5f + 0.5f);
                actor.TryStrikeHero(coalCenter, new Vector2(2.4f, dropHeight), new Vector2(CurrentAngleDeg >= 0f ? 1f : -1f, 0.2f), 5.2f);
                actor.ClearTelegraph();
            }

            if (coalCooldown > 0f)
            {
                coalCooldown -= dt;
            }
            else if (actor.PlayerTarget && Mathf.Abs(actor.PlayerTarget.position.x - cagePos.x) <= 5.5f &&
                actor.PlayerTarget.position.y >= deckLandY - 1.5f && actor.PlayerTarget.position.y <= pivotPos.y)
            {
                coalCooldown = period * 1.5f;
                coalStrikePending = true;
                actor.BeginTelegraph(0.45f);
                anim?.PlayAttack();
            }
        }

        private void UpdateChainVisual(Vector3 cagePos)
        {
            if (!chainVisual)
                return;
            Vector3 anchorTop = pivotPos;
            Vector3 anchorBot = cagePos + new Vector3(0f, 2.2f, 0f);
            Vector3 delta = anchorBot - anchorTop;
            float dist = Mathf.Max(0.4f, delta.magnitude);
            chainVisual.position = (anchorTop + anchorBot) * 0.5f;
            float angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg + 90f;
            chainVisual.rotation = Quaternion.Euler(0f, 0f, angle);
            Vector3 sc = chainVisual.localScale;
            if (chainVisual.TryGetComponent(out SpriteRenderer sr) && sr.sprite)
            {
                float fillY = sr.sprite.bounds.size.y * 0.75f;
                if (fillY > 0.001f)
                    sc.y = dist / fillY;
            }
            chainVisual.localScale = sc;
        }

        public void OnSignal(ModularEnemyActor actor, in EncounterSignal signal) { }

        public bool OnWeakPointTriggered(ModularEnemyActor actor, WeakPointTag tag, MechanismTriggerKind trigger,
            Vector2 hitPoint, Vector2 dir, GameObject instigator)
        {
            if (severed || tag != WeakPointTag.CagePin)
                return false;
            if (trigger is MechanismTriggerKind.CrossbowShot or MechanismTriggerKind.WarhammerSlam or MechanismTriggerKind.ExplosionBlast)
            {
                severed = true;
                coalStrikePending = false;
                fallSpeed = 2.5f;
                if (chainVisual) chainVisual.gameObject.SetActive(false);
                actor.ClearTelegraph();
                anim?.PlayDeath();
                return true;
            }
            return false;
        }

        private void OnCageImpact(ModularEnemyActor actor, Vector3 pos)
        {
            WaterShockwaveBus.RaiseHeavyImpact(0.45f, Vector2.down);
            EncounterSignalBus.Publish(new EncounterSignal("acre.cage_impact", pos, 1.8f, actor.gameObject));

            if (actor.PlayerTarget && Vector2.Distance(pos, actor.PlayerTarget.position) <= 1.6f &&
                actor.PlayerTarget.TryGetComponent(out IDamageable heroDmg))
            {
                DamageRules.ApplyHostileDamage(heroDmg, Vector2.right, 5f, actor.gameObject, damage: actor.AttackDamage, attackId: actor.CurrentAttackId);
            }

            Collider2D[] hits = Physics2D.OverlapCircleAll(pos, 1.8f);
            for (int i = 0; i < hits.Length; i++)
            {
                ModularEnemyActor other = hits[i].GetComponentInParent<ModularEnemyActor>();
                if (!other || other == actor || !other.IsAlive) continue;
                if (other.IsElite)
                    EncounterSignalBus.Publish(new EncounterSignal("acre.warden_cage_stun", pos, 2.2f, actor.gameObject));
                else
                    other.ApplyDamage(new DamagePayload(999, 99, Vector2.down, 0f, true, 0, 2, actor.gameObject, false));
            }

            if (actor.IsAlive)
                actor.ApplyDamage(new DamagePayload(actor.MaxHp + 99, 99, Vector2.down, 0f, true, 0, 1, actor.gameObject, false));
        }
    }

    /// <summary>
    /// 4) SiphonCrew (1191 Byzantine/Ayyubid riveted copper cheirosiphon 2-man team):
    /// Paint(0.80s) -> Spray(1.0s, 1 dmg to Hero) -> Vent(2.5s huge punish window).
    /// Shooting PressureTank weak-point ruptures the copper barrel (instant team kill, 1 dmg if hero inside 3.0u).
    /// </summary>
    public sealed class AcreSiphonCrewModule : IEnemyBehaviorModule
    {
        private readonly ModularEnemyAnimator anim;
        private readonly AcreV2RulesData rules;
        private readonly float aggroRange;
        private int state; // 0=Idle, 1=Paint, 2=Spray, 3=Vent
        private float stateTimer;
        private float followThrough;
        private float tankFuseTimer;
        private GameObject tankFuseInstigator;
        private float nextSprayAt;
        private float sprayInterval;
        private bool tankRuptured;

        public string ModuleName => "AcreV2.SiphonCrew";
        public int State => state;

        public AcreSiphonCrewModule(ModularEnemyAnimator animator, float aggro = 16f)
        {
            anim = animator;
            rules = AcreV2RulesData.Load();
            aggroRange = aggro;
        }

        public void Attach(ModularEnemyActor actor) => actor.SinkWorldY = rules.sinkWorldY;
        public void Detach(ModularEnemyActor actor) { }

        public void Tick(ModularEnemyActor actor, float dt)
        {
            if (tankRuptured || !actor.IsAlive)
                return;
            if (tankFuseTimer > 0f)
            {
                tankFuseTimer -= dt;
                if (tankFuseTimer <= 0f)
                    RuptureTank(actor, tankFuseInstigator);
                return;
            }
            if (followThrough > 0f)
                followThrough = Mathf.Max(0f, followThrough - dt);

            Transform target = actor.PlayerTarget;
            if (!target)
                return;

            float dx = target.position.x - actor.transform.position.x;
            float dist = Mathf.Abs(dx);

            switch (state)
            {
                case 0: // Idle / Track
                    if (dist > aggroRange)
                    {
                        if (followThrough <= 0f) anim?.PlayIdle();
                        return;
                    }
                    if (Mathf.Abs(dx) > 0.35f)
                        actor.Face(dx >= 0f);
                    if (dist <= 6.2f && Mathf.Abs(target.position.y - actor.transform.position.y) <= 2.4f)
                    {
                        state = 1;
                        stateTimer = rules.siphonPaintSec;
                        if (GameDataLoader.BalancePreview && sprayInterval <= 0f)
                            sprayInterval = GameDataLoader.LoadAll().Stages.heroCombatRules.previewAreaIntervalSeconds;
                        if (!GameDataLoader.BalancePreview) nextSprayAt = 0f;
                        actor.BeginTelegraph(rules.siphonPaintSec);
                        float totalDur = rules.siphonPaintSec + rules.siphonSpraySec;
                        followThrough = Mathf.Max(totalDur, anim ? anim.PlayAttack(totalDur) : totalDur);
                    }
                    else if (actor.MoveGroundedHorizontal(1.65f, dx, dt, checkLedge: true))
                    {
                        if (followThrough <= 0f) anim?.PlayWalk();
                    }
                    else if (followThrough <= 0f)
                    {
                        anim?.PlayIdle();
                    }
                    break;
                case 1: // Paint (ground fireline telegraph)
                    stateTimer -= dt;
                    if (stateTimer <= 0f && actor.IsTelegraphReady)
                    {
                        state = 2;
                        stateTimer = rules.siphonSpraySec;
                    }
                    break;
                case 2: // Spray
                    if (Time.time >= nextSprayAt)
                    {
                        float dirSign = actor.FacingRight ? 1f : -1f;
                        Vector2 jetCenter = (Vector2)actor.transform.position + new Vector2(dirSign * 2.8f, 1.0f);
                        if (actor.TryStrikeHero(jetCenter, new Vector2(4.8f, 2.0f), new Vector2(dirSign, 0.15f), 5.5f,
                            damage: rules.previewSpray, periodic: true))
                            nextSprayAt = GameDataLoader.BalancePreview ? Time.time + sprayInterval : float.PositiveInfinity;
                    }
                    stateTimer -= dt;
                    if (stateTimer <= 0f)
                    {
                        actor.ClearTelegraph();
                        state = 3;
                        stateTimer = rules.siphonVentSec;
                        anim?.PlayVent();
                    }
                    break;
                case 3: // Vent (2.5s punish window)
                    stateTimer -= dt;
                    if (stateTimer <= 0f)
                    {
                        state = 0;
                        anim?.EndVent();
                    }
                    break;
            }
        }

        public void OnSignal(ModularEnemyActor actor, in EncounterSignal signal) { }

        public bool OnWeakPointTriggered(ModularEnemyActor actor, WeakPointTag tag, MechanismTriggerKind trigger,
            Vector2 hitPoint, Vector2 dir, GameObject instigator)
        {
            if (tankRuptured || tag != WeakPointTag.PressureTank)
                return false;
            if (trigger is MechanismTriggerKind.CrossbowShot or MechanismTriggerKind.ExplosionBlast)
            {
                RuptureTank(actor, instigator);
                return true;
            }
            if (trigger is MechanismTriggerKind.WarhammerSlam or MechanismTriggerKind.HeavyMelee)
            {
                if (tankFuseTimer <= 0f)
                {
                    tankFuseTimer = 0.45f;
                    tankFuseInstigator = instigator;
                    actor.BeginTelegraph(0.45f);
                }
                return true;
            }
            return false;
        }

        private void RuptureTank(ModularEnemyActor actor, GameObject instigator)
        {
            if (tankRuptured) return;
            tankRuptured = true;
            Vector2 center = (Vector2)actor.transform.position + new Vector2(0f, 1.1f);
            WaterShockwaveBus.RaiseHeavyImpact(0.45f, Vector2.down);
            if (actor.PlayerTarget && Vector2.Distance(center, actor.PlayerTarget.position) <= rules.siphonTankBlastRadius &&
                actor.PlayerTarget.TryGetComponent(out IDamageable heroDmg))
            {
                DamageRules.ApplyHostileDamage(heroDmg, ((Vector2)actor.PlayerTarget.position - center).normalized, 6.5f, actor.gameObject, damage: actor.AttackDamage, attackId: actor.CurrentAttackId);
            }
            EncounterSignalBus.Publish(new EncounterSignal("acre.siphon_burst", center, rules.siphonTankBlastRadius, instigator));
            anim?.PlayDeath();
            if (actor.IsAlive)
                actor.ApplyDamage(new DamagePayload(actor.MaxHp + 99, 99, Vector2.up, 0f, true, 0, 1, instigator, false));
        }
    }

    /// <summary>
    /// 5) Elite ChainWarden (1191 Crusader Marshal with heavy steel war-flail & strapped copper oil cask):
    /// Marches S7 courtyard, 0.65s windup -> heavy flail sweep (3.2x3.8 hitbox, damage == 1).
    /// Overhead FireCage impact triggers 3.0s Stunned/Vent state exposing oil cask; <=40% HP enters FinalCut window
    /// and killing him broadcasts `acre.warden_executed` to breach the inner sanctum!
    /// </summary>
    public sealed class AcreWardenModule : IEnemyBehaviorModule
    {
        private readonly ModularEnemyAnimator anim;
        private readonly AcreV2RulesData rules;
        private readonly float aggroRange;
        private int state; // 0=March, 1=Windup, 2=Sweep, 3=Recover, 4=Stunned
        private float stateTimer;
        private float followThrough;
        private int swingCount;
        private bool brazierSlamAttack;
        private bool struckThisSweep;
        private bool finalCutExposed;
        private bool executedPublished;

        public string ModuleName => "AcreV2.ChainWarden";
        public bool IsStunned => state == 4;
        public bool IsFinalCutWindow => finalCutExposed;

        public AcreWardenModule(ModularEnemyAnimator animator, float aggro = 13.5f)
        {
            anim = animator;
            rules = AcreV2RulesData.Load();
            aggroRange = aggro;
        }

        public void Attach(ModularEnemyActor actor)
        {
            actor.SinkWorldY = rules.sinkWorldY;
            actor.Killed += () => PublishExecuted(actor);
        }

        public void Detach(ModularEnemyActor actor) { }

        public void Tick(ModularEnemyActor actor, float dt)
        {
            if (!actor.IsAlive)
                return;
            if (followThrough > 0f)
                followThrough = Mathf.Max(0f, followThrough - dt);

            if (!finalCutExposed && actor.CurrentHp <= Mathf.CeilToInt(actor.MaxHp * rules.wardenFinalCutHpRatio))
            {
                finalCutExposed = true;
                actor.ResetWeakPoint();
                EncounterSignalBus.Publish(new EncounterSignal("acre.warden_final_window", actor.transform.position, 4f, actor.gameObject));
            }

            if (state == 4)
            {
                stateTimer -= dt;
                if (stateTimer <= 0f)
                {
                    state = 0;
                    anim?.EndVent();
                }
                return;
            }

            Transform target = actor.PlayerTarget;
            if (!target)
                return;

            float dx = target.position.x - actor.transform.position.x;
            float dy = Mathf.Abs(target.position.y - actor.transform.position.y);
            float dist = Mathf.Abs(dx);

            switch (state)
            {
                case 0: // March
                    if (dist > aggroRange || dy > 3.5f)
                    {
                        if (followThrough <= 0f) anim?.PlayIdle();
                        return;
                    }
                    if (Mathf.Abs(dx) > 0.35f)
                        actor.Face(dx >= 0f);
                    bool phaseTwo = actor.CurrentHp * 2 <= actor.MaxHp;
                    float attackReach = phaseTwo && (swingCount % 2 == 1) ? 4.4f : 3.6f;
                    if (dist <= attackReach)
                    {
                        state = 1;
                        brazierSlamAttack = phaseTwo && (swingCount % 2 == 1);
                        swingCount++;
                        stateTimer = brazierSlamAttack ? 0.78f : 0.65f;
                        struckThisSweep = false;
                        actor.BeginTelegraph(stateTimer);
                        float totalDur = stateTimer + 0.55f;
                        followThrough = Mathf.Max(totalDur, anim ? anim.PlayAttack(totalDur) : totalDur);
                    }
                    else if (actor.MoveGroundedHorizontal(phaseTwo ? 2.75f : 2.4f, dx, dt, checkLedge: true))
                    {
                        if (followThrough <= 0f) anim?.PlayWalk();
                    }
                    else if (followThrough <= 0f)
                    {
                        anim?.PlayIdle();
                    }
                    break;
                case 1: // Windup
                    stateTimer -= dt;
                    if (stateTimer <= 0f && actor.IsTelegraphReady)
                    {
                        state = 2;
                        stateTimer = 0.48f;
                        if (brazierSlamAttack)
                        {
                            WaterShockwaveBus.RaiseHeavyImpact(0.42f, Vector2.down);
                            EncounterSignalBus.Publish(new EncounterSignal("acre.cage_impact",
                                (Vector2)actor.transform.position + new Vector2(actor.FacingRight ? 2.2f : -2.2f, 0.5f),
                                Mathf.Max(2.2f, rules.wardenBrazierBurnSec), actor.gameObject));
                        }
                    }
                    break;
                case 2: // Flail Sweep / Overhead Brazier Slam
                    if (!struckThisSweep)
                    {
                        float dirSign = actor.FacingRight ? 1f : -1f;
                        Vector2 hitCenter = (Vector2)actor.transform.position + new Vector2(dirSign * (brazierSlamAttack ? 2.0f : 1.45f), 1.35f);
                        Vector2 hitSize = brazierSlamAttack ? new Vector2(4.4f, 3.8f) : new Vector2(3.2f, 3.8f);
                        if (actor.TryStrikeHero(hitCenter, hitSize, new Vector2(dirSign, 0.25f), brazierSlamAttack ? 9.2f : 8.2f))
                            struckThisSweep = true;
                    }
                    stateTimer -= dt;
                    if (stateTimer <= 0f)
                    {
                        actor.ClearTelegraph();
                        state = 3;
                        stateTimer = 0.95f;
                    }
                    break;
                case 3: // Recover
                    if (followThrough <= 0f) anim?.PlayIdle();
                    stateTimer -= dt;
                    if (stateTimer <= 0f)
                        state = 0;
                    break;
            }
        }

        public void OnSignal(ModularEnemyActor actor, in EncounterSignal signal)
        {
            if (!actor.IsAlive) return;
            if (signal.Kind == "acre.warden_cage_stun" ||
                (signal.Kind == "acre.cage_impact" && signal.Sender != actor.gameObject &&
                 Mathf.Abs(signal.Position.x - actor.transform.position.x) <= 2.4f))
            {
                state = 4;
                stateTimer = rules.wardenStunSec;
                actor.ClearTelegraph();
                actor.ResetWeakPoint();
                anim?.PlayVent();
            }
        }

        public bool OnWeakPointTriggered(ModularEnemyActor actor, WeakPointTag tag, MechanismTriggerKind trigger,
            Vector2 hitPoint, Vector2 dir, GameObject instigator)
        {
            if (tag != WeakPointTag.FurnaceCore && tag != WeakPointTag.ChainAnchor)
                return false;
            if (state == 4 || finalCutExposed)
            {
                actor.ApplyDamage(new DamagePayload(45, 35, dir, 4f, true, 0, 2, instigator, false));
                return true;
            }
            return false;
        }

        private void PublishExecuted(ModularEnemyActor actor)
        {
            if (executedPublished) return;
            executedPublished = true;
            EncounterSignalBus.Publish(new EncounterSignal("acre.warden_executed", actor.transform.position, 6f, actor.gameObject));
        }
    }
}
