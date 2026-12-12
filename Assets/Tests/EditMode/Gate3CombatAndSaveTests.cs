using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using EpochOfWar.Combat;
using EpochOfWar.Core;
using EpochOfWar.Player;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace EpochOfWar.Tests.EditMode
{
    /// <summary>
    /// Gate 3 EditMode coverage for fervor, weapon scaling, checkpoint persistence,
    /// JSON-driven enemies, hero fervor skills, and Ares statue savepoints.
    /// </summary>
    [TestFixture]
    public sealed class Gate3CombatAndSaveTests
    {
        private const string TowerShieldId = "enm_e1_sel_tower_shield";
        private const string EliteImmortalId = "enm_e1_sel_elite_immortal";
        private const string TestStageId = "Era1_Thermopylae";
        private const string AresCheckpointId = "cp_ares_gate";

        private readonly List<GameObject> createdObjects = new List<GameObject>();
        private string tempDirectory;
        private string savePath;
        private float previousTimeScale;

        [SetUp]
        public void SetUp()
        {
            previousTimeScale = Time.timeScale;
            tempDirectory = Path.Combine(Path.GetTempPath(), "EpochOfWarGate3_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDirectory);
            savePath = Path.Combine(tempDirectory, "checkpoint.json");
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < createdObjects.Count; i++)
            {
                if (createdObjects[i] != null)
                    Object.DestroyImmediate(createdObjects[i]);
            }

            createdObjects.Clear();

            var combatTimeType = typeof(HeroVitalsAndFervor).Assembly.GetType("EpochOfWar.Player.HeroCombatTime");
            combatTimeType?.GetMethod("Reset", BindingFlags.Static | BindingFlags.NonPublic)?.Invoke(null, null);

            try
            {
                if (Directory.Exists(tempDirectory))
                    Directory.Delete(tempDirectory, true);
            }
            catch (IOException)
            {
                // Cleanup must not mask the assertion that failed; closed files are released by the OS.
            }
            catch (UnauthorizedAccessException)
            {
                // Same as above: never turn a cleanup problem into a secondary test failure.
            }

            Physics2D.SyncTransforms();
            Time.timeScale = previousTimeScale;
            tempDirectory = null;
            savePath = null;
        }

        // ---------------------------------------------------------------- FervorGauge

        [Test]
        public void FervorGauge_InitialStateMatchesLockedConfiguration()
        {
            var gauge = new FervorGauge(CreateFervorSystem());

            Assert.That(gauge.Points, Is.EqualTo(0));
            Assert.That(gauge.AvailableSegments, Is.EqualTo(0));
            Assert.That(gauge.MaxPoints, Is.EqualTo(100));
            Assert.That(gauge.PointsPerSegment, Is.EqualTo(25));
            Assert.That(gauge.MaxSegments, Is.EqualTo(4));
            Assert.That(gauge.Normalized, Is.EqualTo(0f).Within(0.0001f));
            Assert.That(gauge.IsEnchantActive, Is.False);
        }

        [Test]
        public void FervorGauge_GainSourcesApplyLockedValuesClampAtMaxAndRaiseChanged()
        {
            var gauge = new FervorGauge(CreateFervorSystem());
            int changeCount = 0;
            int lastPoints = -1;
            int lastMaxPoints = -1;
            Action<int, int> handler = (points, maxPoints) =>
            {
                changeCount++;
                lastPoints = points;
                lastMaxPoints = maxPoints;
            };
            gauge.OnFervorChanged += handler;

            try
            {
                gauge.AddHurtFervor();
                Assert.That(gauge.Points, Is.EqualTo(12), "Hurt fervor must grant +12.");

                gauge.AddPerfectDodgeFervor();
                Assert.That(gauge.Points, Is.EqualTo(27), "Perfect dodge fervor must grant +15.");

                gauge.AddPerfectParryFervor();
                Assert.That(gauge.Points, Is.EqualTo(49), "Perfect parry fervor must grant +22.");

                gauge.AddPoints(51);
                Assert.That(gauge.Points, Is.EqualTo(100), "AddPoints must clamp at maxPoints.");
                Assert.That(lastPoints, Is.EqualTo(100));
                Assert.That(lastMaxPoints, Is.EqualTo(100));
                Assert.That(changeCount, Is.EqualTo(4));

                gauge.SetPoints(95);
                int beforeHurt = changeCount;
                gauge.AddHurtFervor();
                Assert.That(gauge.Points, Is.EqualTo(100), "AddHurtFervor must clamp at maxPoints.");
                Assert.That(changeCount, Is.EqualTo(beforeHurt + 1), "A clamped gain that changes points must raise OnFervorChanged.");

                gauge.SetPoints(95);
                int beforeDodge = changeCount;
                gauge.AddPerfectDodgeFervor();
                Assert.That(gauge.Points, Is.EqualTo(100), "AddPerfectDodgeFervor must clamp at maxPoints.");
                Assert.That(changeCount, Is.EqualTo(beforeDodge + 1));

                gauge.SetPoints(95);
                int beforeParry = changeCount;
                gauge.AddPerfectParryFervor();
                Assert.That(gauge.Points, Is.EqualTo(100), "AddPerfectParryFervor must clamp at maxPoints.");
                Assert.That(changeCount, Is.EqualTo(beforeParry + 1));

                gauge.SetPoints(95);
                int beforeAdd = changeCount;
                gauge.AddPoints(50);
                Assert.That(gauge.Points, Is.EqualTo(100), "AddPoints must not exceed maxPoints.");
                Assert.That(changeCount, Is.EqualTo(beforeAdd + 1));
            }
            finally
            {
                gauge.OnFervorChanged -= handler;
            }
        }

        [Test]
        public void FervorGauge_TrySpendSegmentsFailsWhenShortAndDeductsExactCost()
        {
            var gauge = new FervorGauge(CreateFervorSystem());
            gauge.SetPoints(75);

            Assert.That(gauge.AvailableSegments, Is.EqualTo(3));
            Assert.That(gauge.CanSpendSegments(3), Is.True);

            Assert.That(gauge.TrySpendSegments(4), Is.False, "Spending four segments with three available must fail.");
            Assert.That(gauge.Points, Is.EqualTo(75), "A failed spend must not alter fervor.");

            Assert.That(gauge.TrySpendSegments(2), Is.True);
            Assert.That(gauge.Points, Is.EqualTo(25), "Spending two segments must deduct exactly 50 points.");
            Assert.That(gauge.AvailableSegments, Is.EqualTo(1));

            Assert.That(gauge.TrySpendSegments(2), Is.False, "A second two-segment spend must fail.");
            Assert.That(gauge.Points, Is.EqualTo(25));

            Assert.That(gauge.TrySpendSegments(1), Is.True);
            Assert.That(gauge.Points, Is.EqualTo(0), "Spending the final segment must leave zero points.");
        }

        [Test]
        public void FervorGauge_EnchantSuppressesGainUntilReenabled()
        {
            var gauge = new FervorGauge(CreateFervorSystem());
            gauge.SetPoints(5);
            gauge.SetEnchantActive(true);

            Assert.That(gauge.IsEnchantActive, Is.True);
            gauge.AddPoints(10);
            gauge.AddHurtFervor();
            Assert.That(gauge.Points, Is.EqualTo(5), "Normal and hurt gain must be blocked while enchant is active.");

            gauge.SetEnchantActive(false);
            gauge.AddHurtFervor();
            Assert.That(gauge.Points, Is.EqualTo(17), "Hurt gain must resume after enchant ends.");
            gauge.AddPoints(10);
            Assert.That(gauge.Points, Is.EqualTo(27), "Normal gain must resume after enchant ends.");
        }

        // ---------------------------------------------------- WeaponUpgradeCalculator

        [Test]
        public void WeaponUpgradeCalculator_ScalesClampsAndReturnsLockedCosts()
        {
            var loader = GameDataLoader.LoadAll();
            var weapon = loader.GetWeapon("wep_e1_pilum");
            var rules = loader.Weapons.blacksmithRules;

            Assert.That(weapon, Is.Not.Null);
            Assert.That(rules, Is.Not.Null);
            Assert.That(WeaponUpgradeCalculator.ComputeScaledDamage(weapon, 0, rules),
                Is.EqualTo(weapon.baseDamage), "Level 0 must equal baseDamage.");

            int expectedLevelFive = Mathf.RoundToInt(weapon.baseDamage * (1f + 5f * rules.damageBonusPerLevelPct));
            int levelFive = WeaponUpgradeCalculator.ComputeScaledDamage(weapon, 5, rules);
            Assert.That(levelFive, Is.EqualTo(expectedLevelFive), "Level 5 must apply the +90% upgrade bonus.");
            Assert.That(levelFive, Is.EqualTo(30), "The pilum's 16 base damage at +90% must round to 30.");

            Assert.That(WeaponUpgradeCalculator.ComputeScaledDamage(weapon, 9, rules), Is.EqualTo(levelFive),
                "Levels above maxUpgradeLevel must clamp to the max-level damage.");

            int[] expectedCosts = { 60, 110, 180, 270, 390 };
            for (int level = 0; level < expectedCosts.Length; level++)
            {
                Assert.That(WeaponUpgradeCalculator.GetNextUpgradeCost(level, rules), Is.EqualTo(expectedCosts[level]),
                    $"Upgrade cost from level {level} must match the locked table.");
            }

            Assert.That(WeaponUpgradeCalculator.GetNextUpgradeCost(rules.maxUpgradeLevel, rules), Is.EqualTo(-1),
                "A max-level weapon must report no next upgrade.");
            Assert.That(WeaponUpgradeCalculator.GetNextUpgradeCost(rules.maxUpgradeLevel + 4, rules), Is.EqualTo(-1));
        }

        // ------------------------------------------------------ CheckpointSaveService

        [Test]
        public void CheckpointSaveService_SaveAndLoadRoundTripsEveryField()
        {
            var service = new CheckpointSaveService(savePath);
            var data = new CheckpointSaveData
            {
                stageId = TestStageId,
                lastCheckpointId = AresCheckpointId,
                respawnX = 12.5f,
                respawnY = -3.25f,
                litCheckpointIds = new[] { "cp_ares_ridge", AresCheckpointId },
                heroHp = 7,
                heroMaxHp = 10,
                fervorPoints = 63,
                gold = 240,
                meleeWeaponId = "wep_e1_pilum",
                meleeUpgradeLevel = 3,
                rangedWeaponId = "wep_e1_recurve_bow"
            };

            service.Save(data);
            Assert.That(File.Exists(savePath), Is.True);

            CheckpointSaveData loaded;
            Assert.That(service.TryLoad(out loaded), Is.True);
            Assert.That(loaded, Is.Not.Null);

            Assert.That(loaded.schemaVersion, Is.EqualTo(1));
            Assert.That(loaded.stageId, Is.EqualTo(TestStageId));
            Assert.That(loaded.lastCheckpointId, Is.EqualTo(AresCheckpointId));
            Assert.That(loaded.respawnX, Is.EqualTo(12.5f).Within(0.0001f));
            Assert.That(loaded.respawnY, Is.EqualTo(-3.25f).Within(0.0001f));
            CollectionAssert.AreEqual(data.litCheckpointIds, loaded.litCheckpointIds);
            Assert.That(loaded.heroHp, Is.EqualTo(7));
            Assert.That(loaded.heroMaxHp, Is.EqualTo(10));
            Assert.That(loaded.fervorPoints, Is.EqualTo(63));
            Assert.That(loaded.gold, Is.EqualTo(240));
            Assert.That(loaded.meleeWeaponId, Is.EqualTo("wep_e1_pilum"));
            Assert.That(loaded.meleeUpgradeLevel, Is.EqualTo(3));
            Assert.That(loaded.rangedWeaponId, Is.EqualTo("wep_e1_recurve_bow"));
            Assert.That(service.IsCheckpointLit(loaded, AresCheckpointId), Is.True);
        }

        [Test]
        public void CheckpointSaveService_MarkCheckpointLitDeduplicatesAcrossRepeatedSaves()
        {
            var service = new CheckpointSaveService(savePath);
            var data = new CheckpointSaveData { stageId = TestStageId, heroMaxHp = 10 };

            service.MarkCheckpointLit(data, "cp_a", TestStageId, new Vector2(1f, 2f));
            service.Save(data);

            CheckpointSaveData firstSave;
            Assert.That(service.TryLoad(out firstSave), Is.True);
            service.MarkCheckpointLit(firstSave, "cp_a", TestStageId, new Vector2(1f, 2f));
            service.MarkCheckpointLit(firstSave, "cp_b", TestStageId, new Vector2(3f, 4f));
            service.Save(firstSave);

            CheckpointSaveData secondSave;
            Assert.That(service.TryLoad(out secondSave), Is.True);
            CollectionAssert.AreEqual(new[] { "cp_a", "cp_b" }, secondSave.litCheckpointIds,
                "Repeated checkpoint marks and repeated saves must not duplicate lit IDs.");
            Assert.That(secondSave.lastCheckpointId, Is.EqualTo("cp_b"));
            Assert.That(secondSave.respawnX, Is.EqualTo(3f).Within(0.0001f));
            Assert.That(secondSave.respawnY, Is.EqualTo(4f).Within(0.0001f));
        }

        [Test]
        public void CheckpointSaveService_TryLoadReturnsFalseForMissingAndCorruptFiles()
        {
            var service = new CheckpointSaveService(savePath);
            CheckpointSaveData missing;
            Assert.That(service.TryLoad(out missing), Is.False, "A missing save file must return false.");
            Assert.That(missing, Is.Null);

            File.WriteAllText(savePath, "{ \"schemaVersion\": 1, \"stageId\": \"Era1_Thermopylae\"");

            bool corruptResult = true;
            CheckpointSaveData corrupt = null;
            Assert.DoesNotThrow(() => { corruptResult = service.TryLoad(out corrupt); },
                "Corrupted JSON must be handled without throwing.");
            Assert.That(corruptResult, Is.False);
            Assert.That(corrupt, Is.Null);
        }

        // ------------------------------------------------------- EnemyUnitController

        [Test]
        public void EnemyUnitController_InitializeLoadsLockedTowerShieldData()
        {
            var enemy = CreateEnemy(TowerShieldId, new Vector2(50f, 0f));

            Assert.That(enemy.EnemyId, Is.EqualTo(TowerShieldId));
            Assert.That(enemy.MaxHp, Is.EqualTo(60));
            Assert.That(enemy.AttackDamage, Is.EqualTo(1), "Gate 3 dev-phase damage lock requires attackDamage == 1.");
            Assert.That(enemy.CurrentHp, Is.EqualTo(60));
            Assert.That(enemy.CurrentPoise, Is.EqualTo(40));
            Assert.That(enemy.FacingRight, Is.True);
            Assert.That(enemy.IsAlive, Is.True);
            Assert.That(enemy.CurrentState, Is.EqualTo(EnemyAiState.Idle));

            var enemyData = GameDataLoader.LoadAll().GetEnemy(TowerShieldId);
            Assert.That(enemyData, Is.Not.Null);
            Assert.That(enemyData.frontShielded, Is.True, "The tower shield enemy must be JSON-authored as front-shielded.");
        }

        [Test]
        public void EnemyUnitController_FrontalHitIsBlockedByFrontShield()
        {
            var enemy = CreateEnemy(TowerShieldId, new Vector2(60f, 0f));

            DamageResult result = enemy.ApplyDamage(CreatePayload(10, Vector2.left));

            Assert.That(result.Applied, Is.False);
            Assert.That(result.BlockedByShield, Is.True);
            Assert.That(result.GuardBroken, Is.False);
            Assert.That(result.DamageDealt, Is.EqualTo(0));
            Assert.That(enemy.CurrentHp, Is.EqualTo(60), "A shielded frontal hit must not change HP.");
            Assert.That(enemy.IsAlive, Is.True);
        }

        [Test]
        public void EnemyUnitController_FlankHitFromBehindBypassesFrontShield()
        {
            var enemy = CreateEnemy(TowerShieldId, new Vector2(70f, 0f));
            Assert.That(enemy.FacingRight, Is.True);

            DamageResult result = enemy.ApplyDamage(CreatePayload(10, Vector2.right));

            Assert.That(result.Applied, Is.True);
            Assert.That(result.BlockedByShield, Is.False);
            Assert.That(result.GuardBroken, Is.True, "A hit from behind a front-shielded enemy must count as a guard break.");
            Assert.That(result.DamageDealt, Is.EqualTo(10));
            Assert.That(enemy.CurrentHp, Is.EqualTo(50));
        }

        [Test]
        public void EnemyUnitController_GuardBreakFrontalHitDealsFullDamage()
        {
            var enemy = CreateEnemy(TowerShieldId, new Vector2(80f, 0f));

            DamageResult result = enemy.ApplyDamage(CreatePayload(10, Vector2.left, poiseDamage: 0, guardBreak: true));

            Assert.That(result.Applied, Is.True);
            Assert.That(result.BlockedByShield, Is.False);
            Assert.That(result.GuardBroken, Is.True);
            Assert.That(result.DamageDealt, Is.EqualTo(10));
            Assert.That(enemy.CurrentHp, Is.EqualTo(50));
        }

        [Test]
        public void EnemyUnitController_PoiseBreakStaggers()
        {
            var enemy = CreateEnemy(TowerShieldId, new Vector2(90f, 0f));
            Assert.That(enemy.CurrentPoise, Is.EqualTo(40));

            DamageResult result = enemy.ApplyDamage(CreatePayload(1, Vector2.right, poiseDamage: 40));

            Assert.That(result.Applied, Is.True);
            Assert.That(result.Killed, Is.False);
            Assert.That(result.Staggered, Is.True);
            Assert.That(enemy.CurrentPoise, Is.EqualTo(0));
            Assert.That(enemy.CurrentState, Is.EqualTo(EnemyAiState.Staggered));
            Assert.That(enemy.CurrentHp, Is.EqualTo(59));
        }

        [Test]
        public void EnemyUnitController_LethalDamageKillsAndReportsTowerShieldReward()
        {
            var enemy = CreateEnemy(TowerShieldId, new Vector2(100f, 0f));
            int killCount = 0;
            string killedId = null;
            bool killedIsElite = true;
            int goldReward = -1;
            Action<string, bool, int> handler = (enemyId, isElite, gold) =>
            {
                killCount++;
                killedId = enemyId;
                killedIsElite = isElite;
                goldReward = gold;
            };
            CombatEventBus.OnEnemyKilled += handler;

            try
            {
                DamageResult result = enemy.ApplyDamage(CreatePayload(60, Vector2.right));

                Assert.That(result.Killed, Is.True);
                Assert.That(result.DamageDealt, Is.EqualTo(60));
                Assert.That(enemy.IsAlive, Is.False);
                Assert.That(enemy.CurrentHp, Is.EqualTo(0));
                Assert.That(enemy.CurrentState, Is.EqualTo(EnemyAiState.Dead));

                Assert.That(killCount, Is.EqualTo(1));
                Assert.That(killedId, Is.EqualTo(TowerShieldId));
                Assert.That(killedIsElite, Is.False);
                Assert.That(goldReward, Is.EqualTo(14));
            }
            finally
            {
                CombatEventBus.OnEnemyKilled -= handler;
            }
        }

        [Test]
        public void EnemyUnitController_EliteKillReportsEliteReward()
        {
            var enemy = CreateEnemy(EliteImmortalId, new Vector2(110f, 0f));
            Assert.That(enemy.MaxHp, Is.EqualTo(180));

            int killCount = 0;
            string killedId = null;
            bool killedIsElite = false;
            int goldReward = -1;
            Action<string, bool, int> handler = (enemyId, isElite, gold) =>
            {
                killCount++;
                killedId = enemyId;
                killedIsElite = isElite;
                goldReward = gold;
            };
            CombatEventBus.OnEnemyKilled += handler;

            try
            {
                DamageResult result = enemy.ApplyDamage(CreatePayload(999, Vector2.right));

                Assert.That(result.Killed, Is.True);
                Assert.That(enemy.IsAlive, Is.False);
                Assert.That(enemy.CurrentState, Is.EqualTo(EnemyAiState.Dead));
                Assert.That(killCount, Is.EqualTo(1));
                Assert.That(killedId, Is.EqualTo(EliteImmortalId));
                Assert.That(killedIsElite, Is.True);
                Assert.That(goldReward, Is.EqualTo(55));
            }
            finally
            {
                CombatEventBus.OnEnemyKilled -= handler;
            }
        }

        // ---------------------------------------------------- HeroVitalsAndFervor

        [Test]
        public void HeroVitals_TakeDamageCostsOneHpGrantsHurtFervorAndRaisesEvent()
        {
            var hero = CreateHero(new Vector3(120f, 0f, 0f));
            int eventCount = 0;
            int remainingHp = -1;
            int reportedMaxHp = -1;
            Action<int, int> handler = (currentHp, maxHp) =>
            {
                eventCount++;
                remainingHp = currentHp;
                reportedMaxHp = maxHp;
            };
            CombatEventBus.OnHeroDamaged += handler;

            try
            {
                DamageResult result = hero.ApplyDamage(CreatePayload(1, Vector2.left));

                Assert.That(result.Applied, Is.True);
                Assert.That(result.DamageDealt, Is.EqualTo(1));
                Assert.That(hero.MaxHp, Is.EqualTo(10));
                Assert.That(hero.CurrentHp, Is.EqualTo(9));
                Assert.That(hero.Fervor.Points, Is.EqualTo(12), "Taking one hit must grant the locked +12 hurt fervor.");
                Assert.That(eventCount, Is.EqualTo(1));
                Assert.That(remainingHp, Is.EqualTo(9));
                Assert.That(reportedMaxHp, Is.EqualTo(10));
            }
            finally
            {
                CombatEventBus.OnHeroDamaged -= handler;
            }
        }

        [Test]
        public void HeroVitals_TryCastHealSpendsOneSegmentAndHitInterruptsChannel()
        {
            var hero = CreateHero(new Vector3(130f, 0f, 0f));
            hero.Fervor.SetPoints(25);

            int castCount = 0;
            string castId = null;
            int castCost = -1;
            Action<string, int> castHandler = (skillId, segments) =>
            {
                castCount++;
                castId = skillId;
                castCost = segments;
            };
            CombatEventBus.OnFervorSkillCast += castHandler;

            try
            {
                Assert.That(hero.TryCastHeal(), Is.True);
                Assert.That(hero.IsHealChannelActive, Is.True);
                Assert.That(hero.Fervor.Points, Is.EqualTo(0), "Heal must spend exactly one 25-point segment.");
                Assert.That(castCount, Is.EqualTo(1));
                Assert.That(castId, Is.EqualTo("skill_zhishang"));
                Assert.That(castCost, Is.EqualTo(1));

                DamageResult hit = hero.ApplyDamage(CreatePayload(1, Vector2.left));
                Assert.That(hit.Applied, Is.True);
                Assert.That(hero.IsHealChannelActive, Is.False,
                    "The heal channel is authored as interruptibleByHit and must stop when hit.");
                Assert.That(hero.CurrentHp, Is.EqualTo(hero.MaxHp - 1));
            }
            finally
            {
                CombatEventBus.OnFervorSkillCast -= castHandler;
            }
        }

        [Test]
        public void HeroVitals_TryCastWeaponEnchantSpendsTwoSegmentsAndBlocksGain()
        {
            var hero = CreateHero(new Vector3(140f, 0f, 0f));
            hero.Fervor.SetPoints(50);

            Assert.That(hero.TryCastWeaponEnchant(), Is.True);
            Assert.That(hero.Fervor.Points, Is.EqualTo(0), "Weapon enchant must spend exactly two 25-point segments.");
            Assert.That(hero.Fervor.IsEnchantActive, Is.True);
            Assert.That(hero.ActiveMeleeDamageMultiplier, Is.EqualTo(1.35f).Within(0.0001f));
            Assert.That(hero.ActiveAttackSpeedMultiplier, Is.EqualTo(1.18f).Within(0.0001f));

            hero.Fervor.AddPoints(10);
            hero.Fervor.AddHurtFervor();
            Assert.That(hero.Fervor.Points, Is.EqualTo(0),
                "Fervor gain must stay blocked while the enchant's disableGainDuringEnchant rule is active.");
        }

        [Test]
        public void HeroVitals_TryCastLinebreakerSpendsThreeSegmentsAndRaisesGuardBreakPayload()
        {
            var hero = CreateHero(new Vector3(150f, 0f, 0f));
            hero.Fervor.SetPoints(75);

            int triggerCount = 0;
            DamagePayload capturedPayload = default;
            bool capturedFacingRight = false;
            float capturedTravel = -1f;
            float capturedStrength = -1f;
            Action<Vector3, bool, DamagePayload, float, float> handler = (origin, facingRight, payload, travel, strength) =>
            {
                triggerCount++;
                capturedPayload = payload;
                capturedFacingRight = facingRight;
                capturedTravel = travel;
                capturedStrength = strength;
            };
            hero.OnLinebreakerTriggered += handler;

            try
            {
                Assert.That(hero.TryCastLinebreaker(), Is.True);
                Assert.That(hero.Fervor.Points, Is.EqualTo(0), "Linebreaker must spend exactly three 25-point segments.");
                Assert.That(triggerCount, Is.EqualTo(1));
                Assert.That(capturedPayload.GuardBreak, Is.True, "Linebreaker must emit a guard-breaking payload.");
                Assert.That(capturedFacingRight, Is.True);
                Assert.That(capturedTravel, Is.EqualTo(8f).Within(0.0001f), "128 px of travel must convert to 8 world units.");
                Assert.That(capturedStrength, Is.EqualTo(0.85f).Within(0.0001f));
            }
            finally
            {
                hero.OnLinebreakerTriggered -= handler;
            }
        }

        [Test]
        public void HeroVitals_TryCastAresEdictSpendsAllSegmentsKillsShieldedEnemyAndResetsTimeScale()
        {
            var hero = CreateHero(new Vector3(160f, 0f, 0f));
            hero.Fervor.SetPoints(100);
            // Face the shield toward the hero so only the edict's guard break can land the kill.
            var enemy = CreateEnemy(TowerShieldId, new Vector2(162f, 0f), facingRight: false);
            Physics2D.SyncTransforms();

            Assert.That(enemy.FacingRight, Is.False);

            int killCount = 0;
            string killedId = null;
            bool killedIsElite = true;
            Action<string, bool, int> killHandler = (enemyId, isElite, gold) =>
            {
                killCount++;
                killedId = enemyId;
                killedIsElite = isElite;
            };
            CombatEventBus.OnEnemyKilled += killHandler;

            try
            {
                Assert.That(hero.TryCastAresEdict(), Is.True);
                Assert.That(hero.Fervor.Points, Is.EqualTo(0), "Ares Edict must spend all four segments.");
                Assert.That(enemy.IsAlive, Is.False,
                    "The edict must deal guard-breaking lethal damage to a shielded enemy in front of the hero.");
                Assert.That(enemy.CurrentState, Is.EqualTo(EnemyAiState.Dead));
                Assert.That(killCount, Is.EqualTo(1));
                Assert.That(killedId, Is.EqualTo(TowerShieldId));
                Assert.That(killedIsElite, Is.False);
            }
            finally
            {
                CombatEventBus.OnEnemyKilled -= killHandler;
            }

            // Unity EditMode skips OnDisable on SetActive(false) for non-ExecuteAlways components;
            // invoke the exact production OnDisable cleanup path to verify HeroCombatTime releases both slow & hitstop.
            hero.gameObject.SetActive(false);
            typeof(HeroVitalsAndFervor)
                .GetMethod("OnDisable", BindingFlags.Instance | BindingFlags.NonPublic)
                ?.Invoke(hero, null);
            Assert.That(Time.timeScale, Is.EqualTo(1f).Within(0.0001f),
                "Ares Edict must not leak Time.timeScale != 1 after its slow/hitstop owners are released.");
        }

        [Test]
        public void HeroVitals_KillImmediateRespawnsAtAnchorWithFullHp()
        {
            var hero = CreateHero(new Vector3(170f, 5f, 0f));
            var anchor = new Vector3(172f, -2f, 0f);
            hero.SetRespawnAnchor(AresCheckpointId, anchor);
            hero.transform.position = new Vector3(200f, 40f, 0f);

            int diedCount = 0;
            int respawnCount = 0;
            string respawnId = null;
            Vector3 respawnPosition = default;
            Action diedHandler = () => diedCount++;
            Action<string, Vector3> respawnHandler = (checkpointId, position) =>
            {
                respawnCount++;
                respawnId = checkpointId;
                respawnPosition = position;
            };
            CombatEventBus.OnHeroDied += diedHandler;
            CombatEventBus.OnHeroRespawned += respawnHandler;

            try
            {
                hero.KillImmediate();

                Assert.That(diedCount, Is.EqualTo(1), "KillImmediate must report hero death.");
                Assert.That(respawnCount, Is.EqualTo(1), "KillImmediate must respawn the hero immediately.");
                Assert.That(hero.IsAlive, Is.True);
                Assert.That(hero.CurrentHp, Is.EqualTo(hero.MaxHp), "Respawn must restore full HP.");
                Assert.That(hero.LastCheckpointId, Is.EqualTo(AresCheckpointId));
                Assert.That(hero.RespawnPosition, Is.EqualTo(anchor));
                Assert.That(hero.transform.position, Is.EqualTo(anchor));
                Assert.That(respawnId, Is.EqualTo(AresCheckpointId));
                Assert.That(respawnPosition, Is.EqualTo(anchor));
            }
            finally
            {
                CombatEventBus.OnHeroDied -= diedHandler;
                CombatEventBus.OnHeroRespawned -= respawnHandler;
            }
        }

        // ------------------------------------------------------- AresStatueSavepoint

        [Test]
        public void AresStatue_StartsUnlit()
        {
            var statue = CreateStatue(new Vector3(700f, 0f, 0f), AresCheckpointId,
                out GameObject fire, out Behaviour light);

            Assert.That(statue.IsLit, Is.False);
            Assert.That(fire.activeSelf, Is.False, "The brazier fire object must start inactive.");
            Assert.That(light.enabled, Is.False, "The brazier Light2D must start disabled.");
        }

        [Test]
        public void AresStatue_OutOfRangeActivationDoesNothing()
        {
            var hero = CreateHero(new Vector3(710f, 0f, 0f));
            var statue = CreateStatue(new Vector3(700f, 0f, 0f), AresCheckpointId,
                out GameObject fire, out Behaviour light);
            var service = new CheckpointSaveService(savePath);

            int litCount = 0;
            Action<string, Vector3> handler = (checkpointId, position) => litCount++;
            CombatEventBus.OnCheckpointLit += handler;

            try
            {
                Assert.That(statue.TryActivate(hero, service), Is.False);
                Assert.That(statue.IsLit, Is.False);
                Assert.That(fire.activeSelf, Is.False);
                Assert.That(light.enabled, Is.False);
                Assert.That(File.Exists(savePath), Is.False, "An out-of-range activation must not write a save.");
                Assert.That(litCount, Is.EqualTo(0));
            }
            finally
            {
                CombatEventBus.OnCheckpointLit -= handler;
            }
        }

        [Test]
        public void AresStatue_InRangeActivationLightsHealsAnchorsSavesAndRaisesEvent()
        {
            var hero = CreateHero(new Vector3(720f, 0f, 0f));
            var statue = CreateStatue(new Vector3(721.5f, 0f, 0f), AresCheckpointId,
                out GameObject fire, out Behaviour light);
            var service = new CheckpointSaveService(savePath);

            DamageResult wound = hero.ApplyDamage(CreatePayload(3, Vector2.left));
            Assert.That(wound.Applied, Is.True);
            Assert.That(hero.CurrentHp, Is.EqualTo(7));

            int litCount = 0;
            string litId = null;
            Vector3 litPosition = default;
            Action<string, Vector3> handler = (checkpointId, position) =>
            {
                litCount++;
                litId = checkpointId;
                litPosition = position;
            };
            CombatEventBus.OnCheckpointLit += handler;

            try
            {
                Assert.That(statue.TryActivate(hero, service), Is.True);

                Assert.That(statue.IsLit, Is.True);
                Assert.That(fire.activeSelf, Is.True, "Activation must switch on the brazier fire object.");
                Assert.That(light.enabled, Is.True, "Activation must switch on the brazier Light2D.");
                Assert.That(hero.CurrentHp, Is.EqualTo(hero.MaxHp), "Activation must heal the injured hero to full.");
                Assert.That(hero.LastCheckpointId, Is.EqualTo(statue.CheckpointId));
                Assert.That(hero.RespawnPosition, Is.EqualTo(statue.transform.position));

                Assert.That(litCount, Is.EqualTo(1));
                Assert.That(litId, Is.EqualTo(statue.CheckpointId));
                Assert.That(litPosition, Is.EqualTo(statue.transform.position));

                Assert.That(File.Exists(savePath), Is.True);
                CheckpointSaveData saved;
                Assert.That(service.TryLoad(out saved), Is.True);
                Assert.That(saved, Is.Not.Null);
                Assert.That(saved.stageId, Is.EqualTo(TestStageId));
                Assert.That(saved.lastCheckpointId, Is.EqualTo(statue.CheckpointId));
                CollectionAssert.Contains(saved.litCheckpointIds, statue.CheckpointId);
                Assert.That(saved.heroHp, Is.EqualTo(hero.MaxHp));
                Assert.That(saved.heroMaxHp, Is.EqualTo(hero.MaxHp));
                Assert.That(saved.respawnX, Is.EqualTo(statue.transform.position.x).Within(0.0001f));
                Assert.That(saved.respawnY, Is.EqualTo(statue.transform.position.y).Within(0.0001f));
            }
            finally
            {
                CombatEventBus.OnCheckpointLit -= handler;
            }
        }

        // ------------------------------------------------------------------ helpers

        private static FervorSystem CreateFervorSystem()
        {
            return new FervorSystem
            {
                segments = 4,
                pointsPerSegment = 25,
                maxPoints = 100,
                gainOnHurt = 12,
                gainOnPerfectDodge = 15,
                gainOnPerfectParry = 22,
                disableGainDuringEnchant = true
            };
        }

        private static DamagePayload CreatePayload(int amount, Vector2 direction, int poiseDamage = 0,
            bool guardBreak = false, bool isPlayerAttack = false, GameObject source = null)
        {
            return new DamagePayload(amount, poiseDamage, direction, 0f, guardBreak, 0, 0, source, isPlayerAttack);
        }

        private HeroVitalsAndFervor CreateHero(Vector3 position)
        {
            GameObject go = CreateObject("Test Hero");
            go.transform.position = position;
            HeroVitalsAndFervor hero = go.AddComponent<HeroVitalsAndFervor>();
            Assert.That(hero, Is.Not.Null);

            // Do not depend on AddComponent serialization defaults for the loadout.
            hero.EquippedMeleeWeaponId = "wep_e1_pilum";
            hero.EquippedRangedWeaponId = "wep_e1_recurve_bow";
            hero.MeleeUpgradeLevel = 0;
            return hero;
        }

        private EnemyUnitController CreateEnemy(string enemyId, Vector2 position, bool facingRight = true)
        {
            int enemyLayer = LayerMask.NameToLayer("Enemy");
            Assert.That(enemyLayer, Is.GreaterThanOrEqualTo(0), "The Enemy layer must be configured.");

            GameObject go = CreateObject("Test Enemy " + enemyId);
            go.layer = enemyLayer;
            go.transform.position = position;

            var collider = go.AddComponent<BoxCollider2D>();
            collider.isTrigger = true;
            collider.size = Vector2.one;

            // Initialize while inactive so Awake cannot re-apply the default enemy id first.
            go.SetActive(false);
            EnemyUnitController enemy = go.AddComponent<EnemyUnitController>();
            SetPrivateField(enemy, "facingRight", facingRight);
            enemy.Initialize(enemyId);
            go.SetActive(true);
            Physics2D.SyncTransforms();
            return enemy;
        }

        private AresStatueSavepoint CreateStatue(Vector3 position, string checkpointId,
            out GameObject fire, out Behaviour light)
        {
            GameObject statueGo = CreateObject("Test Ares Statue");
            statueGo.transform.position = position;
            AresStatueSavepoint statue = statueGo.AddComponent<AresStatueSavepoint>();

            fire = new GameObject("Brazier Fire");
            fire.transform.SetParent(statueGo.transform, false);
            fire.SetActive(true);

            GameObject lightGo = new GameObject("Brazier Light");
            lightGo.transform.SetParent(statueGo.transform, false);
            Type lightType = ResolveLight2DType();
            Assert.That(lightType, Is.Not.Null, "URP Light2D is required to exercise the Ares statue light.");
            Component lightComponent = lightGo.AddComponent(lightType);
            ConfigurePointLight(lightComponent);
            light = (Behaviour)lightComponent;
            light.enabled = true;

            SetPrivateField(statue, "brazierFireObject", fire);
            SetPrivateField(statue, "brazierPointLight", lightComponent);
            SetPrivateField(statue, "checkpointId", checkpointId);
            SetPrivateField(statue, "stageId", TestStageId);
            SetPrivateField(statue, "interactRadius", 2.6f);
            SetPrivateField(statue, "startLit", false);

            // Re-run Awake after wiring the serialized references so the unlit start state is deterministic.
            InvokePrivate(statue, "Awake");
            return statue;
        }

        private static Type ResolveLight2DType()
        {
            Type type = Type.GetType(
                "UnityEngine.Rendering.Universal.Light2D, Unity.RenderPipelines.Universal.2D.Runtime", false);
            if (type == null)
            {
                type = Type.GetType(
                    "UnityEngine.Rendering.Universal.Light2D, Unity.RenderPipelines.Universal.Runtime", false);
            }

            if (type != null)
                return type;

            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < assemblies.Length; i++)
            {
                type = assemblies[i].GetType("UnityEngine.Rendering.Universal.Light2D", false);
                if (type != null)
                    return type;
            }

            return null;
        }

        private static void ConfigurePointLight(Component light)
        {
            Type lightType = light.GetType();
            PropertyInfo lightTypeProperty = lightType.GetProperty("lightType",
                BindingFlags.Instance | BindingFlags.Public);
            if (lightTypeProperty != null && lightTypeProperty.CanWrite &&
                lightTypeProperty.PropertyType.IsEnum &&
                Array.IndexOf(Enum.GetNames(lightTypeProperty.PropertyType), "Point") >= 0)
            {
                lightTypeProperty.SetValue(light, Enum.Parse(lightTypeProperty.PropertyType, "Point"));
            }

            PropertyInfo intensityProperty = lightType.GetProperty("intensity",
                BindingFlags.Instance | BindingFlags.Public);
            if (intensityProperty != null && intensityProperty.CanWrite &&
                intensityProperty.PropertyType == typeof(float))
            {
                intensityProperty.SetValue(light, 1f);
            }
        }

        private static void SetPrivateField(object target, string fieldName, object value)
        {
            FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, $"Missing private field '{fieldName}' on {target.GetType().Name}.");
            field.SetValue(target, value);
        }

        private static void InvokePrivate(object target, string methodName)
        {
            MethodInfo method = target.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null, $"Missing private method '{methodName}' on {target.GetType().Name}.");
            method.Invoke(target, null);
        }

        private GameObject CreateObject(string name)
        {
            var go = new GameObject(name);
            createdObjects.Add(go);
            return go;
        }
    }
}
