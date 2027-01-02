#nullable enable

using System;
using System.Globalization;
using System.Text;

namespace StealEveryGem.Testing.Snapshots
{
    public enum CanonicalStateDifferenceKind
    {
        None = 0,
        MissingSection = 1,
        ExtraSection = 2,
        PayloadMismatch = 3
    }

    public sealed class CanonicalStateDifference
    {
        public CanonicalStateDifference(CanonicalStateDifferenceKind kind, string sectionKey, string details)
        {
            Kind = kind;
            SectionKey = sectionKey ?? string.Empty;
            Details = details ?? string.Empty;
        }

        public CanonicalStateDifferenceKind Kind { get; }

        public string SectionKey { get; }

        public string Details { get; }

        public bool Matches => Kind == CanonicalStateDifferenceKind.None;

        public override string ToString()
        {
            if (Matches)
            {
                return "canonical state matches";
            }

            return Kind + " at '" + SectionKey + "': " + Details;
        }
    }

    /// <summary>
    /// Produces actionable first-difference output for replay/hash mismatches instead of a bare hash inequality.
    /// </summary>
    public static class CanonicalStateDiffer
    {
        public static CanonicalStateDifference Compare(CanonicalSimulationSnapshot expected, CanonicalSimulationSnapshot actual)
        {
            if (expected == null)
            {
                throw new ArgumentNullException(nameof(expected));
            }

            if (actual == null)
            {
                throw new ArgumentNullException(nameof(actual));
            }

            CanonicalStateSection[] expectedSections = expected.Sections ?? Array.Empty<CanonicalStateSection>();
            CanonicalStateSection[] actualSections = actual.Sections ?? Array.Empty<CanonicalStateSection>();
            int shared = Math.Min(expectedSections.Length, actualSections.Length);
            for (int i = 0; i < shared; i++)
            {
                string expectedKey = expectedSections[i].Key ?? string.Empty;
                string actualKey = actualSections[i].Key ?? string.Empty;
                int keyComparison = string.CompareOrdinal(expectedKey, actualKey);
                if (keyComparison < 0)
                {
                    return new CanonicalStateDifference(CanonicalStateDifferenceKind.MissingSection, expectedKey, "Actual snapshot omitted this section.");
                }

                if (keyComparison > 0)
                {
                    return new CanonicalStateDifference(CanonicalStateDifferenceKind.ExtraSection, actualKey, "Actual snapshot contains an unexpected section.");
                }

                string expectedJson = expectedSections[i].Json ?? string.Empty;
                string actualJson = actualSections[i].Json ?? string.Empty;
                if (!string.Equals(expectedJson, actualJson, StringComparison.Ordinal))
                {
                    return new CanonicalStateDifference(
                        CanonicalStateDifferenceKind.PayloadMismatch,
                        expectedKey,
                        DescribePayloadDifference(expectedJson, actualJson));
                }
            }

            if (expectedSections.Length > actualSections.Length)
            {
                return new CanonicalStateDifference(
                    CanonicalStateDifferenceKind.MissingSection,
                    expectedSections[shared].Key,
                    "Actual snapshot omitted this section.");
            }

            if (actualSections.Length > expectedSections.Length)
            {
                return new CanonicalStateDifference(
                    CanonicalStateDifferenceKind.ExtraSection,
                    actualSections[shared].Key,
                    "Actual snapshot contains an unexpected section.");
            }

            return new CanonicalStateDifference(CanonicalStateDifferenceKind.None, string.Empty, string.Empty);
        }

        private static string DescribePayloadDifference(string expected, string actual)
        {
            int limit = Math.Min(expected.Length, actual.Length);
            int index = 0;
            while (index < limit && expected[index] == actual[index])
            {
                index++;
            }

            var builder = new StringBuilder(160);
            builder.Append("first difference at character ").Append(index.ToString(CultureInfo.InvariantCulture));
            builder.Append("; expected length ").Append(expected.Length.ToString(CultureInfo.InvariantCulture));
            builder.Append(", actual length ").Append(actual.Length.ToString(CultureInfo.InvariantCulture));
            builder.Append("; expected '").Append(Excerpt(expected, index)).Append('\'');
            builder.Append(", actual '").Append(Excerpt(actual, index)).Append('\'');
            return builder.ToString();
        }

        private static string Excerpt(string value, int index)
        {
            if (string.IsNullOrEmpty(value) || index >= value.Length)
            {
                return string.Empty;
            }

            const int radius = 24;
            int start = Math.Max(0, index - radius);
            int length = Math.Min(value.Length - start, radius * 2);
            return value.Substring(start, length).Replace("\n", "\\n").Replace("\r", "\\r");
        }
    }
}
