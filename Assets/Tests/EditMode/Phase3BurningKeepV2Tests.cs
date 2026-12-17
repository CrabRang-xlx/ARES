#nullable disable

using System.Linq;
using EpochOfWar.Combat;
using EpochOfWar.Combat.AcreV2;
using EpochOfWar.Combat.Modular;
using EpochOfWar.Combat.OrleansV2;
using EpochOfWar.Core;
using EpochOfWar.Editor;
using EpochOfWar.Player;
using EpochOfWar.Rendering;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EpochOfWar.Tests.EditMode
{
    public sealed class Phase3BurningKeepV2Tests
    {
        [TearDown]
        public void TearDown() => EncounterSignalBus.ClearAllForTests();

        [Test]
        public void AcreV2_DataAndImporter_All5GroundedEnemiesDamageOne_AndSheetSpecsValid()
        {
            AcreV2RulesData rules = AcreV2RulesData.Load();
            Assert.AreEqual(1, rules.heroDamageLock);
            Assert.AreEqual(-1.35f, rules.seaSurfaceY, 0.01f);
            Assert.AreEqual(1.80f, rules.heatPlumeApexBonus, 0.01f);

            string[] sheets =
            {
                "Assets/Art/Era2/Enemies/BurningKeep/ENM_E2_AcreV2_CliffAssassin_Idle_12f_Sheet.png",
                "Assets/Art/Era2/Enemies/BurningKeep/ENM_E2_AcreV2_BarrelRoller_Walk_12f_Sheet.png",
                "Assets/Art/Era2/Enemies/BurningKeep/ENM_E2_AcreV2_FireCage_Attack_12f_Sheet.png",
                "Assets/Art/Era2/Enemies/BurningKeep/ENM_E2_AcreV2_SiphonCrew_Vent_12f_Sheet.png",
                "Assets/Art/Era2/Enemies/BurningKeep/ENM_E2_Elite_ChainWarden_Attack_16f_Sheet.png"
            };
            foreach (string p in sheets)
            {
                Assert.IsTrue(PixelArtAssetPostprocessor.TryGetSheetSpec(p, out int cols, out int rows, out _, out _, out _, out float ppu), $"Missing spec for {p}");
                Assert.AreEqual(4, cols);
                Assert.AreEqual(16f, ppu);
                Assert.GreaterOrEqual(rows, 3);
            }
        }

        [Test]
        public void AcreV2_Scene_HasNoSixShipsOrCatapults_AndHasAllMechanismsAndFiveArchetypes()
        {
            Scene scene = EditorSceneManager.OpenScene(BurningKeepStageBuilderUtility.Destination, OpenSceneMode.Single);
            Assert.IsTrue(scene.IsValid());

            BattlefieldStageDirector dir = Object.FindAnyObjectByType<BattlefieldStageDirector>();
            Assert.IsNotNull(dir);
            Assert.IsFalse(dir.enableCatapultSalvos, "Acre V2 must have ZERO catapult salvos.");
            Assert.AreEqual(0, dir.catapultAnchors.Length);
            Assert.AreEqual(0, dir.warShips.Length, "Acre V2 must NOT have the legacy 6-ship row.");

            AcreHarborTheaterDirector theater = Object.FindAnyObjectByType<AcreHarborTheaterDirector>();
            Assert.IsNotNull(theater);
            Assert.AreEqual(2, theater.LandingBoatCount, "Acre V2 theater must have exactly 2 distant landing boats.");

            AcreCharredDropPlank[] planks = Object.FindObjectsByType<AcreCharredDropPlank>(FindObjectsInactive.Include, UnityEngine.FindObjectsSortMode.None);
            Assert.GreaterOrEqual(planks.Length, 6);
            foreach (AcreCharredDropPlank plank in planks)
            {
                Assert.AreEqual(10, plank.gameObject.layer, "One-way planks MUST stay on Layer 10.");
                PlatformEffector2D eff = plank.GetComponent<PlatformEffector2D>();
                Assert.IsNotNull(eff);
                Assert.IsTrue(eff.useOneWay);
            }

            AcreV2ArchetypeBootstrap[] boots = Object.FindObjectsByType<AcreV2ArchetypeBootstrap>(FindObjectsInactive.Include, UnityEngine.FindObjectsSortMode.None);
            Assert.IsTrue(boots.Any(b => b.Archetype == AcreV2EnemyArchetype.CliffAssassin));
            Assert.IsTrue(boots.Any(b => b.Archetype == AcreV2EnemyArchetype.BarrelRoller));
            Assert.IsTrue(boots.Any(b => b.Archetype == AcreV2EnemyArchetype.FireCage));
            Assert.IsTrue(boots.Any(b => b.Archetype == AcreV2EnemyArchetype.SiphonCrew));
            Assert.IsTrue(boots.Any(b => b.Archetype == AcreV2EnemyArchetype.ChainWarden));
        }

        [Test]
        public void AcreV2_SlamDrawbridge_Seals10uGapOnlyAfterChainSevered()
        {
            var root = new GameObject("TestBridge");
            var pivot = new GameObject("Pivot");
            var deck = new GameObject("Deck");
            deck.layer = 10;
            var deckCol = deck.AddComponent<BoxCollider2D>();
            var chain = new GameObject("Chain");
            var bridge = root.AddComponent<AcreSlamDrawbridge>();
            bridge.Configure(pivot.transform, deckCol, chain, 0.40f);

            try
            {
                Assert.IsFalse(bridge.IsDown);
                Assert.IsFalse(bridge.IsDeckSolid);
                Assert.IsTrue(bridge.TriggerMechanism(MechanismTriggerKind.CrossbowShot, Vector2.zero, Vector2.right, root));
                bridge.StepBridge(0.20f);
                Assert.IsFalse(bridge.IsDeckSolid, "Bridge deck must remain non-solid while rotating down.");
                bridge.StepBridge(0.25f);
                Assert.IsTrue(bridge.IsDown);
                Assert.IsTrue(bridge.IsDeckSolid);
                Assert.IsFalse(chain.activeSelf);
            }
            finally
            {
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(pivot);
                Object.DestroyImmediate(deck);
                Object.DestroyImmediate(chain);
            }
        }

        [Test]
        public void AcreV2_CharredDropPlank_CollapsesAfter0_60sAndRespawnsAfter6s()
        {
            var go = new GameObject("TestPlank");
            var col = go.AddComponent<BoxCollider2D>();
            var sr = go.AddComponent<SpriteRenderer>();
            var plank = go.AddComponent<AcreCharredDropPlank>();
            plank.Configure(col, sr, 0.60f, 6.0f);

            try
            {
                Assert.IsTrue(plank.IsSolid);
                plank.TriggerWarning();
                plank.StepPlank(0.58f);
                Assert.IsTrue(plank.IsSolid);
                plank.StepPlank(0.05f);
                Assert.IsFalse(plank.IsSolid);
                plank.StepPlank(6.1f);
                Assert.IsTrue(plank.IsSolid);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void AcreV2_BucketDrop_IgnitesSeaFireWallAndRetreatsBothBoats()
        {
            var theaterGo = new GameObject("TestTheater");
            var b1 = new GameObject("Boat1");
            var b2 = new GameObject("Boat2");
            b1.transform.localPosition = new Vector3(58f, -1.6f, 0f);
            b2.transform.localPosition = new Vector3(82f, -1.6f, 0f);
            var segs = Enumerable.Range(0, 6).Select(i => new GameObject("Seg" + i)).ToArray();
            var theater = theaterGo.AddComponent<AcreHarborTheaterDirector>();
            theater.Configure(new[] { b1.transform, b2.transform }, segs, 8.0f, 3.2f);

            var bucketGo = new GameObject("TestBucket");
            var bucketVis = new GameObject("Vis");
            bucketVis.transform.position = new Vector3(69f, 5.0f, 0f);
            var chainVis = new GameObject("Chain");
            var bucket = bucketGo.AddComponent<AcreSeaFireBucketChain>();
            bucket.Configure(bucketVis.transform, chainVis, -1.35f, 0.10f);

            try
            {
                Assert.AreEqual(AcreHarborTheaterState.DockSkirmish, theater.CurrentState);
                Assert.IsTrue(bucket.TriggerMechanism(MechanismTriggerKind.CrossbowShot, Vector2.zero, Vector2.right, bucketGo));
                for (int i = 0; i < 40; i++)
                    bucket.StepBucket(0.05f);
                Assert.IsTrue(bucket.IsSpent);
                Assert.AreEqual(AcreHarborTheaterState.SeaFireWall, theater.CurrentState);
                Assert.AreEqual(6, theater.ActiveSeaFireSegments);
                Assert.IsTrue(theater.BoatsRetreating);

                theater.StepTheater(3.5f);
                Assert.Less(b1.transform.localPosition.x, 48f);
                Assert.Greater(b2.transform.localPosition.x, 92f);
                theater.StepTheater(5.0f);
                Assert.AreEqual(AcreHarborTheaterState.BurningHarbor, theater.CurrentState);
                Assert.AreEqual(4, theater.ActiveSeaFireSegments);
                Assert.AreEqual(-7.66f, AcreHarborTheaterDirector.ComputeHorizonScreenY(20.45f), 0.05f);
            }
            finally
            {
                Object.DestroyImmediate(theaterGo);
                Object.DestroyImmediate(b1);
                Object.DestroyImmediate(b2);
                foreach (var s in segs) Object.DestroyImmediate(s);
                Object.DestroyImmediate(bucketGo);
                Object.DestroyImmediate(bucketVis);
                Object.DestroyImmediate(chainVis);
            }
        }

        [Test]
        public void AcreV2_FireCage_Deterministic2_2sPendulum_AndPinDropLandsOnDeck()
        {
            var deck = new GameObject("TestCageDeck");
            deck.layer = 10;
            deck.transform.position = new Vector3(114f, 7.1f, 0f);
            deck.AddComponent<BoxCollider2D>().size = new Vector2(12f, 1.0f);

            var go = new GameObject("TestCage");
            go.transform.position = new Vector3(114f, 10.5f, 0f);
            var actor = go.AddComponent<ModularEnemyActor>();
            actor.Configure("enm_e2_acre_fire_cage", EnemyMotorKind.Stationary, 36, 16, false, WeakPointTag.CagePin);
            var mod = new AcreCagePendulumModule(null, 12f, 0f, 11.3f, 7.6f);
            actor.AddModule(mod);

            try
            {
                actor.StepTick(0.55f);
                Assert.AreEqual(12f, mod.CurrentAngleDeg, 0.5f);
                actor.StepTick(1.65f);
                Assert.AreEqual(0f, mod.CurrentAngleDeg, 0.5f);

                Assert.IsTrue(actor.OnWeakPointTriggered(MechanismTriggerKind.CrossbowShot, Vector2.zero, Vector2.right, go));
                for (int i = 0; i < 40; i++)
                    actor.StepTick(0.05f);
                Assert.IsTrue(mod.IsLanded);
                Assert.AreEqual(7.6f, go.transform.position.y, 0.05f);
            }
            finally
            {
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(deck);
            }
        }

        [Test]
        public void AcreV2_Warden_CageStunAndFinalCutWindow_AndExecutedSignal()
        {
            var go = new GameObject("TestWarden");
            var actor = go.AddComponent<ModularEnemyActor>();
            actor.Configure("enm_e2_elite_acre_warden", EnemyMotorKind.Walk, 250, 95, true, WeakPointTag.FurnaceCore);
            var mod = new AcreWardenModule(null, 20f);
            actor.AddModule(mod);
            bool executed = false;
            void OnSig(EncounterSignal s) { if (s.Kind == "acre.warden_executed") executed = true; }
            EncounterSignalBus.OnSignalPublished += OnSig;

            try
            {
                actor.ReceiveSignal(new EncounterSignal("acre.warden_cage_stun", Vector2.zero, 2f, go));
                Assert.IsTrue(mod.IsStunned);
                Assert.IsTrue(actor.OnWeakPointTriggered(MechanismTriggerKind.CrossbowShot, Vector2.zero, Vector2.right, go));
                Assert.Less(actor.CurrentHp, 250);

                actor.ApplyDamage(new DamagePayload(120, 40, Vector2.right, 1f, true, 0, 1, go, false));
                actor.StepTick(0.05f);
                Assert.IsTrue(mod.IsFinalCutWindow);

                actor.ApplyDamage(new DamagePayload(200, 40, Vector2.right, 1f, true, 0, 1, go, false));
                Assert.IsFalse(actor.IsAlive);
                Assert.IsTrue(executed);
            }
            finally
            {
                EncounterSignalBus.OnSignalPublished -= OnSig;
                Object.DestroyImmediate(go);
            }
        }
    }
}
