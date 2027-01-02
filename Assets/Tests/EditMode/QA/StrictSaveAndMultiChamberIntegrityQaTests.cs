using System;
using System.Text.Json;
using NUnit.Framework;
using StealEveryGem.PlayableCore;
using StealEveryGem.VerticalSlice;
using StealEveryGem.World.SpikeGemRender;

namespace StealEveryGem.Tests.QA
{
    public sealed class StrictSaveAndMultiChamberIntegrityQaTests
    {
        [Test]
        public void PerToolBurstAccumulatorAndCooldown_PersistAcrossSaveLoadAndDescentWithoutCrossToolLeakage()
        {
            var sim = new GameSimulation();

            // Excavate Vault down to Diamond (hardest Vault layer, hardness 5) so BareHands yields fractional micro-gems.
            sim.Economy.RestoreWallet(1_000_000L, 1_000_000L);
            Assert.IsTrue(sim.Economy.TryPurchaseTool(ToolId.Bucket));
            DrainLayerToExpose(sim, ChamberId.Vault, GemTypeId.Diamond);

            // BareHands on Diamond: power 1 vs hardness 5 => 15% of 3M = 450,000 micro-gems (fractional, < 1 gem) + cooldown set.
            Assert.IsTrue(sim.Economy.TryEquip(ToolId.BareHands));
            ulong bareClick1 = sim.ExtractBurst();
            Assert.AreEqual(0UL, bareClick1);
            Assert.Greater(sim.MicrosecondsUntilNextBurstUse, 0L, "BareHands must be on cooldown even after fractional click.");

            // Immediate retry during cooldown must be blocked (no cooldown bypass).
            Assert.AreEqual(0UL, sim.ExtractBurst());

            // Switching to Bucket must NOT inherit BareHands cooldown or fractional accumulator.
            Assert.IsTrue(sim.Economy.TryEquip(ToolId.Bucket));
            Assert.AreEqual(0L, sim.MicrosecondsUntilNextBurstUse, "Switching tools must not leak BareHands cooldown to Bucket.");
            ulong bucketClick = sim.ExtractBurst();
            Assert.Greater(bucketClick, 0UL, "Bucket must extract independently while BareHands is on cooldown.");
            long bucketCooldownBeforeSave = sim.MicrosecondsUntilNextBurstUse;
            Assert.Greater(bucketCooldownBeforeSave, 0L);

            // Save and restore in StrictProduction mode — both tools' state must survive identically.
            string json = SaveGameSerializer.CaptureJson(sim);
            GameSimulation restored = SaveGameSerializer.RestoreJson(json, SaveValidationMode.StrictProduction);

            Assert.AreEqual(ToolId.Bucket, restored.Economy.EquippedTool);
            Assert.AreEqual(bucketCooldownBeforeSave, restored.MicrosecondsUntilNextBurstUse);
            Assert.AreEqual(0UL, restored.ExtractBurst(), "Reloading must not reset Bucket cooldown.");

            Assert.IsTrue(restored.Economy.TryEquip(ToolId.BareHands));
            Assert.Greater(restored.MicrosecondsUntilNextBurstUse, 0L, "Reloading must preserve BareHands cooldown.");

            // Advance past BareHands cooldown: 2 more clicks on Diamond should cross 1,000,000 micro-gems (450k + 450k + 450k = 1.35M -> 1 gem).
            AdvancePastCooldown(restored);
            Assert.AreEqual(0UL, restored.ExtractBurst(), "Second BareHands click reaches 900k micro-gems (< 1M).");
            AdvancePastCooldown(restored);
            Assert.AreEqual(1UL, restored.ExtractBurst(), "Third BareHands click crosses 1M micro-gems using persisted fractional state.");

            // Fresh new game must have zeroed accumulators and zero cooldowns.
            var fresh = new GameSimulation();
            Assert.AreEqual(0L, fresh.MicrosecondsUntilNextBurstUse);
            Assert.Greater(fresh.ExtractBurst(), 0UL, "New game must start with clean tool cooldown state.");
        }

        [Test]
        public void BurstAccumulatorOverflowAndInstantGemFabrication_RejectedInStandardAndStrictModes()
        {
            var sim = new GameSimulation();
            GameSaveData overCap = JsonSerializer.Deserialize<GameSaveData>(SaveGameSerializer.CaptureJson(sim))!;
            overCap.BurstAccumulatorMicroGems[(int)ToolId.BareHands] = GameSimulation.MicroGemsPerGem;

            Assert.Throws<InvalidOperationException>(() => SaveGameSerializer.Restore(overCap, SaveValidationMode.Standard));
            Assert.Throws<InvalidOperationException>(() => SaveGameSerializer.Restore(overCap, SaveValidationMode.StrictProduction));

            GameSaveData overflowExploit = JsonSerializer.Deserialize<GameSaveData>(SaveGameSerializer.CaptureJson(sim))!;
            overflowExploit.BurstAccumulatorMicroGems[(int)ToolId.BareHands] = long.MaxValue;

            Assert.Throws<InvalidOperationException>(() => SaveGameSerializer.Restore(overflowExploit, SaveValidationMode.Standard));
            Assert.Throws<InvalidOperationException>(() => SaveGameSerializer.Restore(overflowExploit, SaveValidationMode.StrictProduction));
        }

        [Test]
        public void StrictProductionRestore_RejectsNegativeHoldToolAndFutureTimeTravelBurstArrays()
        {
            var sim = new GameSimulation();

            GameSaveData negativeAcc = CloneSave(sim);
            negativeAcc.BurstAccumulatorMicroGems[(int)ToolId.BareHands] = -1L;
            Assert.Throws<InvalidOperationException>(() => SaveGameSerializer.Restore(negativeAcc, SaveValidationMode.StrictProduction));

            GameSaveData negativeCooldown = CloneSave(sim);
            negativeCooldown.NextBurstUseMicroseconds[(int)ToolId.BareHands] = -100L;
            Assert.Throws<InvalidOperationException>(() => SaveGameSerializer.Restore(negativeCooldown, SaveValidationMode.StrictProduction));

            GameSaveData holdToolAcc = CloneSave(sim);
            holdToolAcc.BurstAccumulatorMicroGems[(int)ToolId.GemVac] = 500L;
            Assert.Throws<InvalidOperationException>(() => SaveGameSerializer.Restore(holdToolAcc, SaveValidationMode.StrictProduction));

            GameSaveData holdToolCooldown = CloneSave(sim);
            holdToolCooldown.NextBurstUseMicroseconds[(int)ToolId.GemVac] = 500L;
            Assert.Throws<InvalidOperationException>(() => SaveGameSerializer.Restore(holdToolCooldown, SaveValidationMode.StrictProduction));

            GameSaveData futureCooldown = CloneSave(sim);
            futureCooldown.NextBurstUseMicroseconds[(int)ToolId.BareHands] = 100_000_000L;
            Assert.Throws<InvalidOperationException>(() => SaveGameSerializer.Restore(futureCooldown, SaveValidationMode.StrictProduction));

            GameSaveData elapsedOverflow = CloneSave(sim);
            elapsedOverflow.ElapsedMicroseconds = long.MaxValue - 1L;
            elapsedOverflow.NextBurstUseMicroseconds[(int)ToolId.BareHands] = long.MaxValue;
            Assert.Throws<InvalidOperationException>(() => SaveGameSerializer.Restore(elapsedOverflow, SaveValidationMode.StrictProduction));
        }

        [Test]
        public void StrictProductionRestore_EnforcesWalletCaratLifetimeAndToolOwnershipInvariants()
        {
            var sim = new GameSimulation();

            // 1. WalletCents > LifetimeFencedCents
            GameSaveData fabricatedWallet = CloneSave(sim);
            fabricatedWallet.WalletCents = 500_000L;
            fabricatedWallet.LifetimeFencedCents = 0L;
            Assert.Throws<InvalidOperationException>(() => SaveGameSerializer.Restore(fabricatedWallet, SaveValidationMode.StrictProduction));

            // 2. CaratBalance > LifetimeCaratsEarned
            GameSaveData fabricatedCarats = CloneSave(sim);
            fabricatedCarats.CaratBalance = 10UL;
            fabricatedCarats.LifetimeCaratsEarned = 5UL;
            Assert.Throws<InvalidOperationException>(() => SaveGameSerializer.Restore(fabricatedCarats, SaveValidationMode.StrictProduction));

            // 3. CaratBalance + Facets.CaratsSpent > LifetimeCaratsEarned (double-spend)
            FacetDefinition firstFacet = FacetCatalog.Facets[0];
            GameSaveData doubleSpentCarats = CloneSave(sim);
            doubleSpentCarats.LifetimeCaratsEarned = firstFacet.CostCarats;
            doubleSpentCarats.CaratBalance = firstFacet.CostCarats;
            doubleSpentCarats.CutFacetIds = new[] { firstFacet.Id };
            Assert.Throws<InvalidOperationException>(() => SaveGameSerializer.Restore(doubleSpentCarats, SaveValidationMode.StrictProduction));

            // 4. CaratBalance + CaratsSpent ulong overflow
            GameSaveData caratOverflow = CloneSave(sim);
            caratOverflow.LifetimeCaratsEarned = ulong.MaxValue;
            caratOverflow.CaratBalance = ulong.MaxValue;
            caratOverflow.CutFacetIds = new[] { firstFacet.Id };
            Assert.Throws<InvalidOperationException>(() => SaveGameSerializer.Restore(caratOverflow, SaveValidationMode.StrictProduction));

            // 5. LifetimeExtractedGems mismatch
            GameSaveData wrongLifetimeExtracted = CloneSave(sim);
            wrongLifetimeExtracted.LifetimeExtractedGems = 999UL;
            Assert.Throws<InvalidOperationException>(() => SaveGameSerializer.Restore(wrongLifetimeExtracted, SaveValidationMode.StrictProduction));

            // 6. Missing BareHands ownership
            GameSaveData missingBareHands = CloneSave(sim);
            missingBareHands.OwnedTools[(int)ToolId.BareHands] = false;
            missingBareHands.OwnedTools[(int)ToolId.Bucket] = true;
            missingBareHands.EquippedTool = (int)ToolId.Bucket;
            Assert.Throws<InvalidOperationException>(() => SaveGameSerializer.Restore(missingBareHands, SaveValidationMode.StrictProduction));

            // 7. Non-sequential tool ownership (owns Suitcase without Bucket)
            GameSaveData skippedTool = CloneSave(sim);
            skippedTool.OwnedTools[(int)ToolId.Bucket] = false;
            skippedTool.OwnedTools[(int)ToolId.Suitcase] = true;
            Assert.Throws<InvalidOperationException>(() => SaveGameSerializer.Restore(skippedTool, SaveValidationMode.StrictProduction));

            // 8. Chamber-gated tool owned in earlier chamber (LaserPointer requires Strongroom)
            GameSaveData prematureTool = CloneSave(sim);
            for (int i = 0; i <= (int)ToolId.LaserPointer; i++)
            {
                prematureTool.OwnedTools[i] = true;
            }
            Assert.Throws<InvalidOperationException>(() => SaveGameSerializer.Restore(prematureTool, SaveValidationMode.StrictProduction));
        }

        [Test]
        public void MultiChamberProgression_CarriedBagBlocksHatchAndFullRunPassesStrictProductionSaveLoad()
        {
            var sim = new GameSimulation();
            using var composition = new VerticalSliceRuntimeComposition(sim, includeFoundationCatalogs: false);

            // Legitimately excavate Vault, leaving last gems in bag before fencing.
            ExcavateAndFenceChamber(sim, ChamberId.Vault, leaveLastBagUnfenced: true);
            Assert.IsTrue(sim.Vault.IsExcavated(ChamberId.Vault));
            Assert.Greater(sim.Economy.BagTotal, 0UL);
            Assert.IsFalse(sim.IsHatchOpen(ChamberId.Vault), "Hatch must stay sealed while Vault gems remain unfenced in bag.");
            Assert.IsFalse(sim.TryDescend(), "Descent must be blocked while Vault gems remain in bag.");

            Assert.AreEqual(sim.Economy.BagTotal, VerticalSliceHudPresenter.UnfencedGemsInCurrentChamber(sim));
            Assert.IsFalse(VerticalSliceHudPresenter.IsHeistComplete(sim));

            // Save & restore in StrictProduction with carried bag + matching visual snapshot.
            GemDensityFieldSettings vaultConfig = GemDensityFieldSettings.CreateVaultSpike();
            vaultConfig.TotalVirtualGems = (long)GemCatalog.GetChamber(ChamberId.Vault).TotalGems;
            var vaultField = new GemDensityField(vaultConfig);
            ulong vaultExtracted = GemCatalog.GetChamber(ChamberId.Vault).TotalGems - sim.Vault.Remaining(ChamberId.Vault);
            vaultField.ExcavateExact(UnityEngine.Vector3.zero, 30f, vaultExtracted);
            long[] visualSnapshot = vaultField.CreateRemainingCountSnapshot();
            string midJson = SaveGameSerializer.CaptureJson(sim, new PlayerSaveTransform { X = 1f, Y = 2f, Z = 3f }, visualSnapshot);
            GameSimulation restoredMid = SaveGameSerializer.RestoreJson(midJson, SaveValidationMode.StrictProduction);
            Assert.AreEqual(sim.Economy.BagTotal, restoredMid.Economy.BagTotal);
            Assert.IsFalse(restoredMid.IsHatchOpen(ChamberId.Vault));

            // Fence remaining bag -> hatch opens -> descend to Strongroom -> buy Strongroom tool -> cut a FACET.
            restoredMid.FenceBag();
            Assert.IsTrue(restoredMid.IsHatchOpen(ChamberId.Vault));
            Assert.IsTrue(restoredMid.TryDescend());
            Assert.AreEqual(ChamberId.Strongroom, restoredMid.CurrentChamber);

            // Confirm Strongroom/Hoard tools were not owned before descending, then cut a FACET and excavate Strongroom.
            Assert.IsFalse(restoredMid.Economy.OwnsTool(ToolId.NetLauncher), "Strongroom tool must not be owned before descending.");
            FacetDefinition facet = FacetCatalog.Facets[0];
            Assert.IsTrue(restoredMid.TryCutFacet(facet), "Expected to cut first FACET with legitimately earned carats.");

            // Complete Strongroom (which legitimately buys Strongroom tools up through TubeLance), then verify StrictProduction save/load.
            ExcavateAndFenceChamber(restoredMid, ChamberId.Strongroom, leaveLastBagUnfenced: false);
            BuyAvailableUpgrades(restoredMid);
            Assert.IsTrue(restoredMid.Economy.OwnsTool(ToolId.TubeLance), "Expected Strongroom progression to unlock and purchase TubeLance.");
            Assert.IsFalse(restoredMid.Economy.OwnsTool(ToolId.LaserPointer), "Hoard tool must remain locked in Strongroom.");

            string strongroomJson = SaveGameSerializer.CaptureJson(restoredMid);
            GameSimulation restoredStrongroom = SaveGameSerializer.RestoreJson(strongroomJson, SaveValidationMode.StrictProduction);
            Assert.AreEqual(ChamberId.Strongroom, restoredStrongroom.CurrentChamber);
            Assert.IsTrue(restoredStrongroom.Facets.IsCut(facet));

            // Descend to Hoard -> complete Hoard -> verify 111M conservation & completion.
            Assert.IsTrue(restoredStrongroom.TryDescend());
            Assert.AreEqual(ChamberId.Hoard, restoredStrongroom.CurrentChamber);
            ExcavateAndFenceChamber(restoredStrongroom, ChamberId.Hoard, leaveLastBagUnfenced: false);
            BuyAvailableUpgrades(restoredStrongroom);
            Assert.IsTrue(restoredStrongroom.Economy.OwnsTool(ToolId.LaserPointer), "Expected Hoard progression to unlock and purchase LaserPointer.");

            ulong totalWorldGems = GemCatalog.GetChamber(ChamberId.Vault).TotalGems
                + GemCatalog.GetChamber(ChamberId.Strongroom).TotalGems
                + GemCatalog.GetChamber(ChamberId.Hoard).TotalGems;
            Assert.AreEqual(totalWorldGems, restoredStrongroom.Economy.FencedCounts.Total);
            Assert.AreEqual(totalWorldGems, restoredStrongroom.LifetimeExtractedGems);
            Assert.IsFalse(restoredStrongroom.TryDescend(), "Cannot descend past Hoard.");

            string finalJson = SaveGameSerializer.CaptureJson(restoredStrongroom);
            GameSimulation restoredFinal = SaveGameSerializer.RestoreJson(finalJson, SaveValidationMode.StrictProduction);
            Assert.IsTrue(VerticalSliceHudPresenter.IsHeistComplete(restoredFinal), "Completion must trigger once all three chambers (111M gems) are fenced.");
        }

        [Test]
        public void DeterministicCrashAndExploitInputs_NonFiniteTransformNegativeAndOverflowRejected()
        {
            var sim = new GameSimulation();

            // Non-finite PlayerTransform coordinates rejected in both modes.
            float[] badFloats = { float.NaN, float.PositiveInfinity, float.NegativeInfinity };
            foreach (float bad in badFloats)
            {
                GameSaveData badX = CloneSave(sim);
                badX.PlayerTransform = new PlayerSaveTransform { X = bad };
                Assert.Throws<InvalidOperationException>(() => SaveGameSerializer.Restore(badX, SaveValidationMode.Standard));

                GameSaveData badPitch = CloneSave(sim);
                badPitch.PlayerTransform = new PlayerSaveTransform { PitchDegrees = bad };
                Assert.Throws<InvalidOperationException>(() => SaveGameSerializer.Restore(badPitch, SaveValidationMode.StrictProduction));
            }

            // Negative elapsed time rejected.
            GameSaveData negativeElapsed = CloneSave(sim);
            negativeElapsed.ElapsedMicroseconds = -1L;
            Assert.Throws<ArgumentOutOfRangeException>(() => SaveGameSerializer.Restore(negativeElapsed, SaveValidationMode.StrictProduction));

            // Negative visual cell count rejected.
            GameSaveData negativeVisual = CloneSave(sim);
            negativeVisual.VisualCellRemaining = new long[] { 10, -1, 5 };
            negativeVisual.VisualCellChamber = (int)ChamberId.Vault;
            negativeVisual.VisualCellTotalVirtualGems = GemCatalog.GetChamber(ChamberId.Vault).TotalGems;
            Assert.Throws<InvalidOperationException>(() => SaveGameSerializer.Restore(negativeVisual, SaveValidationMode.StrictProduction));

            // Visual cell sum exceeding chamber total rejected.
            GameSaveData overVisual = CloneSave(sim);
            overVisual.VisualCellRemaining = new long[] { (long)GemCatalog.GetChamber(ChamberId.Vault).TotalGems, 1L };
            overVisual.VisualCellChamber = (int)ChamberId.Vault;
            overVisual.VisualCellTotalVirtualGems = GemCatalog.GetChamber(ChamberId.Vault).TotalGems;
            Assert.Throws<InvalidOperationException>(() => SaveGameSerializer.Restore(overVisual, SaveValidationMode.StrictProduction));

            // ulong wraparound in gem conservation rejected.
            GameSaveData wraparound = CloneSave(sim);
            wraparound.VaultRemaining[(int)GemTypeId.Ruby] = 1UL;
            wraparound.BagCounts[(int)GemTypeId.Ruby] = ulong.MaxValue;
            Assert.Throws<InvalidOperationException>(() => SaveGameSerializer.Restore(wraparound, SaveValidationMode.StrictProduction));
        }

        private static GameSaveData CloneSave(GameSimulation sim)
        {
            return JsonSerializer.Deserialize<GameSaveData>(SaveGameSerializer.CaptureJson(sim))!;
        }

        private static void AdvancePastCooldown(GameSimulation sim)
        {
            while (sim.MicrosecondsUntilNextBurstUse > 0L)
            {
                sim.Tick(1);
            }
        }

        private static void DrainLayerToExpose(GameSimulation sim, ChamberId chamber, GemTypeId targetExposed)
        {
            // Legitimately drain earlier layers by upgrading bags and using Bucket/GemVac, or direct extraction + fencing.
            var buffer = new GemCountSet();
            while (sim.Vault.GetExposedType(chamber) != targetExposed)
            {
                GemTypeId? exposed = sim.Vault.GetExposedType(chamber);
                Assert.IsTrue(exposed.HasValue);
                ulong toTake = Math.Min(sim.Vault.Remaining(chamber, exposed.Value), sim.Economy.RemainingBagCapacity);
                if (toTake == 0UL)
                {
                    sim.FenceBag();
                    continue;
                }

                // Use real ExtractBurst / Hold ticks by equipping best available tool, or fast-forward via legitimate simulation ticks.
                // To stay 100% consistent with StrictProduction (LifetimeExtractedGems, WalletCents, Carats), use real simulation ticks.
                if (sim.Economy.CanPurchaseNextBag())
                {
                    sim.Economy.TryPurchaseNextBag();
                }

                if (sim.Economy.OwnsTool(ToolId.GemVac))
                {
                    sim.Economy.TryEquip(ToolId.GemVac);
                    sim.SetToolActive(true);
                    sim.Tick(60);
                    sim.SetToolActive(false);
                }
                else
                {
                    sim.Economy.TryEquip(ToolId.Bucket);
                    sim.ExtractBurst();
                    AdvancePastCooldown(sim);
                }

                if (sim.Economy.IsBagFull)
                {
                    sim.FenceBag();
                    if (sim.Economy.CanPurchaseTool(ToolId.Suitcase))
                    {
                        sim.Economy.TryPurchaseTool(ToolId.Suitcase);
                    }
                    if (sim.Economy.CanPurchaseTool(ToolId.GemVac))
                    {
                        sim.Economy.TryPurchaseTool(ToolId.GemVac);
                    }
                }
            }

            if (sim.Economy.BagTotal > 0UL)
            {
                sim.FenceBag();
            }
        }

        private static void ExcavateAndFenceChamber(GameSimulation sim, ChamberId chamber, bool leaveLastBagUnfenced)
        {
            // Upgrade bags and tools as wallet grows, then run real simulation ticks until chamber is excavated.
            while (!sim.Vault.IsExcavated(chamber))
            {
                BuyAvailableUpgrades(sim);
                ToolId best = HighestOwnedTool(sim);
                sim.Economy.TryEquip(best);
                if (EconomyCatalog.GetTool(best).UseMode == ToolUseMode.Hold)
                {
                    sim.SetToolActive(true);
                    sim.Tick(60);
                    sim.SetToolActive(false);
                }
                else
                {
                    sim.ExtractBurst();
                    AdvancePastCooldown(sim);
                }

                if (sim.Economy.IsBagFull && !sim.Vault.IsExcavated(chamber))
                {
                    sim.FenceBag();
                }
            }

            if (!leaveLastBagUnfenced && sim.Economy.BagTotal > 0UL)
            {
                sim.FenceBag();
            }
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
