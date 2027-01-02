#nullable enable

using System;
using System.Text.Json;
using NUnit.Framework;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Save;
using StealEveryGem.PlayableCore;

namespace StealEveryGem.Tests.QA
{
    public sealed class IntegrityAuditWave3QaTests
    {
        [Test]
        public void SaveRestore_RejectsCurrentChamberGemDuplicationMissingGemsAndWraparound()
        {
            string baselineJson = SaveGameSerializer.CaptureJson(new GameSimulation());

            // Duplication: Vault has full 300,000 Rubies AND bag also claims 10 Rubies.
            AssertSaveMutationThrows(baselineJson, d => d.BagCounts[(int)GemTypeId.Ruby] = 10UL);

            // Duplication via fenced counts: Vault full AND fenced claims 1,000 Rubies.
            AssertSaveMutationThrows(baselineJson, d => d.FencedCounts[(int)GemTypeId.Ruby] = 1_000UL);

            // Missing gems: Vault missing 1 Ruby with neither bag nor fenced holding it.
            AssertSaveMutationThrows(baselineJson, d => d.VaultRemaining[(int)GemTypeId.Ruby] -= 1UL);

            // Ulong wraparound spoof: VaultRemaining + BagCounts + FencedCounts overflows ulong.
            AssertSaveMutationThrows(baselineJson, d =>
            {
                d.BagIndex = EconomyCatalog.BagCount - 1;
                d.BagCounts[(int)GemTypeId.Ruby] = 1UL;
                d.FencedCounts[(int)GemTypeId.Ruby] = ulong.MaxValue;
            });
        }

        [Test]
        public void SaveRestore_RejectsPrematureFutureChamberExtractionOrFencing()
        {
            string baselineJson = SaveGameSerializer.CaptureJson(new GameSimulation());

            // Even with balanced conservation, Strongroom gems cannot be fenced while CurrentChamber == Vault.
            AssertSaveMutationThrows(baselineJson, d =>
            {
                d.StrongroomRemaining[(int)GemTypeId.Topaz] -= 100UL;
                d.FencedCounts[(int)GemTypeId.Topaz] += 100UL;
            });

            // Hoard gems cannot be in the player's bag while CurrentChamber == Vault.
            AssertSaveMutationThrows(baselineJson, d =>
            {
                d.HoardRemaining[(int)GemTypeId.Peridot] -= 5UL;
                d.BagCounts[(int)GemTypeId.Peridot] += 5UL;
            });
        }

        [Test]
        public void SaveRestore_RejectsBagOverCapacity()
        {
            string baselineJson = SaveGameSerializer.CaptureJson(new GameSimulation());

            // BagIndex 0 has capacity 30; placing 31 Rubies (even with conserved vault) must be rejected.
            AssertSaveMutationThrows(baselineJson, d =>
            {
                d.VaultRemaining[(int)GemTypeId.Ruby] -= 31UL;
                d.BagCounts[(int)GemTypeId.Ruby] = 31UL;
            });

            // Exact capacity (30 Rubies) with conserved vault must succeed.
            GameSaveData valid = JsonSerializer.Deserialize<GameSaveData>(baselineJson)!;
            valid.VaultRemaining[(int)GemTypeId.Ruby] -= 30UL;
            valid.BagCounts[(int)GemTypeId.Ruby] = 30UL;
            GameSimulation restored = SaveGameSerializer.Restore(valid);
            Assert.AreEqual(30UL, restored.Economy.BagTotal);
        }

        [Test]
        public void SaveRestore_AllowsExactFacetExpandedBagCapacityAndRejectsOneOver()
        {
            var sim = new GameSimulation();
            // Give enough carats to cut Vault bag hidden-pocket ring-0 facet (+15% bag capacity: 30 -> 34).
            sim.RestoreProgression(ChamberId.Vault, 0L, 1_000UL, 10UL, 10UL, 0UL, 0);
            Assert.IsTrue(FacetCatalog.TryGetFacet("vault.bag.hidden-pocket.1", out FacetDefinition bagFacet));
            Assert.IsTrue(sim.TryCutFacet(bagFacet));
            ulong expandedCapacity = sim.Economy.BagCapacity;
            Assert.Greater(expandedCapacity, 30UL);

            string json = SaveGameSerializer.CaptureJson(sim);

            // Exact expanded capacity succeeds.
            GameSaveData atCap = JsonSerializer.Deserialize<GameSaveData>(json)!;
            atCap.VaultRemaining[(int)GemTypeId.Ruby] -= expandedCapacity;
            atCap.BagCounts[(int)GemTypeId.Ruby] = expandedCapacity;
            GameSimulation restored = SaveGameSerializer.Restore(atCap);
            Assert.AreEqual(expandedCapacity, restored.Economy.BagTotal);

            // One gem over expanded capacity is rejected.
            AssertSaveMutationThrows(json, d =>
            {
                d.VaultRemaining[(int)GemTypeId.Ruby] -= expandedCapacity + 1UL;
                d.BagCounts[(int)GemTypeId.Ruby] = expandedCapacity + 1UL;
            });
        }

        [Test]
        public void SaveRestore_RejectsNegativeOrInflatedVisualCellCounts()
        {
            string baselineJson = SaveGameSerializer.CaptureJson(new GameSimulation());

            // Negative visual cell count.
            AssertSaveMutationThrows(baselineJson, d =>
            {
                d.VisualCellChamber = (int)ChamberId.Vault;
                d.VisualCellTotalVirtualGems = 1_000_000UL;
                d.VisualCellRemaining = new long[] { 100L, -1L };
            });

            // Visual cell sum exceeds Vault's 1,000,000 gems.
            AssertSaveMutationThrows(baselineJson, d =>
            {
                d.VisualCellChamber = (int)ChamberId.Vault;
                d.VisualCellTotalVirtualGems = 1_000_000UL;
                d.VisualCellRemaining = new long[] { 600_000L, 400_001L };
            });

            // Overflowing visual cell sum.
            AssertSaveMutationThrows(baselineJson, d =>
            {
                d.VisualCellChamber = (int)ChamberId.Vault;
                d.VisualCellTotalVirtualGems = 1_000_000UL;
                d.VisualCellRemaining = new long[] { long.MaxValue, long.MaxValue };
            });
        }

        [Test]
        public void HoldTool_MidTickBagFillDoesNotCarryOverLeftoverGemsAfterFencing()
        {
            // LaserPointer (3000/s = 50 gems/tick at 100% hardness, 27.5 gems/tick at 55% on Ruby).
            var sim = new GameSimulation();
            var ownership = new bool[EconomyCatalog.ToolCount];
            for (int i = 0; i < ownership.Length; i++)
            {
                ownership[i] = true;
            }

            // BagIndex 0 has capacity 30.
            sim.Economy.RestoreProgress(0, ownership, ToolId.LaserPointer);
            sim.SetToolActive(true);

            // Tick 1: 27.5 -> 27 gems extracted (bag 27/30).
            sim.Tick(1);
            Assert.AreEqual(27UL, sim.Economy.BagTotal);

            // Tick 2: 27.5 + 0.5 = 28 gems ready, but bag only has 3 free slots -> extracts 3, fills bag to 30/30,
            // and MUST zero extractionAccumulatorMicroGemTicks (not retain 25 leftover gems!).
            sim.Tick(1);
            Assert.AreEqual(30UL, sim.Economy.BagTotal);
            Assert.IsTrue(sim.Economy.IsBagFull);

            // Fence while tool remains active, then run 1 tick -> must extract 27 (fresh tick), NOT 27 + 25 = 52!
            sim.FenceBag();
            Assert.AreEqual(0UL, sim.Economy.BagTotal);
            sim.Tick(1);
            Assert.AreEqual(27UL, sim.Economy.BagTotal);
        }

        [Test]
        public void SpecialistEconomyWallet_DepositAndTrySpendAreAtomicOnLifetimeOverflow()
        {
            var wallet = new StealEveryGem.Economy.EconomyWallet();
            wallet.Deposit(new CurrencyAmount(CurrencyKind.Dollars, long.MaxValue - 100L), CurrencyTransactionReason.GemSale);
            Assert.IsTrue(wallet.TrySpend(new CurrencyAmount(CurrencyKind.Dollars, 500L), CurrencyTransactionReason.Purchase));

            long balanceBefore = wallet.GetBalance(CurrencyKind.Dollars);
            long lifetimeBefore = wallet.LifetimeDollarCentsEarned;

            // Balance has room for +200, but LifetimeDollarCentsEarned (MaxValue - 100) + 200 overflows!
            Assert.Throws<OverflowException>(() =>
                wallet.Deposit(new CurrencyAmount(CurrencyKind.Dollars, 200L), CurrencyTransactionReason.GemSale));

            // Balance and lifetime earned must both remain completely unchanged.
            Assert.AreEqual(balanceBefore, wallet.GetBalance(CurrencyKind.Dollars));
            Assert.AreEqual(lifetimeBefore, wallet.LifetimeDollarCentsEarned);

            // Restore near-max LifetimeDollarCentsSpent and verify TrySpend is also atomic on lifetime overflow.
            var serializer = new SystemTextJsonWalletSerializer();
            string nearMaxSpentJson = serializer.Serialize(new StealEveryGem.Economy.EconomyWalletSaveState
            {
                DollarCents = 1_000L,
                CaratMilliUnits = 0L,
                LifetimeDollarCentsEarned = long.MaxValue,
                LifetimeDollarCentsSpent = long.MaxValue - 50L,
                LifetimeCaratMilliUnitsEarned = 0L,
                LifetimeCaratMilliUnitsSpent = 0L,
            });
            wallet.RestoreSaveSection(nearMaxSpentJson, wallet.SaveSectionVersion, serializer);
            Assert.Throws<OverflowException>(() =>
                wallet.TrySpend(new CurrencyAmount(CurrencyKind.Dollars, 100L), CurrencyTransactionReason.Purchase));
            Assert.AreEqual(1_000L, wallet.GetBalance(CurrencyKind.Dollars));
            Assert.AreEqual(long.MaxValue - 50L, wallet.LifetimeDollarCentsSpent);
        }

        private static void AssertSaveMutationThrows(string json, Action<GameSaveData> mutate)
        {
            GameSaveData data = JsonSerializer.Deserialize<GameSaveData>(json)!;
            mutate(data);
            Assert.Catch<Exception>(() => SaveGameSerializer.Restore(data));
        }

        private sealed class SystemTextJsonWalletSerializer : ISaveJsonSerializer
        {
            private static readonly JsonSerializerOptions Options = new JsonSerializerOptions { IncludeFields = true };

            public string Serialize<T>(T value) => JsonSerializer.Serialize(value, Options);

            public T Deserialize<T>(string json) =>
                JsonSerializer.Deserialize<T>(json, Options)
                ?? throw new InvalidOperationException("Deserialized null.");

            public object Deserialize(string json, Type type) =>
                JsonSerializer.Deserialize(json, type, Options)
                ?? throw new InvalidOperationException("Deserialized null.");
        }
    }
}
