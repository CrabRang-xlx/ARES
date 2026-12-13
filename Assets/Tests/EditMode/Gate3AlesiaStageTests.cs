using System;
using System.Collections.Generic;
using System.Reflection;
using EpochOfWar.Combat;
using EpochOfWar.Core;
using EpochOfWar.Editor;
using EpochOfWar.Player;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace EpochOfWar.Tests.EditMode
{
    public sealed class Gate3AlesiaStageTests
    {
        private const string DrummerId = "enm_e1_gaul_horn_drummer";
        private const string HeavyId = "enm_e1_gaul_heavy_axe";
        private const string ChieftainId = "enm_e1_gaul_elite_chieftain";
        private const string BerserkerId = "enm_e1_gaul_berserker";
        private const string ImmortalId = "enm_e1_sel_elite_immortal";
        private const double Start = 100d;
        private const float TestOriginX = -1000f;

        private readonly List<Object> objects = new List<Object>();
        private EnemyCombatRules rules;
        private Scene testScene;
        private bool ownsTestScene;

        [SetUp]
        public void SetUp()
        {
            Scene active = SceneManager.GetActiveScene();
            if (!string.IsNullOrEmpty(active.path))
            {
                testScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                ownsTestScene = true;
            }
            else
            {
                testScene = active;
                ownsTestScene = false;
            }
            rules = GameDataLoader.LoadAll().Enemies.combatRules;
            WaterShockwaveBus.Reset();
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = objects.Count - 1; i >= 0; i--)
            {
                if (objects[i])
                    Object.DestroyImmediate(objects[i]);
            }
            objects.Clear();
            if (ownsTestScene && testScene.IsValid())
                EditorSceneManager.CloseScene(testScene, true);
            WaterShockwaveBus.Reset();
        }

        [Test]
        public void GaulEnemies_AllFiveExistInJsonWithDevDamageLockedToOne()
        {
            var data = GameDataLoader.LoadAll();
            foreach (string id in new[] { BerserkerId, "enm_e1_gaul_javelin", HeavyId, DrummerId, ChieftainId })
            {
                EnemyData enemy = data.GetEnemy(id);
                Assert.That(enemy, Is.Not.Null, id);
                Assert.That(enemy.attackDamage, Is.EqualTo(1), id);
            }
            foreach (EnemyData enemy in data.Enemies.enemies)
                Assert.That(enemy.attackDamage, Is.EqualTo(1), enemy.id);
        }

        [Test]
        public void WarCryDrummer_BroadcastsBuffAtContactFrameAndBoostsNearbyAlliesSpeedAndPoise()
        {
            var drummer = Enemy(DrummerId, 0f);
            var ally = Enemy(BerserkerId, 4f);
            var hero = Hero(1f);
            drummer.SetTarget(hero.transform);
            int maxPoise = ally.MaxPoise;
            int casts = 0;
            int contactFrame = -1;
            Vector3 castOrigin = Vector3.positiveInfinity;
            float castRadius = 0f;
            void Observe(Vector3 origin, float radius)
            {
                casts++;
                contactFrame = drummer.CurrentMoveFrame;
                castOrigin = origin;
                castRadius = radius;
            }

            EnemyUnitController.OnWarCryCast += Observe;
            try
            {
                Invoke(drummer, "TickAi", Start);
                Assert.That(drummer.ActiveMove, Is.EqualTo(EnemyMoveId.BasicAttack));
                Invoke(drummer, "TickAi", Start + rules.windupSeconds - 0.01d);
                Assert.That(ally.IsWarCryBuffed, Is.False);
                Assert.That(casts, Is.Zero);

                Invoke(drummer, "TickAi", Start + rules.windupSeconds + 0.01d);
                Assert.That(casts, Is.EqualTo(1));
                Assert.That(castOrigin, Is.EqualTo(drummer.transform.position));
                Assert.That(castRadius, Is.EqualTo(rules.warCryBuff.radius));
                Assert.That(contactFrame, Is.EqualTo(5));
                Assert.That(hero.CurrentHp, Is.EqualTo(hero.MaxHp));
                Assert.That(ally.IsWarCryBuffed, Is.True);
                Assert.That(drummer.IsWarCryBuffed, Is.True);
                Assert.That(ally.WarCrySpeedMultiplier, Is.EqualTo(rules.warCryBuff.speedMultiplier));
                Assert.That(ally.CurrentPoise, Is.EqualTo(maxPoise + rules.warCryBuff.poiseBonus));

                var ground = Create("Ground", 0f);
                ground.layer = LayerMask.NameToLayer("Ground");
                var collider = ground.AddComponent<BoxCollider2D>();
                collider.size = new Vector2(30f, 1f);
                collider.offset = Vector2.down * 0.5f;
                Physics2D.SyncTransforms();
                Assert.That(Invoke(ally, "TryMove", true, true), Is.EqualTo(true));
                float speed = GameDataLoader.LoadAll().GetEnemy(BerserkerId).moveSpeedPx / 16f;
                Assert.That(ally.GetComponent<Rigidbody2D>().linearVelocity.x,
                    Is.EqualTo(speed * rules.warCryBuff.speedMultiplier).Within(0.001f));

                Invoke(drummer, "TickAi", Start + 1d);
                Invoke(drummer, "TickAi", Start + 1.1d);
                Assert.That(drummer.GetComponent<Rigidbody2D>().linearVelocity.x, Is.LessThan(0f));
                Assert.That(drummer.FacingRight, Is.True);
                Assert.That(casts, Is.EqualTo(1));
            }
            finally
            {
                EnemyUnitController.OnWarCryCast -= Observe;
            }
        }

        [Test]
        public void WarCryDrummer_BuffExpiresCleanlyAndIgnoresOutOfRangeOrDifferentFactionUnits()
        {
            var drummer = Enemy(DrummerId, 0f);
            var ally = Enemy(HeavyId, 3f);
            var distant = Enemy(BerserkerId, rules.warCryBuff.radius + 0.1f);
            var otherFaction = Enemy("enm_e1_sel_tower_shield", 2f);
            var dead = Enemy(BerserkerId, 2f);
            dead.ApplyDamage(Hit(dead.MaxHp));
            drummer.SetTarget(Hero(6f).transform);
            int originalPoise = ally.MaxPoise;

            Invoke(drummer, "TickAi", Start);
            double cast = Start + rules.windupSeconds + 0.01d;
            Invoke(drummer, "TickAi", cast);
            Assert.That(ally.IsWarCryBuffed, Is.True);
            Assert.That(dead.IsWarCryBuffed, Is.False);
            Assert.That(distant.IsWarCryBuffed, Is.False);
            Assert.That(otherFaction.IsWarCryBuffed, Is.False);

            Invoke(ally, "TickAi", cast + rules.warCryBuff.durationSeconds - 0.01d);
            Assert.That(ally.IsWarCryBuffed, Is.True);
            Invoke(ally, "TickAi", cast + rules.warCryBuff.durationSeconds + 0.01d);
            Assert.That(ally.IsWarCryBuffed, Is.False);
            Assert.That(ally.CurrentPoise, Is.EqualTo(originalPoise));
            Assert.That(ally.WarCrySpeedMultiplier, Is.EqualTo(1f));
        }

        [Test]
        public void GaulHeavyAxe_HasExtendedHeavyMeleeReachAndDealsOneDamage()
        {
            var axe = Enemy(HeavyId, 0f);
            var hero = Hero(1.85f);
            axe.SetTarget(hero.transform);
            Physics2D.SyncTransforms();
            Assert.That(1.85f, Is.GreaterThan(rules.attackRange));
            Assert.That(Invoke(axe, "GetMoveRange", EnemyMoveId.BasicAttack), Is.EqualTo(1.95f));
            int before = hero.CurrentHp;
            Invoke(axe, "TickAi", Start);
            Assert.That(axe.ActiveMove, Is.EqualTo(EnemyMoveId.BasicAttack));
            Invoke(axe, "TickAi", Start + rules.windupSeconds + 0.01d);
            Invoke(axe, "TickAi", Start + rules.windupSeconds + 0.06d);
            Assert.That(hero.CurrentHp, Is.EqualTo(before - 1));
        }

        [Test]
        public void CombatHud_DisplaysGaulChieftainNameAndPhaseTwoTribalFuryBadge()
        {
            var hero = Hero(0f);
            var hud = hero.gameObject.AddComponent<CombatHudController>();
            var chieftain = Enemy(ChieftainId, 4f);
            var immortal = Enemy(ImmortalId, 12f);
            Invoke(hud, "Awake");
            Invoke(hud, "BuildHud");
            hud.TrackEnemies();
            Invoke(hud, "UpdateBoss");

            Assert.That(LabelText(hud, "bossName"), Is.EqualTo("高卢部族战酋 · GAUL TRIBAL CHIEFTAIN"));
            var badge = (GameObject)Field(hud, "phaseBadge");
            Assert.That(badge.activeSelf, Is.False);
            chieftain.ApplyDamage(Hit((chieftain.MaxHp + 1) / 2));
            Invoke(hud, "UpdateBoss");
            Assert.That(badge.activeSelf, Is.True);
            Assert.That(LabelText(hud, "phaseBadgeLabel"), Is.EqualTo("二阶段 · 部族狂怒"));

            chieftain.ApplyDamage(Hit(chieftain.CurrentHp));
            immortal.ApplyDamage(Hit((immortal.MaxHp + 1) / 2));
            hud.TrackEnemies();
            Invoke(hud, "UpdateBoss");
            Assert.That(badge.activeSelf, Is.True);
            Assert.That(LabelText(hud, "bossName"), Is.EqualTo("不死军百夫长 · IMMORTAL CENTURION"));
            Assert.That(LabelText(hud, "phaseBadgeLabel"), Is.EqualTo("二阶段 · 帝王狂怒"));
        }

        [Test]
        public void AlesiaImporter_ResolvesAllFiveGaulEnemySheetsVfxAndPropPivots()
        {
            const string enemies = "Assets/Art/Era1/Enemies/Alesia/";
            const string stage = "Assets/Art/Era1/StageAlesia/";
            var sheets = new[]
            {
                ("ENM_E1_Gaul_Berserker_Attack_12f_Sheet", 3, 64, 64, 32, 4),
                ("ENM_E1_Gaul_Javelin_Attack_12f_Sheet", 3, 64, 64, 32, 4),
                ("ENM_E1_Gaul_HeavyAxe_Walk_12f_Sheet", 3, 80, 64, 36, 4),
                ("ENM_E1_Gaul_Drummer_WarCry_12f_Sheet", 3, 64, 72, 32, 4),
                ("ENM_E1_Gaul_Elite_Chieftain_Guard_12f_Sheet", 3, 96, 80, 44, 4),
                ("ENM_E1_Gaul_Elite_Chieftain_Death_16f_Sheet", 4, 96, 80, 44, 4),
                ("VFX_GaulJavelin_8f_Sheet", 2, 28, 12, 14, 6),
                ("VFX_GaulWarCryAura_12f_Sheet", 3, 64, 64, 32, 6),
                ("VFX_CatapultFireBoulder_8f_Sheet", 2, 24, 24, 12, 12)
            };
            foreach (var (name, rows, width, height, pivotX, pivotY) in sheets)
            {
                Assert.That(PixelArtAssetPostprocessor.TryGetSheetSpec(enemies + name + ".png",
                    out int columns, out int actualRows, out int w, out int h, out Vector2 pivot, out float ppu), Is.True, name);
                Assert.That((columns, actualRows, w, h), Is.EqualTo((4, rows, width, height)), name);
                Assert.That(pivot, Is.EqualTo(new Vector2((float)pivotX / width, (float)pivotY / height)), name);
                Assert.That(ppu, Is.EqualTo(16f), name);
            }
            Assert.That(PixelArtAssetPostprocessor.TryGetSheetSpec(stage + "VFX_CatapultFireBoulder_8f_Sheet.png",
                out _, out _, out _, out _, out _, out _), Is.True);

            foreach (string file in new[] { "PROP_Alesia_IronBrazier", "LM_Alesia_S5_AssaultRamp",
                "BG3_Alesia_BurningOppidum", "BG2_Alesia_CircumvallationPines" })
            {
                Assert.That(PixelArtAssetPostprocessor.TryGetAlesiaStagePivot(stage + file + ".png", out Vector2 pivot), Is.True);
                Assert.That(pivot, Is.EqualTo(new Vector2(0.5f, 0f)));
            }
            foreach (string file in new[] { "TILE_Alesia_RoadStrip", "TILE_Alesia_StoneRampart" })
            {
                Assert.That(PixelArtAssetPostprocessor.TryGetAlesiaStagePivot(stage + file + ".png", out Vector2 pivot), Is.True);
                Assert.That(pivot, Is.EqualTo(new Vector2(0.5f, 1f)));
            }
        }

        [Test]
        public void DistantSalvoFx_CatapultBoulderModeAnimatesAndEmitsTrenchShockwaveOnImpact()
        {
            // The existing EditMode assembly has no compile-time Rendering reference.
            Type type = Type.GetType("EpochOfWar.Rendering.DistantSalvoFx, EpochOfWar.Rendering", true);
            Component salvo = Create("Test Catapult", 0f).AddComponent(type);
            var texture = new Texture2D(4, 2);
            objects.Add(texture);
            var first = Sprite.Create(texture, new Rect(0, 0, 2, 2), Vector2.one * 0.5f, 16f);
            var second = Sprite.Create(texture, new Rect(2, 0, 2, 2), Vector2.one * 0.5f, 16f);
            objects.Add(first);
            objects.Add(second);
            Vector3 origin = new Vector3(TestOriginX, 3.6f);
            Vector3 impact = origin + new Vector3(10f, -5.4f);
            type.GetMethod("Initialize").Invoke(salvo,
                new object[] { origin, impact, first, "PlayFront", 1f, 0.58f, new[] { first, second }, 6.2f, true });
            SpriteRenderer shot = salvo.transform.Find("FireShot").GetComponent<SpriteRenderer>();

            Assert.That(shot.sprite, Is.SameAs(first));
            Invoke(salvo, "Advance", 0.08f);
            Assert.That(shot.sprite, Is.SameAs(second));
            Invoke(salvo, "Advance", 0.42f);
            Assert.That(shot.transform.position.y, Is.EqualTo((origin.y + impact.y) * 0.5f + 6.2f).Within(0.001f));
            Assert.That(WaterShockwaveBus.ActiveSlotCount, Is.Zero);

            Invoke(salvo, "Advance", 0.51f);
            Invoke(salvo, "Advance", 0.05f);
            Assert.That(shot.enabled, Is.False);
            Assert.That(WaterShockwaveBus.ActiveSlotCount, Is.EqualTo(1));
            Vector4 shockwave = WaterShockwaveBus.GetShockwavesSnapshot()[0];
            Assert.That(shockwave.x, Is.EqualTo(impact.x));
            Assert.That(shockwave.z, Is.EqualTo(4.4f));
            Assert.That(shockwave.w, Is.EqualTo(0.58f));
        }

        [Test]
        public void AlesiaRampartVolleyRelay_FiresArrowsWhenNoTriremeIsPresent()
        {
            var relay = Create("Rampart relay", 0f).AddComponent<AlesiaRampartVolleyRelay>();
            GameObject source = Create("Volley source", 20f);
            var origin = (Vector2)source.transform.position + Vector2.up;
            var target = origin + new Vector2(10f, 2f);
            Invoke(relay, "OnDisable");
            Invoke(relay, "OnEnable");
            try
            {
                for (int wave = 0; wave < 3; wave++)
                {
                    NavalArcherVolleyBus.RequestVolley(origin, true, target, source, "wep_e1_recurve_bow",
                        arrowsPerShip: 3, explicitElevation: true, scheduledWave: true);
                    Invoke(relay, "AdvanceVolley", Time.timeAsDouble + 1d);
                }
                var pool = (GameObject)Field(relay, "arrowRoot");
                Assert.That(pool, Is.Not.Null);
                var arrows = pool.GetComponentsInChildren<FireArrowProjectile>();
                Assert.That(arrows.Length, Is.EqualTo(9));
                Assert.That(arrows[0].transform.position, Is.EqualTo((Vector3)(origin + new Vector2(-7.5f, 6.5f))));
                Assert.That(Field(arrows[0], "attackSource"), Is.SameAs(source));

                var crew = Create("Active trireme crew", 0f).AddComponent<TriremeArcherCrew>();
                Assert.That(crew.isActiveAndEnabled, Is.True);
                NavalArcherVolleyBus.RequestVolley(origin, true, target, source, "wep_e1_recurve_bow", arrowsPerShip: 3);
                Invoke(relay, "AdvanceVolley", Time.timeAsDouble + 2d);
                Assert.That(pool.GetComponentsInChildren<FireArrowProjectile>().Length, Is.EqualTo(9));
            }
            finally
            {
                Invoke(relay, "OnDisable");
                Invoke(relay, "OnDestroy");
            }
        }

        private EnemyUnitController Enemy(string id, float x)
        {
            GameObject go = Create(id, x);
            go.SetActive(false);
            go.layer = LayerMask.NameToLayer("Enemy");
            go.AddComponent<Rigidbody2D>().gravityScale = 0f;
            go.AddComponent<BoxCollider2D>().offset = Vector2.up * 0.5f;
            var enemy = go.AddComponent<EnemyUnitController>();
            enemy.Initialize(id);
            go.SetActive(true);
            return enemy;
        }

        private HeroVitalsAndFervor Hero(float x)
        {
            GameObject go = Create("Hero", x);
            go.layer = LayerMask.NameToLayer("Player");
            var collider = go.AddComponent<BoxCollider2D>();
            collider.size = new Vector2(0.2f, 1f);
            collider.offset = Vector2.up * 0.5f;
            return go.AddComponent<HeroVitalsAndFervor>();
        }

        private GameObject Create(string name, float x)
        {
            var go = new GameObject(name);
            SceneManager.MoveGameObjectToScene(go, testScene);
            go.transform.position = new Vector3(TestOriginX + x, 0f, 0f);
            objects.Add(go);
            return go;
        }

        private static DamagePayload Hit(int amount) =>
            new DamagePayload(amount, 0, Vector2.right, 0f, true, 0, 0, null, false);

        private static object Field(object target, string name) =>
            target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(target);

        private static string LabelText(CombatHudController hud, string name)
        {
            object label = Field(hud, name);
            return (string)label.GetType().GetProperty("text").GetValue(label);
        }

        private static object Invoke(object target, string name, params object[] args) =>
            target.GetType().GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(target, args);
    }
}
