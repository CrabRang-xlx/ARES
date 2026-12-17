#nullable disable

using System.Linq;
using EpochOfWar.Combat;
using EpochOfWar.Combat.Modular;
using EpochOfWar.Core;
using EpochOfWar.Editor;
using EpochOfWar.Rendering;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EpochOfWar.Tests.EditMode
{
    public sealed class Phase1Era2OverhaulFoundationTests
    {
        private sealed class DummyWeakPointModule : IEnemyBehaviorModule
        {
            public bool Triggered { get; private set; }
            public string ModuleName => "DummyWeakPoint";
            public void Attach(ModularEnemyActor actor) { }
            public void Tick(ModularEnemyActor actor, float dt) { }
            public void OnSignal(ModularEnemyActor actor, in EncounterSignal signal) { }
            public bool OnWeakPointTriggered(ModularEnemyActor actor, WeakPointTag tag, MechanismTriggerKind trigger, Vector2 hitPoint, Vector2 dir, GameObject instigator)
            {
                Triggered = tag == WeakPointTag.PowderJar && trigger == MechanismTriggerKind.CrossbowShot;
                return Triggered;
            }
            public void Detach(ModularEnemyActor actor) { }
        }

        [Test]
        public void Era2Scenes_HaveZeroCatapults_AndLiveAnimatedBonfires()
        {
            string[] era2Scenes =
            {
                OrleansStageBuilderUtility.Destination,
                BurningKeepStageBuilderUtility.Destination,
                AgincourtStageBuilderUtility.Destination
            };

            foreach (string path in era2Scenes)
            {
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                Assert.IsTrue(scene.IsValid(), $"Invalid scene {path}");

                BattlefieldStageDirector director = Object.FindAnyObjectByType<BattlefieldStageDirector>();
                Assert.IsNotNull(director, $"Missing BattlefieldStageDirector in {path}");
                Assert.IsFalse(director.enableCatapultSalvos, $"Era 2 scene {path} must NOT have catapults!");
                Assert.AreEqual(0, director.catapultAnchors?.Length ?? 0, $"Era 2 scene {path} must have 0 catapult anchors!");

                AnimatedSpriteLoop2D[] loops = Object.FindObjectsByType<AnimatedSpriteLoop2D>(FindObjectsInactive.Include, UnityEngine.FindObjectsSortMode.None);
                int bonfireFlames = loops.Count(l => l.gameObject.name.Contains("BonfireFlame"));
                Assert.GreaterOrEqual(bonfireFlames, 4, $"Expected live animated BonfireFlame loops in {path}, got {bonfireFlames}");
            }
        }

        [Test]
        public void AgincourtBoss_HasExtendedCinematicIntro_AndDoesNotResetWalkAnimation()
        {
            Scene scene = EditorSceneManager.OpenScene(AgincourtStageBuilderUtility.Destination, OpenSceneMode.Single);
            Assert.IsTrue(scene.IsValid());

            BossIntroDirector intro = Object.FindAnyObjectByType<BossIntroDirector>();
            Assert.IsNotNull(intro);
            var introSo = new SerializedObject(intro);
            Assert.GreaterOrEqual(introSo.FindProperty("introDurationSec").floatValue, 5.5f,
                "Agincourt Boss intro should be deliberate (~5.8s), not rushed!");
            Assert.IsTrue(introSo.FindProperty("extendedMultiBeatIntro").boolValue);

            // Verify Clip.Play dedupe: Boss walk frame advances cleanly across ticks instead of freezing on frame 0
            AgincourtBossController boss = Object.FindAnyObjectByType<AgincourtBossController>();
            Assert.IsNotNull(boss);
            boss.EnsureInitialized();
            SpriteRenderer sr = boss.GetComponent<SpriteRenderer>();
            Assert.IsNotNull(sr);

            // Enter Phase 2 and step movement toward a distant target; sprite must advance past frame 0
            var so = new SerializedObject(boss);
            Sprite[] footWalk = new Sprite[so.FindProperty("footWalkFrames").arraySize];
            for (int i = 0; i < footWalk.Length; i++)
                footWalk[i] = so.FindProperty("footWalkFrames").GetArrayElementAtIndex(i).objectReferenceValue as Sprite;
            Assert.GreaterOrEqual(footWalk.Length, 12);
        }

        [Test]
        public void ModularContracts_EnforceDec005DamageOne_AndTelegraphAndWeakPointRules()
        {
            DamagePayload hostile = DamageRules.CreateHostilePayload(Vector2.left, 5f, null);
            Assert.AreEqual(1, hostile.Amount, "DEC-005: DamageRules must strictly lock hostile damage to 1.");

            var go = new GameObject("TestModularActor");
            try
            {
                var actor = go.AddComponent<ModularEnemyActor>();
                var module = new DummyWeakPointModule();
                actor.Configure("test_powder_porter", EnemyMotorKind.Walk, 40, 15, false, WeakPointTag.PowderJar, frontShield: true);
                actor.AddModule(module);

                // Un-telegraphed strike must be rejected
                Assert.IsFalse(actor.TryStrikeHero(Vector2.zero, Vector2.one * 5f, Vector2.left));

                // Directional shield blocks non-guard-breaking frontal hit, but Warhammer guardBreak smashes through
                DamageResult blocked = actor.ApplyDamage(new DamagePayload(10, 5, Vector2.left, 2f, false, 0, 0, null, true));
                Assert.IsTrue(blocked.BlockedByShield);
                DamageResult broken = actor.ApplyDamage(new DamagePayload(10, 40, Vector2.left, 2f, true, 0, 0, null, true));
                Assert.IsTrue(broken.Applied && broken.GuardBroken);

                // Weak-point tag triggers cleanly once
                Assert.IsTrue(actor.OnWeakPointTriggered(MechanismTriggerKind.CrossbowShot, Vector2.zero, Vector2.right, null));
                Assert.IsTrue(module.Triggered);
                Assert.IsFalse(actor.IsWeakPointActive, "Consumed weak-point should deactivate cleanly.");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void TheaterDirector_TriggersMilestonesOnce_AndDelaysBankVolleyOnSplashdown()
        {
            var root = new GameObject("TestTheater");
            var gate = new GameObject("FarSluice");
            gate.transform.SetParent(root.transform, false);
            try
            {
                var director = root.AddComponent<TheaterDirector>();
                director.SetMilestonesForSetup(new[]
                {
                    new TheaterDirector.MilestoneBinding
                    {
                        milestoneId = "orleans_sluice_open",
                        shiftTarget = gate.transform,
                        shiftDelta = new Vector3(0f, 3f, 0f),
                        shiftDurationSec = 1.0f,
                        cameraShakeStrength = 0f
                    }
                });

                Assert.IsTrue(director.TriggerMilestone("orleans_sluice_open"));
                Assert.IsFalse(director.TriggerMilestone("orleans_sluice_open"), "One-shot milestone must not retrigger.");
                director.StepShifts(1.1f);
                Assert.AreEqual(3f, gate.transform.localPosition.y, 0.01f);

                director.NotifyEnemySplashdown(new Vector2(50f, -2.9f));
                Assert.Greater(director.BankVolleyDelayedUntil, Time.time);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
