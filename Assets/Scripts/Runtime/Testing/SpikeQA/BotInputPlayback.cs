using System;
using System.Collections.Generic;

namespace StealEveryGem.Testing.SpikeQA
{
    public interface IBotInputCommandMapper
    {
        IEnumerable<SimulationCommand> Map(long tick, BotInputSample sample);
    }

    public sealed class DelegateBotInputCommandMapper : IBotInputCommandMapper
    {
        private readonly Func<long, BotInputSample, IEnumerable<SimulationCommand>> _map;

        public DelegateBotInputCommandMapper(Func<long, BotInputSample, IEnumerable<SimulationCommand>> map)
        {
            _map = map ?? throw new ArgumentNullException(nameof(map));
        }

        public IEnumerable<SimulationCommand> Map(long tick, BotInputSample sample)
        {
            return _map(tick, sample);
        }
    }

    /// <summary>
    /// Replays sparse input-state recordings as a deterministic command source. Samples persist until replaced,
    /// so a held primary button naturally produces a command on every fixed tick.
    /// </summary>
    public sealed class BotInputPlayback : ISimulationCommandSource
    {
        private static readonly SimulationCommand[] EmptyCommands = new SimulationCommand[0];
        private readonly BotInputRecording _recording;
        private readonly IBotInputCommandMapper _mapper;

        public BotInputPlayback(BotInputRecording recording, IBotInputCommandMapper mapper)
        {
            _recording = recording ?? throw new ArgumentNullException(nameof(recording));
            _mapper = mapper ?? throw new ArgumentNullException(nameof(mapper));
        }

        public BotInputRecording Recording
        {
            get { return _recording; }
        }

        public BotInputSample GetSampleAtTick(long tick)
        {
            return _recording.GetSampleAtTick(tick);
        }

        public IReadOnlyList<SimulationCommand> GetCommandsForTick(long tick)
        {
            if (tick < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(tick));
            }

            BotInputSample sample = _recording.GetSampleAtTick(tick);
            bool replayingLaterState = sample.Tick != tick;
            bool hasEdgeTriggeredInput = sample.ToolIndex >= 0
                || sample.LookYawMilliDegrees != 0
                || sample.LookPitchMilliDegrees != 0;
            if (replayingLaterState && hasEdgeTriggeredInput)
            {
                // Tool selection and look deltas are edge-triggered input events even though buttons/axes are level-triggered state.
                sample = new BotInputSample(
                    tick,
                    sample.MoveForwardMilli,
                    sample.MoveRightMilli,
                    0,
                    0,
                    sample.Buttons,
                    BotInputSample.NoToolChange);
            }

            IEnumerable<SimulationCommand> mapped = _mapper.Map(tick, sample);
            if (mapped == null)
            {
                return EmptyCommands;
            }

            var commands = new List<SimulationCommand>();
            foreach (SimulationCommand command in mapped)
            {
                if (command.Tick != tick)
                {
                    throw new InvalidOperationException("Bot command mapper emitted a command for the wrong tick.");
                }

                commands.Add(command);
            }

            return commands;
        }
    }

    /// <summary>
    /// Example executable mapping used by SpikeQA tests: primary collects, interact fences,
    /// secondary cracks geodes, and tool-index changes equip already-owned tools.
    /// </summary>
    public sealed class ReferenceHeistBotCommandMapper : IBotInputCommandMapper
    {
        public IEnumerable<SimulationCommand> Map(long tick, BotInputSample sample)
        {
            if (sample.ToolIndex >= 0)
            {
                yield return new SimulationCommand(tick, ReferenceHeistVerbs.EquipTool, sample.ToolIndex, "bot");
            }

            if ((sample.Buttons & BotInputButtons.Primary) != 0)
            {
                yield return new SimulationCommand(tick, ReferenceHeistVerbs.Collect, 1.0, "bot");
            }

            if ((sample.Buttons & BotInputButtons.Interact) != 0)
            {
                yield return new SimulationCommand(tick, ReferenceHeistVerbs.FenceBag, 0.0, "bot");
            }

            if ((sample.Buttons & BotInputButtons.Secondary) != 0)
            {
                yield return new SimulationCommand(tick, ReferenceHeistVerbs.CrackGeode, 0.0, "bot");
            }
        }
    }
}
