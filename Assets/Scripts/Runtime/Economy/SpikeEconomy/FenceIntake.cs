using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace StealEveryGem.Economy.SpikeEconomy
{
    public sealed class FenceIntake
    {
        private readonly ReadOnlyCollection<FenceSaleLine> _ledgerLines;

        public FenceIntake(long gemCount, Money quotedValue, int batchCount, IEnumerable<FenceSaleLine> ledgerLines)
        {
            GemCount = gemCount;
            QuotedValue = quotedValue;
            BatchCount = batchCount;
            _ledgerLines = new ReadOnlyCollection<FenceSaleLine>(
                ledgerLines == null ? new List<FenceSaleLine>() : new List<FenceSaleLine>(ledgerLines));
        }

        public long GemCount { get; }
        public Money QuotedValue { get; }
        public int BatchCount { get; }
        public IReadOnlyList<FenceSaleLine> LedgerLines => _ledgerLines;
    }
}
