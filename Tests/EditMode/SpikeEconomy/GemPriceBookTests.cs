using NUnit.Framework;
using StealEveryGem.Economy.SpikeEconomy;

namespace StealEveryGem.Tests.EditMode.SpikeEconomy
{
    public sealed class GemPriceBookTests
    {
        [Test]
        public void BasePricesComeFromGemCatalog()
        {
            GemPriceBook prices = GemPriceBook.CreateBase();
            foreach (GemDefinition definition in GemCatalog.All)
            {
                Assert.AreEqual(definition.BaseUnitValue, prices.GetUnitPrice(definition.GemType));
            }
        }

        [Test]
        public void GemSpecificBasisPointBonusesProduceDeterministicFractionalDollarPrices()
        {
            GemPriceBook prices = GemPriceBook.CreateBase()
                .WithGemBonusBasisPoints(GemType.Ruby, 5015)
                .WithGemBonusBasisPoints(GemType.Diamond, 5082);

            Assert.AreEqual(Money.FromCents(15015L), prices.GetUnitPrice(GemType.Ruby));
            Assert.AreEqual(Money.FromCents(24131L), prices.GetUnitPrice(GemType.Diamond));

            Money rubySubtotal = prices.GetUnitPrice(GemType.Ruby).Multiply(494L);
            Assert.AreEqual(Money.FromCents(7417410L), rubySubtotal);
            Assert.AreEqual("$74,174.10", WalletFormatter.FormatExact(rubySubtotal));
            Assert.AreEqual("RUBY 494 x $150.15 = $74,174.10", new FenceSaleLine(GemType.Ruby, 494L, prices.GetUnitPrice(GemType.Ruby)).ToString());
        }

        [Test]
        public void GlobalBonusDoesNotMutateOriginalBook()
        {
            GemPriceBook basePrices = GemPriceBook.CreateBase();
            GemPriceBook adjusted = basePrices.WithGlobalBonusBasisPoints(1000);

            Assert.AreEqual(Money.FromWholeDollars(10L), basePrices.GetUnitPrice(GemType.Sapphire));
            Assert.AreEqual(Money.FromWholeDollars(11L), adjusted.GetUnitPrice(GemType.Sapphire));
        }
    }
}
