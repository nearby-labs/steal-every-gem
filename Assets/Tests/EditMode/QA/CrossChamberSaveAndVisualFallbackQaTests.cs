#nullable enable

using System;
using System.Text.Json;
using NUnit.Framework;
using StealEveryGem.PlayableCore;
using StealEveryGem.World.SpikeGemRender;
using UnityEngine;

namespace StealEveryGem.Tests.QA
{
    public sealed class CrossChamberSaveAndVisualFallbackQaTests
    {
        [Test]
        public void CrossChamberSaveLoad_StrongroomAndHoardStatesContinueDeterministicallyTickForTick()
        {
            var sim = new GameSimulation();
            EquipOwnedUpTo(sim, ToolId.NetLauncher, bagIndex: 14);
            FenceChamberAndDescend(sim, ChamberId.Vault);
            Assert.AreEqual(ChamberId.Strongroom, sim.CurrentChamber);

            // Cut a playable Vault facet to verify facet state survives cross-chamber save/load.
            sim.RestoreProgression(ChamberId.Strongroom, 1_000_000L, 1_000_000UL, 10UL, 10UL, 0UL, 0);
            FacetDefinition firstFacet = FacetCatalog.Facets[0];
            Assert.IsTrue(sim.TryCutFacet(firstFacet));

            // Fire Bucket and NetLauncher to populate per-tool cooldowns & fractional accumulators.
            Assert.IsTrue(sim.Economy.TryEquip(ToolId.Bucket));
            Assert.Greater(sim.ExtractBurst(), 0UL);
            Assert.IsTrue(sim.Economy.TryEquip(ToolId.NetLauncher));
            Assert.Greater(sim.ExtractBurst(), 0UL);
            sim.Tick(17);

            var strongroomField = new GemDensityField(CreateVerticalSliceChamberSettings(ChamberId.Strongroom));
            strongroomField.ExcavateCircle(new Vector3(0.5f, 0f, -0.4f), 1.8f, 5_000L);
            long[] visualSnapshot = strongroomField.CreateRemainingCountSnapshot();

            string savedJson = SaveGameSerializer.CaptureJson(sim, new PlayerSaveTransform { X = 1f, Y = 0.08f, Z = 9f, YawDegrees = 180f, PitchDegrees = -4f }, visualSnapshot);
            GameSimulation restored = SaveGameSerializer.RestoreJson(savedJson);

            // Re-capturing immediately must produce identical JSON.
            GameSaveData parsed = JsonSerializer.Deserialize<GameSaveData>(savedJson)!;
            Assert.AreEqual(savedJson, SaveGameSerializer.CaptureJson(restored, parsed.PlayerTransform, parsed.VisualCellRemaining));
            Assert.AreEqual(ChamberId.Strongroom, restored.CurrentChamber);
            Assert.IsTrue(restored.Facets.IsCut(firstFacet));
            Assert.AreEqual(sim.MicrosecondsUntilNextBurstUse, restored.MicrosecondsUntilNextBurstUse);

            // Continue simulating both original and restored through cooldown expiry and Hoard descent: must stay identical!
            for (int step = 0; step < 320; step++)
            {
                sim.Tick(1);
                restored.Tick(1);
                if (step % 30 == 0)
                {
                    Assert.AreEqual(sim.ExtractBurst(), restored.ExtractBurst(), $"Mismatch at step {step}");
                }
            }

            Assert.AreEqual(sim.Economy.BagTotal, restored.Economy.BagTotal);
            Assert.AreEqual(sim.Vault.Remaining(ChamberId.Strongroom), restored.Vault.Remaining(ChamberId.Strongroom));
            Assert.AreEqual(sim.LifetimeExtractedGems, restored.LifetimeExtractedGems);
            Assert.AreEqual(sim.CaratBalance, restored.CaratBalance);
        }

        [Test]
        public void VisualCellIncompatibility_CrossChamberSnapshotsRejectAtomicallyAndFallbackMatchesLedger()
        {
            var vaultField = new GemDensityField(CreateVerticalSliceChamberSettings(ChamberId.Vault));
            var strongroomField = new GemDensityField(CreateVerticalSliceChamberSettings(ChamberId.Strongroom));
            var hoardField = new GemDensityField(CreateVerticalSliceChamberSettings(ChamberId.Hoard));

            long[] strongroomSnapshot = strongroomField.CreateRemainingCountSnapshot();
            long[] hoardSnapshot = hoardField.CreateRemainingCountSnapshot();

            // Larger-chamber visual snapshots must be rejected atomically by smaller-chamber fields.
            long vaultBefore = vaultField.RemainingCount;
            Assert.Throws<ArgumentOutOfRangeException>(() => vaultField.RestoreRemainingCounts(strongroomSnapshot));
            Assert.AreEqual(vaultBefore, vaultField.RemainingCount);
            CollectionAssert.IsEmpty(GemDensityFieldValidation.Validate(vaultField));

            long strongroomBefore = strongroomField.RemainingCount;
            Assert.Throws<ArgumentOutOfRangeException>(() => strongroomField.RestoreRemainingCounts(hoardSnapshot));
            Assert.AreEqual(strongroomBefore, strongroomField.RemainingCount);
            CollectionAssert.IsEmpty(GemDensityFieldValidation.Validate(strongroomField));

            // Mismatched chunk-grid snapshot (8x8 spike = 4096 cells vs 4x3 slice = 768 cells) rejected atomically.
            var spikeField = new GemDensityField(GemDensityFieldSettings.CreateVaultSpike());
            Assert.Throws<ArgumentException>(() => strongroomField.RestoreRemainingCounts(spikeField.CreateRemainingCountSnapshot()));
            Assert.AreEqual(strongroomBefore, strongroomField.RemainingCount);

            // Fallback excavation (matching VerticalSliceGameController.RebuildVisualFieldForLoadedProgress)
            // must remove exact chamber ledger delta for Vault (1M), Strongroom (10M), and Hoard (100M).
            VerifyFallbackExcavationMatchesDelta(ChamberId.Vault, 345_678L);
            VerifyFallbackExcavationMatchesDelta(ChamberId.Strongroom, 4_321_987L);
            VerifyFallbackExcavationMatchesDelta(ChamberId.Hoard, 37_654_321L);
        }

        [Test]
        public void CorruptMixedChamberSaves_RejectInvalidArraysUnknownFacetsAndClampLegacyBurstArrays()
        {
            var sim = new GameSimulation();
            string baselineJson = SaveGameSerializer.CaptureJson(sim);

            // Unknown, duplicate, and locked CutFacetIds must all be rejected.
            AssertMutationThrows(baselineJson, d => d.CutFacetIds = new[] { "nonexistent_facet_id" });
            AssertMutationThrows(baselineJson, d => d.CutFacetIds = new[] { FacetCatalog.Facets[0].Id, FacetCatalog.Facets[0].Id });

            // Tool-locked facet (requires Bucket while only BareHands owned) must be rejected.
            FacetDefinition? toolLockedFacet = null;
            foreach (FacetDefinition facet in FacetCatalog.Facets)
            {
                if (facet.Stone.RequiredTool.HasValue && facet.Stone.Board == FacetBoardId.Vault)
                {
                    toolLockedFacet = facet;
                    break;
                }
            }

            Assert.IsNotNull(toolLockedFacet);
            AssertMutationThrows(baselineJson, d => d.CutFacetIds = new[] { toolLockedFacet!.Id });

            // Mixed/corrupt chamber remaining arrays must be rejected.
            AssertMutationThrows(baselineJson, d => d.CurrentChamber = 99);
            AssertMutationThrows(baselineJson, d => d.StrongroomRemaining = new ulong[5]);
            AssertMutationThrows(baselineJson, d => d.HoardRemaining = Array.Empty<ulong>());
            AssertMutationThrows(baselineJson, d =>
            {
                ulong[] mixed = (ulong[])d.StrongroomRemaining.Clone();
                mixed[(int)GemTypeId.Sapphire] = 1UL;
                d.StrongroomRemaining = mixed;
            });
            AssertMutationThrows(baselineJson, d =>
            {
                ulong[] overpopulated = (ulong[])d.StrongroomRemaining.Clone();
                overpopulated[(int)GemTypeId.Topaz] = GemCatalog.Get(GemTypeId.Topaz).Count + 1UL;
                d.StrongroomRemaining = overpopulated;
            });
            AssertMutationThrows(baselineJson, d => d.CurrentChamber = (int)ChamberId.Strongroom);
            AssertMutationThrows(baselineJson, d => d.BurstAccumulatorMicroGems = new long[1]);
            AssertMutationThrows(baselineJson, d => d.NextBurstUseMicroseconds = new long[EconomyCatalog.ToolCount - 1]);

            string visualJson = SaveGameSerializer.CaptureJson(sim, null, new long[768]);
            AssertMutationThrows(visualJson, d => d.VisualCellChamber = (int)ChamberId.Strongroom);
            AssertMutationThrows(visualJson, d => d.VisualCellTotalVirtualGems = 1UL);
            AssertMutationThrows(visualJson, d =>
            {
                foreach (GemDefinition layer in GemCatalog.GetChamber(ChamberId.Vault).Layers)
                {
                    d.FencedCounts[(int)layer.Id] = layer.Count;
                }

                d.CurrentChamber = (int)ChamberId.Strongroom;
                d.VisualCellChamber = -1;
                d.VisualCellTotalVirtualGems = 0UL;
            });

            // Legacy v1 saves with empty BurstAccumulatorMicroGems / NextBurstUseMicroseconds / null CutFacetIds load cleanly.
            GameSaveData legacy = JsonSerializer.Deserialize<GameSaveData>(baselineJson)!;
            legacy.BurstAccumulatorMicroGems = Array.Empty<long>();
            legacy.NextBurstUseMicroseconds = Array.Empty<long>();
            legacy.CutFacetIds = null!;
            GameSimulation restoredLegacy = SaveGameSerializer.Restore(legacy);
            Assert.AreEqual(0L, restoredLegacy.MicrosecondsUntilNextBurstUse);

            // Negative burst cooldown / accumulator entries are safely clamped to 0 (never underflow cooldown).
            GameSaveData negativeBurst = JsonSerializer.Deserialize<GameSaveData>(baselineJson)!;
            negativeBurst.BurstAccumulatorMicroGems = new long[EconomyCatalog.ToolCount];
            negativeBurst.NextBurstUseMicroseconds = new long[EconomyCatalog.ToolCount];
            negativeBurst.BurstAccumulatorMicroGems[0] = -5_000_000L;
            negativeBurst.NextBurstUseMicroseconds[0] = -999_999L;
            GameSimulation restoredNeg = SaveGameSerializer.Restore(negativeBurst);
            Assert.AreEqual(0L, restoredNeg.MicrosecondsUntilNextBurstUse);
            Assert.AreEqual(3UL, restoredNeg.ExtractBurst());
        }

        private static void VerifyFallbackExcavationMatchesDelta(ChamberId chamber, long extracted)
        {
            var field = new GemDensityField(CreateVerticalSliceChamberSettings(chamber));
            long initial = field.InitialCount;
            Assert.AreEqual((long)GemCatalog.GetChamber(chamber).TotalGems, initial);

            GemExcavationResult result = field.ExcavateCircle(Vector3.zero, 30f, extracted);
            Assert.AreEqual(extracted, result.RemovedCount);
            Assert.AreEqual(initial - extracted, field.RemainingCount);
            CollectionAssert.IsEmpty(GemDensityFieldValidation.Validate(field));
        }

        private static void AssertMutationThrows(string json, Action<GameSaveData> mutate)
        {
            GameSaveData data = JsonSerializer.Deserialize<GameSaveData>(json)!;
            mutate(data);
            Assert.Catch<Exception>(() => SaveGameSerializer.Restore(data));
        }

        private static void FenceChamberAndDescend(GameSimulation sim, ChamberId chamber)
        {
            var clear = new GemCountSet();
            sim.Vault.ExtractInto(chamber, sim.Vault.Remaining(chamber), clear);
            sim.Economy.FencedCounts.Add(clear);
            Assert.IsTrue(sim.TryDescend());
        }

        private static void EquipOwnedUpTo(GameSimulation simulation, ToolId highestOwned, int bagIndex)
        {
            var ownership = new bool[EconomyCatalog.ToolCount];
            for (int i = 0; i <= (int)highestOwned; i++)
            {
                ownership[i] = true;
            }

            simulation.Economy.RestoreProgress(bagIndex, ownership, highestOwned);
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
