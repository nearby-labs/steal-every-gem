#nullable enable

using System;
using System.Collections.Generic;

namespace StealEveryGem.Netcode
{
    /// <summary>
    /// Data-driven co-op network tuning. The defaults follow the multiplayer research budget:
    /// 60 Hz simulation, 30 Hz snapshots, compact excavation batches at 10 Hz, and conservative
    /// sub-MTU snapshot fragments. No value here is engine- or transport-specific.
    /// </summary>
    [Serializable]
    public sealed class CoopNetworkConfig
    {
        public int ProtocolVersion = CoopNetworkConstants.CurrentProtocolVersion;
        public int GenerationVersion = CoopNetworkConstants.CurrentGenerationVersion;
        public int MaxPlayers = CoopNetworkConstants.MaxPlayers;
        public int SimulationTickRate = 60;
        public int NetworkTickRate = 30;
        public int ExcavationBatchRateHz = 10;
        public int EventPayloadBudgetBytes = CoopNetworkConstants.DefaultEventPayloadBudgetBytes;
        public int EventJournalCapacity = CoopNetworkConstants.DefaultEventJournalCapacity;
        public int SnapshotFragmentPayloadBytes = CoopNetworkConstants.DefaultFragmentPayloadBytes;
        public int SnapshotMaxInFlightFragments = 8;
        public int SnapshotFragmentsPerTick = 2;
        public int LedgerChunksPerSnapshotBlock = CoopNetworkConstants.DefaultLedgerChunksPerSnapshotBlock;
        public int MaxExcavationActionsPerSecond = 12;
        public long MaxExcavationGemsPerAction = 1000000L;
        public float MaxExcavationRadiusMeters = 64.0f;
        public long InterestHysteresisTicks = 30;
        public long AutomationLeaseTicks = 60 * 60;
        public int CheckpointIntervalTicks = 300;
        public int StateUpdateIntervalTicks = 15;
        public int MigrationCompressedBudgetBytes = 8 * 1024 * 1024;
        public int MigrationWarningBudgetBytes = 7 * 1024 * 1024;
        public bool AllowLateJoin = true;
        public bool RequireStableReconnectAdoption = true;
        public bool RequireSyncCompleteBeforeGameplay = true;

        public static CoopNetworkConfig CreateDefault()
        {
            return new CoopNetworkConfig();
        }

        public CoopNetworkConfig Clone()
        {
            return (CoopNetworkConfig)MemberwiseClone();
        }

        public void Validate()
        {
            var errors = new List<string>();
            if (!Validate(errors))
            {
                throw new InvalidOperationException("Invalid co-op network configuration: " + string.Join("; ", errors));
            }
        }

        public bool Validate(ICollection<string> errors)
        {
            if (errors == null)
            {
                throw new ArgumentNullException(nameof(errors));
            }

            int initialCount = errors.Count;
            ValidatePositive(errors, ProtocolVersion, nameof(ProtocolVersion));
            ValidatePositive(errors, GenerationVersion, nameof(GenerationVersion));
            ValidatePositive(errors, SimulationTickRate, nameof(SimulationTickRate));
            ValidatePositive(errors, NetworkTickRate, nameof(NetworkTickRate));
            ValidatePositive(errors, ExcavationBatchRateHz, nameof(ExcavationBatchRateHz));
            ValidatePositive(errors, EventPayloadBudgetBytes, nameof(EventPayloadBudgetBytes));
            ValidatePositive(errors, EventJournalCapacity, nameof(EventJournalCapacity));
            ValidatePositive(errors, SnapshotFragmentPayloadBytes, nameof(SnapshotFragmentPayloadBytes));
            ValidatePositive(errors, SnapshotMaxInFlightFragments, nameof(SnapshotMaxInFlightFragments));
            ValidatePositive(errors, SnapshotFragmentsPerTick, nameof(SnapshotFragmentsPerTick));
            ValidatePositive(errors, LedgerChunksPerSnapshotBlock, nameof(LedgerChunksPerSnapshotBlock));
            ValidatePositive(errors, MaxExcavationActionsPerSecond, nameof(MaxExcavationActionsPerSecond));
            ValidatePositive(errors, MaxExcavationGemsPerAction, nameof(MaxExcavationGemsPerAction));
            ValidatePositive(errors, CheckpointIntervalTicks, nameof(CheckpointIntervalTicks));
            ValidatePositive(errors, StateUpdateIntervalTicks, nameof(StateUpdateIntervalTicks));
            ValidatePositive(errors, MigrationCompressedBudgetBytes, nameof(MigrationCompressedBudgetBytes));

            if (MaxPlayers != CoopNetworkConstants.MaxPlayers)
            {
                errors.Add($"Co-op target requires exactly {CoopNetworkConstants.MaxPlayers} max players; found {MaxPlayers}.");
            }

            if (EventPayloadBudgetBytes > 1200)
            {
                errors.Add("EventPayloadBudgetBytes must stay below the transport MTU after named-message overhead.");
            }

            if (SnapshotFragmentPayloadBytes > 1200)
            {
                errors.Add("SnapshotFragmentPayloadBytes must stay below the transport MTU after named-message overhead.");
            }

            if (MaxExcavationRadiusMeters <= 0.0f || float.IsNaN(MaxExcavationRadiusMeters) || float.IsInfinity(MaxExcavationRadiusMeters))
            {
                errors.Add("MaxExcavationRadiusMeters must be finite and positive.");
            }

            if (NetworkTickRate > SimulationTickRate)
            {
                errors.Add("NetworkTickRate cannot exceed SimulationTickRate.");
            }

            if (MigrationWarningBudgetBytes >= MigrationCompressedBudgetBytes)
            {
                errors.Add("MigrationWarningBudgetBytes must be lower than MigrationCompressedBudgetBytes.");
            }

            if (InterestHysteresisTicks < 0 || AutomationLeaseTicks <= 0)
            {
                errors.Add("Interest hysteresis must be non-negative and automation leases must be positive.");
            }

            return errors.Count == initialCount;
        }

        private static void ValidatePositive(ICollection<string> errors, long value, string name)
        {
            if (value <= 0)
            {
                errors.Add($"CoopNetworkConfig.{name} must be positive; found {value}.");
            }
        }
    }
}
