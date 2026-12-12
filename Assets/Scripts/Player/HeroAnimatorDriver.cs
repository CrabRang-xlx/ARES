#nullable disable

using UnityEngine;

namespace EpochOfWar.Player
{
    [DefaultExecutionOrder(-50)]
    [DisallowMultipleComponent]
    public sealed class HeroAnimatorDriver : MonoBehaviour
    {
        public Sprite[] idleFrames;
        public Sprite[] runFrames;
        public Sprite[] dashAttackFrames;
        public Sprite[] jumpFrames;
        public Sprite[] jumpAttackFrames;
        public Sprite[] combo30Frames;
        public Sprite[] callVolleyFrames;
        public SpriteRenderer targetRenderer;
        public float movesetFps = 16f;
        public float comboFps = 20f;

        private static readonly int HitFlashId = Shader.PropertyToID("_HitFlash");

        private MaterialPropertyBlock properties;
        private SpriteRenderer flashedRenderer;
        private double flashUntil;
        private double elapsedFrames;
        private int firstFrame;
        private int frameCount;
        private bool loopClip;
        private bool hasClip;

        public HeroAnimClip CurrentClip { get; private set; }
        public int CurrentFrameIndex { get; private set; }
        public bool IsFinished { get; private set; }
        public bool FacingRight { get; private set; } = true;
        public int TotalLoadedFrameCount =>
            (idleFrames?.Length ?? 0) + (runFrames?.Length ?? 0) + (dashAttackFrames?.Length ?? 0) +
            (jumpFrames?.Length ?? 0) + (jumpAttackFrames?.Length ?? 0) + (combo30Frames?.Length ?? 0) +
            (callVolleyFrames?.Length ?? 0);

        internal float ComboSpeedMultiplier { get; set; } = 1f;

        private void Awake()
        {
            properties = new MaterialPropertyBlock();
            if (!targetRenderer && !TryGetComponent(out targetRenderer))
                targetRenderer = GetComponentInChildren<SpriteRenderer>();
        }

        private void Start()
        {
            if (!hasClip)
                PlayClip(HeroAnimClip.Idle, true);
        }

        private void Update()
        {
            if (flashedRenderer && Time.unscaledTimeAsDouble >= flashUntil)
                ClearHitFlash();

            if (!hasClip || IsFinished)
                return;

            float fps = CurrentClip == HeroAnimClip.Combo30 ? comboFps * ComboSpeedMultiplier : movesetFps;
            if (fps <= 0f)
                return;

            elapsedFrames += Time.deltaTime * fps;
            if (loopClip)
            {
                elapsedFrames %= frameCount;
            }
            else if (elapsedFrames >= frameCount)
            {
                IsFinished = true;
                SetFrame(firstFrame + frameCount - 1);
                return;
            }

            int nextFrame = firstFrame + (int)elapsedFrames;
            if (nextFrame != CurrentFrameIndex)
                SetFrame(nextFrame);
        }

        private void OnDisable()
        {
            ClearHitFlash();
        }

        public int GetClipLength(HeroAnimClip clip)
        {
            var frames = GetFrames(clip);
            return frames != null && frames.Length > 0 ? frames.Length : 1;
        }

        public void PlayClip(HeroAnimClip clip, bool loop, int startFrame = 0, int endFrame = -1)
        {
            int lastFrame = GetClipLength(clip) - 1;
            firstFrame = Mathf.Clamp(startFrame, 0, lastFrame);
            int finalFrame = endFrame < 0 ? lastFrame : Mathf.Clamp(endFrame, firstFrame, lastFrame);
            frameCount = finalFrame - firstFrame + 1;
            loopClip = loop;
            elapsedFrames = 0d;
            hasClip = true;
            IsFinished = false;
            CurrentClip = clip;
            SetFrame(firstFrame);
        }

        public void SetFacingRight(bool facingRight)
        {
            FacingRight = facingRight;
            if (targetRenderer && targetRenderer.flipX == facingRight)
                targetRenderer.flipX = !facingRight;
        }

        public void TriggerHitFlash(float durationSeconds = 0.08f)
        {
            if (!targetRenderer || durationSeconds <= 0f)
                return;

            if (flashedRenderer != targetRenderer)
                ClearHitFlash();

            properties ??= new MaterialPropertyBlock();
            flashedRenderer = targetRenderer;
            flashUntil = Time.unscaledTimeAsDouble + durationSeconds;
            SetHitFlash(flashedRenderer, 1f);
        }

        private void SetFrame(int index)
        {
            CurrentFrameIndex = index;
            var frames = GetFrames(CurrentClip);
            if (targetRenderer && frames != null && index < frames.Length && frames[index])
                targetRenderer.sprite = frames[index];
        }

        private Sprite[] GetFrames(HeroAnimClip clip)
        {
            return clip switch
            {
                HeroAnimClip.Run => runFrames,
                HeroAnimClip.DashAttack => dashAttackFrames,
                HeroAnimClip.Jump => jumpFrames,
                HeroAnimClip.JumpAttack => jumpAttackFrames,
                HeroAnimClip.Combo30 => combo30Frames,
                HeroAnimClip.CallVolley => callVolleyFrames,
                _ => idleFrames
            };
        }

        private void ClearHitFlash()
        {
            if (flashedRenderer)
                SetHitFlash(flashedRenderer, 0f);

            flashedRenderer = null;
        }

        private void SetHitFlash(SpriteRenderer spriteRenderer, float value)
        {
            spriteRenderer.GetPropertyBlock(properties);
            properties.SetFloat(HitFlashId, value);
            spriteRenderer.SetPropertyBlock(properties);
        }
    }
}
