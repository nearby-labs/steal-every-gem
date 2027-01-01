#nullable enable

using System;

namespace StealEveryGem.Testing.Performance
{
    [Serializable]
    public sealed class FastForwardBenchmarkIteration
    {
        public int Iteration;
        public double ElapsedWallMilliseconds;
        public long AllocatedBytes;
        public long FixedStepsAdvanced;
        public double SimulatedSeconds;
        public string TerminationReason = string.Empty;
        public string Digest = string.Empty;
        public string ErrorMessage = string.Empty;
    }

    [Serializable]
    public sealed class FastForwardBenchmarkResult
    {
        public string CaseName = string.Empty;
        public bool Passed;
        public bool DeterministicDigestStable;
        public double MeanWallMilliseconds;
        public double MedianWallMilliseconds;
        public double P95WallMilliseconds;
        public double MaxWallMilliseconds;
        public double MeanAllocatedBytes;
        public double P95AllocatedBytes;
        public double MeanSimulatedSecondsPerWallSecond;
        public int Iterations;
        public string FailureMessage = string.Empty;
        public FastForwardBenchmarkIteration[] Samples = Array.Empty<FastForwardBenchmarkIteration>();
    }

    [Serializable]
    public sealed class FastForwardBenchmarkReport
    {
        public const int CurrentSchemaVersion = 1;

        public int SchemaVersion = CurrentSchemaVersion;
        public string GeneratedBy = "StealEveryGem QA FastForwardBenchmarkRunner";
        public bool Passed;
        public int CaseCount;
        public int PassedCaseCount;
        public FastForwardBenchmarkResult[] Cases = Array.Empty<FastForwardBenchmarkResult>();
    }
}
