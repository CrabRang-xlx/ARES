#nullable disable

using System;
using System.Collections.Generic;
using EpochOfWar.Core;
using EpochOfWar.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EpochOfWar.Combat
{
    /// <summary>
    /// 1415 Battle of Agincourt — Era 2 Final Boss Controller ("boss_e2_agincourt"):
    /// - Phase 1 (100% -> 50% HP): Mounted on armored destrier warhorse (144x112 unified sheet)
    ///   using MountedLanceCharge, LongbowVolleyTelegraph (fired from visible flanking English
    ///   Longbow Stake Towers with generous safe dodge lanes), and WarhorseTrampleSlam.
    /// - Phase 2 (<= 50% HP): Lightning-flash dismount onto foot (96x80 monumental greatsword knight)
    ///   using DismountedGreatswordFury, MudShockSlam (staggered mud geysers + lightning), and
    ///   DenseArrowBarrage.
    /// Uses the active damage profile and arena-entry engagement lock.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AgincourtBossController : MonoBehaviour, IDamageable, INavalVolleyTarget
    {
        private enum Move
        {
            None,
            MountedLanceCharge,
            LongbowVolleyTelegraph,
            WarhorseTrampleSlam,
            DismountedGreatswordFury,
            MudShockSlam,
            DenseArrowBarrage
        }

        private sealed class Clip
        {
            private SpriteRenderer renderer;
            private Sprite[] frames;
            private float age;
            private bool loop;
            private float fps = 12f;

            public void Play(SpriteRenderer target, Sprite[] sprites, bool repeat, float framesPerSecond = 12f, bool restartIfSame = false)
            {
                if (!restartIfSame && renderer == target && ReferenceEquals(frames, sprites) && loop == repeat && frames is { Length: > 0 })
                {
                    fps = Mathf.Max(1f, framesPerSecond);
                    return;
                }
                renderer = target;
                frames = sprites;
                age = 0f;
                loop = repeat;
                fps = Mathf.Max(1f, framesPerSecond);
                Step(0f);
            }

            public void Step(float dt)
            {
                if (!renderer || frames is not { Length: > 0 })
                    return;
                age += dt;
                int index = Mathf.FloorToInt(age * fps);
                Sprite sprite = frames[loop ? index % frames.Length : Mathf.Min(index, frames.Length - 1)];
                if (sprite)
                    renderer.sprite = sprite;
            }
        }

        private sealed class Hazard
        {
            public SpriteRenderer Visual;
            public Sprite[] Frames;
            public Vector2 Start;
            public Vector2 End;
            public Vector2 HitSize;
            public Vector2 HitOffset;
            public float Duration;
            public float Arc;
            public bool AngleAlongPath;
            public bool PlayOnce;
            public int Damage;
            public float Age;
            public bool Contacted;
        }

        [SerializeField] private string bossId = "boss_e2_agincourt";
        [SerializeField] private Transform playerTarget;
        [SerializeField] private SpriteRenderer bodyRenderer;
        [SerializeField] private float arenaMinX = 224f;
        [SerializeField] private float arenaMaxX = 310f;
        [SerializeField] private float groundY = 0f;

        [Header("Phase 1 Mounted Clips (144x112)")]
        [SerializeField] private Sprite[] mountedIdleFrames;
        [SerializeField] private Sprite[] mountedChargeFrames;
        [SerializeField] private Sprite[] mountedRearCommandFrames;
        [SerializeField] private Sprite[] mountedTrampleSlamFrames;

        [Header("Phase 2 Dismounted Clips (96x80)")]
        [SerializeField] private Sprite[] footIdleFrames;
        [SerializeField] private Sprite[] footWalkFrames;
        [SerializeField] private Sprite[] footGreatswordFuryFrames;
        [SerializeField] private Sprite[] footMudSlamFrames;
        [SerializeField] private Sprite[] footHurtFrames;
        [SerializeField] private Sprite[] footDeathFrames;

        [Header("Flanking Longbow Stake Towers & VFX")]
        [SerializeField] private SpriteRenderer[] flankingLongbowTowers;
        [SerializeField] private Sprite[] longbowTowerFrames;
        [SerializeField] private Sprite[] bodkinArrowFrames;
        [SerializeField] private Sprite[] mudShockwaveFrames;
        [SerializeField] private Sprite[] mudGeyserFrames;
        [SerializeField] private Sprite[] lightningBoltFrames;
        [SerializeField] private Material vfxMaterial;

        private const float PixelSize = 1f / 16f;
        private const int TowerReleaseFrame = 5;
        private static readonly Color WarningGold = new Color32(255, 240, 172, 240);
        private static readonly Color WarningOutline = new Color32(18, 16, 26, 230);

        private readonly Clip anim = new Clip();
        private readonly List<(float time, Action action)> cues = new List<(float, Action)>();
        private readonly List<SpriteRenderer> warnings = new List<SpriteRenderer>();
        private readonly List<Hazard> hazards = new List<Hazard>();

        private BossData bossData;
        private HeroVitalsAndFervor hero;
        private Collider2D heroCollider;
        private BoxCollider2D bodyCollider;
        private Transform effectRoot;
        private bool introPlaying;
        private bool transitionPlaying;
        private int currentHp;
        private float facing = -1f;
        private float towerVolleyStarted = float.NegativeInfinity;
        private int rotationIndex;
        private Move currentMove;
        private float moveElapsed;
        private float moveDuration;
        private float recoveryLeft;
        private float hurtFlashUntil;
        private float chargeDir = -1f;
        private bool chargeActive;
        private bool chargeHitApplied;
        private float ambientVolleyTimer = 6.5f;
        private static Sprite whitePixelSprite;

        public string BossId => bossId;
        public bool IsActive { get; private set; }
        public bool IsAlive => currentHp > 0;
        public int CurrentHp => currentHp;
        public int MaxHp => bossData != null && bossData.maxHp > 0 ? bossData.maxHp : 540;
        public int CurrentPhase { get; private set; } = 1;
        public bool IsDismounted => CurrentPhase >= 2;
        public Bounds BodyBounds => bodyCollider ? bodyCollider.bounds : new Bounds(transform.position + Vector3.up * 2.4f, new Vector3(2.8f, 4.8f, 0.2f));

        private bool initialized;

        public void EnsureInitialized()
        {
            if (initialized)
                return;
            initialized = true;
            bossData = GameDataLoader.LoadAll().GetBoss(bossId);
            currentHp = MaxHp;
            if (!bodyRenderer)
                bodyRenderer = GetComponent<SpriteRenderer>() ?? GetComponentInChildren<SpriteRenderer>();
            bodyCollider = GetComponent<BoxCollider2D>();
            EnsureEffectRoot();
            PlayIdle();
        }

        private void Awake()
        {
            EnsureInitialized();
        }

        private void Start()
        {
            ResolveHero();
        }

        private void Update()
        {
            float dt = introPlaying ? Time.unscaledDeltaTime : Time.deltaTime;
            if (dt <= 0f)
                return;

            StepTowerAnimation();
            StepHazards(dt);
            UpdateHurtFlash();

            if (!IsAlive)
            {
                anim.Step(dt);
                return;
            }

            if (introPlaying)
            {
                anim.Step(dt);
                return;
            }

            if (!IsActive)
            {
                ResolveHero();
                anim.Step(dt);
                if (playerTarget && playerTarget.position.x >= arenaMinX - 0.5f &&
                    !FindAnyObjectByType<BossIntroDirector>())
                {
                    ActivateBossFight();
                }
                return;
            }

            anim.Step(dt);
            StepCues(dt);

            if (transitionPlaying)
            {
                moveElapsed += dt;
                if (moveElapsed >= moveDuration)
                {
                    transitionPlaying = false;
                    recoveryLeft = 0.45f;
                    PlayIdle();
                }
                return;
            }

            // Periodic ambient English longbow harassment from visible flanking towers
            ambientVolleyTimer -= dt;
            if (ambientVolleyTimer <= 0f && currentMove != Move.LongbowVolleyTelegraph && currentMove != Move.DenseArrowBarrage)
            {
                ambientVolleyTimer = CurrentPhase >= 2 ? 7.0f : 9.2f;
                TriggerFlankingTowerSalvo(2, aimAtPlayer: true);
            }

            if (currentMove != Move.None)
            {
                StepActiveMove(dt);
                return;
            }

            recoveryLeft -= dt;
            if (recoveryLeft > 0f)
            {
                AdvanceTowardHero(dt, CurrentPhase >= 2 ? 4.4f : 2.6f);
                return;
            }

            BeginNextMove();
        }

        public void SetIntroPlaying(bool playing)
        {
            introPlaying = playing;
            if (playing)
                PlayIdle();
        }

        public void PlayIntroPreBeat()
        {
            FaceTowardHero();
            TriggerFlankingTowerSalvo(0, aimAtPlayer: false); // Flanking English longbowmen visibly draw bows!
            SpawnLightningStrike(Mathf.Clamp(arenaMinX + 14f, arenaMinX + 4f, arenaMaxX - 4f));
            WaterShockwaveBus.RaiseHeavyImpact(0.35f, Vector2.down);
        }

        public void PlayIntroRoar()
        {
            FaceTowardHero();
            anim.Play(bodyRenderer, mountedRearCommandFrames, false, 8.5f, restartIfSame: true);
            SpawnLightningStrike(Mathf.Clamp(transform.position.x - 5.5f, arenaMinX + 4f, arenaMaxX - 4f));
            SpawnLightningStrike(Mathf.Clamp(transform.position.x + 5.5f, arenaMinX + 4f, arenaMaxX - 4f));
            WaterShockwaveBus.EmitShockwave(transform.position.x, 11.0f, 0.95f);
            WaterShockwaveBus.RaiseHeavyImpact(0.85f, Vector2.down);
            TriggerFlankingTowerSalvo(0, aimAtPlayer: false);
        }

        public void PlayIntroHoldBeat()
        {
            FaceTowardHero();
            anim.Play(bodyRenderer, mountedIdleFrames, true, 10f);
            SpawnLightningStrike(Mathf.Clamp(transform.position.x - 10.0f, arenaMinX + 4f, arenaMaxX - 4f));
            TriggerFlankingTowerSalvo(0, aimAtPlayer: false);
        }

        public void ActivateBossFight()
        {
            EnsureInitialized();
            if (!IsAlive || IsActive)
                return;
            ResolveHero();
            IsActive = true;
            introPlaying = false;
            recoveryLeft = 0.55f;
            PlayIdle();
        }

        public void SkipTransitionForTest()
        {
            transitionPlaying = false;
        }

        public DamageResult ApplyDamage(in DamagePayload payload)
        {
            EnsureInitialized();
            if (!IsAlive)
                return default;

            // Strict arena engagement lock: cannot snipe Boss from outside the Agincourt mudfield!
            if (!IsActive && !introPlaying)
            {
                ResolveHero();
                if (!playerTarget || playerTarget.position.x < arenaMinX - 1.5f)
                    return default;
                ActivateBossFight();
            }
            if (introPlaying || transitionPlaying)
                return default;

            int applied = Mathf.Max(1, payload.AgainstBoss(MaxHp));
            currentHp = Mathf.Max(0, currentHp - applied);
            hurtFlashUntil = Time.time + 0.14f;

            if (currentHp <= 0)
            {
                EnterDeath();
                return new DamageResult(true, false, false, false, true, applied);
            }

            float threshold = bossData != null && bossData.phase2HpThresholdPct > 0f ? bossData.phase2HpThresholdPct : 0.5f;
            if (CurrentPhase == 1 && (float)currentHp / MaxHp <= threshold)
            {
                EnterPhaseTwoDismount();
            }
            else if (CurrentPhase >= 2 && currentMove == Move.None && footHurtFrames is { Length: > 0 })
            {
                anim.Play(bodyRenderer, footHurtFrames, false, 14f);
            }

            return new DamageResult(true, false, false, false, false, applied);
        }

        private void EnterPhaseTwoDismount()
        {
            CurrentPhase = 2;
            transitionPlaying = true;
            currentMove = Move.None;
            chargeActive = false;
            ClearWarningsAndCues();
            moveElapsed = 0f;
            moveDuration = 1.15f;
            rotationIndex = 0;

            // Dramatic lightning bolt & dismount from armored warhorse onto foot!
            SpawnLightningStrike(transform.position.x);
            WaterShockwaveBus.RaiseHeavyImpact(0.75f, Vector2.down);
            CombatEventBus.RaiseCombatSound(CombatSound.ElephantRoar);

            if (bodyCollider)
            {
                bodyCollider.size = new Vector2(1.55f, 3.75f);
                bodyCollider.offset = new Vector2(0f, 1.875f);
            }
            anim.Play(bodyRenderer, footMudSlamFrames is { Length: > 0 } ? footMudSlamFrames : footIdleFrames, false, 12f);
        }

        private void EnterDeath()
        {
            IsActive = false;
            transitionPlaying = false;
            currentMove = Move.None;
            chargeActive = false;
            ClearWarningsAndCues();
            ClearHazards();
            if (bodyCollider)
                bodyCollider.enabled = false;

            Sprite[] deathClip = footDeathFrames is { Length: > 0 } ? footDeathFrames : mountedIdleFrames;
            anim.Play(bodyRenderer, deathClip, false, 10f);
            WaterShockwaveBus.RaiseHeavyImpact(0.85f, Vector2.down);
            int reward = bossData != null ? bossData.goldReward : 200;
            CombatEventBus.RaiseEnemyKilled(bossId, true, reward);
        }

        private void BeginNextMove()
        {
            ResolveHero();
            FaceTowardHero();
            ClearWarningsAndCues();
            chargeActive = false;
            chargeHitApplied = false;
            moveElapsed = 0f;

            Move next;
            if (CurrentPhase == 1)
            {
                Move[] p1 = { Move.MountedLanceCharge, Move.LongbowVolleyTelegraph, Move.WarhorseTrampleSlam };
                next = p1[rotationIndex++ % p1.Length];
            }
            else
            {
                Move[] p2 = { Move.DismountedGreatswordFury, Move.MudShockSlam, Move.DenseArrowBarrage };
                next = p2[rotationIndex++ % p2.Length];
            }

            currentMove = next;
            switch (next)
            {
                case Move.MountedLanceCharge:
                    SetupMountedLanceCharge();
                    break;
                case Move.LongbowVolleyTelegraph:
                    SetupLongbowVolley(dense: false);
                    break;
                case Move.WarhorseTrampleSlam:
                    SetupWarhorseTrampleSlam();
                    break;
                case Move.DismountedGreatswordFury:
                    SetupDismountedGreatswordFury();
                    break;
                case Move.MudShockSlam:
                    SetupMudShockSlam();
                    break;
                case Move.DenseArrowBarrage:
                    SetupLongbowVolley(dense: true);
                    break;
            }
        }

        private void SetupMountedLanceCharge()
        {
            moveDuration = 2.05f;
            chargeDir = facing;
            anim.Play(bodyRenderer, mountedRearCommandFrames, false, 12f);
            float laneCenterX = Mathf.Clamp(transform.position.x + chargeDir * 11f, arenaMinX + 4f, arenaMaxX - 4f);
            SpawnWarningRect(new Vector2(laneCenterX, groundY + 0.35f), new Vector2(20f, 0.55f));
            AddCue(0.68f, () =>
            {
                ClearWarnings();
                chargeActive = true;
                anim.Play(bodyRenderer, mountedChargeFrames, true, 16f);
                WaterShockwaveBus.RaiseHeavyImpact(0.45f, Vector2.right * chargeDir);
            });
            AddCue(1.62f, () =>
            {
                chargeActive = false;
                anim.Play(bodyRenderer, mountedIdleFrames, true, 12f);
            });
        }

        private void SetupLongbowVolley(bool dense)
        {
            moveDuration = dense ? 2.25f : 1.95f;
            if (CurrentPhase == 1)
                anim.Play(bodyRenderer, mountedRearCommandFrames, false, 12f);
            else
                anim.Play(bodyRenderer, footIdleFrames, true, 12f);

            // Compute readable landing X points with generous safe dodge corridors (~5.2u spacing!)
            float heroX = playerTarget ? Mathf.Clamp(playerTarget.position.x, arenaMinX + 6f, arenaMaxX - 6f) : transform.position.x - 10f;
            int count = dense ? 5 : 4;
            float spacing = dense ? 5.2f : 6.0f;
            float startX = heroX - (count - 1) * 0.5f * spacing;
            var targets = new List<float>(count);
            for (int i = 0; i < count; i++)
            {
                float tx = Mathf.Clamp(startX + i * spacing, arenaMinX + 3f, arenaMaxX - 3f);
                targets.Add(tx);
                SpawnWarningRect(new Vector2(tx, groundY + 0.32f), new Vector2(2.0f, 0.48f));
            }

            if (dense)
                SpawnLightningStrike(Mathf.Clamp(heroX + 8f, arenaMinX + 6f, arenaMaxX - 6f));

            AddCue(0.72f, () =>
            {
                ClearWarnings();
                LaunchTowerVolleyToTargets(targets);
            });
            if (dense)
            {
                AddCue(1.28f, () =>
                {
                    var secondWave = new List<float>(count - 1);
                    for (int i = 0; i < count - 1; i++)
                        secondWave.Add(Mathf.Clamp(startX + (i + 0.5f) * spacing, arenaMinX + 3f, arenaMaxX - 3f));
                    LaunchTowerVolleyToTargets(secondWave);
                });
            }
        }

        private void SetupWarhorseTrampleSlam()
        {
            moveDuration = 1.75f;
            anim.Play(bodyRenderer, mountedTrampleSlamFrames, false, 12f);
            SpawnWarningRect(new Vector2(transform.position.x, groundY + 0.35f), new Vector2(14f, 0.55f));
            AddCue(0.65f, () =>
            {
                ClearWarnings();
                WaterShockwaveBus.RaiseHeavyImpact(0.62f, Vector2.down);
                WaterShockwaveBus.EmitShockwave(transform.position.x, 7.5f, 0.72f);
                SpawnMudShockwave(transform.position.x, -1f);
                SpawnMudShockwave(transform.position.x, 1f);
            });
        }

        private void SetupDismountedGreatswordFury()
        {
            moveDuration = 1.85f;
            anim.Play(bodyRenderer, footGreatswordFuryFrames, false, 13f);
            SpawnWarningRect(new Vector2(transform.position.x + facing * 3.8f, groundY + 1.4f), new Vector2(6.5f, 2.2f));
            AddCue(0.42f, () => { ClearWarnings(); SweepBossMelee(4.4f, 3.0f); });
            AddCue(0.86f, () => { FaceTowardHero(); NudgeBoss(facing * 2.2f); SweepBossMelee(4.8f, 3.0f); });
            AddCue(1.28f, () => { NudgeBoss(facing * 2.4f); SweepBossMelee(5.2f, 3.4f); WaterShockwaveBus.RaiseHeavyImpact(0.45f, Vector2.right * facing); });
        }

        private void SetupMudShockSlam()
        {
            moveDuration = 2.05f;
            anim.Play(bodyRenderer, footMudSlamFrames, false, 11f);
            float heroX = playerTarget ? Mathf.Clamp(playerTarget.position.x, arenaMinX + 6f, arenaMaxX - 6f) : transform.position.x - 8f;
            float[] geysers =
            {
                Mathf.Clamp(heroX - 6.2f, arenaMinX + 3f, arenaMaxX - 3f),
                heroX,
                Mathf.Clamp(heroX + 6.2f, arenaMinX + 3f, arenaMaxX - 3f)
            };
            foreach (float gx in geysers)
                SpawnWarningRect(new Vector2(gx, groundY + 0.35f), new Vector2(2.4f, 0.52f));

            AddCue(0.75f, () =>
            {
                ClearWarnings();
                WaterShockwaveBus.RaiseHeavyImpact(0.75f, Vector2.down);
                WaterShockwaveBus.EmitShockwave(transform.position.x, 8.5f, 0.85f);
                SpawnLightningStrike(heroX);
                foreach (float gx in geysers)
                    SpawnMudGeyser(gx);
            });
        }

        private void StepActiveMove(float dt)
        {
            moveElapsed += dt;
            if (chargeActive)
            {
                NudgeBoss(chargeDir * 17.5f * dt);
                if (!chargeHitApplied && OverlapsHero(transform.position + new Vector3(chargeDir * 1.4f, 2.0f, 0f), new Vector2(5.2f, 3.8f)))
                {
                    chargeHitApplied = true;
                    DamageHero(Vector2.right * chargeDir, 9.5f);
                }
            }
            if (currentMove == Move.DismountedGreatswordFury && moveElapsed > 0.35f && moveElapsed < 1.35f)
            {
                NudgeBoss(facing * 3.8f * dt);
            }

            if (moveElapsed >= moveDuration)
            {
                currentMove = Move.None;
                chargeActive = false;
                ClearWarnings();
                recoveryLeft = CurrentPhase >= 2 ? 0.95f : 1.25f;
                PlayIdle();
            }
        }

        private void AdvanceTowardHero(float dt, float speed)
        {
            if (!playerTarget)
                return;
            float dx = playerTarget.position.x - transform.position.x;
            Face(dx >= 0f ? 1f : -1f);
            float desiredGap = CurrentPhase >= 2 ? 3.2f : 5.8f;
            if (Mathf.Abs(dx) > desiredGap)
            {
                NudgeBoss(Mathf.Sign(dx) * speed * dt);
                if (CurrentPhase >= 2)
                {
                    if (footWalkFrames is { Length: > 0 })
                        anim.Play(bodyRenderer, footWalkFrames, true, 12f);
                }
                else
                {
                    Sprite[] trot = mountedChargeFrames is { Length: > 0 } ? mountedChargeFrames : mountedIdleFrames;
                    if (trot is { Length: > 0 })
                        anim.Play(bodyRenderer, trot, true, 9f);
                }
            }
            else
            {
                PlayIdle();
            }
        }

        private void NudgeBoss(float dx)
        {
            Vector3 pos = transform.position;
            pos.x = Mathf.Clamp(pos.x + dx, arenaMinX + 2.5f, arenaMaxX - 2.5f);
            pos.y = groundY;
            transform.position = pos;
        }

        private void SweepBossMelee(float reach, float height)
        {
            Vector3 center = transform.position + new Vector3(facing * reach * 0.5f, height * 0.5f, 0f);
            if (OverlapsHero(center, new Vector2(reach, height)))
            {
                DamageHero(Vector2.right * facing, 7.5f, bossData?.SecondaryDamage ?? 0);
            }
        }

        private bool OverlapsHero(Vector3 center, Vector2 size)
        {
            if (!hero || !hero.IsAlive)
                return false;
            Bounds hb = heroCollider ? heroCollider.bounds : new Bounds(hero.transform.position + Vector3.up, new Vector3(0.9f, 2.1f, 0.2f));
            var box = new Bounds(center, new Vector3(size.x, size.y, 1f));
            return box.Intersects(hb);
        }

        private void DamageHero(Vector2 dir, float knockback, int damage = 0)
        {
            if (!hero || !hero.IsAlive)
                return;
            int dmg = bossData != null && bossData.attackDamage > 0 ? bossData.attackDamage : 1;
            hero.ApplyDamage(new DamagePayload(damage > 0 ? damage : dmg, 10, dir.normalized, knockback, false, 0, 2, gameObject, false, DamageRules.NewAttackId()));
        }

        private void TriggerFlankingTowerSalvo(int arrowCount, bool aimAtPlayer)
        {
            towerVolleyStarted = Time.time;
            if (arrowCount <= 0)
                return;
            var targets = new List<float>(arrowCount);
            float baseX = aimAtPlayer && playerTarget ? playerTarget.position.x : transform.position.x - 8f;
            for (int i = 0; i < arrowCount; i++)
                targets.Add(Mathf.Clamp(baseX + (i - (arrowCount - 1) * 0.5f) * 5.0f, arenaMinX + 4f, arenaMaxX - 4f));
            LaunchTowerVolleyToTargets(targets);
        }

        private void LaunchTowerVolleyToTargets(List<float> targetXs)
        {
            towerVolleyStarted = Time.time;
            CombatEventBus.RaiseCombatSound(CombatSound.BowRelease);
            int hazardDmg = bossData != null && bossData.hazardDamage > 0 ? bossData.hazardDamage : 1;

            for (int i = 0; i < targetXs.Count; i++)
            {
                Vector2 origin = GetTowerOrigin(i);
                Vector2 end = new Vector2(targetXs[i], groundY + 0.1f);
                SpawnHazard(bodkinArrowFrames, origin, end, new Vector2(1.0f, 0.8f), Vector2.zero,
                    duration: 0.78f + i * 0.06f, arc: 4.8f, angleAlongPath: true, playOnce: false, damage: hazardDmg);
            }
        }

        private Vector2 GetTowerOrigin(int idx)
        {
            if (flankingLongbowTowers is { Length: > 0 })
            {
                SpriteRenderer tower = flankingLongbowTowers[idx % flankingLongbowTowers.Length];
                if (tower)
                    return new Vector2(tower.transform.position.x, tower.transform.position.y + 3.85f);
            }
            return new Vector2(idx % 2 == 0 ? arenaMinX + 4f : arenaMaxX - 4f, groundY + 4.2f);
        }

        private void SpawnMudShockwave(float originX, float dir)
        {
            int hazardDmg = bossData != null && bossData.hazardDamage > 0 ? bossData.hazardDamage : 1;
            Vector2 start = new Vector2(originX + dir * 2.0f, groundY);
            Vector2 end = new Vector2(Mathf.Clamp(originX + dir * 22f, arenaMinX, arenaMaxX), groundY);
            SpawnHazard(mudShockwaveFrames, start, end, new Vector2(2.6f, 1.25f), new Vector2(0f, 0.65f),
                duration: 1.25f, arc: 0f, angleAlongPath: false, playOnce: false,
                damage: bossData?.HeavyDamage ?? hazardDmg);
        }

        private void SpawnMudGeyser(float x)
        {
            int hazardDmg = bossData != null && bossData.hazardDamage > 0 ? bossData.hazardDamage : 1;
            Vector2 pos = new Vector2(x, groundY);
            SpawnHazard(mudGeyserFrames, pos, pos, new Vector2(1.8f, 3.2f), new Vector2(0f, 1.6f),
                duration: 0.82f, arc: 0f, angleAlongPath: false, playOnce: true, damage: hazardDmg);
        }

        private void SpawnLightningStrike(float x)
        {
            if (lightningBoltFrames is not { Length: > 0 })
                return;
            Vector2 pos = new Vector2(x, groundY);
            SpawnHazard(lightningBoltFrames, pos, pos, new Vector2(0.01f, 0.01f), Vector2.zero,
                duration: 0.52f, arc: 0f, angleAlongPath: false, playOnce: true, damage: 0);
        }

        private void SpawnHazard(Sprite[] frames, Vector2 start, Vector2 end, Vector2 hitSize, Vector2 hitOffset,
            float duration, float arc, bool angleAlongPath, bool playOnce, int damage)
        {
            EnsureEffectRoot();
            var go = new GameObject("AgincourtHazard");
            go.transform.SetParent(effectRoot, false);
            go.transform.position = new Vector3(start.x, start.y, 0f);
            var sr = go.AddComponent<SpriteRenderer>();
            if (vfxMaterial)
                sr.sharedMaterial = vfxMaterial;
            sr.sortingLayerName = "PlayFront";
            sr.sortingOrder = 16;
            sr.sprite = frames is { Length: > 0 } ? frames[0] : GetWhitePixel();
            sr.flipX = !angleAlongPath && end.x < start.x;

            hazards.Add(new Hazard
            {
                Visual = sr,
                Frames = frames,
                Start = start,
                End = end,
                HitSize = hitSize,
                HitOffset = hitOffset,
                Duration = Mathf.Max(0.1f, duration),
                Arc = arc,
                AngleAlongPath = angleAlongPath,
                PlayOnce = playOnce,
                Damage = damage
            });
        }

        private void StepHazards(float dt)
        {
            for (int i = hazards.Count - 1; i >= 0; i--)
            {
                Hazard h = hazards[i];
                h.Age += dt;
                float p = Mathf.Clamp01(h.Age / h.Duration);
                if (!h.Visual)
                {
                    hazards.RemoveAt(i);
                    continue;
                }

                Vector2 pos = Vector2.Lerp(h.Start, h.End, p);
                pos.y += 4f * h.Arc * p * (1f - p);
                h.Visual.transform.position = new Vector3(pos.x, pos.y, 0f);

                if (h.AngleAlongPath)
                {
                    Vector2 vel = h.End - h.Start + Vector2.up * (4f * h.Arc * (1f - 2f * p));
                    h.Visual.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(vel.y, vel.x) * Mathf.Rad2Deg);
                }

                if (h.Frames is { Length: > 0 })
                {
                    int idx = h.PlayOnce
                        ? Mathf.Clamp(Mathf.FloorToInt(p * h.Frames.Length), 0, h.Frames.Length - 1)
                        : Mathf.FloorToInt(h.Age * 14f) % h.Frames.Length;
                    h.Visual.sprite = h.Frames[idx];
                }

                if (!h.Contacted && h.Damage > 0 && (!h.AngleAlongPath || p > 0.72f))
                {
                    if (OverlapsHero((Vector3)(pos + h.HitOffset), h.HitSize))
                    {
                        h.Contacted = true;
                        Vector2 dir = h.End.x >= h.Start.x ? Vector2.right : Vector2.left;
                        DamageHero(dir, 5.5f, h.Damage);
                    }
                }

                if (h.Age >= h.Duration)
                {
                    DestroySafe(h.Visual.gameObject);
                    hazards.RemoveAt(i);
                }
            }
        }

        private void StepTowerAnimation()
        {
            if (flankingLongbowTowers is not { Length: > 0 } || longbowTowerFrames is not { Length: > 0 })
                return;

            float elapsed = Time.time - towerVolleyStarted;
            int idx = elapsed >= 0f && elapsed < 1.0f
                ? Mathf.Clamp(Mathf.FloorToInt(elapsed * 12f), 0, longbowTowerFrames.Length - 1)
                : 0;
            if (idx == TowerReleaseFrame && elapsed < 0.5f) { /* peak release frame visible */ }
            Sprite frame = longbowTowerFrames[idx];
            foreach (SpriteRenderer tower in flankingLongbowTowers)
            {
                if (tower && frame)
                    tower.sprite = frame;
            }
        }

        private void SpawnWarningRect(Vector2 center, Vector2 size)
        {
            EnsureEffectRoot();
            Sprite px = GetWhitePixel();
            var outer = new GameObject("AgincourtWarningOutline").AddComponent<SpriteRenderer>();
            outer.transform.SetParent(effectRoot, false);
            outer.transform.position = new Vector3(center.x, center.y, 0f);
            outer.transform.localScale = new Vector3((size.x + 0.25f) / PixelSize, (size.y + 0.25f) / PixelSize, 1f);
            outer.sprite = px;
            outer.color = WarningOutline;
            outer.sortingLayerName = "PlayFront";
            outer.sortingOrder = 14;
            warnings.Add(outer);

            var inner = new GameObject("AgincourtWarningFill").AddComponent<SpriteRenderer>();
            inner.transform.SetParent(effectRoot, false);
            inner.transform.position = new Vector3(center.x, center.y, 0f);
            inner.transform.localScale = new Vector3(size.x / PixelSize, size.y / PixelSize, 1f);
            inner.sprite = px;
            inner.color = WarningGold;
            inner.sortingLayerName = "PlayFront";
            inner.sortingOrder = 15;
            warnings.Add(inner);
        }

        private void AddCue(float time, Action action) => cues.Add((time, action));

        private void StepCues(float dt)
        {
            float prev = moveElapsed;
            float next = moveElapsed + dt;
            for (int i = cues.Count - 1; i >= 0; i--)
            {
                if (cues[i].time <= next && cues[i].time >= prev - 0.0001f)
                {
                    Action a = cues[i].action;
                    cues.RemoveAt(i);
                    a?.Invoke();
                }
            }
        }

        private void ClearWarnings()
        {
            foreach (SpriteRenderer w in warnings)
                if (w) DestroySafe(w.gameObject);
            warnings.Clear();
        }

        private void ClearWarningsAndCues()
        {
            ClearWarnings();
            cues.Clear();
        }

        private void ClearHazards()
        {
            foreach (Hazard h in hazards)
                if (h.Visual) DestroySafe(h.Visual.gameObject);
            hazards.Clear();
        }

        private void PlayIdle()
        {
            Sprite[] clip = CurrentPhase >= 2 ? footIdleFrames : mountedIdleFrames;
            anim.Play(bodyRenderer, clip, true, 12f);
        }

        private void FaceTowardHero()
        {
            if (playerTarget)
                Face(playerTarget.position.x >= transform.position.x ? 1f : -1f);
        }

        private void Face(float dir)
        {
            facing = dir >= 0f ? 1f : -1f;
            if (bodyRenderer)
                bodyRenderer.flipX = facing < 0f;
        }

        private void UpdateHurtFlash()
        {
            if (!bodyRenderer)
                return;
            bodyRenderer.color = Time.time < hurtFlashUntil
                ? new Color(1f, 0.78f, 0.65f, 1f)
                : Color.white;
        }

        private void ResolveHero()
        {
            if (hero && playerTarget)
                return;
            if (!playerTarget)
            {
                var found = FindAnyObjectByType<HeroVitalsAndFervor>();
                if (found && found.gameObject.scene == gameObject.scene)
                {
                    hero = found;
                    playerTarget = found.transform;
                }
            }
            else if (!hero)
            {
                playerTarget.TryGetComponent(out hero);
            }
            if (playerTarget && !heroCollider)
                playerTarget.TryGetComponent(out heroCollider);
        }

        private void EnsureEffectRoot()
        {
            if (effectRoot)
                return;
            var go = new GameObject("AgincourtBossEffects");
            if (go.scene != gameObject.scene)
                SceneManager.MoveGameObjectToScene(go, gameObject.scene);
            effectRoot = go.transform;
        }

        private static Sprite GetWhitePixel()
        {
            if (!whitePixelSprite)
            {
                whitePixelSprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1),
                    Vector2.one * 0.5f, 16f, 0, SpriteMeshType.FullRect);
                whitePixelSprite.hideFlags = HideFlags.HideAndDontSave;
            }
            return whitePixelSprite;
        }

        private static void DestroySafe(GameObject go)
        {
            if (!go) return;
            if (Application.isPlaying) Destroy(go);
            else DestroyImmediate(go);
        }

        private void OnDisable()
        {
            ClearWarningsAndCues();
            ClearHazards();
        }
    }
}
