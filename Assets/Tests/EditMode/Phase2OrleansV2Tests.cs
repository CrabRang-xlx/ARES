#nullable disable

using EpochOfWar.Combat.Modular;
using EpochOfWar.Combat.OrleansV2;
using EpochOfWar.Core;
using EpochOfWar.Editor;
using NUnit.Framework;
using UnityEngine;

namespace EpochOfWar.Tests.EditMode
{
    public sealed class Phase2OrleansV2Tests
    {
        [TearDown]
        public void TearDown()
        {
            EncounterSignalBus.ClearAllForTests();
        }

        [Test]
        public void Importer_ResolvesOrleansV5VistaPivotsAndAllFiveV2EnemySheets()
        {
            Assert.IsTrue(PixelArtAssetPostprocessor.TryGetOrleansStagePivot(
                "Assets/Art/Era2/StageOrleans/TILE_OrleansV2_RainStoneBridge.png", out Vector2 roadPivot));
            Assert.AreEqual(new Vector2(0.5f, 1f), roadPivot);

            Assert.IsTrue(PixelArtAssetPostprocessor.TryGetOrleansStagePivot(
                "Assets/Art/Era2/StageOrleans/BG3_OrleansV5_LoireCathedralVista.png", out Vector2 bg3Pivot));
            Assert.AreEqual(new Vector2(0.5f, 0f), bg3Pivot);

            Assert.IsTrue(PixelArtAssetPostprocessor.TryGetSheetSpec(
                "Assets/Art/Era2/StageOrleans/PROP_OrleansV2_DrownedBell_12f_Sheet.png",
                out int bc, out int br, out int bw, out int bh, out _, out float bppu));
            Assert.AreEqual((4, 3, 64, 80, 16f), (bc, br, bw, bh, bppu));

            Assert.IsTrue(PixelArtAssetPostprocessor.TryGetSheetSpec(
                "Assets/Art/Era2/Enemies/Orleans/ENM_E2_Elite_OilGateMaster_Vent_16f_Sheet.png",
                out int ec, out int er, out int ew, out int eh, out _, out float eppu));
            Assert.AreEqual((4, 4, 96, 80, 16f), (ec, er, ew, eh, eppu));

            Assert.IsTrue(PixelArtAssetPostprocessor.TryGetSheetSpec(
                "Assets/Art/Era2/Enemies/Orleans/ENM_E2_OrlV2_OilCart_Walk_12f_Sheet.png",
                out int oc, out int orows, out int ow, out int oh, out _, out float oppu));
            Assert.AreEqual((4, 3, 112, 80, 16f), (oc, orows, ow, oh, oppu));
        }

        [Test]
        public void PushableBatteringRam_PushesEastAndLocksIntoBreachWithMilestone()
        {
            var hero = new GameObject("HeroTest");
            var ramGo = new GameObject("RamTest");
            var bridgeCol = new GameObject("BreachBridgeTest");
            bridgeCol.SetActive(false);

            string milestone = null;
            EncounterSignalBus.OnSignalPublished += s => { if (s.Kind == "theater.milestone") milestone = s.Payload; };

            try
            {
                hero.transform.position = new Vector3(17.5f, 0f, 0f);
                ramGo.transform.position = new Vector3(20.0f, 0f, 0f);
                var ram = ramGo.AddComponent<PushableBatteringRam>();
                ram.Configure(hero.transform, 18f, 22f, bridgeCol);

                ram.StepPush(0.5f);
                Assert.Greater(ramGo.transform.position.x, 20.5f);
                Assert.IsFalse(ram.IsLockedInBreach);

                hero.transform.position = new Vector3(ramGo.transform.position.x - 2.5f, 0f, 0f);
                ram.StepPush(1.2f);
                Assert.IsTrue(ram.IsLockedInBreach);
                Assert.IsTrue(bridgeCol.activeSelf);
                Assert.AreEqual("orleans_ram_breach", milestone);
            }
            finally
            {
                Object.DestroyImmediate(hero);
                Object.DestroyImmediate(ramGo);
                Object.DestroyImmediate(bridgeCol);
            }
        }

        [Test]
        public void CollapsingBridgePlank_WarnsSnapsAndRespawnsCleanly()
        {
            var go = new GameObject("PlankTest");
            try
            {
                var col = go.AddComponent<BoxCollider2D>();
                var sr = go.AddComponent<SpriteRenderer>();
                var plank = go.AddComponent<CollapsingBridgePlank>();
                plank.TriggerCollapseWarning();
                Assert.IsTrue(plank.IsWarning);

                plank.StepPlank(0.75f);
                Assert.IsTrue(plank.IsCollapsed);
                Assert.IsFalse(col.enabled);
                Assert.IsFalse(sr.enabled);

                plank.StepPlank(4.2f);
                Assert.IsFalse(plank.IsCollapsed);
                Assert.IsTrue(col.enabled);
                Assert.IsTrue(sr.enabled);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void OilValveAndGateMaster_ValveDivertSpikesBoilerIntoOverpressureVent()
        {
            var valveGo = new GameObject("ValveTest");
            var masterGo = new GameObject("OilGateMasterTest");
            try
            {
                var valve = valveGo.AddComponent<OrleansOilValveMechanism>();
                valve.Configure(null, null);

                var actor = masterGo.AddComponent<ModularEnemyActor>();
                actor.Configure("enm_e2_elite_oil_gate_master", EnemyMotorKind.Walk, 210, 65, true, WeakPointTag.FurnaceCore);
                var boot = masterGo.AddComponent<OrleansV2ArchetypeBootstrap>();
                boot.ConfigureArchetype(OrleansV2EnemyArchetype.OilGateMaster);
                boot.AttachModule();

                // First valve triggers divert signal (25 -> 80)
                Assert.IsTrue(valve.TriggerMechanism(MechanismTriggerKind.CrossbowShot, Vector2.zero, Vector2.right, valveGo));
                Assert.IsTrue(valve.IsTriggered);
                actor.ReceiveSignal(new EncounterSignal("orleans.oil_valve_divert", Vector2.zero, 16f, valveGo));

                // Second valve divert signal pushes pressure 80 -> 100 -> Venting!
                actor.ReceiveSignal(new EncounterSignal("orleans.oil_valve_divert", Vector2.zero, 16f, valveGo));
                Assert.IsTrue(boot.IsBoilerVenting, "OilGateMaster should enter 4s Boiler Overpressure Vent after valve diversions.");
            }
            finally
            {
                Object.DestroyImmediate(valveGo);
                Object.DestroyImmediate(masterGo);
            }
        }

        [Test]
        public void RoofWinchCrank_HoistsPortcullisAndPublishesSluiceMilestone()
        {
            var hero = new GameObject("HeroCrankTest");
            var gate = new GameObject("GateCrankTest");
            var winchGo = new GameObject("WinchTest");
            string milestone = null;
            EncounterSignalBus.OnSignalPublished += s => { if (s.Kind == "theater.milestone") milestone = s.Payload; };

            try
            {
                var gateCol = gate.AddComponent<BoxCollider2D>();
                hero.transform.position = new Vector3(181f, 6.2f, 0f);
                winchGo.transform.position = new Vector3(181.5f, 6.2f, 0f);
                var crank = winchGo.AddComponent<RoofWinchCrankMechanism>();
                crank.Configure(hero.transform, gate.transform, 1.0f, 4.6f);

                crank.StepCrank(0.5f);
                Assert.IsFalse(crank.IsOpened);
                Assert.Greater(gate.transform.position.y, 2.0f);

                crank.StepCrank(0.6f);
                Assert.IsTrue(crank.IsOpened);
                Assert.IsFalse(gateCol.enabled);
                Assert.AreEqual("orleans_sluice_opened", milestone);
            }
            finally
            {
                Object.DestroyImmediate(hero);
                Object.DestroyImmediate(gate);
                Object.DestroyImmediate(winchGo);
            }
        }
    }
}
