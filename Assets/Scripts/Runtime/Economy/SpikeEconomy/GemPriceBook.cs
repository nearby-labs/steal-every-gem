using System;

namespace StealEveryGem.Economy.SpikeEconomy
{
    public sealed class GemPriceBook
    {
        private readonly long[] _unitPriceCents;

        private GemPriceBook(long[] unitPriceCents)
        {
            if (unitPriceCents == null || unitPriceCents.Length != GemCatalog.GemTypeCount)
            {
                throw new ArgumentException("A price book requires one unit price per gem type.", nameof(unitPriceCents));
            }

            _unitPriceCents = new long[GemCatalog.GemTypeCount];
            Array.Copy(unitPriceCents, _unitPriceCents, GemCatalog.GemTypeCount);
        }

        public static GemPriceBook CreateBase()
        {
            var prices = new long[GemCatalog.GemTypeCount];
            foreach (GemDefinition definition in GemCatalog.All)
            {
                prices[GemCatalog.GetIndex(definition.GemType)] = definition.BaseUnitValue.Cents;
            }

            return new GemPriceBook(prices);
        }

        public Money GetUnitPrice(GemType gemType)
        {
            return Money.FromCents(_unitPriceCents[GemCatalog.GetIndex(gemType)]);
        }

        public long[] CreateUnitPriceCentArray()
        {
            var copy = new long[GemCatalog.GemTypeCount];
            Array.Copy(_unitPriceCents, copy, GemCatalog.GemTypeCount);
            return copy;
        }

        public GemPriceBook WithGlobalBonusBasisPoints(int basisPoints)
        {
            var adjusted = new long[GemCatalog.GemTypeCount];
            for (int i = 0; i < adjusted.Length; i++)
            {
                adjusted[i] = ApplyBonus(_unitPriceCents[i], basisPoints);
            }

            return new GemPriceBook(adjusted);
        }

        public GemPriceBook WithGemBonusBasisPoints(GemType gemType, int basisPoints)
        {
            var adjusted = CreateUnitPriceCentArray();
            int index = GemCatalog.GetIndex(gemType);
            adjusted[index] = ApplyBonus(adjusted[index], basisPoints);
            return new GemPriceBook(adjusted);
        }

        private static long ApplyBonus(long baseCents, int basisPoints)
        {
            decimal multiplier = (10000m + basisPoints) / 10000m;
            decimal adjusted = decimal.Round(baseCents * multiplier, 0, MidpointRounding.AwayFromZero);
            if (adjusted < 1m || adjusted > long.MaxValue)
            {
                throw new ArgumentOutOfRangeException(nameof(basisPoints), basisPoints, "Price adjustment must keep every gem value positive and in range.");
            }

            return (long)adjusted;
        }
    }
}
