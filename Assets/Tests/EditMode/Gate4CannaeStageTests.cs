using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using EpochOfWar.Combat;
using EpochOfWar.Core;
using EpochOfWar.Editor;
using EpochOfWar.Player;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace EpochOfWar.Tests.EditMode
{
    public sealed class Gate4CannaeStageTests
    {
        private const string StageId = "Era1_Boss_Cannae";
        private const string BossId = "boss_e1_hannibal";
        private const string StageArt = "Assets/Art/Era1/StageCannae/";
        private const float IsolatedArenaOffset = -1000f;
        private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly string[] PunicEnemies =
        {
            "enm_e1_cannae_libyan_shieldwall",
            "enm_e1_cannae_balearic_slinger",
            "enm_e1_cannae_iberian_falcata",
            "enm_e1_cannae_numidian_rider",
            "enm_e1_cannae_elephant_warden"
        };

        private readonly List<Object> createdAssets = new List<Object>();
        private Scene previousScene;
        private Scene testScene;
        private bool ownsTestScene;

        [SetUp]
        public void SetUp()
        {
            previousScene = SceneManager.GetActiveScene();
            if (!string.IsNullOrEmpty(previousScene.path))
            {
                testScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                ownsTestScene = true;
            }
            else
            {
                testScene = previousScene;
                ownsTestScene = false;
            }
        }

        [TearDown]
        public void TearDown()
        {
            try
            {
                if (ownsTestScene)
                {
                    if (testScene.IsValid() && testScene.isLoaded)
                        EditorSceneManager.CloseScene(testScene, true);
                    if (previousScene.IsValid() && previousScene.isLoaded)
                        SceneManager.SetActiveScene(previousScene);
                }

                for (int i = createdAssets.Count - 1; i >= 0; i--)
                {
                    if (createdAssets[i])
                        Object.DestroyImmediate(createdAssets[i]);
                }

                if (!ownsTestScene && testScene.IsValid() && testScene.isLoaded)
                {
                    foreach (GameObject root in testScene.GetRootGameObjects())
                    {
                        if (root)
                            Object.DestroyImmediate(root);
                    }
                }
                LogAssert.NoUnexpectedReceived();
            }
            finally
            {
                createdAssets.Clear();
            }
        }

        [Test]
        public void CannaeData_LoadsEightScreensAndFivePunicEnemiesWithDevelopmentDamageLock()
        {
            var data = GameDataLoader.LoadAll();
            Assert.That(data.Stages, Is.Not.Null, "stages_era1.json");
            Assert.That(data.Enemies, Is.Not.Null, "enemies.json");
            Assert.That(data.Bosses, Is.Not.Null, "bosses.json");
            Assert.That(data.ValidateInvariants(), Is.Empty);

            StageData stage = data.GetStage(StageId);
            Assert.That(stage, Is.Not.Null);
            Assert.That(stage.lengthScreens, Is.EqualTo(8f));
            Assert.That(stage.bossId, Is.EqualTo(BossId));
            Assert.That(stage.enemyPool, Is.EquivalentTo(PunicEnemies));
            Assert.That(data.Enemies.enemies.Where(enemy => enemy.faction == "Era1_Cannae_Punic").Select(enemy => enemy.id),
                Is.EquivalentTo(PunicEnemies));

            foreach (string id in PunicEnemies)
                Assert.That(data.GetEnemy(id).attackDamage, Is.EqualTo(1), id);

            BossData boss = data.GetBoss(BossId);
            Assert.That(boss, Is.Not.Null);
            Assert.That(boss.attackDamage, Is.EqualTo(1));
            Assert.That(boss.hazardDamage, Is.EqualTo(1));
            Assert.That(boss.goldReward, Is.EqualTo(150));
            Assert.That(boss.phase2HpThresholdPct, Is.EqualTo(0.66f));
            Assert.That(boss.phase3HpThresholdPct, Is.EqualTo(0.33f));
            Assert.That(boss.finaleHpThresholdPct, Is.EqualTo(0.15f));
            Assert.That(boss.cannae.moves.Select(move => move.id).Distinct().Count(), Is.EqualTo(9));
        }

        [TestCase("TILE_Cannae_ScorchedEarth.png", 1f)]
        [TestCase("TILE_Cannae_AqueductStone.png", 1f)]
        [TestCase("PROP_Cannae_HangingCauldron.png", 0.5f)]
        [TestCase("BG_Sky_CannaeBloodDusk.png", 0.5f)]
        [TestCase("BG_Cannae_SingleSun.png", 0.5f)]
        [TestCase("BG_Cannae_HighClouds.png", 0.5f)]
        [TestCase("BG3_Cannae_EncirclementHills.png", 0f)]
        [TestCase("BG2_Cannae_CavalryDustEncirclement.png", 0f)]
        [TestCase("PROP_Cannae_RomanSiegeTower_FrontRail.png", 0f)]
        public void StageSpriteImport_UsesExpectedPivot(string file, float y)
        {
            Assert.That(PixelArtAssetPostprocessor.TryGetCannaeStagePivot(StageArt + file, out Vector2 pivot), Is.True);
            Assert.That(pivot, Is.EqualTo(new Vector2(0.5f, y)));
            Assert.That(PixelArtAssetPostprocessor.TryGetCannaeStagePivot(
                StageArt + file.Replace(".png", "_NormalMap.png"), out _), Is.False);
            Assert.That(PixelArtAssetPostprocessor.TryGetCannaeStagePivot(
                StageArt + file.Replace(".png", "_MaskTex.png"), out _), Is.False);
        }

        [TestCase("VFX_Cannae_LowerBattleClash_12f_Sheet.png", 0f)]
        [TestCase("VFX_Cannae_VolturnusDust_12f_Sheet.png", 0.5f)]
        public void StageSheetImport_UsesTwelvePixelAlignedFrames(string file, float pivotY)
        {
            Assert.That(PixelArtAssetPostprocessor.TryGetSheetSpec(StageArt + file, out int columns, out int rows,
                out int width, out int height, out Vector2 pivot, out float ppu), Is.True);
            Assert.That((columns, rows, width, height), Is.EqualTo((4, 3, 128, 48)));
            Assert.That(pivot, Is.EqualTo(new Vector2(0.5f, pivotY)));
            Assert.That(ppu, Is.EqualTo(16f));
        }

        [Test]
        public void PunicTowerSheetImport_UsesEightBottomAlignedFrames()
        {
            Assert.That(PixelArtAssetPostprocessor.TryGetSheetSpec(StageArt + "PROP_Cannae_PunicArcherTower_Fire_8f_Sheet.png",
                out int columns, out int rows, out int width, out int height, out Vector2 pivot, out float ppu), Is.True);
            Assert.That((columns, rows, width, height), Is.EqualTo((4, 2, 96, 144)));
            Assert.That(pivot, Is.EqualTo(new Vector2(0.5f, 0f)));
            Assert.That(ppu, Is.EqualTo(16f));
        }

        [Test]
        public void BowWalkAimSheetImport_MatchesRangedShotPivotInPixels()
        {
            const string heroArt = "Assets/Art/Era1/Hero/HiRes32/";
            Assert.That(PixelArtAssetPostprocessor.TryGetSheetSpec(heroArt + "HERO_E1_Bow_WalkAim_12f_Sheet.png",
                out int columns, out int rows, out int width, out int height, out Vector2 pivot, out float ppu), Is.True);
            Assert.That(PixelArtAssetPostprocessor.TryGetSheetSpec(heroArt + "CHAR_Hero_E1_Bow_RangedShot_12f_Sheet.png",
                out _, out _, out int rangedWidth, out int rangedHeight, out Vector2 rangedPivot, out _), Is.True);
            Assert.That((columns, rows, width, height), Is.EqualTo((4, 3, 144, 104)));
            Assert.That(pivot.x * width, Is.EqualTo(rangedPivot.x * rangedWidth).Within(0.001f));
            Assert.That(pivot.y * height, Is.EqualTo(rangedPivot.y * rangedHeight).Within(0.001f));
            Assert.That(ppu, Is.EqualTo(32f));
        }

        [Test]
        public void CannaeBoss_HowdahMirrorsAroundTheElephantAndFollowsItsKneeDrop()
        {
            var boss = Boss(Hero(230f, 0f), 266f, Frames(3));
            var anchor = (Transform)Field(boss, "howdahAnchor");
            Assert.That(anchor.localPosition, Is.EqualTo(new Vector3(1.625f, 5.25f, 0f)));
            Invoke(boss, "SetFacing", 1f);
            Assert.That(anchor.localPosition.x, Is.EqualTo(-1.625f));
            Invoke(boss, "SetKneeDrop", 0.5f);
            Invoke(boss, "SetFacing", -1f);
            Assert.That(anchor.localPosition, Is.EqualTo(new Vector3(1.625f, 4.75f, 0f)));
            var rider = (SpriteRenderer)Field(boss, "hannibalRenderer");
            Assert.That(rider.transform.position, Is.EqualTo(anchor.position));
            Assert.That(rider.sortingOrder, Is.EqualTo(boss.GetComponent<SpriteRenderer>().sortingOrder + 1));
        }

        [Test]
        public void CannaeBuilder_CreatesFiveVistaLayersWithOnlyOneSunRenderer()
        {
            Transform environment = Create("Cannae Vista").transform;
            Type layoutType = typeof(CannaeStageBuilderUtility).GetNestedType("StageLayout", BindingFlags.NonPublic);
            object layout = Activator.CreateInstance(layoutType, new object[] { null, null });
            var bindings = (Array)layoutType.GetMethod("BuildVista").Invoke(layout, new object[] { environment, null });
            Assert.That(bindings, Has.Length.EqualTo(5));

            var sun = environment.GetComponentsInChildren<SpriteRenderer>()
                .Where(renderer => renderer.sprite && renderer.sprite.name == "BG_Cannae_SingleSun").ToArray();
            Assert.That(sun, Has.Length.EqualTo(1));
            Assert.That(sun[0].drawMode, Is.EqualTo(SpriteDrawMode.Simple));
            Assert.That(sun[0].sortingOrder, Is.EqualTo(-15));
            Assert.That(sun[0].transform.position.x, Is.GreaterThan(20f));
            Assert.That(environment.Find("BG_Sky_CannaeBloodDusk").childCount, Is.EqualTo(3));
            Assert.That(environment.Find("BG_Cannae_HighClouds").GetComponent("DriftingCloudLayer"), Is.Not.Null);

            float[] expectedFactors = { 0f, 0.02f, 0.06f, 0.12f, 0.30f };
            for (int i = 0; i < bindings.Length; i++)
            {
                object binding = bindings.GetValue(i);
                Assert.That(binding.GetType().GetField("parallaxFactorX").GetValue(binding), Is.EqualTo(expectedFactors[i]));
            }
        }

        [Test]
        public void CannaeBuilder_WiresBothOpposingPunicTowersAndElevatesTheMidShrine()
        {
            var hero = Hero(249f, 0f);
            var camera = Create("Stage Camera").AddComponent<Camera>();
            Type layoutType = typeof(CannaeStageBuilderUtility).GetNestedType("StageLayout", BindingFlags.NonPublic);
            object layout = Activator.CreateInstance(layoutType, new object[] { null, null });
            Scene active = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(testScene);
            try
            {
                layoutType.GetMethod("BuildRoutes").Invoke(layout, null);
                layoutType.GetMethod("BuildBoss").Invoke(layout, new object[] { hero.transform, camera });
                var boss = testScene.GetRootGameObjects().Select(root => root.GetComponent<CannaeBossController>()).Single(item => item);
                var towers = (SpriteRenderer[])Field(boss, "flankingArcherTowers");
                Assert.That(towers, Has.Length.EqualTo(2));
                Assert.That(towers[0].transform.position, Is.EqualTo(new Vector3(250.8f, 0f, 0f)));
                Assert.That(towers[1].transform.position, Is.EqualTo(new Vector3(291.2f, 0f, 0f)));
                Assert.That(towers[0].flipX, Is.False);
                Assert.That(towers[1].flipX, Is.True);
                Assert.That(towers.All(tower => tower.sortingLayerName == "PlayBack" && tower.sortingOrder == 0), Is.True);
                var frames = (Sprite[])Field(boss, "punicArcherTowerFrames");
                Assert.That(frames, Has.Length.EqualTo(8));
                Assert.That(towers.All(tower => tower.sprite == frames[0]), Is.True);

                var shrine = testScene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<AresStatueSavepoint>())
                    .Single(item => item.name == "ShrineAres_Cannae_Mid");
                Assert.That(shrine.transform.position.y, Is.EqualTo(3.25f));
                Assert.That(shrine.transform.localScale, Is.EqualTo(Vector3.one * 1.32f));

                Invoke(boss, "Awake");
                boss.ActivateBossFight();
                Type move = typeof(CannaeBossController).GetNestedType("Move", BindingFlags.NonPublic);
                Invoke(boss, "BeginMove", Enum.Parse(move, "HowdahCrossfireVolley"));
                float windup = GameDataLoader.LoadAll().GetBoss(BossId).cannae.moves
                    .Single(rules => rules.id == "HowdahCrossfireVolley").windupSeconds;
                SetField(boss, "moveAge", windup - Time.fixedDeltaTime * 0.5f);
                Invoke(boss, "FixedUpdate");
                Assert.That(towers.All(tower => tower.sprite == frames[5]), Is.True);
                var effects = (Transform)Field(boss, "effectRoot");
                Vector3[] origins = effects.Cast<Transform>().Where(shot => shot.name == "Crossfire Javelin")
                    .Select(shot => shot.position).ToArray();
                Assert.That(origins, Is.EquivalentTo(new[]
                {
                    new Vector3(250.8f, 4.5f), new Vector3(291.2f, 4.5f),
                    new Vector3(250.8f, 6.8f), new Vector3(291.2f, 6.8f)
                }));
                Assert.That(effects.Find("Aimed Punic Javelin").position, Is.EqualTo(((Transform)Field(boss, "howdahAnchor")).position));
            }
            finally
            {
                SceneManager.SetActiveScene(active);
            }
        }

        [Test]
        public void CombatHud_LanguageButtonBelongsToTheOverlayCanvasAndSwitchesItsLabel()
        {
            var overlayCanvas = new GameObject("UI_HD_OverlayCanvas", typeof(RectTransform), typeof(Canvas));
            if (overlayCanvas.scene != testScene)
                SceneManager.MoveGameObjectToScene(overlayCanvas, testScene);
            createdAssets.Add(overlayCanvas);
            var hud = Hero(0f, 0f).gameObject.AddComponent<CombatHudController>();
            Invoke(hud, "Awake");
            Invoke(hud, "OnDisable");
            const string preference = "EpochOfWar.Language";
            GameLanguage previous = LocalizationService.CurrentLanguage;
            bool hadPreference = PlayerPrefs.HasKey(preference);
            int previousPreference = PlayerPrefs.GetInt(preference);
            LocalizationService.SetLanguage(GameLanguage.Zh, persist: false);
            Invoke(hud, "OnEnable");
            try
            {
                Invoke(hud, "BuildHud");
                var button = (RectTransform)overlayCanvas.transform.Find("Language Toggle");
                Assert.That(button, Is.Not.Null);
                Assert.That(button.anchorMax, Is.EqualTo(Vector2.one));
                object label = Field(hud, "languageLabel");
                var text = label.GetType().GetProperty("text");
                Assert.That(text.GetValue(label), Is.EqualTo("中/EN"));
                Component control = button.GetComponent("Button");
                Assert.That(control, Is.Not.Null);
                var onClick = (UnityEngine.Events.UnityEvent)control.GetType().GetProperty("onClick").GetValue(control);
                onClick.Invoke();
                Assert.That(LocalizationService.CurrentLanguage, Is.EqualTo(GameLanguage.En));
                Assert.That(text.GetValue(label), Is.EqualTo("EN/中"));
            }
            finally
            {
                Invoke(hud, "OnDisable");
                LocalizationService.SetLanguage(previous, persist: false);
                if (hadPreference)
                    PlayerPrefs.SetInt(preference, previousPreference);
                else
                    PlayerPrefs.DeleteKey(preference);
                PlayerPrefs.Save();
            }
        }

        [Test]
        public void BossIntro_CrossingTriggerLocksMovementPansRoarsThenHandsOffToFight()
        {
            HeroVitalsAndFervor hero = Hero(227.9f, 0f);
            var movement = hero.gameObject.AddComponent<HeroMovementController>();
            var camera = Create("Intro camera", 220f, 3.35f).AddComponent<Camera>();
            Sprite[] frames = Frames(3);
            CannaeBossController boss = Boss(hero, 266f, frames);
            var intro = Create("Cannae Boss Intro").AddComponent<BossIntroDirector>();
            SetField(intro, "heroTransform", hero.transform);
            SetField(intro, "mainCamera", camera);
            SetField(intro, "boss", boss);
            SetField(intro, "triggerX", 228f);
            SetField(intro, "panTargetPos", new Vector2(262f, 4.6f));
            SetField(intro, "introDurationSec", 3.5f);
            Invoke(intro, "Start");

            var sounds = new List<CombatSound>();
            CombatEventBus.OnCombatSound += sounds.Add;
            try
            {
                Invoke(intro, "LateUpdate");
                Assert.That(intro.IsPlaying, Is.False);
                Assert.That(boss.IsActive, Is.False);
                Assert.That(movement.MovementLocked, Is.False);

                hero.transform.position = new Vector3(228f, 0f);
                Invoke(intro, "LateUpdate");
                Assert.That(intro.IsPlaying && movement.MovementLocked, Is.True);
                Assert.That(boss.IsActive, Is.False);

                intro.StepIntro(0.375f);
                float earlyX = camera.transform.position.x;
                Assert.That(earlyX, Is.InRange(220.1f, 240f));
                intro.StepIntro(0.375f);
                Assert.That(camera.transform.position.x, Is.GreaterThan(earlyX).And.LessThan(262f));
                Assert.That(sounds.Contains(CombatSound.ElephantRoar), Is.False);

                intro.StepIntro(0.75f);
                Assert.That(camera.transform.position.x, Is.EqualTo(262f).Within(1f / 16f));
                Assert.That(boss.GetComponent<SpriteRenderer>().sprite, Is.SameAs(frames[1]));
                Assert.That(sounds.Count(sound => sound == CombatSound.ElephantRoar), Is.EqualTo(1));

                intro.StepIntro(1.875f);
                Assert.That(camera.transform.position.x, Is.LessThan(262f));
                Assert.That(intro.IsPlaying && movement.MovementLocked, Is.True);
                Assert.That(boss.IsActive, Is.False);
                intro.StepIntro(0.125f);
                Assert.That(intro.HasPlayed && boss.IsActive, Is.True);
                Assert.That(intro.IsPlaying || movement.MovementLocked, Is.False);
                Assert.That(testScene.GetRootGameObjects().Any(go => go.name == "Cannae Cinematic"), Is.False);

                Invoke(intro, "LateUpdate");
                Assert.That(intro.IsPlaying, Is.False);
                Assert.That(sounds.Count(sound => sound == CombatSound.ElephantRoar), Is.EqualTo(1));
            }
            finally
            {
                CombatEventBus.OnCombatSound -= sounds.Add;
            }
        }

        [Test]
        public void BossFight_ExecutesNineMovesAcrossHpThresholdsAndPaysTheRewardOnce()
        {
            BossData data = GameDataLoader.LoadAll().GetBoss(BossId);
            var hero = Hero(IsolatedArenaOffset + 258f, 3.25f);
            hero.MaxHp = 500;
            CannaeBossController boss = Boss(hero, IsolatedArenaOffset + 266f, Frames(3));
            SetField(boss, "arenaMinX", IsolatedArenaOffset + 220f);
            SetField(boss, "arenaMaxX", IsolatedArenaOffset + 318f);
            Physics2D.SyncTransforms();
            Assert.That(boss.IsActive, Is.False);
            Assert.That(boss.CurrentPhase, Is.EqualTo(1));
            Assert.That(boss.CurrentHp, Is.EqualTo(data.maxHp));
            for (int i = 0; i < 50; i++)
                Invoke(boss, "FixedUpdate");
            Assert.That(boss.CurrentMoveName, Is.Empty);

            var hitAmounts = new List<int>();
            var killRewards = new List<int>();
            void TrackHit(Vector2 direction, int amount) => hitAmounts.Add(amount);
            void TrackKill(string id, bool elite, int reward)
            {
                if (id == BossId && elite)
                    killRewards.Add(reward);
            }

            CombatEventBus.OnHeroHurt += TrackHit;
            CombatEventBus.OnEnemyKilled += TrackKill;
            try
            {
                boss.ActivateBossFight();
                Assert.That(boss.IsActive, Is.True);
                RunMove(boss, hero, "HowdahSpearFeint");
                Assert.That(hitAmounts, Is.EqualTo(new[] { 1 }), "Howdah spear contact damage");
                RunMove(boss, hero, "ShieldAdvanceJavelin");
                int hitsBeforeBarrage = hitAmounts.Count;
                RunMove(boss, hero, "JavelinArcBarrage");
                Assert.That(hitAmounts.Count, Is.GreaterThan(hitsBeforeBarrage), "Falling javelin hazard should make contact");

                int phase2 = Mathf.FloorToInt(data.maxHp * data.phase2HpThresholdPct);
                DamageTo(boss, hero, phase2 + 1);
                Assert.That(boss.CurrentPhase, Is.EqualTo(1));
                DamageTo(boss, hero, phase2);
                Assert.That(boss.CurrentPhase, Is.EqualTo(2));
                hero.transform.position = new Vector3(IsolatedArenaOffset + 250f, 0f);
                Physics2D.SyncTransforms();
                RunMove(boss, hero, "WarElephantMultiTierCharge");
                RunMove(boss, hero, "TrunkSlamShockwave");
                RunMove(boss, hero, "HowdahCrossfireVolley");

                int phase3 = Mathf.FloorToInt(data.maxHp * data.phase3HpThresholdPct);
                DamageTo(boss, hero, phase3 + 1);
                Assert.That(boss.CurrentPhase, Is.EqualTo(2));
                DamageTo(boss, hero, phase3);
                Assert.That(boss.CurrentPhase, Is.EqualTo(3));
                RunMove(boss, hero, "ElephantStompCollapse");
                RunMove(boss, hero, "DoubleEnvelopmentDustRiders");

                int finale = Mathf.FloorToInt(data.maxHp * data.finaleHpThresholdPct);
                DamageTo(boss, hero, finale + 1);
                Assert.That(boss.IsFinaleTriggered, Is.False);
                DamageTo(boss, hero, finale);
                RunMove(boss, hero, "CannaePincerFinale");
                Assert.That(boss.IsFinaleTriggered, Is.True);
                DamageTo(boss, hero, finale - 1);
                RunMove(boss, hero, "ElephantStompCollapse");
                RunMove(boss, hero, "DoubleEnvelopmentDustRiders");
                RunMove(boss, hero, "ElephantStompCollapse");
                Assert.That(hitAmounts, Is.All.EqualTo(1));

                Assert.That(boss.ApplyDamage(Hit(hero, boss.CurrentHp)).Killed, Is.True);
                Assert.That(boss.IsAlive || boss.IsActive, Is.False);
                Assert.That(hero.Gold, Is.EqualTo(150));
                Assert.That(boss.ApplyDamage(Hit(hero, 1)).Applied, Is.False);
                Assert.That(killRewards, Is.EqualTo(new[] { 150 }));
                Assert.That(hero.Gold, Is.EqualTo(150));
            }
            finally
            {
                CombatEventBus.OnHeroHurt -= TrackHit;
                CombatEventBus.OnEnemyKilled -= TrackKill;
            }
        }

        [Test]
        public void ElephantWarden_JavelinHazardAppliesOneDamageOnImpact()
        {
            var hero = Hero(IsolatedArenaOffset + 20f, 0f);
            var warden = Enemy(IsolatedArenaOffset + 24f, "enm_e1_cannae_elephant_warden");
            SetField(warden, "playerTarget", hero.transform);
            SetField(warden, "targetCollider", hero.GetComponent<Collider2D>());
            SetField(warden, "hostileArrowFrames", Frames(8));
            Physics2D.SyncTransforms();

            int hp = hero.CurrentHp;
            float delay = GameDataLoader.LoadAll().Enemies.combatRules.cannae.wardenVolleyDelaySeconds;
            const double start = 100d;
            Invoke(warden, "BeginWardenVolley", start);
            var warning = ((Transform)Field(warden, "wardenVolley")).GetComponentInChildren<SpriteRenderer>();
            Assert.That((Color32)warning.color, Is.EqualTo(new Color32(255, 246, 208, 245)));
            var border = warning.transform.Find("Obsidian Border").GetComponent<SpriteRenderer>();
            Assert.That((Color32)border.color, Is.EqualTo(new Color32(20, 12, 18, 230)));
            Assert.That(border.sortingOrder, Is.LessThan(warning.sortingOrder));
            Invoke(warden, "TickWardenVolley", start + delay * 0.9);
            Assert.That(hero.CurrentHp, Is.EqualTo(hp));
            Invoke(warden, "TickWardenVolley", start + delay + 0.02);
            Assert.That(hero.CurrentHp, Is.EqualTo(hp - 1));
            SetField(hero, "invulnerableUntil", double.NegativeInfinity);
            Invoke(warden, "TickWardenVolley", start + delay + 0.04);
            Assert.That(hero.CurrentHp, Is.EqualTo(hp - 1));
        }

        [Test]
        public void AimedArrow_CutsCauldronRopeAndDamagesEachEnemyInTheBlastOnce()
        {
            float x = IsolatedArenaOffset;
            var hero = Hero(x, 0f);
            var ground = Create("Trap test ground", x + 6f, -0.5f);
            ground.layer = LayerMask.NameToLayer("Ground");
            ground.AddComponent<BoxCollider2D>().size = new Vector2(30f, 1f);
            var cauldron = Create("Hanging Cauldron", x + 5f, 6.6f).transform;
            var rope = Create("Cauldron Rope", x + 5f, 8f);
            Sprite[] frames = Frames(1);
            var ropeArt = rope.AddComponent<SpriteRenderer>();
            ropeArt.sprite = frames[0];
            var hitbox = rope.AddComponent<BoxCollider2D>();
            hitbox.isTrigger = true;
            hitbox.size = new Vector2(0.8f, 1.25f);
            var trap = rope.AddComponent<ShootableHangingTrap>();
            SetField(trap, "cauldron", cauldron);
            SetField(trap, "ropeVisual", ropeArt);
            SetField(trap, "ropeHitCollider", hitbox);
            Invoke(trap, "Awake");

            EnemyUnitController below = Enemy(x + 5f);
            below.gameObject.AddComponent<BoxCollider2D>().offset = Vector2.up;
            EnemyUnitController nearby = Enemy(x + 7f);
            EnemyUnitController farAway = Enemy(x + 12f);
            int belowHp = below.CurrentHp;
            int nearbyHp = nearby.CurrentHp;
            int farHp = farAway.CurrentHp;
            int heroHp = hero.CurrentHp;
            Physics2D.SyncTransforms();

            var arrow = Create("Aimed Arrow").AddComponent<HeroArrowProjectile>();
            Vector3 bowRest = hero.transform.position + new Vector3(0.9375f, 1.953125f);
            WeaponData bow = GameDataLoader.LoadAll().GetWeapon("wep_e1_recurve_bow");
            arrow.LaunchAimed(bowRest, rope.transform.position - bowRest, bow, hero, frames);
            for (int i = 0; i < 40 && arrow.gameObject.activeSelf; i++)
                Invoke(arrow, "StepFlight", 0.02f);

            Assert.That(arrow.gameObject.activeSelf || trap.IsShootableActive || hitbox.enabled || ropeArt.enabled, Is.False);
            Assert.That(trap.HasExploded, Is.False);
            Invoke(trap, "AdvanceFall", 0.1f);
            Assert.That(cauldron.position.y, Is.LessThan(6.6f));
            for (int i = 0; i < 80 && !trap.HasExploded; i++)
                Invoke(trap, "AdvanceFall", 0.02f);

            Assert.That(trap.HasExploded, Is.True);
            Assert.That(cauldron.gameObject.activeSelf, Is.False);
            Assert.That(cauldron.position.y, Is.EqualTo(0f).Within(0.05f));
            Assert.That(below.CurrentHp, Is.EqualTo(belowHp - 45));
            Assert.That(nearby.CurrentHp, Is.EqualTo(nearbyHp - 45));
            Assert.That(farAway.CurrentHp, Is.EqualTo(farHp));
            Assert.That(hero.CurrentHp, Is.EqualTo(heroHp));
        }

        [Test]
        public void LivingBackdrop_AdvancesStaggeredSmokeDustAndEmbersAndReleasesItsPool()
        {
            // The EditMode assembly reaches Rendering via the Editor assembly, with no direct asmdef reference.
            Type type = Type.GetType("EpochOfWar.Rendering.CannaeLivingBackdrop, EpochOfWar.Rendering", throwOnError: true);
            var camera = Create("Backdrop Camera", 20f, 3.35f).AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 11.25f;
            camera.aspect = 16f / 9f;
            Transform hills = Create("Hills").transform;
            Transform first = Create("West Smoke Anchor", 18f, 1.5f).transform;
            Transform second = Create("East Smoke Anchor", 24f, 1.5f).transform;
            first.SetParent(hills);
            second.SetParent(hills);

            var backdrop = (Behaviour)hills.gameObject.AddComponent(type);
            Sprite[] frames = Frames(12);
            SetField(backdrop, "trackedCamera", camera);
            SetField(backdrop, "oppidumSmokeFrames", frames);
            SetField(backdrop, "volturnusDustFrames", frames);
            SetField(backdrop, "pixelSprite", frames[0]);
            SetField(backdrop, "smokeAnchors", new[] { first, second });
            MethodInfo advance = type.GetMethod("Advance");
            advance.Invoke(backdrop, new object[] { 0.25f });

            SpriteRenderer[] generated = hills.GetComponentsInChildren<SpriteRenderer>();
            var smoke = generated.Where(renderer => renderer.sortingLayerName == "BG3").ToArray();
            var dust = generated.Where(renderer => renderer.sortingLayerName == "PlayFront").ToArray();
            var embers = generated.Where(renderer => renderer.sortingLayerName == "Sky").ToArray();
            Assert.That(smoke.Length, Is.EqualTo(2));
            Assert.That(smoke[0].sortingOrder, Is.EqualTo(2));
            Assert.That(smoke[1].sprite, Is.Not.SameAs(smoke[0].sprite), "Staggered smoke phases");
            Assert.That(dust.Length, Is.EqualTo(4));
            Assert.That(dust.All(renderer => renderer.sortingOrder == 16 && Mathf.Approximately(renderer.color.a, 0.38f)), Is.True);
            Assert.That(embers.Length, Is.EqualTo(18));

            Vector3 smokeStart = smoke[0].transform.position;
            Vector3 dustStart = dust[0].transform.position;
            Vector3 emberStart = embers[0].transform.position;
            Sprite dustFrame = dust[0].sprite;
            advance.Invoke(backdrop, new object[] { 0.25f });
            Assert.That(smoke[0].transform.position.y, Is.GreaterThan(smokeStart.y));
            Assert.That(dust[0].transform.position.x, Is.LessThan(dustStart.x));
            Assert.That(dust[0].sprite, Is.Not.SameAs(dustFrame));
            Assert.That(embers[0].transform.position, Is.Not.EqualTo(emberStart));
            Assert.That(hills.GetComponentsInChildren<SpriteRenderer>(), Is.EqualTo(generated));

            backdrop.enabled = false;
            Assert.That(hills.GetComponentsInChildren<SpriteRenderer>(), Is.Empty);
            advance.Invoke(backdrop, new object[] { 1f });
            Assert.That(hills.GetComponentsInChildren<SpriteRenderer>(), Is.Empty);

            backdrop.enabled = true;
            advance.Invoke(backdrop, new object[] { 0f });
            Assert.That(hills.GetComponentsInChildren<SpriteRenderer>().Length, Is.EqualTo(24));
            Object.DestroyImmediate(backdrop);
            Assert.That(hills.GetComponentsInChildren<SpriteRenderer>(), Is.Empty);
        }

        private static void RunMove(CannaeBossController boss, HeroVitalsAndFervor hero, string expected)
        {
            for (int tick = 0; tick < 900 && boss.CurrentMoveName.Length == 0; tick++)
                TickBoss(boss, hero);
            Assert.That(boss.CurrentMoveName, Is.EqualTo(expected));
            for (int tick = 0; tick < 900 && boss.CurrentMoveName == expected; tick++)
                TickBoss(boss, hero);
            Assert.That(boss.CurrentMoveName, Is.Empty, expected + " did not finish");
        }

        private static void TickBoss(CannaeBossController boss, HeroVitalsAndFervor hero)
        {
            // EditMode steps many fixed ticks at one wall-clock time. Let each distinct hit reach the HP check.
            SetField(hero, "invulnerableUntil", double.NegativeInfinity);
            Invoke(boss, "FixedUpdate");
        }

        private static void DamageTo(CannaeBossController boss, HeroVitalsAndFervor hero, int hp)
        {
            Assert.That(boss.ApplyDamage(Hit(hero, boss.CurrentHp - hp)).Applied, Is.True);
            Assert.That(boss.CurrentHp, Is.EqualTo(hp));
        }

        private static DamagePayload Hit(HeroVitalsAndFervor hero, int amount) =>
            new DamagePayload(amount, 0, Vector2.right, 0f, true, 0, 0, hero.gameObject, true);

        private CannaeBossController Boss(HeroVitalsAndFervor hero, float x, Sprite[] frames)
        {
            GameObject go = Create("Hannibal and Surus", x);
            var renderer = go.AddComponent<SpriteRenderer>();
            var boss = go.AddComponent<CannaeBossController>();
            SetField(boss, "playerTarget", hero.transform);
            SetField(boss, "elephantRenderer", renderer);
            SetField(boss, "elephantIdleFrames", new[] { frames[0] });
            SetField(boss, "elephantRoarFrames", new[] { frames[1] });
            SetField(boss, "elephantDeathFrames", new[] { frames[2] });
            SetField(boss, "javelinFrames", frames);
            SetField(boss, "numidianCavalryFrames", frames);
            SetField(boss, "groundShockwaveFrames", frames);
            SetField(boss, "warBannerDropFrames", frames);
            Invoke(boss, "Awake");
            return boss;
        }

        private HeroVitalsAndFervor Hero(float x, float y)
        {
            GameObject go = Create("Test Hero", x, y);
            go.layer = LayerMask.NameToLayer("Player");
            var collider = go.AddComponent<BoxCollider2D>();
            collider.size = new Vector2(0.4f, 1.2f);
            collider.offset = new Vector2(0f, 0.6f);
            return go.AddComponent<HeroVitalsAndFervor>();
        }

        private EnemyUnitController Enemy(float x, string id = "enm_e1_cannae_iberian_falcata")
        {
            GameObject go = Create("Punic Skirmisher", x);
            go.layer = LayerMask.NameToLayer("Enemy");
            go.AddComponent<Rigidbody2D>().gravityScale = 0f;
            go.AddComponent<BoxCollider2D>().offset = Vector2.up * 0.5f;
            var enemy = go.AddComponent<EnemyUnitController>();
            enemy.Initialize(id);
            return enemy;
        }

        private GameObject Create(string name, float x = 0f, float y = 0f)
        {
            var go = new GameObject(name);
            if (go.scene != testScene)
                SceneManager.MoveGameObjectToScene(go, testScene);
            go.transform.position = new Vector3(x, y, 0f);
            createdAssets.Add(go);
            return go;
        }

        private Sprite[] Frames(int count)
        {
            var texture = new Texture2D(count * 2, 2);
            createdAssets.Add(texture);
            var frames = new Sprite[count];
            for (int i = 0; i < count; i++)
            {
                frames[i] = Sprite.Create(texture, new Rect(i * 2, 0, 2, 2), Vector2.one * 0.5f, 16f);
                createdAssets.Add(frames[i]);
            }
            return frames;
        }

        private static void SetField(object target, string name, object value) =>
            target.GetType().GetField(name, PrivateInstance).SetValue(target, value);

        private static object Field(object target, string name) => target.GetType().GetField(name, PrivateInstance).GetValue(target);

        private static void Invoke(object target, string name, params object[] args) =>
            target.GetType().GetMethod(name, PrivateInstance).Invoke(target, args);
    }
}
