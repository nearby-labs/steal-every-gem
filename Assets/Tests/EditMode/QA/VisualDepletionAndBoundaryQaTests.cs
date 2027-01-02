#nullable enable

using System;
using System.Collections.Generic;
using NUnit.Framework;
using StealEveryGem.World.SpikeGemRender;
using UnityEngine;

namespace StealEveryGem.Tests.QA
{
    public sealed class VisualDepletionAndBoundaryQaTests
    {
        [Test]
        public void ExactVisualDepletion_RepeatedExcavationsConserveTotalsAndLayerOrdinalsToZero()
        {
            GemDensityFieldSettings settings = CreateVerticalSliceFieldSettings();
            var field = new GemDensityField(settings);
            long[] initialLayers = field.GetInitialLayerTotals();
            var cumulativeRemovedByLayer = new long[settings.LayerCount];
            long cumulativeRemoved = 0L;

            Vector3[] probePoints =
            {
                new Vector3(0f, 0f, 0f),
                new Vector3(settings.OriginX + settings.ChunkSize, 0f, settings.OriginZ + settings.ChunkSize),
                new Vector3(-3.5f, 0f, 2.2f),
                new Vector3(4.1f, 0f, -1.9f),
                new Vector3(settings.Center.x, 0f, settings.Center.y),
            };

            for (int i = 0; i < probePoints.Length; i++)
            {
                GemExcavationResult step = field.ExcavateCircle(probePoints[i], 2.1f, 45_000L);
                cumulativeRemoved += step.RemovedCount;
                for (int layer = 0; layer < settings.LayerCount; layer++)
                {
                    cumulativeRemovedByLayer[layer] += step.RemovedByLayer[layer];
                }

                Assert.AreEqual(field.InitialCount - cumulativeRemoved, field.RemainingCount);
                Assert.AreEqual(step.RemainingCount, field.RemainingCount);
                CollectionAssert.IsEmpty(GemDensityFieldValidation.Validate(field));
            }

            // Finish excavating the entire field.
            GemExcavationResult sweep = field.ExcavateCircle(new Vector3(settings.Center.x, 0f, settings.Center.y), 100f, field.InitialCount);
            cumulativeRemoved += sweep.RemovedCount;
            for (int layer = 0; layer < settings.LayerCount; layer++)
            {
                cumulativeRemovedByLayer[layer] += sweep.RemovedByLayer[layer];
            }

            Assert.AreEqual(field.InitialCount, cumulativeRemoved);
            Assert.AreEqual(0L, field.RemainingCount);
            CollectionAssert.AreEqual(initialLayers, cumulativeRemovedByLayer);
            CollectionAssert.AreEqual(new long[settings.LayerCount], field.GetRemainingLayerTotals());
            Assert.IsFalse(field.HasAvailableGemsInCircle(Vector3.zero, 100f));

            // Every chunk must plan 0 visible instances once depleted.
            GemVisualPlanSettings visualSettings = GemVisualPlanSettings.CreateDefault();
            var instances = new List<GemInstanceTransform>();
            foreach (GemDensityChunk chunk in field.Chunks)
            {
                instances.Clear();
                int planned = GemVisibleInstancePlanner.PlanChunk(field, chunk, visualSettings, 1, instances);
                Assert.AreEqual(0, planned, $"Depleted chunk {chunk.Coord} must emit 0 visible instances.");
                Assert.AreEqual(0, instances.Count);
            }
        }

        [Test]
        public void VisibleInstancePlanner_DepletionRemovesSlotsMonotonicallyWithoutReshufflingSurvivors()
        {
            GemDensityFieldSettings settings = CreateVerticalSliceFieldSettings();
            var field = new GemDensityField(settings);
            GemVisualPlanSettings visualSettings = GemVisualPlanSettings.CreateDefault();
            visualSettings.MaxInstancesPerChunk = 256;

            var centerCoord = new GemChunkCoord(settings.ChunksX / 2, settings.ChunksZ / 2);
            Assert.IsTrue(field.TryGetChunk(centerCoord, out GemDensityChunk centerChunk));

            var previousSlots = new HashSet<int>(PlanSlotIndices(field, centerChunk, visualSettings));
            Assert.Greater(previousSlots.Count, 0);

            Vector2 chunkCenter = field.GetCellWorldCenter(centerCoord, (settings.CellsPerChunk * settings.CellsPerChunk) / 2);
            var target = new Vector3(chunkCenter.x, 0f, chunkCenter.y);

            for (int pass = 0; pass < 12; pass++)
            {
                field.ExcavateCircle(target, 2.6f, 25_000L);
                var currentSlots = new HashSet<int>(PlanSlotIndices(field, centerChunk, visualSettings));

                Assert.IsTrue(
                    currentSlots.IsSubsetOf(previousSlots),
                    $"Pass {pass}: depletion must only remove existing stable slots without spawning/reshuffling new slot indices.");
                Assert.LessOrEqual(currentSlots.Count, previousSlots.Count);
                previousSlots = currentSlots;
            }
        }

        [Test]
        public void SnapshotRoundTrip_ProducesIdenticalVisibleInstancePlans()
        {
            GemDensityFieldSettings settings = CreateVerticalSliceFieldSettings();
            var original = new GemDensityField(settings);
            original.ExcavateCircle(new Vector3(1.1f, 0f, -0.7f), 1.8f, 65_432L);
            original.ExcavateCircle(new Vector3(-2.3f, 0f, 1.4f), 1.3f, 19_876L);
            long[] snapshot = original.CreateRemainingCountSnapshot();

            var restored = new GemDensityField(settings);
            restored.RestoreRemainingCounts(snapshot);

            Assert.AreEqual(original.RemainingCount, restored.RemainingCount);
            CollectionAssert.AreEqual(original.GetRemainingLayerTotals(), restored.GetRemainingLayerTotals());

            GemVisualPlanSettings visualSettings = GemVisualPlanSettings.CreateDefault();
            var a = new List<GemInstanceTransform>();
            var b = new List<GemInstanceTransform>();
            foreach (GemChunkCoord coord in original.GetChunkCoordsSorted())
            {
                a.Clear();
                b.Clear();
                original.TryGetChunk(coord, out GemDensityChunk chunkA);
                restored.TryGetChunk(coord, out GemDensityChunk chunkB);
                GemVisibleInstancePlanner.PlanChunk(original, chunkA, visualSettings, 1, a);
                GemVisibleInstancePlanner.PlanChunk(restored, chunkB, visualSettings, 1, b);
                Assert.AreEqual(a.Count, b.Count, $"Chunk {coord} instance count diverged after restore.");
                for (int i = 0; i < a.Count; i++)
                {
                    Assert.AreEqual(a[i].SlotIndex, b[i].SlotIndex);
                    Assert.AreEqual(a[i].LayerIndex, b[i].LayerIndex);
                    Assert.AreEqual(a[i].CellIndex, b[i].CellIndex);
                }
            }
        }

        [Test]
        public void BoundaryPositions_EdgeSeamsOutOfBoundsAndNonFiniteInputsHandledSafely()
        {
            GemDensityFieldSettings settings = CreateVerticalSliceFieldSettings();
            var field = new GemDensityField(settings);
            long initial = field.RemainingCount;

            // Grid boundary queries for TryGetCellAtWorld.
            Assert.IsFalse(field.TryGetCellAtWorld(new Vector2(settings.OriginX - 0.001f, settings.Center.y), out _, out _));
            Assert.IsFalse(field.TryGetCellAtWorld(new Vector2(settings.Center.x, settings.OriginZ - 0.001f), out _, out _));
            Assert.IsFalse(field.TryGetCellAtWorld(new Vector2(settings.OriginX + settings.SpanX + 0.001f, settings.Center.y), out _, out _));
            Assert.IsFalse(field.TryGetCellAtWorld(new Vector2(settings.Center.x, settings.OriginZ + settings.SpanZ + 0.001f), out _, out _));

            Assert.IsTrue(field.TryGetCellAtWorld(new Vector2(settings.OriginX, settings.OriginZ), out GemChunkCoord minCoord, out int minLocal));
            Assert.AreEqual(new GemChunkCoord(0, 0), minCoord);
            Assert.AreEqual(0, minLocal);

            Assert.IsTrue(field.TryGetCellAtWorld(
                new Vector2(settings.OriginX + settings.SpanX - 0.001f, settings.OriginZ + settings.SpanZ - 0.001f),
                out GemChunkCoord maxCoord,
                out _));
            Assert.AreEqual(new GemChunkCoord(settings.ChunksX - 1, settings.ChunksZ - 1), maxCoord);

            // Far out-of-bounds queries must safely report no gems and remove 0 without throwing.
            Vector3[] outsidePositions =
            {
                new Vector3(settings.OriginX - 50f, 0f, settings.Center.y),
                new Vector3(settings.OriginX + settings.SpanX + 50f, 0f, settings.Center.y),
                new Vector3(settings.Center.x, 0f, settings.OriginZ - 50f),
                new Vector3(settings.Center.x, 0f, settings.OriginZ + settings.SpanZ + 50f),
                new Vector3(1_000_000f, 0f, -1_000_000f),
            };

            foreach (Vector3 pos in outsidePositions)
            {
                Assert.IsFalse(field.HasAvailableGemsInCircle(pos, 1.5f));
                GemExcavationResult empty = field.ExcavateCircle(pos, 1.5f, 1_000L);
                Assert.AreEqual(0L, empty.RemovedCount);
                Assert.AreEqual(initial, field.RemainingCount);
            }

            // Exact chunk seam excavation must split cleanly across neighboring chunks and conserve total.
            var seamPoint = new Vector3(settings.OriginX + settings.ChunkSize * 2f, 0f, settings.OriginZ + settings.ChunkSize);
            GemExcavationResult seamResult = field.ExcavateCircle(seamPoint, 1.5f, 10_000L);
            Assert.Greater(seamResult.Chunks.Length, 1, "Seam excavation should touch multiple chunks.");
            long sumAcrossChunks = 0L;
            for (int i = 0; i < seamResult.Chunks.Length; i++)
            {
                sumAcrossChunks += seamResult.Chunks[i].RemovedCount;
            }

            Assert.AreEqual(seamResult.RemovedCount, sumAcrossChunks);
            CollectionAssert.IsEmpty(GemDensityFieldValidation.Validate(field));

            // Zero requested count is a no-op; negative / zero / non-finite arguments throw.
            GemExcavationResult zeroReq = field.ExcavateCircle(Vector3.zero, 1.5f, 0L);
            Assert.AreEqual(0L, zeroReq.RemovedCount);

            Assert.Throws<ArgumentOutOfRangeException>(() => field.ExcavateCircle(Vector3.zero, 1.5f, -1L));
            Assert.Throws<ArgumentOutOfRangeException>(() => field.ExcavateCircle(Vector3.zero, 0f, 10L));
            Assert.Throws<ArgumentOutOfRangeException>(() => field.ExcavateCircle(Vector3.zero, -1f, 10L));
            Assert.Throws<ArgumentOutOfRangeException>(() => field.ExcavateCircle(Vector3.zero, float.NaN, 10L));
            Assert.Throws<ArgumentOutOfRangeException>(() => field.ExcavateCircle(Vector3.zero, float.PositiveInfinity, 10L));
            Assert.Throws<ArgumentOutOfRangeException>(() => field.ExcavateCircle(new Vector3(float.NaN, 0f, 0f), 1f, 10L));
            Assert.Throws<ArgumentOutOfRangeException>(() => field.ExcavateCircle(new Vector3(0f, 0f, float.NegativeInfinity), 1f, 10L));
            Assert.Throws<ArgumentOutOfRangeException>(() => field.HasAvailableGemsInCircle(Vector3.zero, 0f));
            Assert.Throws<ArgumentOutOfRangeException>(() => field.HasAvailableGemsInCircle(Vector3.zero, float.NaN));
            Assert.Throws<ArgumentOutOfRangeException>(() => field.HasAvailableGemsInCircle(Vector3.zero, float.PositiveInfinity));
            Assert.Throws<ArgumentOutOfRangeException>(() => field.HasAvailableGemsInCircle(new Vector3(float.PositiveInfinity, 0f, 0f), 1f));
        }

        [Test]
        public void InstanceBatchBuilder_SplitsBatchesAtDrawCapAndValidatesIndirectArgs()
        {
            GemDensityFieldSettings settings = CreateVerticalSliceFieldSettings();
            var field = new GemDensityField(settings);
            GemVisualPlanSettings visualSettings = GemVisualPlanSettings.CreateDefault();
            visualSettings.MaxInstancesPerChunk = 256;

            var instances = new List<GemInstanceTransform>();
            foreach (GemDensityChunk chunk in field.Chunks)
            {
                GemVisibleInstancePlanner.PlanChunk(field, chunk, visualSettings, 1, instances);
            }

            Assert.Greater(instances.Count, 200);
            GemLayerVisual[] visuals = GemLayerVisual.CreateVaultDefaults();
            List<GemInstanceBatch> batches = GemInstanceBatchBuilder.Build(instances, visuals, maxInstancesPerDraw: 128);

            int totalPacked = 0;
            int previousLayer = -1;
            foreach (GemInstanceBatch batch in batches)
            {
                Assert.LessOrEqual(batch.Count, 128);
                Assert.GreaterOrEqual(batch.LayerIndex, previousLayer, "Batches must be sorted by layer index.");
                previousLayer = batch.LayerIndex;
                totalPacked += batch.Count;
            }

            Assert.AreEqual(instances.Count, totalPacked);

            // Empty instances -> empty batch list.
            Assert.AreEqual(0, GemInstanceBatchBuilder.Build(Array.Empty<GemInstanceTransform>(), visuals).Count);

            // Indirect args validation.
            uint[] args = GemInstanceBatchBuilder.CreateIndirectArgs(36u, 512);
            Assert.AreEqual(GemInstanceBatchBuilder.IndirectArgsCount, args.Length);
            Assert.AreEqual(36u, args[0]);
            Assert.AreEqual(512u, args[1]);
            Assert.Throws<ArgumentOutOfRangeException>(() => GemInstanceBatchBuilder.CreateIndirectArgs(0u, 10));
            Assert.Throws<ArgumentOutOfRangeException>(() => GemInstanceBatchBuilder.CreateIndirectArgs(36u, -1));
        }

        private static List<int> PlanSlotIndices(GemDensityField field, GemDensityChunk chunk, GemVisualPlanSettings visualSettings)
        {
            var instances = new List<GemInstanceTransform>();
            GemVisibleInstancePlanner.PlanChunk(field, chunk, visualSettings, 1, instances);
            var indices = new List<int>(instances.Count);
            for (int i = 0; i < instances.Count; i++)
            {
                indices.Add(instances[i].SlotIndex);
            }

            return indices;
        }

        private static GemDensityFieldSettings CreateVerticalSliceFieldSettings()
        {
            GemDensityFieldSettings density = GemDensityFieldSettings.CreateVaultSpike();
            density.ChunksX = 4;
            density.ChunksZ = 3;
            density.CellsPerChunk = 8;
            density.ChunkSize = 3.6f;
            density.ChamberRadius = 5.65f;
            density.ChamberRadiusXScale = 1.42f;
            density.ChamberRadiusZScale = 0.92f;
            density.LayerCount = 5;
            density.TotalVirtualGems = 1_000_000L;
            return density;
        }
    }
}
