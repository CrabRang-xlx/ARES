#nullable disable

using System;
using System.Collections.Generic;
using EpochOfWar.Core;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace EpochOfWar.Player
{
    [DisallowMultipleComponent]
    public sealed class HeroVitalsAndFervor : MonoBehaviour, IDamageable
    {
        internal const string DefaultMeleeWeaponId = "wep_e1_pilum";
        internal const string DefaultRangedWeaponId = "wep_e1_recurve_bow";
        private const float PixelsPerUnit = 16f;

        [SerializeField, Min(0)] private int maxHp;
        [SerializeField] private string equippedMeleeWeaponId = DefaultMeleeWeaponId;
        [SerializeField, Min(0)] private int meleeUpgradeLevel;
        [SerializeField] private string equippedRangedWeaponId = DefaultRangedWeaponId;
        [SerializeField] private Light2D weaponEnchantLight;

        private readonly Collider2D[] sweepHits = new Collider2D[256];
        private readonly HashSet<EntityId> sweptTargets = new HashSet<EntityId>(256);

        private GameDataLoader data;
        private HeroCombatRules rules;
        private FervorGauge fervor;
        private FervorSkillData heal;
        private FervorSkillData rangedShot;
        private FervorSkillData enchant;
        private FervorSkillData linebreaker;
        private FervorSkillData edict;
        private HeroAnimatorDriver animator;
        private HeroMovementController movement;
        private HeroCombatController combat;
        private Rigidbody2D body;
        private ContactFilter2D enemyFilter;
        private bool enemyFilterInitialized;
        private int currentHp;
        private double invulnerableUntil;
        private bool healChannelActive;
        private double healCompletesAt;
        private double enchantEndsAt;
        private bool deathMovementLock;
        private bool previousMovementLock;
        private string lastCheckpointId;
        private Vector3 respawnPosition;

        public int MaxHp
        {
            get { EnsureInitialized(); return maxHp; }
            set
            {
                EnsureInitialized();
                bool wasFull = currentHp == maxHp;
                maxHp = Mathf.Max(1, value);
                currentHp = wasFull ? maxHp : Mathf.Min(currentHp, maxHp);
            }
        }

        public int CurrentHp { get { EnsureInitialized(); return currentHp; } }
        public bool IsAlive => CurrentHp > 0;
        public int Gold { get; set; }
        public string EquippedMeleeWeaponId { get => equippedMeleeWeaponId; set => equippedMeleeWeaponId = value; }
        public int MeleeUpgradeLevel { get => meleeUpgradeLevel; set => meleeUpgradeLevel = value; }
        public string EquippedRangedWeaponId { get => equippedRangedWeaponId; set => equippedRangedWeaponId = value; }
        public FervorGauge Fervor { get { EnsureInitialized(); return fervor; } }
        public float ActiveMeleeDamageMultiplier => Fervor.IsEnchantActive ? enchant.meleeDamageMultiplier : 1f;
        public float ActiveAttackSpeedMultiplier => Fervor.IsEnchantActive ? enchant.attackSpeedMultiplier : 1f;
        public bool IsHealChannelActive => healChannelActive;
        public string LastCheckpointId => lastCheckpointId;
        public Vector3 RespawnPosition { get { EnsureInitialized(); return respawnPosition; } }

        public event Action<Vector3, bool, DamagePayload, float, float> OnLinebreakerTriggered;

        private void Awake() => EnsureInitialized();

        private void EnsureInitialized()
        {
            if (fervor != null)
                return;

            data = GameDataLoader.LoadAll();
            rules = data.Stages.heroCombatRules;
            heal = data.GetFervorSkill("skill_zhishang");
            rangedShot = data.GetFervorSkill("skill_ranged_shot");
            enchant = data.GetFervorSkill("skill_cuihuo");
            linebreaker = data.GetFervorSkill("skill_duanzhen");
            edict = data.GetFervorSkill("skill_zhanyu");
            animator = GetComponent<HeroAnimatorDriver>();
            movement = GetComponent<HeroMovementController>();
            combat = GetComponent<HeroCombatController>();
            body = GetComponent<Rigidbody2D>();
            respawnPosition = transform.position;
            if (maxHp <= 0)
                maxHp = rules.maxHp;
            currentHp = maxHp;
            fervor = new FervorGauge(data.FervorSkills.fervorSystem);
            SetEnchantActive(false);
        }

        private void Update()
        {
            HeroCombatTime.Tick();

            double now = Time.timeAsDouble;
            if (Fervor.IsEnchantActive && now >= enchantEndsAt)
                SetEnchantActive(false);

            if (healChannelActive && now >= healCompletesAt)
                CompleteHeal();
        }

        private void OnDisable()
        {
            healChannelActive = false;
            if (fervor != null)
                SetEnchantActive(false);
            HeroCombatTime.Release(this);
        }

        public DamageResult ApplyDamage(in DamagePayload payload)
        {
            if (!IsAlive || payload.Amount <= 0 || Time.timeAsDouble < invulnerableUntil)
                return default;

            int damage = Mathf.Min(currentHp, payload.Amount);
            currentHp -= damage;
            invulnerableUntil = Time.timeAsDouble + rules.invulnerabilitySeconds;
            if (healChannelActive && heal.interruptibleByHit)
                healChannelActive = false;

            if (body && payload.KnockbackImpulse > 0f)
                body.AddForce(payload.Direction.normalized * payload.KnockbackImpulse, ForceMode2D.Impulse);
            if (animator)
                animator.TriggerHitFlash(rules.hitFlashSeconds);

            bool killed = currentHp == 0;
            if (killed)
                EnterDeathState();

            Fervor.AddHurtFervor();
            CombatEventBus.RaiseHeroDamaged(currentHp, maxHp);
            if (killed)
                CombatEventBus.RaiseHeroDied();
            return new DamageResult(true, false, false, false, killed, damage);
        }

        public bool TryCastHeal()
        {
            if (!IsAlive || healChannelActive || !Fervor.TrySpendSegments(heal.segmentCost))
                return false;

            healChannelActive = true;
            healCompletesAt = Time.timeAsDouble + heal.castTimeSec;
            CombatEventBus.RaiseFervorSkillCast(heal.id, heal.segmentCost);
            if (heal.castTimeSec <= 0f && healChannelActive)
                CompleteHeal();
            return true;
        }

        private void CompleteHeal()
        {
            healChannelActive = false;
            int healing = Mathf.Max(1, Mathf.RoundToInt(maxHp * heal.healPercentMaxHp));
            RestoreHealth(healing);
        }

        public bool TrySpendForRangedVolley(bool requireFervor)
        {
            if (!IsAlive)
                return false;

            int spent = requireFervor ? rangedShot.segmentCost : 0;
            if (!Fervor.TrySpendSegments(spent))
                return false;

            CombatEventBus.RaiseFervorSkillCast(rangedShot.id, spent);
            return true;
        }

        public bool TryCastWeaponEnchant()
        {
            if (!IsAlive || Fervor.IsEnchantActive || !Fervor.TrySpendSegments(enchant.segmentCost))
                return false;

            enchantEndsAt = Time.timeAsDouble + enchant.durationSec;
            SetEnchantActive(true);
            EmitSkillImpact(enchant, transform.position, FacingDirection);
            CombatEventBus.RaiseFervorSkillCast(enchant.id, enchant.segmentCost);
            return true;
        }

        private void SetEnchantActive(bool active)
        {
            fervor.SetEnchantActive(active);
            if (!weaponEnchantLight)
                return;

            weaponEnchantLight.enabled = active && enchant.addsWeaponPointLight;
            if (weaponEnchantLight.enabled && ColorUtility.TryParseHtmlString(enchant.pointLightColorHex, out Color tint))
                weaponEnchantLight.color = tint;
        }

        public bool TryCastLinebreaker()
        {
            if (!IsAlive || !TryCreateSkillPayload(linebreaker, out DamagePayload payload) ||
                !Fervor.TrySpendSegments(linebreaker.segmentCost))
                return false;

            Vector3 origin = transform.position;
            float travelUnits = linebreaker.shockwaveTravelPx / PixelsPerUnit;
            OnLinebreakerTriggered?.Invoke(origin, payload.Direction.x > 0f, payload, travelUnits,
                linebreaker.waterShockwaveStrength);
            EmitSkillImpact(linebreaker, origin, payload.Direction, travelUnits);
            CombatEventBus.RaiseFervorSkillCast(linebreaker.id, linebreaker.segmentCost);
            return true;
        }

        public bool TryCastAresEdict()
        {
            if (!IsAlive || !TryCreateSkillPayload(edict, out DamagePayload payload) ||
                !Fervor.TrySpendSegments(edict.segmentCost))
                return false;

            Vector3 origin = transform.position;
            SweepEnemies(origin, payload);
            HeroCombatTime.Slow(this, edict.timeSlowScale, edict.timeSlowDurationSec);
            EmitSkillImpact(edict, origin, payload.Direction, edict.sweepRangeUnits);
            CombatEventBus.RaiseFervorSkillCast(edict.id, edict.segmentCost);
            return true;
        }

        private Vector2 FacingDirection => !movement || movement.FacingRight ? Vector2.right : Vector2.left;

        private bool TryCreateSkillPayload(FervorSkillData skill, out DamagePayload payload)
        {
            var weapon = data.GetWeapon(EquippedMeleeWeaponId);
            if (weapon == null)
            {
                payload = default;
                return false;
            }

            int damage = WeaponUpgradeCalculator.ComputeScaledDamage(weapon, MeleeUpgradeLevel,
                data.Weapons.blacksmithRules);
            damage = Mathf.Max(1, Mathf.RoundToInt(damage * skill.damageMultiplierOfMelee * ActiveMeleeDamageMultiplier));
            payload = new DamagePayload(damage, weapon.poiseBreak, FacingDirection, rules.meleeKnockbackImpulse,
                skill.forceGuardBreak, 0, skill.hitstopFrames, gameObject, true);
            return true;
        }

        private void SweepEnemies(Vector2 origin, in DamagePayload payload)
        {
            if (!enemyFilterInitialized)
            {
                enemyFilter = new ContactFilter2D { useTriggers = true };
                enemyFilter.SetLayerMask(LayerMask.GetMask("Enemy"));
                enemyFilterInitialized = true;
            }

            sweptTargets.Clear();
            float range = edict.sweepRangeUnits;
            Vector2 size = new Vector2(range * 2f, edict.sweepHeightPx / PixelsPerUnit);
            int count = Physics2D.OverlapBox(origin, size, 0f, enemyFilter, sweepHits);
            for (int i = 0; i < count; i++)
            {
                if (!sweepHits[i])
                    continue;
                IDamageable damageable = sweepHits[i].GetComponentInParent<IDamageable>();
                if (damageable is not Component target || !target || !damageable.IsAlive)
                    continue;

                float offsetX = target.transform.position.x - origin.x;
                if (Mathf.Abs(offsetX) > range || !sweptTargets.Add(target.GetEntityId()))
                    continue;

                Vector2 direction = offsetX < 0f ? Vector2.left : Vector2.right;
                var directedPayload = new DamagePayload(payload.Amount, payload.PoiseDamage, direction,
                    payload.KnockbackImpulse, payload.GuardBreak, payload.FervorGainOnHit, payload.HitstopFrames,
                    payload.Source, payload.IsPlayerAttack);
                damageable.ApplyDamage(directedPayload);
            }
        }

        private void EmitSkillImpact(FervorSkillData skill, Vector3 origin, Vector2 direction, float radius = 0f)
        {
            HeroCombatTime.HitstopFrames(this, skill.hitstopFrames);
            if (radius > 0f)
                WaterShockwaveBus.EmitShockwave(origin.x, radius, skill.waterShockwaveStrength);
            else
                WaterShockwaveBus.EmitShockwave(origin.x, strength: skill.waterShockwaveStrength);
            WaterShockwaveBus.RaiseHeavyImpact(skill.cameraShake, direction);
        }

        public void HealToFull() => RestoreHealth(MaxHp);

        private void RestoreHealth(int amount)
        {
            if (!IsAlive)
                return;

            int previousHp = currentHp;
            currentHp += Mathf.Min(maxHp - currentHp, amount);
            if (currentHp != previousHp)
                CombatEventBus.RaiseHeroHealed(currentHp, maxHp);
        }

        public void SetRespawnAnchor(string checkpointId, Vector3 position)
        {
            EnsureInitialized();
            lastCheckpointId = checkpointId;
            respawnPosition = position;
        }

        public void RespawnAtLastCheckpoint()
        {
            EnsureInitialized();
            currentHp = maxHp;
            ResetAtAnchor();
            CombatEventBus.RaiseHeroRespawned(lastCheckpointId, respawnPosition);
        }

        public void KillImmediate()
        {
            if (IsAlive)
            {
                currentHp = 0;
                EnterDeathState();
                CombatEventBus.RaiseHeroDied();
            }

            RespawnAtLastCheckpoint();
        }

        private void EnterDeathState()
        {
            healChannelActive = false;
            if (movement && !deathMovementLock)
            {
                previousMovementLock = movement.MovementLocked;
                movement.MovementLocked = true;
                deathMovementLock = true;
            }

            if (combat || TryGetComponent(out combat))
                combat.ResetCombatState();
            if (body)
                body.linearVelocity = Vector2.zero;
        }

        private void ResetAtAnchor()
        {
            healChannelActive = false;
            SetEnchantActive(false);
            HeroCombatTime.Release(this);
            invulnerableUntil = 0d;
            if (combat || TryGetComponent(out combat))
                combat.ResetCombatState();

            if (body)
            {
                body.position = respawnPosition;
                body.linearVelocity = Vector2.zero;
                body.angularVelocity = 0f;
            }

            transform.position = respawnPosition;
            if (movement)
            {
                movement.ResetAfterTeleport();
                if (deathMovementLock)
                    movement.MovementLocked = previousMovementLock;
            }
            deathMovementLock = false;
        }

        public CheckpointSaveData ExportSaveData(string stageId, string[] litIds)
        {
            EnsureInitialized();
            return new CheckpointSaveData
            {
                stageId = stageId,
                lastCheckpointId = lastCheckpointId,
                respawnX = respawnPosition.x,
                respawnY = respawnPosition.y,
                litCheckpointIds = litIds == null ? Array.Empty<string>() : (string[])litIds.Clone(),
                heroHp = currentHp,
                heroMaxHp = maxHp,
                fervorPoints = fervor.Points,
                gold = Gold,
                meleeWeaponId = EquippedMeleeWeaponId,
                meleeUpgradeLevel = MeleeUpgradeLevel,
                rangedWeaponId = EquippedRangedWeaponId,
                savedAtUtc = DateTime.UtcNow.ToString("O")
            };
        }

        public void ApplySaveData(CheckpointSaveData save)
        {
            if (save == null)
                return;

            EnsureInitialized();
            if (save.heroMaxHp > 0)
            {
                maxHp = save.heroMaxHp;
                currentHp = Mathf.Clamp(save.heroHp, 0, maxHp);
            }

            Gold = Mathf.Max(0, save.gold);
            if (!string.IsNullOrEmpty(save.meleeWeaponId))
                EquippedMeleeWeaponId = save.meleeWeaponId;
            MeleeUpgradeLevel = Mathf.Clamp(save.meleeUpgradeLevel, 0, data.Weapons.blacksmithRules.maxUpgradeLevel);
            if (!string.IsNullOrEmpty(save.rangedWeaponId))
                EquippedRangedWeaponId = save.rangedWeaponId;

            if (!string.IsNullOrEmpty(save.lastCheckpointId))
                SetRespawnAnchor(save.lastCheckpointId, new Vector3(save.respawnX, save.respawnY, respawnPosition.z));
            ResetAtAnchor();
            Fervor.SetPoints(save.fervorPoints);
            if (!IsAlive)
                EnterDeathState();
        }
    }
}
