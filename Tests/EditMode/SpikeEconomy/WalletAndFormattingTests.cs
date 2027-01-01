using NUnit.Framework;
using StealEveryGem.Economy.SpikeEconomy;

namespace StealEveryGem.Tests.EditMode.SpikeEconomy
{
    public sealed class WalletAndFormattingTests
    {
        [Test]
        public void FormatsExactDollarAmountsBelowOneThousand()
        {
            Assert.AreEqual("$0", WalletFormatter.Format(Money.Zero));
            Assert.AreEqual("$0.05", WalletFormatter.Format(Money.FromCents(5L)));
            Assert.AreEqual("$9.99", WalletFormatter.Format(Money.FromCents(999L)));
            Assert.AreEqual("$10", WalletFormatter.Format(Money.FromWholeDollars(10L)));
            Assert.AreEqual("$999.99", WalletFormatter.Format(Money.FromCents(99999L)));
        }

        [Test]
        public void FormatsCompactSuffixesWithInvariantCulture()
        {
            Assert.AreEqual("$4K", WalletFormatter.Format(Money.FromWholeDollars(4000L)));
            Assert.AreEqual("$1.5M", WalletFormatter.Format(Money.FromDollars(1500000m)));
            Assert.AreEqual("$42.87M", WalletFormatter.Format(Money.FromDollars(42870000m)));
            Assert.AreEqual("$72.95B", WalletFormatter.Format(Money.FromDollars(72950000000m)));
            Assert.AreEqual("$160M", WalletFormatter.Format(Money.FromWholeDollars(160000000L)));
            Assert.AreEqual("$680M", WalletFormatter.Format(Money.FromWholeDollars(680000000L)));
            Assert.AreEqual("$1M", WalletFormatter.Format(Money.FromCents(99999999L)));
            Assert.AreEqual("$1.35T", WalletFormatter.Format(Money.FromDollars(1352410000000m)));
        }

        [Test]
        public void FormatsNegativeAmountsWithoutLosingSign()
        {
            Assert.AreEqual("-$12.34", WalletFormatter.Format(Money.FromCents(-1234L)));
            Assert.AreEqual("-$2.5M", WalletFormatter.Format(Money.FromDollars(-2500000m)));
        }

        [Test]
        public void WalletTracksBalanceLifetimeEarnedAndSpent()
        {
            var wallet = new Wallet();
            wallet.Deposit(Money.FromWholeDollars(300L));

            Assert.IsTrue(wallet.CanAfford(Money.FromWholeDollars(250L)));
            Assert.IsTrue(wallet.TrySpend(Money.FromWholeDollars(250L)));
            Assert.AreEqual(Money.FromWholeDollars(50L), wallet.Balance);
            Assert.AreEqual(Money.FromWholeDollars(300L), wallet.LifetimeEarned);
            Assert.AreEqual(Money.FromWholeDollars(250L), wallet.LifetimeSpent);

            Assert.IsFalse(wallet.TrySpend(Money.FromWholeDollars(51L)));
            Assert.AreEqual(Money.FromWholeDollars(50L), wallet.Balance);
        }
    }
}
