using System;
using System.IO;
using NUnit.Framework;
using StealEveryGem.Testing.SpikeQA;

namespace StealEveryGem.Tests.SpikeQA
{
    [TestFixture]
    public sealed class BenchmarkHarnessTests
    {
        [Test]
        public void BenchmarkRunnerCapturesDistributionStatisticsAndChecksum()
        {
            long accumulator = 0L;
            var benchmark = new BenchmarkCase(
                "integer-mix",
                iteration =>
                {
                    for (int i = 0; i < 128; i++)
                    {
                        accumulator = unchecked((accumulator * 31) + iteration + i);
                    }
                },
                new BenchmarkOptions(
                    warmupIterations: 1,
                    measuredIterations: 5,
                    operationsPerIteration: 128,
                    forceGarbageCollectionBeforeMeasurement: false),
                checksumProbe: () => accumulator);

            BenchmarkCaseResult result = BenchmarkRunner.Run(benchmark);

            Assert.That(result.Measurement.MeasuredIterations, Is.EqualTo(5));
            Assert.That(result.Measurement.OperationsPerIteration, Is.EqualTo(128L));
            Assert.That(result.Measurement.MeanMilliseconds, Is.GreaterThanOrEqualTo(0.0));
            Assert.That(result.Measurement.MedianMilliseconds, Is.GreaterThanOrEqualTo(0.0));
            Assert.That(result.Measurement.MinMilliseconds, Is.LessThanOrEqualTo(result.Measurement.MaxMilliseconds));
            Assert.That(result.Measurement.OperationsPerSecond, Is.GreaterThan(0.0));
            Assert.That(result.Measurement.Checksum, Is.Not.EqualTo(0L));
            Assert.That(result.PassedBudget, Is.True);
        }

        [Test]
        public void ImpossibleBudgetProducesExplicitViolation()
        {
            var benchmark = new BenchmarkCase(
                "budget-check",
                iteration => { },
                new BenchmarkOptions(0, 3, 1, false),
                budget: new BenchmarkBudget(minOperationsPerSecond: double.MaxValue));

            BenchmarkCaseResult result = BenchmarkRunner.Run(benchmark);

            Assert.That(result.PassedBudget, Is.False);
            Assert.That(result.BudgetViolations, Has.Count.EqualTo(1));
            Assert.That(result.BudgetViolations[0].Code, Is.EqualTo("benchmark-throughput"));
        }

        [Test]
        public void NonFiniteBudgetsAreRejectedRatherThanSilentlyDisabled()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new BenchmarkBudget(maxMeanMilliseconds: double.NaN));
            Assert.Throws<ArgumentOutOfRangeException>(() => new BenchmarkBudget(minOperationsPerSecond: double.NaN));
        }

        [Test]
        public void ReportWriterEmitsJsonAndCsvWithCaseData()
        {
            long checksumSource = 7L;
            var report = BenchmarkSuiteRunner.Run(
                new[]
                {
                    new BenchmarkCase(
                        "suite-smoke",
                        iteration => checksumSource = unchecked(checksumSource + iteration),
                        new BenchmarkOptions(0, 2, 1, false),
                        () => checksumSource)
                },
                new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero));

            string json = BenchmarkReportWriter.ToJson(report);
            string csv = BenchmarkReportWriter.ToCsv(report);

            Assert.That(json, Does.Contain("\"formatVersion\": 1"));
            Assert.That(json, Does.Contain("suite-smoke"));
            Assert.That(json, Does.Contain("\"environment\""));
            Assert.That(csv, Does.Contain("name,measuredIterations"));
            Assert.That(csv, Does.Contain("suite-smoke"));
            Assert.That(report.Environment.Values.ContainsKey("os"), Is.True);
            Assert.That(report.Environment.Values.ContainsKey("processor-count"), Is.True);

            string directory = Path.Combine(Path.GetTempPath(), "spikeqa-benchmark-report-test", Guid.NewGuid().ToString("N"));
            BenchmarkReportFiles files = BenchmarkReportWriter.WriteAll(report, directory);
            try
            {
                Assert.That(File.Exists(files.JsonPath), Is.True);
                Assert.That(File.Exists(files.CsvPath), Is.True);
                Assert.That(File.ReadAllText(files.JsonPath), Does.Contain("suite-smoke"));
                Assert.That(File.ReadAllText(files.CsvPath), Does.Contain("suite-smoke"));
            }
            finally
            {
                if (Directory.Exists(directory))
                {
                    Directory.Delete(directory, recursive: true);
                }
            }
        }

        [Test]
        public void ReferenceFastForwardBenchmarkMeasuresDomainSimulationTicks()
        {
            BenchmarkCase benchmark = ReferenceBenchmarks.CreateReferenceHeistFastForwardCase(
                ticksPerIteration: 90,
                warmupIterations: 0,
                measuredIterations: 2);

            BenchmarkCaseResult result = BenchmarkRunner.Run(benchmark);

            Assert.That(result.Measurement.Name, Does.Contain("reference-heist-fastforward"));
            Assert.That(result.Measurement.OperationsPerIteration, Is.EqualTo(90L));
            Assert.That(result.Measurement.MeasuredIterations, Is.EqualTo(2));
            Assert.That(result.Measurement.OperationsPerSecond, Is.GreaterThan(0.0));
            Assert.That(result.Measurement.Checksum, Is.Not.EqualTo(0L));
        }

        [Test]
        public void ReflectionProbeIsSafeOutsideUnityAndSuppliesPortableFallbacks()
        {
            BenchmarkEnvironment environment = UnityReflectionBenchmarkProbe.Capture();

            Assert.That(environment.Values.ContainsKey("os"), Is.True);
            Assert.That(environment.Values.ContainsKey("clr"), Is.True);
            long memoryBytes = UnityReflectionBenchmarkProbe.TryGetTotalAllocatedMemoryBytes();
            Assert.That(memoryBytes == -1L || memoryBytes >= 0L, Is.True, "Probe must either report a nonnegative Unity memory value or the portable -1 fallback.");
        }
    }
}
