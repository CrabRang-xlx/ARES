using System.IO;
using EpochOfWar.Core;
using NUnit.Framework;
using UnityEngine;

namespace EpochOfWar.Tests.EditMode
{
    [TestFixture]
    public sealed class GameDataIntegrityTests
    {
        private static readonly string[] Era1PolearmSheets =
        {
            "CHAR_Hero_E1_Polearm_Idle_12f_Sheet.png",
            "CHAR_Hero_E1_Polearm_Run_12f_Sheet.png",
            "CHAR_Hero_E1_Polearm_DashAttack_12f_Sheet.png",
            "CHAR_Hero_E1_Polearm_Jump_12f_Sheet.png",
            "CHAR_Hero_E1_Polearm_JumpAttack_12f_Sheet.png",
            "CHAR_Hero_E1_Polearm_Combo30_Sheet.png"
        };

        [Test]
        public void AllEightJsonTablesLoadCleanly()
        {
            var loader = GameDataLoader.LoadAll();
            Assert.IsNotNull(loader, "GameDataLoader.LoadAll() returned null.");

            Assert.IsNotNull(loader.Eras, "eras.json failed to load.");
            Assert.IsNotNull(loader.Weapons, "weapons.json failed to load.");
            Assert.IsNotNull(loader.FervorSkills, "fervor_skills.json failed to load.");
            Assert.IsNotNull(loader.Enemies, "enemies.json failed to load.");
            Assert.IsNotNull(loader.Bosses, "bosses.json failed to load.");
            Assert.IsNotNull(loader.ItemsAndRelics, "items_and_relics.json failed to load.");
            Assert.IsNotNull(loader.Events, "events.json failed to load.");
            Assert.IsNotNull(loader.Stages, "stages_era1.json failed to load.");

            var violations = loader.ValidateInvariants();
            Assert.IsNotNull(violations, "ValidateInvariants() returned null instead of a list.");
            Assert.AreEqual(0, violations.Count,
                "Studio balance tables contain invariant violations: " + string.Join("; ", violations));
        }

        [Test]
        public void DevPhaseAllEnemiesAndBossesDealExactlyOneDamage()
        {
            var loader = GameDataLoader.LoadAll();
            Assert.IsNotNull(loader, "GameDataLoader.LoadAll() returned null.");

            foreach (var enemy in loader.Enemies.enemies)
            {
                Assert.AreEqual(1, enemy.attackDamage,
                    $"Enemy '{enemy.id}' must deal exactly 1 damage during the dev phase (DEC-005).");
            }

            foreach (var boss in loader.Bosses.bosses)
            {
                Assert.AreEqual(1, boss.attackDamage,
                    $"Boss '{boss.id}' must deal exactly 1 attack damage during the dev phase (DEC-005).");
                Assert.AreEqual(1, boss.hazardDamage,
                    $"Boss '{boss.id}' must deal exactly 1 hazard damage during the dev phase (DEC-005).");
            }
        }

        [Test]
        public void CampaignAndFervorRulesMatchLockedDesign()
        {
            var loader = GameDataLoader.LoadAll();
            Assert.IsNotNull(loader, "GameDataLoader.LoadAll() returned null.");

            var rules = loader.Eras.campaignRules;
            Assert.AreEqual(4, rules.totalEras, "Campaign must span exactly 4 eras.");
            Assert.IsFalse(rules.allowEndlessLoop, "Endless loop must stay disabled.");
            Assert.AreEqual(12, rules.trackSpacesPerEra, "Each era track must have 12 spaces.");
            Assert.AreEqual(6, rules.warSmokeMax, "War smoke must cap at 6.");
            CollectionAssert.AreEqual(new[] { 1, 2, 2, 3, 3, 4 }, rules.weightedDieFaces,
                "Weighted die faces must stay locked to [1, 2, 2, 3, 3, 4].");

            var fervor = loader.FervorSkills.fervorSystem;
            Assert.AreEqual(4, fervor.segments, "Fervor bar must have 4 segments.");
            Assert.AreEqual(100, fervor.maxPoints, "Fervor must cap at 100 points.");

            Assert.IsNotNull(loader.GetBoss("boss_e1_hannibal"), "Era 1 boss 'boss_e1_hannibal' is missing.");
            var finalBoss = loader.GetBoss("boss_e4_marshal_ney");
            Assert.IsNotNull(finalBoss, "Final boss 'boss_e4_marshal_ney' is missing.");
            Assert.IsTrue(finalBoss.triggersVictoryEnding, "Marshal Ney must trigger the victory ending.");
            Assert.IsNotNull(loader.GetWeapon("wep_e1_pilum"), "Era 1 weapon 'wep_e1_pilum' is missing.");
            Assert.IsNotNull(loader.GetStage("Era1_Thermopylae"), "Era 1 stage 'Era1_Thermopylae' is missing.");
        }

        [Test]
        public void Era1SpearNinetyFrameSheetsAndNormalMapsExist()
        {
            var animDirectory = Path.Combine(Application.dataPath, "Art", "Era1", "Hero", "Anim");

            foreach (var sheetName in Era1PolearmSheets)
            {
                var sheetPath = Path.Combine(animDirectory, sheetName);
                var normalMapPath = Path.Combine(animDirectory,
                    Path.GetFileNameWithoutExtension(sheetName) + "_NormalMap.png");

                Assert.IsTrue(File.Exists(sheetPath), $"Missing Era 1 spear sheet: {sheetPath}");
                Assert.IsTrue(File.Exists(normalMapPath), $"Missing Era 1 spear normal map: {normalMapPath}");
            }
        }
    }
}
