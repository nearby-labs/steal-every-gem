namespace StealEveryGem.Economy.SpikeEconomy
{
    public sealed class FenceSaleLine
    {
        public FenceSaleLine(GemType gemType, long count, Money unitPrice)
        {
            if (!GemCatalog.IsDefined(gemType))
            {
                throw new System.ArgumentOutOfRangeException(nameof(gemType), gemType, "Unknown gem type.");
            }

            if (count <= 0L)
            {
                throw new System.ArgumentOutOfRangeException(nameof(count), count, "A ledger line requires at least one gem.");
            }

            GemType = gemType;
            Count = count;
            UnitPrice = unitPrice;
            Subtotal = unitPrice.Multiply(count);
        }

        public GemType GemType { get; }
        public long Count { get; }
        public Money UnitPrice { get; }
        public Money Subtotal { get; }

        public override string ToString()
        {
            GemDefinition definition = GemCatalog.Get(GemType);
            return string.Format(
                "{0} {1} x {2} = {3}",
                definition.DisplayName.ToUpperInvariant(),
                Count,
                WalletFormatter.FormatExact(UnitPrice),
                WalletFormatter.FormatExact(Subtotal));
        }
    }
}
