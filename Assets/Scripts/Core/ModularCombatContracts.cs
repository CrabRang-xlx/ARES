#nullable disable

using System;
using UnityEngine;

namespace EpochOfWar.Core
{
    /// <summary>
    /// Semantic weak-point / tactical-target tags shared uniformly by crossbow bolts,
    /// warhammer slams, halberd sweeps, and player fervor skills — zero hardcoded enemy-type switches.
    /// </summary>
    public enum WeakPointTag
    {
        None = 0,
        PowderJar,
        ChainAnchor,
        OilValve,
        StakeRope,
        CagePin,
        PressureTank,
        SignalBanner,
        FurnaceCore,
        WoodenBarricade
    }

    public enum MechanismTriggerKind
    {
        CrossbowShot,
        WarhammerSlam,
        HeavyMelee,
        PlayerProximity,
        ExplosionBlast
    }

    /// <summary>
    /// DEC-005 single source of truth for all hostile enemy & environmental hazard damage to the Hero.
    /// Every new Era 2+ enemy module, trap, fire pool, falling cage, or lightning bolt MUST route through here.
    /// </summary>
    public static class DamageRules
    {
        private static long nextAttackId;
        public static long NewAttackId() => ++nextAttackId;

        public static int ResolveDamage(int amount, int reductionPercent)
        {
            if (amount <= 0) return 0;
            long scaled = (long)amount * (100 - Mathf.Clamp(reductionPercent, 0, 100));
            return Mathf.Max(1, (int)((scaled + 50) / 100));
        }
        public const float DefaultPostHitInvulnSec = 0.70f;
        public const float SharedHazardLockoutSec = 0.40f;

        public static DamagePayload CreateHostilePayload(
            Vector2 direction,
            float knockbackImpulse,
            GameObject source,
            int poiseDamage = 8,
            int hitstopFrames = 2,
            bool guardBreak = false,
            int damage = 1,
            long attackId = 0)
        {
            Vector2 dir = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.left;
            return new DamagePayload(
                GameDataLoader.BalancePreview ? Mathf.Max(1, damage) : 1,
                Mathf.Max(0, poiseDamage),
                dir,
                Mathf.Max(0f, knockbackImpulse),
                guardBreak,
                0,
                Mathf.Max(0, hitstopFrames),
                source,
                false, attackId);
        }

        public static DamageResult ApplyHostileDamage(
            IDamageable target,
            Vector2 direction,
            float knockbackImpulse,
            GameObject source,
            int poiseDamage = 8,
            int hitstopFrames = 2,
            bool guardBreak = false,
            int damage = 1,
            long attackId = 0)
        {
            if (target == null || !target.IsAlive)
                return default;
            DamagePayload payload = CreateHostilePayload(direction, knockbackImpulse, source, poiseDamage, hitstopFrames, guardBreak, damage, attackId);
            return target.ApplyDamage(payload);
        }
    }

    /// <summary>
    /// Exposes a tactical weak-point on an enemy or siege device (e.g. powder jar, oil valve, pulley anchor).
    /// Weak-points trigger dramatic systemic effects (explosion, drop, oil spill, lightning redirect) without inflating damage.
    /// </summary>
    public interface IWeakPointTarget
    {
        WeakPointTag Tag { get; }
        bool IsWeakPointActive { get; }
        bool OnWeakPointTriggered(MechanismTriggerKind trigger, Vector2 hitPoint, Vector2 direction, GameObject instigator);
    }

    /// <summary>
    /// World mechanism that reacts to weapon identities (Warhammer shockwaves, Arbalest shots, proximity cranks, explosions).
    /// </summary>
    public interface IInteractiveMechanism
    {
        WeakPointTag MechanismTag { get; }
        bool CanTrigger(MechanismTriggerKind trigger);
        bool TriggerMechanism(MechanismTriggerKind trigger, Vector2 hitPoint, Vector2 direction, GameObject instigator);
    }

    /// <summary>
    /// Lightweight event payload for encounter-scoped signals (lightning reveal, horn commands, oil ignition, chain drops).
    /// </summary>
    public readonly struct EncounterSignal
    {
        public readonly string Kind;
        public readonly Vector2 Position;
        public readonly float Radius;
        public readonly GameObject Sender;
        public readonly string Payload;

        public EncounterSignal(string kind, Vector2 position, float radius = 0f, GameObject sender = null, string payload = null)
        {
            Kind = kind ?? string.Empty;
            Position = position;
            Radius = Mathf.Max(0f, radius);
            Sender = sender;
            Payload = payload ?? string.Empty;
        }
    }

    public static class EncounterSignalBus
    {
        public static event Action<EncounterSignal> OnSignalPublished;

        public static void Publish(in EncounterSignal signal)
        {
            OnSignalPublished?.Invoke(signal);
        }

        public static void ClearAllForTests()
        {
            OnSignalPublished = null;
        }
    }
}
