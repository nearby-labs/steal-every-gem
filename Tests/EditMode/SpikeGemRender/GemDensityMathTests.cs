using NUnit.Framework;
using StealEveryGem.World.SpikeGemRender;
using UnityEngine;

namespace StealEveryGem.Tests.EditMode.SpikeGemRender
{
    public sealed class GemDensityMathTests
    {
        [Test]
        public void AllocateExactCounts_PreservesExactTotalAndPositiveWeights()
        {
            var weights = new[] { 0.2f, 1f, 3f, 0f, 2f };
            var allocated = GemDensityMath.AllocateExactCounts(weights, 101);

            Assert.That(allocated, Has.Length.EqualTo(weights.Length));
            Assert.That(Sum(allocated), Is.EqualTo(101));
            Assert.That(allocated[3], Is.EqualTo(0));
            for (var i = 0; i < allocated.Length; i++)
            {
                Assert.That(allocated[i], Is.GreaterThanOrEqualTo(0));
            }
        }

        [Test]
        public void AllocateExactCounts_IsDeterministic()
        {
            var weights = new[] { 0.7f, 0.7f, 0.7f, 2.1f, 0.01f, 5f };
            var first = GemDensityMath.AllocateExactCounts(weights, 977);
            var second = GemDensityMath.AllocateExactCounts(weights, 977);
            CollectionAssert.AreEqual(first, second);
        }

        [Test]
        public void DistributeProportionalWithCaps_PreservesTotalWithoutExceedingCaps()
        {
            var weights = new double[] { 1d, 1d, 1d };
            var caps = new long[] { 2, 10, 3 };
            var allocations = GemDensityMath.DistributeProportionalWithCaps(weights, caps, 8);

            Assert.That(Sum(allocations), Is.EqualTo(8));
            for (var i = 0; i < allocations.Length; i++)
            {
                Assert.That(allocations[i], Is.LessThanOrEqualTo(caps[i]));
                Assert.That(allocations[i], Is.GreaterThanOrEqualTo(0));
            }
        }

        [Test]
        public void DistributeProportionalWithCaps_ClampsToAvailableCapacity()
        {
            var weights = new double[] { 1d, 4d };
            var caps = new long[] { 3, 7 };
            var allocations = GemDensityMath.DistributeProportionalWithCaps(weights, caps, 1000);

            Assert.That(Sum(allocations), Is.EqualTo(10));
            CollectionAssert.AreEqual(caps, allocations);
        }

        [Test]
        public void CircleCellOverlap01_IsZeroOutsideOneWhenContainedAndMonotonic()
        {
            var center = Vector2.zero;
            var cellCenter = Vector2.zero;
            Assert.That(GemDensityMath.CircleCellOverlap01(center, 4f, cellCenter, 0.5f), Is.EqualTo(1f));
            Assert.That(GemDensityMath.CircleCellOverlap01(center, 0.5f, new Vector2(20f, 0f), 0.5f), Is.EqualTo(0f));

            var near = GemDensityMath.CircleCellOverlap01(center, 2f, new Vector2(1.1f, 0f), 0.5f);
            var far = GemDensityMath.CircleCellOverlap01(center, 2f, new Vector2(1.8f, 0f), 0.5f);
            Assert.That(near, Is.GreaterThan(far));
        }

        [Test]
        public void CalculateVisibleLayerIndex_MovesDeeperAsDepletionIncreases()
        {
            var layerCount = 5;
            var surface = GemDensityMath.CalculateVisibleLayerIndex(0.2f, 0f, layerCount, 0.3f);
            var middle = GemDensityMath.CalculateVisibleLayerIndex(0.2f, 0.35f, layerCount, 0.3f);
            var deep = GemDensityMath.CalculateVisibleLayerIndex(0.2f, 0.95f, layerCount, 0.3f);

            Assert.That(surface, Is.EqualTo(0));
            Assert.That(middle, Is.GreaterThan(surface));
            Assert.That(deep, Is.GreaterThanOrEqualTo(middle));
            Assert.That(deep, Is.LessThan(layerCount));
        }

        [Test]
        public void CountExactLayerOrdinals_UsesCanonicalDepthBoundaries()
        {
            var counts = new long[5];
            GemDensityMath.CountExactLayerOrdinals(100, 0, 25, 0f, 5, 0.25f, counts);
            CollectionAssert.AreEqual(new long[] { 25, 0, 0, 0, 0 }, counts);

            GemDensityMath.CountExactLayerOrdinals(100, 25, 50, 0f, 5, 0.25f, counts);
            CollectionAssert.AreEqual(new long[] { 0, 25, 0, 0, 0 }, counts);
        }

        [Test]
        public void CountExactLayerOrdinals_ConservesEveryOrdinalAcrossLayerCoordinates()
        {
            var coordinates = new[] { 0f, 0.37f, 1.41f, 3.83f };
            var counts = new long[5];
            for (var coordinateIndex = 0; coordinateIndex < coordinates.Length; coordinateIndex++)
            {
                for (var start = 0; start < 997; start += 137)
                {
                    var end = start + 211 <= 997 ? start + 211 : 997;
                    GemDensityMath.CountExactLayerOrdinals(997, start, end, coordinates[coordinateIndex], 5, 0.24f, counts);
                    Assert.That(Sum(counts), Is.EqualTo(end - start), $"Layer ordinal accounting must conserve coordinate {coordinates[coordinateIndex]}.");
                }
            }
        }

        private static long Sum(long[] values)
        {
            var sum = 0L;
            for (var i = 0; i < values.Length; i++)
            {
                sum += values[i];
            }

            return sum;
        }
    }
}
