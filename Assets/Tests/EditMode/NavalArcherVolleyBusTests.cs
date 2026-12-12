using System;
using EpochOfWar.Core;
using NUnit.Framework;
using UnityEngine;

namespace EpochOfWar.Tests.EditMode
{
    [TestFixture]
    public sealed class NavalArcherVolleyBusTests
    {
        [Test]
        public void RequestVolleyBroadcastsOriginTargetAndArrowCount()
        {
            int beforeCount = NavalArcherVolleyBus.TotalVolleysRequested;
            int callbackCount = 0;
            NavalVolleyRequest received = default;

            Action<NavalVolleyRequest> handler = req =>
            {
                callbackCount++;
                received = req;
            };

            NavalArcherVolleyBus.OnVolleyRequested += handler;
            try
            {
                var origin = new Vector2(8.5f, 0.1f);
                var target = new Vector2(17.5f, 0.1f);
                NavalArcherVolleyBus.RequestVolley(origin, true, target, 5);

                Assert.AreEqual(1, callbackCount, "OnVolleyRequested must invoke listener once.");
                Assert.AreEqual(beforeCount + 1, NavalArcherVolleyBus.TotalVolleysRequested, "TotalVolleysRequested must increment.");
                Assert.AreEqual(origin.x, received.Origin.x, 0.0001f);
                Assert.AreEqual(target.x, received.TargetGroundPos.x, 0.0001f);
                Assert.IsTrue(received.FacingRight);
                Assert.AreEqual(5, received.ArrowsPerShip);
            }
            finally
            {
                NavalArcherVolleyBus.OnVolleyRequested -= handler;
            }
        }
    }
}
