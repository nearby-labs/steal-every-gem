#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using StealEveryGem.Core.Save;

namespace StealEveryGem.Testing.Regression
{
    public static class RegressionScenarioLoader
    {
        public static RegressionScenarioSuite LoadSuiteJson(string json, ISaveJsonSerializer serializer)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                throw new ArgumentException("Scenario suite JSON is required.", nameof(json));
            }

            if (serializer == null)
            {
                throw new ArgumentNullException(nameof(serializer));
            }

            RegressionScenarioSuite suite = serializer.Deserialize<RegressionScenarioSuite>(json);
            ValidateSuite(suite);
            return suite;
        }

        public static RegressionScenarioSuite LoadSuiteFile(string path, ISaveJsonSerializer serializer)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                throw new ArgumentException("Scenario suite path is required.", nameof(path));
            }

            return LoadSuiteJson(File.ReadAllText(path), serializer);
        }

        public static void ValidateSuite(RegressionScenarioSuite suite)
        {
            if (suite == null)
            {
                throw new ArgumentNullException(nameof(suite));
            }

            if (string.IsNullOrWhiteSpace(suite.Name))
            {
                throw new InvalidOperationException("Regression scenario suite requires a name.");
            }

            RegressionScenario[] scenarios = suite.Scenarios ?? Array.Empty<RegressionScenario>();
            if (scenarios.Length == 0)
            {
                throw new InvalidOperationException("Regression scenario suite " + suite.Name + " contains no scenarios.");
            }

            var names = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < scenarios.Length; i++)
            {
                RegressionScenario scenario = scenarios[i];
                if (scenario == null)
                {
                    throw new InvalidOperationException("Regression scenario suite " + suite.Name + " contains a null scenario.");
                }

                scenario.Validate();
                if (!names.Add(scenario.Name))
                {
                    throw new InvalidOperationException("Regression scenario suite " + suite.Name + " has duplicate scenario name " + scenario.Name + ".");
                }
            }
        }
    }
}
