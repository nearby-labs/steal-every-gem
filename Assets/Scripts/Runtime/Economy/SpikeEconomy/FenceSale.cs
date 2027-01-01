using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace StealEveryGem.Economy.SpikeEconomy
{
    public sealed class FenceSale
    {
        private readonly ReadOnlyCollection<FenceSaleBatch> _batches;

        public FenceSale(IList<FenceSaleBatch> batches)
        {
            if (batches == null)
            {
                throw new ArgumentNullException(nameof(batches));
            }

            _batches = new ReadOnlyCollection<FenceSaleBatch>(new List<FenceSaleBatch>(batches));

            long totalGems = 0L;
            Money totalValue = Money.Zero;
            foreach (FenceSaleBatch batch in batches)
            {
                totalGems = checked(totalGems + batch.TotalGems);
                totalValue += batch.Subtotal;
            }

            TotalGems = totalGems;
            TotalValue = totalValue;
        }

        public IReadOnlyList<FenceSaleBatch> Batches => _batches;
        public long TotalGems { get; }
        public Money TotalValue { get; }

        public IReadOnlyList<FenceSaleLine> CreateAggregatedLedgerLines()
        {
            var counts = new long[GemCatalog.GemTypeCount];
            var prices = new Money[GemCatalog.GemTypeCount];
            var seen = new bool[GemCatalog.GemTypeCount];

            foreach (FenceSaleBatch batch in _batches)
            {
                foreach (FenceSaleLine line in batch.Lines)
                {
                    int index = GemCatalog.GetIndex(line.GemType);
                    counts[index] = checked(counts[index] + line.Count);
                    if (!seen[index])
                    {
                        prices[index] = line.UnitPrice;
                        seen[index] = true;
                    }
                }
            }

            var lines = new List<FenceSaleLine>();
            for (int i = 0; i < counts.Length; i++)
            {
                if (counts[i] > 0L)
                {
                    lines.Add(new FenceSaleLine((GemType)i, counts[i], prices[i]));
                }
            }

            return lines;
        }
    }
}
