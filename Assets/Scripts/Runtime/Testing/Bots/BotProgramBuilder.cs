#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Save;
using StealEveryGem.Data;
using StealEveryGem.Testing.Commands;

namespace StealEveryGem.Testing.Bots
{
    /// <summary>Deterministic builder for high-level time-scheduled bot commands.</summary>
    public sealed class BotProgramBuilder
    {
        private readonly ISaveJsonSerializer _serializer;
        private readonly List<ScheduledSimulationCommand> _commands = new List<ScheduledSimulationCommand>();
        public BotProgramBuilder(ISaveJsonSerializer serializer)
        {
            _serializer = serializer ?? throw new ArgumentNullException(nameof(serializer));
        }

        public int Count => _commands.Count;

        public BotProgramBuilder AddExcavate(double atTime, int playerIndex, ChamberId chamber, GemChunkCoordinate target, int radius, long maxCount, ToolId tool = ToolId.BareHands)
        {
            var payload = new ExcavateToBagPayload
            {
                PlayerIndex = playerIndex,
                Chamber = chamber,
                X = target.X,
                Y = target.Y,
                Z = target.Z,
                Radius = radius,
                MaxCount = maxCount,
                Tool = tool
            };
            return Add(atTime, "excavate_to_bag", payload);
        }

        public BotProgramBuilder AddFenceBag(double atTime, int playerIndex)
        {
            return Add(atTime, "fence_bag", new PlayerOnlyPayload { PlayerIndex = playerIndex });
        }

        public BotProgramBuilder AddPurchase(double atTime, int playerIndex, string offerId)
        {
            return Add(atTime, "purchase", new PurchaseCommandPayload { PlayerIndex = playerIndex, OfferId = offerId });
        }

        public BotProgramBuilder AddMachine(double atTime, MachineKind kind, ChamberId chamber, int machineIndex, MachineCommandType command, int intPayload = 0, float floatPayload = 0f)
        {
            return Add(atTime, "machine", new MachineCommandPayload
            {
                Kind = kind,
                Chamber = chamber,
                MachineIndex = machineIndex,
                Command = command,
                IntPayload = intPayload,
                FloatPayload = floatPayload
            });
        }

        public BotProgramBuilder AddUnlockTool(double atTime, int playerIndex, ToolId tool)
        {
            return Add(atTime, "unlock_tool", new ToolCommandPayload { PlayerIndex = playerIndex, Tool = tool });
        }

        public BotProgramBuilder AddSelectTool(double atTime, int playerIndex, ToolId tool)
        {
            return Add(atTime, "select_tool", new ToolCommandPayload { PlayerIndex = playerIndex, Tool = tool });
        }

        public BotProgramBuilder AddSave(double atTime, string slotId, string displayName = "QA Bot Save")
        {
            return Add(atTime, "save_game", new SaveGameCommandPayload { SlotId = slotId, DisplayName = displayName });
        }

        public BotProgramBuilder AddLoad(double atTime, string slotId)
        {
            return Add(atTime, "load_game", new SaveGameCommandPayload { SlotId = slotId, DisplayName = "QA Bot Save" });
        }

        public BotProgramBuilder AddAssertInvariants(double atTime)
        {
            return Add(atTime, "assert_invariants", new PlayerOnlyPayload());
        }

        public BotProgramBuilder AddMarker(double atTime, string marker, string details = "")
        {
            return Add(atTime, "marker", new MarkerCommandPayload { Marker = marker, Details = details });
        }

        public BotProgramBuilder AddPresentationProbe(double atTime, string probeId, float volume = 0.5f, float intensity = 0.5f, float scale = 1f)
        {
            return Add(atTime, "presentation_probe", new PresentationProbePayload
            {
                ProbeId = probeId,
                Volume = volume,
                Intensity = intensity,
                Scale = scale
            });
        }

        public BotProgramBuilder Add<TPayload>(double atTime, string verb, TPayload payload)
        {
            if (!double.IsFinite(atTime) || atTime < 0.0)
            {
                throw new ArgumentOutOfRangeException(nameof(atTime), "Command time must be finite and non-negative.");
            }

            if (string.IsNullOrWhiteSpace(verb))
            {
                throw new ArgumentException("Command verb is required.", nameof(verb));
            }

            string payloadJson = payload == null ? string.Empty : _serializer.Serialize(payload);
            _commands.Add(new ScheduledSimulationCommand { AtTime = atTime, Verb = verb, PayloadJson = payloadJson });
            return this;
        }

        public ScheduledSimulationCommand[] Build()
        {
            var indexed = new IndexedCommand[_commands.Count];
            for (int i = 0; i < _commands.Count; i++)
            {
                indexed[i] = new IndexedCommand(_commands[i], i);
            }

            Array.Sort(indexed, CompareIndexedCommands);

            var result = new ScheduledSimulationCommand[indexed.Length];
            for (int i = 0; i < indexed.Length; i++)
            {
                result[i] = indexed[i].Command;
            }

            return result;
        }

        private static int CompareIndexedCommands(IndexedCommand left, IndexedCommand right)
        {
            int time = left.Command.AtTime.CompareTo(right.Command.AtTime);
            return time != 0 ? time : left.Index.CompareTo(right.Index);
        }

        private readonly struct IndexedCommand
        {
            public IndexedCommand(ScheduledSimulationCommand command, int index)
            {
                Command = command;
                Index = index;
            }

            public ScheduledSimulationCommand Command { get; }

            public int Index { get; }
        }
    }
}
