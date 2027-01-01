using System;

namespace StealEveryGem.PlayableCore
{
    /// <summary>
    /// Deterministic fixed-step core simulation. It is intentionally independent of UnityEngine so
    /// edit-mode tests, fast-forward balancing, multiplayer authority, and presentation all consume
    /// the exact same transaction logic.
    /// </summary>
    public sealed class GameSimulation
    {
        public const int FixedTicksPerSecond = 60;
        public const long MicrosecondsPerSecond = 1_000_000L;
        public const long MicroGemsPerGem = 1_000_000L;

        private const long FixedDeltaMicroseconds = MicrosecondsPerSecond / FixedTicksPerSecond;
        private readonly GemCountSet extractionBuffer = new GemCountSet();
        private long extractionAccumulatorMicroGemTicks;

        public GameSimulation()
        {
            Vault = new VaultLedger();
            Economy = new PlayerEconomy();
            CurrentChamber = ChamberId.Vault;
        }

        public VaultLedger Vault { get; }
        public PlayerEconomy Economy { get; }
        public ChamberId CurrentChamber { get; private set; }
        public long ElapsedMicroseconds { get; private set; }
        public ulong LifetimeExtractedGems { get; private set; }
        public ulong CaratBalance { get; private set; }
        public ulong LifetimeCaratsEarned { get; private set; }
        public ulong CaratProgressGems { get; private set; }
        public int DiggingCaratBonusBasisPoints { get; private set; }
        public bool ToolActive { get; private set; }

        public ulong CurrentCaratThreshold
        {
            get
            {
                ulong baseThreshold = 100UL + 35UL * LifetimeCaratsEarned;
                long denominator = 10_000L + DiggingCaratBonusBasisPoints;
                return Math.Max(1UL, (ulong)(((decimal)baseThreshold * 10_000m) / denominator));
            }
        }

        public ulong GemsUntilNextCarat
        {
            get
            {
                ulong threshold = CurrentCaratThreshold;
                return CaratProgressGems >= threshold ? 0 : threshold - CaratProgressGems;
            }
        }

        public void SetToolActive(bool active)
        {
            ToolActive = active;
        }

        public bool TryDescend()
        {
            if (!IsHatchOpen(CurrentChamber) || CurrentChamber == ChamberId.Hoard)
            {
                return false;
            }

            CurrentChamber++;
            return true;
        }

        public bool IsHatchOpen(ChamberId chamber)
        {
            return Economy.IsChamberFenced(chamber);
        }

        public void Tick()
        {
            Tick(1);
        }

        public void Tick(int tickCount)
        {
            if (tickCount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(tickCount));
            }

            for (int i = 0; i < tickCount; i++)
            {
                TickOneFixedStep();
            }
        }

        public void RunForSeconds(int seconds)
        {
            if (seconds < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(seconds));
            }

            Tick(seconds * FixedTicksPerSecond);
        }

        public SaleReceipt FenceBag()
        {
            return Economy.FenceBag();
        }

        public void AddDiggingCaratBonusBasisPoints(int additiveBasisPoints)
        {
            DiggingCaratBonusBasisPoints = Math.Clamp(
                DiggingCaratBonusBasisPoints + additiveBasisPoints,
                0,
                20_000);
        }

        public bool TrySpendCarats(ulong amount)
        {
            if (CaratBalance < amount)
            {
                return false;
            }

            CaratBalance -= amount;
            return true;
        }

        internal void RestoreProgression(
            ChamberId currentChamber,
            long elapsedMicroseconds,
            ulong lifetimeExtractedGems,
            ulong caratBalance,
            ulong lifetimeCaratsEarned,
            ulong caratProgressGems,
            int diggingCaratBonusBasisPoints)
        {
            if (elapsedMicroseconds < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(elapsedMicroseconds));
            }

            CurrentChamber = currentChamber;
            ElapsedMicroseconds = elapsedMicroseconds;
            LifetimeExtractedGems = lifetimeExtractedGems;
            CaratBalance = caratBalance;
            LifetimeCaratsEarned = lifetimeCaratsEarned;
            CaratProgressGems = caratProgressGems;
            DiggingCaratBonusBasisPoints = Math.Clamp(diggingCaratBonusBasisPoints, 0, 20_000);
            extractionAccumulatorMicroGemTicks = 0;
        }

        private void TickOneFixedStep()
        {
            ElapsedMicroseconds += FixedDeltaMicroseconds;
            if (!ToolActive)
            {
                extractionAccumulatorMicroGemTicks = 0;
                return;
            }

            ExtractContinuousOneTick();
        }

        private ulong ExtractContinuousOneTick()
        {
            if (Economy.IsBagFull || Vault.IsExcavated(CurrentChamber))
            {
                extractionAccumulatorMicroGemTicks = 0;
                return 0;
            }

            GemTypeId? exposedType = Vault.GetExposedType(CurrentChamber);
            if (!exposedType.HasValue)
            {
                return 0;
            }

            ToolDefinition tool = EconomyCatalog.GetTool(Economy.EquippedTool);
            long effectiveRateMicroGemsPerSecond = ApplyHardness(tool, GemCatalog.Get(exposedType.Value));
            extractionAccumulatorMicroGemTicks += effectiveRateMicroGemsPerSecond;

            ulong wholeMicroGems = (ulong)extractionAccumulatorMicroGemTicks / FixedTicksPerSecond;
            ulong wholeGems = wholeMicroGems / (ulong)MicroGemsPerGem;
            if (wholeGems == 0)
            {
                return 0;
            }

            ulong maximum = Math.Min(wholeGems, Economy.RemainingBagCapacity);
            ulong extracted = Vault.ExtractInto(CurrentChamber, maximum, extractionBuffer);
            if (extracted == 0)
            {
                return 0;
            }

            ulong accepted = Economy.AddToBag(extractionBuffer);
            if (accepted != extracted)
            {
                throw new InvalidOperationException("Bag accepted a different count than the vault extraction transaction.");
            }

            extractionAccumulatorMicroGemTicks -= (long)extracted * MicroGemsPerGem * FixedTicksPerSecond;
            LifetimeExtractedGems += extracted;
            AdvanceCaratProgress(extracted);
            return extracted;
        }

        private void AdvanceCaratProgress(ulong extracted)
        {
            CaratProgressGems += extracted;
            while (CaratProgressGems >= CurrentCaratThreshold)
            {
                CaratProgressGems -= CurrentCaratThreshold;
                CaratBalance++;
                LifetimeCaratsEarned++;
            }
        }

        private static long ApplyHardness(ToolDefinition tool, GemDefinition gem)
        {
            int difference = tool.Power - gem.Hardness;
            int basisPoints;
            if (difference >= 0)
            {
                basisPoints = difference switch
                {
                    0 => 10_000,
                    1 => 8_500,
                    2 => 7_000,
                    _ => 5_500,
                };
            }
            else
            {
                basisPoints = difference switch
                {
                    -1 => 7_500,
                    -2 => 5_000,
                    -3 => 2_500,
                    _ => 1_500,
                };
            }

            return tool.BaseRateMicroGemsPerSecond * basisPoints / 10_000L;
        }
    }
}
