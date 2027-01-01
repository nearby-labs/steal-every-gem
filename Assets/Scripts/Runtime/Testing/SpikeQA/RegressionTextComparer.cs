using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace StealEveryGem.Testing.SpikeQA
{
    public readonly struct RegressionDifference
    {
        public RegressionDifference(int lineNumber, string expected, string actual)
        {
            LineNumber = lineNumber;
            Expected = expected ?? string.Empty;
            Actual = actual ?? string.Empty;
        }

        public int LineNumber { get; }
        public string Expected { get; }
        public string Actual { get; }
    }

    public sealed class RegressionComparison
    {
        public RegressionComparison(bool matches, IList<RegressionDifference> differences)
        {
            Matches = matches;
            Differences = new ReadOnlyCollection<RegressionDifference>(differences ?? new List<RegressionDifference>());
        }

        public bool Matches { get; }
        public ReadOnlyCollection<RegressionDifference> Differences { get; }
    }

    /// <summary>
    /// Line-oriented golden regression helper. It intentionally reports a bounded set of differences so huge generated
    /// snapshots do not flood test output.
    /// </summary>
    public static class RegressionTextComparer
    {
        public static RegressionComparison Compare(string expected, string actual, int maxDifferences = 10)
        {
            if (expected == null)
            {
                throw new ArgumentNullException(nameof(expected));
            }

            if (actual == null)
            {
                throw new ArgumentNullException(nameof(actual));
            }

            if (maxDifferences <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxDifferences));
            }

            string[] expectedLines = SplitLines(expected);
            string[] actualLines = SplitLines(actual);
            int compared = Math.Min(expectedLines.Length, actualLines.Length);
            var differences = new List<RegressionDifference>();

            for (int i = 0; i < compared && differences.Count < maxDifferences; i++)
            {
                if (!string.Equals(expectedLines[i], actualLines[i], StringComparison.Ordinal))
                {
                    differences.Add(new RegressionDifference(i + 1, expectedLines[i], actualLines[i]));
                }
            }

            if (expectedLines.Length != actualLines.Length && differences.Count < maxDifferences)
            {
                int firstExtraLine = compared + 1;
                string expectedLine = expectedLines.Length > actualLines.Length ? expectedLines[compared] : string.Empty;
                string actualLine = actualLines.Length > expectedLines.Length ? actualLines[compared] : string.Empty;
                differences.Add(new RegressionDifference(firstExtraLine, expectedLine, actualLine));
            }

            return new RegressionComparison(differences.Count == 0, differences);
        }

        private static string[] SplitLines(string text)
        {
            string normalized = text.Replace("\r\n", "\n").Replace('\r', '\n');
            if (normalized.EndsWith("\n", StringComparison.Ordinal))
            {
                normalized = normalized.Substring(0, normalized.Length - 1);
            }

            return normalized.Length == 0 ? new string[0] : normalized.Split('\n');
        }
    }
}
