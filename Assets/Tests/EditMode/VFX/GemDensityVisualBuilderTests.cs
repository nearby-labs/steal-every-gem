#nullable enable

using System;
using System.Collections.Generic;
using NUnit.Framework;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Data;
using StealEveryGem.VFX;
using UnityEngine;

namespace StealEveryGem.Tests.VFX
{
    public sealed class GemDensityVisualBuilderTests
    {
        [Test]
        public void Build_IsDeterministicAndRespectsPresentationBudget()
        {
            GemCatalog catalog = GemCatalog.CreateDefault();
            try
            {
                GemLedgerSnapshot snapshot = CreateSnapshot(1.0f);
                GemVisualQualitySettings settings = GemVisualQualitySettings.CreateDefault();
                GemDensityVisualBuildResult first = GemDensityVisualBuilder.Build(snapshot, catalog, settings);
                GemDensityVisualBuildResult second = GemDensityVisualBuilder.Build(snapshot, catalog, settings);

                Assert.AreEqual(first.DeterministicDigest, second.DeterministicDigest);
                Assert.AreEqual(first.GeneratedInstanceCount, second.GeneratedInstanceCount);
                Assert.LessOrEqual(first.GeneratedInstanceCount, settings.MaxShellInstances);
                Assert.AreEqual(first.GeneratedInstanceCount, first.Instances.Length);
                var errors = new List<string>();
                Assert.IsTrue(GemVisualValidation.ValidateBuildResult(first, settings, errors), string.Join("; ", errors));
                Assert.AreEqual(4000L, first.LogicalOriginalCount);
                Assert.AreEqual(4000L, first.LogicalRemainingCount);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(catalog);
            }
        }

        [Test]
        public void Build_OmitsEmptyChunksAndPreservesCompositionWeights()
        {
            GemCatalog catalog = GemCatalog.CreateDefault();
            try
            {
                GemLedgerSnapshot snapshot = CreateSnapshot(1.0f);
                GemChunkLedgerState empty = snapshot.Chambers[0].Chunks[3];
                empty.RemainingCount = 0L;
                empty.RemainingByGem = Array.Empty<GemStack>();
                snapshot.Chambers[0].RemainingCount = 3000L;
                snapshot.Chambers[0].RemainingByGem = new[]
                {
                    new GemStack(GemId.Sapphire, 2250L),
                    new GemStack(GemId.Emerald, 750L)
                };

                GemDensityVisualBuildResult result = GemDensityVisualBuilder.Build(snapshot, catalog, GemVisualQualitySettings.CreateDefault());
                Assert.AreEqual(3, result.VisualizedChunkCount);
                Assert.AreEqual(4, result.TotalChunkCount);
                Assert.AreEqual(3000L, result.LogicalRemainingCount);
                Assert.AreEqual(144, result.GeneratedInstanceCount, "Three non-empty chunks should each receive the deterministic per-chunk cap.");

                GemVisualChunkVisual firstChunk = result.Chambers[0].Chunks[0];
                Assert.AreEqual(2, firstChunk.Composition.Count);
                Assert.AreEqual(0.75f, firstChunk.Composition.GetWeight(GemId.Sapphire), 0.0001f);
                Assert.AreEqual(0.25f, firstChunk.Composition.GetWeight(GemId.Emerald), 0.0001f);
                Assert.AreEqual(GemId.Sapphire, firstChunk.Composition.GetDominantGem());
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(catalog);
            }
        }

        [Test]
        public void HexLatticeSlots_AreStableUniqueAndInsideUnitSquare()
        {
            var seen = new HashSet<int>();
            for (int sample = 0; sample < 24; sample++)
            {
                int slot = GemDensityVisualBuilder.GetStableLatticeSlot(sample, 48, 123456789UL);
                Assert.IsTrue(seen.Add(slot), $"Slot collision at sample {sample}.");
                GemDensityVisualBuilder.GetHexLatticeUv(slot, 48, 987654321UL, out float u, out float v);
                Assert.GreaterOrEqual(u, 0.0f);
                Assert.LessOrEqual(u, 1.0f);
                Assert.GreaterOrEqual(v, 0.0f);
                Assert.LessOrEqual(v, 1.0f);
            }
        }

        [Test]
        public void AggregateSurfaceMesh_HasExpectedTopologyAndValidColors()
        {
            GemCatalog catalog = GemCatalog.CreateDefault();
            Mesh? mesh = null;
            try
            {
                GemVisualQualitySettings settings = GemVisualQualitySettings.CreateDefault();
                GemDensityVisualBuildResult result = GemDensityVisualBuilder.Build(CreateSnapshot(1.0f), catalog, settings);
                mesh = GemAggregateSurfaceMesher.BuildMesh(result.Chambers[0], catalog, settings, "TestAggregate");
                Assert.AreEqual(GemAggregateSurfaceMesher.ExpectedVertexCount(settings), mesh.vertexCount);
                Assert.AreEqual(GemAggregateSurfaceMesher.ExpectedTriangleCount(settings), mesh.triangles.Length / 3);
                var errors = new List<string>();
                Assert.IsTrue(GemVisualValidation.ValidateProceduralMesh(mesh, GemAggregateSurfaceMesher.ExpectedTriangleCount(settings), errors), string.Join("; ", errors));
                Color32[] colors = mesh.colors32;
                Assert.AreEqual(colors.Length, mesh.vertexCount);
                bool hasBlue = false;
                bool hasGreen = false;
                for (int i = 0; i < colors.Length; i++)
                {
                    hasBlue |= colors[i].b > colors[i].r;
                    hasGreen |= colors[i].g > colors[i].r && colors[i].g > 40;
                }

                Assert.IsTrue(hasBlue, "Aggregate fill should carry sapphire-dominant color.");
                Assert.IsTrue(hasGreen, "Aggregate fill should retain emerald lode contribution.");
            }
            finally
            {
                if (mesh != null)
                {
                    UnityEngine.Object.DestroyImmediate(mesh);
                }

                UnityEngine.Object.DestroyImmediate(catalog);
            }
        }

        private static GemLedgerSnapshot CreateSnapshot(float remainingFraction)
        {
            var chunks = new GemChunkLedgerState[4];
            int index = 0;
            for (int x = 0; x < 2; x++)
            {
                for (int z = 0; z < 2; z++)
                {
                    long remaining = Mathf.RoundToInt(1000L * remainingFraction);
                    chunks[index++] = new GemChunkLedgerState
                    {
                        Coordinate = new GemChunkCoordinate(ChamberId.Vault, x, 0, z),
                        OriginalCount = 1000L,
                        RemainingCount = remaining,
                        RemainingByGem = new[]
                        {
                            new GemStack(GemId.Sapphire, remaining * 3 / 4),
                            new GemStack(GemId.Emerald, remaining / 4)
                        }
                    };
                }
            }

            return new GemLedgerSnapshot
            {
                Chambers = new[]
                {
                    new ChamberLedgerSnapshot
                    {
                        Chamber = ChamberId.Vault,
                        OriginalCount = 4000L,
                        RemainingCount = Mathf.RoundToInt(4000L * remainingFraction),
                        RemainingByGem = new[]
                        {
                            new GemStack(GemId.Sapphire, Mathf.RoundToInt(3000L * remainingFraction)),
                            new GemStack(GemId.Emerald, Mathf.RoundToInt(1000L * remainingFraction))
                        },
                        Chunks = chunks
                    }
                }
            };
        }
    }
}
