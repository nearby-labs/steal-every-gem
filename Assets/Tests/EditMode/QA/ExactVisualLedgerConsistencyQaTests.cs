using System;
using System.Text.Json;
using NUnit.Framework;
using StealEveryGem.PlayableCore;
using StealEveryGem.World.SpikeGemRender;
using UnityEngine;

namespace StealEveryGem.Tests.QA
{
    public sealed class ExactVisualLedgerConsistencyQaTests
    {
        [Test]
        public void HighRateExtraction_AboveTenThousandInOneStep_MatchesExactLedgerWithoutTruncation()
        {
            GemDensityField field = CreateChamberField(ChamberId.Hoard);
            long initial = field.RemainingCount;
            Assert.AreEqual(100_000_000L, initial);

            // Single high-rate step far above the old 10,000 visual cap (e.g. 250,000 gems in one catch-up frame).
            const ulong stepExtraction = 250_000UL;
            GemExcavationResult result = field.ExcavateExact(new Vector3(0.5f, 0f, -0.3f), 1.4f, stepExtraction);

            Assert.AreEqual((long)stepExtraction, result.RemovedCount, "Visual removal must not be truncated at 10,000 gems.");
            Assert.AreEqual(initial - (long)stepExtraction, field.RemainingCount);
            Assert.AreEqual(field.RemainingCount, result.RemainingCount);
            Assert.AreEqual((long)stepExtraction, Sum(result.RemovedByLayer), "Layer-ordinal counts must conserve exact total.");
        }

        [Test]
        public void PartiallyDepletedLocalCircle_SpillsDeterministicallyAcrossPitToMatchExactCount()
        {
            GemDensityField fieldA = CreateChamberField(ChamberId.Vault);
            GemDensityField fieldB = CreateChamberField(ChamberId.Vault);

            var edgeCenter = new Vector3(3.8f, 0f, 1.9f);
            const float tightRadius = 0.85f;

            // Drain almost all gems from the local circle first using local-only ExcavateCircle.
            GemExcavationResult localProbe = fieldA.ExcavateCircle(edgeCenter, tightRadius, 500_000L);
            fieldB.ExcavateCircle(edgeCenter, tightRadius, 500_000L);
            Assert.Less(localProbe.RemovedCount, 500_000L, "Edge circle should hold fewer than 500k gems.");

            // Now request a large burst (75,000 gems) at the depleted local circle — must spill deterministically.
            const ulong burst = 75_000UL;
            long remainingBefore = fieldA.RemainingCount;
            GemExcavationResult resA = fieldA.ExcavateExact(edgeCenter, tightRadius, burst);
            GemExcavationResult resB = fieldB.ExcavateExact(edgeCenter, tightRadius, burst);

            Assert.AreEqual((long)burst, resA.RemovedCount, "Spill-over must fulfill the exact authoritative extraction count.");
            Assert.AreEqual(remainingBefore - (long)burst, fieldA.RemainingCount);
            Assert.AreEqual((long)burst, Sum(resA.RemovedByLayer), "Spilled removal must preserve exact layer-ordinal accounting.");

            // Byte-for-byte determinism across independent runs.
            Assert.AreEqual(resA.RemovedCount, resB.RemovedCount);
            CollectionAssert.AreEqual(resA.RemovedByLayer, resB.RemovedByLayer);
            CollectionAssert.AreEqual(fieldA.CreateRemainingCountSnapshot(), fieldB.CreateRemainingCountSnapshot());
        }

        [Test]
        public void OverflowSafeConversion_UlongMaxAndNearOverflow_NeverWrapsOrThrows()
        {
            Assert.AreEqual(long.MaxValue, GemDensityField.ClampToSafeLong(ulong.MaxValue));
            Assert.AreEqual(long.MaxValue, GemDensityField.ClampToSafeLong((ulong)long.MaxValue + 1UL));
            Assert.AreEqual(long.MaxValue, GemDensityField.ClampToSafeLong((ulong)long.MaxValue));
            Assert.AreEqual(123_456L, GemDensityField.ClampToSafeLong(123_456UL));
            Assert.AreEqual(0L, GemDensityField.ClampToSafeLong(0UL));

            GemDensityField field = CreateChamberField(ChamberId.Vault);
            GemExcavationResult result = field.ExcavateExact(Vector3.zero, 1.0f, ulong.MaxValue);
            Assert.AreEqual(1_000_000L, result.RemovedCount);
            Assert.AreEqual(0L, field.RemainingCount);
            Assert.AreEqual(1_000_000L, Sum(result.RemovedByLayer));

            // Subsequent call on empty field is a clean no-op.
            GemExcavationResult empty = field.ExcavateExact(Vector3.zero, 1.0f, ulong.MaxValue);
            Assert.AreEqual(0L, empty.RemovedCount);
            Assert.AreEqual(0L, field.RemainingCount);
        }

        [Test]
        public void CoupledSimulationAndVisualField_ExactEqualityAcrossAllThreeChambersAndSaveLoad()
        {
            var sim = new GameSimulation();
            ChamberId[] chambers = { ChamberId.Vault, ChamberId.Strongroom, ChamberId.Hoard };

            foreach (ChamberId chamber in chambers)
            {
                Assert.AreEqual(chamber, sim.CurrentChamber);
                GemDensityField field = CreateChamberField(chamber);
                Assert.AreEqual((long)sim.Vault.Remaining(chamber), field.RemainingCount);

                int stepIndex = 0;
                bool verifiedMidSave = false;
                while (!sim.Vault.IsExcavated(chamber))
                {
                    BuyAvailableUpgrades(sim);
                    ToolId best = HighestOwnedTool(sim);
                    sim.Economy.TryEquip(best);

                    ulong before = sim.LifetimeExtractedGems;
                    if (EconomyCatalog.GetTool(best).UseMode == ToolUseMode.Hold)
                    {
                        sim.SetToolActive(true);
                        sim.Tick(60);
                        sim.SetToolActive(false);
                    }
                    else
                    {
                        sim.ExtractBurst();
                        while (sim.MicrosecondsUntilNextBurstUse > 0L)
                        {
                            sim.Tick(1);
                        }
                    }

                    ulong extracted = sim.LifetimeExtractedGems - before;
                    if (extracted > 0UL)
                    {
                        // Vary dig point across pit including edges to exercise both local and spill-over paths.
                        float x = ((stepIndex % 5) - 2) * 1.6f;
                        float z = (((stepIndex / 5) % 3) - 1) * 1.4f;
                        field.ExcavateExact(new Vector3(x, 0f, z), 1.1f, extracted);
                    }

                    Assert.AreEqual(
                        sim.Vault.Remaining(chamber),
                        (ulong)field.RemainingCount,
                        $"Visual remaining diverged from authoritative {chamber} ledger at step {stepIndex}.");

                    // Mid-chamber StrictProduction save/load round-trip with exact visual snapshot.
                    if (!verifiedMidSave && sim.Vault.Remaining(chamber) < GemCatalog.GetChamber(chamber).TotalGems / 2UL)
                    {
                        verifiedMidSave = true;
                        long[] snapshot = field.CreateRemainingCountSnapshot();
                        string json = SaveGameSerializer.CaptureJson(sim, new PlayerSaveTransform { X = 0f, Y = 1.6f, Z = -4f }, snapshot);
                        GameSaveData parsed = JsonSerializer.Deserialize<GameSaveData>(json)!;
                        GameSimulation restored = SaveGameSerializer.Restore(parsed, SaveValidationMode.StrictProduction);

                        GemDensityField restoredField = CreateChamberField(chamber);
                        restoredField.RestoreRemainingCounts(parsed.VisualCellRemaining);

                        Assert.AreEqual(restored.Vault.Remaining(chamber), (ulong)restoredField.RemainingCount);
                        CollectionAssert.AreEqual(snapshot, restoredField.CreateRemainingCountSnapshot());
                    }

                    if (sim.Economy.IsBagFull)
                    {
                        sim.FenceBag();
                    }

                    stepIndex++;
                }

                Assert.AreEqual(0L, field.RemainingCount, $"Visual field for {chamber} must reach exact 0 when ledger reaches 0.");
                if (sim.Economy.BagTotal > 0UL)
                {
                    sim.FenceBag();
                }

                if (chamber != ChamberId.Hoard)
                {
                    Assert.IsTrue(sim.TryDescend(), $"Expected descent from {chamber}.");
                }
            }

            Assert.AreEqual(111_000_000UL, sim.Economy.FencedCounts.Total);
            Assert.AreEqual(111_000_000UL, sim.LifetimeExtractedGems);
        }

        [Test]
        public void StrictProductionSaveValidation_RejectsVisualLedgerPopulationMismatch_AndAllowsControlledEmptyFallback()
        {
            var sim = new GameSimulation();
            ulong extracted = sim.ExtractBurst();
            Assert.Greater(extracted, 0UL);

            GemDensityField field = CreateChamberField(ChamberId.Vault);
            field.ExcavateExact(Vector3.zero, 1.2f, extracted);
            Assert.AreEqual(sim.Vault.Remaining(ChamberId.Vault), (ulong)field.RemainingCount);

            // Exact visual snapshot passes StrictProduction.
            long[] exactSnapshot = field.CreateRemainingCountSnapshot();
            string validJson = SaveGameSerializer.CaptureJson(sim, null, exactSnapshot);
            GameSimulation restoredValid = SaveGameSerializer.RestoreJson(validJson, SaveValidationMode.StrictProduction);
            Assert.AreEqual(sim.Vault.Remaining(ChamberId.Vault), restoredValid.Vault.Remaining(ChamberId.Vault));

            // Off-by-1 higher visual sum rejected in StrictProduction (accepted only in Standard).
            GameSaveData highVisual = JsonSerializer.Deserialize<GameSaveData>(validJson)!;
            int nonZeroIndex = Array.FindIndex(highVisual.VisualCellRemaining, c => c > 0L);
            Assert.GreaterOrEqual(nonZeroIndex, 0);
            highVisual.VisualCellRemaining[nonZeroIndex] += 1L;
            Assert.Throws<InvalidOperationException>(() => SaveGameSerializer.Restore(highVisual, SaveValidationMode.StrictProduction));
            Assert.DoesNotThrow(() => SaveGameSerializer.Restore(highVisual, SaveValidationMode.Standard));

            // Off-by-1 lower visual sum rejected in StrictProduction.
            GameSaveData lowVisual = JsonSerializer.Deserialize<GameSaveData>(validJson)!;
            lowVisual.VisualCellRemaining[nonZeroIndex] -= 1L;
            Assert.Throws<InvalidOperationException>(() => SaveGameSerializer.Restore(lowVisual, SaveValidationMode.StrictProduction));

            // Controlled legacy/approximation path: empty VisualCellRemaining accepted in StrictProduction
            // and reconstructed via ExcavateExact to match the exact authoritative ledger remaining.
            string legacyJson = SaveGameSerializer.CaptureJson(sim, null, null);
            GameSimulation restoredLegacy = SaveGameSerializer.RestoreJson(legacyJson, SaveValidationMode.StrictProduction);
            GemDensityField reconstructed = CreateChamberField(ChamberId.Vault);
            ulong chamberExtracted = GemCatalog.GetChamber(ChamberId.Vault).TotalGems - restoredLegacy.Vault.Remaining(ChamberId.Vault);
            reconstructed.ExcavateExact(Vector3.zero, 30f, chamberExtracted);
            Assert.AreEqual(restoredLegacy.Vault.Remaining(ChamberId.Vault), (ulong)reconstructed.RemainingCount);
        }

        private static GemDensityField CreateChamberField(ChamberId chamber)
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
            return new GemDensityField(density);
        }

        private static long Sum(long[] values)
        {
            long total = 0L;
            for (int i = 0; i < values.Length; i++)
            {
                total += values[i];
            }

            return total;
        }

        private static void BuyAvailableUpgrades(GameSimulation sim)
        {
            for (int i = 1; i < EconomyCatalog.ToolCount; i++)
            {
                var tool = (ToolId)i;
                if (sim.Economy.CanPurchaseTool(tool))
                {
                    sim.Economy.TryPurchaseTool(tool);
                }
            }

            while (sim.Economy.CanPurchaseNextBag())
            {
                sim.Economy.TryPurchaseNextBag();
            }
        }

        private static ToolId HighestOwnedTool(GameSimulation sim)
        {
            for (int i = EconomyCatalog.ToolCount - 1; i >= 0; i--)
            {
                if (sim.Economy.OwnsTool((ToolId)i))
                {
                    return (ToolId)i;
                }
            }

            return ToolId.BareHands;
        }
    }
}
