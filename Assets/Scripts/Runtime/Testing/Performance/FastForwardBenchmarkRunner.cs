#nullable enable

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using StealEveryGem.Core.Contracts;

namespace StealEveryGem.Testing.Performance
{
    /// <summary>
    /// Measures fast-forward wall-time cost, managed allocation, success rate, and deterministic digest stability.
    /// The runner accepts a simulation factory so every iteration can use a fresh GameRuntime. Reusing a mutable
    /// simulation instance across iterations is possible only through the explicit single-instance constructor and
    /// is not appropriate for authoritative regression gates.
    /// </summary>
    public sealed class FastForwardBenchmarkRunner
    {
        private readonly Func<IFastForwardSimulation> _simulationFactory;

        public FastForwardBenchmarkRunner(Func<IFastForwardSimulation> simulationFactory)
        {
            _simulationFactory = simulationFactory ?? throw new ArgumentNullException(nameof(simulationFactory));
        }

        public FastForwardBenchmarkRunner(IFastForwardSimulation simulation)
            : this(() => simulation ?? throw new InvalidOperationException("Benchmark simulation instance is missing."))
        {
        }

        public FastForwardBenchmarkReport Run(IEnumerable<FastForwardBenchmarkCase> cases)
        {
            if (cases == null)
            {
                throw new ArgumentNullException(nameof(cases));
            }

            var results = new List<FastForwardBenchmarkResult>();
            foreach (FastForwardBenchmarkCase benchmarkCase in cases)
            {
                if (benchmarkCase == null)
                {
                    throw new ArgumentException("Benchmark collection cannot contain null cases.", nameof(cases));
                }

                results.Add(RunCase(benchmarkCase));
            }

            int passed = 0;
            for (int i = 0; i < results.Count; i++)
            {
                if (results[i].Passed)
                {
                    passed++;
                }
            }

            return new FastForwardBenchmarkReport
            {
                Passed = passed == results.Count,
                CaseCount = results.Count,
                PassedCaseCount = passed,
                Cases = results.ToArray()
            };
        }

        public FastForwardBenchmarkResult RunCase(FastForwardBenchmarkCase benchmarkCase)
        {
            if (benchmarkCase == null)
            {
                throw new ArgumentNullException(nameof(benchmarkCase));
            }

            benchmarkCase.Validate();
            for (int i = 0; i < benchmarkCase.WarmupIterations; i++)
            {
                RunIteration(benchmarkCase.CreateRequest());
            }

            var samples = new List<FastForwardBenchmarkIteration>(benchmarkCase.MeasurementIterations);
            for (int i = 0; i < benchmarkCase.MeasurementIterations; i++)
            {
                FastForwardBenchmarkIteration sample = RunIteration(benchmarkCase.CreateRequest());
                sample.Iteration = i;
                samples.Add(sample);
            }

            bool digestStable = AreDigestsStable(samples);
            bool runsSucceeded = true;
            var failure = new StringBuilder();
            for (int i = 0; i < samples.Count; i++)
            {
                if (!string.IsNullOrEmpty(samples[i].ErrorMessage) ||
                    samples[i].TerminationReason == FastForwardTerminationReason.Error.ToString() ||
                    samples[i].TerminationReason == FastForwardTerminationReason.ValidationFailed.ToString())
                {
                    runsSucceeded = false;
                    AppendFailure(failure, "iteration " + i + " failed: " + samples[i].ErrorMessage);
                }
            }

            double meanMs = Mean(samples, s => s.ElapsedWallMilliseconds);
            double medianMs = Median(samples, s => s.ElapsedWallMilliseconds);
            double p95Ms = Percentile95(samples, s => s.ElapsedWallMilliseconds);
            double maxMs = Max(samples, s => s.ElapsedWallMilliseconds);
            double meanBytes = Mean(samples, s => s.AllocatedBytes);
            double p95Bytes = Percentile95(samples, s => s.AllocatedBytes);
            double throughput = Mean(samples, s => s.ElapsedWallMilliseconds > 0.0 ? s.SimulatedSeconds / (s.ElapsedWallMilliseconds / 1000.0) : 0.0);

            PerformanceBudget budget = benchmarkCase.Budget;
            if (!digestStable)
            {
                AppendFailure(failure, "deterministic digest changed across repeated identical runs");
            }

            if (!runsSucceeded)
            {
                // The concrete iteration failure is already in the message.
            }
            else if (meanMs > budget.MaxMeanRunMilliseconds)
            {
                AppendFailure(failure, "mean run time " + meanMs + " ms exceeds budget " + budget.MaxMeanRunMilliseconds + " ms");
            }

            if (p95Ms > budget.MaxP95RunMilliseconds)
            {
                AppendFailure(failure, "p95 run time " + p95Ms + " ms exceeds budget " + budget.MaxP95RunMilliseconds + " ms");
            }

            if (maxMs > budget.MaxSingleRunMilliseconds)
            {
                AppendFailure(failure, "max run time " + maxMs + " ms exceeds budget " + budget.MaxSingleRunMilliseconds + " ms");
            }

            if (meanBytes > budget.MaxMeanAllocatedBytes)
            {
                AppendFailure(failure, "mean allocation " + meanBytes + " bytes exceeds budget " + budget.MaxMeanAllocatedBytes + " bytes");
            }

            if (p95Bytes > budget.MaxP95AllocatedBytes)
            {
                AppendFailure(failure, "p95 allocation " + p95Bytes + " bytes exceeds budget " + budget.MaxP95AllocatedBytes + " bytes");
            }

            return new FastForwardBenchmarkResult
            {
                CaseName = benchmarkCase.Name,
                Passed = digestStable && runsSucceeded && failure.Length == 0,
                DeterministicDigestStable = digestStable,
                MeanWallMilliseconds = meanMs,
                MedianWallMilliseconds = medianMs,
                P95WallMilliseconds = p95Ms,
                MaxWallMilliseconds = maxMs,
                MeanAllocatedBytes = meanBytes,
                P95AllocatedBytes = p95Bytes,
                MeanSimulatedSecondsPerWallSecond = throughput,
                Iterations = samples.Count,
                FailureMessage = failure.ToString(),
                Samples = samples.ToArray()
            };
        }

        private FastForwardBenchmarkIteration RunIteration(FastForwardRequest request)
        {
            IFastForwardSimulation simulation;
            try
            {
                simulation = _simulationFactory();
            }
            catch (Exception ex)
            {
                return new FastForwardBenchmarkIteration
                {
                    TerminationReason = FastForwardTerminationReason.Error.ToString(),
                    ErrorMessage = "Benchmark simulation factory failed: " + ex.Message
                };
            }

            long beforeBytes = GC.GetAllocatedBytesForCurrentThread();
            Stopwatch stopwatch = Stopwatch.StartNew();
            try
            {
                FastForwardResult result = simulation.Run(request);
                stopwatch.Stop();
                return new FastForwardBenchmarkIteration
                {
                    ElapsedWallMilliseconds = stopwatch.Elapsed.TotalMilliseconds,
                    AllocatedBytes = Math.Max(0L, GC.GetAllocatedBytesForCurrentThread() - beforeBytes),
                    FixedStepsAdvanced = result.FixedStepsAdvanced,
                    SimulatedSeconds = result.ElapsedSeconds,
                    TerminationReason = result.TerminationReason.ToString(),
                    Digest = result.DeterministicDigest,
                    ErrorMessage = result.ErrorMessage
                };
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                return new FastForwardBenchmarkIteration
                {
                    ElapsedWallMilliseconds = stopwatch.Elapsed.TotalMilliseconds,
                    AllocatedBytes = Math.Max(0L, GC.GetAllocatedBytesForCurrentThread() - beforeBytes),
                    TerminationReason = FastForwardTerminationReason.Error.ToString(),
                    ErrorMessage = ex.GetType().Name + ": " + ex.Message
                };
            }
        }

        private static bool AreDigestsStable(List<FastForwardBenchmarkIteration> samples)
        {
            if (samples.Count == 0)
            {
                return false;
            }

            string first = samples[0].Digest;
            if (string.IsNullOrEmpty(first))
            {
                return false;
            }

            for (int i = 1; i < samples.Count; i++)
            {
                if (!string.Equals(first, samples[i].Digest, StringComparison.Ordinal))
                {
                    return false;
                }
            }

            return true;
        }

        private static double Mean<T>(List<T> samples, Func<T, double> selector)
        {
            if (samples.Count == 0)
            {
                return 0.0;
            }

            double sum = 0.0;
            for (int i = 0; i < samples.Count; i++)
            {
                sum += selector(samples[i]);
            }

            return sum / samples.Count;
        }

        private static double Median<T>(List<T> samples, Func<T, double> selector)
        {
            double[] values = SortedValues(samples, selector);
            if (values.Length == 0)
            {
                return 0.0;
            }

            int middle = values.Length / 2;
            return values.Length % 2 == 0 ? (values[middle - 1] + values[middle]) * 0.5 : values[middle];
        }

        private static double Percentile95<T>(List<T> samples, Func<T, double> selector)
        {
            double[] values = SortedValues(samples, selector);
            if (values.Length == 0)
            {
                return 0.0;
            }

            int index = Math.Max(0, (int)Math.Ceiling(values.Length * 0.95) - 1);
            return values[index];
        }

        private static double Max<T>(List<T> samples, Func<T, double> selector)
        {
            double max = 0.0;
            for (int i = 0; i < samples.Count; i++)
            {
                max = Math.Max(max, selector(samples[i]));
            }

            return max;
        }

        private static double[] SortedValues<T>(List<T> samples, Func<T, double> selector)
        {
            var values = new double[samples.Count];
            for (int i = 0; i < samples.Count; i++)
            {
                values[i] = selector(samples[i]);
            }

            Array.Sort(values);
            return values;
        }

        private static void AppendFailure(StringBuilder builder, string message)
        {
            if (builder.Length > 0)
            {
                builder.Append("; ");
            }

            builder.Append(message);
        }
    }
}
