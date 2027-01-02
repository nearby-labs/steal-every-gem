#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Events;
using StealEveryGem.Data;

namespace StealEveryGem.TestSupport
{
    public sealed class ReferencePlayerToolbelt : IPlayerToolbelt
    {
        private readonly IEventBus _events;
        private readonly HashSet<ToolId> _unlocked = new HashSet<ToolId>();
        private ToolId _activeTool = ToolId.BareHands;

        public ReferencePlayerToolbelt(int playerIndex, IEventBus events)
        {
            if (playerIndex < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(playerIndex));
            }

            PlayerIndex = playerIndex;
            _events = events ?? throw new ArgumentNullException(nameof(events));
            _unlocked.Add(ToolId.BareHands);
        }

        public int PlayerIndex { get; }

        public ToolId ActiveTool => _activeTool;

        public bool IsToolUnlocked(ToolId tool)
        {
            return _unlocked.Contains(tool);
        }

        public bool TrySelectTool(ToolId tool)
        {
            if (!Enum.IsDefined(typeof(ToolId), tool) || tool == ToolId.None || !_unlocked.Contains(tool))
            {
                return false;
            }

            ToolId previous = _activeTool;
            _activeTool = tool;
            if (previous != tool)
            {
                _events.Publish(new ActiveToolChangedEvent(PlayerIndex, previous, tool));
            }

            return true;
        }

        public void UnlockTool(ToolId tool)
        {
            if (!Enum.IsDefined(typeof(ToolId), tool) || tool == ToolId.None)
            {
                throw new ArgumentOutOfRangeException(nameof(tool));
            }

            _unlocked.Add(tool);
        }

        public PlayerToolbeltSnapshot CaptureState()
        {
            var tools = new ToolId[_unlocked.Count];
            _unlocked.CopyTo(tools);
            Array.Sort(tools);
            return new PlayerToolbeltSnapshot
            {
                PlayerIndex = PlayerIndex,
                ActiveTool = _activeTool,
                UnlockedTools = tools
            };
        }

        public void RestoreState(PlayerToolbeltSnapshot snapshot)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            if (snapshot.PlayerIndex != PlayerIndex || !Enum.IsDefined(typeof(ToolId), snapshot.ActiveTool) || snapshot.ActiveTool == ToolId.None)
            {
                throw new ArgumentException("Toolbelt snapshot is invalid for this player.", nameof(snapshot));
            }

            var replacement = new HashSet<ToolId>();
            ToolId[] tools = snapshot.UnlockedTools ?? Array.Empty<ToolId>();
            for (int i = 0; i < tools.Length; i++)
            {
                if (!Enum.IsDefined(typeof(ToolId), tools[i]) || tools[i] == ToolId.None || !replacement.Add(tools[i]))
                {
                    throw new ArgumentException("Toolbelt snapshot contains invalid or duplicate tools.", nameof(snapshot));
                }
            }

            if (!replacement.Contains(snapshot.ActiveTool))
            {
                throw new ArgumentException("Toolbelt active tool is not unlocked.", nameof(snapshot));
            }

            _unlocked.Clear();
            foreach (ToolId tool in replacement)
            {
                _unlocked.Add(tool);
            }

            _activeTool = snapshot.ActiveTool;
        }
    }

    /// <summary>Minimal deterministic command-state machine reference; automation extraction behavior belongs to gameplay lanes.</summary>
    public sealed class ReferenceMachineAutomationService : IMachineAutomationService
    {
        private readonly IEventBus _events;
        private readonly Dictionary<MachineInstanceId, MachineStateSnapshot> _states = new Dictionary<MachineInstanceId, MachineStateSnapshot>();

        public ReferenceMachineAutomationService(IEventBus events)
        {
            _events = events ?? throw new ArgumentNullException(nameof(events));
            foreach (ChamberId chamber in new[] { ChamberId.Vault, ChamberId.Strongroom, ChamberId.Hoard })
            {
                var id = new MachineInstanceId(MachineKind.TubePort, chamber, 0);
                _states.Add(id, new MachineStateSnapshot
                {
                    Id = id,
                    OperationalState = MachineOperationalState.Locked,
                    UpgradeLevel = 0,
                    AssignedPlayerIndex = -1,
                    NominalGemsPerSecond = 0f,
                    QueuedGemCount = 0L,
                    HasPayload = false
                });
            }
        }

        public bool TryGetState(MachineInstanceId id, out MachineStateSnapshot snapshot)
        {
            MachineStateSnapshot? found;
            if (_states.TryGetValue(id, out found) && found != null)
            {
                snapshot = Copy(found);
                return true;
            }

            snapshot = null!;
            return false;
        }

        public IReadOnlyList<MachineStateSnapshot> GetStates(MachineKind kind)
        {
            var result = new List<MachineStateSnapshot>();
            foreach (KeyValuePair<MachineInstanceId, MachineStateSnapshot> pair in _states)
            {
                if (pair.Key.Kind == kind)
                {
                    result.Add(Copy(pair.Value));
                }
            }

            result.Sort((left, right) => left.Id.Index != right.Id.Index ? left.Id.Index.CompareTo(right.Id.Index) : left.Id.Chamber.CompareTo(right.Id.Chamber));
            return result;
        }

        public MachineCommandResult Execute(MachineCommand command)
        {
            if (command == null)
            {
                throw new ArgumentNullException(nameof(command));
            }

            MachineStateSnapshot? state;
            if (!_states.TryGetValue(command.Target, out state) || state == null)
            {
                return new MachineCommandResult(command, false, "Machine does not exist.");
            }

            MachineStateSnapshot before = Copy(state);
            bool accepted = true;
            string failure = string.Empty;
            switch (command.CommandType)
            {
                case MachineCommandType.Unlock:
                    if (state.OperationalState == MachineOperationalState.Locked)
                    {
                        state.OperationalState = MachineOperationalState.Idle;
                    }
                    else
                    {
                        accepted = false;
                        failure = "Machine is not locked.";
                    }
                    break;
                case MachineCommandType.Repair:
                    if (state.OperationalState == MachineOperationalState.Broken)
                    {
                        state.OperationalState = MachineOperationalState.Repaired;
                    }
                    else
                    {
                        accepted = false;
                        failure = "Machine is not broken.";
                    }
                    break;
                case MachineCommandType.Enable:
                case MachineCommandType.Open:
                    if (state.OperationalState == MachineOperationalState.Idle || state.OperationalState == MachineOperationalState.Disabled || state.OperationalState == MachineOperationalState.Repaired)
                    {
                        state.OperationalState = MachineOperationalState.Active;
                    }
                    else
                    {
                        accepted = false;
                        failure = "Machine cannot be enabled from state " + state.OperationalState + ".";
                    }
                    break;
                case MachineCommandType.Disable:
                case MachineCommandType.Close:
                    if (state.OperationalState == MachineOperationalState.Active)
                    {
                        state.OperationalState = MachineOperationalState.Disabled;
                    }
                    else
                    {
                        accepted = false;
                        failure = "Machine is not active.";
                    }
                    break;
                case MachineCommandType.AssignPlayer:
                    if (command.IntPayload < 0)
                    {
                        accepted = false;
                        failure = "Assigned player index cannot be negative.";
                    }
                    else
                    {
                        state.AssignedPlayerIndex = command.IntPayload;
                    }
                    break;
                case MachineCommandType.ClearAssignment:
                    state.AssignedPlayerIndex = -1;
                    break;
                default:
                    accepted = false;
                    failure = "Unknown machine command.";
                    break;
            }

            if (accepted)
            {
                _events.Publish(new MachineStateChangedEvent(before, Copy(state)));
            }

            return new MachineCommandResult(command, accepted, failure);
        }

        public MachineAutomationSnapshot CaptureState()
        {
            var keys = new List<MachineInstanceId>(_states.Keys);
            keys.Sort(CompareMachineIds);
            var result = new MachineStateSnapshot[keys.Count];
            for (int i = 0; i < keys.Count; i++)
            {
                result[i] = Copy(_states[keys[i]]);
            }

            return new MachineAutomationSnapshot { Machines = result };
        }

        public void RestoreState(MachineAutomationSnapshot snapshot)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            MachineStateSnapshot[] machines = snapshot.Machines ?? Array.Empty<MachineStateSnapshot>();
            var replacement = new Dictionary<MachineInstanceId, MachineStateSnapshot>();
            for (int i = 0; i < machines.Length; i++)
            {
                MachineStateSnapshot state = machines[i];
                if (state == null || !Enum.IsDefined(typeof(MachineKind), state.Id.Kind) || !Enum.IsDefined(typeof(ChamberId), state.Id.Chamber) ||
                    state.Id.Chamber == ChamberId.None || state.Id.Index < 0 || !Enum.IsDefined(typeof(MachineOperationalState), state.OperationalState) ||
                    state.UpgradeLevel < 0 || state.AssignedPlayerIndex < -1 || state.QueuedGemCount < 0 || !float.IsFinite(state.NominalGemsPerSecond) ||
                    state.NominalGemsPerSecond < 0f || replacement.ContainsKey(state.Id))
                {
                    throw new ArgumentException("Machine snapshot contains invalid state.", nameof(snapshot));
                }

                replacement.Add(state.Id, Copy(state));
            }

            _states.Clear();
            foreach (KeyValuePair<MachineInstanceId, MachineStateSnapshot> pair in replacement)
            {
                _states.Add(pair.Key, pair.Value);
            }
        }

        private static int CompareMachineIds(MachineInstanceId left, MachineInstanceId right)
        {
            int chamber = left.Chamber.CompareTo(right.Chamber);
            if (chamber != 0)
            {
                return chamber;
            }

            int kind = left.Kind.CompareTo(right.Kind);
            return kind != 0 ? kind : left.Index.CompareTo(right.Index);
        }

        private static MachineStateSnapshot Copy(MachineStateSnapshot value)
        {
            return new MachineStateSnapshot
            {
                Id = value.Id,
                OperationalState = value.OperationalState,
                UpgradeLevel = value.UpgradeLevel,
                AssignedPlayerIndex = value.AssignedPlayerIndex,
                NominalGemsPerSecond = value.NominalGemsPerSecond,
                QueuedGemCount = value.QueuedGemCount,
                HasPayload = value.HasPayload
            };
        }
    }
}
