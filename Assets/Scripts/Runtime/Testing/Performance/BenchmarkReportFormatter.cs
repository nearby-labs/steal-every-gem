#nullable enable

using System;
using System.Globalization;
using System.IO;
using System.Text;
using StealEveryGem.Core.Save;

namespace StealEveryGem.Testing.Performance
{
    public static class BenchmarkReportFormatter
    {
        public static string ToJson(FastForwardBenchmarkReport report, ISaveJsonSerializer serializer)
        {
            if (report == null)
            {
                throw new ArgumentNullException(nameof(report));
            }

            if (serializer == null)
            {
                throw new ArgumentNullException(nameof(serializer));
            }

            return serializer.Serialize(report);
        }

        public static string ToMarkdownSummary(FastForwardBenchmarkReport report)
        {
            if (report == null)
            {
                throw new ArgumentNullException(nameof(report));
            }

            var builder = new StringBuilder(1024);
            builder.Append("# Fast-Forward Benchmark Report\n\n");
            builder.Append("Passed: ").Append(report.Passed ? "yes" : "no").Append(" (")
                .Append(report.PassedCaseCount).Append('/').Append(report.CaseCount).Append(" cases)\n\n");
            builder.Append("| Case | Result | Mean ms | Median ms | P95 ms | Mean bytes | Sim seconds/wall second | Notes |\n");
            builder.Append("| --- | --- | ---: | ---: | ---: | ---: | ---: | --- |\n");
            for (int i = 0; i < report.Cases.Length; i++)
            {
                FastForwardBenchmarkResult result = report.Cases[i];
                builder.Append('|').Append(Escape(result.CaseName))
                    .Append('|').Append(result.Passed ? "pass" : "fail")
                    .Append('|').Append(F(result.MeanWallMilliseconds))
                    .Append('|').Append(F(result.MedianWallMilliseconds))
                    .Append('|').Append(F(result.P95WallMilliseconds))
                    .Append('|').Append(F(result.MeanAllocatedBytes))
                    .Append('|').Append(F(result.MeanSimulatedSecondsPerWallSecond))
                    .Append('|').Append(Escape(result.FailureMessage))
                    .Append("|\n");
            }

            return builder.ToString();
        }

        public static void WriteArtifacts(FastForwardBenchmarkReport report, ISaveJsonSerializer serializer, string jsonPath, string markdownPath)
        {
            if (string.IsNullOrWhiteSpace(jsonPath))
            {
                throw new ArgumentException("A JSON artifact path is required.", nameof(jsonPath));
            }

            if (string.IsNullOrWhiteSpace(markdownPath))
            {
                throw new ArgumentException("A Markdown artifact path is required.", nameof(markdownPath));
            }

            WriteUtf8(jsonPath, ToJson(report, serializer));
            WriteUtf8(markdownPath, ToMarkdownSummary(report));
        }

        private static void WriteUtf8(string path, string content)
        {
            string directory = Path.GetDirectoryName(path) ?? string.Empty;
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(path, content, new UTF8Encoding(false));
        }

        private static string F(double value)
        {
            return value.ToString("0.###", CultureInfo.InvariantCulture);
        }

        private static string Escape(string value)
        {
            return (value ?? string.Empty).Replace("|", "\\|").Replace("\n", " ");
        }
    }
}
