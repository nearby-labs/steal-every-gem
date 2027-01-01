using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace StealEveryGem.Testing.SpikeQA
{
    public sealed class ReferenceHeistSnapshot
    {
        internal ReferenceHeistSnapshot(
            long tick,
            int activeLayerIndex,
            long moneyCents,
            long carats,
            long caratProgressGems,
            int bagTier,
            int equippedToolIndex,
            int ownedToolMask,
            long collectionCarryMicroGems,
            long collectionRateRemainderMicroGems,
            int geodesCracked,
            int goldenFistfulCount,
            uint[] rngState,
            long[] layerRemaining,
            long[] bagGems,
            long[] fencedGems)
        {
            Tick = tick;
            ActiveLayerIndex = activeLayerIndex;
            MoneyCents = moneyCents;
            Carats = carats;
            CaratProgressGems = caratProgressGems;
            BagTier = bagTier;
            EquippedToolIndex = equippedToolIndex;
            OwnedToolMask = ownedToolMask;
            CollectionCarryMicroGems = collectionCarryMicroGems;
            CollectionRateRemainderMicroGems = collectionRateRemainderMicroGems;
            GeodesCracked = geodesCracked;
            GoldenFistfulCount = goldenFistfulCount;
            RngState = new ReadOnlyCollection<uint>((uint[])rngState.Clone());
            LayerRemaining = new ReadOnlyCollection<long>((long[])layerRemaining.Clone());
            BagGems = new ReadOnlyCollection<long>((long[])bagGems.Clone());
            FencedGems = new ReadOnlyCollection<long>((long[])fencedGems.Clone());
            BagCount = Sum(BagGems);
            TotalFencedGems = Sum(FencedGems);
        }

        public long Tick { get; }
        public int ActiveLayerIndex { get; }
        public long MoneyCents { get; }
        public long Carats { get; }
        public long CaratProgressGems { get; }
        public int BagTier { get; }
        public int EquippedToolIndex { get; }
        public int OwnedToolMask { get; }
        public long CollectionCarryMicroGems { get; }
        public long CollectionRateRemainderMicroGems { get; }
        public int GeodesCracked { get; }
        public int GoldenFistfulCount { get; }
        public ReadOnlyCollection<uint> RngState { get; }
        public ReadOnlyCollection<long> LayerRemaining { get; }
        public ReadOnlyCollection<long> BagGems { get; }
        public ReadOnlyCollection<long> FencedGems { get; }
        public long BagCount { get; }
        public long TotalFencedGems { get; }

        internal long[] CopyLayerRemaining()
        {
            return Copy(LayerRemaining);
        }

        internal long[] CopyBagGems()
        {
            return Copy(BagGems);
        }

        internal long[] CopyFencedGems()
        {
            return Copy(FencedGems);
        }

        internal uint[] CopyRngState()
        {
            return Copy(RngState);
        }

        private static long Sum(IReadOnlyList<long> values)
        {
            long total = 0L;
            for (int i = 0; i < values.Count; i++)
            {
                total = checked(total + values[i]);
            }

            return total;
        }

        private static T[] Copy<T>(ReadOnlyCollection<T> values)
        {
            var copy = new T[values.Count];
            for (int i = 0; i < values.Count; i++)
            {
                copy[i] = values[i];
            }

            return copy;
        }
    }

    public static class ReferenceHeistInvariantValidator
    {
        public static IReadOnlyList<InvariantViolation> Validate(ReferenceHeistSnapshot snapshot, ReferenceHeistConfig config)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            var violations = new List<InvariantViolation>();
            ValidateArrayShape(snapshot, violations);
            ValidateEconomy(snapshot, config, violations);
            ValidateProgression(snapshot, config, violations);
            return violations;
        }

        private static void ValidateArrayShape(ReferenceHeistSnapshot snapshot, List<InvariantViolation> violations)
        {
            ValidateArray(snapshot.LayerRemaining, "layerRemaining", violations);
            ValidateArray(snapshot.BagGems, "bagGems", violations);
            ValidateArray(snapshot.FencedGems, "fencedGems", violations);

            if (snapshot.RngState.Count != 4)
            {
                violations.Add(new InvariantViolation("rng-shape", "rngState", "RNG state must contain exactly four values."));
            }
            else if (snapshot.RngState[0] == 0U && snapshot.RngState[1] == 0U && snapshot.RngState[2] == 0U && snapshot.RngState[3] == 0U)
            {
                violations.Add(new InvariantViolation("rng-zero-state", "rngState", "The all-zero xoshiro RNG state is invalid."));
            }
        }

        private static void ValidateArray(IReadOnlyList<long> values, string path, List<InvariantViolation> violations)
        {
            if (values.Count != 15)
            {
                violations.Add(new InvariantViolation("array-shape", path, "Exactly fifteen gem layers are required."));
                return;
            }

            for (int i = 0; i < values.Count; i++)
            {
                if (values[i] < 0L)
                {
                    violations.Add(new InvariantViolation("nonnegative", path + "[" + i + "]", "Gem counts cannot be negative."));
                }
            }
        }

        private static void ValidateEconomy(ReferenceHeistSnapshot snapshot, ReferenceHeistConfig config, List<InvariantViolation> violations)
        {
            if (snapshot.LayerRemaining.Count == 15 && snapshot.BagGems.Count == 15 && snapshot.FencedGems.Count == 15)
            {
                for (int i = 0; i < 15; i++)
                {
                    long accounted = snapshot.LayerRemaining[i] + snapshot.BagGems[i] + snapshot.FencedGems[i];
                    if (accounted != config.LayerGemQuotas[i])
                    {
                        violations.Add(new InvariantViolation(
                            "gem-conservation",
                            "layers[" + i + "]",
                            "Remaining + bagged + fenced gems must equal the generated layer quota."));
                    }
                }
            }

            long bagCount = 0L;
            for (int i = 0; i < snapshot.BagGems.Count; i++)
            {
                bagCount = checked(bagCount + snapshot.BagGems[i]);
            }

            if (bagCount != snapshot.BagCount)
            {
                violations.Add(new InvariantViolation("bag-count", "bag", "BagCount must equal the sum of per-gem bag contents."));
            }

            if (snapshot.BagTier < 0 || snapshot.BagTier >= config.Balance.Bags.Count)
            {
                violations.Add(new InvariantViolation("bag-tier", "bagTier", "Bag tier is outside the upgrade table."));
            }
            else if (snapshot.BagCount > config.Balance.Bags[snapshot.BagTier].Capacity)
            {
                violations.Add(new InvariantViolation("bag-capacity", "bag", "Bag contents exceed the current bag capacity."));
            }

            if (snapshot.MoneyCents < 0L)
            {
                violations.Add(new InvariantViolation("money-nonnegative", "money", "Wallet balance cannot be negative."));
            }

            if (snapshot.Carats < 0L || snapshot.CaratProgressGems < 0L)
            {
                violations.Add(new InvariantViolation("carats-nonnegative", "carats", "Carat values cannot be negative."));
            }

            if (snapshot.CaratProgressGems >= config.Balance.CaratProgressThresholdGems)
            {
                violations.Add(new InvariantViolation("carat-progress-normalized", "carats", "Carat progress must be normalized below the threshold."));
            }
        }

        private static void ValidateProgression(ReferenceHeistSnapshot snapshot, ReferenceHeistConfig config, List<InvariantViolation> violations)
        {
            if (snapshot.Tick < 0L)
            {
                violations.Add(new InvariantViolation("tick-nonnegative", "tick", "Simulation tick cannot be negative."));
            }

            if (snapshot.ActiveLayerIndex < 0 || snapshot.ActiveLayerIndex > 15)
            {
                violations.Add(new InvariantViolation("active-layer-range", "activeLayer", "Active layer must be in the range 0..15."));
            }
            else
            {
                for (int i = 0; i < snapshot.ActiveLayerIndex && i < snapshot.LayerRemaining.Count; i++)
                {
                    if (snapshot.LayerRemaining[i] != 0L)
                    {
                        violations.Add(new InvariantViolation("layer-order", "activeLayer", "Previous layers must be empty before deeper layers become active."));
                    }
                }

                if (snapshot.ActiveLayerIndex < 15
                    && snapshot.LayerRemaining.Count == 15
                    && snapshot.LayerRemaining[snapshot.ActiveLayerIndex] == 0L)
                {
                    violations.Add(new InvariantViolation("active-layer-empty", "activeLayer", "The active layer cannot be empty before full completion."));
                }
            }

            int validToolMask = config.Balance.Tools.Count >= 31 ? int.MaxValue : (1 << config.Balance.Tools.Count) - 1;
            if ((snapshot.OwnedToolMask & ~validToolMask) != 0)
            {
                violations.Add(new InvariantViolation("owned-tool-mask", "tools", "Owned tool mask contains bits outside the tool table."));
            }

            if ((snapshot.OwnedToolMask & 1) == 0)
            {
                violations.Add(new InvariantViolation("hands-owned", "tools", "Bare hands must always be owned."));
            }

            if (snapshot.EquippedToolIndex < 0 || snapshot.EquippedToolIndex >= config.Balance.Tools.Count)
            {
                violations.Add(new InvariantViolation("equipped-tool-range", "tools", "Equipped tool index is outside the tool table."));
            }
            else if ((snapshot.OwnedToolMask & (1 << snapshot.EquippedToolIndex)) == 0)
            {
                violations.Add(new InvariantViolation("equipped-tool-owned", "tools", "The equipped tool must be owned."));
            }

            if (snapshot.CollectionCarryMicroGems < 0L || snapshot.CollectionCarryMicroGems >= 1_000_000L)
            {
                violations.Add(new InvariantViolation(
                    "collection-carry-normalized",
                    "collectionCarry",
                    "Collection carry must be normalized to [0, 1,000,000) microgems."));
            }

            if (snapshot.CollectionRateRemainderMicroGems < 0L
                || snapshot.CollectionRateRemainderMicroGems >= config.TicksPerSecond)
            {
                violations.Add(new InvariantViolation(
                    "collection-rate-remainder-normalized",
                    "collectionRateRemainder",
                    "Collection rate remainder must be normalized to [0, ticksPerSecond)."));
            }

            if (snapshot.GeodesCracked < 0 || snapshot.GoldenFistfulCount < 0)
            {
                violations.Add(new InvariantViolation("counters-nonnegative", "counters", "Progress counters cannot be negative."));
            }
        }
    }
}
