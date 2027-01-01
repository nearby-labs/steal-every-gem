using System.Collections.Generic;
using NUnit.Framework;
using StealEveryGem.World.SpikeGemRender;
using UnityEngine;

namespace StealEveryGem.Tests.EditMode.SpikeGemRender
{
    public sealed class GemDensityFieldTests
    {
        [Test]
        public void Generate_AllocatesExactVirtualTotalAcrossChunks()
        {
            var settings = CreateSmallSettings();
            var field = new GemDensityField(settings);

            Assert.That(field.InitialCount, Is.EqualTo(settings.TotalVirtualGems));
            Assert.That(field.RemainingCount, Is.EqualTo(settings.TotalVirtualGems));
            Assert.That(field.ChunkCount, Is.EqualTo(settings.ChunksX * settings.ChunksZ));

            var chunkSum = 0L;
            foreach (var chunk in field.Chunks)
            {
                chunkSum += chunk.RemainingCount;
                Assert.That(chunk.CellCount, Is.EqualTo(settings.CellsPerChunk * settings.CellsPerChunk));
            }

            Assert.That(chunkSum, Is.EqualTo(settings.TotalVirtualGems));
        }

        [Test]
        public void Generate_ProducesMultipleSurfaceLayersAndDensityVariation()
        {
            var field = new GemDensityField(CreateSmallSettings());
            var surfaceLayers = new HashSet<int>();
            var visualDensities = new HashSet<int>();
            var occupiedCells = 0;
            var firstLayerCells = 0;
            foreach (var chunk in field.Chunks)
            {
                for (var cellIndex = 0; cellIndex < chunk.CellCount; cellIndex++)
                {
                    var cell = chunk.GetCell(cellIndex);
                    if (cell.InitialCount <= 0)
                    {
                        continue;
                    }

                    var layerIndex = field.GetVisibleLayerIndex(cell);
                    surfaceLayers.Add(layerIndex);
                    visualDensities.Add((int)(cell.InitialVisualDensity * 100f));
                    occupiedCells++;
                    if (layerIndex == 0)
                    {
                        firstLayerCells++;
                    }
                }
            }

            Assert.That(surfaceLayers.Count, Is.GreaterThan(1), "Surface generation should expose readable gem-layer lodes.");
            Assert.That(firstLayerCells / (float)occupiedCells, Is.GreaterThan(0.7f), "The undisturbed surface should remain predominantly the first gem layer.");
            Assert.That(visualDensities.Count, Is.GreaterThan(4), "Lode weights should create visible density variation.");
        }

        [Test]
        public void HoardStressSettings_AllocateHundredMillionExactVirtualGems()
        {
            var settings = GemDensityFieldSettings.CreateStressTestHoard();
            var field = new GemDensityField(settings);

            Assert.That(field.InitialCount, Is.EqualTo(100000000L));
            Assert.That(field.RemainingCount, Is.EqualTo(100000000L));

            var result = field.ExcavateCircle(Vector3.zero, 20f, 1000000L);
            Assert.That(result.RemovedCount, Is.EqualTo(1000000L));
            Assert.That(field.RemainingCount, Is.EqualTo(99000000L));
            Assert.That(GemDensityFieldValidation.Validate(field), Is.Empty);
        }

        [Test]
        public void ValidationUtility_AcceptsGeneratedAndExcavatedFields()
        {
            var field = new GemDensityField(CreateSmallSettings());
            Assert.That(GemDensityFieldValidation.Validate(field), Is.Empty);
            field.ExcavateCircle(Vector3.zero, 3f, 400);
            Assert.That(GemDensityFieldValidation.Validate(field), Is.Empty);
        }

        [Test]
        public void Generate_IsDeterministicAndLeavesOutsideCellsEmpty()
        {
            var settings = CreateSmallSettings();
            var first = new GemDensityField(settings);
            var second = new GemDensityField(settings);

            foreach (var chunk in first.Chunks)
            {
                Assert.That(second.TryGetChunk(chunk.Coord, out var other), Is.True);
                for (var cellIndex = 0; cellIndex < chunk.CellCount; cellIndex++)
                {
                    var firstCell = chunk.GetCell(cellIndex);
                    var secondCell = other.GetCell(cellIndex);
                    Assert.That(firstCell.InitialCount, Is.EqualTo(secondCell.InitialCount));
                    Assert.That(firstCell.LayerCoordinate, Is.EqualTo(secondCell.LayerCoordinate));
                    Assert.That(firstCell.HeightBias, Is.EqualTo(secondCell.HeightBias));

                    var worldCenter = first.GetCellWorldCenter(chunk.Coord, cellIndex);
                    var radial = Vector2.Distance(worldCenter, settings.Center);
                    if (radial > settings.ChamberRadius)
                    {
                        Assert.That(firstCell.InitialCount, Is.EqualTo(0), $"Outside cell {chunk.Coord}/{cellIndex} received gems.");
                    }
                }
            }
        }

        [Test]
        public void TryGetCellAtWorld_ResolvesChunkAndCellCoordinates()
        {
            var field = new GemDensityField(CreateSmallSettings());
            Assert.That(field.TryGetCellAtWorld(Vector2.zero, out var coord, out var cellIndex), Is.True);
            Assert.That(coord.X, Is.EqualTo(2));
            Assert.That(coord.Z, Is.EqualTo(2));
            Assert.That(cellIndex, Is.EqualTo(0));

            Assert.That(field.TryGetCellAtWorld(new Vector2(100f, 0f), out _, out _), Is.False);
        }

        [Test]
        public void ExcavateCircle_RemovesExactRequestedCountAndUpdatesVersions()
        {
            var field = new GemDensityField(CreateSmallSettings());
            var initial = field.InitialCount;
            var result = field.ExcavateCircle(Vector3.zero, 2.2f, 100);

            Assert.That(result.RemovedCount, Is.EqualTo(100));
            Assert.That(result.RemainingCount, Is.EqualTo(initial - 100));
            Assert.That(field.RemainingCount, Is.EqualTo(initial - 100));
            Assert.That(result.Chunks.Length, Is.GreaterThan(0));

            for (var i = 0; i < result.Chunks.Length; i++)
            {
                var extraction = result.Chunks[i];
                Assert.That(extraction.RemovedCount, Is.GreaterThan(0));
                Assert.That(field.TryGetChunk(extraction.Coord, out var chunk), Is.True);
                Assert.That(chunk.Version, Is.EqualTo(extraction.Version));
                Assert.That(chunk.RemainingCount, Is.EqualTo(extraction.RemainingCount));
            }
        }

        [Test]
        public void ExcavateCircle_ReportsExactLayerRemovalTotals()
        {
            var field = new GemDensityField(CreateSmallSettings());
            var initialTotals = field.GetInitialLayerTotals();
            var remainingAtStart = field.GetRemainingLayerTotals();
            CollectionAssert.AreEqual(initialTotals, remainingAtStart);
            Assert.That(Sum(initialTotals), Is.EqualTo(field.InitialCount));

            var cumulativeRemoved = new long[initialTotals.Length];
            var centers = new[] { Vector3.zero, new Vector3(1.5f, 0f, -1f), new Vector3(-2f, 0f, 1f) };
            for (var i = 0; i < centers.Length; i++)
            {
                var result = field.ExcavateCircle(centers[i], 2.5f, 700);
                Assert.That(result.RemovedByLayer, Has.Length.EqualTo(initialTotals.Length));
                Assert.That(Sum(result.RemovedByLayer), Is.EqualTo(result.RemovedCount));
                for (var layerIndex = 0; layerIndex < cumulativeRemoved.Length; layerIndex++)
                {
                    cumulativeRemoved[layerIndex] += result.RemovedByLayer[layerIndex];
                }
            }

            var remainingTotals = field.GetRemainingLayerTotals();
            Assert.That(Sum(remainingTotals), Is.EqualTo(field.RemainingCount));
            for (var layerIndex = 0; layerIndex < cumulativeRemoved.Length; layerIndex++)
            {
                Assert.That(initialTotals[layerIndex] - remainingTotals[layerIndex], Is.EqualTo(cumulativeRemoved[layerIndex]), $"Layer {layerIndex} exact-count conservation failed.");
            }
        }

        [Test]
        public void ExcavateCircle_RepeatedExcavationNeverOverdrawsCells()
        {
            var field = new GemDensityField(CreateSmallSettings());
            field.ExcavateCircle(Vector3.zero, 3f, 500);
            field.ExcavateCircle(Vector3.zero, 3f, 500);
            field.ExcavateCircle(Vector3.zero, 3f, 1000000);

            Assert.That(field.RemainingCount, Is.LessThan(field.InitialCount));
            foreach (var chunk in field.Chunks)
            {
                Assert.That(chunk.RemainingCount, Is.GreaterThanOrEqualTo(0));
                for (var cellIndex = 0; cellIndex < chunk.CellCount; cellIndex++)
                {
                    Assert.That(chunk.GetCell(cellIndex).RemainingCount, Is.GreaterThanOrEqualTo(0));
                }
            }
        }

        [Test]
        public void ExcavateCircle_CoveringWholeChamberCanDepleteEveryVirtualGem()
        {
            var field = new GemDensityField(CreateSmallSettings());
            var result = field.ExcavateCircle(Vector3.zero, 100f, field.InitialCount * 2);

            Assert.That(result.RemovedCount, Is.EqualTo(field.InitialCount));
            Assert.That(field.RemainingCount, Is.EqualTo(0));
            foreach (var chunk in field.Chunks)
            {
                Assert.That(chunk.RemainingCount, Is.EqualTo(0));
            }
        }

        [Test]
        public void SnapshotRestore_RestoresExactCountsAndChunkVersions()
        {
            var field = new GemDensityField(CreateSmallSettings());
            var snapshot = field.CreateSnapshot();
            field.ExcavateCircle(Vector3.zero, 3f, 700);
            Assert.That(field.RemainingCount, Is.Not.EqualTo(field.InitialCount));

            field.RestoreSnapshot(snapshot);
            Assert.That(field.RemainingCount, Is.EqualTo(field.InitialCount));
            foreach (var chunk in field.Chunks)
            {
                Assert.That(chunk.Version, Is.EqualTo(0));
                Assert.That(chunk.RemainingCount, Is.EqualTo(chunk.InitialCount));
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

        public static GemDensityFieldSettings CreateSmallSettings()
        {
            var settings = GemDensityFieldSettings.CreateVaultSpike();
            settings.Seed = 4242;
            settings.Center = Vector2.zero;
            settings.ChunksX = 4;
            settings.ChunksZ = 4;
            settings.CellsPerChunk = 4;
            settings.ChunkSize = 4f;
            settings.ChamberRadius = 7f;
            settings.LayerCount = 5;
            settings.TotalVirtualGems = 10000;
            return settings;
        }
    }
}
