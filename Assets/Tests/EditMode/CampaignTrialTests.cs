using System;
using System.IO;
using System.Linq;
using EpochOfWar.Core;
using NUnit.Framework;
using UnityEngine;

namespace EpochOfWar.Tests.EditMode
{
    public class CampaignTrialTests
    {
        private string path;
        private RunStateService run;
        private GameDataLoader data;
        [SetUp]
        public void Setup()
        {
            GameDataLoader.PreviewInTests = true;
            path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
            data = GameDataLoader.LoadAll();
            run = new RunStateService(data, path);
            run.StartNewCampaign(300);
        }
        [TearDown]
        public void Cleanup()
        {
            GameDataLoader.PreviewInTests = false;
            if (File.Exists(path)) File.Delete(path);
        }

        [TestCase(0,69)]
        [TestCase(5,82)]
        public void EdictUsesUnroundedDamage(int level, int expected)
        {
            var d = data.GetWeapon("wep_e3_zweihander").baseDamage *
                (1 + level * data.Weapons.blacksmithRules.damageBonusPerLevelPct) *
                data.GetFervorSkill("skill_zhanyu").damageMultiplierOfMelee;
            var hit = new DamagePayload(1,0,Vector2.zero,0,false,0,0,null,true,
                rawSkill:d,bossFraction:data.Trial.edict);
            Assert.AreEqual(expected,hit.AgainstBoss(data.GetBoss("boss_e3_constantine_xi").maxHp));
        }

        [TestCase(3,475)]
        [TestCase(4,552)]
        public void LateCampaignTwoStagesAndReload(int era,int expected)
        {
            while(run.State.eraOrder<era) Assert.True(run.AdvanceToNextEra());
            run.SelectEraPreference(WorldMapNodeType.Merchant);
            run.AdjustWarSmoke(20);
            Assert.AreEqual(8,run.State.warSmoke);
            Assert.True(run.State.finalPending);
            var first = run.NextTrialStage();
            int balance=run.State.gold;
            for (int i=0;i<2;i++)
            {
                string id=run.NextTrialStage();
                Assert.AreEqual(i==0, first==id);
                run.PrepareBattleEntry(id,0,false);
                run.RecordBattleVictory(run.TrialStageReward(id,false),false);
                Assert.AreEqual(0,run.RecordBattleVictory(400,false));
                run=new RunStateService(data,path);
                Assert.True(run.TryLoad());
            }
            Assert.IsNull(run.NextTrialStage());
            Assert.AreEqual(expected,run.State.gold-balance);
            Assert.AreEqual(0,run.State.currentTileIndex);
            Assert.AreEqual(8,run.State.warSmoke);
        }

        [Test]
        public void EraTwoBossShopCompletesBeforeEraThreeAndSurvivesReload()
        {
            Assert.True(run.AdvanceToNextEra());
            Assert.AreEqual(2, run.State.eraOrder);

            run.PrepareBattleEntry("Era2_Boss_Agincourt", run.State.nodes.Length - 1, isBoss: true);
            run.RecordBattleVictory(240, isBoss: true);
            Assert.True(run.State.awaitingPostBossChoice);
            Assert.False(run.State.era1Completed);

            run.CompletePostBossShopVisit();
            Assert.False(run.State.awaitingPostBossChoice);
            Assert.True(run.State.era1Completed);

            run = new RunStateService(data, path);
            Assert.True(run.TryLoad());
            Assert.AreEqual(2, run.State.eraOrder);
            Assert.True(run.State.era1Completed);

            Assert.True(run.AdvanceToNextEra());
            Assert.AreEqual(3, run.State.eraOrder);
            Assert.True(run.HasPlayableCombatScene("Era3_TheodosianWalls"));
            Assert.True(run.HasPlayableCombatScene("Era3_GoldenHorn"));
            Assert.AreEqual("Era3_Boss_StRomanus", run.ResolveSceneNameForStageId("Era3_Boss_StRomanus"));
            Assert.True(File.Exists("Assets/Scenes/Era3_Boss_StRomanus.unity"));
        }

        [Test]
        public void LegacyPendingBattleIsRestoredWithoutLosingCampaignProgress()
        {
            run.AdvanceToNextEra();
            run.AdvanceToNextEra();
            const string stage = "Era3_TheodosianWalls";
            run.PrepareBattleEntry(stage, 4, isBoss: false, bonusGold: 25);
            run.State.fieldInstance = string.Empty;
            int gold = run.State.gold;
            run.Save();

            var reloaded = new RunStateService(data, path);
            Assert.IsTrue(reloaded.TryLoad());
            Assert.AreEqual(3, reloaded.State.eraOrder);
            Assert.AreEqual(gold, reloaded.State.gold);
            Assert.AreEqual(stage, reloaded.State.pendingBattleStageId);
            Assert.AreEqual(25, reloaded.State.pendingBattleBonusGold);
            Assert.IsTrue(reloaded.FieldActive);
        }

        [Test]
        public void FourthEraBossVictoryCompletesCampaignAndSurvivesReload()
        {
            while (run.State.eraOrder < 4)
                Assert.IsTrue(run.AdvanceToNextEra());

            run.PrepareBattleEntry("Era4_Boss_Waterloo", run.State.nodes.Length - 1, isBoss: true);
            run.RecordBattleVictory(0, isBoss: true);

            var reloaded = new RunStateService(data, path);
            Assert.IsTrue(reloaded.TryLoad());
            Assert.IsTrue(reloaded.State.campaignFinished);
            Assert.IsFalse(reloaded.State.awaitingPostBossChoice);
            Assert.IsEmpty(reloaded.State.pendingBattleStageId);
            Assert.IsFalse(reloaded.AdvanceToNextEra());
        }

        [Test]
        public void RespawnCannotFarmTheSameSpawn()
        {
            Assert.True(run.ClaimSpawn("stage/pos1"));
            Assert.False(run.ClaimSpawn("stage/pos1"));
            Assert.AreEqual(3,run.ClaimMedallionHeal(10));
            run.Save();
            run=new RunStateService(data,path);
            Assert.True(run.TryLoad());
            Assert.False(run.ClaimSpawn("stage/pos1"));
            Assert.AreEqual(1,run.ClaimMedallionHeal(1));
        }

        [TestCase(1,90)]
        [TestCase(2,110)]
        public void ForgeCapsAtThree(int era,int compensation)
        {
            if(era==2) run.AdvanceToNextEra();
            var choice = new EventChoiceData { id="pray_forge", freeUpgradeMelee=true };
            int gold=run.State.gold;
            for(int i=0;i<4;i++) Assert.True(run.TryApplyEventChoice(choice,out _));
            Assert.AreEqual(3,run.GetWeaponUpgradeLevel(run.State.equippedMeleeWeaponId));
            Assert.AreEqual(gold+compensation,run.State.gold);
        }

        [Test]
        public void TrialConfiguration()
        {
            Assert.AreEqual(29,data.GetWeapon("wep_e2_warhammer").baseDamage);
            Assert.AreEqual(68,data.GetWeapon("wep_e3_partisan").rangePx);
            Assert.AreEqual(16,data.GetWeapon("wep_e3_zweihander").fervorGainPerHit);
            Assert.AreEqual(6,data.FervorSkills.fervorSystem.gainOnHurt);
            Assert.AreEqual(.25f,data.GetFervorSkill("skill_zhishang").healPercentMaxHp);
            Assert.AreEqual(9,data.GetFervorSkill("skill_cuihuo").durationSec);
            Assert.AreEqual(1.25f,data.GetFervorSkill("skill_cuihuo").meleeDamageMultiplier);
            Assert.IsTrue(data.Enemies.enemies.Where(e=>e.eraOrder==3).All(e=>e.goldFirstClear==(e.isElite?80:15)));
        }
    }
}
