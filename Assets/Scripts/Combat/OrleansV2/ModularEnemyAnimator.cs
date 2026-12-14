#nullable disable

using System;
using UnityEngine;

namespace EpochOfWar.Combat.OrleansV2
{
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
        [SerializeField] private float fps = 12f;

        private Sprite[] currentClip;
        private bool currentLoop = true;
        private float clipAge;
        private bool deathLocked;

        public Sprite[] IdleFrames => idleFrames;
        public Sprite[] WalkFrames => walkFrames;
        public Sprite[] AttackFrames => attackFrames;
        public Sprite[] VentFrames => ventFrames;
        public Sprite[] HurtFrames => hurtFrames;
        public Sprite[] DeathFrames => deathFrames;

        private void Awake()
        {
            if (!targetRenderer)
                targetRenderer = GetComponent<SpriteRenderer>() ?? GetComponentInChildren<SpriteRenderer>();
            if (idleFrames.Length > 0)
                Play(idleFrames, true);
        }

        public void PlayIdle() => Play(idleFrames, true);
        public void PlayWalk() => Play(walkFrames.Length > 0 ? walkFrames : idleFrames, true);
        public void PlayAttack() => Play(attackFrames.Length > 0 ? attackFrames : idleFrames, false);
        public void PlayVent() => Play(ventFrames.Length > 0 ? ventFrames : hurtFrames, true);
        public void PlayHurt() => Play(hurtFrames.Length > 0 ? hurtFrames : idleFrames, false);

        public void PlayDeath()
        {
            deathLocked = true;
            Play(deathFrames.Length > 0 ? deathFrames : hurtFrames, false, forceRestart: true);
        }

        private void Play(Sprite[] frames, bool loop, bool forceRestart = false)
        {
            if (frames == null || frames.Length == 0)
                return;
            if (deathLocked && !forceRestart && frames != deathFrames)
                return;
            if (!forceRestart && currentClip == frames && currentLoop == loop)
                return;
            currentClip = frames;
            currentLoop = loop;
            clipAge = 0f;
            if (targetRenderer)
                targetRenderer.sprite = frames[0];
        }

        private void Update()
        {
            if (!targetRenderer || currentClip == null || currentClip.Length == 0)
                return;
            clipAge += Time.deltaTime;
            int idx = Mathf.FloorToInt(clipAge * Mathf.Max(1f, fps));
            if (currentLoop)
                idx %= currentClip.Length;
            else
                idx = Mathf.Min(idx, currentClip.Length - 1);
            targetRenderer.sprite = currentClip[idx];
        }
    }
}
