#nullable disable

using System;
using System.Collections.Generic;
using EpochOfWar.Core;
using EpochOfWar.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EpochOfWar.Combat
{
    [DisallowMultipleComponent]
    public sealed class CannaeBossController : MonoBehaviour, IDamageable, INavalVolleyTarget
    {
        private enum Move
        {
            None,
            HowdahSpearFeint,
            ShieldAdvanceJavelin,
            JavelinArcBarrage,
            WarElephantMultiTierCharge,
            TrunkSlamShockwave,
            HowdahCrossfireVolley,
            ElephantStompCollapse,
            DoubleEnvelopmentDustRiders,
            CannaePincerFinale
        }

        private sealed class Clip
        {
            private SpriteRenderer renderer;
            private Sprite[] frames;
            private float age;
            private bool loop;

            public void Play(SpriteRenderer target, Sprite[] sprites, bool repeat)
            {
                renderer = target;
                frames = sprites;
                age = 0f;
                loop = repeat;
                Step(0f);
            }

            public void Step(float dt)
            {
                if (!renderer || frames is not { Length: > 0 })
                    return;
                age += dt;
                int index = Mathf.FloorToInt(age * FramesPerSecond);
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
            public Vector2 LaneEntry;
            public float LaneEntryFraction;
        }

        [SerializeField] private string bossId = "boss_e1_hannibal";
        [SerializeField] private Transform playerTarget;
        [SerializeField] private SpriteRenderer elephantRenderer;
        [SerializeField] private SpriteRenderer hannibalRenderer;
        [SerializeField] private Transform howdahAnchor;
        [SerializeField] private float arenaMinX = 222f;
        [SerializeField] private float arenaMaxX = 314f;
        [SerializeField] private float groundY = 0f;

        [Header("Elephant Clips")]
        [SerializeField] private Sprite[] elephantIdleFrames;
        [SerializeField] private Sprite[] elephantWalkFrames;
        [SerializeField] private Sprite[] elephantRoarFrames;
        [SerializeField] private Sprite[] elephantTrunkSlamFrames;
        [SerializeField] private Sprite[] elephantTuskChargeFrames;
        [SerializeField] private Sprite[] elephantStompFrames;
        [SerializeField] private Sprite[] elephantHurtFrames;
        [SerializeField] private Sprite[] elephantDeathFrames;

        [Header("Hannibal Clips")]
        [SerializeField] private Sprite[] hannibalIdleFrames;
        [SerializeField] private Sprite[] hannibalAttackFrames;
        [SerializeField] private Sprite[] hannibalCommandFrames;
        [SerializeField] private SpriteRenderer[] flankingArcherTowers;
        [SerializeField] private Sprite[] punicArcherTowerFrames;

        [Header("Attack Effects")]
        [SerializeField] private Sprite[] numidianCavalryFrames;
        [SerializeField] private Sprite[] groundShockwaveFrames;
        [SerializeField] private Sprite[] warBannerDropFrames;
        [SerializeField] private Sprite[] javelinFrames;
        [SerializeField] private Material vfxMaterial;

        private const float FramesPerSecond = 12f;
        private const float PixelSize = 1f / 16f;
        private const float ElephantHalfWidth = 6f;
        private static readonly Color WarningIvory = new Color32(255, 246, 208, 245);
        private static readonly Color WarningObsidian = new Color32(20, 12, 18, 230);
        private static readonly Vector3 CanonicalHowdahOffsetRight = new Vector3(-1.625f, 5.25f, 0f);
        private const int TowerLooseFrame = 5;

        private readonly Clip elephantClip = new Clip();
        private readonly Clip hannibalClip = new Clip();
        private readonly Dictionary<Move, CannaeBossMoveRules> moveRules = new Dictionary<Move, CannaeBossMoveRules>();
        private readonly List<(float time, Action action)> cues = new List<(float, Action)>();
        private readonly List<SpriteRenderer> warnings = new List<SpriteRenderer>();
        private readonly List<Hazard> hazards = new List<Hazard>();
        private BossData bossData;
        private CannaeBossCombatRules settings;
        private HeroVitalsAndFervor hero;
        private Collider2D heroCollider;
        private Collider2D bodyCollider;
        private Transform effectRoot;
        private Vector3 elephantRestPosition;
        private float currentKneeDrop;
        private float towerVolleyStarted = float.NegativeInfinity;
        private float towerVolleyFps;
        private bool introPlaying;
        private bool introRoaring;
        private bool phaseRoaring;
        private int currentHp;
        private float facing = -1f;
        private int rotationIndex;
        private Move currentMove;
        private int nextCue;
        private float moveAge;
        private float moveEnd;
        private float restRemaining;
        private float chargeDestination;
        private bool charging;
        private bool chargeContacted;
        private bool finaleStaggered;
        private float finaleStaggerStart;
        private bool advancing;
        private float introRoarRemaining;

        public bool IsAlive => CurrentHp > 0;
        public bool IsActive { get; private set; }
        public int CurrentHp { get { EnsureData(); return currentHp; } }
        public int MaxHp { get { EnsureData(); return bossData.maxHp; } }
        public int CurrentPhase { get; private set; } = 1;
        public bool IsFinaleTriggered { get; private set; }
        public string CurrentMoveName => currentMove == Move.None ? string.Empty : currentMove.ToString();
        public string DisplayTitleZh => "汉尼拔·巴卡 · 重甲战象苏鲁斯";
        public Bounds BodyBounds => bodyCollider && bodyCollider.enabled
            ? bodyCollider.bounds : new Bounds(transform.position + Vector3.up * 4.5f, new Vector3(12f, 9f, 0f));

        private float LeftLimit => arenaMinX + ElephantHalfWidth;
        private float RightLimit => arenaMaxX - ElephantHalfWidth;
        private Vector2 HeroPosition => heroCollider ? (Vector2)heroCollider.bounds.center : (Vector2)playerTarget.position;

        private void Awake()
        {
            EnsureData();
            SetupBody();
            ResolveHero();
            FaceHero();
            PlayIdle();
        }

        private void EnsureData()
        {
            if (bossData != null)
                return;
            BossData data = GameDataLoader.LoadAll().GetBoss(bossId);
            if (data == null || data.cannae == null)
                throw new InvalidOperationException($"Cannae combat data is missing for boss '{bossId}'.");
            if (data.attackDamage != HostileArrowProjectile.DevPhaseAttackDamage ||
                data.hazardDamage != HostileArrowProjectile.DevPhaseAttackDamage)
                throw new InvalidOperationException($"Boss '{bossId}' violates the development damage lock.");

            bossData = data;
            settings = data.cannae;
            foreach (CannaeBossMoveRules rules in settings.moves)
            {
                if (Enum.TryParse(rules.id, out Move move) && move != Move.None)
                    moveRules.Add(move, rules);
            }
            currentHp = data.maxHp;
        }

        private void SetupBody()
        {
            int enemyLayer = LayerMask.NameToLayer("Enemy");
            if (enemyLayer >= 0)
                gameObject.layer = enemyLayer;
            bodyCollider = GetComponentInChildren<Collider2D>();
            if (!bodyCollider)
            {
                var box = gameObject.AddComponent<BoxCollider2D>();
                box.isTrigger = true;
                box.size = new Vector2(12f, 9f);
                box.offset = new Vector2(0f, 4.5f);
                bodyCollider = box;
            }
            else if (enemyLayer >= 0)
            {
                bodyCollider.gameObject.layer = enemyLayer;
            }

            if (!elephantRenderer)
                elephantRenderer = GetComponent<SpriteRenderer>();
            if (!elephantRenderer)
            {
                var elephant = new GameObject("Surus", typeof(SpriteRenderer));
                elephant.transform.SetParent(transform, false);
                elephantRenderer = elephant.GetComponent<SpriteRenderer>();
                elephantRenderer.sortingLayerName = "Play";
            }
            elephantRestPosition = elephantRenderer.transform.localPosition;
            if (!howdahAnchor)
                howdahAnchor = new GameObject("Howdah").transform;
            if (howdahAnchor.parent != transform)
                howdahAnchor.SetParent(transform, false);
            if (!hannibalRenderer)
                hannibalRenderer = howdahAnchor.GetComponentInChildren<SpriteRenderer>();
            if (!hannibalRenderer)
                hannibalRenderer = howdahAnchor.gameObject.AddComponent<SpriteRenderer>();
            hannibalRenderer.sortingLayerID = elephantRenderer.sortingLayerID;
            hannibalRenderer.sortingOrder = elephantRenderer.sortingOrder + 1;
            PositionHowdah();
        }

        private void ResolveHero()
        {
            if (playerTarget)
            {
                hero = playerTarget.GetComponentInParent<HeroVitalsAndFervor>();
                heroCollider = hero ? hero.GetComponent<Collider2D>() : playerTarget.GetComponent<Collider2D>();
                return;
            }

            foreach (var candidate in FindObjectsByType<HeroVitalsAndFervor>())
            {
                if (candidate.gameObject.scene != gameObject.scene)
                    continue;
                hero = candidate;
                playerTarget = hero.transform;
                heroCollider = hero.GetComponent<Collider2D>();
                return;
            }
        }

        internal void SetIntroPlaying(bool playing)
        {
            introPlaying = playing;
            if (!playing && IsAlive && currentMove == Move.None && introRoaring)
            {
                introRoaring = false;
                PlayIdle();
            }
        }

        public void PlayIntroRoar()
        {
            if (!IsAlive || (IsActive && !introPlaying))
                return;

            introRoaring = true;
            introRoarRemaining = elephantRoarFrames is { Length: > 0 }
                ? elephantRoarFrames.Length / FramesPerSecond : 1f;
            elephantClip.Play(elephantRenderer, elephantRoarFrames, false);
            hannibalClip.Play(hannibalRenderer, hannibalCommandFrames, false);
        }

        public void ActivateBossFight()
        {
            if (!IsAlive || IsActive)
                return;
            IsActive = true;
            ResolveHero();
            FaceHero();
            restRemaining = settings.openingDelaySeconds;
            if (!introRoaring)
                PlayIdle();
        }

        private void Update()
        {
            float dt = introPlaying ? Time.unscaledDeltaTime : Time.deltaTime;
            elephantClip.Step(dt);
            hannibalClip.Step(dt);
            if (finaleStaggered)
            {
                const float dropSeconds = 0.2f;
                float blend = Mathf.Min((moveAge - finaleStaggerStart) / dropSeconds, (moveEnd - moveAge) / dropSeconds);
                SetKneeDrop(Mathf.SmoothStep(0f, 0.5f, blend));
            }
            if (!introRoaring)
                return;

            introRoarRemaining -= dt;
            if (introRoarRemaining <= 0f)
            {
                introRoaring = false;
                if (IsAlive && currentMove == Move.None && restRemaining <= settings.openingDelaySeconds)
                    PlayIdle();
            }
        }

        private void FixedUpdate()
        {
            if (!IsActive || introPlaying || !IsAlive)
                return;
            if (!playerTarget || !hero)
                ResolveHero();

            float dt = Time.fixedDeltaTime;
            StepHazards(dt);
            if (!IsActive || !isActiveAndEnabled)
                return;
            if (!playerTarget || (hero && !hero.IsAlive))
            {
                if (currentMove != Move.None || hazards.Count > 0)
                {
                    InterruptAttack(clearHazards: true);
                    PlayIdle();
                }
                return;
            }

            if (currentMove == Move.None)
            {
                restRemaining -= dt;
                if (restRemaining <= 0f)
                {
                    phaseRoaring = false;
                    SelectMove();
                }
                return;
            }

            CannaeBossMoveRules rules = moveRules[currentMove];
            moveAge += dt;
            PulseWarnings();
            while (nextCue < cues.Count && moveAge >= cues[nextCue].time)
            {
                var cue = cues[nextCue++];
                cue.action();
                if (currentMove == Move.None)
                    return;
            }
            TickTowerVolley();

            if (advancing)
                MoveTowardsX(chargeDestination, rules.speed * dt);
            if (charging)
                StepCharge(dt, rules);
            if (moveAge >= moveEnd)
                FinishMove();
        }

        private void SelectMove()
        {
            if (FinaleReady())
            {
                BeginMove(Move.CannaePincerFinale);
                return;
            }

            foreach (BossPhaseData phase in bossData.phases)
            {
                if (phase.phase != CurrentPhase)
                    continue;
                for (int i = 0; i < phase.moves.Length; i++)
                {
                    string id = phase.moves[rotationIndex];
                    rotationIndex = (rotationIndex + 1) % phase.moves.Length;
                    if (Enum.TryParse(id, out Move move) && move != Move.CannaePincerFinale && moveRules.ContainsKey(move))
                    {
                        BeginMove(move);
                        return;
                    }
                }
                break;
            }
        }

        private void BeginMove(Move move)
        {
            currentMove = move;
            moveAge = 0f;
            nextCue = 0;
            chargeContacted = false;
            FaceHero();
            CannaeBossMoveRules rules = moveRules[move];
            moveEnd = rules.windupSeconds + rules.recoverySeconds;

            switch (move)
            {
                case Move.HowdahSpearFeint: ScheduleSpear(rules); break;
                case Move.ShieldAdvanceJavelin: ScheduleAdvance(rules); break;
                case Move.JavelinArcBarrage: ScheduleBarrage(rules); break;
                case Move.WarElephantMultiTierCharge: ScheduleCharge(rules); break;
                case Move.TrunkSlamShockwave: ScheduleTrunkSlam(rules); break;
                case Move.HowdahCrossfireVolley: ScheduleCrossfire(rules); break;
                case Move.ElephantStompCollapse: ScheduleStomps(rules); break;
                case Move.DoubleEnvelopmentDustRiders: ScheduleRiders(rules); break;
                case Move.CannaePincerFinale: ScheduleFinale(rules); break;
            }
        }

        private void ScheduleSpear(CannaeBossMoveRules rules)
        {
            float tier = HeroPosition.y >= groundY + settings.secondTierY
                ? settings.secondTierY : settings.firstTierY;
            float y = groundY + tier;
            float launchX = Mathf.Clamp(HeroPosition.x - facing * rules.range * 0.7f, LeftLimit, RightLimit);
            launchX = Mathf.MoveTowards(transform.position.x, launchX, rules.speed * rules.windupSeconds);
            float strikeX = launchX + facing * rules.range * 0.75f;
            var center = new Vector2(strikeX, y + rules.hitHeight * 0.5f);
            var size = new Vector2(rules.range, rules.hitHeight);
            WarnStrip(new Vector2(strikeX, y + PixelSize), new Vector2(size.x, 3f * PixelSize));

            // Keep the committed platform warning fixed while the elephant steps into spear range.
            advancing = Mathf.Abs(launchX - transform.position.x) > PixelSize;
            if (advancing)
            {
                chargeDestination = launchX;
                elephantClip.Play(elephantRenderer, elephantWalkFrames, true);
            }
            hannibalClip.Play(hannibalRenderer, hannibalCommandFrames, false);
            At(rules.windupSeconds, () =>
            {
                advancing = false;
                ClearWarnings();
                hannibalClip.Play(hannibalRenderer, hannibalAttackFrames, false);
                PlaySound(CombatSound.SwingHeavy);
                Shake(rules.shake, new Vector2(facing, 0f));
                TryHit(center, center, size, bossData.attackDamage, new Vector2(facing, 0f));
            });
        }

        private void ScheduleAdvance(CannaeBossMoveRules rules)
        {
            chargeDestination = Mathf.Clamp(HeroPosition.x - facing * settings.firstTierY, LeftLimit, RightLimit);
            advancing = true;
            elephantClip.Play(elephantRenderer, elephantWalkFrames, true);
            ScheduleRepeats(rules, (index, at) =>
            {
                Vector2 aim = default;
                float aimAt = index == 0 ? 0f : at - rules.repeatIntervalSeconds * 0.75f;
                At(aimAt, () =>
                {
                    aim = HeroPosition;
                    WarnLine((Vector2)howdahAnchor.position, aim, 3f * PixelSize);
                });
                At(at, () =>
                {
                    ClearWarnings();
                    ThrowJavelin((Vector2)howdahAnchor.position, aim, 0.8f);
                    if (index == rules.repeatCount - 1)
                        advancing = false;
                });
            });
        }

        private void ScheduleBarrage(CannaeBossMoveRules rules)
        {
            float descentSeconds = settings.secondTierY / settings.javelin.speed;
            ScheduleRepeats(rules, (_, at) =>
            {
                // Each wave locks its own impact sites before its falling javelins launch.
                Vector2[] impacts = null;
                At(at - rules.windupSeconds, () =>
                {
                    ClearWarnings();
                    Vector2 target = HeroPosition;
                    float offset = rules.range * 0.5f;
                    impacts = new[] { GroundAt(target, -offset), GroundAt(target, 0f), GroundAt(target, offset) };
                    foreach (Vector2 point in impacts)
                        WarnCircle(point, rules.hitWidth * 0.5f);
                    hannibalClip.Play(hannibalRenderer, hannibalCommandFrames, false);
                });
                At(at, () =>
                {
                    hannibalClip.Play(hannibalRenderer, hannibalAttackFrames, false);
                    PlaySound(CombatSound.BowRelease);
                    foreach (Vector2 impact in impacts)
                    {
                        Vector2 top = impact + Vector2.up * settings.secondTierY;
                        LaunchHazard("Falling Punic Javelin", javelinFrames, settings.javelin, top, impact,
                            bossData.hazardDamage, new Vector2(rules.hitWidth, settings.javelin.hitHeight),
                            angleAlongPath: true);
                    }
                });
                At(at + descentSeconds, ClearWarnings);
            }, rules.windupSeconds + descentSeconds + rules.repeatIntervalSeconds);
        }

        private void ScheduleCharge(CannaeBossMoveRules rules)
        {
            chargeDestination = facing > 0f ? RightLimit : LeftLimit;
            if (Mathf.Abs(chargeDestination - transform.position.x) < rules.hitWidth)
            {
                SetFacing(-facing);
                chargeDestination = facing > 0f ? RightLimit : LeftLimit;
            }
            float near = transform.position.x - facing * rules.hitWidth * 0.5f;
            float far = chargeDestination + facing * rules.hitWidth * 0.5f;
            WarnLane(Mathf.Min(near, far), Mathf.Max(near, far), groundY);
            elephantClip.Play(elephantRenderer, elephantRoarFrames, false);
            PlaySound(CombatSound.ElephantRoar);
            moveEnd = float.PositiveInfinity;
            At(rules.windupSeconds, () =>
            {
                ClearWarnings();
                charging = true;
                elephantClip.Play(elephantRenderer, elephantTuskChargeFrames, false);
                PlaySound(CombatSound.BoulderImpact);
                float shake = Array.Find(bossData.phases, phase => phase.phase == 2)?.elephantChargeCameraShake ?? 0f;
                Shake(shake, new Vector2(facing, 0f));
            });
        }

        private void StepCharge(float dt, CannaeBossMoveRules rules)
        {
            Vector2 previous = new Vector2(transform.position.x, groundY + rules.hitHeight * 0.5f);
            MoveTowardsX(chargeDestination, rules.speed * dt);
            Vector2 current = new Vector2(transform.position.x, previous.y);
            if (!chargeContacted)
                chargeContacted = TryHit(previous, current, new Vector2(rules.hitWidth, rules.hitHeight),
                    bossData.attackDamage, new Vector2(facing, 0f));
            if (!charging)
                return;
            if (Mathf.Approximately(transform.position.x, chargeDestination))
            {
                charging = false;
                moveEnd = moveAge + rules.recoverySeconds;
                elephantClip.Play(elephantRenderer, elephantHurtFrames, false);
            }
        }

        private void ScheduleTrunkSlam(CannaeBossMoveRules rules)
        {
            float x = Mathf.Clamp(transform.position.x + facing * rules.range, arenaMinX, arenaMaxX);
            WarnStrip(new Vector2(x, groundY + rules.hitHeight * 0.5f),
                new Vector2(rules.hitWidth, rules.hitHeight));
            WarnShockwaves(x);
            elephantClip.Play(elephantRenderer, elephantTrunkSlamFrames, false);
            At(rules.windupSeconds, () =>
            {
                ClearWarnings();
                var center = new Vector2(x, groundY + rules.hitHeight * 0.5f);
                TryHit(center, center, new Vector2(rules.hitWidth, rules.hitHeight), bossData.attackDamage, Vector2.down);
                Impact(rules.shake);
                LaunchShockwaves(x);
            });
        }

        private void ScheduleCrossfire(CannaeBossMoveRules rules)
        {
            float offset = settings.javelin.hitHeight;
            var lanes = new[]
            {
                groundY + offset, groundY + settings.firstTierY + offset,
                groundY + (settings.firstTierY + settings.secondTierY) * 0.5f, groundY + settings.secondTierY + offset
            };
            float left = Mathf.Max(arenaMinX, HeroPosition.x - settings.javelin.range * 0.5f);
            float right = Mathf.Min(arenaMaxX, HeroPosition.x + settings.javelin.range * 0.5f);
            foreach (float y in lanes)
                WarnStrip(new Vector2((left + right) * 0.5f, y), new Vector2(right - left, rules.hitHeight));
            Vector2 aimedSpearTarget = HeroPosition;
            WarnLine(howdahAnchor.position, aimedSpearTarget, 3f * PixelSize);
            hannibalClip.Play(hannibalRenderer, hannibalCommandFrames, false);

            ScheduleRepeats(rules, (wave, at) =>
            {
                if (flankingArcherTowers is { Length: > 0 } && punicArcherTowerFrames is { Length: > TowerLooseFrame })
                {
                    float duration = rules.repeatIntervalSeconds > 0f ? Mathf.Min(0.48f, rules.repeatIntervalSeconds) : 0.48f;
                    towerVolleyFps = punicArcherTowerFrames.Length / duration;
                    float start = Mathf.Max(0f, at - TowerLooseFrame / towerVolleyFps);
                    At(start, () => towerVolleyStarted = start);
                }
                At(at, () =>
                {
                    if (wave == rules.repeatCount - 1)
                        ClearWarnings();
                    if (wave == 0)
                        ThrowJavelin(howdahAnchor.position, aimedSpearTarget, 0f);
                    else
                    {
                        hannibalClip.Play(hannibalRenderer, hannibalAttackFrames, false);
                        PlaySound(CombatSound.BowRelease);
                    }
                    for (int lane = 0; lane < lanes.Length; lane++)
                    {
                        bool fromLeft = (lane + wave) % 2 == 0;
                        int towerIndex = fromLeft ? 0 : 1;
                        SpriteRenderer tower = flankingArcherTowers != null && towerIndex < flankingArcherTowers.Length
                            ? flankingArcherTowers[towerIndex] : null;
                        float laneY = lanes[lane];
                        Vector2 origin = tower && tower.enabled && tower.gameObject.activeInHierarchy
                            ? tower.transform.position + Vector3.up * (lane >= 2 ? 6.8f : 4.5f)
                            : new Vector2(fromLeft ? arenaMinX : arenaMaxX, laneY);
                        var destination = new Vector2(fromLeft ? right : left, laneY);
                        float entryX = fromLeft ? Mathf.Clamp(origin.x, left, Mathf.Lerp(left, right, 0.25f))
                            : Mathf.Clamp(origin.x, Mathf.Lerp(left, right, 0.75f), right);
                        LaunchHazard("Crossfire Javelin", javelinFrames, settings.javelin, origin, destination,
                            bossData.attackDamage, angleAlongPath: true, laneEntry: new Vector2(entryX, laneY));
                    }
                });
            });
        }

        private void TickTowerVolley()
        {
            if (float.IsNegativeInfinity(towerVolleyStarted))
                return;
            int frame = Mathf.FloorToInt((moveAge - towerVolleyStarted) * towerVolleyFps);
            if (frame >= punicArcherTowerFrames.Length)
                ResetTowerVolley();
            else
                SetTowerFrame(Mathf.Max(0, frame));
        }

        private void ResetTowerVolley()
        {
            if (!float.IsNegativeInfinity(towerVolleyStarted))
                SetTowerFrame(0);
            towerVolleyStarted = float.NegativeInfinity;
        }

        private void SetTowerFrame(int index)
        {
            Sprite sprite = punicArcherTowerFrames[index];
            if (!sprite)
                return;
            foreach (SpriteRenderer tower in flankingArcherTowers)
            {
                if (tower)
                    tower.sprite = sprite;
            }
        }

        private void ScheduleStomps(CannaeBossMoveRules rules)
        {
            float x = transform.position.x;
            ScheduleRepeats(rules, (_, at) =>
            {
                At(at - rules.windupSeconds, () =>
                {
                    WarnShockwaves(x);
                    WarnStrip(new Vector2(x, groundY + PixelSize), new Vector2(rules.hitWidth, 4f * PixelSize));
                    elephantClip.Play(elephantRenderer, elephantStompFrames, false);
                });
                At(at, () =>
                {
                    ClearWarnings();
                    var center = new Vector2(x, groundY + rules.hitHeight * 0.5f);
                    TryHit(center, center, new Vector2(rules.hitWidth, rules.hitHeight), bossData.attackDamage, Vector2.down);
                    Impact(rules.shake);
                    LaunchShockwaves(x);
                });
            }, rules.repeatIntervalSeconds);
        }

        private void ScheduleRiders(CannaeBossMoveRules rules)
        {
            hannibalClip.Play(hannibalRenderer, hannibalCommandFrames, false);
            PlaySound(CombatSound.GaulWarCry);
            ScheduleRepeats(rules, (index, at) =>
            {
                bool fromLeft = index % 2 == 0;
                float warningAt = index == 0 ? 0f : at - rules.repeatIntervalSeconds * 0.75f;
                At(warningAt, () =>
                {
                    WarnLane(arenaMinX, arenaMaxX, groundY);
                    float edge = fromLeft ? arenaMinX : arenaMaxX;
                    WarnStrip(new Vector2(edge, groundY + settings.cavalry.hitHeight * 0.5f),
                        new Vector2(4f * PixelSize, settings.cavalry.hitHeight));
                });
                At(at, () =>
                {
                    ClearWarnings();
                    LaunchRider(fromLeft);
                });
            });
        }

        private void ScheduleFinale(CannaeBossMoveRules rules)
        {
            IsFinaleTriggered = true;
            float x = (arenaMinX + arenaMaxX) * 0.5f;
            var center = new Vector2(x, groundY);
            WarnLane(arenaMinX, arenaMaxX, groundY);
            WarnCircle(center, settings.banner.hitWidth * 0.5f);
            elephantClip.Play(elephantRenderer, elephantRoarFrames, false);
            hannibalClip.Play(hannibalRenderer, hannibalCommandFrames, false);
            PlaySound(CombatSound.GaulWarCry);
            var origin = new Vector2(howdahAnchor ? howdahAnchor.position.x : transform.position.x,
                groundY + settings.banner.range);
            float landingTime = Vector2.Distance(origin, center) / settings.banner.speed;
            moveEnd += landingTime;
            At(rules.windupSeconds, () =>
            {
                ClearWarnings();
                hannibalClip.Play(hannibalRenderer, hannibalAttackFrames, false);
                LaunchHazard("Cannae War Banner", warBannerDropFrames, settings.banner, origin, center,
                    bossData.hazardDamage, groundEffect: true, playOnce: true);
                Impact(rules.shake);
                LaunchRider(fromLeft: true);
                LaunchRider(fromLeft: false);
                LaunchShockwaves(x);
            });
            At(rules.windupSeconds + landingTime, () =>
            {
                finaleStaggered = true;
                finaleStaggerStart = moveAge;
                moveEnd = moveAge + rules.recoverySeconds;
                elephantClip.Play(elephantRenderer, elephantHurtFrames, false);
            });
        }

        private void ScheduleRepeats(CannaeBossMoveRules rules, Action<int, float> schedule, float interval = 0f)
        {
            if (interval <= 0f)
                interval = rules.repeatIntervalSeconds;
            for (int i = 0; i < rules.repeatCount; i++)
                schedule(i, rules.windupSeconds + i * interval);

            // Anticipations and impacts can interleave. Preserve insertion order for cues sharing a tick.
            for (int i = 1; i < cues.Count; i++)
            {
                var cue = cues[i];
                int index = i;
                while (index > 0 && cues[index - 1].time > cue.time)
                {
                    cues[index] = cues[index - 1];
                    index--;
                }
                cues[index] = cue;
            }
            moveEnd += Mathf.Max(0, rules.repeatCount - 1) * interval;
        }

        private void At(float time, Action action) => cues.Add((time, action));

        private void ThrowJavelin(Vector2 origin, Vector2 aim, float arc)
        {
            hannibalClip.Play(hannibalRenderer, hannibalAttackFrames, false);
            PlaySound(CombatSound.BowRelease);
            Vector2 direction = (aim - origin).normalized;
            Vector2 destination = origin + direction * Mathf.Min(settings.javelin.range, Vector2.Distance(origin, aim) + 1f);
            LaunchHazard("Aimed Punic Javelin", javelinFrames, settings.javelin, origin, destination,
                bossData.attackDamage, arc: arc, angleAlongPath: true);
        }

        private Vector2 GroundAt(Vector2 target, float offset)
        {
            float x = Mathf.Clamp(target.x + offset, arenaMinX, arenaMaxX);
            float feetY = heroCollider ? heroCollider.bounds.min.y : target.y;
            var probe = new Vector2(x, feetY + 2f * PixelSize);
            var surface = Physics2D.Raycast(probe, Vector2.down, Mathf.Max(PixelSize, probe.y - groundY + PixelSize),
                LayerMask.GetMask("Ground", "OneWayPlatform"));
            return new Vector2(x, surface.collider ? surface.point.y : groundY);
        }

        private void LaunchShockwaves(float x)
        {
            var origin = new Vector2(x, groundY);
            for (int direction = -1; direction <= 1; direction += 2)
            {
                float end = Mathf.Clamp(x + direction * settings.shockwave.range, arenaMinX, arenaMaxX);
                if (Mathf.Approximately(x, end))
                    continue;
                LaunchHazard("Cannae Ground Shockwave", groundShockwaveFrames, settings.shockwave, origin,
                    new Vector2(end, groundY), bossData.hazardDamage, groundEffect: true);
            }
        }

        private void LaunchRider(bool fromLeft)
        {
            float x = fromLeft ? arenaMinX : arenaMaxX;
            float end = Mathf.Clamp(x + (fromLeft ? 1f : -1f) * settings.cavalry.range, arenaMinX, arenaMaxX);
            LaunchHazard("Numidian Raider", numidianCavalryFrames, settings.cavalry, new Vector2(x, groundY),
                new Vector2(end, groundY), bossData.hazardDamage, groundEffect: true);
        }

        private void LaunchHazard(string name, Sprite[] frames, CannaeHazardRules rules, Vector2 start, Vector2 end,
            int damage, Vector2? hitSize = null, float arc = 0f, bool angleAlongPath = false,
            bool groundEffect = false, bool playOnce = false, Vector2? laneEntry = null)
        {
            if (!IsActive || !isActiveAndEnabled)
                return;
            SpriteRenderer visual = CreateEffectRenderer(EffectRoot(), elephantRenderer, name, vfxMaterial);
            var size = hitSize ?? new Vector2(rules.hitWidth, rules.hitHeight);
            visual.transform.position = start;
            visual.sprite = frames is { Length: > 0 } && frames[0] ? frames[0] : CombatFeedbackDirector.Pixel;
            if (visual.sprite == CombatFeedbackDirector.Pixel)
            {
                visual.color = new Color32(244, 147, 72, 255);
                visual.transform.localScale = new Vector3(size.x / PixelSize, size.y / PixelSize, 1f);
                if (groundEffect)
                    visual.transform.position += Vector3.up * size.y * 0.5f;
            }
            visual.flipX = !angleAlongPath && end.x < start.x;
            float entryLength = laneEntry.HasValue ? Vector2.Distance(start, laneEntry.Value) : 0f;
            float distance = entryLength + Vector2.Distance(laneEntry ?? start, end);
            hazards.Add(new Hazard
            {
                Visual = visual,
                Frames = frames,
                Start = start,
                End = end,
                HitSize = size,
                HitOffset = groundEffect ? Vector2.up * size.y * 0.5f : Vector2.zero,
                Duration = Mathf.Max(Time.fixedDeltaTime, distance / rules.speed),
                LaneEntry = laneEntry ?? start,
                LaneEntryFraction = distance > 0f ? entryLength / distance : 0f,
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
                Hazard hazard = hazards[i];
                Vector2 previous = HazardPosition(hazard);
                hazard.Age = Mathf.Min(hazard.Age + dt, hazard.Duration);
                Vector2 current = HazardPosition(hazard);
                Vector2 direction = (current - previous).normalized;
                if (!hazard.Contacted)
                    hazard.Contacted = TryHit(previous + hazard.HitOffset, current + hazard.HitOffset,
                        hazard.HitSize, hazard.Damage, direction);
                if (i >= hazards.Count || hazards[i] != hazard)
                    return; // A damage event disabled the encounter or cleared its attacks.

                if (hazard.Age >= hazard.Duration)
                {
                    DestroyTemporary(hazard.Visual.gameObject);
                    hazards.RemoveAt(i);
                    continue;
                }

                hazard.Visual.transform.position = current + (hazard.Visual.sprite == CombatFeedbackDirector.Pixel
                    ? hazard.HitOffset : Vector2.zero);
                if (hazard.AngleAlongPath)
                    hazard.Visual.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
                if (hazard.Frames is { Length: > 0 })
                {
                    int index = hazard.PlayOnce
                        ? Mathf.FloorToInt(hazard.Age / hazard.Duration * hazard.Frames.Length)
                        : Mathf.FloorToInt(hazard.Age * FramesPerSecond) % hazard.Frames.Length;
                    Sprite frame = hazard.Frames[index];
                    if (frame)
                        hazard.Visual.sprite = frame;
                }
            }
        }

        private static Vector2 HazardPosition(Hazard hazard)
        {
            float t = hazard.Age / hazard.Duration;
            if (hazard.LaneEntryFraction > 0f)
            {
                if (t <= hazard.LaneEntryFraction)
                    return Vector2.Lerp(hazard.Start, hazard.LaneEntry, t / hazard.LaneEntryFraction);
                return Vector2.Lerp(hazard.LaneEntry, hazard.End, (t - hazard.LaneEntryFraction) / (1f - hazard.LaneEntryFraction));
            }
            return Vector2.Lerp(hazard.Start, hazard.End, t) + Vector2.up * (4f * hazard.Arc * t * (1f - t));
        }

        private bool TryHit(Vector2 start, Vector2 end, Vector2 size, int damage, Vector2 direction)
        {
            if (!hero || !hero.IsAlive)
                return false;
            Bounds bounds = heroCollider ? heroCollider.bounds : new Bounds(HeroPosition, Vector3.zero);
            // Sweep the hitbox center against an expanded hero box to catch fast lane crossings.
            var expanded = new Bounds(new Vector3(bounds.center.x, bounds.center.y, 0f),
                new Vector3(bounds.size.x + size.x, bounds.size.y + size.y, 1f));
            Vector2 delta = end - start;
            bool touches = expanded.Contains(start) || (delta.sqrMagnitude > 0f &&
                expanded.IntersectRay(new Ray(start, delta.normalized), out float distance) && distance <= delta.magnitude);
            if (touches)
                hero.ApplyDamage(new DamagePayload(damage, 0, direction, 0f, false, 0, 0, gameObject, false));
            return touches;
        }

        private void MoveTowardsX(float destination, float distance)
        {
            Vector3 position = transform.position;
            position.x = Mathf.MoveTowards(position.x, destination, distance);
            position.y = groundY;
            transform.position = position;
        }

        private void FaceHero()
        {
            float direction = facing;
            if (playerTarget && !Mathf.Approximately(playerTarget.position.x, transform.position.x))
                direction = playerTarget.position.x < transform.position.x ? -1f : 1f;
            SetFacing(direction);
        }

        private void SetFacing(float direction)
        {
            facing = direction;
            if (elephantRenderer)
                elephantRenderer.flipX = facing < 0f;
            if (hannibalRenderer)
                hannibalRenderer.flipX = facing < 0f;
            PositionHowdah();
        }

        private void PositionHowdah()
        {
            if (!howdahAnchor)
                return;
            howdahAnchor.localPosition = new Vector3(CanonicalHowdahOffsetRight.x * facing,
                CanonicalHowdahOffsetRight.y - currentKneeDrop, 0f);
            if (hannibalRenderer && hannibalRenderer.transform != howdahAnchor)
                hannibalRenderer.transform.position = howdahAnchor.position;
        }

        private void PlayIdle()
        {
            elephantClip.Play(elephantRenderer, elephantIdleFrames, true);
            hannibalClip.Play(hannibalRenderer, hannibalIdleFrames, true);
        }

        private void SetKneeDrop(float drop)
        {
            currentKneeDrop = Mathf.Round(drop / PixelSize) * PixelSize;
            if (elephantRenderer && elephantRenderer.transform != transform)
                elephantRenderer.transform.localPosition = elephantRestPosition - Vector3.up * currentKneeDrop;
            PositionHowdah();
        }

        private bool FinaleReady() => !IsFinaleTriggered && CurrentPhase == 3 &&
            bossData.finaleHpThresholdPct > 0f && currentHp <= MaxHp * bossData.finaleHpThresholdPct;

        public DamageResult ApplyDamage(in DamagePayload payload)
        {
            if (!IsAlive || payload.Amount <= 0 || !isActiveAndEnabled)
                return default;
            if (!IsActive)
            {
                if (!payload.IsPlayerAttack && (!payload.Source || !payload.Source.GetComponentInParent<HeroVitalsAndFervor>()))
                    return default;
                ActivateBossFight();
            }

            int damage = Mathf.Min(currentHp, payload.Amount);
            currentHp -= damage;
            if (currentHp == 0)
            {
                Die(payload);
                return new DamageResult(true, false, false, false, true, damage);
            }

            int priorPhase = CurrentPhase;
            if (bossData.phase3HpThresholdPct > 0f && currentHp <= MaxHp * bossData.phase3HpThresholdPct)
                CurrentPhase = 3;
            else if (bossData.phase2HpThresholdPct > 0f && currentHp <= MaxHp * bossData.phase2HpThresholdPct)
                CurrentPhase = 2;

            if (CurrentPhase != priorPhase)
            {
                rotationIndex = 0;
                InterruptAttack(clearHazards: true);
                if (priorPhase == 1)
                {
                    phaseRoaring = true;
                    restRemaining = settings.phaseRoarSeconds;
                    elephantClip.Play(elephantRenderer, elephantRoarFrames, false);
                    hannibalClip.Play(hannibalRenderer, hannibalCommandFrames, false);
                    PlaySound(CombatSound.ElephantRoar);
                    Shake(settings.phaseRoarShake, Vector2.down);
                }
                else if (!phaseRoaring)
                {
                    restRemaining = settings.openingDelaySeconds;
                    PlayIdle();
                }
            }

            if (FinaleReady() && !phaseRoaring)
            {
                InterruptAttack(clearHazards: true);
                if (!introPlaying && playerTarget)
                    BeginMove(Move.CannaePincerFinale);
            }
            else if (CurrentPhase == priorPhase && currentMove == Move.None && !introRoaring && !phaseRoaring)
            {
                elephantClip.Play(elephantRenderer, elephantHurtFrames, false);
            }

            return new DamageResult(true, false, false, finaleStaggered, false, damage);
        }

        private void Die(in DamagePayload payload)
        {
            IsActive = false;
            introRoaring = false;
            InterruptAttack(clearHazards: true);
            if (bodyCollider)
                bodyCollider.enabled = false;
            elephantClip.Play(elephantRenderer, elephantDeathFrames, false);
            if (hannibalRenderer)
                hannibalRenderer.enabled = false;
            PlaySound(CombatSound.BoulderImpact);

            HeroVitalsAndFervor recipient = payload.Source ? payload.Source.GetComponentInParent<HeroVitalsAndFervor>() : null;
            if (!recipient)
            {
                ResolveHero();
                recipient = hero;
            }
            if (recipient)
                recipient.Gold += bossData.goldReward;
            CombatEventBus.RaiseEnemyKilled(bossId, true, bossData.goldReward);
        }

        private void FinishMove()
        {
            InterruptAttack(clearHazards: false);
            restRemaining = 0f;
            PlayIdle();
        }

        private void InterruptAttack(bool clearHazards)
        {
            currentMove = Move.None;
            charging = false;
            advancing = false;
            if (finaleStaggered)
                SetKneeDrop(0f);
            finaleStaggered = false;
            cues.Clear();
            ClearWarnings();
            ResetTowerVolley();
            if (!clearHazards)
                return;
            foreach (Hazard hazard in hazards)
                DestroyTemporary(hazard.Visual.gameObject);
            hazards.Clear();
        }

        private void OnDisable()
        {
            InterruptAttack(clearHazards: true);
            introPlaying = false;
            introRoaring = false;
            phaseRoaring = false;
            if (effectRoot)
                DestroyTemporary(effectRoot.gameObject);
            effectRoot = null;
            if (bossData != null && IsAlive)
                PlayIdle();
        }

        private void Impact(float shake)
        {
            PlaySound(CombatSound.BoulderImpact);
            Shake(shake, Vector2.down);
        }

        private static void PlaySound(CombatSound sound) => CombatEventBus.RaiseCombatSound(sound);

        private static void Shake(float amount, Vector2 direction)
        {
            if (amount > 0f)
                WaterShockwaveBus.RaiseHeavyImpact(amount, direction);
        }

        private Transform EffectRoot()
        {
            if (effectRoot)
                return effectRoot;
            var root = new GameObject("Cannae Attack Effects");
            if (root.scene != gameObject.scene)
                SceneManager.MoveGameObjectToScene(root, gameObject.scene);
            effectRoot = root.transform;
            return effectRoot;
        }

        private void WarnLane(float fromX, float toX, float y)
        {
            WarnStrip(new Vector2((fromX + toX) * 0.5f, y + PixelSize), new Vector2(toX - fromX, 3f * PixelSize));
        }

        private void WarnShockwaves(float x) => WarnLane(Mathf.Max(arenaMinX, x - settings.shockwave.range),
            Mathf.Min(arenaMaxX, x + settings.shockwave.range), groundY);

        private void WarnStrip(Vector2 center, Vector2 size) =>
            warnings.Add(CreateWarningStrip(EffectRoot(), elephantRenderer, center, size));

        private void WarnLine(Vector2 from, Vector2 to, float width)
        {
            Vector2 delta = to - from;
            SpriteRenderer strip = CreateWarningStrip(EffectRoot(), elephantRenderer, (from + to) * 0.5f,
                new Vector2(delta.magnitude, width));
            strip.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
            warnings.Add(strip);
        }

        private void WarnCircle(Vector2 center, float radius)
        {
            const int segments = 16;
            Vector2 previous = center + Vector2.right * radius;
            for (int i = 1; i <= segments; i++)
            {
                float angle = i * Mathf.PI * 2f / segments;
                var point = center + new Vector2(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius * 0.38f);
                WarnLine(previous, point, 2f * PixelSize);
                previous = point;
            }
        }

        private void PulseWarnings()
        {
            Color color = WarningIvory;
            color.a *= 0.7f + 0.3f * Mathf.Sin(moveAge * 20f);
            foreach (SpriteRenderer warning in warnings)
                warning.color = color;
        }

        private void ClearWarnings()
        {
            foreach (SpriteRenderer warning in warnings)
                DestroyTemporary(warning.gameObject);
            warnings.Clear();
        }

        internal static SpriteRenderer CreateWarningStrip(Transform parent, SpriteRenderer reference, Vector2 center, Vector2 size)
        {
            SpriteRenderer renderer = CreateEffectRenderer(parent, reference, "Punic Attack Warning");
            renderer.sprite = CombatFeedbackDirector.Pixel;
            renderer.color = WarningIvory;
            renderer.sortingLayerName = "PlayFront";
            renderer.transform.position = center;
            size = Vector2.Max(size, Vector2.one * PixelSize);
            renderer.transform.localScale = new Vector3(size.x / PixelSize, size.y / PixelSize, 1f);
            SpriteRenderer outline = CreateEffectRenderer(renderer.transform, renderer, "Obsidian Border");
            outline.sprite = renderer.sprite;
            outline.color = WarningObsidian;
            outline.sortingOrder = renderer.sortingOrder - 1;
            outline.transform.localScale = new Vector3(1f + 2f * PixelSize / size.x, 1f + 2f * PixelSize / size.y, 1f);
            return renderer;
        }

        internal static SpriteRenderer CreateEffectRenderer(Transform parent, SpriteRenderer reference, string name,
            Material material = null)
        {
            var effect = new GameObject(name, typeof(SpriteRenderer));
            effect.transform.SetParent(parent, false);
            var renderer = effect.GetComponent<SpriteRenderer>();
            if (reference)
            {
                renderer.sortingLayerID = reference.sortingLayerID;
                renderer.sortingOrder = reference.sortingOrder + 3;
            }
            if (material)
                renderer.sharedMaterial = material;
            return renderer;
        }

        internal static void DestroyTemporary(GameObject item)
        {
            if (!item)
                return;
            item.SetActive(false);
            if (Application.isPlaying)
                Destroy(item);
            else
                DestroyImmediate(item);
        }

#if UNITY_EDITOR
        private void Reset() => BindCannaeSheets();

        [ContextMenu("Bind Cannae Sprite Sheets")]
        private void BindCannaeSheets()
        {
            const string bossPath = "Assets/Art/Era1/Cannae/Boss/";
            const string vfxPath = "Assets/Art/Era1/Cannae/VFX/";
            const string elephant = bossPath + "BOSS_E1_WarElephant_";
            const string hannibal = bossPath + "BOSS_E1_Hannibal_";
            UnityEditor.Undo.RecordObject(this, "Bind Cannae Sprite Sheets");
            elephantIdleFrames = LoadFrames(elephant + "Idle_12f_Sheet.png", elephantIdleFrames);
            elephantWalkFrames = LoadFrames(elephant + "Walk_12f_Sheet.png", elephantWalkFrames);
            elephantRoarFrames = LoadFrames(elephant + "Roar_12f_Sheet.png", elephantRoarFrames);
            elephantTrunkSlamFrames = LoadFrames(elephant + "TrunkSlam_12f_Sheet.png", elephantTrunkSlamFrames);
            elephantTuskChargeFrames = LoadFrames(elephant + "TuskCharge_12f_Sheet.png", elephantTuskChargeFrames);
            elephantStompFrames = LoadFrames(elephant + "Stomp_12f_Sheet.png", elephantStompFrames);
            elephantHurtFrames = LoadFrames(elephant + "Hurt_12f_Sheet.png", elephantHurtFrames);
            elephantDeathFrames = LoadFrames(elephant + "Death_12f_Sheet.png", elephantDeathFrames);
            hannibalIdleFrames = LoadFrames(hannibal + "Idle_12f_Sheet.png", hannibalIdleFrames);
            hannibalAttackFrames = LoadFrames(hannibal + "Attack_12f_Sheet.png", hannibalAttackFrames);
            hannibalCommandFrames = LoadFrames(hannibal + "Command_12f_Sheet.png", hannibalCommandFrames);
            numidianCavalryFrames = LoadFrames(vfxPath + "VFX_Cannae_NumidianCavalry_12f_Sheet.png", numidianCavalryFrames);
            groundShockwaveFrames = LoadFrames(vfxPath + "VFX_Cannae_GroundShockwave_12f_Sheet.png", groundShockwaveFrames);
            warBannerDropFrames = LoadFrames(vfxPath + "VFX_Cannae_WarBannerDrop_8f_Sheet.png", warBannerDropFrames);
            javelinFrames = LoadFrames("Assets/Art/Era1/Cannae/Enemies/VFX_Cannae_PunicJavelin_8f_Sheet.png", javelinFrames);
            UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(this);
        }

        private static Sprite[] LoadFrames(string path, Sprite[] existing)
        {
            var sprites = new List<Sprite>();
            foreach (UnityEngine.Object asset in UnityEditor.AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (asset is Sprite sprite && sprite.name.StartsWith(System.IO.Path.GetFileNameWithoutExtension(path) + "_F", StringComparison.Ordinal))
                    sprites.Add(sprite);
            }
            if (sprites.Count == 0)
                return existing;
            sprites.Sort((left, right) => string.CompareOrdinal(left.name, right.name));
            return sprites.ToArray();
        }
#endif
    }
}
