using System;
using System.Globalization;

namespace StealEveryGem.Economy.SpikeEconomy
{
    public static class WalletFormatter
    {
        private const decimal ThousandDollarsInCents = 100000m;
        private const decimal MillionDollarsInCents = 100000000m;
        private const decimal BillionDollarsInCents = 100000000000m;
        private const decimal TrillionDollarsInCents = 100000000000000m;

        public static string Format(Money amount)
        {
            return FormatCents(amount.Cents);
        }

        public static string FormatExact(Money amount)
        {
            long cents = amount.Cents;
            bool negative = cents < 0L;
            decimal magnitude = negative ? -(decimal)cents : cents;
            decimal dollars = magnitude / 100m;
            string format = cents % 100L == 0L ? "#,0" : "#,0.00";
            return (negative ? "-$" : "$") + dollars.ToString(format, CultureInfo.InvariantCulture);
        }

        public static string FormatCents(long cents)
        {
            bool negative = cents < 0L;
            decimal magnitude = negative ? -(decimal)cents : cents;
            string sign = negative ? "-" : string.Empty;

            decimal trillionUnits = RoundedUnits(magnitude, TrillionDollarsInCents);
            if (trillionUnits >= 1m)
            {
                return sign + "$" + TrimTwoDecimals(trillionUnits) + "T";
            }

            decimal billionUnits = RoundedUnits(magnitude, BillionDollarsInCents);
            if (billionUnits >= 1m)
            {
                return sign + "$" + TrimTwoDecimals(billionUnits) + "B";
            }

            decimal millionUnits = RoundedUnits(magnitude, MillionDollarsInCents);
            if (millionUnits >= 1m)
            {
                return sign + "$" + TrimTwoDecimals(millionUnits) + "M";
            }

            if (magnitude >= ThousandDollarsInCents)
            {
                decimal thousandUnits = RoundedUnits(magnitude, ThousandDollarsInCents);
                return sign + "$" + TrimTwoDecimals(thousandUnits) + "K";
            }

            decimal dollars = magnitude / 100m;
            return sign + "$" + TrimTwoDecimals(dollars);
        }

        private static decimal RoundedUnits(decimal cents, decimal divisorCents)
        {
            return decimal.Round(cents / divisorCents, 2, MidpointRounding.AwayFromZero);
        }

        private static string TrimTwoDecimals(decimal value)
        {
            string text = value.ToString("0.00", CultureInfo.InvariantCulture);
            if (text.EndsWith(".00", StringComparison.Ordinal))
            {
                return text.Substring(0, text.Length - 3);
            }

            if (text.EndsWith("0", StringComparison.Ordinal))
            {
                return text.Substring(0, text.Length - 1);
            }

            return text;
        }
    }
}
