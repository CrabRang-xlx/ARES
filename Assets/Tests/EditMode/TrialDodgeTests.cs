using EpochOfWar.Core;
using EpochOfWar.Player;
using NUnit.Framework;
using UnityEngine;

namespace EpochOfWar.Tests.EditMode
{
    public class TrialDodgeTests
    {
        [TestCase("skill.skill_zhishang.desc", "25%", "35%")]
        [TestCase("skill.skill_cuihuo.desc", "9", "12")]
        [TestCase("item.item_war_salve.desc", "35%", "40%")]
        [TestCase("relic.relic_powder_horn.desc", "18%", "22%")]
        [TestCase("relic.relic_iron_laurel.desc", "4", "15")]
        [TestCase("relic.relic_ash_medallion.desc", "3", "1")]
        public void TrialDescriptionsFollowProfileAndLanguage(string key, string trial, string baseline)
        {
            var language = LocalizationService.CurrentLanguage;
            var profile = GameDataLoader.PreviewInTests;
            try
            {
                foreach (var lang in new[] { GameLanguage.Zh, GameLanguage.En })
                {
                    LocalizationService.SetLanguage(lang, false);
                    GameDataLoader.PreviewInTests = true;
                    StringAssert.Contains(trial, LocalizationService.Get(key));
                    GameDataLoader.PreviewInTests = false;
                    StringAssert.Contains(baseline, LocalizationService.Get(key));
                }
            }
            finally
            {
                GameDataLoader.PreviewInTests = profile;
                LocalizationService.SetLanguage(language, false);
            }
        }

        [Test]
        public void SmokeBlocksLockOnAndDoesNotGrantDodgePoints()
        {
            var profile = GameDataLoader.PreviewInTests;
            var original = RunStateService.Active;
            var go = new GameObject("Smoke check");
            var path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), System.Guid.NewGuid() + ".json");
            try
            {
                GameDataLoader.PreviewInTests = true;
                var run = new RunStateService(null, path);
                run.StartNewCampaign(300);
                RunStateService.SetActiveForTests(run);
                run.State.activeItems[0] = new ActiveItemSlotState { itemId = "item_iron_smoke_pot", charges = 2 };
                var hero = go.AddComponent<HeroVitalsAndFervor>();
                Assert.IsTrue(hero.TryUseActiveItemSlot(0));
                Assert.IsTrue(hero.IsHiddenBySmoke);
                Assert.AreEqual(1, run.State.activeItems[0].charges);
                DamageRules.ApplyHostileDamage(hero, Vector2.left, 0f, null, damage: 22, attackId: DamageRules.NewAttackId());
                Assert.AreEqual(100, hero.CurrentHp);
                Assert.AreEqual(0, hero.Fervor.Points);
            }
            finally
            {
                RunStateService.SetActiveForTests(original);
                Object.DestroyImmediate(go);
                GameDataLoader.PreviewInTests = profile;
                if (System.IO.File.Exists(path)) System.IO.File.Delete(path);
            }
        }

        [TestCase(false, 15)]
        [TestCase(true, 0)]
        public void PerfectDodgeConsumesStrikeEvenWhenEnchanted(bool enchanted, int gain)
        {
            var profile = GameDataLoader.PreviewInTests;
            GameDataLoader.PreviewInTests = true;
            var go = new GameObject("Dodge check");
            try
            {
                var combat = go.AddComponent<HeroCombatController>();
                var hero = go.AddComponent<HeroVitalsAndFervor>();
                var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                typeof(HeroCombatController).GetProperty("CurrentState").SetValue(combat, HeroCombatState.DashAttack);
                typeof(HeroCombatController).GetField("dashLunging", flags).SetValue(combat, true);
                var until = typeof(HeroCombatController).GetField("dashLungeUntil", flags);
                until.SetValue(combat, double.PositiveInfinity);
                hero.Fervor.SetEnchantActive(enchanted);
                long id = DamageRules.NewAttackId();
                void Strike(long attack) => DamageRules.ApplyHostileDamage(hero, Vector2.left, 0f, null, damage: 14, attackId: attack);
                Strike(id);
                Strike(id);
                Assert.AreEqual(gain, hero.Fervor.Points);
                Assert.AreEqual(100, hero.CurrentHp);
                hero.Fervor.SetEnchantActive(false);
                until.SetValue(combat, double.NegativeInfinity);
                Strike(id);
                Assert.AreEqual(100, hero.CurrentHp);
                Strike(DamageRules.NewAttackId());
                Assert.AreEqual(86, hero.CurrentHp);
                Assert.AreEqual(gain + 6, hero.Fervor.Points);
                until.SetValue(combat, double.PositiveInfinity);
                Strike(DamageRules.NewAttackId());
                Assert.AreEqual(gain + 6, hero.Fervor.Points);
            }
            finally
            {
                Object.DestroyImmediate(go);
                GameDataLoader.PreviewInTests = profile;
            }
        }
    }
}
