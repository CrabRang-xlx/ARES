using System;
using System.IO;
using NUnit.Framework;
using EpochOfWar.Core;
namespace EpochOfWar.Tests.EditMode
{
    public class LateRecoveryTests
    {
        string path;
        RunStateService run;
        const string Bridge="Era4_IronBridgeTrench";
        [SetUp] public void Begin()
        {
            GameDataLoader.PreviewInTests=true;
            path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".json");
            run=new RunStateService(null,path);
            run.StartNewCampaign(789);
            for(int i=0;i<3;i++)run.AdvanceToNextEra();
            run.SelectEraPreference(WorldMapNodeType.Merchant);
        }
        [TearDown] public void End()
        {
            GameDataLoader.PreviewInTests=false;
            if(File.Exists(path))File.Delete(path);
        }
        void Reload(){
            run=new RunStateService(null,path);
            Assert.IsTrue(run.TryLoad());
        }
        [TestCase(false,false)]
        [TestCase(true,false)]
        [TestCase(true,true)]
        public void ExitPaysOnce(bool before,bool after)
        {
            run.PrepareBattleEntry(Bridge,1,false);
            int start=run.State.gold;
            run.State.fieldEliteDown=true;
            run.State.fieldEscrow=290;
            run.State.fieldWave=5;
            run.MarkField(4);
            if(before)Reload();
            Assert.IsTrue(run.FieldHas(4)&&run.State.fieldEliteDown);
            Assert.AreEqual(start,run.State.gold);
            Assert.AreEqual(290,run.RecordBattleVictory(80,false));
            if(after)Reload();
            int smoke=run.State.warSmoke;
            Assert.AreEqual(0,run.RecordBattleVictory(290,false));
            Assert.AreEqual(0,run.State.fieldEscrow);
            Assert.AreEqual(start+290,run.State.gold);
            Assert.AreEqual(smoke,run.State.warSmoke);
        }
        [Test] public void StoreResumesWithoutAnotherCharge()
        {
            run.State.supplyOpen=true;run.State.gold=200;run.Save();Reload();
            Assert.IsTrue(run.State.supplyOpen&&!run.State.supplyUsed);
            Assert.IsTrue(run.TryBuyActiveItem("item_war_salve"));
            Reload();Reload();
            Assert.AreEqual(145,run.State.gold);
            Assert.IsTrue(run.State.supplyOpen&&!run.State.supplyUsed);
            Assert.IsTrue(Array.Exists(run.State.activeItems,s=>s.itemId=="item_war_salve"));
        }
        [Test] public void BatchAndMechanismsStayInInstance()
        {
            run.PrepareBattleEntry(Bridge,1,false);
            run.State.fieldBatch=2;run.State.fieldWave=11;run.MarkField(2);Reload();
            Assert.IsTrue(run.FieldHas(2));Assert.IsFalse(run.FieldHas(4));
            Assert.AreEqual(11,run.State.fieldWave);Assert.AreEqual(2,run.State.fieldBatch);
            run.MarkField(4);Reload();Assert.IsTrue(run.FieldHas(6));
            run.RecordBattleVictory(290,false);
            run.PrepareBattleEntry("Era4_LaHayeSainte",2,false);
            Assert.AreEqual(0,run.State.fieldFlags);Assert.AreEqual(0,run.State.fieldBatch);
        }
    }
}
