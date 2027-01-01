using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;

namespace StealEveryGem.Testing.SpikeQA
{
    public sealed class BenchmarkOptions
    {
        public BenchmarkOptions(
            int warmupIterations = 2,
            int measuredIterations = 10,
            long operationsPerIteration = 1,
            bool forceGarbageCollectionBeforeMeasurement = true,
            Func<long> memoryProbe = null)
        {
            if (warmupIterations < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(warmupIterations));
            }

            if (measuredIterations <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(measuredIterations));
            }

            if (operationsPerIteration <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(operationsPerIteration));
            }

            WarmupIterations = warmupIterations;
            MeasuredIterations = measuredIterations;
            OperationsPerIteration = operationsPerIteration;
            ForceGarbageCollectionBeforeMeasurement = forceGarbageCollectionBeforeMeasurement;
            MemoryProbe = memoryProbe;
        }

        public int WarmupIterations { get; }
        public int MeasuredIterations { get; }
        public long OperationsPerIteration { get; }
        public bool ForceGarbageCollectionBeforeMeasurement { get; }
        public Func<long> MemoryProbe { get; }
    }

    public sealed class BenchmarkBudget
    {
        public BenchmarkBudget(double maxMeanMilliseconds = double.PositiveInfinity, double minOperationsPerSecond = 0.0, long maxAllocatedBytes = long.MaxValue)
        {
            if (double.IsNaN(maxMeanMilliseconds)
                || (maxMeanMilliseconds <= 0.0 && !double.IsPositiveInfinity(maxMeanMilliseconds)))
            {
                throw new ArgumentOutOfRangeException(nameof(maxMeanMilliseconds));
            }

            if (double.IsNaN(minOperationsPerSecond) || minOperationsPerSecond < 0.0)
            {
                throw new ArgumentOutOfRangeException(nameof(minOperationsPerSecond));
            }

            if (maxAllocatedBytes < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxAllocatedBytes));
            }

            MaxMeanMilliseconds = maxMeanMilliseconds;
            MinOperationsPerSecond = minOperationsPerSecond;
            MaxAllocatedBytes = maxAllocatedBytes;
        }

        public double MaxMeanMilliseconds { get; }
        public double MinOperationsPerSecond { get; }
        public long MaxAllocatedBytes { get; }

        public IReadOnlyList<InvariantViolation> Evaluate(BenchmarkMeasurement measurement)
        {
            if (measurement == null)
            {
                throw new ArgumentNullException(nameof(measurement));
            }

            var violations = new List<InvariantViolation>();
            if (measurement.MeanMilliseconds > MaxMeanMilliseconds)
            {
                violations.Add(new InvariantViolation(
                    "benchmark-mean-time",
                    measurement.Name,
                    "Mean milliseconds exceeded the performance budget."));
            }

            if (measurement.OperationsPerSecond < MinOperationsPerSecond)
            {
                violations.Add(new InvariantViolation(
                    "benchmark-throughput",
                    measurement.Name,
                    "Throughput fell below the performance budget."));
            }

            if (measurement.AllocatedBytesDelta >= 0 && measurement.AllocatedBytesDelta > MaxAllocatedBytes)
            {
                violations.Add(new InvariantViolation(
                    "benchmark-allocation",
                    measurement.Name,
                    "Allocated bytes exceeded the performance budget."));
            }

            return violations;
        }
    }

    public sealed class BenchmarkCase
    {
        public BenchmarkCase(string name, Action<int> iterationBody, BenchmarkOptions options = null, Func<long> checksumProbe = null, BenchmarkBudget budget = null)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                throw new ArgumentException("Benchmark cases require a name.", nameof(name));
            }

            Name = name.Trim();
            IterationBody = iterationBody ?? throw new ArgumentNullException(nameof(iterationBody));
            Options = options ?? new BenchmarkOptions();
            ChecksumProbe = checksumProbe;
            Budget = budget;
        }

        public string Name { get; }
        public Action<int> IterationBody { get; }
        public BenchmarkOptions Options { get; }
        public Func<long> ChecksumProbe { get; }
        public BenchmarkBudget Budget { get; }
    }

    public sealed class BenchmarkMeasurement
    {
        public BenchmarkMeasurement(
            string name,
            int measuredIterations,
            long operationsPerIteration,
            double totalMilliseconds,
            double meanMilliseconds,
            double medianMilliseconds,
            double minMilliseconds,
            double maxMilliseconds,
            double operationsPerSecond,
            long allocatedBytesDelta,
            int gen0CollectionsDelta,
            int gen1CollectionsDelta,
            int gen2CollectionsDelta,
            long checksum)
        {
            Name = name ?? string.Empty;
            MeasuredIterations = measuredIterations;
            OperationsPerIteration = operationsPerIteration;
            TotalMilliseconds = totalMilliseconds;
            MeanMilliseconds = meanMilliseconds;
            MedianMilliseconds = medianMilliseconds;
            MinMilliseconds = minMilliseconds;
            MaxMilliseconds = maxMilliseconds;
            OperationsPerSecond = operationsPerSecond;
            AllocatedBytesDelta = allocatedBytesDelta;
            Gen0CollectionsDelta = gen0CollectionsDelta;
            Gen1CollectionsDelta = gen1CollectionsDelta;
            Gen2CollectionsDelta = gen2CollectionsDelta;
            Checksum = checksum;
        }

        public string Name { get; }
        public int MeasuredIterations { get; }
        public long OperationsPerIteration { get; }
        public double TotalMilliseconds { get; }
        public double MeanMilliseconds { get; }
        public double MedianMilliseconds { get; }
        public double MinMilliseconds { get; }
        public double MaxMilliseconds { get; }
        public double OperationsPerSecond { get; }
        public long AllocatedBytesDelta { get; }
        public int Gen0CollectionsDelta { get; }
        public int Gen1CollectionsDelta { get; }
        public int Gen2CollectionsDelta { get; }
        public long Checksum { get; }
    }

    public sealed class BenchmarkCaseResult
    {
        public BenchmarkCaseResult(BenchmarkMeasurement measurement, IList<InvariantViolation> budgetViolations)
        {
            Measurement = measurement ?? throw new ArgumentNullException(nameof(measurement));
            BudgetViolations = new ReadOnlyCollection<InvariantViolation>(budgetViolations ?? new List<InvariantViolation>());
        }

        public BenchmarkMeasurement Measurement { get; }
        public ReadOnlyCollection<InvariantViolation> BudgetViolations { get; }
        public bool PassedBudget
        {
            get { return BudgetViolations.Count == 0; }
        }
    }

    /// <summary>
    /// Engine-independent benchmark runner executable in EditMode, PlayMode, or a development player.
    /// It captures distribution statistics rather than relying on a single noisy timing sample.
    /// </summary>
    public static class BenchmarkRunner
    {
        public static BenchmarkCaseResult Run(BenchmarkCase benchmarkCase)
        {
            if (benchmarkCase == null)
            {
                throw new ArgumentNullException(nameof(benchmarkCase));
            }

            BenchmarkOptions options = benchmarkCase.Options;
            for (int i = 0; i < options.WarmupIterations; i++)
            {
                benchmarkCase.IterationBody(i);
            }

            if (options.ForceGarbageCollectionBeforeMeasurement)
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
                GC.Collect();
            }

            var samples = new double[options.MeasuredIterations];
            long memoryBefore = MeasureMemory(options.MemoryProbe);
            int gen0Before = GC.CollectionCount(0);
            int gen1Before = GC.CollectionCount(1);
            int gen2Before = GC.CollectionCount(2);

            double totalMilliseconds = 0.0;
            for (int i = 0; i < options.MeasuredIterations; i++)
            {
                long startTimestamp = Stopwatch.GetTimestamp();
                benchmarkCase.IterationBody(i);
                long endTimestamp = Stopwatch.GetTimestamp();
                double elapsedMilliseconds = (endTimestamp - startTimestamp) * 1000.0 / Stopwatch.Frequency;
                samples[i] = elapsedMilliseconds;
                totalMilliseconds += elapsedMilliseconds;
            }

            long memoryAfter = MeasureMemory(options.MemoryProbe);
            int gen0After = GC.CollectionCount(0);
            int gen1After = GC.CollectionCount(1);
            int gen2After = GC.CollectionCount(2);

            Array.Sort(samples);
            double mean = totalMilliseconds / options.MeasuredIterations;
            double median = options.MeasuredIterations % 2 == 1
                ? samples[options.MeasuredIterations / 2]
                : (samples[(options.MeasuredIterations / 2) - 1] + samples[options.MeasuredIterations / 2]) / 2.0;
            double operationsPerSecond = mean <= 0.0
                ? double.PositiveInfinity
                : options.OperationsPerIteration * 1000.0 / mean;
            long checksum = benchmarkCase.ChecksumProbe == null ? 0L : benchmarkCase.ChecksumProbe();

            var measurement = new BenchmarkMeasurement(
                benchmarkCase.Name,
                options.MeasuredIterations,
                options.OperationsPerIteration,
                totalMilliseconds,
                mean,
                median,
                samples[0],
                samples[samples.Length - 1],
                operationsPerSecond,
                memoryBefore >= 0L && memoryAfter >= 0L ? memoryAfter - memoryBefore : -1L,
                gen0After - gen0Before,
                gen1After - gen1Before,
                gen2After - gen2Before,
                checksum);

            IReadOnlyList<InvariantViolation> violations = benchmarkCase.Budget == null
                ? new List<InvariantViolation>()
                : benchmarkCase.Budget.Evaluate(measurement);
            return new BenchmarkCaseResult(measurement, violations as IList<InvariantViolation> ?? new List<InvariantViolation>(violations));
        }

        private static long MeasureMemory(Func<long> memoryProbe)
        {
            if (memoryProbe == null)
            {
                return -1L;
            }

            try
            {
                return memoryProbe();
            }
            catch (Exception exception) when (exception is NotSupportedException || exception is InvalidOperationException || exception is TypeLoadException)
            {
                return -1L;
            }
        }
    }
}
