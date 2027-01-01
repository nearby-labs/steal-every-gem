#nullable enable

using NUnit.Framework;
using StealEveryGem.Data;
using StealEveryGem.World;
using UnityEngine;

namespace StealEveryGem.Tests.World
{
    public sealed class WorldGenerationTests
    {
        private const ulong Seed = 123456789123456789UL;

        [Test]
        public void DefaultGeneration_ValidatesExactChamberAndLayerTotals()
        {
            VaultComplexDefinition vault = VaultComplexDefinition.CreateDefault();
            try
            {
                var ledger = new GemWorldLedger(vault, WorldGenerationSettings.CreateDefault(Seed));
                WorldLedgerValidationReport report = ledger.Validate();

                Assert.IsTrue(report.IsValid, string.Join("\n", report.Errors));
                Assert.AreEqual(111000000L, report.OriginalTotal);
                Assert.AreEqual(111000000L, report.RemainingTotal);
                Assert.AreEqual(1000000L, ledger.GetOriginalCount(ChamberId.Vault));
                Assert.AreEqual(10000000L, ledger.GetOriginalCount(ChamberId.Strongroom));
                Assert.AreEqual(100000000L, ledger.GetOriginalCount(ChamberId.Hoard));

                AssertLayer(ledger, ChamberId.Vault, 0, GemId.Sapphire, 300000L);
                AssertLayer(ledger, ChamberId.Vault, 4, GemId.Diamond, 100000L);
                AssertLayer(ledger, ChamberId.Strongroom, 0, GemId.Topaz, 3000000L);
                AssertLayer(ledger, ChamberId.Strongroom, 4, GemId.Alexandrite, 1000000L);
                AssertLayer(ledger, ChamberId.Hoard, 0, GemId.Peridot, 30000000L);
                AssertLayer(ledger, ChamberId.Hoard, 4, GemId.RedDiamond, 10000000L);
            }
            finally
            {
                Object.DestroyImmediate(vault);
            }
        }

        [Test]
        public void Generation_SameSeedMatchesAndDifferentSeedChangesLayout()
        {
            VaultComplexDefinition vault = VaultComplexDefinition.CreateDefault();
            try
            {
                var first = new GemWorldLedger(vault, WorldGenerationSettings.CreateDefault(Seed));
                var second = new GemWorldLedger(vault, WorldGenerationSettings.CreateDefault(Seed));
                var different = new GemWorldLedger(vault, WorldGenerationSettings.CreateDefault(Seed + 1UL));

                Assert.AreEqual(first.ComputeDeterministicDigest(), second.ComputeDeterministicDigest());
                Assert.AreNotEqual(first.ComputeDeterministicDigest(), different.ComputeDeterministicDigest());
            }
            finally
            {
                Object.DestroyImmediate(vault);
            }
        }

        [Test]
        public void SpatialGeneration_ProducesBoundedHeightfieldAndLodes()
        {
            VaultComplexDefinition vault = VaultComplexDefinition.CreateDefault();
            try
            {
                var ledger = new GemWorldLedger(vault, WorldGenerationSettings.CreateDefault(Seed));
                var coordinate = ledger.GetFirstActiveChunkCoordinate(ChamberId.Vault, 0);
                GemColumnSummary summary = ledger.GetColumnSummary(coordinate.Chamber, coordinate.X, coordinate.Z);

                Assert.AreEqual(0, summary.ExposedLayerIndex);
                Assert.AreEqual(summary.OriginalTotal, summary.RemainingTotal);
                Assert.GreaterOrEqual(summary.SurfaceDepth01, 0.0f);
                Assert.LessOrEqual(summary.SurfaceDepth01, 1.0f);
                Assert.Greater(summary.OriginalTotal, 0L);
                Assert.IsTrue(ledger.IsValidChunkCoordinate(coordinate));

                for (int layer = 0; layer < WorldUnits.LayerCount; layer++)
                {
                    Assert.Greater(ledger.GetLodes(ChamberId.Vault, layer).Count, 0, "layer " + layer);
                    float top = ledger.GetLayerTopDepth01(ChamberId.Vault, coordinate.X, coordinate.Z, layer);
                    float bottom = ledger.GetLayerBottomDepth01(ChamberId.Vault, coordinate.X, coordinate.Z, layer);
                    Assert.GreaterOrEqual(top, 0.0f);
                    Assert.LessOrEqual(bottom, 1.0f);
                    Assert.GreaterOrEqual(bottom, top);
                }
            }
            finally
            {
                Object.DestroyImmediate(vault);
            }
        }

        private static void AssertLayer(IWorldLedger ledger, ChamberId chamber, int layerIndex, GemId gem, long count)
        {
            GemLayerState state = ledger.GetLayerState(chamber, layerIndex);
            Assert.AreEqual(gem, state.Gem);
            Assert.AreEqual(count, state.OriginalCount);
            Assert.AreEqual(count, state.RemainingCount);
            Assert.AreEqual(count, ledger.GetRemainingCount(chamber, gem));
        }
    }
}
