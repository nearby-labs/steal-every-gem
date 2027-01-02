using System;
using System.Text.Json;
using NUnit.Framework;
using StealEveryGem.PlayableCore;

namespace StealEveryGem.Tests.QA
{
    public sealed class EconomyOverflowAuditWave6QaTests
    {
        [Test]
        public void CaratThresholdAndProgression_NearUlongMax_SaturatesDeterministicallyWithoutWrapping()
        {
            var sim = new GameSimulation();
            GameSaveData data = CloneSave(sim);
            data.LifetimeCaratsEarned = ulong.MaxValue;
            data.CaratBalance = ulong.MaxValue;
            data.CaratProgressGems = ulong.MaxValue - 1UL;

            GameSimulation restored = SaveGameSerializer.Restore(data, SaveValidationMode.Standard);

            // Must saturate at ulong.MaxValue instead of wrapping CaratIntervalGrowth * LifetimeCaratsEarned to a tiny number.
            Assert.AreEqual(ulong.MaxValue, restored.CurrentCaratThreshold);

            ulong extracted = restored.ExtractBurst();
            Assert.Greater(extracted, 0UL);
            Assert.AreEqual(ulong.MaxValue, restored.LifetimeCaratsEarned, "LifetimeCaratsEarned must never wrap to 0.");
            Assert.AreEqual(ulong.MaxValue, restored.CaratBalance, "CaratBalance must never wrap to 0.");
            Assert.AreEqual(ulong.MaxValue, restored.CaratProgressGems, "CaratProgressGems must saturate at ulong.MaxValue.");

            // One step below ulong.MaxValue: threshold is still ulong.MaxValue, so extracting with CaratProgressGems == ulong.MaxValue
            // awards exactly 1 carat to hit ulong.MaxValue and stops without wrapping.
            GameSaveData oneBelow = CloneSave(sim);
            oneBelow.LifetimeCaratsEarned = ulong.MaxValue - 1UL;
            oneBelow.CaratBalance = ulong.MaxValue - 1UL;
            oneBelow.CaratProgressGems = ulong.MaxValue;
            GameSimulation restoredOneBelow = SaveGameSerializer.Restore(oneBelow, SaveValidationMode.Standard);
            Assert.AreEqual(ulong.MaxValue, restoredOneBelow.CurrentCaratThreshold);
            Assert.Greater(restoredOneBelow.ExtractBurst(), 0UL);
            Assert.AreEqual(ulong.MaxValue, restoredOneBelow.LifetimeCaratsEarned);
            Assert.AreEqual(ulong.MaxValue, restoredOneBelow.CaratBalance);
            Assert.AreEqual(0UL, restoredOneBelow.CaratProgressGems);
        }

        [Test]
        public void StrictProductionSave_RejectsImpossibleNearMaxCaratAndProgressStates()
        {
            var sim = new GameSimulation();

            GameSaveData impossibleLifetimeCarats = CloneSave(sim);
            impossibleLifetimeCarats.LifetimeCaratsEarned = ulong.MaxValue;
            impossibleLifetimeCarats.CaratBalance = 0UL;
            Assert.Throws<InvalidOperationException>(() => SaveGameSerializer.Restore(impossibleLifetimeCarats, SaveValidationMode.StrictProduction));

            GameSaveData impossibleProgress = CloneSave(sim);
            impossibleProgress.CaratProgressGems = ulong.MaxValue;
            Assert.Throws<InvalidOperationException>(() => SaveGameSerializer.Restore(impossibleProgress, SaveValidationMode.StrictProduction));

            // Legitimate production progression passes StrictProduction.
            var legit = new GameSimulation();
            for (int i = 0; i < 40; i++)
            {
                if (legit.Economy.IsBagFull)
                {
                    legit.FenceBag();
                }

                legit.ExtractBurst();
                while (legit.MicrosecondsUntilNextBurstUse > 0L)
                {
                    legit.Tick(1);
                }
            }

            Assert.Greater(legit.LifetimeCaratsEarned, 0UL);
            Assert.LessOrEqual(legit.LifetimeCaratsEarned, legit.LifetimeExtractedGems);
            Assert.LessOrEqual(legit.CaratProgressGems, legit.LifetimeExtractedGems);
            string legitJson = SaveGameSerializer.CaptureJson(legit);
            Assert.DoesNotThrow(() => SaveGameSerializer.RestoreJson(legitJson, SaveValidationMode.StrictProduction));
        }

        [Test]
        public void ElapsedTimeAndCooldown_NearLongMax_SaturateWithoutNegativeWraparound()
        {
            var sim = new GameSimulation();
            GameSaveData nearMaxElapsed = CloneSave(sim);
            nearMaxElapsed.ElapsedMicroseconds = long.MaxValue - 10L;

            GameSimulation restored = SaveGameSerializer.Restore(nearMaxElapsed, SaveValidationMode.Standard);
            ulong extracted = restored.ExtractBurst();
            Assert.Greater(extracted, 0UL);
            Assert.GreaterOrEqual(restored.MicrosecondsUntilNextBurstUse, 0L);

            restored.Tick(5);
            Assert.AreEqual(long.MaxValue, restored.ElapsedMicroseconds, "ElapsedMicroseconds must saturate at long.MaxValue instead of wrapping negative.");

            Assert.Throws<OverflowException>(() => restored.RunForSeconds(int.MaxValue));
        }

        [Test]
        public void LifetimeExtractedOverflow_ThrowsAtomicallyWithoutMutatingVaultOrBag()
        {
            var sim = new GameSimulation();
            GameSaveData nearMaxExtracted = CloneSave(sim);
            nearMaxExtracted.LifetimeExtractedGems = ulong.MaxValue - 1UL;

            GameSimulation restored = SaveGameSerializer.Restore(nearMaxExtracted, SaveValidationMode.Standard);
            ulong vaultBefore = restored.Vault.Remaining(ChamberId.Vault);
            ulong bagBefore = restored.Economy.BagTotal;

            Assert.Throws<OverflowException>(() => restored.ExtractBurst());
            Assert.AreEqual(vaultBefore, restored.Vault.Remaining(ChamberId.Vault), "Vault must remain untouched on LifetimeExtractedGems overflow.");
            Assert.AreEqual(bagBefore, restored.Economy.BagTotal, "Bag must remain untouched on LifetimeExtractedGems overflow.");
            Assert.AreEqual(ulong.MaxValue - 1UL, restored.LifetimeExtractedGems);
        }

        [Test]
        public void GemCountSetAndPlayerEconomy_PreventSilentOverflowAndPreserveAtomicity()
        {
            // GemCountSet.Total throws instead of wrapping.
            var set = new GemCountSet();
            set[GemTypeId.Ruby] = ulong.MaxValue - 5UL;
            set[GemTypeId.Sapphire] = 10UL;
            Assert.Throws<OverflowException>(() => _ = set.Total);

            // GemCountSet.Add(type, amount) throws instead of wrapping.
            Assert.Throws<OverflowException>(() => set.Add(GemTypeId.Ruby, 10UL));
            Assert.AreEqual(ulong.MaxValue - 5UL, set[GemTypeId.Ruby]);

            // GemCountSet.Add(other) is atomic when a later slot overflows.
            var target = new GemCountSet();
            target[GemTypeId.Ruby] = 100UL;
            target[GemTypeId.Sapphire] = ulong.MaxValue - 1UL;
            var delta = new GemCountSet();
            delta[GemTypeId.Ruby] = 50UL;
            delta[GemTypeId.Sapphire] = 5UL;
            Assert.Throws<OverflowException>(() => target.Add(delta));
            Assert.AreEqual(100UL, target[GemTypeId.Ruby], "Earlier slot must not mutate when a later slot overflows.");
            Assert.AreEqual(ulong.MaxValue - 1UL, target[GemTypeId.Sapphire]);

            // PlayerEconomy.FenceBag() is atomic on FencedCounts overflow.
            var economy = new PlayerEconomy();
            economy.FencedCounts[GemTypeId.Ruby] = ulong.MaxValue - 1UL;
            economy.BagCounts[GemTypeId.Ruby] = 3UL;
            Assert.Throws<OverflowException>(() => economy.FenceBag());
            Assert.AreEqual(3UL, economy.BagCounts[GemTypeId.Ruby], "Bag must remain intact when FencedCounts overflows.");
            Assert.AreEqual(ulong.MaxValue - 1UL, economy.FencedCounts[GemTypeId.Ruby]);
            Assert.AreEqual(0L, economy.WalletCents);
            Assert.AreEqual(0L, economy.LifetimeFencedCents);

            // PlayerEconomy.FencedTotalForChamber throws on ulong overflow instead of wrapping below chamber total.
            var overflowChamber = new PlayerEconomy();
            overflowChamber.FencedCounts[GemTypeId.Ruby] = ulong.MaxValue - 1UL;
            overflowChamber.FencedCounts[GemTypeId.Sapphire] = 10UL;
            Assert.Throws<OverflowException>(() => _ = overflowChamber.FencedTotalForChamber(ChamberId.Vault));

            // Basis-point helpers clamp safely in long without int wraparound.
            var bpSim = new GameSimulation();
            bpSim.AddDiggingCaratBonusBasisPoints(int.MaxValue);
            Assert.AreEqual(20_000, bpSim.DiggingCaratBonusBasisPoints);
            bpSim.AddDiggingCaratBonusBasisPoints(int.MinValue);
            Assert.AreEqual(0, bpSim.DiggingCaratBonusBasisPoints);

            bpSim.Economy.AddGemValueBasisPoints(GemTypeId.Ruby, int.MaxValue);
            Assert.AreEqual(20_000, bpSim.Economy.GetGemValueBasisPoints(GemTypeId.Ruby));
            bpSim.Economy.AddGemValueBasisPoints(GemTypeId.Ruby, int.MinValue);
            Assert.AreEqual(0, bpSim.Economy.GetGemValueBasisPoints(GemTypeId.Ruby));

            bpSim.Economy.AddBagCapacityBasisPoints(int.MaxValue);
            Assert.AreEqual(20_000, bpSim.Economy.GetBagCapacityBasisPoints());
            bpSim.Economy.AddBagCapacityBasisPoints(int.MinValue);
            Assert.AreEqual(10_000, bpSim.Economy.GetBagCapacityBasisPoints());
        }

        private static GameSaveData CloneSave(GameSimulation sim)
        {
            return JsonSerializer.Deserialize<GameSaveData>(SaveGameSerializer.CaptureJson(sim))!;
        }
    }
}
