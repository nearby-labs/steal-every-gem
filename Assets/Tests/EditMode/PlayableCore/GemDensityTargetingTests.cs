using NUnit.Framework;
using StealEveryGem.World.SpikeGemRender;
using UnityEngine;

namespace StealEveryGem.Tests.PlayableCore
{
    public sealed class GemDensityTargetingTests
    {
        [Test]
        public void AvailabilityQuery_DistinguishesDepositFromEmptyEdge()
        {
            var field = new GemDensityField(GemDensityFieldSettings.CreateVaultSpike());
            Vector2 center = field.Settings.Center;

            Assert.IsTrue(field.HasAvailableGemsInCircle(new Vector3(center.x, 0f, center.y), 2f));
            Assert.IsFalse(field.HasAvailableGemsInCircle(new Vector3(center.x + field.Settings.SpanX + 10f, 0f, center.y), 2f));
        }

        [Test]
        public void AvailabilityQuery_BecomesFalseAfterDepositIsExcavated()
        {
            var field = new GemDensityField(GemDensityFieldSettings.CreateVaultSpike());
            Vector2 center = field.Settings.Center;
            var target = new Vector3(center.x, 0f, center.y);

            Assert.IsTrue(field.HasAvailableGemsInCircle(target, 2f));
            GemExcavationResult result = field.ExcavateCircle(target, 100f, field.InitialCount);

            Assert.AreEqual(field.InitialCount, result.RemovedCount);
            Assert.AreEqual(0L, field.RemainingCount);
            Assert.IsFalse(field.HasAvailableGemsInCircle(target, 2f));
        }
    }
}
