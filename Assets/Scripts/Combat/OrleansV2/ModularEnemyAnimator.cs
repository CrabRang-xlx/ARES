#nullable disable

using System;
using EpochOfWar.Combat.Modular;
using EpochOfWar.Core;
using UnityEngine;

namespace EpochOfWar.Combat.OrleansV2
{
    /// <summary>
    /// Sheet animator for ModularEnemyActor. Hurt/Death are driven by actor events so every hit reads on screen,
    /// and Attack locks busyRemaining for the full clip duration so Walk/Idle never truncate the strike follow-through.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ModularEnemyAnimator : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer targetRenderer;
        [SerializeField] private Sprite[] idleFrames = Array.Empty<Sprite>();
        [SerializeField] private Sprite[] walkFrames = Array.Empty<Sprite>();
        [SerializeField] private Sprite[] attackFrames = Array.Empty<Sprite>();
        [SerializeField] private Sprite[] ventFrames = Array.Empty<Sprite>();
        [SerializeField] private Sprite[] hurtFrames = Array.Empty<Sprite>();
        [SerializeField] private Sprite[] deathFrames = Array.Empty<Sprite>();
        [SerializeField] private float fps = 14f;
        [SerializeField] private float hurtFps = 20f;
        [SerializeField] private float hurtLockSec = 0.35f;

        private Sprite[] currentClip;
        private bool currentLoop = true;
        private float currentFps = 14f;
        private float clipAge;
        private float busyRemaining;
        private int currentFrameIndex;
        private bool deathLocked;
        private bool venting;
        private bool attacking;
        private ModularEnemyActor actor;

        public Sprite[] IdleFrames => idleFrames;
        public Sprite[] WalkFrames => walkFrames;
        public Sprite[] AttackFrames => attackFrames;
        public Sprite[] VentFrames => ventFrames;
        public Sprite[] HurtFrames => hurtFrames;
        public Sprite[] DeathFrames => deathFrames;
        public Sprite[] CurrentClip => currentClip;
        public int CurrentFrameIndex => currentFrameIndex;
        public bool IsBusy => busyRemaining > 0f;

        public void ConfigureClipsForTests(SpriteRenderer sr, Sprite[] idle, Sprite[] walk, Sprite[] attack,
            Sprite[] hurt = null, Sprite[] death = null, Sprite[] vent = null, float clipFps = 14f)
        {
            targetRenderer = sr;
            idleFrames = idle ?? Array.Empty<Sprite>();
            walkFrames = walk ?? Array.Empty<Sprite>();
            attackFrames = attack ?? Array.Empty<Sprite>();
            hurtFrames = hurt ?? Array.Empty<Sprite>();
            deathFrames = death ?? Array.Empty<Sprite>();
            ventFrames = vent ?? Array.Empty<Sprite>();
            fps = Mathf.Max(1f, clipFps);
            if (idleFrames.Length > 0)
                Play(idleFrames, true, fps, force: true, restart: true);
        }

        private void Awake()
        {
            if (!targetRenderer)
                targetRenderer = GetComponent<SpriteRenderer>() ?? GetComponentInChildren<SpriteRenderer>();
            actor = GetComponent<ModularEnemyActor>();
            if (actor)
            {
                actor.Damaged += OnDamaged;
                actor.Killed += PlayDeath;
            }
            if (idleFrames.Length > 0)
                Play(idleFrames, true, fps, force: true);
        }

        private void OnDestroy()
        {
            if (actor)
            {
                actor.Damaged -= OnDamaged;
                actor.Killed -= PlayDeath;
            }
        }

        private void OnDamaged(DamageResult result)
        {
            if (!result.Killed)
                PlayHurt();
        }

        public void PlayIdle(bool force = false)
        {
            if (force)
            {
                venting = false;
                attacking = false;
                busyRemaining = 0f;
            }
            else if (venting)
            {
                return;
            }
            Play(idleFrames, true, fps, force: force);
        }

        public void PlayWalk()
        {
            if (venting)
                return;
            Play(walkFrames.Length > 0 ? walkFrames : idleFrames, true, fps);
        }

        public float PlayAttack(float desiredDurationSec = 0f)
        {
            venting = false;
            attacking = true;
            Sprite[] clip = attackFrames.Length > 0 ? attackFrames : idleFrames;
            float clipFps = fps;
            if (desiredDurationSec > 0.05f && clip != null && clip.Length > 0)
                clipFps = Mathf.Clamp(clip.Length / desiredDurationSec, 5f, 36f);
            Play(clip, false, clipFps, force: true, restart: true);
            float duration = clip != null && clip.Length > 0 ? clip.Length / Mathf.Max(1f, currentFps) : 0f;
            busyRemaining = duration;
            return duration;
        }

        public void PlayVent()
        {
            if (deathLocked)
                return;
            venting = true;
            attacking = false;
            busyRemaining = 0f;
            Play(ventFrames.Length > 0 ? ventFrames : hurtFrames, true, fps, force: true);
        }

        public void EndVent()
        {
            if (!venting)
                return;
            venting = false;
            busyRemaining = 0f;
            Play(idleFrames, true, fps, force: true);
        }

        public void PlayHurt()
        {
            if (deathLocked || venting || hurtFrames.Length == 0)
                return;
            // Never overwrite an active attack swing with Hurt on unstaggered/elite enemies (rely on red hurt flash instead).
            if (attacking && busyRemaining > 0f && (!actor || !actor.IsStaggered))
                return;
            attacking = false;
            Play(hurtFrames, false, hurtFps, force: true, restart: true);
            float clipDur = hurtFrames.Length / Mathf.Max(1f, hurtFps);
            busyRemaining = Mathf.Min(hurtLockSec, clipDur);
        }

        public void PlayDeath()
        {
            if (deathLocked)
                return;
            deathLocked = true;
            venting = false;
            attacking = false;
            busyRemaining = 0f;
            Sprite[] clip = deathFrames.Length > 0 ? deathFrames : hurtFrames;
            if (clip == null || clip.Length == 0)
            {
                currentClip = null;
                return;
            }
            Play(clip, false, fps, force: true, restart: true);
        }

        private void Play(Sprite[] frames, bool loop, float clipFps, bool force = false, bool restart = false)
        {
            if (frames == null || frames.Length == 0)
                return;
            if (deathLocked && frames != deathFrames && !(deathFrames.Length == 0 && frames == hurtFrames))
                return;
            if (!force && busyRemaining > 0f)
                return;
            if (!restart && currentClip == frames && currentLoop == loop)
                return;
            currentClip = frames;
            currentLoop = loop;
            currentFps = Mathf.Max(1f, clipFps);
            clipAge = 0f;
            currentFrameIndex = 0;
            if (targetRenderer && frames[0])
                targetRenderer.sprite = frames[0];
        }

        private void Update()
        {
            if (!deathLocked && actor && !actor.IsAlive)
                PlayDeath();
            StepAnimator(deathLocked ? Time.unscaledDeltaTime : Time.deltaTime);
        }

        public void StepAnimator(float dt)
        {
            if (dt <= 0f)
                return;
            if (busyRemaining > 0f)
            {
                busyRemaining = Mathf.Max(0f, busyRemaining - dt);
                if (busyRemaining <= 0f)
                    attacking = false;
            }
            if (currentClip == null || currentClip.Length == 0)
                return;
            clipAge += dt;
            int idx = Mathf.FloorToInt(clipAge * currentFps);
            if (currentLoop)
                idx %= currentClip.Length;
            else
                idx = Mathf.Min(idx, currentClip.Length - 1);
            currentFrameIndex = idx;
            if (targetRenderer && currentClip[idx])
                targetRenderer.sprite = currentClip[idx];
        }
    }
}
