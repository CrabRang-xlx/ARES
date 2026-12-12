#nullable disable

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
        PlungeRecover
    }

    [DisallowMultipleComponent]
    [RequireComponent(typeof(HeroMovementController), typeof(HeroAnimatorDriver))]
    public sealed class HeroCombatController : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float dashSpeed = 14f;
        [SerializeField, Min(0f)] private float dashLungeSeconds = 0.13f;
        [SerializeField, Min(0f)] private float plungeSpeed = 22f;

        private const double InputBufferSeconds = 0.12d;
        private const int ComboStepFrames = 10;
        private const int ComboCancelFrame = 6;
        private const float HitstopFramesPerSecond = 60f;
        private const float PlungeHitstopSeconds = 0.06f;

        private static HeroCombatController hitstopOwner;
        private static double hitstopUntil;
        private static float resumeTimeScale;

        private HeroMovementController movement;
        private HeroAnimatorDriver animator;
        private int[] weaponHitstopFrames;
        private double comboBufferedUntil = double.NegativeInfinity;
        private double dashBufferedUntil = double.NegativeInfinity;
        private double dashLungeUntil;
        private bool dashLunging;

        public HeroCombatState CurrentState { get; private set; }

        private bool IsCombo => CurrentState >= HeroCombatState.Combo1 && CurrentState <= HeroCombatState.Combo3;
        private int ComboIndex => (int)CurrentState - (int)HeroCombatState.Combo1;
        private bool RecoveryCancelOpen =>
            animator.CurrentFrameIndex >= ComboIndex * ComboStepFrames + ComboCancelFrame;

        private void Awake()
        {
            movement = GetComponent<HeroMovementController>();
            animator = GetComponent<HeroAnimatorDriver>();

            var weapon = GameDataLoader.LoadAll().GetWeapon("wep_e1_pilum");
            if (weapon != null)
            {
                if (weapon.attackSpeed > 0f)
                    animator.ComboSpeedMultiplier = weapon.attackSpeed;
                weaponHitstopFrames = weapon.hitstopFrames;
            }
        }

        private void OnEnable()
        {
            movement.Jumped += OnJumped;
        }

        private void Update()
        {
            if (hitstopOwner == this && Time.unscaledTimeAsDouble >= hitstopUntil)
                EndHitstop();

            ReadAttackInput();
            animator.SetFacingRight(movement.FacingRight);

            if (hitstopOwner)
                return;

            switch (CurrentState)
            {
                case HeroCombatState.Combo1:
                case HeroCombatState.Combo2:
                case HeroCombatState.Combo3:
                    UpdateCombo();
                    break;
                case HeroCombatState.DashAttack:
                    if (dashLunging && Time.timeAsDouble >= dashLungeUntil)
                        StopDashLunge();
                    if (animator.IsFinished)
                        ResumeLocomotion();
                    break;
                case HeroCombatState.JumpAttack:
                    if (movement.IsGrounded)
                        LandPlunge();
                    break;
                case HeroCombatState.PlungeRecover:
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
            if (dashLunging)
                StopDashLunge();
            if (hitstopOwner == this)
                EndHitstop();

            ClearAttackInput();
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
                if (CurrentState != HeroCombatState.Combo3)
                    comboBufferedUntil = Time.timeAsDouble + InputBufferSeconds;
                return;
            }

            if (!CanStartAttack())
                return;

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
                if (hitstopOwner || !RecoveryCancelOpen)
                {
                    dashBufferedUntil = Time.timeAsDouble + InputBufferSeconds;
                    return;
                }
            }
            else if (!CanStartAttack())
            {
                return;
            }

            ClearAttackInput();
            SetAttackState(HeroCombatState.DashAttack, HeroAnimClip.DashAttack);
            Vector2 direction = movement.FacingRight ? Vector2.right : Vector2.left;
            movement.ApplyImpulseVelocity(direction * dashSpeed);
            dashLungeUntil = Time.timeAsDouble + dashLungeSeconds;
            dashLunging = true;

            WaterShockwaveBus.EmitShockwave(transform.position.x, 4.5f, 0.55f);
            WaterShockwaveBus.RaiseHeavyImpact(0.28f, direction);
        }

        public void TriggerJumpAttack()
        {
            if (!isActiveAndEnabled || movement.MovementLocked || movement.IsGrounded || hitstopOwner)
                return;

            if (IsCombo ? !RecoveryCancelOpen : !CanStartAttack())
                return;

            ClearAttackInput();
            SetAttackState(HeroCombatState.JumpAttack, HeroAnimClip.JumpAttack);
            movement.ApplyImpulseVelocity(Vector2.down * plungeSpeed);
        }

        // The hit resolver reports a confirmed hit so missed swings do not trigger weapon hitstop.
        public void NotifyAttackHit()
        {
            if (!isActiveAndEnabled || weaponHitstopFrames == null)
                return;

            int hitIndex;
            if (IsCombo)
                hitIndex = ComboIndex;
            else if (CurrentState == HeroCombatState.DashAttack)
                hitIndex = 0;
            else if (CurrentState == HeroCombatState.JumpAttack)
                hitIndex = (int)HeroCombatState.Combo3 - (int)HeroCombatState.Combo1;
            else
                return;

            if (hitIndex < weaponHitstopFrames.Length)
                BeginHitstop(weaponHitstopFrames[hitIndex] / HitstopFramesPerSecond);
        }

        private void ReadAttackInput()
        {
            bool dashPressed;
            bool attackPressed;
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
            }

            if (dashPressed)
                TriggerDashAttack();
            else if (attackPressed)
                TriggerComboAttack();
        }

        private bool CanStartAttack()
        {
            return !hitstopOwner && (CurrentState == HeroCombatState.Idle ||
                CurrentState == HeroCombatState.Run || CurrentState == HeroCombatState.Jump);
        }

        private void StartCombo(int step)
        {
            int firstFrame = step * ComboStepFrames;
            SetAttackState((HeroCombatState)((int)HeroCombatState.Combo1 + step), HeroAnimClip.Combo30,
                firstFrame, firstFrame + ComboStepFrames - 1);

            Vector2 velocity = movement.Body.linearVelocity;
            velocity.x = 0f;
            movement.ApplyImpulseVelocity(velocity);
        }

        private void UpdateCombo()
        {
            movement.JumpAllowedDuringAttack = RecoveryCancelOpen;
            double now = Time.timeAsDouble;
            if (RecoveryCancelOpen && now <= dashBufferedUntil && !movement.MovementLocked)
            {
                TriggerDashAttack();
                return;
            }

            if (!animator.IsFinished)
                return;

            if (CurrentState != HeroCombatState.Combo3 && now <= comboBufferedUntil && !movement.MovementLocked)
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
            CurrentState = HeroCombatState.PlungeRecover;
            movement.ApplyImpulseVelocity(Vector2.zero);
            BeginHitstop(PlungeHitstopSeconds);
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

        private void BeginHitstop(float seconds)
        {
            if (seconds <= 0f)
                return;

            double end = Time.unscaledTimeAsDouble + seconds;
            if (hitstopOwner)
            {
                if (end > hitstopUntil)
                    hitstopUntil = end;
                return;
            }

            if (Time.timeScale <= 0f)
                return;

            hitstopOwner = this;
            hitstopUntil = end;
            resumeTimeScale = Time.timeScale;
            Time.timeScale = 0f;
        }

        private static void EndHitstop()
        {
            if (Time.timeScale == 0f)
                Time.timeScale = resumeTimeScale;

            hitstopOwner = null;
        }
    }
}
