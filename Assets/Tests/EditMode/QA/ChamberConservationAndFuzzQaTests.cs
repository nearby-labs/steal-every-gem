#nullable enable

using System;
using NUnit.Framework;
using StealEveryGem.Core.Random;
using StealEveryGem.PlayableCore;

namespace StealEveryGem.Tests.QA
{
    public sealed class ChamberConservationAndFuzzQaTests
    {
        [TestCase(101UL)]
        [TestCase(2027UL)]
        [TestCase(99991UL)]
        [TestCase(31415926UL)]
        [TestCase(7777777UL)]
        public void AdversarialHeistFuzz_PreservesExactConservationAcrossAllOperationsAndSaves(ulong seed)
        {
            var rng = new XorShift64Random(seed);
            var sim = new GameSimulation();
            long grantedCents = 0L;

            for (int step = 0; step < 400; step++)
            {
                int action = rng.NextInt32(0, 10);
                switch (action)
                {
                    case 0:
                    case 1:
                        sim.ExtractBurst();
                        break;
                    case 2:
                        sim.SetToolActive(rng.NextInt32(0, 2) == 1);
                        sim.Tick(rng.NextInt32(1, 90));
                        break;
                    case 3:
                        sim.FenceBag();
                        break;
                    case 4:
                        sim.Economy.TryPurchaseNextBag();
                        break;
                    case 5:
                    {
                        var candidate = (ToolId)rng.NextInt32(0, EconomyCatalog.ToolCount);
                        sim.Economy.TryPurchaseTool(candidate);
                        break;
                    }
                    case 6:
                    {
                        var candidate = (ToolId)rng.NextInt32(0, EconomyCatalog.ToolCount);
                        sim.Economy.TryEquip(candidate);
                        break;
                    }
                    case 7:
                        sim.TryDescend();
                        break;
                    case 8:
                    {
                        // Save/load mid-heist must preserve every conservation invariant.
                        string json = SaveGameSerializer.CaptureJson(sim);
                        sim = SaveGameSerializer.RestoreJson(json);
                        break;
                    }
                    case 9:
                    {
                        // Spend carats if available or advance ticks.
                        if (sim.CaratBalance > 0UL)
                        {
                            Assert.IsTrue(sim.TrySpendCarats(1UL));
                        }
                        else
                        {
                            sim.Tick(rng.NextInt32(1, 30));
                        }

                        break;
                    }
                }

                // Periodically inject modest funds to unlock tools/bags during fuzzing without violating conservation.
                if (step == 100 || step == 200 || step == 300)
                {
                    long bonus = 500_000L;
                    sim.Economy.RestoreWallet(sim.Economy.WalletCents + bonus, sim.Economy.LifetimeFencedCents);
                    grantedCents += bonus;
                }

                AssertAllConservationInvariants(sim, grantedCents, step, seed);
            }
        }

        [Test]
        public void ChamberDescent_RequiresExactCompleteFencingAndStopsAtHoard()
        {
            var sim = new GameSimulation();
            var scratch = new GemCountSet();

            // Excavate all 1,000,000 Vault gems into bag/scratch without fencing: hatch must remain closed.
            ulong extracted = sim.Vault.ExtractInto(ChamberId.Vault, 1_000_000UL, scratch);
            Assert.AreEqual(1_000_000UL, extracted);
            Assert.IsTrue(sim.Vault.IsExcavated(ChamberId.Vault));
            Assert.IsFalse(sim.IsHatchOpen(ChamberId.Vault));
            Assert.IsFalse(sim.TryDescend());

            // Fence 999,999 Vault gems: hatch must still remain closed.
            foreach (GemDefinition layer in GemCatalog.GetChamber(ChamberId.Vault).Layers)
            {
                sim.Economy.FencedCounts[layer.Id] = layer.Count;
            }

            sim.Economy.FencedCounts[GemTypeId.Diamond] -= 1UL;
            Assert.IsFalse(sim.IsHatchOpen(ChamberId.Vault));
            Assert.IsFalse(sim.TryDescend());

            // Fence the final Vault gem: hatch opens, descent to Strongroom succeeds.
            sim.Economy.FencedCounts[GemTypeId.Diamond] += 1UL;
            Assert.IsTrue(sim.IsHatchOpen(ChamberId.Vault));
            Assert.IsTrue(sim.TryDescend());
            Assert.AreEqual(ChamberId.Strongroom, sim.CurrentChamber);
            Assert.IsFalse(sim.TryDescend(), "Strongroom hatch must be closed until Strongroom is fenced.");

            // Fence all Strongroom gems -> descend to Hoard.
            foreach (GemDefinition layer in GemCatalog.GetChamber(ChamberId.Strongroom).Layers)
            {
                sim.Economy.FencedCounts[layer.Id] = layer.Count;
            }

            Assert.IsTrue(sim.TryDescend());
            Assert.AreEqual(ChamberId.Hoard, sim.CurrentChamber);

            // Even after fencing all Hoard gems, cannot descend past Hoard.
            foreach (GemDefinition layer in GemCatalog.GetChamber(ChamberId.Hoard).Layers)
            {
                sim.Economy.FencedCounts[layer.Id] = layer.Count;
            }

            Assert.IsTrue(sim.IsHatchOpen(ChamberId.Hoard));
            Assert.IsFalse(sim.TryDescend());
            Assert.AreEqual(ChamberId.Hoard, sim.CurrentChamber);
        }

        [Test]
        public void VaultLedger_TopDownLayerOrderIsExactForEveryChamber()
        {
            var vault = new VaultLedger();
            var extracted = new GemCountSet();

            foreach (ChamberDefinition chamber in GemCatalog.AllChambers)
            {
                ulong chamberExtractedTotal = 0UL;
                for (int layerIndex = 0; layerIndex < chamber.Layers.Count; layerIndex++)
                {
                    GemDefinition layer = chamber.Layers[layerIndex];
                    Assert.AreEqual(layer.Id, vault.GetExposedType(chamber.Id));
                    Assert.AreEqual(layerIndex, vault.GetExposedLayerIndex(chamber.Id));

                    ulong removed = vault.ExtractInto(chamber.Id, layer.Count, extracted);
                    Assert.AreEqual(layer.Count, removed);
                    Assert.AreEqual(layer.Count, extracted[layer.Id]);
                    Assert.AreEqual(layer.Count, extracted.Total, "Extracting exact layer count must not touch deeper layers.");
                    chamberExtractedTotal += removed;
                }

                Assert.AreEqual(chamber.TotalGems, chamberExtractedTotal);
                Assert.IsTrue(vault.IsExcavated(chamber.Id));
                Assert.IsNull(vault.GetExposedType(chamber.Id));
                Assert.AreEqual(-1, vault.GetExposedLayerIndex(chamber.Id));
                Assert.AreEqual(0UL, vault.ExtractInto(chamber.Id, 100UL, extracted));
            }
        }

        private static void AssertAllConservationInvariants(GameSimulation sim, long grantedCents, int step, ulong seed)
        {
            ulong grandTotal = 0UL;
            foreach (ChamberDefinition chamber in GemCatalog.AllChambers)
            {
                ulong chamberTotal = 0UL;
                foreach (GemDefinition layer in chamber.Layers)
                {
                    ulong inVault = sim.Vault.Remaining(chamber.Id, layer.Id);
                    ulong inBag = sim.Economy.BagCounts[layer.Id];
                    ulong fenced = sim.Economy.FencedCounts[layer.Id];
                    ulong sum = inVault + inBag + fenced;
                    Assert.AreEqual(
                        layer.Count,
                        sum,
                        $"Seed {seed} step {step}: gem conservation violated for {layer.Id} ({inVault} + {inBag} + {fenced} != {layer.Count}).");
                    chamberTotal += sum;
                }

                Assert.AreEqual(chamber.TotalGems, chamberTotal, $"Seed {seed} step {step}: chamber {chamber.Id} total mismatch.");
                grandTotal += chamberTotal;
                Assert.AreEqual(
                    sim.Economy.FencedTotalForChamber(chamber.Id) >= chamber.TotalGems,
                    sim.IsHatchOpen(chamber.Id),
                    $"Seed {seed} step {step}: hatch state mismatch for {chamber.Id}.");
            }

            Assert.AreEqual(111_000_000UL, grandTotal);
            Assert.LessOrEqual(sim.Economy.BagTotal, sim.Economy.BagCapacity, $"Seed {seed} step {step}: bag overfilled.");
            Assert.AreEqual(sim.Economy.BagCapacity - sim.Economy.BagTotal, sim.Economy.RemainingBagCapacity);
            Assert.GreaterOrEqual(sim.Economy.WalletCents, 0L);
            Assert.LessOrEqual(sim.Economy.WalletCents, sim.Economy.LifetimeFencedCents + grantedCents);
            Assert.AreEqual(
                sim.Economy.BagTotal + sim.Economy.FencedCounts.Total,
                sim.LifetimeExtractedGems,
                $"Seed {seed} step {step}: LifetimeExtractedGems diverged from Bag + Fenced.");
        }
    }
}
