#nullable enable

using System;

namespace StealEveryGem.Testing.Regression
{
    [Serializable]
    public sealed class RegressionScenarioResult
    {
        public string ScenarioName = string.Empty;
        public bool Passed;
        public bool ReplayDigestStable;
        public string TerminationReason = string.Empty;
        public double ElapsedSeconds;
        public long FixedStepsAdvanced;
        public long GemsExcavated;
        public long GemsFenced;
        public long DollarCents;
        public string FurthestChamber = string.Empty;
        public string Digest = string.Empty;
        public string FailureMessage = string.Empty;
    }

    [Serializable]
    public sealed class RegressionScenarioSuiteResult
    {
        public const int CurrentSchemaVersion = 1;

        public int SchemaVersion = CurrentSchemaVersion;
        public string SuiteName = string.Empty;
        public bool Passed;
        public int ScenarioCount;
        public int PassedScenarioCount;
        public RegressionScenarioResult[] Scenarios = Array.Empty<RegressionScenarioResult>();
    }
}
