#nullable enable

using System;
using System.Collections.Generic;
using System.Text;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Events;
using StealEveryGem.Testing.Commands;
using StealEveryGem.Testing.Snapshots;

namespace StealEveryGem.Testing.Regression
{
    /// <summary>Fresh runtime plus optional observability hooks used by deterministic regression scenarios.</summary>
    public sealed class RegressionSimulationInstance
    {
        public RegressionSimulationInstance(IFastForwardSimulation simulation, IEventBus? eventBus = null, Func<CanonicalSimulationSnapshot>? captureSnapshot = null)
        {
            Simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
            EventBus = eventBus;
            CaptureSnapshot = captureSnapshot;
        }

        public IFastForwardSimulation Simulation { get; }

        public IEventBus? EventBus { get; }

        public Func<CanonicalSimulationSnapshot>? CaptureSnapshot { get; }
    }

    /// <summary>
    /// Executes regression scenarios against fresh deterministic runtime instances. Repetition verifies digest
    /// stability and, when the factory supplies canonical snapshots, reports the first exact state difference.
    /// </summary>
    public sealed class RegressionScenarioRunner
    {
        private readonly Func<RegressionSimulationInstance> _instanceFactory;

        public RegressionScenarioRunner(Func<RegressionSimulationInstance> instanceFactory)
        {
            _instanceFactory = instanceFactory ?? throw new ArgumentNullException(nameof(instanceFactory));
        }

        public RegressionScenarioSuiteResult RunSuite(RegressionScenarioSuite suite)
        {
            if (suite == null)
            {
                throw new ArgumentNullException(nameof(suite));
            }

            RegressionScenario[] scenarios = suite.Scenarios ?? Array.Empty<RegressionScenario>();
            var results = new List<RegressionScenarioResult>(scenarios.Length);
            int passed = 0;
            for (int i = 0; i < scenarios.Length; i++)
            {
                RegressionScenarioResult result = Run(scenarios[i]);
                results.Add(result);
                if (result.Passed)
                {
                    passed++;
                }
            }

            return new RegressionScenarioSuiteResult
            {
                SuiteName = suite.Name ?? string.Empty,
                Passed = passed == results.Count,
                ScenarioCount = results.Count,
                PassedScenarioCount = passed,
                Scenarios = results.ToArray()
            };
        }

        public RegressionScenarioResult Run(RegressionScenario scenario)
        {
            if (scenario == null)
            {
                throw new ArgumentNullException(nameof(scenario));
            }

            scenario.Validate();
            var failures = new StringBuilder();
            string firstDigest = string.Empty;
            CanonicalSimulationSnapshot? firstSnapshot = null;
            RegressionScenarioResult final = new RegressionScenarioResult
            {
                ScenarioName = scenario.Name,
                ReplayDigestStable = true
            };

            for (int replay = 0; replay < scenario.ReplayCount; replay++)
            {
                RegressionSimulationInstance? instance = CreateInstance(failures, replay);
                if (instance == null)
                {
                    break;
                }

                var markers = new List<string>();
                EventSubscription markerSubscription = default;
                bool hasMarkerSubscription = false;
                if (instance.EventBus != null)
                {
                    markerSubscription = instance.EventBus.Subscribe<QaMarkerEvent>(evt => markers.Add(evt.Marker));
                    hasMarkerSubscription = true;
                }

                FastForwardResult result;
                try
                {
                    result = instance.Simulation.Run(scenario.CreateRequest());
                }
                catch (Exception ex)
                {
                    result = new FastForwardResult(
                        FastForwardTerminationReason.Error,
                        0.0,
                        0L,
                        0L,
                        0L,
                        0L,
                        0L,
                        Data.ChamberId.None,
                        string.Empty,
                        ex.GetType().Name + ": " + ex.Message);
                }
                finally
                {
                    if (hasMarkerSubscription)
                    {
                        markerSubscription.Dispose();
                    }
                }

                CanonicalSimulationSnapshot? snapshot = null;
                if (instance.CaptureSnapshot != null)
                {
                    try
                    {
                        snapshot = instance.CaptureSnapshot();
                    }
                    catch (Exception ex)
                    {
                        Append(failures, "replay " + replay + " snapshot capture failed: " + ex.Message);
                    }
                }

                if (replay == 0)
                {
                    firstDigest = result.DeterministicDigest;
                    firstSnapshot = snapshot;
                    final.TerminationReason = result.TerminationReason.ToString();
                    final.ElapsedSeconds = result.ElapsedSeconds;
                    final.FixedStepsAdvanced = result.FixedStepsAdvanced;
                    final.GemsExcavated = result.GemsExcavated;
                    final.GemsFenced = result.GemsFenced;
                    final.DollarCents = result.DollarCents;
                    final.FurthestChamber = result.FurthestChamber.ToString();
                    final.Digest = result.DeterministicDigest;

                    ValidateScenarioExpectations(scenario, result, markers, instance.EventBus != null, failures);
                }
                else
                {
                    if (!string.Equals(firstDigest, result.DeterministicDigest, StringComparison.Ordinal))
                    {
                        final.ReplayDigestStable = false;
                        string detail = firstSnapshot != null && snapshot != null
                            ? CanonicalStateDiffer.Compare(firstSnapshot, snapshot).ToString()
                            : string.Empty;
                        Append(failures, "replay " + replay + " digest differs from replay 0" + (detail.Length > 0 ? ": " + detail : string.Empty));
                    }
                    else if (result.TerminationReason.ToString() != final.TerminationReason)
                    {
                        final.ReplayDigestStable = false;
                        Append(failures, "replay " + replay + " termination differs despite equal digest");
                    }
                }
            }

            if (!string.IsNullOrEmpty(scenario.Expect.ExpectedDigest) && !string.Equals(firstDigest, scenario.Expect.ExpectedDigest, StringComparison.Ordinal))
            {
                Append(failures, "digest " + firstDigest + " did not match expected golden digest " + scenario.Expect.ExpectedDigest);
            }

            final.FailureMessage = failures.ToString();
            final.Passed = failures.Length == 0 && final.ReplayDigestStable;
            return final;
        }

        private RegressionSimulationInstance? CreateInstance(StringBuilder failures, int replay)
        {
            try
            {
                RegressionSimulationInstance instance = _instanceFactory();
                if (instance == null)
                {
                    Append(failures, "replay " + replay + " factory returned null");
                    return null;
                }

                return instance;
            }
            catch (Exception ex)
            {
                Append(failures, "replay " + replay + " factory failed: " + ex.Message);
                return null;
            }
        }

        private static void ValidateScenarioExpectations(
            RegressionScenario scenario,
            FastForwardResult result,
            List<string> markers,
            bool hasEventBus,
            StringBuilder failures)
        {
            RegressionScenarioExpectation expect = scenario.Expect ?? new RegressionScenarioExpectation();
            if (expect.RequireSuccess && !result.Succeeded)
            {
                Append(failures, "run terminated as " + result.TerminationReason + ": " + result.ErrorMessage);
            }

            if (result.GemsExcavated < expect.MinGemsExcavated)
            {
                Append(failures, "gems excavated " + result.GemsExcavated + " below minimum " + expect.MinGemsExcavated);
            }

            if (result.GemsFenced < expect.MinGemsFenced)
            {
                Append(failures, "gems fenced " + result.GemsFenced + " below minimum " + expect.MinGemsFenced);
            }

            if (result.DollarCents < expect.MinDollarCents)
            {
                Append(failures, "dollar cents " + result.DollarCents + " below minimum " + expect.MinDollarCents);
            }

            if (expect.MinimumFurthestChamber != Data.ChamberId.None && (int)result.FurthestChamber < (int)expect.MinimumFurthestChamber)
            {
                Append(failures, "furthest chamber " + result.FurthestChamber + " below minimum " + expect.MinimumFurthestChamber);
            }

            string[] requiredMarkers = expect.RequiredMarkers ?? Array.Empty<string>();
            if (requiredMarkers.Length > 0 && !hasEventBus)
            {
                Append(failures, "scenario requires marker observation but the regression instance does not expose an event bus");
            }

            for (int i = 0; i < requiredMarkers.Length; i++)
            {
                if (!markers.Contains(requiredMarkers[i]))
                {
                    Append(failures, "required marker missing: " + requiredMarkers[i]);
                }
            }
        }

        private static void Append(StringBuilder builder, string message)
        {
            if (builder.Length > 0)
            {
                builder.Append("; ");
            }

            builder.Append(message);
        }
    }
}
