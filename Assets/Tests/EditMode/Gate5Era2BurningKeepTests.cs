#nullable disable

using System.Linq;
using EpochOfWar.Combat;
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
    public sealed class Gate5Era2BurningKeepTests
    {
        [Test]
        public void Data_BurningKeepStageAndFourEnemiesExist_AndEnforceDec005DamageLock()
        {
            GameDataLoader data = GameDataLoader.LoadAll();
            StageData stage = data.GetStage("Era2_BurningKeep");
            Assert.IsNotNull(stage, "Missing Era2_BurningKeep in stages_era1.json");
            Assert.AreEqual(2, stage.eraOrder);
            Assert.AreEqual(7, stage.lengthScreens);
            Assert.AreEqual("enm_e2_elite_keep_warden", stage.stageEndEliteId);

            string[] ids =
            {
                "enm_e2_keep_halberdier",
                "enm_e2_keep_shield_knight",
                "enm_e2_keep_crossbow",
                "enm_e2_elite_keep_warden"
            };
            foreach (string id in ids)
            {
                EnemyData enemy = data.GetEnemy(id);
                Assert.IsNotNull(enemy, $"Missing enemy '{id}' in enemies.json");
                Assert.AreEqual(1, enemy.attackDamage, $"DEC-005 violation: {id} must have attackDamage == 1");
                Assert.AreEqual(2, enemy.eraOrder);
            }
            Assert.IsTrue(data.GetEnemy("enm_e2_keep_shield_knight").frontShielded);
            Assert.IsTrue(data.GetEnemy("enm_e2_elite_keep_warden").isElite);
        }

        [Test]
        public void RunState_RoutesEra2BurningKeepToPlayableScene()
        {
            var run = new RunStateService(GameDataLoader.LoadAll());
            Assert.IsTrue(run.HasPlayableCombatScene("Era2_BurningKeep"));
            Assert.AreEqual("Era2_BurningKeep", run.ResolveSceneNameForStageId("Era2_BurningKeep"));
        }

        [Test]
        public void Importer_ResolvesBurningKeepEnemyAndPropSpecs()
        {
            Assert.IsTrue(PixelArtAssetPostprocessor.TryGetSheetSpec(
                "Assets/Art/Era2/Enemies/BurningKeep/ENM_E2_Elite_KeepWarden_OverheadCleave_16f_Sheet.png",
                out int cols, out int rows, out int w, out int h, out _, out float ppu));
            Assert.AreEqual((4, 4, 96, 80, 16f), (cols, rows, w, h, ppu));

            Assert.IsTrue(PixelArtAssetPostprocessor.TryGetSheetSpec(
                "Assets/Art/Era2/StageBurningKeep/VFX_Acre_EmberAsh_12f_Sheet.png",
                out cols, out rows, out w, out h, out _, out ppu));
            Assert.AreEqual((4, 3, 128, 96, 16f), (cols, rows, w, h, ppu));

            Assert.IsTrue(PixelArtAssetPostprocessor.TryGetBurningKeepStagePivot(
                "Assets/Art/Era2/StageBurningKeep/TILE_Acre_LimestoneWall.png", out Vector2 wallPivot));
            Assert.AreEqual(new Vector2(0.5f, 1f), wallPivot);
        }

        [Test]
        public void BurningKeepScene_HasEra2KnightRig_Drawbridges_Shrines_EmberAsh_AndKeepWardenElite()
        {
            Scene scene = EditorSceneManager.OpenScene(BurningKeepStageBuilderUtility.Destination, OpenSceneMode.Single);
            Assert.IsTrue(scene.IsValid());

            GameObject hero = GameObject.Find("Hero_MedievalKnight");
            Assert.IsNotNull(hero, "Hero_MedievalKnight missing from Era2_BurningKeep.unity");

            HeroAnimatorDriver driver = hero.GetComponent<HeroAnimatorDriver>();
            Assert.IsNotNull(driver);
            Assert.GreaterOrEqual(driver.idleFrames.Length, 12);
            Assert.GreaterOrEqual(driver.runFrames.Length, 12);
            Assert.GreaterOrEqual(driver.bowWalkAimFrames.Length, 12);

            AresStatueSavepoint[] shrines = Object.FindObjectsByType<AresStatueSavepoint>(FindObjectsInactive.Include);
            Assert.GreaterOrEqual(shrines.Length, 2);
            ShootableRopeDrawbridge[] drawbridges = Object.FindObjectsByType<ShootableRopeDrawbridge>(FindObjectsInactive.Include);
            Assert.AreEqual(2, drawbridges.Length, "Expected 2 un-jumpable 7.5u chained drawbridges in Burning Keep.");
            ArrowQuiverPickup[] quivers = Object.FindObjectsByType<ArrowQuiverPickup>(FindObjectsInactive.Include);
            Assert.GreaterOrEqual(quivers.Length, 4);

            GameObject bg3 = GameObject.Find("BG3_AcreLayer");
            Assert.IsNotNull(bg3, "BG3_AcreLayer missing from Era2_BurningKeep.unity");
            Assert.IsNotNull(bg3.GetComponent("OrleansLivingBackdrop"), "Living backdrop missing on BG3_AcreLayer");

            EnemyUnitController[] enemies = Object.FindObjectsByType<EnemyUnitController>(FindObjectsInactive.Include);
            Assert.GreaterOrEqual(enemies.Length, 18);
            Assert.IsTrue(enemies.Any(e => e.EnemyId == "enm_e2_keep_halberdier"));
            Assert.IsTrue(enemies.Any(e => e.EnemyId == "enm_e2_keep_shield_knight"));
            Assert.IsTrue(enemies.Any(e => e.EnemyId == "enm_e2_keep_crossbow"));
            EnemyUnitController warden = enemies.FirstOrDefault(e => e.EnemyId == "enm_e2_elite_keep_warden");
            Assert.IsNotNull(warden, "Missing Stage-End Elite Grand Warden of the Burning Keep.");
            Assert.IsTrue(warden.IsElite);

            Assert.IsTrue(EditorBuildSettings.scenes.Any(s => s.enabled && s.path == BurningKeepStageBuilderUtility.Destination),
                "Era2_BurningKeep.unity must be enabled in EditorBuildSettings.");
        }
    }
}
