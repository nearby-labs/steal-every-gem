#nullable enable

using System;
using System.IO;
using System.Text;
using StealEveryGem.Core.Save;

namespace StealEveryGem.Testing.Regression
{
    public static class RegressionReportFormatter
    {
        public static string ToJson(RegressionScenarioSuiteResult result, ISaveJsonSerializer serializer)
        {
            if (result == null)
            {
                throw new ArgumentNullException(nameof(result));
            }

            if (serializer == null)
            {
                throw new ArgumentNullException(nameof(serializer));
            }

            return serializer.Serialize(result);
        }

        public static string ToMarkdownSummary(RegressionScenarioSuiteResult result)
        {
            if (result == null)
            {
                throw new ArgumentNullException(nameof(result));
            }

            var builder = new StringBuilder(1024);
            builder.Append("# Regression Scenario Report\n\n");
            builder.Append("Suite: ").Append(result.SuiteName).Append("\n\n");
            builder.Append("Passed: ").Append(result.Passed ? "yes" : "no").Append(" (")
                .Append(result.PassedScenarioCount).Append('/').Append(result.ScenarioCount).Append(" scenarios)\n\n");
            builder.Append("| Scenario | Result | Termination | Excavated | Fenced | Dollars | Digest | Notes |\n");
            builder.Append("| --- | --- | --- | ---: | ---: | ---: | --- | --- |\n");
            for (int i = 0; i < result.Scenarios.Length; i++)
            {
                RegressionScenarioResult scenario = result.Scenarios[i];
                builder.Append('|').Append(Escape(scenario.ScenarioName))
                    .Append('|').Append(scenario.Passed ? "pass" : "fail")
                    .Append('|').Append(Escape(scenario.TerminationReason))
                    .Append('|').Append(scenario.GemsExcavated)
                    .Append('|').Append(scenario.GemsFenced)
                    .Append('|').Append((scenario.DollarCents / 100.0).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture))
                    .Append('|').Append(scenario.Digest.Length >= 12 ? scenario.Digest.Substring(0, 12) : scenario.Digest)
                    .Append('|').Append(Escape(scenario.FailureMessage))
                    .Append("|\n");
            }

            return builder.ToString();
        }

        public static void WriteArtifacts(RegressionScenarioSuiteResult result, ISaveJsonSerializer serializer, string jsonPath, string markdownPath)
        {
            WriteUtf8(jsonPath, ToJson(result, serializer));
            WriteUtf8(markdownPath, ToMarkdownSummary(result));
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

        private static string Escape(string value)
        {
            return (value ?? string.Empty).Replace("|", "\\|").Replace("\n", " ");
        }
    }
}
