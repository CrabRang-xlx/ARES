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
            Assert.AreEqual((4, 4, 128, 96, 16f), (ec, er, ew, eh, eppu));

            Assert.IsTrue(PixelArtAssetPostprocessor.TryGetSheetSpec(
                "Assets/Art/Era2/Enemies/Orleans/ENM_E2_OrlV2_OilCart_Walk_12f_Sheet.png",
                out int oc, out int orows, out int ow, out int oh, out _, out float oppu));
            Assert.AreEqual((4, 3, 128, 80, 16f), (oc, orows, ow, oh, oppu));

            Assert.IsTrue(PixelArtAssetPostprocessor.TryGetSheetSpec(
                "Assets/Art/Era2/StageOrleans/VFX_OrleansV2_BoilingOilPour_8f_Sheet.png",
                out int pc, out int pr, out int pw, out int ph, out _, out float pppu));
            Assert.AreEqual((4, 2, 40, 96, 16f), (pc, pr, pw, ph, pppu));

            Assert.IsTrue(PixelArtAssetPostprocessor.TryGetSheetSpec(
                "Assets/Art/Era2/StageOrleans/VFX_OrleansV2_PowderBlast_12f_Sheet.png",
                out int xc, out int xr, out int xw, out int xh, out _, out float xppu));
            Assert.AreEqual((4, 3, 96, 96, 16f), (xc, xr, xw, xh, xppu));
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

        [Test]
        public void EnemyAttackFollowThrough_OilGateMasterAndSapperPlayFullClipWithoutMidSwingAbort()
        {
            var heroGo = new GameObject("HeroTargetTest");
            var masterGo = new GameObject("OilGateMasterAnimTest");
            var sapperGo = new GameObject("BridgeSapperAnimTest");
            var tex = new Texture2D(16, 16);
            Sprite MakeDummy(string label)
            {
                Sprite s = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0f), 16f);
                s.name = label;
                return s;
            }

            try
            {
                Sprite[] idle12 = new Sprite[12];
                Sprite[] walk12 = new Sprite[12];
                Sprite[] atk12 = new Sprite[12];
                Sprite[] atk16 = new Sprite[16];
                for (int i = 0; i < 12; i++)
                {
                    idle12[i] = MakeDummy("Idle_" + i);
                    walk12[i] = MakeDummy("Walk_" + i);
                    atk12[i] = MakeDummy("Atk12_" + i);
                }
                for (int i = 0; i < 16; i++)
                    atk16[i] = MakeDummy("Atk16_" + i);

                heroGo.transform.position = new Vector3(10.0f, 0f, 0f);

                // 1) OilGateMaster 16-frame overhead molten-ladle slam + follow-through
                masterGo.transform.position = new Vector3(12.8f, 0f, 0f);
                var masterSr = masterGo.AddComponent<SpriteRenderer>();
                var masterActor = masterGo.AddComponent<ModularEnemyActor>();
                masterActor.Configure("enm_e2_elite_oil_gate_master", EnemyMotorKind.Walk, 210, 65, true, WeakPointTag.FurnaceCore, false, heroGo.transform);
                var masterAnim = masterGo.AddComponent<ModularEnemyAnimator>();
                masterAnim.ConfigureClipsForTests(masterSr, idle12, walk12, atk16, clipFps: 14f);
                masterActor.AddModule(new OilGateMasterModule(masterAnim));

                // Drain initial 1.1s attack cooldown while in melee range
                for (int k = 0; k < 24; k++)
                {
                    masterActor.StepTick(0.05f);
                    masterAnim.StepAnimator(0.05f);
                }
                Assert.AreSame(atk16, masterAnim.CurrentClip, "OilGateMaster should start 16f Attack clip once cooldown clears.");

                // Step past 0.58s windup into the downward cleave & floor fire splash frames (frames 8..15)
                for (int k = 0; k < 13; k++)
                {
                    masterActor.StepTick(0.05f);
                    masterAnim.StepAnimator(0.05f);
                }
                Assert.AreSame(atk16, masterAnim.CurrentClip, "OilGateMaster must NOT abort Attack clip into Idle right after windup!");
                Assert.GreaterOrEqual(masterAnim.CurrentFrameIndex, 8, "OilGateMaster should reach downward cleave frames 8+.");

                // Finish follow-through to frame 15, then verify clean return to Idle
                int peakMasterFrame = masterAnim.CurrentFrameIndex;
                for (int k = 0; k < 14; k++)
                {
                    masterActor.StepTick(0.05f);
                    masterAnim.StepAnimator(0.05f);
                    if (masterAnim.CurrentClip == atk16)
                        peakMasterFrame = Mathf.Max(peakMasterFrame, masterAnim.CurrentFrameIndex);
                }
                Assert.AreEqual(15, peakMasterFrame, "OilGateMaster 16f Attack clip must play all the way to final frame 15.");
                Assert.AreSame(idle12, masterAnim.CurrentClip, "OilGateMaster should return cleanly to Idle after full follow-through.");

                // 2) BridgeSapper 12-frame crowbar windup + lunge + follow-through
                sapperGo.transform.position = new Vector3(11.8f, 0f, 0f);
                var sapperSr = sapperGo.AddComponent<SpriteRenderer>();
                var sapperActor = sapperGo.AddComponent<ModularEnemyActor>();
                sapperActor.Configure("enm_e2_orl_bridge_sapper", EnemyMotorKind.Crawl, 42, 14, false, WeakPointTag.None, false, heroGo.transform);
                var sapperAnim = sapperGo.AddComponent<ModularEnemyAnimator>();
                sapperAnim.ConfigureClipsForTests(sapperSr, idle12, walk12, atk12, clipFps: 14f);
                sapperActor.AddModule(new BridgeSapperModule(sapperAnim));

                sapperActor.StepTick(0.05f);
                sapperAnim.StepAnimator(0.05f);
                Assert.AreSame(atk12, sapperAnim.CurrentClip);

                int peakSapperFrame = 0;
                for (int k = 0; k < 20; k++)
                {
                    sapperActor.StepTick(0.05f);
                    sapperAnim.StepAnimator(0.05f);
                    if (sapperAnim.CurrentClip == atk12)
                        peakSapperFrame = Mathf.Max(peakSapperFrame, sapperAnim.CurrentFrameIndex);
                }
                Assert.AreEqual(11, peakSapperFrame, "BridgeSapper 12f Attack clip must play all the way to final frame 11.");
                Assert.AreSame(idle12, sapperAnim.CurrentClip);
            }
            finally
            {
                Object.DestroyImmediate(heroGo);
                Object.DestroyImmediate(masterGo);
                Object.DestroyImmediate(sapperGo);
                Object.DestroyImmediate(tex);
            }
        }

        [Test]
        public void ChainGrappler_StaysLockedOnOverheadRail_StrikesStandingHero_AndSinksIntoRiverOnDeath()
        {
            var heroGo = new GameObject("HeroGrapplerTarget");
            var grapplerGo = new GameObject("ChainGrapplerTest");
            bool splashdownFired = false;
            EncounterSignalBus.OnSignalPublished += s => { if (s.Kind == "theater.splashdown") splashdownFired = true; };

            try
            {
                heroGo.transform.position = new Vector3(56.5f, 0.0f, 0f);
                var vitals = heroGo.AddComponent<EpochOfWar.Player.HeroVitalsAndFervor>();
                var heroCol = heroGo.AddComponent<BoxCollider2D>();
                heroCol.size = new Vector2(0.9f, 2.0f);
                heroCol.offset = new Vector2(0f, 1.0f);
                int hpBefore = vitals.CurrentHp;

                grapplerGo.transform.position = new Vector3(55.5f, 1.15f, 0f);
                var actor = grapplerGo.AddComponent<ModularEnemyActor>();
                actor.Configure("enm_e2_orl_chain_grappler", EnemyMotorKind.PendulumRail, 45, 16, false, WeakPointTag.ChainAnchor, false, heroGo.transform);
                var mod = new ChainGrapplerModule(null, 49.0f, 64.0f, 16f);
                actor.AddModule(mod);

                // Step through engage + windup + forward sweep: trolley y must stay locked at 1.15u AND Hero takes strictly 1 DEC-005 damage!
                for (int i = 0; i < 16; i++)
                {
                    actor.StepTick(0.05f);
                    Assert.AreEqual(1.15f, grapplerGo.transform.position.y, 0.001f, "ChainGrappler trolley must stay locked to overhead railY!");
                }
                Assert.AreEqual(hpBefore - 1, vitals.CurrentHp, "ChainGrappler sweep must reach standing Hero and deal strictly 1 damage.");

                // Move over open Loire water (guaranteed no bridge deck collider beneath) and kill:
                // corpse must fall smoothly under gravity, fire theater.splashdown, and deactivate instead of floating mid-air!
                grapplerGo.transform.position = new Vector3(-250.0f, 1.15f, 0f);
                actor.ApplyDamage(new DamagePayload(100, 50, Vector2.right, 2f, true, 0, 1, heroGo, false));
                Assert.IsFalse(actor.IsAlive);
                for (int i = 0; i < 30 && grapplerGo.activeSelf; i++)
                    actor.StepTick(0.05f);
                Assert.IsTrue(splashdownFired, "Unsupported airborne corpse must plunge into Loire and fire theater.splashdown.");
                Assert.IsFalse(grapplerGo.activeSelf, "Sunken corpse must deactivate so it never floats above water.");
            }
            finally
            {
                Object.DestroyImmediate(heroGo);
                Object.DestroyImmediate(grapplerGo);
            }
        }

        [Test]
        public void PowderBlastDirector_OilDivertCutoff_AndDrownedBellPendulumTollWorkTogether()
        {
            var directorGo = new GameObject("OrleansFxAndBellTest");
            var bellGo = new GameObject("DrownedBellTest");
            var spoutGo = new GameObject("SpoutTest");
            try
            {
                var fx = directorGo.AddComponent<OrleansV2EffectDirector>();
                var theater = directorGo.AddComponent<EpochOfWar.Rendering.OrleansDrownedBellTheater>();
                bellGo.AddComponent<SpriteRenderer>();
                bellGo.transform.position = new Vector3(146f, -8.45f, 0f);
                theater.ConfigureBells(new[] { bellGo.transform });

                // Powder explosion signal triggers native 1.0x blast burst AND tolls nearest Drowned Bell!
                var blastSig = new EncounterSignal("orleans.explosion", new Vector2(142f, 0f), 2.85f, directorGo);
                fx.ReceiveSignal(blastSig);
                theater.ReceiveSignal(blastSig);
                Assert.AreEqual(1, fx.SpawnedEffectCount);
                Assert.AreEqual(1, theater.TollCount);
                Assert.IsTrue(theater.IsTolling);
                theater.StepTheater(0.15f);
                Assert.Greater(Mathf.Abs(Mathf.DeltaAngle(0f, bellGo.transform.localEulerAngles.z)), 1.0f,
                    "Tolling Drowned Bell must visibly swing in the water.");

                // Gatehouse oil valve diversion completely disables the front boiling oil column (no ghost beam!)
                EncounterSignalBus.OnSignalPublished += s => fx.ReceiveSignal(s);
                var spoutSr = spoutGo.AddComponent<SpriteRenderer>();
                spoutSr.enabled = true;
                var spout = spoutGo.AddComponent<BoilingOilSpoutHazard>();
                spout.Configure(spoutSr, 4.6f);
                spout.DivertOntoDefenders(directorGo);
                Assert.IsTrue(spout.IsDiverted);
                Assert.IsFalse(spoutSr.enabled, "Front boiling oil column must turn completely off once diverted.");
                Assert.AreEqual(2, fx.SpawnedEffectCount, "Gatehouse valve diversion should also spawn a scald splash burst.");
            }
            finally
            {
                Object.DestroyImmediate(directorGo);
                Object.DestroyImmediate(bellGo);
                Object.DestroyImmediate(spoutGo);
            }
        }
    }
}
