#nullable disable

using System.Collections.Generic;
using EpochOfWar.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace EpochOfWar.Player
{
    public enum HeroCombatState
    {
        Idle,
        Run,
        Jump,
        Combo1,
        Combo2,
        Combo3,
        DashAttack,
        JumpAttack,
        PlungeRecover,
        CallVolley
    }

    [DisallowMultipleComponent]
    [RequireComponent(typeof(HeroMovementController), typeof(HeroAnimatorDriver))]
    public sealed class HeroCombatController : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float dashSpeed = 14f;
        [SerializeField, Min(0f)] private float plungeSpeed = 22f;
        [SerializeField] private bool requireFervorForVolley = false;

        private const string GladiusId = "wep_e1_gladius";
        private const string BronzeAxeId = "wep_e1_bronze_axe";
        private const int ComboCancelFrame = 6;
        private const float PixelsPerUnit = 16f;
        private const float VolleyTargetDistance = 9f;

        private readonly Collider2D[] meleeHits = new Collider2D[64];
        private readonly HashSet<EntityId> hitTargets = new HashSet<EntityId>(128);

        private HeroMovementController movement;
        private HeroAnimatorDriver animator;
        private HeroVitalsAndFervor vitals;
        private Collider2D heroCollider;
        private GameDataLoader data;
        private HeroCombatRules rules;
        private WeaponData equippedMelee;
        private HeroWeaponMovesetLibrary movesetLibrary;
        private string loadedMeleeId;
        private string loadedRangedId;
        private ContactFilter2D enemyFilter;
        private bool enemyFilterInitialized;
        private int comboHitAtFrame;
        private bool comboSwept;
        private Vector2 swingDirection;
        private double comboBufferedUntil = double.NegativeInfinity;
        private double dashBufferedUntil = double.NegativeInfinity;
        private double dashLungeUntil;
        private bool dashLunging;
        private int comboStepCount;
        private int comboCancelAtFrame;
        private double nextVolleyTime;

        public HeroCombatState CurrentState { get; private set; }
        public int ComboStepCount => comboStepCount;

        private bool IsCombo => CurrentState >= HeroCombatState.Combo1 && CurrentState <= HeroCombatState.Combo3;
        private int ComboIndex => (int)CurrentState - (int)HeroCombatState.Combo1;
        private bool HasNextComboStep => ComboIndex + 1 < comboStepCount;
        private bool RecoveryCancelOpen => animator.CurrentFrameIndex >= comboCancelAtFrame;

        private void Awake()
        {
            movement = GetComponent<HeroMovementController>();
            animator = GetComponent<HeroAnimatorDriver>();
            movesetLibrary = GetComponent<HeroWeaponMovesetLibrary>();

            vitals = GetComponent<HeroVitalsAndFervor>();
            heroCollider = GetComponent<Collider2D>();
            data = GameDataLoader.LoadAll();
            rules = data.Stages.heroCombatRules;
            int playerLayer = LayerMask.NameToLayer("Player");
            int enemyLayer = LayerMask.NameToLayer("Enemy");
            if (playerLayer >= 0 && enemyLayer >= 0)
            {
                Physics2D.IgnoreLayerCollision(playerLayer, enemyLayer, true);
                Physics2D.IgnoreLayerCollision(enemyLayer, enemyLayer, true);
            }
            RefreshWeapon();
        }

        private void OnEnable()
        {
            movement.Jumped += OnJumped;
        }

        private void Update()
        {
            HeroCombatTime.Tick();
            if (!vitals)
                TryGetComponent(out vitals);
            RefreshWeapon();
            if (vitals && !vitals.IsAlive)
                return;

            ReadAttackInput();
            bool attacking = IsCombo || CurrentState == HeroCombatState.DashAttack ||
                CurrentState == HeroCombatState.JumpAttack;
            animator.SetFacingRight(attacking ? swingDirection.x > 0f : movement.FacingRight);

            if (HeroCombatTime.IsInHitstop)
                return;

            switch (CurrentState)
            {
                case HeroCombatState.Combo1:
                case HeroCombatState.Combo2:
                case HeroCombatState.Combo3:
                    UpdateCombo();
                    break;
                case HeroCombatState.DashAttack:
                    if (dashLunging)
                    {
                        SweepMelee();
                        if (Time.timeAsDouble >= dashLungeUntil)
                            StopDashLunge();
                    }
                    if (animator.IsFinished)
                        ResumeLocomotion();
                    break;
                case HeroCombatState.JumpAttack:
                    if (movement.IsGrounded)
                        LandPlunge();
                    break;
                case HeroCombatState.PlungeRecover:
                case HeroCombatState.CallVolley:
                    if (animator.IsFinished)
                        ResumeLocomotion();
                    break;
                default:
                    SyncLocomotion();
                    break;
            }
        }

        private void OnDisable()
        {
            movement.Jumped -= OnJumped;
            ResetCombatState();
        }

        internal void ResetCombatState()
        {
            HeroCombatTime.Release(this);
            if (!movement || !animator)
                return;

            if (dashLunging)
                StopDashLunge();

            ClearAttackInput();
            hitTargets.Clear();
            movement.AttackMovementLocked = false;
            movement.JumpAllowedDuringAttack = false;
            CurrentState = HeroCombatState.Idle;
            animator.PlayClip(HeroAnimClip.Idle, true);
        }

        public void TriggerComboAttack()
        {
            if (!isActiveAndEnabled || movement.MovementLocked)
                return;

            if (IsCombo)
            {
                if (HasNextComboStep)
                    comboBufferedUntil = Time.timeAsDouble + rules.inputBufferSeconds;
                return;
            }

            if (!CanStartAttack())
                return;

            RefreshWeapon();
            if (movement.IsGrounded)
                StartCombo(0);
            else
                TriggerJumpAttack();
        }

        public void TriggerDashAttack()
        {
            if (!isActiveAndEnabled || movement.MovementLocked)
                return;

            if (IsCombo)
            {
                if (HeroCombatTime.IsInHitstop || !RecoveryCancelOpen)
                {
                    dashBufferedUntil = Time.timeAsDouble + rules.inputBufferSeconds;
                    return;
                }
            }
            else if (!CanStartAttack())
            {
                return;
            }

            RefreshWeapon();
            ClearAttackInput();
            BeginSwing();
            SetAttackState(HeroCombatState.DashAttack, HeroAnimClip.DashAttack);
            Vector2 direction = movement.FacingRight ? Vector2.right : Vector2.left;
            movement.ApplyImpulseVelocity(direction * dashSpeed);
            dashLungeUntil = Time.timeAsDouble + rules.dashLungeSeconds;
            dashLunging = true;

            WaterShockwaveBus.EmitShockwave(transform.position.x, 4.5f, 0.55f);
            WaterShockwaveBus.RaiseHeavyImpact(0.28f, direction);
        }

        public void TriggerJumpAttack()
        {
            if (!isActiveAndEnabled || movement.MovementLocked || movement.IsGrounded || HeroCombatTime.IsInHitstop)
                return;

            if (IsCombo ? !RecoveryCancelOpen : !CanStartAttack())
                return;

            RefreshWeapon();
            ClearAttackInput();
            BeginSwing();
            SetAttackState(HeroCombatState.JumpAttack, HeroAnimClip.JumpAttack);
            movement.ApplyImpulseVelocity(Vector2.down * plungeSpeed);
        }

        public void TriggerNavalVolley()
        {
            if (!isActiveAndEnabled || movement.MovementLocked || !CanStartAttack() ||
                Time.timeAsDouble < nextVolleyTime)
                return;

            RefreshWeapon();
            if ((vitals && !vitals.TrySpendForRangedVolley(requireFervorForVolley)) ||
                (!vitals && requireFervorForVolley))
                return;

            string rangedId = vitals ? vitals.EquippedRangedWeaponId : HeroVitalsAndFervor.DefaultRangedWeaponId;
            float cooldown = data.GetWeapon(rangedId)?.cooldownSec ??
                data.GetWeapon(HeroVitalsAndFervor.DefaultRangedWeaponId).cooldownSec;
            nextVolleyTime = Time.timeAsDouble + cooldown;
            ClearAttackInput();
            HeroAnimClip clip = animator.HasClip(HeroAnimClip.RangedShot) ? HeroAnimClip.RangedShot :
                animator.HasClip(HeroAnimClip.CallVolley) ? HeroAnimClip.CallVolley : HeroAnimClip.Idle;
            SetAttackState(HeroCombatState.CallVolley, clip, lastFrame: clip == HeroAnimClip.Idle ? 0 : -1);
            var velocity = movement.Body.linearVelocity;
            velocity.x = 0f;
            movement.Body.linearVelocity = velocity;

            bool facingRight = movement.FacingRight;
            Vector2 origin = transform.position;
            Vector2 targetGroundPos = origin + new Vector2(facingRight ? VolleyTargetDistance : -VolleyTargetDistance, 0f);
            NavalArcherVolleyBus.RequestVolley(origin, facingRight, targetGroundPos, gameObject, rangedId);
            WaterShockwaveBus.RaiseHeavyImpact(0.22f, Vector2.up);
        }

        // The hit resolver reports a confirmed hit so missed swings do not trigger weapon hitstop.
        public void NotifyAttackHit()
        {
            if (isActiveAndEnabled)
                HeroCombatTime.HitstopFrames(this, GetHitstopFrames());
        }

        private void ReadAttackInput()
        {
            bool dashPressed;
            bool attackPressed;
            bool volleyPressed = false;
            if (movement.UsesSimulatedInput)
            {
                movement.ConsumeSimulatedAttackInput(out dashPressed, out attackPressed);
            }
            else
            {
                var keyboard = Keyboard.current;
                var mouse = Mouse.current;
                dashPressed = keyboard != null &&
                    (keyboard.leftShiftKey.wasPressedThisFrame || keyboard.kKey.wasPressedThisFrame);
                attackPressed = (keyboard != null && keyboard.jKey.wasPressedThisFrame) ||
                    (mouse != null && mouse.leftButton.wasPressedThisFrame);
                volleyPressed = (keyboard != null && keyboard.eKey.wasPressedThisFrame) ||
                    (mouse != null && mouse.rightButton.wasPressedThisFrame);
                if (keyboard != null && keyboard.tabKey.wasPressedThisFrame && vitals && !movement.MovementLocked)
                {
                    vitals.EquippedMeleeWeaponId = vitals.EquippedMeleeWeaponId switch
                    {
                        HeroVitalsAndFervor.DefaultMeleeWeaponId => GladiusId,
                        GladiusId => BronzeAxeId,
                        _ => HeroVitalsAndFervor.DefaultMeleeWeaponId
                    };
                    RefreshWeapon();
                }
                ReadFervorInput(keyboard);
            }

            if (volleyPressed)
                TriggerNavalVolley();
            else if (dashPressed)
                TriggerDashAttack();
            else if (attackPressed)
                TriggerComboAttack();
        }

        private bool CanStartAttack()
        {
            return !HeroCombatTime.IsInHitstop && (CurrentState == HeroCombatState.Idle ||
                CurrentState == HeroCombatState.Run || CurrentState == HeroCombatState.Jump ||
                (CurrentState == HeroCombatState.CallVolley && animator.IsFinished));
        }

        private void StartCombo(int step)
        {
            int clipLength = animator.GetClipLength(HeroAnimClip.Combo30);
            int firstFrame = GetComboBoundary(clipLength, step);
            int lastFrame = Mathf.Max(firstFrame, GetComboBoundary(clipLength, step + 1) - 1);
            comboCancelAtFrame = Mathf.Min(firstFrame + ComboCancelFrame, lastFrame);
            comboHitAtFrame = firstFrame + Mathf.Max(0, lastFrame - firstFrame) / 3;
            comboSwept = false;
            BeginSwing();
            SetAttackState((HeroCombatState)((int)HeroCombatState.Combo1 + step), HeroAnimClip.Combo30,
                firstFrame, lastFrame);

            Vector2 velocity = movement.Body.linearVelocity;
            velocity.x = 0f;
            movement.ApplyImpulseVelocity(velocity);
        }

        private int GetComboBoundary(int clipLength, int step)
        {
            if (clipLength == 16 && comboStepCount == 2 && step == 1)
                return 7; // The legacy two-hit clip includes two extra frames of final recovery.

            return step * clipLength / comboStepCount;
        }

        private void UpdateCombo()
        {
            int frame = animator.CurrentFrameIndex;
            if (frame >= comboHitAtFrame && (!comboSwept || frame <= comboCancelAtFrame))
            {
                comboSwept = true;
                if (SweepMelee())
                    return;
            }

            movement.JumpAllowedDuringAttack = RecoveryCancelOpen;
            double now = Time.timeAsDouble;
            if (RecoveryCancelOpen && now <= dashBufferedUntil && !movement.MovementLocked)
            {
                TriggerDashAttack();
                return;
            }

            if (!animator.IsFinished)
                return;

            if (HasNextComboStep && now <= comboBufferedUntil && !movement.MovementLocked)
            {
                comboBufferedUntil = double.NegativeInfinity;
                StartCombo(ComboIndex + 1);
            }
            else
            {
                ResumeLocomotion();
            }
        }

        private void OnJumped()
        {
            ResumeLocomotion();
        }

        private void StopDashLunge()
        {
            dashLunging = false;
            Vector2 velocity = movement.Body.linearVelocity;
            velocity.x = 0f;
            movement.ApplyImpulseVelocity(velocity);
        }

        private void LandPlunge()
        {
            movement.ApplyImpulseVelocity(Vector2.zero);
            if (!SweepMelee())
                HeroCombatTime.Hitstop(this, rules.plungeWhiffHitstopSeconds);
            CurrentState = HeroCombatState.PlungeRecover;
            WaterShockwaveBus.EmitShockwave(transform.position.x, 8.5f, 1.15f);
            WaterShockwaveBus.RaiseHeavyImpact(0.75f, Vector2.down);
        }

        private void SetAttackState(HeroCombatState state, HeroAnimClip clip, int firstFrame = 0, int lastFrame = -1)
        {
            CurrentState = state;
            movement.AttackMovementLocked = true;
            movement.JumpAllowedDuringAttack = false;
            animator.SetFacingRight(movement.FacingRight);
            animator.PlayClip(clip, false, firstFrame, lastFrame);
        }

        private void ResumeLocomotion()
        {
            if (dashLunging)
                StopDashLunge();

            ClearAttackInput();
            movement.AttackMovementLocked = false;
            movement.JumpAllowedDuringAttack = false;
            SyncLocomotion();
        }

        private void ClearAttackInput()
        {
            comboBufferedUntil = double.NegativeInfinity;
            dashBufferedUntil = double.NegativeInfinity;
        }

        private void SyncLocomotion()
        {
            HeroCombatState state = HeroCombatState.Jump;
            if (movement.IsGrounded)
                state = movement.HorizontalInput == 0f ? HeroCombatState.Idle : HeroCombatState.Run;

            if (state == CurrentState)
                return;

            CurrentState = state;
            switch (state)
            {
                case HeroCombatState.Jump:
                    animator.PlayClip(HeroAnimClip.Jump, false);
                    break;
                case HeroCombatState.Run:
                    animator.PlayClip(HeroAnimClip.Run, true);
                    break;
                default:
                    animator.PlayClip(HeroAnimClip.Idle, true);
                    break;
            }
        }

        private void ReadFervorInput(Keyboard keyboard)
        {
            if (!vitals || keyboard == null || movement.MovementLocked || HeroCombatTime.IsInHitstop)
                return;

            if (keyboard.qKey.wasPressedThisFrame || keyboard.digit1Key.wasPressedThisFrame)
                vitals.TryCastHeal();
            else if (keyboard.rKey.wasPressedThisFrame || keyboard.digit2Key.wasPressedThisFrame)
                vitals.TryCastWeaponEnchant();
            else if (keyboard.cKey.wasPressedThisFrame || keyboard.digit3Key.wasPressedThisFrame)
                vitals.TryCastLinebreaker();
            else if (keyboard.vKey.wasPressedThisFrame || keyboard.digit4Key.wasPressedThisFrame)
                vitals.TryCastAresEdict();
        }

        private void RefreshWeapon()
        {
            string id = vitals ? vitals.EquippedMeleeWeaponId : HeroVitalsAndFervor.DefaultMeleeWeaponId;
            string rangedId = vitals ? vitals.EquippedRangedWeaponId : HeroVitalsAndFervor.DefaultRangedWeaponId;
            // Finish a committed move with the same weapon data and frame ranges it started with.
            if ((id != loadedMeleeId || rangedId != loadedRangedId || comboStepCount == 0) &&
                (CurrentState <= HeroCombatState.Jump ||
                    (CurrentState == HeroCombatState.CallVolley && animator.IsFinished)))
            {
                equippedMelee = data.GetWeapon(id);
                loadedMeleeId = id;
                loadedRangedId = rangedId;
                int maxComboSteps = (int)HeroCombatState.Combo3 - (int)HeroCombatState.Combo1 + 1;
                comboStepCount = Mathf.Clamp(equippedMelee?.comboMultipliers?.Length ?? 1, 1, maxComboSteps);
                if (movesetLibrary)
                    movesetLibrary.ApplyForWeapon(equippedMelee, data.GetWeapon(rangedId), animator);
            }

            float baseSpeed = equippedMelee != null && equippedMelee.attackSpeed > 0f ? equippedMelee.attackSpeed : 1f;
            animator.ComboSpeedMultiplier = baseSpeed * (vitals ? vitals.ActiveAttackSpeedMultiplier : 1f);
        }

        private void BeginSwing()
        {
            hitTargets.Clear();
            swingDirection = movement.FacingRight ? Vector2.right : Vector2.left;
        }

        private int GetHitstopFrames()
        {
            var frames = equippedMelee?.hitstopFrames;
            if (frames == null || frames.Length == 0)
                return 0;

            int index;
            if (IsCombo)
                index = ComboIndex;
            else if (CurrentState == HeroCombatState.JumpAttack)
                index = frames.Length - 1;
            else if (CurrentState == HeroCombatState.DashAttack)
                index = 0;
            else
                return 0;

            return frames[Mathf.Min(index, frames.Length - 1)];
        }

        private bool SweepMelee()
        {
            WeaponData weapon = equippedMelee;
            if (weapon == null || weapon.rangePx <= 0)
                return false;

            if (!enemyFilterInitialized)
            {
                enemyFilter = new ContactFilter2D { useTriggers = true };
                enemyFilter.SetLayerMask(LayerMask.GetMask("Enemy"));
                enemyFilterInitialized = true;
            }

            float range = weapon.rangePx / PixelsPerUnit;
            Bounds bounds = heroCollider ? heroCollider.bounds : new Bounds(transform.position, Vector3.one);
            Vector2 origin = bounds.center;
            Vector2 center = origin + swingDirection * range * 0.5f;
            Vector2 size = new Vector2(range, Mathf.Min(range, bounds.size.y));
            int count = Physics2D.OverlapBox(center, size, 0f, enemyFilter, meleeHits);
            if (count == 0)
                return false;

            float[] multipliers = weapon.comboMultipliers;
            float comboMultiplier = 1f;
            if (multipliers != null && multipliers.Length > 0)
            {
                int last = multipliers.Length - 1;
                if (IsCombo)
                    comboMultiplier = multipliers[Mathf.Min(ComboIndex, last)];
                else
                    comboMultiplier = CurrentState == HeroCombatState.JumpAttack ? multipliers[last] : multipliers[0];
            }
            int level = vitals ? vitals.MeleeUpgradeLevel : 0;
            float enchantMultiplier = vitals ? vitals.ActiveMeleeDamageMultiplier : 1f;
            int scaledDamage = WeaponUpgradeCalculator.ComputeScaledDamage(weapon, level, data.Weapons.blacksmithRules);
            int damage = Mathf.Max(1, Mathf.RoundToInt(scaledDamage * comboMultiplier * enchantMultiplier));
            var payload = new DamagePayload(damage, weapon.poiseBreak, swingDirection, rules.meleeKnockbackImpulse,
                false, weapon.fervorGainPerHit, GetHitstopFrames(), gameObject, true);

            bool applied = false;
            for (int i = 0; i < count; i++)
            {
                if (!meleeHits[i])
                    continue;
                IDamageable target = meleeHits[i].GetComponentInParent<IDamageable>();
                if (target is not Component component || !component || !target.IsAlive ||
                    !hitTargets.Add(component.GetEntityId()))
                    continue;

                if (!target.ApplyDamage(payload).Applied)
                    continue;

                applied = true;
                NotifyAttackHit();
                if (vitals)
                    vitals.Fervor.AddPoints(payload.FervorGainOnHit);
                WaterShockwaveBus.RaiseHeavyImpact(rules.meleeHitCameraShake, swingDirection);
            }

            return applied;
        }
    }
}
