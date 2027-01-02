#nullable enable

using System;
using System.Collections.Generic;
using System.Diagnostics;
using NUnit.Framework;
using StealEveryGem.PlayableCore;
using StealEveryGem.World.SpikeGemRender;
using UnityEngine;

namespace StealEveryGem.Tests.QA
{
    /// <summary>
    /// GPU-free CPU performance and managed-memory-bound checks for 10M (Strongroom) and
    /// 100M (Hoard) virtual-gem density fields, verifying O(chunks * cells) memory invariance.
    /// </summary>
    public sealed class MultiChamberDensityScalePerformanceQaTests
    {
        [TestCase(ChamberId.Vault, 1_000_000L)]
        [TestCase(ChamberId.Strongroom, 10_000_000L)]
        [TestCase(ChamberId.Hoard, 100_000_000L)]
        public void PerfAndMemory_VerticalSliceChamberFieldsScaleIndependentlyOfVirtualGemCount(ChamberId chamber, long expectedGems)
        {
            GemDensityFieldSettings settings = CreateVerticalSliceChamberSettings(chamber);
            GemVisualPlanSettings visualSettings = GemVisualPlanSettings.CreateDefault();
            visualSettings.MaxInstancesPerChunk = 256;
            GemLayerVisual[] visuals = GemLayerVisual.CreateVaultDefaults();

            long allocBefore = GC.GetAllocatedBytesForCurrentThread();
            var sw = Stopwatch.StartNew();
            var field = new GemDensityField(settings);
            double generateMs = sw.Elapsed.TotalMilliseconds;
            long generateBytes = GC.GetAllocatedBytesForCurrentThread() - allocBefore;

            Assert.AreEqual(expectedGems, field.InitialCount);
            Assert.AreEqual(expectedGems, field.RemainingCount);
            CollectionAssert.IsEmpty(GemDensityFieldValidation.Validate(field));

            // 100 sequential excavations + snapshot round-trip.
            long perExcavation = expectedGems / 500L;
            sw.Restart();
            long removed = 0L;
            for (int i = 0; i < 100; i++)
            {
                float angle = i * 0.43f;
                float dist = (i % 9) * 0.48f;
                var pos = new Vector3(Mathf.Cos(angle) * dist, 0f, Mathf.Sin(angle) * dist * 0.7f);
                removed += field.ExcavateCircle(pos, 1.45f, perExcavation).RemovedCount;
            }

            double excavateMs = sw.Elapsed.TotalMilliseconds;
            Assert.Greater(removed, 0L);
            Assert.AreEqual(expectedGems - removed, field.RemainingCount);

            long[] snapshot = field.CreateRemainingCountSnapshot();
            var restored = new GemDensityField(settings);
            restored.RestoreRemainingCounts(snapshot);
            Assert.AreEqual(field.RemainingCount, restored.RemainingCount);

            // Visible-instance planning + batch packing must stay bounded regardless of 1M vs 10M vs 100M.
            var instances = new List<GemInstanceTransform>(field.ChunkCount * visualSettings.MaxInstancesPerChunk);
            sw.Restart();
            foreach (GemDensityChunk chunk in field.Chunks)
            {
                GemVisibleInstancePlanner.PlanChunk(field, chunk, visualSettings, 1, instances);
            }

            List<GemInstanceBatch> batches = GemInstanceBatchBuilder.Build(instances, visuals);
            double planAndPackMs = sw.Elapsed.TotalMilliseconds;

            Assert.LessOrEqual(instances.Count, field.ChunkCount * visualSettings.MaxInstancesPerChunk);
            Assert.Greater(batches.Count, 0);

            // Memory bound: 4x3x64 = 768 cells must allocate < 4 MiB even at 100M virtual gems (proving no per-gem objects).
            Assert.Less(generateBytes, 4L * 1024L * 1024L, $"{chamber} ({expectedGems:N0} gems) allocated {generateBytes:N0} bytes.");
            Assert.Less(generateMs, 2_000d);
            Assert.Less(excavateMs, 2_000d);
            Assert.Less(planAndPackMs, 2_000d);

            TestContext.Progress.WriteLine(
                $"[QA-SCALE] {chamber} ({expectedGems:N0} gems): gen={generateMs:F2}ms ({generateBytes / 1024.0:F1}KiB), " +
                $"100xExcavate={excavateMs:F2}ms, plan+pack={planAndPackMs:F2}ms ({instances.Count} inst, {batches.Count} batches)");
        }

        [Test]
        public void PerfAndMemory_FullGrid10MStrongroomAnd100MHoardStayWithinCpuAndHeapBounds()
        {
            // 10M Strongroom on 12x12 chunks (9,216 cells).
            GemDensityFieldSettings srSettings = GemDensityFieldSettings.CreateVaultSpike();
            srSettings.ChunksX = 12;
            srSettings.ChunksZ = 12;
            srSettings.ChunkSize = 9f;
            srSettings.ChamberRadius = 48f;
            srSettings.LayerCount = 5;
            srSettings.TotalVirtualGems = 10_000_000L;

            long srAllocBefore = GC.GetAllocatedBytesForCurrentThread();
            var sw = Stopwatch.StartNew();
            var srField = new GemDensityField(srSettings);
            double srGenMs = sw.Elapsed.TotalMilliseconds;
            long srAllocBytes = GC.GetAllocatedBytesForCurrentThread() - srAllocBefore;

            Assert.AreEqual(10_000_000L, srField.InitialCount);
            CollectionAssert.IsEmpty(GemDensityFieldValidation.Validate(srField));
            Assert.Less(srAllocBytes, 16L * 1024L * 1024L, $"10M 12x12 field allocated {srAllocBytes:N0} bytes.");
            Assert.Less(srGenMs, 3_000d);

            // 100M Hoard on 16x16 chunks (16,384 cells).
            GemDensityFieldSettings hoardSettings = GemDensityFieldSettings.CreateStressTestHoard();
            long hoardAllocBefore = GC.GetAllocatedBytesForCurrentThread();
            sw.Restart();
            var hoardField = new GemDensityField(hoardSettings);
            double hoardGenMs = sw.Elapsed.TotalMilliseconds;
            long hoardAllocBytes = GC.GetAllocatedBytesForCurrentThread() - hoardAllocBefore;

            Assert.AreEqual(100_000_000L, hoardField.InitialCount);
            CollectionAssert.IsEmpty(GemDensityFieldValidation.Validate(hoardField));
            Assert.Less(hoardAllocBytes, 32L * 1024L * 1024L, $"100M 16x16 field allocated {hoardAllocBytes:N0} bytes.");
            Assert.Less(hoardGenMs, 5_000d);

            TestContext.Progress.WriteLine(
                $"[QA-FULLGRID] Strongroom10M(12x12)={srGenMs:F2}ms ({srAllocBytes / 1024.0:F1}KiB), " +
                $"Hoard100M(16x16)={hoardGenMs:F2}ms ({hoardAllocBytes / 1024.0:F1}KiB)");
        }

        private static GemDensityFieldSettings CreateVerticalSliceChamberSettings(ChamberId chamber)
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
            density.TotalVirtualGems = (long)GemCatalog.GetChamber(chamber).TotalGems;
            density.Seed += (int)chamber * 7919;
            density.SurfaceAmplitude = chamber switch
            {
                ChamberId.Vault => 0.55f,
                ChamberId.Strongroom => 0.68f,
                _ => 0.82f,
            };
            density.LodeFrequency = chamber switch
            {
                ChamberId.Vault => 0.075f,
                ChamberId.Strongroom => 0.064f,
                _ => 0.052f,
            };
            density.ExcavationDepthScale = 1.65f;
            density.LayerDepthStride = GemDensityMath.DefaultLayerDepthStride;
            return density;
        }
    }
}
