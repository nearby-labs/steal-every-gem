using System;

namespace StealEveryGem.Economy.SpikeEconomy
{
    public sealed class Wallet
    {
        public Wallet()
            : this(Money.Zero, Money.Zero, Money.Zero)
        {
        }

        private Wallet(Money balance, Money lifetimeEarned, Money lifetimeSpent)
        {
            Balance = balance;
            LifetimeEarned = lifetimeEarned;
            LifetimeSpent = lifetimeSpent;
        }

        public Money Balance { get; private set; }
        public Money LifetimeEarned { get; private set; }
        public Money LifetimeSpent { get; private set; }

        public bool CanAfford(Money price)
        {
            return price <= Balance;
        }

        public void Deposit(Money amount)
        {
            if (amount.IsNegative)
            {
                throw new ArgumentOutOfRangeException(nameof(amount), amount, "Cannot deposit a negative amount.");
            }

            Balance += amount;
            LifetimeEarned += amount;
        }

        public bool TrySpend(Money price)
        {
            if (price.IsNegative)
            {
                throw new ArgumentOutOfRangeException(nameof(price), price, "Cannot spend a negative amount.");
            }

            if (!CanAfford(price))
            {
                return false;
            }

            Balance -= price;
            LifetimeSpent += price;
            return true;
        }

        public void Spend(Money price)
        {
            if (!TrySpend(price))
            {
                throw new InvalidOperationException("Wallet does not contain enough money for this purchase.");
            }
        }

        public WalletSnapshot CreateSnapshot()
        {
            return new WalletSnapshot
            {
                BalanceCents = Balance.Cents,
                LifetimeEarnedCents = LifetimeEarned.Cents,
                LifetimeSpentCents = LifetimeSpent.Cents
            };
        }

        public static Wallet Restore(WalletSnapshot snapshot)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            return new Wallet(
                Money.FromCents(snapshot.BalanceCents),
                Money.FromCents(snapshot.LifetimeEarnedCents),
                Money.FromCents(snapshot.LifetimeSpentCents));
        }
    }
}
