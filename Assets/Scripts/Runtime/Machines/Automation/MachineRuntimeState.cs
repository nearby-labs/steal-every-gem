#nullable enable

using System.Collections.Generic;
using StealEveryGem.Core.Contracts;

namespace StealEveryGem.Machines.Automation
{
    internal enum MachineTransferPhase
    {
        None = 0,
        Filling = 1,
        Transporting = 2,
        WaitingToDeliver = 3,
        Returning = 4
    }

    internal sealed class MachineRuntimeState
    {
        public MachineRuntimeState(MachineInstanceId id, MachineOperationalState initialState)
        {
            Id = id;
            InitialState = initialState;
            OperationalState = initialState;
            AssignedPlayerIndex = -1;
        }

        public MachineInstanceId Id { get; }

        public MachineOperationalState InitialState { get; }

        public MachineOperationalState OperationalState;

        public int UpgradeLevel;

        public int AssignedPlayerIndex;

        public bool IsOpen;

        public bool DispatchRequested;

        public double ExtractionAccumulator;

        public double BatchAccumulator;

        public double CooldownRemaining;

        public double TransferRemaining;

        public double ReturnRemaining;

        public double DeliveryRetryRemaining;

        public double StreamDeliveryRemaining;

        public MachineTransferPhase TransferPhase = MachineTransferPhase.None;

        public int TransferOwnerPlayerIndex = -1;

        public readonly GemPayload Hopper = new GemPayload();

        public readonly GemPayload Cargo = new GemPayload();

        public readonly List<GemPayload> PayloadBatches = new List<GemPayload>(2);

        public readonly List<int> PayloadBatchOwners = new List<int>(2);

        public long LifetimeExtractedGemCount;

        public long LifetimeDeliveredGemCount;

        public long TotalQueuedGemCount
        {
            get
            {
                long total = Hopper.TotalCount + Cargo.TotalCount;
                for (int i = 0; i < PayloadBatches.Count; i++)
                {
                    total += PayloadBatches[i].TotalCount;
                }

                return total;
            }
        }

        public bool HasPayload => TotalQueuedGemCount > 0L;

        public MachineStateSnapshot CreateSnapshot(float nominalGemsPerSecond)
        {
            return new MachineStateSnapshot
            {
                Id = Id,
                OperationalState = OperationalState,
                UpgradeLevel = UpgradeLevel,
                AssignedPlayerIndex = AssignedPlayerIndex,
                NominalGemsPerSecond = nominalGemsPerSecond,
                QueuedGemCount = TotalQueuedGemCount,
                HasPayload = HasPayload
            };
        }

        public void ClearTransientWork()
        {
            ExtractionAccumulator = 0.0;
            BatchAccumulator = 0.0;
            CooldownRemaining = 0.0;
            TransferRemaining = 0.0;
            ReturnRemaining = 0.0;
            DeliveryRetryRemaining = 0.0;
            StreamDeliveryRemaining = 0.0;
            TransferPhase = MachineTransferPhase.None;
            TransferOwnerPlayerIndex = -1;
        }
    }
}
