#nullable disable

using EpochOfWar.Combat.Modular;
using EpochOfWar.Combat.OrleansV2;
using EpochOfWar.Core;
using UnityEngine;

namespace EpochOfWar.Combat.AgincourtV2
{
    public enum AgincourtV2EnemyArchetype
    {
        MudHound,
        StakeAmbusher,
        SignalBannerman,
        CanopyScout,
        RainCommander
    }

    /// <summary>
    /// 1) English Mud Warhound: ignores deep-mud slowdown (6.4u/s), crouches 0.42s then leaps (1.8x1.2 hitbox, damage == 1).
    /// Whiffing into mud causes 1.50s Mired punish state!
    /// </summary>
    public sealed class MudWarDogModule : IEnemyBehaviorModule
    {
        private readonly ModularEnemyAnimator anim;
        private readonly AgincourtV2RulesData rules;
        private readonly float aggroRange;
        private readonly bool s6Leashed;
        private int state; // 0=Chase, 1=Crouch, 2=Leap, 3=Recover/Mired
        private float stateTimer;
        private float followThrough;
        private bool struckThisLeap;
        private bool squadBroken;

        public string ModuleName => "AgincourtV2.MudWarDog";
        public bool IsMired => state == 3 && stateTimer > 0.45f;

        public MudWarDogModule(ModularEnemyAnimator animator, float aggro = 16f, bool leashS6 = false)
        {
            anim = animator;
            rules = AgincourtV2RulesData.Load();
            aggroRange = aggro;
            s6Leashed = leashS6;
        }

        public void Attach(ModularEnemyActor actor) { }
        public void Detach(ModularEnemyActor actor) { }

        public void Tick(ModularEnemyActor actor, float dt)
        {
            if (!actor.IsAlive) return;
            if (followThrough > 0f) followThrough = Mathf.Max(0f, followThrough - dt);
            ClampS6Leash(actor);
            if (squadBroken) { anim?.PlayIdle(); return; }

            Transform target = actor.PlayerTarget;
            if (!target) return;

            float dx = target.position.x - actor.transform.position.x;
            float dist = Mathf.Abs(dx);

            switch (state)
            {
                case 0:
                    if (dist > aggroRange) { if (followThrough <= 0f) anim?.PlayIdle(); return; }
                    if (Mathf.Abs(dx) > 0.25f) actor.Face(dx >= 0f);
                    if (dist <= 3.1f && Mathf.Abs(target.position.y - actor.transform.position.y) <= 1.8f)
                    {
                        state = 1;
                        stateTimer = rules.mudHoundTelegraphSec;
                        struckThisLeap = false;
                        actor.BeginTelegraph(rules.mudHoundTelegraphSec);
                    }
                    else if (actor.MoveGroundedHorizontal(rules.mudHoundSpeed, dx, dt, checkLedge: true))
                    {
                        ClampS6Leash(actor);
                        if (followThrough <= 0f) anim?.PlayWalk();
                    }
                    else if (followThrough <= 0f) anim?.PlayIdle();
                    break;
                case 1:
                    stateTimer -= dt;
                    if (stateTimer <= 0f && actor.IsTelegraphReady)
                    {
                        state = 2;
                        stateTimer = 0.28f;
                        followThrough = Mathf.Max(0.35f, anim ? anim.PlayAttack() : 0.35f);
                    }
                    break;
                case 2:
                    actor.MoveGroundedHorizontal(rules.mudHoundSpeed * 1.35f, actor.FacingRight ? 1f : -1f, dt, checkLedge: true);
                    ClampS6Leash(actor);
                    if (!struckThisLeap)
                    {
                        float dirSign = actor.FacingRight ? 1f : -1f;
                        Vector2 center = (Vector2)actor.transform.position + new Vector2(dirSign * 1.0f, 0.7f);
                        if (actor.TryStrikeHero(center, new Vector2(1.8f, 1.4f), new Vector2(dirSign, 0.15f), 5.5f))
                            struckThisLeap = true;
                    }
                    stateTimer -= dt;
                    if (stateTimer <= 0f)
                    {
                        actor.ClearTelegraph();
                        state = 3;
                        bool inMud = !struckThisLeap && (actor.transform.position.y < -1.0f || AgincourtMudZone.IsPointInMud(actor.transform.position));
                        stateTimer = inMud ? rules.mudHoundMiredSec : 0.35f;
                    }
                    break;
                case 3:
                    if (followThrough <= 0f) anim?.PlayIdle();
                    stateTimer -= dt;
                    if (stateTimer <= 0f) state = 0;
                    break;
            }
        }

        public void OnSignal(ModularEnemyActor actor, in EncounterSignal signal)
        {
            if (s6Leashed && signal.Kind == "agincourt.commander_dead") squadBroken = true;
            else if (s6Leashed && signal.Kind == "agincourt.commander_horn_complete" && state == 3) stateTimer = 0f;
            else if (s6Leashed && signal.Kind == "agincourt.commander_horn_broken" && state is 1 or 2)
            {
                actor.ClearTelegraph();
                state = 3;
                stateTimer = 2.0f;
            }
        }

        public bool OnWeakPointTriggered(ModularEnemyActor actor, WeakPointTag tag, MechanismTriggerKind trigger,
            Vector2 hitPoint, Vector2 dir, GameObject instigator) => false;

        private void ClampS6Leash(ModularEnemyActor actor)
        {
            if (!s6Leashed) return;
            Vector3 p = actor.transform.position;
            p.x = Mathf.Clamp(p.x, 211.5f, 224.5f);
            actor.transform.position = p;
        }
    }

    /// <summary>
    /// 2) Stake Rope Ambusher: lurks behind sharpened oak stakes, 0.40s pull telegraph -> 0.16s stake spring (damage == 1) -> 2.0s rearm.
    /// Shooting WeakPointTag.StakeRope snaps the cord and triggers a self-hit recoil kill!
    /// </summary>
    public sealed class StakeRopeAmbusherModule : IEnemyBehaviorModule
    {
        private readonly ModularEnemyAnimator anim;
        private readonly AgincourtV2RulesData rules;
        private readonly bool s6Leashed;
        private int state; // 0=Crouch, 1=PullTelegraph, 2=Spring, 3=Rearm
        private float stateTimer;
        private float followThrough;
        private bool struckThisSpring;
        private bool snapped;
        private bool squadBroken;

        public string ModuleName => "AgincourtV2.StakeRopeAmbusher";
        public bool WasSnapped => snapped;

        public StakeRopeAmbusherModule(ModularEnemyAnimator animator, bool leashS6 = false)
        {
            anim = animator;
            rules = AgincourtV2RulesData.Load();
            s6Leashed = leashS6;
        }

        public void Attach(ModularEnemyActor actor) { }
        public void Detach(ModularEnemyActor actor) { }

        public void Tick(ModularEnemyActor actor, float dt)
        {
            if (snapped || !actor.IsAlive) return;
            if (followThrough > 0f) followThrough = Mathf.Max(0f, followThrough - dt);
            if (squadBroken) { anim?.PlayIdle(); return; }

            Transform target = actor.PlayerTarget;
            if (!target) return;

            float dx = target.position.x - actor.transform.position.x;
            float dy = Mathf.Abs(target.position.y - actor.transform.position.y);

            switch (state)
            {
                case 0:
                    if (followThrough <= 0f) anim?.PlayIdle();
                    if (Mathf.Abs(dx) > 0.2f) actor.Face(dx >= 0f);
                    if (Mathf.Abs(dx) <= 2.4f && dy <= 1.6f)
                    {
                        state = 1;
                        stateTimer = rules.stakeAmbusherTelegraphSec;
                        struckThisSpring = false;
                        actor.BeginTelegraph(rules.stakeAmbusherTelegraphSec);
                    }
                    break;
                case 1:
                    stateTimer -= dt;
                    if (stateTimer <= 0f && actor.IsTelegraphReady)
                    {
                        state = 2;
                        stateTimer = 0.16f;
                        followThrough = Mathf.Max(0.45f, anim ? anim.PlayAttack() : 0.45f);
                    }
                    break;
                case 2:
                    if (!struckThisSpring)
                    {
                        float dirSign = actor.FacingRight ? 1f : -1f;
                        Vector2 center = (Vector2)actor.transform.position + new Vector2(dirSign * 1.25f, 0.85f);
                        if (actor.TryStrikeHero(center, new Vector2(2.4f, 1.5f), new Vector2(dirSign, 0.25f), 6.5f))
                            struckThisSpring = true;
                    }
                    stateTimer -= dt;
                    if (stateTimer <= 0f)
                    {
                        actor.ClearTelegraph();
                        state = 3;
                        stateTimer = rules.stakeAmbusherRearmSec;
                    }
                    break;
                case 3:
                    if (followThrough <= 0f) anim?.PlayIdle();
                    stateTimer -= dt;
                    if (stateTimer <= 0f) state = 0;
                    break;
            }
        }

        public void OnSignal(ModularEnemyActor actor, in EncounterSignal signal)
        {
            if (s6Leashed && signal.Kind == "agincourt.commander_dead") squadBroken = true;
            else if (s6Leashed && signal.Kind == "agincourt.commander_horn_complete" && state == 3) stateTimer = 0f;
            else if (s6Leashed && signal.Kind == "agincourt.commander_horn_broken") { state = 3; stateTimer = 3.0f; }
        }

        public bool OnWeakPointTriggered(ModularEnemyActor actor, WeakPointTag tag, MechanismTriggerKind trigger,
            Vector2 hitPoint, Vector2 dir, GameObject instigator)
        {
            if (snapped || tag != WeakPointTag.StakeRope) return false;
            if (trigger is MechanismTriggerKind.CrossbowShot or MechanismTriggerKind.WarhammerSlam)
            {
                snapped = true;
                actor.ClearTelegraph();
                EncounterSignalBus.Publish(new EncounterSignal("agincourt.stake_selfhit", actor.transform.position, 2.5f, instigator));
                anim?.PlayDeath();
                if (actor.IsAlive)
                    actor.ApplyDamage(new DamagePayload(999, 99, -dir, 4f, true, 0, 2, instigator, false));
                return true;
            }
            return false;
        }
    }

    /// <summary>
    /// 3) Longbow Signal Bannerman: plants 3.0u iron-shod St. George pennant for 1.2s to call ridge arrow volleys.
    /// Shooting SignalBanner cancels the volley, drops the metal flagpole (registering lightning conduction if in puddle!), and disarms him.
    /// </summary>
    public sealed class LongbowSignalBearerModule : IEnemyBehaviorModule
    {
        private readonly ModularEnemyAnimator anim;
        private readonly AgincourtV2RulesData rules;
        private readonly float aggroRange;
        private readonly bool s6Leashed;
        private int state; // 0=Carry, 1=Planting, 2=Cooldown, 3=Disarmed
        private float stateTimer;
        private float followThrough;
        private bool poleDropped;
        private bool squadBroken;

        public string ModuleName => "AgincourtV2.LongbowSignalBearer";
        public bool IsDisarmed => state == 3;
        public bool IsPlanting => state == 1;

        public LongbowSignalBearerModule(ModularEnemyAnimator animator, float aggro = 18f, bool leashS6 = false)
        {
            anim = animator;
            rules = AgincourtV2RulesData.Load();
            aggroRange = aggro;
            s6Leashed = leashS6;
        }

        public void Attach(ModularEnemyActor actor)
        {
            actor.Killed += () => DropMetalPole(actor);
        }

        public void Detach(ModularEnemyActor actor) { }

        public void Tick(ModularEnemyActor actor, float dt)
        {
            if (!actor.IsAlive) return;
            if (followThrough > 0f) followThrough = Mathf.Max(0f, followThrough - dt);
            if (state == 3 || squadBroken) { if (followThrough <= 0f) anim?.PlayIdle(); return; }

            Transform target = actor.PlayerTarget;
            if (!target) return;

            float dx = target.position.x - actor.transform.position.x;
            float dist = Mathf.Abs(dx);

            switch (state)
            {
                case 0:
                    if (followThrough <= 0f) anim?.PlayIdle();
                    if (Mathf.Abs(dx) > 0.25f) actor.Face(dx >= 0f);
                    if (dist <= aggroRange)
                    {
                        state = 1;
                        stateTimer = rules.signalBearerPlantSec;
                        actor.BeginTelegraph(rules.signalBearerPlantSec);
                        followThrough = Mathf.Max(rules.signalBearerPlantSec, anim ? anim.PlayAttack() : rules.signalBearerPlantSec);
                        EncounterSignalBus.Publish(new EncounterSignal("agincourt.volley_start", actor.transform.position, 6f, actor.gameObject));
                    }
                    break;
                case 1:
                    stateTimer -= dt;
                    if (stateTimer <= 0f && actor.IsTelegraphReady)
                    {
                        actor.ClearTelegraph();
                        state = 2;
                        stateTimer = 4.2f;
                        EncounterSignalBus.Publish(new EncounterSignal("agincourt.volley_call", target.position, 4.5f, actor.gameObject));
                    }
                    break;
                case 2:
                    if (followThrough <= 0f) anim?.PlayIdle();
                    stateTimer -= dt;
                    if (stateTimer <= 0f) state = 0;
                    break;
            }
        }

        public void OnSignal(ModularEnemyActor actor, in EncounterSignal signal)
        {
            if (s6Leashed && signal.Kind == "agincourt.commander_dead") squadBroken = true;
            else if (s6Leashed && signal.Kind == "agincourt.commander_horn_complete" && state == 2) stateTimer = 0f;
            else if (s6Leashed && signal.Kind == "agincourt.commander_horn_broken" && state == 1)
            {
                actor.ClearTelegraph();
                state = 2;
                stateTimer = 3.5f;
            }
        }

        public bool OnWeakPointTriggered(ModularEnemyActor actor, WeakPointTag tag, MechanismTriggerKind trigger,
            Vector2 hitPoint, Vector2 dir, GameObject instigator)
        {
            if (state == 3 || tag != WeakPointTag.SignalBanner) return false;
            if (trigger is MechanismTriggerKind.CrossbowShot or MechanismTriggerKind.HeavyMelee or MechanismTriggerKind.WarhammerSlam)
            {
                actor.ClearTelegraph();
                state = 3;
                DropMetalPole(actor);
                EncounterSignalBus.Publish(new EncounterSignal("agincourt.volley_cancelled", actor.transform.position, 6f, instigator));
                return true;
            }
            return false;
        }

        private void DropMetalPole(ModularEnemyActor actor)
        {
            if (poleDropped) return;
            poleDropped = true;
            Vector2 poleLanding = (Vector2)actor.transform.position + new Vector2(actor.FacingRight ? 1.4f : -1.4f, 0f);
            EncounterSignalBus.Publish(new EncounterSignal("agincourt.pole_fallen", poleLanding, rules.puddleConductRadius, actor.gameObject));
        }
    }

    /// <summary>
    /// 4) Tramecourt Canopy Scout: perched on oak bough (gravityScale=0), 0.65s leaf warning -> continuous dt dive (2.8x3.4 hitbox, damage == 1),
    /// Mired 1.80s in mud or Recover 0.90s on dry ground -> smooth climb back to bough.
    /// </summary>
    public sealed class CanopyScoutModule : IEnemyBehaviorModule
    {
        private readonly ModularEnemyAnimator anim;
        private readonly AgincourtV2RulesData rules;
        private readonly float aggroRange;
        private readonly bool s6Leashed;
        private Vector3 boughPos;
        private Vector3 diveTarget;
        private int state; // 0=Perched, 1=LeafWarn, 2=Dive, 3=MiredOrRecover, 4=Return
        private float stateTimer;
        private float followThrough;
        private bool struckThisDive;
        private bool squadBroken;

        public string ModuleName => "AgincourtV2.CanopyScout";
        public bool IsMired => state == 3 && stateTimer > 1.0f;

        public CanopyScoutModule(ModularEnemyAnimator animator, float aggro = 14f, bool leashS6 = false)
        {
            anim = animator;
            rules = AgincourtV2RulesData.Load();
            aggroRange = aggro;
            s6Leashed = leashS6;
        }

        public void Attach(ModularEnemyActor actor)
        {
            boughPos = actor.transform.position;
            if (actor.TryGetComponent(out Rigidbody2D rb))
                rb.gravityScale = 0f;
        }

        public void Detach(ModularEnemyActor actor) { }

        public void Tick(ModularEnemyActor actor, float dt)
        {
            if (!actor.IsAlive) return;
            if (followThrough > 0f) followThrough = Mathf.Max(0f, followThrough - dt);
            if (squadBroken) { anim?.PlayIdle(); return; }

            Transform target = actor.PlayerTarget;
            if (!target) return;

            float dx = target.position.x - actor.transform.position.x;

            switch (state)
            {
                case 0:
                    if (followThrough <= 0f) anim?.PlayIdle();
                    if (Mathf.Abs(dx) > 0.25f) actor.Face(dx >= 0f);
                    if (Mathf.Abs(dx) <= Mathf.Min(aggroRange, 7.5f))
                    {
                        state = 1;
                        stateTimer = rules.canopyScoutWarnSec;
                        diveTarget = new Vector3(target.position.x, target.position.y, actor.transform.position.z);
                        struckThisDive = false;
                        actor.BeginTelegraph(rules.canopyScoutWarnSec);
                    }
                    break;
                case 1:
                    stateTimer -= dt;
                    if (stateTimer <= 0f && actor.IsTelegraphReady)
                    {
                        state = 2;
                        stateTimer = 0.38f;
                        followThrough = Mathf.Max(0.45f, anim ? anim.PlayAttack() : 0.45f);
                    }
                    break;
                case 2:
                    actor.transform.position = Vector3.MoveTowards(actor.transform.position, diveTarget, 16f * dt);
                    if (!struckThisDive)
                    {
                        Vector2 center = (Vector2)actor.transform.position + new Vector2(0f, 1.15f);
                        if (actor.TryStrikeHero(center, new Vector2(2.8f, 3.4f), new Vector2(dx >= 0f ? 1f : -1f, -0.2f), 6.0f))
                            struckThisDive = true;
                    }
                    stateTimer -= dt;
                    if (stateTimer <= 0f || Vector2.Distance(actor.transform.position, diveTarget) <= 0.35f)
                    {
                        actor.ClearTelegraph();
                        state = 3;
                        bool inMud = actor.transform.position.y < -1.0f || AgincourtMudZone.IsPointInMud(actor.transform.position);
                        stateTimer = inMud ? rules.canopyScoutMiredSec : rules.canopyScoutRecoverSec;
                    }
                    break;
                case 3:
                    if (followThrough <= 0f) anim?.PlayIdle();
                    stateTimer -= dt;
                    if (stateTimer <= 0f) { state = 4; stateTimer = 1.20f; }
                    break;
                case 4:
                    actor.transform.position = Vector3.MoveTowards(actor.transform.position, boughPos, 9.5f * dt);
                    anim?.PlayWalk();
                    stateTimer -= dt;
                    if (stateTimer <= 0f || Vector2.Distance(actor.transform.position, boughPos) <= 0.25f)
                    {
                        actor.transform.position = boughPos;
                        state = 0;
                    }
                    break;
            }
        }

        public void OnSignal(ModularEnemyActor actor, in EncounterSignal signal)
        {
            if (s6Leashed && signal.Kind == "agincourt.commander_dead") squadBroken = true;
            else if (s6Leashed && signal.Kind == "agincourt.commander_horn_broken" && state == 1)
            {
                actor.ClearTelegraph();
                state = 3;
                stateTimer = 3.0f;
            }
        }

        public bool OnWeakPointTriggered(ModularEnemyActor actor, WeakPointTag tag, MechanismTriggerKind trigger,
            Vector2 hitPoint, Vector2 dir, GameObject instigator) => false;
    }

    /// <summary>
    /// 5) S6 Elite Rain Commander: blows curved ivory/brass war-horn on an 8.0s period (1.4s duration) to rally the S6 squad.
    /// Any damage during the 1.4s horn window interrupts the blast (2.5s stagger + `agincourt.commander_horn_broken`).
    /// Killing him publishes `agincourt.commander_dead` and `agincourt.s6_cleared` to open the S6 exit gate at x=230.4!
    /// </summary>
    public sealed class RainNightCommanderModule : IEnemyBehaviorModule
    {
        private readonly ModularEnemyAnimator anim;
        private readonly AgincourtV2RulesData rules;
        private readonly float aggroRange;
        private int state; // 0=Command, 1=BlowHorn(1.4s), 2=InterruptedStagger(2.5s)
        private float hornCooldown;
        private float stateTimer;
        private float followThrough;
        private bool struckThisSwing;
        private bool deathPublished;

        public string ModuleName => "AgincourtV2.RainNightCommander";
        public bool IsBlowingHorn => state == 1;
        public bool IsInterrupted => state == 2;

        public RainNightCommanderModule(ModularEnemyAnimator animator, float aggro = 20f)
        {
            anim = animator;
            rules = AgincourtV2RulesData.Load();
            aggroRange = aggro;
            hornCooldown = 2.0f;
        }

        public void Attach(ModularEnemyActor actor)
        {
            actor.Damaged += res => HandleDamaged(actor, res);
            actor.Killed += () => PublishCleared(actor);
        }

        public void Detach(ModularEnemyActor actor) { }

        public void Tick(ModularEnemyActor actor, float dt)
        {
            if (!actor.IsAlive) return;
            if (followThrough > 0f) followThrough = Mathf.Max(0f, followThrough - dt);
            Vector3 p = actor.transform.position;
            p.x = Mathf.Clamp(p.x, 211.5f, 224.5f);
            actor.transform.position = p;

            if (state == 2)
            {
                stateTimer -= dt;
                if (stateTimer <= 0f)
                {
                    state = 0;
                    anim?.PlayIdle();
                }
                return;
            }

            Transform target = actor.PlayerTarget;
            if (!target) return;

            float dx = target.position.x - actor.transform.position.x;
            float dist = Mathf.Abs(dx);

            if (state == 1)
            {
                stateTimer -= dt;
                if (stateTimer <= 0f && actor.IsTelegraphReady)
                {
                    if (!struckThisSwing && dist <= 3.6f)
                    {
                        float dirSign = actor.FacingRight ? 1f : -1f;
                        Vector2 center = (Vector2)actor.transform.position + new Vector2(dirSign * 1.45f, 1.3f);
                        if (actor.TryStrikeHero(center, new Vector2(3.0f, 3.2f), new Vector2(dirSign, 0.2f), 7.5f))
                            struckThisSwing = true;
                    }
                    actor.ClearTelegraph();
                    state = 0;
                    EncounterSignalBus.Publish(new EncounterSignal("agincourt.commander_horn_complete", actor.transform.position, 24f, actor.gameObject, "s6"));
                }
                return;
            }

            if (dist > aggroRange)
            {
                if (followThrough <= 0f) anim?.PlayIdle();
                return;
            }
            if (Mathf.Abs(dx) > 0.35f) actor.Face(dx >= 0f);

            hornCooldown -= dt;
            if (hornCooldown <= 0f)
            {
                state = 1;
                stateTimer = rules.rainCommanderHornDurationSec;
                hornCooldown = rules.rainCommanderHornPeriodSec;
                struckThisSwing = false;
                actor.BeginTelegraph(rules.rainCommanderHornDurationSec);
                followThrough = Mathf.Max(rules.rainCommanderHornDurationSec, anim ? anim.PlayAttack() : rules.rainCommanderHornDurationSec);
                EncounterSignalBus.Publish(new EncounterSignal("agincourt.commander_horn_start", actor.transform.position, 24f, actor.gameObject, "s6"));
            }
            else if (dist > 3.2f && actor.MoveGroundedHorizontal(2.1f, dx, dt, checkLedge: true))
            {
                if (followThrough <= 0f) anim?.PlayWalk();
            }
            else if (followThrough <= 0f)
            {
                anim?.PlayIdle();
            }
        }

        private void HandleDamaged(ModularEnemyActor actor, DamageResult res)
        {
            if (res.Killed || state != 1) return;
            state = 2;
            stateTimer = rules.rainCommanderStaggerSec;
            hornCooldown = rules.rainCommanderHornPeriodSec;
            actor.ClearTelegraph();
            actor.ApplyStagger(rules.rainCommanderStaggerSec);
            anim?.PlayVent();
            EncounterSignalBus.Publish(new EncounterSignal("agincourt.commander_horn_broken", actor.transform.position, 24f, actor.gameObject, "s6"));
        }

        private void PublishCleared(ModularEnemyActor actor)
        {
            if (deathPublished) return;
            deathPublished = true;
            EncounterSignalBus.Publish(new EncounterSignal("agincourt.commander_dead", actor.transform.position, 24f, actor.gameObject, "s6"));
            EncounterSignalBus.Publish(new EncounterSignal("agincourt.s6_cleared", actor.transform.position, 24f, actor.gameObject, "s6"));
        }

        public void OnSignal(ModularEnemyActor actor, in EncounterSignal signal) { }
        public bool OnWeakPointTriggered(ModularEnemyActor actor, WeakPointTag tag, MechanismTriggerKind trigger,
            Vector2 hitPoint, Vector2 dir, GameObject instigator) => false;
    }
}
