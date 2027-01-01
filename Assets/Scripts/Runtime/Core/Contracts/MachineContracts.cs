#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Data;

namespace StealEveryGem.Core.Contracts
{
    public enum MachineKind
    {
        TubePort = 0,
        IntakeBell = 1,
        FloorChute = 2,
        TransportDrone = 3,
        Phantom = 4,
        FloorFence = 5,
        CargoLift = 6,
        TeleportButton = 7
    }

    public enum MachineOperationalState
    {
        Locked = 0,
        Broken = 1,
        Repaired = 2,
        Idle = 3,
        Active = 4,
        Disabled = 5
    }

    [Serializable]
    public struct MachineInstanceId : IEquatable<MachineInstanceId>
    {
        public MachineKind Kind;
        public ChamberId Chamber;
        public int Index;

        public MachineInstanceId(MachineKind kind, ChamberId chamber, int index)
        {
            Kind = kind;
            Chamber = chamber;
            Index = index;
        }

        public bool Equals(MachineInstanceId other)
        {
            return Kind == other.Kind && Chamber == other.Chamber && Index == other.Index;
        }

        public override bool Equals(object? obj)
        {
            return obj is MachineInstanceId other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = (int)Kind;
                hash = (hash * 397) ^ (int)Chamber;
                hash = (hash * 397) ^ Index;
                return hash;
            }
        }

        public override string ToString()
        {
            return Chamber + "/" + Kind + "/" + Index;
        }
    }

    [Serializable]
    public sealed class MachineStateSnapshot
    {
        public MachineInstanceId Id;
        public MachineOperationalState OperationalState;
        public int UpgradeLevel;
        public int AssignedPlayerIndex = -1;
        public float NominalGemsPerSecond;
        public long QueuedGemCount;
        public bool HasPayload;
    }

    [Serializable]
    public sealed class MachineAutomationSnapshot
    {
        public MachineStateSnapshot[] Machines = Array.Empty<MachineStateSnapshot>();
    }

    public enum MachineCommandType
    {
        Repair = 0,
        Unlock = 1,
        Enable = 2,
        Disable = 3,
        Open = 4,
        Close = 5,
        AssignPlayer = 6,
        ClearAssignment = 7
    }

    public sealed class MachineCommand
    {
        public MachineCommand(MachineInstanceId target, MachineCommandType commandType, int intPayload = 0, float floatPayload = 0.0f)
        {
            Target = target;
            CommandType = commandType;
            IntPayload = intPayload;
            FloatPayload = floatPayload;
        }

        public MachineInstanceId Target { get; }

        public MachineCommandType CommandType { get; }

        public int IntPayload { get; }

        public float FloatPayload { get; }
    }

    public sealed class MachineCommandResult
    {
        public MachineCommandResult(MachineCommand command, bool accepted, string failureReason)
        {
            Command = command ?? throw new ArgumentNullException(nameof(command));
            Accepted = accepted;
            FailureReason = failureReason ?? string.Empty;
        }

        public MachineCommand Command { get; }

        public bool Accepted { get; }

        public string FailureReason { get; }
    }

    public interface IMachineAutomationService : IStatefulSimulation<MachineAutomationSnapshot>
    {
        bool TryGetState(MachineInstanceId id, out MachineStateSnapshot snapshot);

        IReadOnlyList<MachineStateSnapshot> GetStates(MachineKind kind);

        MachineCommandResult Execute(MachineCommand command);
    }

    public readonly struct MachineStateChangedEvent
    {
        public MachineStateChangedEvent(MachineStateSnapshot before, MachineStateSnapshot after)
        {
            Before = before;
            After = after;
        }

        public MachineStateSnapshot Before { get; }

        public MachineStateSnapshot After { get; }
    }

    public readonly struct MachineProcessedGemsEvent
    {
        public MachineProcessedGemsEvent(MachineInstanceId machine, GemStack[] processed, long tickIndex)
        {
            Machine = machine;
            Processed = processed;
            TickIndex = tickIndex;
        }

        public MachineInstanceId Machine { get; }

        public GemStack[] Processed { get; }

        public long TickIndex { get; }
    }
}
