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
        private readonly long[] burstAccumulatorMicroGems = new long[EconomyCatalog.ToolCount];
        private readonly long[] nextBurstUseMicroseconds = new long[EconomyCatalog.ToolCount];

        public GameSimulation()
        {
            Vault = new VaultLedger();
            Facets = new FacetProgression();
            Economy = new PlayerEconomy(Facets);
            CurrentChamber = ChamberId.Vault;
        }

        public VaultLedger Vault { get; }
        public PlayerEconomy Economy { get; }
        public FacetProgression Facets { get; }
        public ChamberId CurrentChamber { get; private set; }
        public long ElapsedMicroseconds { get; private set; }
        public ulong LifetimeExtractedGems { get; private set; }
        public ulong CaratBalance { get; private set; }
        public ulong LifetimeCaratsEarned { get; private set; }
        public ulong CaratProgressGems { get; private set; }
        public int DiggingCaratBonusBasisPoints { get; private set; }
        public bool ToolActive { get; private set; }
        public long MicrosecondsUntilNextBurstUse => Math.Max(0L, nextBurstUseMicroseconds[(int)Economy.EquippedTool] - ElapsedMicroseconds);

        public ulong CurrentCaratThreshold
        {
            get
            {
                decimal baseThreshold = 100m + (decimal)CaratIntervalGrowth(CurrentChamber) * LifetimeCaratsEarned;
                long denominator = 10_000L + DiggingCaratBonusBasisPoints + Facets.CaratCadenceBonusBasisPoints;
                decimal scaled = (baseThreshold * 10_000m) / denominator;
                if (scaled >= ulong.MaxValue)
                {
                    return ulong.MaxValue;
                }

                return Math.Max(1UL, (ulong)scaled);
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
            Economy.ReachedChamber = CurrentChamber;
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

            Tick(checked(seconds * FixedTicksPerSecond));
        }

        public SaleReceipt FenceBag()
        {
            return Economy.FenceBag();
        }

        public void AddDiggingCaratBonusBasisPoints(int additiveBasisPoints)
        {
            DiggingCaratBonusBasisPoints = (int)Math.Clamp(
                (long)DiggingCaratBonusBasisPoints + additiveBasisPoints,
                0L,
                20_000L);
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

        internal long[] SnapshotBurstAccumulatorMicroGems()
        {
            return (long[])burstAccumulatorMicroGems.Clone();
        }

        internal long[] SnapshotNextBurstUseMicroseconds()
        {
            return (long[])nextBurstUseMicroseconds.Clone();
        }

        public FacetStatus GetFacetStatus(FacetDefinition facet)
        {
            return Facets.GetStatus(facet, CaratBalance, Economy, CurrentChamber);
        }

        public bool IsFacetBoardUnlocked(FacetBoardDefinition board)
        {
            return CurrentChamber >= board.UnlockChamber;
        }

        /// <summary>Atomically spends the exact carat cost and permanently applies the facet.</summary>
        public bool TryCutFacet(FacetDefinition facet)
        {
            if (GetFacetStatus(facet) != FacetStatus.Available || !TrySpendCarats(facet.CostCarats))
            {
                return false;
            }

            Facets.ApplyCut(facet);
            return true;
        }

        /// <summary>Gems per use (click tools) or per second (hold tools), before gem hardness.</summary>
        public long GetToolOutputMicroGems(ToolId toolId)
        {
            ToolDefinition tool = EconomyCatalog.GetTool(toolId);
            long baseMicroGems = tool.UseMode == ToolUseMode.Click
                ? tool.BurstGemCount * MicroGemsPerGem
                : tool.BaseRateMicroGemsPerSecond;
            return baseMicroGems * (10_000L + Facets.ToolOutputBonusBasisPoints(toolId)) / 10_000L;
        }

        public long GetToolRechargeMicroseconds(ToolId toolId)
        {
            long baseMicroseconds = (long)(EconomyCatalog.GetTool(toolId).InteractionSeconds * MicrosecondsPerSecond);
            return baseMicroseconds * (10_000L - Facets.ToolRechargeReductionBasisPoints(toolId)) / 10_000L;
        }

        internal void RestoreProgression(
            ChamberId currentChamber,
            long elapsedMicroseconds,
            ulong lifetimeExtractedGems,
            ulong caratBalance,
            ulong lifetimeCaratsEarned,
            ulong caratProgressGems,
            int diggingCaratBonusBasisPoints,
            long[]? burstAccumulatorMicroGemsSnapshot = null,
            long[]? nextBurstUseMicrosecondsSnapshot = null)
        {
            if (elapsedMicroseconds < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(elapsedMicroseconds));
            }

            CurrentChamber = currentChamber;
            Economy.ReachedChamber = currentChamber;
            ElapsedMicroseconds = elapsedMicroseconds;
            LifetimeExtractedGems = lifetimeExtractedGems;
            CaratBalance = caratBalance;
            LifetimeCaratsEarned = lifetimeCaratsEarned;
            CaratProgressGems = caratProgressGems;
            DiggingCaratBonusBasisPoints = Math.Clamp(diggingCaratBonusBasisPoints, 0, 20_000);
            extractionAccumulatorMicroGemTicks = 0;
            RestoreBurstArray(burstAccumulatorMicroGems, burstAccumulatorMicroGemsSnapshot);
            RestoreBurstArray(nextBurstUseMicroseconds, nextBurstUseMicrosecondsSnapshot);
        }

        private static void RestoreBurstArray(long[] target, long[]? source)
        {
            Array.Clear(target, 0, target.Length);
            if (source == null || source.Length != target.Length)
            {
                return;
            }

            for (int i = 0; i < target.Length; i++)
            {
                target[i] = Math.Max(0L, source[i]);
            }
        }

        private void TickOneFixedStep()
        {
            ElapsedMicroseconds = long.MaxValue - ElapsedMicroseconds < FixedDeltaMicroseconds
                ? long.MaxValue
                : ElapsedMicroseconds + FixedDeltaMicroseconds;
            if (!ToolActive)
            {
                extractionAccumulatorMicroGemTicks = 0;
                return;
            }

            ExtractContinuousOneTick();
        }

        public ulong ExtractBurst()
        {
            if (Economy.IsBagFull || Vault.IsExcavated(CurrentChamber))
            {
                return 0;
            }

            GemTypeId? exposedType = Vault.GetExposedType(CurrentChamber);
            if (!exposedType.HasValue)
            {
                return 0;
            }

            ToolDefinition tool = EconomyCatalog.GetTool(Economy.EquippedTool);
            int toolIndex = (int)Economy.EquippedTool;
            if (tool.UseMode != ToolUseMode.Click || tool.BurstGemCount <= 0 || ElapsedMicroseconds < nextBurstUseMicroseconds[toolIndex])
            {
                return 0;
            }

            long recharge = GetToolRechargeMicroseconds(tool.Id);
            nextBurstUseMicroseconds[toolIndex] = long.MaxValue - ElapsedMicroseconds < recharge
                ? long.MaxValue
                : ElapsedMicroseconds + recharge;
            int hardnessBasisPoints = GetHardnessBasisPoints(tool, GemCatalog.Get(exposedType.Value));
            long scaledBurstMicroGems = checked(GetToolOutputMicroGems(tool.Id) * hardnessBasisPoints) / 10_000L;
            burstAccumulatorMicroGems[toolIndex] = checked(burstAccumulatorMicroGems[toolIndex] + scaledBurstMicroGems);
            ulong wholeGems = (ulong)burstAccumulatorMicroGems[toolIndex] / (ulong)MicroGemsPerGem;
            if (wholeGems == 0UL)
            {
                return 0;
            }

            ulong extracted = ExtractMaximum(wholeGems);
            if (extracted > 0UL)
            {
                burstAccumulatorMicroGems[toolIndex] = extracted == wholeGems && !Economy.IsBagFull
                    ? burstAccumulatorMicroGems[toolIndex] - (long)extracted * MicroGemsPerGem
                    : 0L;
            }

            return extracted;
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
            if (tool.UseMode != ToolUseMode.Hold)
            {
                extractionAccumulatorMicroGemTicks = 0;
                return 0;
            }

            long effectiveRateMicroGemsPerSecond = checked(GetToolOutputMicroGems(tool.Id)
                * GetHardnessBasisPoints(tool, GemCatalog.Get(exposedType.Value))) / 10_000L;
            extractionAccumulatorMicroGemTicks = checked(extractionAccumulatorMicroGemTicks + effectiveRateMicroGemsPerSecond);

            ulong wholeMicroGems = (ulong)extractionAccumulatorMicroGemTicks / FixedTicksPerSecond;
            ulong wholeGems = wholeMicroGems / (ulong)MicroGemsPerGem;
            if (wholeGems == 0)
            {
                return 0;
            }

            ulong extracted = ExtractMaximum(wholeGems);
            if (extracted == 0)
            {
                return 0;
            }

            extractionAccumulatorMicroGemTicks = extracted == wholeGems && !Economy.IsBagFull && !Vault.IsExcavated(CurrentChamber)
                ? extractionAccumulatorMicroGemTicks - (long)extracted * MicroGemsPerGem * FixedTicksPerSecond
                : 0L;
            return extracted;
        }

        private ulong ExtractMaximum(ulong maximumGems)
        {
            ulong maximum = Math.Min(maximumGems, Economy.RemainingBagCapacity);
            ulong available = Math.Min(maximum, Vault.Remaining(CurrentChamber));
            if (available == 0)
            {
                return 0;
            }

            ulong nextLifetimeExtracted = checked(LifetimeExtractedGems + available);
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

            LifetimeExtractedGems = extracted == available ? nextLifetimeExtracted : checked(LifetimeExtractedGems + extracted);
            AdvanceCaratProgress(extracted);
            return extracted;
        }

        private void AdvanceCaratProgress(ulong extracted)
        {
            CaratProgressGems = ulong.MaxValue - CaratProgressGems < extracted
                ? ulong.MaxValue
                : CaratProgressGems + extracted;
            while (LifetimeCaratsEarned < ulong.MaxValue && CaratBalance < ulong.MaxValue)
            {
                ulong threshold = CurrentCaratThreshold;
                if (CaratProgressGems < threshold)
                {
                    break;
                }

                CaratProgressGems -= threshold;
                CaratBalance++;
                LifetimeCaratsEarned++;
            }
        }

        /// <summary>
        /// Gems added to the carat interval per carat already earned. Each chamber holds ten times more gems
        /// than the last, so a single rate would pay out almost four times the 800 ct that all boards cost.
        /// </summary>
        private static ulong CaratIntervalGrowth(ChamberId chamber)
        {
            return chamber switch
            {
                ChamberId.Vault => 35UL,
                ChamberId.Strongroom => 120UL,
                _ => 650UL,
            };
        }

        internal static int GetHardnessBasisPoints(ToolDefinition tool, GemDefinition gem)
        {
            int difference = tool.Power - gem.Hardness;
            if (difference >= 0)
            {
                return difference switch
                {
                    0 => 10_000,
                    1 => 8_500,
                    2 => 7_000,
                    _ => 5_500,
                };
            }

            return difference switch
            {
                -1 => 7_500,
                -2 => 5_000,
                -3 => 2_500,
                _ => 1_500,
            };
        }
    }
}
