using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace StealEveryGem.Economy.SpikeEconomy
{
    public sealed class FenceSaleBatch
    {
        private readonly ReadOnlyCollection<FenceSaleLine> _lines;

        public FenceSaleBatch(int sequenceNumber, IList<FenceSaleLine> lines)
        {
            if (lines == null)
            {
                throw new ArgumentNullException(nameof(lines));
            }

            if (lines.Count == 0)
            {
                throw new ArgumentException("A fence batch requires at least one ledger line.", nameof(lines));
            }

            SequenceNumber = sequenceNumber;
            _lines = new ReadOnlyCollection<FenceSaleLine>(new List<FenceSaleLine>(lines));

            long totalGems = 0L;
            Money subtotal = Money.Zero;
            foreach (FenceSaleLine line in lines)
            {
                totalGems = checked(totalGems + line.Count);
                subtotal += line.Subtotal;
            }

            TotalGems = totalGems;
            Subtotal = subtotal;
        }

        public int SequenceNumber { get; }
        public IReadOnlyList<FenceSaleLine> Lines => _lines;
        public long TotalGems { get; }
        public Money Subtotal { get; }
    }
}
