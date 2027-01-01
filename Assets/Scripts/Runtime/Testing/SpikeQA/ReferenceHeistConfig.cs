using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;

namespace StealEveryGem.Testing.SpikeQA
{
    /// <summary>
    /// Deterministic fixture configuration for QA progression tests. It exercises the scale and ordering of the
    /// target mechanics without pretending to be final gameplay tuning owned by the data/economy lanes.
    /// </summary>
    public sealed class ReferenceHeistConfig
    {
        private static readonly long[] DefaultGemUnitValuesCents =
        {
            1_000L, 1_500L, 3_000L, 6_000L, 12_000L,
            18_000L, 28_000L, 42_000L, 65_000L, 95_000L,
            130_000L, 180_000L, 250_000L, 360_000L, 520_000L
        };

        public ReferenceHeistConfig(
            ProgressionBalanceSpec balance,
            int ticksPerSecond,
            uint seed,
            IList<long> layerGemQuotas,
            IList<long> gemUnitValuesCents)
        {
            if (balance == null)
            {
                throw new ArgumentNullException(nameof(balance));
            }

            if (ticksPerSecond <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(ticksPerSecond));
            }

            if (layerGemQuotas == null)
            {
                throw new ArgumentNullException(nameof(layerGemQuotas));
            }

            if (gemUnitValuesCents == null)
            {
                throw new ArgumentNullException(nameof(gemUnitValuesCents));
            }

            if (layerGemQuotas.Count != 15 || gemUnitValuesCents.Count != 15)
            {
                throw new ArgumentException("Exactly fifteen layer quota/value entries are required.");
            }

            for (int i = 0; i < 15; i++)
            {
                if (layerGemQuotas[i] < 0L)
                {
                    throw new ArgumentOutOfRangeException(nameof(layerGemQuotas), "Layer quotas cannot be negative.");
                }

                if (gemUnitValuesCents[i] < 0L)
                {
                    throw new ArgumentOutOfRangeException(nameof(gemUnitValuesCents), "Gem values cannot be negative.");
                }
            }

            Balance = balance;
            TicksPerSecond = ticksPerSecond;
            Seed = seed;
            LayerGemQuotas = new ReadOnlyCollection<long>(new List<long>(layerGemQuotas));
            GemUnitValuesCents = new ReadOnlyCollection<long>(new List<long>(gemUnitValuesCents));
            Fingerprint = ComputeFingerprint();
        }

        public ProgressionBalanceSpec Balance { get; }
        public int TicksPerSecond { get; }
        public uint Seed { get; }
        public ReadOnlyCollection<long> LayerGemQuotas { get; }
        public ReadOnlyCollection<long> GemUnitValuesCents { get; }
        public string Fingerprint { get; }

        public static ReferenceHeistConfig CreateBaseline(ProgressionBalanceSpec balance = null, int ticksPerSecond = 30, uint seed = 0x5eed1234U)
        {
            balance = balance ?? ProgressionBalanceSpecFactory.CreateMechanicsMatrixBaseline();
            var quotas = new List<long>(15);
            for (int chamber = 0; chamber < balance.ChamberGemTotals.Count; chamber++)
            {
                long chamberTotal = balance.ChamberGemTotals[chamber];
                int layers = balance.LayerCountsPerChamber[chamber];
                long baseShare = chamberTotal / layers;
                long remainder = chamberTotal % layers;
                for (int layer = 0; layer < layers; layer++)
                {
                    quotas.Add(baseShare + (layer < remainder ? 1L : 0L));
                }
            }

            if (quotas.Count != 15)
            {
                throw new ArgumentException("The balance spec must produce fifteen gem layers.", nameof(balance));
            }

            return new ReferenceHeistConfig(balance, ticksPerSecond, seed, quotas, DefaultGemUnitValuesCents);
        }

        private string ComputeFingerprint()
        {
            var builder = new StringBuilder();
            builder.Append("tps=").Append(TicksPerSecond.ToString(CultureInfo.InvariantCulture)).Append(';');
            builder.Append("seed=").Append(Seed.ToString(CultureInfo.InvariantCulture)).Append(';');
            AppendLongs(builder, "quotas", LayerGemQuotas);
            AppendLongs(builder, "values", GemUnitValuesCents);
            builder.Append("carat-threshold=").Append(Balance.CaratProgressThresholdGems.ToString(CultureInfo.InvariantCulture)).Append(';');

            for (int i = 0; i < Balance.Tools.Count; i++)
            {
                ToolBalanceDefinition tool = Balance.Tools[i];
                builder.Append("tool").Append(i).Append('=')
                    .Append(tool.Id).Append(',')
                    .Append(tool.CollectionRateGemsPerSecond.ToString(CultureInfo.InvariantCulture)).Append(',')
                    .Append(tool.PriceCents.ToString(CultureInfo.InvariantCulture)).Append(';');
            }

            for (int i = 0; i < Balance.Bags.Count; i++)
            {
                BagUpgradeDefinition bag = Balance.Bags[i];
                builder.Append("bag").Append(i).Append('=')
                    .Append(bag.Capacity.ToString(CultureInfo.InvariantCulture)).Append(',')
                    .Append(bag.PriceCents.ToString(CultureInfo.InvariantCulture)).Append(';');
            }

            return ChecksumUtility.Sha256Hex(builder.ToString());
        }

        private static void AppendLongs(StringBuilder builder, string name, IEnumerable<long> values)
        {
            builder.Append(name).Append('=');
            foreach (long value in values)
            {
                builder.Append(value.ToString(CultureInfo.InvariantCulture)).Append(',');
            }

            builder.Append(';');
        }
    }
}
