using System;
using System.Collections.Generic;

namespace StealEveryGem.Testing.SpikeQA
{
    public interface ISimulationCommandSource
    {
        IReadOnlyList<SimulationCommand> GetCommandsForTick(long tick);
    }

    public sealed class EmptySimulationCommandSource : ISimulationCommandSource
    {
        public static readonly EmptySimulationCommandSource Instance = new EmptySimulationCommandSource();
        private static readonly SimulationCommand[] EmptyCommands = new SimulationCommand[0];

        private EmptySimulationCommandSource()
        {
        }

        public IReadOnlyList<SimulationCommand> GetCommandsForTick(long tick)
        {
            if (tick < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(tick));
            }

            return EmptyCommands;
        }
    }

    /// <summary>
    /// Immutable command schedule used by recorded bots and deterministic regression tests.
    /// Commands with the same tick retain the insertion order supplied by the caller.
    /// </summary>
    public sealed class BufferedSimulationCommandSource : ISimulationCommandSource
    {
        private static readonly SimulationCommand[] EmptyCommands = new SimulationCommand[0];
        private readonly Dictionary<long, SimulationCommand[]> _commandsByTick;

        public BufferedSimulationCommandSource(IEnumerable<SimulationCommand> commands)
        {
            if (commands == null)
            {
                throw new ArgumentNullException(nameof(commands));
            }

            var grouped = new Dictionary<long, List<SimulationCommand>>();
            int count = 0;
            foreach (SimulationCommand command in commands)
            {
                List<SimulationCommand> forTick;
                if (!grouped.TryGetValue(command.Tick, out forTick))
                {
                    forTick = new List<SimulationCommand>();
                    grouped.Add(command.Tick, forTick);
                }

                forTick.Add(command);
                count++;
            }

            _commandsByTick = new Dictionary<long, SimulationCommand[]>(grouped.Count);
            foreach (KeyValuePair<long, List<SimulationCommand>> pair in grouped)
            {
                _commandsByTick.Add(pair.Key, pair.Value.ToArray());
            }

            Count = count;
        }

        public int Count { get; }

        public IReadOnlyList<SimulationCommand> GetCommandsForTick(long tick)
        {
            if (tick < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(tick));
            }

            SimulationCommand[] commands;
            return _commandsByTick.TryGetValue(tick, out commands) ? commands : EmptyCommands;
        }
    }
}
