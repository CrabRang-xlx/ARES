#nullable disable

using System.Linq;
using EpochOfWar.Combat;
using EpochOfWar.Combat.AgincourtV2;
using EpochOfWar.Combat.Modular;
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
    public sealed class Phase4AgincourtV2Tests
    {
        [TearDown]
        public void TearDown() => EncounterSignalBus.ClearAllForTests();

        [Test]
        public void AgincourtV2_DataAndImporter_All5EnemiesDamageOne_NoCatapultNoShips()
        {
            AgincourtV2RulesData rules = AgincourtV2RulesData.Load();
            Assert.AreEqual(1, rules.heroDamageLock);
            Assert.AreEqual(0.55f, rules.mudSpeedMultiplier, 0.01f);
            Assert.AreEqual(7.00f, rules.windCycleSec, 0.01f);

            GameDataLoader data = GameDataLoader.LoadAll();
            string[] ids =
            {
                "enm_e2_ag_mud_hound",
                "enm_e2_ag_stake_ambusher",
                "enm_e2_ag_longbow_bearer",
                "enm_e2_ag_canopy_scout",
                "enm_e2_ag_elite_rain_commander"
            };
            foreach (string id in ids)
            {
                EnemyData e = data.GetEnemy(id);
                Assert.IsNotNull(e, $"Missing {id}");
                Assert.AreEqual(1, e.attackDamage);
                Assert.AreEqual(2, e.eraOrder);
            }

            string[] sheets =
            {
                "Assets/Art/Era2/Enemies/Agincourt/ENM_E2_AginV2_MudHound_Idle_12f_Sheet.png",
                "Assets/Art/Era2/Enemies/Agincourt/ENM_E2_AginV2_StakeAmbusher_Attack_12f_Sheet.png",
                "Assets/Art/Era2/Enemies/Agincourt/ENM_E2_AginV2_SignalBannerman_Walk_12f_Sheet.png",
                "Assets/Art/Era2/Enemies/Agincourt/ENM_E2_AginV2_CanopyScout_Death_12f_Sheet.png",
                "Assets/Art/Era2/Enemies/Agincourt/ENM_E2_Elite_RainCommander_Attack_16f_Sheet.png"
            };
            foreach (string p in sheets)
            {
                Assert.IsTrue(PixelArtAssetPostprocessor.TryGetSheetSpec(p, out int cols, out int rows, out _, out _, out _, out float ppu));
                Assert.AreEqual(4, cols);
                Assert.AreEqual(16f, ppu);
                Assert.GreaterOrEqual(rows, 3);
            }
        }

        [Test]
        public void AgincourtV2_Scene_DualRouteTrench_AllFiveArchetypes_AndBossUntouched()
        {
            Scene scene = EditorSceneManager.OpenScene(AgincourtStageBuilderUtility.Destination, OpenSceneMode.Single);
            Assert.IsTrue(scene.IsValid());

            BattlefieldStageDirector dir = Object.FindAnyObjectByType<BattlefieldStageDirector>();
            Assert.IsNotNull(dir);
            Assert.IsFalse(dir.enableCatapultSalvos);
            Assert.AreEqual(0, dir.catapultAnchors.Length);
            Assert.AreEqual(0, dir.warShips.Length);

            Assert.IsNotNull(Object.FindAnyObjectByType<AgincourtWindDirector>());
            Assert.IsNotNull(Object.FindAnyObjectByType<AgincourtStormTheater>());
            Assert.IsNotNull(Object.FindAnyObjectByType<AgincourtStakeGate>());
            AgincourtStageGate s6Gate = Object.FindAnyObjectByType<AgincourtStageGate>();
            Assert.IsNotNull(s6Gate);
            Assert.AreEqual(230.4f, s6Gate.transform.position.x, 0.2f);
            Assert.IsFalse(s6Gate.IsBlocking, "L17: S6 passage marker must never trap Hero with an invisible wall.");

            AgincourtV2ArchetypeBootstrap[] boots = Object.FindObjectsByType<AgincourtV2ArchetypeBootstrap>(FindObjectsInactive.Include, UnityEngine.FindObjectsSortMode.None);
            Assert.IsTrue(boots.Any(b => b.Archetype == AgincourtV2EnemyArchetype.MudHound));
            Assert.IsTrue(boots.Any(b => b.Archetype == AgincourtV2EnemyArchetype.StakeAmbusher));
            Assert.IsTrue(boots.Any(b => b.Archetype == AgincourtV2EnemyArchetype.SignalBannerman));
            Assert.IsTrue(boots.Any(b => b.Archetype == AgincourtV2EnemyArchetype.CanopyScout));
            Assert.IsTrue(boots.Any(b => b.Archetype == AgincourtV2EnemyArchetype.RainCommander));

            // Strictly ZERO new modular enemies inside untouched Boss arena x >= 236!
            Assert.IsTrue(boots.All(b => b.transform.position.x < 236f));
            AgincourtBossController boss = Object.FindAnyObjectByType<AgincourtBossController>();
            Assert.IsNotNull(boss);
            Assert.AreEqual("boss_e2_agincourt", boss.BossId);
            Assert.AreEqual(273.5f, boss.transform.position.x, 0.2f);
        }

        [Test]
        public void AgincourtV2_StakeGate_TwoVolleysShatter_Vs_CrossbowShotLaidBridge()
        {
            var g1 = new GameObject("Gate1");
            var c1 = new GameObject("Cov1").AddComponent<BoxCollider2D>();
            var b1 = new GameObject("Br1").AddComponent<BoxCollider2D>();
            var gate1 = g1.AddComponent<AgincourtStakeGate>();
            gate1.Configure(g1.transform, c1, b1, 0.65f);

            var g2 = new GameObject("Gate2");
            var c2 = new GameObject("Cov2").AddComponent<BoxCollider2D>();
            var b2 = new GameObject("Br2").AddComponent<BoxCollider2D>();
            var gate2 = g2.AddComponent<AgincourtStakeGate>();
            gate2.Configure(g2.transform, c2, b2, 0.65f);

            try
            {
                gate1.OnVolleyImpact();
                Assert.AreEqual(StakeGateState.Standing1, gate1.State);
                Assert.IsTrue(gate1.IsCoverActive);
                gate1.OnVolleyImpact();
                Assert.AreEqual(StakeGateState.Shattered, gate1.State);
                Assert.IsFalse(gate1.IsCoverActive);
                Assert.IsFalse(gate1.IsBridgeActive);

                Assert.IsTrue(gate2.TriggerMechanism(MechanismTriggerKind.CrossbowShot, Vector2.zero, Vector2.right, g2));
                gate2.StepGate(0.70f);
                Assert.AreEqual(StakeGateState.LaidBridge, gate2.State);
                Assert.IsFalse(gate2.IsCoverActive);
                Assert.IsTrue(gate2.IsBridgeActive);
            }
            finally
            {
                Object.DestroyImmediate(g1); Object.DestroyImmediate(c1.gameObject); Object.DestroyImmediate(b1.gameObject);
                Object.DestroyImmediate(g2); Object.DestroyImmediate(c2.gameObject); Object.DestroyImmediate(b2.gameObject);
            }
        }

        [Test]
        public void AgincourtV2_WindDirector_7sCycle_HeadwindSuppressedInLeeZone()
        {
            var go = new GameObject("TestWind");
            var wind = go.AddComponent<AgincourtWindDirector>();
            try
            {
                // t=1s: TailwindGust
                wind.StepWind(1.0f);
                var sTail = wind.Sample(170f, 7f);
                Assert.AreEqual(AgincourtWindPhase.TailwindGust, sTail.Phase);
                Assert.AreEqual(1.4f, sTail.AirDriftX, 0.02f);
                Assert.AreEqual(0.80f, sTail.WestArrowSpeedMul, 0.01f);

                // t=5s: Lull
                wind.StepWind(4.0f);
                Assert.AreEqual(AgincourtWindPhase.Lull, wind.Sample(170f, 7f).Phase);

                // t=8s: HeadwindGust outside LeeZone, suppressed to Lull inside LeeZone (124..159)!
                wind.StepWind(3.0f);
                var sHeadOut = wind.Sample(170f, 7f);
                Assert.AreEqual(AgincourtWindPhase.HeadwindGust, sHeadOut.Phase);
                Assert.AreEqual(-1.4f, sHeadOut.AirDriftX, 0.02f);
                Assert.AreEqual(1.00f, sHeadOut.WestArrowSpeedMul, 0.01f);

                var sHeadLee = wind.Sample(135f, 7f);
                Assert.AreEqual(AgincourtWindPhase.Lull, sHeadLee.Phase);
                Assert.AreEqual(0f, sHeadLee.AirDriftX, 0.001f);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void AgincourtV2_StormTheater_FlashRevealsSilhouettes_AndMetalPoleConductsDamageOne()
        {
            var go = new GameObject("TestStorm");
            var sil = new GameObject("Sil");
            var storm = go.AddComponent<AgincourtStormTheater>();
            storm.Configure(new[] { sil }, new Vector2(191f, 0f), 5.0f);

            var heroGo = new GameObject("TestHero");
            heroGo.transform.position = new Vector3(190.5f, 0f, 0f);
            var vitals = heroGo.AddComponent<HeroVitalsAndFervor>();

            try
            {
                Assert.IsFalse(storm.SilhouettesVisible);
                storm.StepStorm(5.60f, vitals);
                Assert.IsTrue(storm.SilhouettesVisible);
                Assert.AreEqual(0, storm.ConductedStrikeCount, "Flash without fallen metal pole must deal ZERO damage.");

                storm.StepStorm(0.50f, vitals); // back to Calm
                storm.RegisterConductingPole(new Vector2(190.5f, 0f));
                Assert.IsTrue(storm.HasConductingPole);
                int hpBefore = vitals.CurrentHp;
                storm.StepStorm(5.55f, vitals);
                Assert.AreEqual(1, storm.ConductedStrikeCount);
                Assert.AreEqual(hpBefore - 1, vitals.CurrentHp, "DEC-005: Conducted lightning must deal strictly 1 damage to Hero.");
            }
            finally
            {
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(sil);
                Object.DestroyImmediate(heroGo);
            }
        }

        [Test]
        public void AgincourtV2_RainCommander_HornInterrupt_AndKillOpensS6Gate()
        {
            var gateGo = new GameObject("S6Gate");
            var gateCol = gateGo.AddComponent<BoxCollider2D>();
            var gate = gateGo.AddComponent<AgincourtStageGate>();
            gate.Configure(gateCol, null);

            var heroGo = new GameObject("TargetHero");
            heroGo.transform.position = new Vector3(218f, 0.9f, 0f);

            var cmdGo = new GameObject("TestCommander");
            cmdGo.transform.position = new Vector3(221f, 0.9f, 0f);
            var actor = cmdGo.AddComponent<ModularEnemyActor>();
            actor.Configure("enm_e2_ag_elite_rain_commander", EnemyMotorKind.Stationary, 210, 80, true, WeakPointTag.None, false, heroGo.transform);
            var mod = new RainNightCommanderModule(null, 20f);
            actor.AddModule(mod);

            bool broken = false;
            void OnSig(EncounterSignal s) { if (s.Kind == "agincourt.commander_horn_broken") broken = true; }
            EncounterSignalBus.OnSignalPublished += OnSig;

            try
            {
                Assert.IsFalse(gate.IsBlocking, "L17: S6 gate must never block Hero with an invisible wall.");
                actor.StepTick(2.1f); // starts 1.4s Horn
                Assert.IsTrue(mod.IsBlowingHorn);
                actor.ApplyDamage(new DamagePayload(15, 10, Vector2.right, 1f, false, 0, 1, heroGo, false));
                Assert.IsTrue(mod.IsInterrupted);
                Assert.IsTrue(broken);

                actor.ApplyDamage(new DamagePayload(250, 50, Vector2.right, 1f, true, 0, 1, heroGo, false));
                Assert.IsFalse(actor.IsAlive);
                Assert.IsTrue(gate.IsOpen, "Killing Rain Commander must open S6 exit gate for Boss handoff.");
                Assert.IsFalse(gate.IsBlocking);
            }
            finally
            {
                EncounterSignalBus.OnSignalPublished -= OnSig;
                Object.DestroyImmediate(gateGo);
                Object.DestroyImmediate(heroGo);
                Object.DestroyImmediate(cmdGo);
            }
        }
    }
}
