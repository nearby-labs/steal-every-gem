#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Save;
using StealEveryGem.Data;

namespace StealEveryGem.Machines.Automation
{
    public sealed partial class MachineAutomationService
    {
        public string SaveSectionKey => "machines.automation";

        public int SaveSectionVersion => 1;

        public string CaptureSaveSection(ISaveJsonSerializer serializer)
        {
            if (serializer == null)
            {
                throw new ArgumentNullException(nameof(serializer));
            }

            var data = new MachineAutomationSaveData
            {
                Machines = CaptureMachineEntries(),
                ActiveTools = CaptureActiveTools(),
                CrewFocuses = CaptureCrewFocuses()
            };
            return serializer.Serialize(data);
        }

        public void RestoreSaveSection(string json, int version, ISaveJsonSerializer serializer)
        {
            if (serializer == null)
            {
                throw new ArgumentNullException(nameof(serializer));
            }

            if (version != SaveSectionVersion)
            {
                throw new ArgumentException("Unsupported machines.automation save version " + version + ".", nameof(version));
            }

            var rollback = new MachineAutomationSaveData
            {
                Machines = CaptureMachineEntries(),
                ActiveTools = CaptureActiveTools(),
                CrewFocuses = CaptureCrewFocuses()
            };

            try
            {
                MachineAutomationSaveData data = serializer.Deserialize<MachineAutomationSaveData>(json);
                if (data == null)
                {
                    throw new SaveSerializationException("machines.automation payload is empty.");
                }

                RestoreMachineEntries(data.Machines ?? Array.Empty<MachineRuntimeSaveEntry>());
                RestoreActiveTools(data.ActiveTools ?? Array.Empty<ToolId>());
                RestoreCrewFocuses(data.CrewFocuses ?? Array.Empty<PlayerFocusSaveEntry>());
            }
            catch
            {
                RestoreMachineEntries(rollback.Machines);
                RestoreActiveTools(rollback.ActiveTools);
                RestoreCrewFocuses(rollback.CrewFocuses);
                throw;
            }
        }

        private MachineRuntimeSaveEntry[] CaptureMachineEntries()
        {
            var entries = new MachineRuntimeSaveEntry[_orderedStates.Count];
            for (int i = 0; i < _orderedStates.Count; i++)
            {
                MachineRuntimeState state = _orderedStates[i];
                entries[i] = new MachineRuntimeSaveEntry
                {
                    Id = MachineSaveConversion.Capture(state.Id),
                    OperationalState = state.OperationalState,
                    UpgradeLevel = state.UpgradeLevel,
                    AssignedPlayerIndex = state.AssignedPlayerIndex,
                    IsOpen = state.IsOpen,
                    ExtractionAccumulator = state.ExtractionAccumulator,
                    BatchAccumulator = state.BatchAccumulator,
                    CooldownRemaining = state.CooldownRemaining,
                    TransferRemaining = state.TransferRemaining,
                    ReturnRemaining = state.ReturnRemaining,
                    DeliveryRetryRemaining = state.DeliveryRetryRemaining,
                    StreamDeliveryRemaining = state.StreamDeliveryRemaining,
                    TransferPhase = (int)state.TransferPhase,
                    TransferOwnerPlayerIndex = state.TransferOwnerPlayerIndex,
                    Hopper = MachineSaveConversion.Capture(state.Hopper.ToArray()),
                    Cargo = MachineSaveConversion.Capture(state.Cargo.ToArray()),
                    PayloadBatches = CapturePayloadBatches(state),
                    LifetimeExtractedGemCount = state.LifetimeExtractedGemCount,
                    LifetimeDeliveredGemCount = state.LifetimeDeliveredGemCount
                };
            }

            return entries;
        }

        private static MachinePayloadBatchSaveEntry[] CapturePayloadBatches(MachineRuntimeState state)
        {
            var batches = new MachinePayloadBatchSaveEntry[state.PayloadBatches.Count];
            for (int i = 0; i < batches.Length; i++)
            {
                batches[i] = new MachinePayloadBatchSaveEntry
                {
                    OwnerPlayerIndex = i < state.PayloadBatchOwners.Count ? state.PayloadBatchOwners[i] : -1,
                    Payload = MachineSaveConversion.Capture(state.PayloadBatches[i].ToArray())
                };
            }

            return batches;
        }

        private ToolId[] CaptureActiveTools()
        {
            var tools = new ToolId[_activeTools.Length];
            Array.Copy(_activeTools, tools, tools.Length);
            return tools;
        }

        private PlayerFocusSaveEntry[] CaptureCrewFocuses()
        {
            var focuses = new PlayerFocusSaveEntry[_crewFocuses.Length];
            for (int i = 0; i < focuses.Length; i++)
            {
                focuses[i] = new PlayerFocusSaveEntry
                {
                    PlayerIndex = i,
                    HasFocus = _crewFocuses[i].HasFocus,
                    Coordinate = MachineSaveConversion.Capture(_crewFocuses[i].Coordinate),
                    Radius = _crewFocuses[i].Radius
                };
            }

            return focuses;
        }

        private void RestoreMachineEntries(MachineRuntimeSaveEntry[] entries)
        {
            ResetAllMachines();
            var seen = new HashSet<MachineInstanceId>();
            for (int i = 0; i < entries.Length; i++)
            {
                MachineRuntimeSaveEntry entry = entries[i];
                if (entry == null)
                {
                    throw new SaveSerializationException("machines.automation contains a null machine entry.");
                }

                MachineInstanceId machineId;
                try
                {
                    machineId = MachineSaveConversion.Restore(entry.Id);
                }
                catch (ArgumentException ex)
                {
                    throw new SaveSerializationException("machines.automation contains an invalid machine identifier.", ex);
                }

                MachineRuntimeState state;
                if (!TryGetRuntimeState(machineId, out state))
                {
                    throw new SaveSerializationException("machines.automation contains unknown machine " + machineId + ".");
                }

                if (!seen.Add(machineId))
                {
                    throw new SaveSerializationException("machines.automation contains duplicate machine " + machineId + ".");
                }

                ValidateFinite(entry.ExtractionAccumulator, nameof(entry.ExtractionAccumulator));
                ValidateFinite(entry.BatchAccumulator, nameof(entry.BatchAccumulator));
                ValidateFinite(entry.CooldownRemaining, nameof(entry.CooldownRemaining));
                ValidateFinite(entry.TransferRemaining, nameof(entry.TransferRemaining));
                ValidateFinite(entry.ReturnRemaining, nameof(entry.ReturnRemaining));
                ValidateFinite(entry.DeliveryRetryRemaining, nameof(entry.DeliveryRetryRemaining));
                ValidateFinite(entry.StreamDeliveryRemaining, nameof(entry.StreamDeliveryRemaining));

                state.OperationalState = entry.OperationalState;
                state.UpgradeLevel = Math.Max(0, Math.Min(MachineAutomationTuning.GetMaximumUpgradeLevel(machineId.Kind), entry.UpgradeLevel));
                state.AssignedPlayerIndex = IsValidPlayerIndex(entry.AssignedPlayerIndex) ? entry.AssignedPlayerIndex : -1;
                state.IsOpen = entry.IsOpen;
                state.ExtractionAccumulator = Math.Max(0.0, entry.ExtractionAccumulator);
                state.BatchAccumulator = Math.Max(0.0, entry.BatchAccumulator);
                state.CooldownRemaining = Math.Max(0.0, entry.CooldownRemaining);
                state.TransferRemaining = Math.Max(0.0, entry.TransferRemaining);
                state.ReturnRemaining = Math.Max(0.0, entry.ReturnRemaining);
                state.DeliveryRetryRemaining = Math.Max(0.0, entry.DeliveryRetryRemaining);
                state.StreamDeliveryRemaining = Math.Max(0.0, entry.StreamDeliveryRemaining);
                state.TransferPhase = Enum.IsDefined(typeof(MachineTransferPhase), entry.TransferPhase)
                    ? (MachineTransferPhase)entry.TransferPhase
                    : MachineTransferPhase.None;
                state.TransferOwnerPlayerIndex = IsValidPlayerIndex(entry.TransferOwnerPlayerIndex) ? entry.TransferOwnerPlayerIndex : -1;
                state.Hopper.CopyFrom(MachineSaveConversion.Restore(entry.Hopper));
                state.Cargo.CopyFrom(MachineSaveConversion.Restore(entry.Cargo));
                RestorePayloadBatches(state, entry.PayloadBatches ?? Array.Empty<MachinePayloadBatchSaveEntry>());
                state.LifetimeExtractedGemCount = Math.Max(0L, entry.LifetimeExtractedGemCount);
                state.LifetimeDeliveredGemCount = Math.Max(0L, entry.LifetimeDeliveredGemCount);
            }
        }

        private static void RestorePayloadBatches(MachineRuntimeState state, MachinePayloadBatchSaveEntry[] entries)
        {
            state.PayloadBatches.Clear();
            state.PayloadBatchOwners.Clear();
            for (int i = 0; i < entries.Length; i++)
            {
                MachinePayloadBatchSaveEntry entry = entries[i];
                if (entry == null)
                {
                    continue;
                }

                var payload = new GemPayload();
                payload.CopyFrom(MachineSaveConversion.Restore(entry.Payload));
                state.PayloadBatches.Add(payload);
                state.PayloadBatchOwners.Add(IsValidPlayerIndex(entry.OwnerPlayerIndex) ? entry.OwnerPlayerIndex : -1);
            }
        }

        private void RestoreActiveTools(ToolId[] tools)
        {
            for (int i = 0; i < _activeTools.Length; i++)
            {
                _activeTools[i] = i < tools.Length && Enum.IsDefined(typeof(ToolId), tools[i]) ? tools[i] : ToolId.BareHands;
            }
        }

        private void RestoreCrewFocuses(PlayerFocusSaveEntry[] entries)
        {
            for (int i = 0; i < _crewFocuses.Length; i++)
            {
                _crewFocuses[i].HasFocus = false;
                _crewFocuses[i].Radius = 0.0f;
            }

            for (int i = 0; i < entries.Length; i++)
            {
                PlayerFocusSaveEntry entry = entries[i];
                if (entry == null || !IsValidPlayerIndex(entry.PlayerIndex))
                {
                    continue;
                }

                ValidateFinite(entry.Radius, nameof(entry.Radius));
                PlayerFocus focus = _crewFocuses[entry.PlayerIndex];
                focus.HasFocus = entry.HasFocus;
                focus.Coordinate = MachineSaveConversion.Restore(entry.Coordinate);
                focus.Radius = Math.Max(0.0f, entry.Radius);
            }
        }

        private static void ValidateFinite(double value, string name)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                throw new SaveSerializationException("machines.automation field " + name + " is not finite.");
            }
        }

        private static void ValidateFinite(float value, string name)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
            {
                throw new SaveSerializationException("machines.automation field " + name + " is not finite.");
            }
        }
    }

    [Serializable]
    public sealed class MachineAutomationSaveData
    {
        public MachineRuntimeSaveEntry[] Machines = Array.Empty<MachineRuntimeSaveEntry>();
        public ToolId[] ActiveTools = Array.Empty<ToolId>();
        public PlayerFocusSaveEntry[] CrewFocuses = Array.Empty<PlayerFocusSaveEntry>();
    }

    [Serializable]
    public sealed class MachineRuntimeSaveEntry
    {
        public MachineSaveMachineId Id = new MachineSaveMachineId();
        public MachineOperationalState OperationalState;
        public int UpgradeLevel;
        public int AssignedPlayerIndex = -1;
        public bool IsOpen;
        public double ExtractionAccumulator;
        public double BatchAccumulator;
        public double CooldownRemaining;
        public double TransferRemaining;
        public double ReturnRemaining;
        public double DeliveryRetryRemaining;
        public double StreamDeliveryRemaining;
        public int TransferPhase;
        public int TransferOwnerPlayerIndex = -1;
        public MachineSaveGemStack[] Hopper = Array.Empty<MachineSaveGemStack>();
        public MachineSaveGemStack[] Cargo = Array.Empty<MachineSaveGemStack>();
        public MachinePayloadBatchSaveEntry[] PayloadBatches = Array.Empty<MachinePayloadBatchSaveEntry>();
        public long LifetimeExtractedGemCount;
        public long LifetimeDeliveredGemCount;
    }

    [Serializable]
    public sealed class MachinePayloadBatchSaveEntry
    {
        public int OwnerPlayerIndex = -1;
        public MachineSaveGemStack[] Payload = Array.Empty<MachineSaveGemStack>();
    }

    [Serializable]
    public sealed class PlayerFocusSaveEntry
    {
        public int PlayerIndex;
        public bool HasFocus;
        public MachineSaveGemChunk Coordinate = new MachineSaveGemChunk();
        public float Radius;
    }
}
