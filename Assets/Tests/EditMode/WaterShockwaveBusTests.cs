using System;
using EpochOfWar.Core;
using NUnit.Framework;
using UnityEngine;

namespace EpochOfWar.Tests.EditMode
{
    [TestFixture]
    public sealed class WaterShockwaveBusTests
    {
        [Test]
        public void RingBufferWrapsAtEightSlots()
        {
            WaterShockwaveBus.Reset();
            Assert.AreEqual(8, WaterShockwaveBus.MaxShockwaves, "Shockwave ring buffer must have 8 slots.");

            for (var i = 1; i <= 10; i++)
            {
                WaterShockwaveBus.EmitShockwave(i, 6f, 1f, i);
            }

            Assert.AreEqual(8, WaterShockwaveBus.ActiveSlotCount, "Only 8 slots may be active at once.");

            var snapshot = WaterShockwaveBus.GetShockwavesSnapshot();
            Assert.IsNotNull(snapshot, "GetShockwavesSnapshot() returned null.");
            Assert.AreEqual(8, snapshot.Length, "Shockwave snapshot must always contain 8 slots.");

            Assert.AreEqual(9f, snapshot[0].x, 0.0001f, "Wave 9 must overwrite slot 0.");
            Assert.AreEqual(10f, snapshot[1].x, 0.0001f, "Wave 10 must overwrite slot 1.");
        }

        [Test]
        public void HeavyImpactEventBroadcastsTraumaAndDirection()
        {
            float receivedTrauma = -1f;
            var receivedDirection = Vector2.zero;
            var callbackCount = 0;

            Action<float, Vector2> handler = (trauma, direction) =>
            {
                receivedTrauma = trauma;
                receivedDirection = direction;
                callbackCount++;
            };

            WaterShockwaveBus.OnHeavyImpact += handler;
            try
            {
                WaterShockwaveBus.RaiseHeavyImpact(0.75f, Vector2.down);

                Assert.AreEqual(1, callbackCount, "OnHeavyImpact must broadcast exactly once per impact.");
                Assert.AreEqual(0.75f, receivedTrauma, 0.0001f, "Broadcast trauma must match the emitted value.");
                Assert.AreEqual(Vector2.down, receivedDirection, "Broadcast direction must match the emitted value.");
            }
            finally
            {
                WaterShockwaveBus.OnHeavyImpact -= handler;
            }
        }
    }
}
