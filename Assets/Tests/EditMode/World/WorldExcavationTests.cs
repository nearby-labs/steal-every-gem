#nullable enable

using NUnit.Framework;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Data;
using StealEveryGem.World;
using UnityEngine;

namespace StealEveryGem.Tests.World
{
    public sealed class WorldExcavationTests
    {
        private const ulong Seed = 123456789123456789UL;

        [Test]
        public void SurfaceExcavation_RadiusZeroRemovesExactTopDownComposition()
        {
            VaultComplexDefinition vault = VaultComplexDefinition.CreateDefault();
            try
            {
                var ledger = new GemWorldLedger(vault, WorldGenerationSettings.CreateDefault(Seed));
                var center = ledger.GetFirstActiveChunkCoordinate(ChamberId.Vault, 0);
                var original = new long[WorldUnits.LayerCount];
                ledger.CopyColumnOriginalCounts(ChamberId.Vault, center.X, center.Z, original);
                long columnTotal = 0L;
                int deepestLayer = -1;
                for (int layer = 0; layer < original.Length; layer++)
                {
                    columnTotal += original[layer];
                    if (original[layer] > 0L)
                    {
                        deepestLayer = layer;
                    }
                }

                long before = ledger.GetRemainingCount(ChamberId.Vault);
                var request = new GemExcavationRequest(center, 0.0f, columnTotal, ExcavationMode.Surface, ExcavationSourceKind.PlayerTool, 0, ToolId.Bucket);
                GemExcavationResult result = ledger.Excavate(request);

                Assert.AreEqual(columnTotal, result.ExtractedTotal);
                Assert.AreEqual(before - columnTotal, result.ChamberRemaining);
                Assert.AreEqual(deepestLayer, result.ExposedLayerIndex);
                Assert.AreEqual(original.Length, result.Extracted.Count);
                for (int layer = 0; layer < original.Length; layer++)
                {
                    Assert.AreEqual(vault.Chambers[0].Layers[layer].Gem, result.Extracted[layer].Gem);
                    Assert.AreEqual(original[layer], result.Extracted[layer].Count);
                    Assert.IsTrue(ledger.IsLayerDiscovered(ChamberId.Vault, layer));
                }

                Assert.AreEqual(-1, ledger.GetExposedLayerIndex(ChamberId.Vault, center.X, center.Z));
                Assert.IsTrue(ledger.Validate().IsValid);
            }
            finally
            {
                Object.DestroyImmediate(vault);
            }
        }

        [Test]
        public void PreviewExcavation_MatchesMutationWithoutChangingState()
        {
            VaultComplexDefinition vault = VaultComplexDefinition.CreateDefault();
            try
            {
                var ledger = new GemWorldLedger(vault, WorldGenerationSettings.CreateDefault(Seed));
                var center = ledger.GetFirstActiveChunkCoordinate(ChamberId.Vault, 0);
                var request = new GemExcavationRequest(center, 1.5f, 100, ExcavationMode.Surface, ExcavationSourceKind.PlayerTool, 0, ToolId.Bucket);
                string beforeDigest = ledger.ComputeDeterministicDigest();

                GemExcavationPlan preview = ledger.PreviewExcavation(request);
                Assert.AreEqual(beforeDigest, ledger.ComputeDeterministicDigest());
                GemExcavationResult result = ledger.Excavate(request);

                Assert.AreEqual(preview.ProjectedTotal, result.ExtractedTotal);
                Assert.AreEqual(100L, result.ExtractedTotal);
                Assert.AreEqual(999900L, result.ChamberRemaining);
                Assert.AreEqual(preview.ProjectedExtracted.Count, result.Extracted.Count);
                for (int i = 0; i < preview.ProjectedExtracted.Count; i++)
                {
                    Assert.AreEqual(preview.ProjectedExtracted[i], result.Extracted[i]);
                }
            }
            finally
            {
                Object.DestroyImmediate(vault);
            }
        }

        [Test]
        public void SpecificAndBulkExcavation_PreserveExactConservation()
        {
            VaultComplexDefinition vault = VaultComplexDefinition.CreateDefault();
            try
            {
                var ledger = new GemWorldLedger(vault, WorldGenerationSettings.CreateDefault(Seed));
                var center = ledger.GetFirstActiveChunkCoordinate(ChamberId.Vault, 0);
                var specific = new GemExcavationRequest(
                    center,
                    4.0f,
                    25,
                    ExcavationMode.SpecificGem,
                    ExcavationSourceKind.Machine,
                    -1,
                    ToolId.None,
                    GemId.Sapphire);
                GemExcavationResult specificResult = ledger.Excavate(specific);
                Assert.AreEqual(1, specificResult.Extracted.Count);
                Assert.AreEqual(GemId.Sapphire, specificResult.Extracted[0].Gem);
                Assert.LessOrEqual(specificResult.ExtractedTotal, 25L);

                long before = ledger.GetRemainingCount(ChamberId.Vault);
                GemExcavationResult bulk = ledger.ExcavateBulk(ChamberId.Vault, before, ExcavationSourceKind.SimulationCommand, ToolId.None, -1);
                Assert.AreEqual(before, bulk.ExtractedTotal);
                Assert.AreEqual(0L, bulk.ChamberRemaining);
                Assert.IsTrue(bulk.ChamberEmpty);
                Assert.IsTrue(ledger.IsChamberEmpty(ChamberId.Vault));
                Assert.IsTrue(ledger.Validate().IsValid);
            }
            finally
            {
                Object.DestroyImmediate(vault);
            }
        }

        [Test]
        public void RemoveExact_RemovesOnlyRequestedGem()
        {
            VaultComplexDefinition vault = VaultComplexDefinition.CreateDefault();
            try
            {
                var ledger = new GemWorldLedger(vault, WorldGenerationSettings.CreateDefault(Seed));
                long sapphireBefore = ledger.GetRemainingCount(ChamberId.Vault, GemId.Sapphire);
                long emeraldBefore = ledger.GetRemainingCount(ChamberId.Vault, GemId.Emerald);

                GemStack removed = ledger.RemoveExact(ChamberId.Vault, GemId.Sapphire, 123, ExcavationSourceKind.SimulationCommand);

                Assert.AreEqual(new GemStack(GemId.Sapphire, 123), removed);
                Assert.AreEqual(sapphireBefore - 123, ledger.GetRemainingCount(ChamberId.Vault, GemId.Sapphire));
                Assert.AreEqual(emeraldBefore, ledger.GetRemainingCount(ChamberId.Vault, GemId.Emerald));
                Assert.IsTrue(ledger.Validate().IsValid);
            }
            finally
            {
                Object.DestroyImmediate(vault);
            }
        }
    }
}
