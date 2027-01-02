#nullable enable

using System;
using System.Collections.Generic;
using System.Diagnostics;
using NUnit.Framework;
using StealEveryGem.World.SpikeGemRender;
using UnityEngine;

namespace StealEveryGem.Tests.QA
{
    /// <summary>
    /// GPU-free deterministic CPU performance and instance-budget measurements for gem-density
    /// generation, excavation, visible-instance planning, and draw-batch packing.
    /// </summary>
    public sealed class GemDensityPerformanceQaTests
    {
        [Test]
        public void Perf_VerticalSliceVault1M_GenerationExcavationAndBatchRebuildStayWithinCpuBudget()
        {
            GemDensityFieldSettings settings = CreateVerticalSliceFieldSettings();
            GemVisualPlanSettings visualSettings = GemVisualPlanSettings.CreateDefault();
            visualSettings.MaxInstancesPerChunk = 256;
            GemLayerVisual[] visuals = GemLayerVisual.CreateVaultDefaults();

            var sw = Stopwatch.StartNew();
            var field = new GemDensityField(settings);
            double generateMs = sw.Elapsed.TotalMilliseconds;

            Assert.AreEqual(1_000_000L, field.InitialCount);
            CollectionAssert.IsEmpty(GemDensityFieldValidation.Validate(field));

            // 200 sequential circle excavations across the pit.
            sw.Restart();
            long totalRemoved = 0L;
            for (int i = 0; i < 200; i++)
            {
                float angle = i * 0.37f;
                float radiusFromCenter = (i % 10) * 0.45f;
                var pos = new Vector3(Mathf.Cos(angle) * radiusFromCenter, 0f, Mathf.Sin(angle) * radiusFromCenter * 0.7f);
                GemExcavationResult result = field.ExcavateCircle(pos, 1.35f, 1_500L);
                totalRemoved += result.RemovedCount;
            }

            double excavate200Ms = sw.Elapsed.TotalMilliseconds;
            Assert.Greater(totalRemoved, 0L);
            Assert.AreEqual(field.InitialCount - totalRemoved, field.RemainingCount);

            // Full-field visible-instance planning + GPU-ready matrix batch packing.
            var instances = new List<GemInstanceTransform>(field.ChunkCount * visualSettings.MaxInstancesPerChunk);
            sw.Restart();
            foreach (GemDensityChunk chunk in field.Chunks)
            {
                GemVisibleInstancePlanner.PlanChunk(field, chunk, visualSettings, 1, instances);
            }

            double planAllMs = sw.Elapsed.TotalMilliseconds;

            sw.Restart();
            List<GemInstanceBatch> batches = GemInstanceBatchBuilder.Build(instances, visuals);
            double buildBatchesMs = sw.Elapsed.TotalMilliseconds;

            int maxAllowedInstances = field.ChunkCount * visualSettings.MaxInstancesPerChunk;
            Assert.LessOrEqual(instances.Count, maxAllowedInstances);
            Assert.Greater(batches.Count, 0);
            Assert.LessOrEqual(batches.Count, settings.LayerCount * 4);

            // Generous CI-safe CPU ceilings to catch severe algorithmic regressions without flaking.
            Assert.Less(generateMs, 2_000d, $"1M VerticalSlice generation took {generateMs:F2} ms.");
            Assert.Less(excavate200Ms, 2_000d, $"200 circle excavations took {excavate200Ms:F2} ms.");
            Assert.Less(planAllMs, 2_000d, $"Full-field instance planning took {planAllMs:F2} ms.");
            Assert.Less(buildBatchesMs, 2_000d, $"Batch matrix packing took {buildBatchesMs:F2} ms.");

            TestContext.Progress.WriteLine(
                $"[QA-PERF] VerticalSlice 1M (4x3 chunks): generate={generateMs:F2}ms, 200xExcavate={excavate200Ms:F2}ms, " +
                $"planAll={planAllMs:F2}ms ({instances.Count} instances), buildBatches={buildBatchesMs:F2}ms ({batches.Count} batches)");
        }

        [Test]
        public void Perf_StressTestHoard100M_GenerationExcavationAndLodPlanningStayBounded()
        {
            GemDensityFieldSettings settings = GemDensityFieldSettings.CreateStressTestHoard();
            GemVisualPlanSettings visualSettings = GemVisualPlanSettings.CreateDefault();
            visualSettings.MaxInstancesPerChunk = 256;
            GemLayerVisual[] visuals = GemLayerVisual.CreateFullDefaults();

            var sw = Stopwatch.StartNew();
            var field = new GemDensityField(settings);
            double generateMs = sw.Elapsed.TotalMilliseconds;

            Assert.AreEqual(100_000_000L, field.InitialCount);
            CollectionAssert.IsEmpty(GemDensityFieldValidation.Validate(field));

            // 50 large-radius excavations against 100M hoard (16x16 chunks, 16,384 cells).
            sw.Restart();
            long removed = 0L;
            for (int i = 0; i < 50; i++)
            {
                float angle = i * 0.61f;
                float dist = (i % 8) * 6.5f;
                var pos = new Vector3(Mathf.Cos(angle) * dist, 0f, Mathf.Sin(angle) * dist);
                removed += field.ExcavateCircle(pos, 5.5f, 50_000L).RemovedCount;
            }

            double excavate50Ms = sw.Elapsed.TotalMilliseconds;
            Assert.AreEqual(field.InitialCount - removed, field.RemainingCount);

            // Verify LOD strides reduce instance count monotonically and stay fast.
            int lod1Count = PlanFullField(field, visualSettings, 1, out double lod1Ms);
            int lod2Count = PlanFullField(field, visualSettings, 2, out double lod2Ms);
            int lod4Count = PlanFullField(field, visualSettings, 4, out double lod4Ms);

            Assert.Greater(lod1Count, 0);
            Assert.LessOrEqual(lod1Count, field.ChunkCount * visualSettings.MaxInstancesPerChunk);
            Assert.Less(lod2Count, lod1Count);
            Assert.Less(lod4Count, lod2Count);

            // Pack LOD4 instances to verify 15-layer batching on Hoard scale.
            var lod4Instances = new List<GemInstanceTransform>(lod4Count);
            foreach (GemDensityChunk chunk in field.Chunks)
            {
                GemVisibleInstancePlanner.PlanChunk(field, chunk, visualSettings, 4, lod4Instances);
            }

            sw.Restart();
            List<GemInstanceBatch> batches = GemInstanceBatchBuilder.Build(lod4Instances, visuals);
            double packMs = sw.Elapsed.TotalMilliseconds;
            Assert.Greater(batches.Count, 0);

            Assert.Less(generateMs, 5_000d, $"100M Hoard generation took {generateMs:F2} ms.");
            Assert.Less(excavate50Ms, 5_000d, $"50 Hoard excavations took {excavate50Ms:F2} ms.");
            Assert.Less(lod1Ms, 5_000d, $"100M Hoard LOD1 planning took {lod1Ms:F2} ms.");

            TestContext.Progress.WriteLine(
                $"[QA-PERF] Hoard 100M (16x16 chunks): generate={generateMs:F2}ms, 50xExcavate={excavate50Ms:F2}ms, " +
                $"LOD1={lod1Ms:F2}ms ({lod1Count} inst), LOD2={lod2Ms:F2}ms ({lod2Count} inst), " +
                $"LOD4={lod4Ms:F2}ms ({lod4Count} inst), packLOD4={packMs:F2}ms ({batches.Count} batches)");
        }

        private static int PlanFullField(GemDensityField field, GemVisualPlanSettings visualSettings, int lodStride, out double elapsedMs)
        {
            var buffer = new List<GemInstanceTransform>(field.ChunkCount * visualSettings.MaxInstancesPerChunk / lodStride);
            var sw = Stopwatch.StartNew();
            foreach (GemDensityChunk chunk in field.Chunks)
            {
                GemVisibleInstancePlanner.PlanChunk(field, chunk, visualSettings, lodStride, buffer);
            }

            elapsedMs = sw.Elapsed.TotalMilliseconds;
            return buffer.Count;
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
