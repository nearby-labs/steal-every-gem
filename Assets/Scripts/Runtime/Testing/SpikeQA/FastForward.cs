using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;

namespace StealEveryGem.Testing.SpikeQA
{
    public readonly struct FastForwardCheckpoint
    {
        public FastForwardCheckpoint(long tick, string stateHash)
        {
            Tick = tick;
            StateHash = stateHash ?? string.Empty;
        }

        public long Tick { get; }
        public string StateHash { get; }
    }

    public sealed class FastForwardSettings
    {
        public FastForwardSettings(long ticksToRun, int checkpointInterval = 0)
        {
            if (ticksToRun <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(ticksToRun), "At least one tick must be executed.");
            }

            if (checkpointInterval < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(checkpointInterval), "Checkpoint interval cannot be negative.");
            }

            TicksToRun = ticksToRun;
            CheckpointInterval = checkpointInterval;
        }

        public long TicksToRun { get; }
        public int CheckpointInterval { get; }
    }

    public sealed class FastForwardReport
    {
        public FastForwardReport(
            long startTick,
            long endTick,
            string finalStateHash,
            IList<FastForwardCheckpoint> checkpoints,
            long commandsConsumed,
            long elapsedWallClockMilliseconds)
        {
            if (startTick < 0 || endTick < startTick)
            {
                throw new ArgumentOutOfRangeException(nameof(startTick), "Invalid fast-forward tick range.");
            }

            StartTick = startTick;
            EndTick = endTick;
            FinalStateHash = finalStateHash ?? string.Empty;
            Checkpoints = new ReadOnlyCollection<FastForwardCheckpoint>(checkpoints ?? new List<FastForwardCheckpoint>());
            CommandsConsumed = commandsConsumed;
            ElapsedWallClockMilliseconds = elapsedWallClockMilliseconds;
        }

        public long StartTick { get; }
        public long EndTick { get; }
        public long TicksExecuted
        {
            get { return EndTick - StartTick; }
        }

        public string FinalStateHash { get; }
        public ReadOnlyCollection<FastForwardCheckpoint> Checkpoints { get; }
        public long CommandsConsumed { get; }
        public long ElapsedWallClockMilliseconds { get; }
    }

    public sealed class DeterminismVerificationReport
    {
        public DeterminismVerificationReport(bool isDeterministic, long firstMismatchTick, FastForwardReport firstRun, FastForwardReport secondRun)
        {
            IsDeterministic = isDeterministic;
            FirstMismatchTick = firstMismatchTick;
            FirstRun = firstRun ?? throw new ArgumentNullException(nameof(firstRun));
            SecondRun = secondRun ?? throw new ArgumentNullException(nameof(secondRun));
        }

        public bool IsDeterministic { get; }
        public long FirstMismatchTick { get; }
        public FastForwardReport FirstRun { get; }
        public FastForwardReport SecondRun { get; }
    }

    public static class DeterministicFastForward
    {
        public static FastForwardReport Run(
            IDeterministicSimulation simulation,
            ISimulationCommandSource commandSource,
            FastForwardSettings settings)
        {
            if (simulation == null)
            {
                throw new ArgumentNullException(nameof(simulation));
            }

            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            commandSource = commandSource ?? EmptySimulationCommandSource.Instance;

            long startTick = simulation.CurrentTick;
            var checkpoints = new List<FastForwardCheckpoint>();
            long commandsConsumed = 0;
            Stopwatch stopwatch = Stopwatch.StartNew();

            for (long step = 0; step < settings.TicksToRun; step++)
            {
                long tickBeforeStep = simulation.CurrentTick;
                IReadOnlyList<SimulationCommand> commands = commandSource.GetCommandsForTick(tickBeforeStep)
                    ?? EmptySimulationCommandSource.Instance.GetCommandsForTick(tickBeforeStep);

                for (int i = 0; i < commands.Count; i++)
                {
                    if (commands[i].Tick != tickBeforeStep)
                    {
                        throw new InvalidOperationException(
                            "Command source emitted tick " + commands[i].Tick + " while simulation is at tick " + tickBeforeStep + ".");
                    }
                }

                commandsConsumed += commands.Count;
                simulation.Step(commands);

                if (simulation.CurrentTick != tickBeforeStep + 1)
                {
                    throw new InvalidOperationException(
                        "Simulation must advance exactly one tick per Step call. Expected " + (tickBeforeStep + 1)
                        + " but observed " + simulation.CurrentTick + ".");
                }

                if (settings.CheckpointInterval > 0 && simulation.CurrentTick % settings.CheckpointInterval == 0)
                {
                    checkpoints.Add(new FastForwardCheckpoint(simulation.CurrentTick, simulation.CaptureStateHash()));
                }
            }

            stopwatch.Stop();
            return new FastForwardReport(
                startTick,
                simulation.CurrentTick,
                simulation.CaptureStateHash(),
                checkpoints,
                commandsConsumed,
                stopwatch.ElapsedMilliseconds);
        }

        /// <summary>
        /// Runs the same serialized initial state twice, compares final and checkpoint hashes, and restores the initial state before returning.
        /// The command source factory is invoked once per run so stateful playback objects cannot leak between runs.
        /// </summary>
        public static DeterminismVerificationReport VerifyReplayDeterminism(
            IDeterministicSimulation simulation,
            Func<ISimulationCommandSource> commandSourceFactory,
            FastForwardSettings settings)
        {
            if (simulation == null)
            {
                throw new ArgumentNullException(nameof(simulation));
            }

            if (commandSourceFactory == null)
            {
                throw new ArgumentNullException(nameof(commandSourceFactory));
            }

            string initialState = simulation.SerializeState();
            try
            {
                FastForwardReport first = Run(simulation, commandSourceFactory(), settings);
                simulation.RestoreState(initialState);
                FastForwardReport second = Run(simulation, commandSourceFactory(), settings);
                long mismatchTick = FindFirstMismatch(first, second);
                return new DeterminismVerificationReport(mismatchTick < 0, mismatchTick, first, second);
            }
            finally
            {
                simulation.RestoreState(initialState);
            }
        }

        private static long FindFirstMismatch(FastForwardReport first, FastForwardReport second)
        {
            int checkpointCount = Math.Min(first.Checkpoints.Count, second.Checkpoints.Count);
            for (int i = 0; i < checkpointCount; i++)
            {
                if (first.Checkpoints[i].Tick != second.Checkpoints[i].Tick
                    || !string.Equals(first.Checkpoints[i].StateHash, second.Checkpoints[i].StateHash, StringComparison.Ordinal))
                {
                    return first.Checkpoints[i].Tick;
                }
            }

            if (first.Checkpoints.Count != second.Checkpoints.Count)
            {
                return first.EndTick;
            }

            return string.Equals(first.FinalStateHash, second.FinalStateHash, StringComparison.Ordinal) ? -1 : first.EndTick;
        }
    }
}
