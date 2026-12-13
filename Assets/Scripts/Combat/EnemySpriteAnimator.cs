#nullable disable

using EpochOfWar.Core;
using UnityEngine;

namespace EpochOfWar.Combat
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(EnemyUnitController), typeof(SpriteRenderer))]
    public sealed class EnemySpriteAnimator : MonoBehaviour
    {
        [SerializeField] private Sprite[] idleFrames = null;
        [SerializeField] private Sprite[] walkFrames = null;
        [SerializeField] private Sprite[] attackFrames = null;
        [SerializeField] private Sprite[] hurtFrames = null;
        [SerializeField] private Sprite[] deathFrames = null;
        [SerializeField] private Sprite[] shieldBlockFrames = null;
        [SerializeField] private Sprite[] guardFrames = null;
        [SerializeField] private Sprite[] shieldBashFrames = null;
        [SerializeField] private Sprite[] spearTripleThrustFrames = null;
        [SerializeField] private Sprite[] overheadCleaveFrames = null;
        [SerializeField] private Sprite[] imperialSweepFrames = null;
        [SerializeField] private Sprite[] staggerFrames = null;
        [SerializeField, Min(0f)] private float walkCyclePixels = 0f;

        private EnemyUnitController unit;
        private SpriteRenderer spriteRenderer;
        private EnemyAiState previousState;
        private EnemyMoveId reactionMove;
        private EnemyReactionId reaction;
        private float reactionSeconds;
        private float stateSeconds;
        private float previousX;
        private float walkPixels;
        private bool hasWalkPose;
        private bool hasWarCryTint;

        private void Awake()
        {
            unit = GetComponent<EnemyUnitController>();
            spriteRenderer = GetComponent<SpriteRenderer>();
        }

        private void OnEnable()
        {
            unit.OnReactionTriggered += OnReaction;
            previousState = unit.CurrentState;
            previousX = transform.position.x;
            stateSeconds = 0f;
            walkPixels = 0f;
            hasWalkPose = false;
            reaction = EnemyReactionId.None;
        }

        private void OnDisable()
        {
            unit.OnReactionTriggered -= OnReaction;
            UpdateWarCryTint(false);
        }

        private void OnReaction(EnemyReactionId value)
        {
            reaction = value;
            reactionMove = unit.ActiveMove;
            reactionSeconds = 0f;
        }

        private void LateUpdate()
        {
            EnemyAiState state = unit.CurrentState;
            if (state != previousState)
            {
                stateSeconds = 0f;
                previousState = state;
            }
            else
            {
                stateSeconds += Time.deltaTime;
            }
            reactionSeconds += Time.deltaTime;

            EnemyData enemy = unit.AnimationData;
            EnemyCombatRules combat = unit.CombatRules;
            EnemyAnimationRules animation = combat.animation;
            UpdateWalkDistance(enemy, animation);
            spriteRenderer.flipX = !unit.FacingRight;
            UpdateWarCryTint(state != EnemyAiState.Dead && unit.IsWarCryBuffed);

            if (state == EnemyAiState.Dead)
            {
                float duration = enemy.isElite ? animation.eliteDeathSeconds : enemy.role switch
                {
                    "HighGroundRanged" => animation.archerDeathSeconds,
                    "ScaffoldSkirmisher" => animation.skirmisherDeathSeconds,
                    _ => animation.deathSeconds
                };
                PlayTimed(deathFrames, stateSeconds, duration, false);
                return;
            }

            if (state == EnemyAiState.Staggered)
            {
                PlayTimed(OrFallback(staggerFrames, hurtFrames), stateSeconds, combat.staggerSeconds, false);
                return;
            }

            if (reactionMove != unit.ActiveMove || (state == EnemyAiState.Attack && unit.IsContactPose))
                reaction = EnemyReactionId.None;

            if (TryPlayReaction(combat))
                return;

            if (unit.IsGuarding && HasFrames(guardFrames))
            {
                PlayTimed(guardFrames, unit.MoveElapsedSeconds, unit.MoveDurationSeconds, false);
                return;
            }

            if (unit.ActiveMove != EnemyMoveId.None)
            {
                Sprite[] moveFrames = unit.ActiveMove switch
                {
                    EnemyMoveId.ShieldBash => shieldBashFrames,
                    EnemyMoveId.SpearTripleThrust => spearTripleThrustFrames,
                    EnemyMoveId.OverheadCleave => overheadCleaveFrames,
                    EnemyMoveId.ImperialSweep => imperialSweepFrames,
                    _ => attackFrames
                };
                if (ShowFrame(OrFallback(moveFrames, attackFrames), unit.CurrentMoveFrame))
                    return;
            }

            if (unit.IsWalking && hasWalkPose && HasFrames(walkFrames))
            {
                float cycle = GetWalkCycle(enemy, animation);
                ShowFrame(walkFrames, Mathf.FloorToInt(walkPixels / cycle * walkFrames.Length));
                return;
            }

            float idleDuration = enemy.role switch
            {
                "Polearm" => animation.spearmanIdleSeconds,
                "ScaffoldSkirmisher" => animation.skirmisherIdleSeconds,
                _ => animation.idleSeconds
            };
            PlayTimed(idleFrames, stateSeconds, idleDuration, true);
        }

        private void UpdateWarCryTint(bool active)
        {
            if (!active && !hasWarCryTint)
                return;

            hasWarCryTint = active;
            if (!spriteRenderer || !unit)
                return;

            Color tint = unit.StateTint;
            if (active)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 8f);
                tint *= Color.Lerp(new Color(0.87f, 1f, 0.88f), new Color(1f, 0.97f, 0.72f), pulse);
            }
            spriteRenderer.color = tint;
        }

        private void UpdateWalkDistance(EnemyData enemy, EnemyAnimationRules animation)
        {
            float x = transform.position.x;
            float distance = Mathf.Abs(x - previousX);
            previousX = x;
            if (!unit.IsWalking)
            {
                hasWalkPose = false;
                walkPixels = 0f;
                return;
            }

            if (distance > 0.001f)
            {
                hasWalkPose = true;
                walkPixels = (walkPixels + distance * EnemyUnitController.PixelsPerUnit) % GetWalkCycle(enemy, animation);
            }
        }

        private float GetWalkCycle(EnemyData enemy, EnemyAnimationRules animation)
        {
            if (walkCyclePixels > 0f)
                return walkCyclePixels;

            return enemy.isElite ? animation.eliteWalkCyclePixels : enemy.role == "ScaffoldSkirmisher"
                ? animation.skirmisherWalkCyclePixels : animation.regularWalkCyclePixels;
        }

        private bool TryPlayReaction(EnemyCombatRules combat)
        {
            if (reaction != EnemyReactionId.Hurt && reaction != EnemyReactionId.ShieldBlock)
                return false;

            bool block = reaction == EnemyReactionId.ShieldBlock;
            float duration = block ? combat.animation.blockVisualSeconds : combat.animation.hurtVisualSeconds;
            if (reactionSeconds >= duration)
            {
                reaction = EnemyReactionId.None;
                return false;
            }

            Sprite[] frames = block ? OrFallback(shieldBlockFrames, guardFrames) : hurtFrames;
            if (!HasFrames(frames))
                return false;

            float recoil = block ? combat.guardRecoilSeconds : combat.hurtRecoilSeconds;
            int recoilFrames = Mathf.Min(3, frames.Length);
            int index = reactionSeconds < recoil
                ? Mathf.FloorToInt(reactionSeconds / recoil * recoilFrames)
                : recoilFrames + Mathf.FloorToInt((reactionSeconds - recoil) / (duration - recoil)
                    * (frames.Length - recoilFrames));
            return ShowFrame(frames, index);
        }

        private void PlayTimed(Sprite[] frames, float elapsed, float duration, bool loop)
        {
            if (!HasFrames(frames))
                return;

            float progress = elapsed / duration;
            if (loop)
                progress %= 1f;
            ShowFrame(frames, Mathf.FloorToInt(progress * frames.Length));
        }

        private bool ShowFrame(Sprite[] frames, int index)
        {
            if (!HasFrames(frames))
                return false;

            Sprite frame = frames[Mathf.Clamp(index, 0, frames.Length - 1)];
            if (!frame)
                return false;

            if (spriteRenderer.sprite != frame)
                spriteRenderer.sprite = frame;
            return true;
        }

        private static bool HasFrames(Sprite[] frames) => frames != null && frames.Length > 0;

        private static Sprite[] OrFallback(Sprite[] frames, Sprite[] fallback) => HasFrames(frames) ? frames : fallback;
    }
}
