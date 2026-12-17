#nullable disable

using System.Linq;
using EpochOfWar.Combat;
using EpochOfWar.Combat.AgincourtV2;
using EpochOfWar.Combat.Modular;
using EpochOfWar.Core;
using EpochOfWar.Editor;
using EpochOfWar.Player;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EpochOfWar.Tests.EditMode
{
    public sealed class Gate5Era2AgincourtTests
    {
        [Test]
        public void Data_AgincourtStageAndBossExist_AndEnforceDec005DamageLock()
        {
            GameDataLoader data = GameDataLoader.LoadAll();
            StageData stage = data.GetStage("Era2_Boss_Agincourt");
            Assert.IsNotNull(stage, "Missing Era2_Boss_Agincourt in stages_era1.json");
            Assert.AreEqual(2, stage.eraOrder);
            Assert.AreEqual(8, stage.lengthScreens);
            Assert.AreEqual("boss_e2_agincourt", stage.stageEndEliteId);

            BossData boss = data.GetBoss("boss_e2_agincourt");
            Assert.IsNotNull(boss, "Missing boss_e2_agincourt in bosses.json");
            Assert.AreEqual(1, boss.attackDamage, "DEC-005 violation: boss_e2_agincourt attackDamage must be 1");
            Assert.AreEqual(1, boss.hazardDamage, "DEC-005 violation: boss_e2_agincourt hazardDamage must be 1");
            Assert.GreaterOrEqual(boss.maxHp, 500);
        }

        [Test]
        public void RunState_RoutesAllThreeEra2Scenes()
        {
            var run = new RunStateService(GameDataLoader.LoadAll());
            Assert.IsTrue(run.HasPlayableCombatScene("Era2_RainSiegeBridge"));
            Assert.IsTrue(run.HasPlayableCombatScene("Era2_BurningKeep"));
            Assert.IsTrue(run.HasPlayableCombatScene("Era2_Boss_Agincourt"));
            Assert.AreEqual("Era2_Boss_Agincourt", run.ResolveSceneNameForStageId("Era2_Boss_Agincourt"));
        }

        [Test]
        public void Importer_ResolvesAgincourtBossAndEnvironmentSpecs()
        {
            Assert.IsTrue(PixelArtAssetPostprocessor.TryGetSheetSpec(
                "Assets/Art/Era2/BossAgincourt/BOSS_E2_Agincourt_Mounted_Charge_12f_Sheet.png",
                out int cols, out int rows, out int w, out int h, out _, out float ppu));
            Assert.AreEqual((4, 3, 144, 112, 16f), (cols, rows, w, h, ppu));

            Assert.IsTrue(PixelArtAssetPostprocessor.TryGetSheetSpec(
                "Assets/Art/Era2/BossAgincourt/BOSS_E2_Agincourt_Foot_GreatswordFury_16f_Sheet.png",
                out cols, out rows, out w, out h, out _, out ppu));
            Assert.AreEqual((4, 4, 96, 80, 16f), (cols, rows, w, h, ppu));

            Assert.IsTrue(PixelArtAssetPostprocessor.TryGetSheetSpec(
                "Assets/Art/Era2/BossAgincourt/PROP_Agincourt_LongbowTower_12f_Sheet.png",
                out cols, out rows, out w, out h, out _, out ppu));
            Assert.AreEqual((4, 3, 64, 80, 16f), (cols, rows, w, h, ppu));

            Assert.IsTrue(PixelArtAssetPostprocessor.TryGetAgincourtStagePivot(
                "Assets/Art/Era2/StageAgincourt/TILE_Agincourt_MudRoad.png", out Vector2 roadPivot));
            Assert.AreEqual(new Vector2(0.5f, 1f), roadPivot);
        }

        [Test]
        public void AgincourtScene_HasBossIntro_FlankingLongbowTowers_AndTwoPhaseDismountBoss()
        {
            Scene scene = EditorSceneManager.OpenScene(AgincourtStageBuilderUtility.Destination, OpenSceneMode.Single);
            Assert.IsTrue(scene.IsValid());

            GameObject hero = GameObject.Find("Hero_MedievalKnight");
            Assert.IsNotNull(hero, "Hero_MedievalKnight missing from Era2_Boss_Agincourt.unity");

            AresStatueSavepoint[] shrines = Object.FindObjectsByType<AresStatueSavepoint>(FindObjectsInactive.Include, UnityEngine.FindObjectsSortMode.None);
            Assert.GreaterOrEqual(shrines.Length, 3);
            Assert.AreEqual(0, Object.FindObjectsByType<ShootableRopeDrawbridge>(FindObjectsInactive.Include, UnityEngine.FindObjectsSortMode.None).Length,
                "Agincourt V2 must NOT reuse legacy 7.5u drawbridge template.");
            Assert.GreaterOrEqual(Object.FindObjectsByType<AgincourtStakeGate>(FindObjectsInactive.Include, UnityEngine.FindObjectsSortMode.None).Length, 1);
            Assert.GreaterOrEqual(Object.FindObjectsByType<AgincourtMudZone>(FindObjectsInactive.Include, UnityEngine.FindObjectsSortMode.None).Length, 4);
            Assert.GreaterOrEqual(Object.FindObjectsByType<AgincourtStageGate>(FindObjectsInactive.Include, UnityEngine.FindObjectsSortMode.None).Length, 1);
            ArrowQuiverPickup[] quivers = Object.FindObjectsByType<ArrowQuiverPickup>(FindObjectsInactive.Include, UnityEngine.FindObjectsSortMode.None);
            Assert.GreaterOrEqual(quivers.Length, 4);

            BossIntroDirector intro = Object.FindAnyObjectByType<BossIntroDirector>();
            Assert.IsNotNull(intro, "BossIntroDirector missing in Era2_Boss_Agincourt.unity");

            AgincourtBossController boss = Object.FindAnyObjectByType<AgincourtBossController>();
            Assert.IsNotNull(boss, "AgincourtBossController missing in Era2_Boss_Agincourt.unity");
            Assert.AreEqual("boss_e2_agincourt", boss.BossId);

            // Verify arena engagement lock: offscreen damage from x=6 MUST be ignored!
            boss.EnsureInitialized();
            int initialHp = boss.CurrentHp;
            DamageResult offscreenHit = boss.ApplyDamage(new DamagePayload(50, 10, Vector2.right, 1f, false, 5, 0, hero, true));
            Assert.IsFalse(offscreenHit.Applied, "Boss must ignore offscreen sniping before entering arena!");
            Assert.AreEqual(initialHp, boss.CurrentHp);

            // Activate fight and verify Phase 1 -> Phase 2 Dismount transition at <= 50% HP!
            boss.ActivateBossFight();
            Assert.AreEqual(1, boss.CurrentPhase);
            Assert.IsFalse(boss.IsDismounted);

            DamageResult p2Hit = boss.ApplyDamage(new DamagePayload(initialHp / 2 + 10, 20, Vector2.right, 1f, false, 10, 0, hero, true));
            Assert.IsTrue(p2Hit.Applied);
            Assert.AreEqual(2, boss.CurrentPhase, "Boss must transition to Phase 2 Dismounted at <= 50% HP!");
            Assert.IsTrue(boss.IsDismounted);

            // Verify Boss Kill fires CombatEventBus.OnEnemyKilled with boss_e2_agincourt!
            string killedId = null;
            bool killedAsEliteOrBoss = false;
            int killedGold = 0;
            void OnKilled(string id, bool elite, int gold)
            {
                killedId = id;
                killedAsEliteOrBoss = elite;
                killedGold = gold;
            }
            CombatEventBus.OnEnemyKilled += OnKilled;
            try
            {
                boss.SkipTransitionForTest();
                DamageResult lethal = boss.ApplyDamage(new DamagePayload(initialHp, 50, Vector2.right, 1f, false, 10, 0, hero, true));
                Assert.IsTrue(lethal.Applied);
                Assert.IsTrue(lethal.Killed);
                Assert.IsFalse(boss.IsAlive);
                Assert.AreEqual("boss_e2_agincourt", killedId);
                Assert.IsTrue(killedAsEliteOrBoss);
                Assert.GreaterOrEqual(killedGold, 100);
            }
            finally
            {
                CombatEventBus.OnEnemyKilled -= OnKilled;
            }

            Assert.IsTrue(EditorBuildSettings.scenes.Any(s => s.enabled && s.path == AgincourtStageBuilderUtility.Destination),
                "Era2_Boss_Agincourt.unity must be enabled in EditorBuildSettings.");
        }
    }
}
