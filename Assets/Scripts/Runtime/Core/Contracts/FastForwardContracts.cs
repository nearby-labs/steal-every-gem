#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Data;

namespace StealEveryGem.Core.Contracts
{
    [Serializable]
    public sealed class ScheduledSimulationCommand
    {
        public double AtTime;
        public string Verb = string.Empty;
        public string PayloadJson = string.Empty;
    }

    [Flags]
    public enum FastForwardStopConditions
    {
        None = 0,
        FirstGemSale = 1 << 0,
        FirstPurchase = 1 << 1,
        ChamberEmptied = 1 << 2,
        Error = 1 << 3
    }

    public enum FastForwardTerminationReason
    {
        CompletedDuration = 0,
        MaxStepsReached = 1,
        StopConditionReached = 2,
        ValidationFailed = 3,
        Error = 4
    }

    public sealed class FastForwardRequest
    {
        public FastForwardRequest(
            ulong seed,
            double durationSeconds,
            double fixedDeltaTime,
            int maxSteps,
            FastForwardStopConditions stopConditions,
            ScheduledSimulationCommand[]? commands)
        {
            if (seed == 0UL)
            {
                throw new ArgumentOutOfRangeException(nameof(seed), "Fast-forward seed must be non-zero.");
            }

            if (!IsFinite(durationSeconds) || durationSeconds < 0.0)
            {
                throw new ArgumentOutOfRangeException(nameof(durationSeconds), "Duration must be finite and non-negative.");
            }

            if (!IsFinite(fixedDeltaTime) || fixedDeltaTime <= 0.0)
            {
                throw new ArgumentOutOfRangeException(nameof(fixedDeltaTime), "Fixed delta must be finite and positive.");
            }

            if (maxSteps <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxSteps), "Max steps must be positive.");
            }

            Seed = seed;
            DurationSeconds = durationSeconds;
            FixedDeltaTime = fixedDeltaTime;
            MaxSteps = maxSteps;
            StopConditions = stopConditions;
            Commands = commands != null ? (ScheduledSimulationCommand[])commands.Clone() : Array.Empty<ScheduledSimulationCommand>();
        }

        public ulong Seed { get; }

        public double DurationSeconds { get; }

        public double FixedDeltaTime { get; }

        public int MaxSteps { get; }

        public FastForwardStopConditions StopConditions { get; }

        public IReadOnlyList<ScheduledSimulationCommand> Commands { get; }

        private static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }
    }

    public sealed class FastForwardResult
    {
        public FastForwardResult(
            FastForwardTerminationReason terminationReason,
            double elapsedSeconds,
            long ticksAdvanced,
            long fixedStepsAdvanced,
            long gemsExcavated,
            long gemsFenced,
            long dollarCents,
            ChamberId furthestChamber,
            string deterministicDigest,
            string errorMessage)
        {
            TerminationReason = terminationReason;
            ElapsedSeconds = elapsedSeconds;
            TicksAdvanced = ticksAdvanced;
            FixedStepsAdvanced = fixedStepsAdvanced;
            GemsExcavated = gemsExcavated;
            GemsFenced = gemsFenced;
            DollarCents = dollarCents;
            FurthestChamber = furthestChamber;
            DeterministicDigest = deterministicDigest ?? string.Empty;
            ErrorMessage = errorMessage ?? string.Empty;
        }

        public FastForwardTerminationReason TerminationReason { get; }

        public double ElapsedSeconds { get; }

        public long TicksAdvanced { get; }

        public long FixedStepsAdvanced { get; }

        public long GemsExcavated { get; }

        public long GemsFenced { get; }

        public long DollarCents { get; }

        public ChamberId FurthestChamber { get; }

        /// <summary>Stable hash of meaningful final simulation state used to detect nondeterminism.</summary>
        public string DeterministicDigest { get; }

        public string ErrorMessage { get; }

        public bool Succeeded => TerminationReason != FastForwardTerminationReason.ValidationFailed &&
                                 TerminationReason != FastForwardTerminationReason.Error;
    }

    /// <summary>
    /// QA/testing service contract. Implementations run the authoritative simulation without rendering and must not
    /// consume player input or wall-clock time.
    /// </summary>
    public interface IFastForwardSimulation
    {
        FastForwardResult Run(FastForwardRequest request);
    }

    public readonly struct FastForwardCompletedEvent
    {
        public FastForwardCompletedEvent(FastForwardResult result)
        {
            Result = result;
        }

        public FastForwardResult Result { get; }
    }
}
