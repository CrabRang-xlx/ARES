#nullable disable

using System.Linq;
using EpochOfWar.Combat;
using EpochOfWar.Combat.AcreV2;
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
    public sealed class Gate5Era2BurningKeepTests
    {
        [Test]
        public void Data_BurningKeepStageAndFourEnemiesExist_AndEnforceDec005DamageLock()
        {
            GameDataLoader data = GameDataLoader.LoadAll();
            StageData stage = data.GetStage("Era2_BurningKeep");
            Assert.IsNotNull(stage, "Missing Era2_BurningKeep in stages_era1.json");
            Assert.AreEqual(2, stage.eraOrder);
            Assert.AreEqual(6, stage.lengthScreens);
            Assert.AreEqual("enm_e2_elite_acre_warden", stage.stageEndEliteId);

            string[] ids =
            {
                "enm_e2_acre_cliff_assassin",
                "enm_e2_acre_barrel_roller",
                "enm_e2_acre_fire_cage",
                "enm_e2_acre_siphon_crew",
                "enm_e2_elite_acre_warden"
            };
            foreach (string id in ids)
            {
                EnemyData enemy = data.GetEnemy(id);
                Assert.IsNotNull(enemy, $"Missing enemy '{id}' in enemies.json");
                Assert.AreEqual(1, enemy.attackDamage, $"DEC-005 violation: {id} must have attackDamage == 1");
                Assert.AreEqual(2, enemy.eraOrder);
            }
            Assert.IsTrue(data.GetEnemy("enm_e2_elite_acre_warden").isElite);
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

            AresStatueSavepoint[] shrines = Object.FindObjectsByType<AresStatueSavepoint>(FindObjectsInactive.Include, UnityEngine.FindObjectsSortMode.None);
            Assert.GreaterOrEqual(shrines.Length, 4);
            Assert.AreEqual(0, Object.FindObjectsByType<ShootableRopeDrawbridge>(FindObjectsInactive.Include, UnityEngine.FindObjectsSortMode.None).Length,
                "Acre V2 must NOT reuse legacy twin 7.5u drawbridges.");
            Assert.GreaterOrEqual(Object.FindObjectsByType<AcreSlamDrawbridge>(FindObjectsInactive.Include, UnityEngine.FindObjectsSortMode.None).Length, 1);
            Assert.GreaterOrEqual(Object.FindObjectsByType<AcreHeatPlume>(FindObjectsInactive.Include, UnityEngine.FindObjectsSortMode.None).Length, 1);
            Assert.GreaterOrEqual(Object.FindObjectsByType<AcreSeaFireBucketChain>(FindObjectsInactive.Include, UnityEngine.FindObjectsSortMode.None).Length, 1);
            Assert.GreaterOrEqual(Object.FindObjectsByType<AcreCharredDropPlank>(FindObjectsInactive.Include, UnityEngine.FindObjectsSortMode.None).Length, 6);
            ArrowQuiverPickup[] quivers = Object.FindObjectsByType<ArrowQuiverPickup>(FindObjectsInactive.Include, UnityEngine.FindObjectsSortMode.None);
            Assert.GreaterOrEqual(quivers.Length, 4);

            GameObject bg3 = GameObject.Find("BG3_AcreLayer");
            Assert.IsNotNull(bg3, "BG3_AcreLayer missing from Era2_BurningKeep.unity");
            Assert.IsNotNull(bg3.GetComponent("OrleansLivingBackdrop"), "Living backdrop missing on BG3_AcreLayer");

            ModularEnemyActor[] enemies = Object.FindObjectsByType<ModularEnemyActor>(FindObjectsInactive.Include, UnityEngine.FindObjectsSortMode.None);
            Assert.GreaterOrEqual(enemies.Length, 14);
            Assert.IsTrue(enemies.Any(e => e.EnemyId == "enm_e2_acre_cliff_assassin"));
            Assert.IsTrue(enemies.Any(e => e.EnemyId == "enm_e2_acre_barrel_roller"));
            Assert.IsTrue(enemies.Any(e => e.EnemyId == "enm_e2_acre_fire_cage"));
            Assert.IsTrue(enemies.Any(e => e.EnemyId == "enm_e2_acre_siphon_crew"));
            ModularEnemyActor warden = enemies.FirstOrDefault(e => e.EnemyId == "enm_e2_elite_acre_warden");
            Assert.IsNotNull(warden, "Missing Stage-End Elite Chain Warden in Acre V2.");
            Assert.IsTrue(warden.IsElite);

            Assert.IsTrue(EditorBuildSettings.scenes.Any(s => s.enabled && s.path == BurningKeepStageBuilderUtility.Destination),
                "Era2_BurningKeep.unity must be enabled in EditorBuildSettings.");
        }
    }
}
