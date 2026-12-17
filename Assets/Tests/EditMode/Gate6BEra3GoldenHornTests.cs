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
    public sealed class Gate6BEra3GoldenHornTests
    {
        [Test]
        public void Data_GoldenHornStageAndFourNavalEnemiesExist_AndEnforceDec005DamageLock()
        {
            GameDataLoader data = GameDataLoader.LoadAll();
            StageData stage = data.GetStage("Era3_GoldenHorn");
            Assert.IsNotNull(stage, "Missing Era3_GoldenHorn in stages_era1.json");
            Assert.AreEqual(3, stage.eraOrder);
            Assert.AreEqual(7, stage.lengthScreens);
            Assert.AreEqual("enm_e3_elite_admiral_corsair", stage.stageEndEliteId);

            string[] ids =
            {
                "enm_e3_horn_corsair_pike",
                "enm_e3_horn_shield_marine",
                "enm_e3_horn_bombardier",
                "enm_e3_elite_admiral_corsair"
            };
            foreach (string id in ids)
            {
                EnemyData enemy = data.GetEnemy(id);
                Assert.IsNotNull(enemy, $"Missing enemy '{id}' in enemies.json");
                Assert.AreEqual(1, enemy.attackDamage, $"DEC-005 violation: {id} must have attackDamage == 1");
                Assert.AreEqual(3, enemy.eraOrder);
            }
            Assert.IsTrue(data.GetEnemy("enm_e3_horn_shield_marine").frontShielded);
            Assert.IsTrue(data.GetEnemy("enm_e3_elite_admiral_corsair").isElite);
        }

        [Test]
        public void RunState_RoutesEra3GoldenHornAsPlayableScene()
        {
            string tempSave = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "eow_gate6b_horn_test.json");
            if (System.IO.File.Exists(tempSave))
                System.IO.File.Delete(tempSave);

            var run = new RunStateService(GameDataLoader.LoadAll(), tempSave);
            run.StartNewCampaign(seedOverride: 1453);
            Assert.IsTrue(run.HasPlayableCombatScene("Era3_GoldenHorn"));
            Assert.AreEqual("Era3_GoldenHorn", run.ResolveSceneNameForStageId("Era3_GoldenHorn"));

            if (System.IO.File.Exists(tempSave))
                System.IO.File.Delete(tempSave);
        }

        [Test]
        public void Importer_ResolvesGoldenHornEnemyAndStageSpecs()
        {
            Assert.IsTrue(PixelArtAssetPostprocessor.TryGetSheetSpec(
                "Assets/Art/Era3/Enemies/GoldenHorn/ENM_E3_Elite_AdmiralCorsair_OverheadCleave_16f_Sheet.png",
                out int cols, out int rows, out int w, out int h, out _, out float ppu));
            Assert.AreEqual((4, 4, 96, 80, 16f), (cols, rows, w, h, ppu));

            Assert.IsTrue(PixelArtAssetPostprocessor.TryGetSheetSpec(
                "Assets/Art/Era3/StageGoldenHorn/VFX_Horn_WarGalley_12f_Sheet.png",
                out cols, out rows, out w, out h, out _, out ppu));
            Assert.AreEqual((4, 3, 128, 48, 16f), (cols, rows, w, h, ppu));

            Assert.IsTrue(PixelArtAssetPostprocessor.TryGetGoldenHornStagePivot(
                "Assets/Art/Era3/StageGoldenHorn/TILE_Horn_SeaWallQuay.png", out Vector2 quayPivot));
            Assert.AreEqual(new Vector2(0.5f, 1f), quayPivot);
        }

        [Test]
        public void GoldenHornScene_HasEra3HeroRig_Drawbridges_Shrines_AndAdmiralElite()
        {
            Scene scene = EditorSceneManager.OpenScene(GoldenHornStageBuilderUtility.Destination, OpenSceneMode.Single);
            Assert.IsTrue(scene.IsValid());

            GameObject hero = GameObject.Find("Hero_RenaissanceCondottiere");
            Assert.IsNotNull(hero, "Hero_RenaissanceCondottiere missing from Era3_GoldenHorn.unity");

            HeroAnimatorDriver driver = hero.GetComponent<HeroAnimatorDriver>();
            Assert.IsNotNull(driver);
            Assert.GreaterOrEqual(driver.idleFrames.Length, 12);
            Assert.IsTrue(driver.idleFrames[0].name.StartsWith("CHAR_Hero_E3_"));

            AresStatueSavepoint[] shrines = Object.FindObjectsByType<AresStatueSavepoint>(FindObjectsInactive.Include, UnityEngine.FindObjectsSortMode.None);
            Assert.GreaterOrEqual(shrines.Length, 2);
            ShootableRopeDrawbridge[] drawbridges = Object.FindObjectsByType<ShootableRopeDrawbridge>(FindObjectsInactive.Include, UnityEngine.FindObjectsSortMode.None);
            Assert.AreEqual(2, drawbridges.Length, "Expected 2 un-jumpable 7.5u chained harbor drawbridges.");
            ArrowQuiverPickup[] quivers = Object.FindObjectsByType<ArrowQuiverPickup>(FindObjectsInactive.Include, UnityEngine.FindObjectsSortMode.None);
            Assert.GreaterOrEqual(quivers.Length, 4);

            EnemyUnitController[] enemies = Object.FindObjectsByType<EnemyUnitController>(FindObjectsInactive.Include, UnityEngine.FindObjectsSortMode.None);
            Assert.GreaterOrEqual(enemies.Length, 18);
            Assert.IsTrue(enemies.Any(e => e.EnemyId == "enm_e3_horn_corsair_pike"));
            Assert.IsTrue(enemies.Any(e => e.EnemyId == "enm_e3_horn_shield_marine"));
            Assert.IsTrue(enemies.Any(e => e.EnemyId == "enm_e3_horn_bombardier"));
            EnemyUnitController elite = enemies.FirstOrDefault(e => e.EnemyId == "enm_e3_elite_admiral_corsair");
            Assert.IsNotNull(elite, "Missing Stage-End Elite Admiral of the Golden Horn.");
            Assert.IsTrue(elite.IsElite);

            Assert.IsTrue(EditorBuildSettings.scenes.Any(s => s.enabled && s.path == GoldenHornStageBuilderUtility.Destination),
                "Era3_GoldenHorn.unity must be enabled in EditorBuildSettings.");
        }
    }
}
