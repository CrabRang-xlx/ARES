#nullable disable

using System.Linq;
using EpochOfWar.Combat;
using EpochOfWar.Combat.AgincourtV2;
using EpochOfWar.Combat.Modular;
using EpochOfWar.Combat.OrleansV2;
using EpochOfWar.Core;
using EpochOfWar.Editor;
using EpochOfWar.Rendering;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EpochOfWar.Tests.EditMode
{
    /// <summary>
    /// Hard automated regression guards for Era 2 live-playtest rules L13-L20:
    /// L13 dedicated V5 terrain modules, L14 flames behind characters, L15 thin/one-way jumpable ledges,
    /// L17 zero invisible walls on open gates, L18 elite/boss death playback, L20 CanopyScout real arrow fire.
    /// </summary>
    public sealed class Era2ReworkRegressionTests
    {
        [TearDown]
        public void TearDown() => EncounterSignalBus.ClearAllForTests();

        [TestCase("Assets/Scenes/Era2_RainSiegeBridge.unity")]
        [TestCase("Assets/Scenes/Era2_BurningKeep.unity")]
        [TestCase("Assets/Scenes/Era2_Boss_Agincourt.unity")]
        public void L14_AllEra2EnvironmentalFlamesRenderStrictlyBehindCharacters(string scenePath)
        {
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            Assert.IsTrue(scene.IsValid());

            AnimatedSpriteLoop2D[] loops = Object.FindObjectsByType<AnimatedSpriteLoop2D>(FindObjectsInactive.Include);
            int checkedFlames = 0;
            foreach (AnimatedSpriteLoop2D loop in loops)
            {
                string n = loop.gameObject.name;
                if (n.IndexOf("Flame", System.StringComparison.OrdinalIgnoreCase) < 0 &&
                    n.IndexOf("Fire", System.StringComparison.OrdinalIgnoreCase) < 0 &&
                    n.IndexOf("HeatPlume", System.StringComparison.OrdinalIgnoreCase) < 0)
                    continue;
                if (!loop.targetRenderer)
                    continue;

                checkedFlames++;
                string layer = loop.targetRenderer.sortingLayerName;
                int order = loop.targetRenderer.sortingOrder;
                bool strictlyBehind = layer == "PlayBack" || (layer == "Play" && order <= 4);
                Assert.IsTrue(strictlyBehind,
                    $"L14 Violation in {scenePath}: '{n}' renders on {layer}:{order}, painting IN FRONT OF Hero/Enemies!");
            }
            Assert.GreaterOrEqual(checkedFlames, 3, $"Expected environmental flames to be audited in {scenePath}.");
        }

        [Test]
        public void L18_AllEra2ElitesHave16FrameDeathAndAdvanceToFinalFlatFrameOnKill()
        {
            string[] scenes =
            {
                OrleansStageBuilderUtility.Destination,
                BurningKeepStageBuilderUtility.Destination,
                AgincourtStageBuilderUtility.Destination
            };
            foreach (string path in scenes)
            {
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                Assert.IsTrue(scene.IsValid());

                ModularEnemyActor[] elites = Object.FindObjectsByType<ModularEnemyActor>(FindObjectsInactive.Include)
                    .Where(a => a.IsElite).ToArray();
                Assert.GreaterOrEqual(elites.Length, 1, $"No modular elite found in {path}.");
                foreach (ModularEnemyActor elite in elites)
                {
                    var anim = elite.GetComponent<ModularEnemyAnimator>();
                    Assert.IsNotNull(anim, $"Missing ModularEnemyAnimator on {elite.name}.");
                    Assert.AreEqual(16, anim.DeathFrames.Length, $"L18: {elite.name} must have 16 DeathFrames.");
                    Assert.IsTrue(anim.DeathFrames.All(s => s != null), $"L18: Null frame in {elite.name}.DeathFrames.");

                    anim.PlayDeath();
                    for (int i = 0; i < 20; i++)
                        anim.StepAnimator(0.10f);
                    Assert.AreSame(anim.DeathFrames, anim.CurrentClip, $"L18: {elite.name} did not lock onto DeathFrames.");
                    Assert.AreEqual(15, anim.CurrentFrameIndex, $"L18: {elite.name} did not advance to final flat Death frame.");
                }
            }
        }

        [Test]
        public void L17_OrleansInnerPortcullisAndAgincourtStageGateHaveZeroInvisibleBlockingWalls()
        {
            EditorSceneManager.OpenScene(OrleansStageBuilderUtility.Destination, OpenSceneMode.Single);
            GameObject portcullis = GameObject.Find("InnerPortcullisGate");
            Assert.IsNotNull(portcullis);
            var portCol = portcullis.GetComponent<BoxCollider2D>();
            Assert.IsNotNull(portCol);
            Assert.IsFalse(portCol.enabled, "L17: Open-looking InnerPortcullisGate must never block Hero with an invisible wall.");

            // Also verify auto-open on Hero approach works smoothly
            var heroProxy = new GameObject("HeroProxy");
            heroProxy.transform.position = portcullis.transform.position + Vector3.left * 3.0f;
            var crank = Object.FindAnyObjectByType<RoofWinchCrankMechanism>();
            Assert.IsNotNull(crank);
            try
            {
                crank.Configure(heroProxy.transform, portcullis.transform, 2.2f, 2.85f);
                crank.StepCrank(0.60f);
                Assert.IsTrue(crank.IsOpened, "L17: Approaching InnerPortcullisGate must smoothly auto-open it.");
            }
            finally
            {
                Object.DestroyImmediate(heroProxy);
            }

            EditorSceneManager.OpenScene(AgincourtStageBuilderUtility.Destination, OpenSceneMode.Single);
            var s6Gate = Object.FindAnyObjectByType<AgincourtStageGate>();
            Assert.IsNotNull(s6Gate);
            Assert.IsFalse(s6Gate.IsBlocking, "L17: AgincourtStageGate must never block Hero with an invisible wall.");
        }

        [Test]
        public void L20_CanopyScout_StaysAnchoredOnOakBough_AndFiresRealArrowsFromBowCenter()
        {
            var scoutGo = new GameObject("TestCanopyScout");
            scoutGo.transform.position = new Vector3(64f, 4.9f, 0f);
            var sr = scoutGo.AddComponent<SpriteRenderer>();
            var rb = scoutGo.AddComponent<Rigidbody2D>();
            var actor = scoutGo.AddComponent<ModularEnemyActor>();

            var heroGo = new GameObject("TestHero");
            heroGo.transform.position = new Vector3(70f, 0.0f, 0f);

            actor.Configure("enm_e2_ag_canopy_scout", EnemyMotorKind.CanopyAnchor, 36, 16, false, WeakPointTag.None, false, heroGo.transform);
            var mod = new CanopyScoutModule(null, 16f, false, null);
            actor.AddModule(mod);

            try
            {
                Vector3 anchor = scoutGo.transform.position;
                Assert.AreEqual(0f, rb.gravityScale, 0.001f);
                // Tick past aggro + 0.65s draw telegraph
                for (int i = 0; i < 12; i++)
                    actor.StepTick(0.10f);

                Assert.GreaterOrEqual(mod.ShotsFiredCount, 1, "L20: CanopyScout must fire real HostileArrowProjectile arrows!");
                Assert.GreaterOrEqual(mod.LastArrowOrigin.y, anchor.y + 1.0f, "L20: Arrows must launch from bow center, not feet.");
                Assert.LessOrEqual(Vector3.Distance(scoutGo.transform.position, anchor), 0.01f,
                    "L20: CanopyScout must remain anchored on its oak bough (ZERO Superman flying!).");
            }
            finally
            {
                actor.ClearModules();
                Object.DestroyImmediate(scoutGo);
                Object.DestroyImmediate(heroGo);
            }
        }

        [Test]
        public void L13_L15_AcreAndAgincourt_DedicatedTiles_ThinOneWayLedges_AndSmoothSlopes()
        {
            // Acre V2 checks
            EditorSceneManager.OpenScene(BurningKeepStageBuilderUtility.Destination, OpenSceneMode.Single);
            string[] climbSteps = { "S2-Step1", "S2-A3", "S2-B1", "S3-A", "S4-L1", "S4-L2", "S4-L3", "S4-L4", "S5-H1" };
            foreach (string name in climbSteps)
            {
                GameObject go = GameObject.Find(name);
                Assert.IsNotNull(go, $"Missing Acre climb ledge '{name}'.");
                var box = go.GetComponent<BoxCollider2D>();
                Assert.IsNotNull(box);
                Assert.LessOrEqual(box.size.y, 0.30f, $"L15: Elevated ledge '{name}' must have thin collider (<=0.30u), not 2.0u wall!");
                var eff = go.GetComponent<PlatformEffector2D>();
                Assert.IsNotNull(eff, $"L15: Elevated climb ledge '{name}' must be One-Way to prevent head-bonking.");
                Assert.IsTrue(eff.useOneWay);
                var sr = go.GetComponent<SpriteRenderer>();
                Assert.IsNotNull(sr);
                Assert.AreEqual(SpriteDrawMode.Tiled, sr.drawMode, $"L13: '{name}' must use Tiled 9-slice CorbelLedge (zero stretching!).");
                Assert.IsTrue(sr.sprite && sr.sprite.name.Contains("CorbelLedge"), $"L13: '{name}' must use TILE_AcreV2_CorbelLedge.");
            }
            Assert.IsNotNull(GameObject.Find("PROP_AcreV2_SeaBeaconTower"), "Missing new Acre V5 SeaBeaconTower.");
            Assert.IsNotNull(GameObject.Find("PROP_AcreV2_HarborArchRuin"), "Missing new Acre V5 HarborArchRuin.");
            Assert.IsNotNull(GameObject.Find("PROP_AcreV2_ShatteredBallista"), "Missing new Acre V5 ShatteredBallista.");

            // Agincourt V2 checks
            EditorSceneManager.OpenScene(AgincourtStageBuilderUtility.Destination, OpenSceneMode.Single);
            GameObject u2a = GameObject.Find("U2-A");
            Assert.IsNotNull(u2a);
            var u2Sr = u2a.GetComponent<SpriteRenderer>();
            Assert.IsNotNull(u2Sr);
            Assert.IsTrue(u2Sr.sprite && u2Sr.sprite.name.Contains("DuckboardPlank"), "L13: U2-A must use TILE_AgincourtV2_DuckboardPlank.");
            Assert.IsNotNull(GameObject.Find("U6-RampUp")?.GetComponent<EdgeCollider2D>(), "L15: U6-RampUp must be a smooth EdgeCollider2D slope.");
            Assert.IsNotNull(GameObject.Find("U6-RampDown")?.GetComponent<EdgeCollider2D>(), "L15: U6-RampDown must be a smooth EdgeCollider2D slope.");
            Assert.IsNotNull(GameObject.Find("PROP_AgincourtV2_MuddyWarCampTent"), "Missing new Agincourt V5 MuddyWarCampTent.");
            Assert.IsNotNull(GameObject.Find("PROP_AgincourtV2_ArrowSupplyCart"), "Missing new Agincourt V5 ArrowSupplyCart.");
            Assert.IsNotNull(GameObject.Find("PROP_AgincourtV2_MuddyWatchPost"), "Missing new Agincourt V5 MuddyWatchPost.");
        }
    }
}
