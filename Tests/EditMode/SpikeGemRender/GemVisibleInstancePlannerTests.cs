using System.Collections.Generic;
using NUnit.Framework;
using StealEveryGem.World.SpikeGemRender;
using UnityEngine;

namespace StealEveryGem.Tests.EditMode.SpikeGemRender
{
    public sealed class GemVisibleInstancePlannerTests
    {
        [Test]
        public void PlanChunk_InitialDensityStaysWithinBudgetAndInsideChunk()
        {
            var field = new GemDensityField(GemDensityFieldTests.CreateSmallSettings());
            var chunk = GetCenterChunk(field);
            var settings = GemVisualPlanSettings.CreateDefault();
            settings.MaxInstancesPerChunk = 64;
            var output = new List<GemInstanceTransform>();

            var count = GemVisibleInstancePlanner.PlanChunk(field, chunk, settings, 1, output);
            var bounds = field.GetChunkWorldBounds(chunk.Coord);

            Assert.That(count, Is.EqualTo(output.Count));
            Assert.That(count, Is.LessThanOrEqualTo(settings.MaxInstancesPerChunk));
            Assert.That(count, Is.GreaterThan(32));
            for (var i = 0; i < output.Count; i++)
            {
                var position = output[i].Position;
                Assert.That(position.x, Is.GreaterThanOrEqualTo(bounds.min.x - 0.01f));
                Assert.That(position.x, Is.LessThanOrEqualTo(bounds.max.x + 0.01f));
                Assert.That(position.z, Is.GreaterThanOrEqualTo(bounds.min.z - 0.01f));
                Assert.That(position.z, Is.LessThanOrEqualTo(bounds.max.z + 0.01f));
                Assert.That(output[i].LayerIndex, Is.InRange(0, field.Settings.LayerCount - 1));
            }
        }

        [Test]
        public void PlanChunk_UnevenBudgetIsDistributedWithoutExceedingCap()
        {
            var field = new GemDensityField(GemDensityFieldTests.CreateSmallSettings());
            var chunk = GetCenterChunk(field);
            var settings = GemVisualPlanSettings.CreateDefault();
            settings.MaxInstancesPerChunk = 37;
            var output = new List<GemInstanceTransform>();

            GemVisibleInstancePlanner.PlanChunk(field, chunk, settings, 1, output);

            Assert.That(output.Count, Is.GreaterThan(0));
            Assert.That(output.Count, Is.LessThanOrEqualTo(settings.MaxInstancesPerChunk));
        }

        [Test]
        public void PlanChunk_IsDeterministicForSameDensityState()
        {
            var field = new GemDensityField(GemDensityFieldTests.CreateSmallSettings());
            var chunk = GetCenterChunk(field);
            var settings = GemVisualPlanSettings.CreateDefault();
            var first = new List<GemInstanceTransform>();
            var second = new List<GemInstanceTransform>();

            GemVisibleInstancePlanner.PlanChunk(field, chunk, settings, 1, first);
            GemVisibleInstancePlanner.PlanChunk(field, chunk, settings, 1, second);

            Assert.That(first.Count, Is.EqualTo(second.Count));
            for (var i = 0; i < first.Count; i++)
            {
                Assert.That(first[i].Position, Is.EqualTo(second[i].Position));
                Assert.That(first[i].Rotation, Is.EqualTo(second[i].Rotation));
                Assert.That(first[i].Scale, Is.EqualTo(second[i].Scale));
                Assert.That(first[i].LayerIndex, Is.EqualTo(second[i].LayerIndex));
                Assert.That(first[i].SlotIndex, Is.EqualTo(second[i].SlotIndex));
            }
        }

        [Test]
        public void PlanChunk_LodStrideReducesVisibleInstanceCount()
        {
            var field = new GemDensityField(GemDensityFieldTests.CreateSmallSettings());
            var chunk = GetCenterChunk(field);
            var settings = GemVisualPlanSettings.CreateDefault();
            var near = new List<GemInstanceTransform>();
            var far = new List<GemInstanceTransform>();

            GemVisibleInstancePlanner.PlanChunk(field, chunk, settings, 1, near);
            GemVisibleInstancePlanner.PlanChunk(field, chunk, settings, 2, far);

            Assert.That(far.Count, Is.LessThan(near.Count));
            Assert.That(far.Count, Is.GreaterThan(near.Count / 3));
        }

        [Test]
        public void PlanChunk_HoardScaleKeepsRenderableInstancesBounded()
        {
            var field = new GemDensityField(GemDensityFieldSettings.CreateStressTestHoard());
            var chunk = GetCenterChunk(field);
            var settings = GemVisualPlanSettings.CreateDefault();
            var output = new List<GemInstanceTransform>();

            GemVisibleInstancePlanner.PlanChunk(field, chunk, settings, 1, output);

            Assert.That(field.InitialCount, Is.EqualTo(100000000L));
            Assert.That(output.Count, Is.LessThanOrEqualTo(settings.MaxInstancesPerChunk));
        }

        [Test]
        public void PlanChunk_ExcavationPermanentlyLowersVisibleDensity()
        {
            var field = new GemDensityField(GemDensityFieldTests.CreateSmallSettings());
            var chunk = GetCenterChunk(field);
            var settings = GemVisualPlanSettings.CreateDefault();
            var before = new List<GemInstanceTransform>();
            var after = new List<GemInstanceTransform>();

            GemVisibleInstancePlanner.PlanChunk(field, chunk, settings, 1, before);
            field.ExcavateCircle(Vector3.zero, 4f, 10000);
            GemVisibleInstancePlanner.PlanChunk(field, chunk, settings, 1, after);

            Assert.That(after.Count, Is.LessThan(before.Count));
        }

        [Test]
        public void PlanChunk_SurvivingSlotsKeepStableHorizontalPositions()
        {
            var field = new GemDensityField(GemDensityFieldTests.CreateSmallSettings());
            var chunk = GetCenterChunk(field);
            var settings = GemVisualPlanSettings.CreateDefault();
            var before = new List<GemInstanceTransform>();
            var after = new List<GemInstanceTransform>();

            GemVisibleInstancePlanner.PlanChunk(field, chunk, settings, 1, before);
            field.ExcavateCircle(Vector3.zero, 2.5f, 180);
            GemVisibleInstancePlanner.PlanChunk(field, chunk, settings, 1, after);

            var beforeByKey = new Dictionary<long, GemInstanceTransform>();
            for (var i = 0; i < before.Count; i++)
            {
                beforeByKey[MakeKey(before[i])] = before[i];
            }

            var comparisons = 0;
            for (var i = 0; i < after.Count; i++)
            {
                if (!beforeByKey.TryGetValue(MakeKey(after[i]), out var survivor))
                {
                    continue;
                }

                Assert.That(after[i].Position.x, Is.EqualTo(survivor.Position.x), "X positions must not reshuffle as neighboring slots deplete.");
                Assert.That(after[i].Position.z, Is.EqualTo(survivor.Position.z), "Z positions must not reshuffle as neighboring slots deplete.");
                comparisons++;
            }

            Assert.That(comparisons, Is.GreaterThan(3));
        }

        private static GemDensityChunk GetCenterChunk(GemDensityField field)
        {
            Assert.That(field.TryGetCellAtWorld(Vector2.zero, out var coord, out _), Is.True);
            Assert.That(field.TryGetChunk(coord, out var chunk), Is.True);
            return chunk;
        }

        private static long MakeKey(GemInstanceTransform instance)
        {
            return instance.CellIndex * 4096L + instance.SlotIndex;
        }
    }
}
