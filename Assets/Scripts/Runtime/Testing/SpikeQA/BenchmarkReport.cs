using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;
using System.IO;

namespace StealEveryGem.Testing.SpikeQA
{
    public sealed class BenchmarkReport
    {
        public BenchmarkReport(DateTimeOffset generatedUtc, BenchmarkEnvironment environment, IList<BenchmarkCaseResult> results)
        {
            GeneratedUtc = generatedUtc;
            Environment = environment ?? throw new ArgumentNullException(nameof(environment));
            Results = new ReadOnlyCollection<BenchmarkCaseResult>(results ?? new List<BenchmarkCaseResult>());
        }

        public DateTimeOffset GeneratedUtc { get; }
        public BenchmarkEnvironment Environment { get; }
        public ReadOnlyCollection<BenchmarkCaseResult> Results { get; }

        public bool PassedAllBudgets
        {
            get
            {
                for (int i = 0; i < Results.Count; i++)
                {
                    if (!Results[i].PassedBudget)
                    {
                        return false;
                    }
                }

                return true;
            }
        }
    }

    public sealed class BenchmarkReportFiles
    {
        public BenchmarkReportFiles(string jsonPath, string csvPath)
        {
            JsonPath = jsonPath ?? throw new ArgumentNullException(nameof(jsonPath));
            CsvPath = csvPath ?? throw new ArgumentNullException(nameof(csvPath));
        }

        public string JsonPath { get; }
        public string CsvPath { get; }
    }

    public static class BenchmarkSuiteRunner
    {
        public static BenchmarkReport Run(IEnumerable<BenchmarkCase> cases, DateTimeOffset? generatedUtc = null)
        {
            if (cases == null)
            {
                throw new ArgumentNullException(nameof(cases));
            }

            var results = new List<BenchmarkCaseResult>();
            foreach (BenchmarkCase benchmarkCase in cases)
            {
                results.Add(BenchmarkRunner.Run(benchmarkCase));
            }

            return new BenchmarkReport(
                generatedUtc ?? DateTimeOffset.UtcNow,
                UnityReflectionBenchmarkProbe.Capture(),
                results);
        }
    }

    public static class BenchmarkReportWriter
    {
        public static string ToJson(BenchmarkReport report)
        {
            if (report == null)
            {
                throw new ArgumentNullException(nameof(report));
            }

            var builder = new StringBuilder(2048);
            builder.Append("{\n");
            builder.Append("  \"formatVersion\": 1,\n");
            builder.Append("  \"generatedUtc\": \"").Append(report.GeneratedUtc.UtcDateTime.ToString("O", CultureInfo.InvariantCulture)).Append("\",\n");
            builder.Append("  \"passedAllBudgets\": ").Append(report.PassedAllBudgets ? "true" : "false").Append(",\n");
            builder.Append("  \"environment\": {");
            int environmentIndex = 0;
            foreach (KeyValuePair<string, string> pair in report.Environment.Values)
            {
                if (environmentIndex > 0)
                {
                    builder.Append(',');
                }

                builder.Append('\n').Append("    \"").Append(EscapeJson(pair.Key)).Append("\": \"").Append(EscapeJson(pair.Value)).Append("\"");
                environmentIndex++;
            }

            builder.Append('\n').Append("  },\n");
            builder.Append("  \"cases\": [");
            for (int i = 0; i < report.Results.Count; i++)
            {
                BenchmarkCaseResult result = report.Results[i];
                BenchmarkMeasurement measurement = result.Measurement;
                if (i > 0)
                {
                    builder.Append(',');
                }

                builder.Append('\n').Append("    {\n");
                AppendJsonProperty(builder, "name", measurement.Name, true, 6);
                AppendJsonNumber(builder, "measuredIterations", measurement.MeasuredIterations, 6);
                AppendJsonNumber(builder, "operationsPerIteration", measurement.OperationsPerIteration, 6);
                AppendJsonNumber(builder, "totalMilliseconds", measurement.TotalMilliseconds, 6);
                AppendJsonNumber(builder, "meanMilliseconds", measurement.MeanMilliseconds, 6);
                AppendJsonNumber(builder, "medianMilliseconds", measurement.MedianMilliseconds, 6);
                AppendJsonNumber(builder, "minMilliseconds", measurement.MinMilliseconds, 6);
                AppendJsonNumber(builder, "maxMilliseconds", measurement.MaxMilliseconds, 6);
                AppendJsonNumber(builder, "operationsPerSecond", measurement.OperationsPerSecond, 6);
                AppendJsonNumber(builder, "allocatedBytesDelta", measurement.AllocatedBytesDelta, 6);
                AppendJsonNumber(builder, "gen0CollectionsDelta", measurement.Gen0CollectionsDelta, 6);
                AppendJsonNumber(builder, "gen1CollectionsDelta", measurement.Gen1CollectionsDelta, 6);
                AppendJsonNumber(builder, "gen2CollectionsDelta", measurement.Gen2CollectionsDelta, 6);
                AppendJsonNumber(builder, "checksum", measurement.Checksum, 6);
                builder.Append("      \"passedBudget\": ").Append(result.PassedBudget ? "true" : "false").Append(",\n");
                builder.Append("      \"budgetViolations\": [");
                for (int violationIndex = 0; violationIndex < result.BudgetViolations.Count; violationIndex++)
                {
                    if (violationIndex > 0)
                    {
                        builder.Append(',');
                    }

                    builder.Append("\"").Append(EscapeJson(result.BudgetViolations[violationIndex].ToString())).Append("\"");
                }

                builder.Append("]\n");
                builder.Append("    }");
            }

            builder.Append('\n').Append("  ]\n");
            builder.Append('}');
            return builder.ToString();
        }

        public static string ToCsv(BenchmarkReport report)
        {
            if (report == null)
            {
                throw new ArgumentNullException(nameof(report));
            }

            var builder = new StringBuilder(1024);
            builder.Append("name,measuredIterations,operationsPerIteration,meanMilliseconds,medianMilliseconds,minMilliseconds,maxMilliseconds,operationsPerSecond,allocatedBytesDelta,gen0Delta,gen1Delta,gen2Delta,checksum,passedBudget\n");
            for (int i = 0; i < report.Results.Count; i++)
            {
                BenchmarkCaseResult result = report.Results[i];
                BenchmarkMeasurement measurement = result.Measurement;
                builder.Append(EscapeCsv(measurement.Name)).Append(',')
                    .Append(measurement.MeasuredIterations.ToString(CultureInfo.InvariantCulture)).Append(',')
                    .Append(measurement.OperationsPerIteration.ToString(CultureInfo.InvariantCulture)).Append(',')
                    .Append(measurement.MeanMilliseconds.ToString("R", CultureInfo.InvariantCulture)).Append(',')
                    .Append(measurement.MedianMilliseconds.ToString("R", CultureInfo.InvariantCulture)).Append(',')
                    .Append(measurement.MinMilliseconds.ToString("R", CultureInfo.InvariantCulture)).Append(',')
                    .Append(measurement.MaxMilliseconds.ToString("R", CultureInfo.InvariantCulture)).Append(',')
                    .Append(measurement.OperationsPerSecond.ToString("R", CultureInfo.InvariantCulture)).Append(',')
                    .Append(measurement.AllocatedBytesDelta.ToString(CultureInfo.InvariantCulture)).Append(',')
                    .Append(measurement.Gen0CollectionsDelta.ToString(CultureInfo.InvariantCulture)).Append(',')
                    .Append(measurement.Gen1CollectionsDelta.ToString(CultureInfo.InvariantCulture)).Append(',')
                    .Append(measurement.Gen2CollectionsDelta.ToString(CultureInfo.InvariantCulture)).Append(',')
                    .Append(measurement.Checksum.ToString(CultureInfo.InvariantCulture)).Append(',')
                    .Append(result.PassedBudget ? "true" : "false").Append('\n');
            }

            return builder.ToString();
        }

        public static BenchmarkReportFiles WriteAll(BenchmarkReport report, string directoryPath, string fileBaseName = "spikeqa-benchmark")
        {
            if (report == null)
            {
                throw new ArgumentNullException(nameof(report));
            }

            if (string.IsNullOrWhiteSpace(directoryPath))
            {
                throw new ArgumentException("A report directory is required.", nameof(directoryPath));
            }

            if (string.IsNullOrWhiteSpace(fileBaseName) || fileBaseName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            {
                throw new ArgumentException("The report file base name is invalid.", nameof(fileBaseName));
            }

            Directory.CreateDirectory(directoryPath);
            string jsonPath = Path.Combine(directoryPath, fileBaseName + ".json");
            string csvPath = Path.Combine(directoryPath, fileBaseName + ".csv");
            File.WriteAllText(jsonPath, ToJson(report), Encoding.UTF8);
            File.WriteAllText(csvPath, ToCsv(report), Encoding.UTF8);
            return new BenchmarkReportFiles(jsonPath, csvPath);
        }

        private static void AppendJsonProperty(StringBuilder builder, string name, string value, bool comma, int indent)
        {
            builder.Append(new string(' ', indent)).Append('\"').Append(name).Append("\": \"").Append(EscapeJson(value)).Append('\"');
            builder.Append(comma ? ",\n" : "\n");
        }

        private static void AppendJsonNumber(StringBuilder builder, string name, long value, int indent)
        {
            builder.Append(new string(' ', indent)).Append('\"').Append(name).Append("\": ")
                .Append(value.ToString(CultureInfo.InvariantCulture)).Append(",\n");
        }

        private static void AppendJsonNumber(StringBuilder builder, string name, int value, int indent)
        {
            builder.Append(new string(' ', indent)).Append('\"').Append(name).Append("\": ")
                .Append(value.ToString(CultureInfo.InvariantCulture)).Append(",\n");
        }

        private static void AppendJsonNumber(StringBuilder builder, string name, double value, int indent)
        {
            string formatted = double.IsNaN(value) || double.IsInfinity(value)
                ? "null"
                : value.ToString("R", CultureInfo.InvariantCulture);
            builder.Append(new string(' ', indent)).Append('\"').Append(name).Append("\": ")
                .Append(formatted).Append(",\n");
        }

        private static string EscapeJson(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            var escaped = new StringBuilder(value.Length + 8);
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                switch (c)
                {
                    case '\\':
                        escaped.Append("\\\\");
                        break;
                    case '"':
                        escaped.Append("\\\"");
                        break;
                    case '\b':
                        escaped.Append("\\b");
                        break;
                    case '\f':
                        escaped.Append("\\f");
                        break;
                    case '\n':
                        escaped.Append("\\n");
                        break;
                    case '\r':
                        escaped.Append("\\r");
                        break;
                    case '\t':
                        escaped.Append("\\t");
                        break;
                    default:
                        if (c < ' ')
                        {
                            escaped.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        }
                        else
                        {
                            escaped.Append(c);
                        }

                        break;
                }
            }

            return escaped.ToString();
        }

        private static string EscapeCsv(string value)
        {
            if (value == null)
            {
                return string.Empty;
            }

            bool quote = value.IndexOfAny(new[] { ',', '"', '\r', '\n' }) >= 0;
            if (!quote)
            {
                return value;
            }

            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }
    }
}
