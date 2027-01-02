#nullable enable

using System;
using System.Globalization;
using System.Text;

namespace StealEveryGem.UI
{
    /// <summary>
    /// Locale-aware fixed-point UI formatting. It performs no economy rounding decisions; all currency inputs remain
    /// integer minor units owned by simulation services.
    /// </summary>
    public class UiFormattingService
    {
        private CultureInfo _culture;

        public UiFormattingService() : this(CultureInfo.CurrentUICulture)
        {
        }

        public UiFormattingService(CultureInfo culture)
        {
            _culture = culture ?? CultureInfo.InvariantCulture;
        }

        public CultureInfo Culture => _culture;

        public void SetCulture(CultureInfo culture)
        {
            _culture = culture ?? CultureInfo.InvariantCulture;
        }

        public string FormatDollarCents(long cents, UiNumberFormatMode mode = UiNumberFormatMode.Compact)
        {
            decimal dollars = cents / 100m;
            if (mode == UiNumberFormatMode.Full || Math.Abs(dollars) < 1000000m)
            {
                return "$" + dollars.ToString("N2", _culture);
            }

            if (mode == UiNumberFormatMode.Scientific)
            {
                return "$" + ((double)dollars).ToString("0.##e+0", _culture);
            }

            return "$" + FormatCompactDecimal(dollars, 2);
        }

        public string FormatCaratMilliUnits(long milliCarats, UiNumberFormatMode mode = UiNumberFormatMode.Compact)
        {
            decimal carats = milliCarats / 1000m;
            if (mode == UiNumberFormatMode.Scientific && Math.Abs(carats) >= 1000000m)
            {
                return "◆ " + ((double)carats).ToString("0.##e+0", _culture) + " ct";
            }

            string format = mode == UiNumberFormatMode.Full ? "N3" : "N2";
            if (mode == UiNumberFormatMode.Compact && Math.Abs(carats) >= 1000000m)
            {
                return "◆ " + FormatCompactDecimal(carats, 2) + " ct";
            }

            return "◆ " + carats.ToString(format, _culture) + " ct";
        }

        public string FormatGemCount(long count, UiNumberFormatMode mode = UiNumberFormatMode.Compact)
        {
            if (mode == UiNumberFormatMode.Full || Math.Abs(count) < 100000L)
            {
                return count.ToString("N0", _culture);
            }

            if (mode == UiNumberFormatMode.Scientific)
            {
                return ((double)count).ToString("0.##e+0", _culture);
            }

            return FormatCompactDecimal(count, 1);
        }

        public string FormatSignedGemCount(long count, UiNumberFormatMode mode = UiNumberFormatMode.Compact)
        {
            string sign = count >= 0L ? "+" : "−";
            long magnitude = count == long.MinValue ? long.MaxValue : Math.Abs(count);
            return sign + FormatGemCount(magnitude, mode) + " GEMS";
        }

        public string FormatGemRate(double gemsPerSecond, UiNumberFormatMode mode = UiNumberFormatMode.Compact)
        {
            if (double.IsNaN(gemsPerSecond) || double.IsInfinity(gemsPerSecond))
            {
                return "0/s";
            }

            if (mode == UiNumberFormatMode.Full || Math.Abs(gemsPerSecond) < 100000.0)
            {
                return gemsPerSecond.ToString("N0", _culture) + "/s";
            }

            if (mode == UiNumberFormatMode.Scientific)
            {
                return gemsPerSecond.ToString("0.##e+0", _culture) + "/s";
            }

            return FormatCompactDecimal((decimal)gemsPerSecond, 1) + "/s";
        }

        public string FormatDuration(double seconds)
        {
            if (double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds < 0.0)
            {
                seconds = 0.0;
            }

            var span = TimeSpan.FromSeconds(seconds);
            if (span.TotalHours >= 1.0)
            {
                return string.Format(_culture, "{0}:{1:00}:{2:00}", (long)span.TotalHours, span.Minutes, span.Seconds);
            }

            return string.Format(_culture, "{0}:{1:00}", span.Minutes, span.Seconds);
        }

        public string FormatPercent01(float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
            {
                value = 0.0f;
            }

            return (value * 100.0f).ToString("N0", _culture) + "%";
        }

        public string FormatShortfall(long costCents, long balanceCents, UiNumberFormatMode mode = UiNumberFormatMode.Compact)
        {
            long shortfall = costCents > balanceCents ? costCents - balanceCents : 0L;
            return "NEED " + FormatDollarCents(shortfall, mode) + " MORE";
        }

        private string FormatCompactDecimal(decimal value, int decimalPlaces)
        {
            string[] suffixes = { string.Empty, "K", "M", "B", "T", "Q" };
            decimal scaled = value;
            int suffix = 0;
            decimal abs = Math.Abs(scaled);
            while (abs >= 1000m && suffix < suffixes.Length - 1)
            {
                scaled /= 1000m;
                abs /= 1000m;
                suffix++;
            }

            string format = "N" + decimalPlaces.ToString(CultureInfo.InvariantCulture);
            return scaled.ToString(format, _culture) + suffixes[suffix];
        }
    }
}
