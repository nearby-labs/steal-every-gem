using System;

namespace StealEveryGem.Economy.SpikeEconomy
{
    [Serializable]
    public readonly struct Money : IEquatable<Money>, IComparable<Money>
    {
        private readonly long _cents;

        public Money(long cents)
        {
            _cents = cents;
        }

        public long Cents => _cents;
        public bool IsZero => _cents == 0L;
        public bool IsNegative => _cents < 0L;

        public static Money Zero => new Money(0L);

        public static Money FromCents(long cents)
        {
            return new Money(cents);
        }

        public static Money FromDollars(decimal dollars)
        {
            decimal cents = decimal.Round(dollars * 100m, 0, MidpointRounding.AwayFromZero);
            if (cents < long.MinValue || cents > long.MaxValue)
            {
                throw new ArgumentOutOfRangeException(nameof(dollars), dollars, "Dollar amount does not fit in the wallet integer cent representation.");
            }

            return new Money((long)cents);
        }

        public static Money FromWholeDollars(long dollars)
        {
            return new Money(checked(dollars * 100L));
        }

        public Money Add(Money other)
        {
            return new Money(checked(_cents + other._cents));
        }

        public Money Subtract(Money other)
        {
            return new Money(checked(_cents - other._cents));
        }

        public Money Multiply(long quantity)
        {
            return new Money(checked(_cents * quantity));
        }

        public int CompareTo(Money other)
        {
            return _cents.CompareTo(other._cents);
        }

        public bool Equals(Money other)
        {
            return _cents == other._cents;
        }

        public override bool Equals(object obj)
        {
            return obj is Money other && Equals(other);
        }

        public override int GetHashCode()
        {
            return _cents.GetHashCode();
        }

        public override string ToString()
        {
            return WalletFormatter.Format(this);
        }

        public static Money operator +(Money left, Money right)
        {
            return left.Add(right);
        }

        public static Money operator -(Money left, Money right)
        {
            return left.Subtract(right);
        }

        public static Money operator *(Money value, long quantity)
        {
            return value.Multiply(quantity);
        }

        public static bool operator ==(Money left, Money right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(Money left, Money right)
        {
            return !left.Equals(right);
        }

        public static bool operator <(Money left, Money right)
        {
            return left.Cents < right.Cents;
        }

        public static bool operator >(Money left, Money right)
        {
            return left.Cents > right.Cents;
        }

        public static bool operator <=(Money left, Money right)
        {
            return left.Cents <= right.Cents;
        }

        public static bool operator >=(Money left, Money right)
        {
            return left.Cents >= right.Cents;
        }
    }
}
