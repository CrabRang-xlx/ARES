using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace EpochOfWar.Tests.EditMode
{
    [TestFixture]
    public sealed class FireArrowBallisticsTests
    {
        // Keep the test field clear of any colliders in the open scene.
        private const float TestX = 1024f;
        private const float SurfaceTolerance = 0.02f;
        private static readonly int WaterConfiguredId = Shader.PropertyToID("_WaterReflectionConfigured");
        private static readonly int WaterLineId = Shader.PropertyToID("_WaterLineWorldY");

        private readonly List<GameObject> objects = new List<GameObject>();
        private Action<float, double> stepFlight;
        private float previousWaterConfigured;
        private float previousWaterY;

        [SetUp]
        public void SetUp()
        {
            previousWaterConfigured = Shader.GetGlobalFloat(WaterConfiguredId);
            previousWaterY = Shader.GetGlobalFloat(WaterLineId);
            Shader.SetGlobalFloat(WaterConfiguredId, 0f);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject obj in objects)
                Object.DestroyImmediate(obj);

            objects.Clear();
            stepFlight = null;
            Physics2D.SyncTransforms();
            Shader.SetGlobalFloat(WaterConfiguredId, previousWaterConfigured);
            Shader.SetGlobalFloat(WaterLineId, previousWaterY);
        }

        [Test]
        public void ArrowFliesThroughElevatedAimHeightAndStopsAtRoad()
        {
            AddSurface("Ground", 0f);
            Transform arrow = LaunchArrow(5.25f, new Vector2(2f, -1f), targetY: 2f);

            stepFlight(0.5f, 0.5d);
            Assert.That(arrow.position.y, Is.EqualTo(2f).Within(SurfaceTolerance));

            stepFlight(0.6f, 0.6d);
            Assert.That(arrow.position.y, Is.EqualTo(0.69f).Within(SurfaceTolerance));

            stepFlight(0.75f, 0.75d);
            AssertImpactAt(arrow, 0f, 0.9f);
        }

        [Test]
        public void DescendingArrowHitsBattlementBeforeRoad()
        {
            AddSurface("Ground", 0f);
            AddSurface("Ground", 2f);
            Transform arrow = LaunchArrow(6f, new Vector2(1f, -1f), targetY: 0f);

            stepFlight(0.8f, 0.8d);
            AssertImpactAt(arrow, 2f, 0.9f);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void ArrowClearsRoadAndDeckOnAscentAndLandsOnDeck(bool sampleAscent)
        {
            AddSurface("Ground", 0f);
            AddSurface("OneWayPlatform", 3.4f);
            Transform arrow = LaunchArrow(-1f, new Vector2(1f, 22f), targetY: 0f);

            if (sampleAscent)
            {
                stepFlight(0.3f, 0.3d);
                Assert.That(arrow.position.y, Is.EqualTo(4.61f).Within(SurfaceTolerance));
            }

            stepFlight(1.95f, 1.95d);
            AssertImpactAt(arrow, 3.4f, 2f);
        }

        [TestCase(3.1f)]
        [TestCase(3.25f)]
        public void DescendingArrowClearsDeckSideAndLandsOnRoad(float launchY)
        {
            AddSurface("Ground", 0f);
            BoxCollider2D deck = AddSurface("OneWayPlatform", 3.4f);
            deck.size = new Vector2(2f, 1f);
            deck.transform.position = new Vector2(TestX + 1.5f, 2.9f);
            Transform arrow = LaunchArrow(launchY, new Vector2(4f, -0.5f), targetY: 3.4f);

            stepFlight(0.3f, 0.3d);
            Assert.That(arrow.position.y, Is.EqualTo(launchY - 1.14f).Within(SurfaceTolerance));

            stepFlight(0.6f, 0.6d);
            AssertImpactAt(arrow, 0f, 0.7f);
        }

        [Test]
        public void AscendingArrowHitsEnemyTrigger()
        {
            AddSurface("Ground", 0f);
            AddSurface("Enemy", 1f).isTrigger = true;
            Transform arrow = LaunchArrow(-1f, new Vector2(1f, 22f), targetY: 0f);

            stepFlight(0.3f, 0.3d);
            AssertImpactAt(arrow, 0.75f, 0.4f);
        }

        [Test]
        public void DescendingArrowOverOpenWaterStopsAtWaterlineIntersection()
        {
            Shader.SetGlobalFloat(WaterConfiguredId, 1f);
            Shader.SetGlobalFloat(WaterLineId, 0f);
            Transform arrow = LaunchArrow(5.5f, new Vector2(4f, 0f), targetY: 2f);

            stepFlight(1f, 1d);
            Assert.That(arrow.position.x, Is.EqualTo(TestX + 2f).Within(SurfaceTolerance));
            AssertImpactAt(arrow, 0f, 1.1f);
        }

        private Transform LaunchArrow(float launchY, Vector2 velocity, float targetY)
        {
            // This test assembly references Core. Bind the Combat component by name.
            Type projectileType = Type.GetType("EpochOfWar.Combat.FireArrowProjectile, EpochOfWar.Combat", throwOnError: true);
            GameObject arrow = CreateObject("Test fire arrow");
            Component projectile = arrow.AddComponent(projectileType);
            var launch = (Action<Vector3, Vector2, float, Sprite[], float>)projectileType.GetMethod("Launch")
                .CreateDelegate(typeof(Action<Vector3, Vector2, float, Sprite[], float>), projectile);
            stepFlight = (Action<float, double>)projectileType.GetMethod("StepFlight", BindingFlags.Instance | BindingFlags.NonPublic)
                .CreateDelegate(typeof(Action<float, double>), projectile);
            launch(new Vector3(TestX, launchY), velocity, targetY, null, 0f);
            Physics2D.SyncTransforms();
            return arrow.transform;
        }

        private BoxCollider2D AddSurface(string layerName, float topY)
        {
            int layer = LayerMask.NameToLayer(layerName);
            Assert.That(layer, Is.GreaterThanOrEqualTo(0), $"Missing layer {layerName}");
            GameObject surface = CreateObject(layerName);
            surface.layer = layer;
            surface.transform.position = new Vector2(TestX, topY - 0.125f);
            var collider = surface.AddComponent<BoxCollider2D>();
            collider.size = new Vector2(12f, 0.25f);
            return collider;
        }

        private GameObject CreateObject(string name)
        {
            var obj = new GameObject(name);
            objects.Add(obj);
            return obj;
        }

        private void AssertImpactAt(Transform arrow, float surfaceY, float nextAge)
        {
            Vector3 impactPoint = arrow.position;
            Assert.That(impactPoint.y, Is.EqualTo(surfaceY).Within(SurfaceTolerance));
            stepFlight(nextAge, nextAge);
            Assert.That(arrow.position, Is.EqualTo(impactPoint));
        }
    }
}
