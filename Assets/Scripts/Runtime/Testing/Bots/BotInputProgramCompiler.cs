#nullable enable

using System;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Save;
using StealEveryGem.Data;

namespace StealEveryGem.Testing.Bots
{
    /// <summary>
    /// Compiles a sparse deterministic input recording into high-level commands understood by the fast-forward
    /// dispatcher. Headless simulation intentionally ignores movement and look axes; retaining them in recordings
    /// keeps the format useful for player-level smoke/replay integration without pretending headless movement exists.
    /// </summary>
    public sealed class BotInputProgramCompiler
    {
        private readonly ISaveJsonSerializer _serializer;

        public BotInputProgramCompiler(ISaveJsonSerializer serializer)
        {
            _serializer = serializer ?? throw new ArgumentNullException(nameof(serializer));
        }

        public ScheduledSimulationCommand[] Compile(
            BotInputRecording recording,
            long durationTicks,
            BotInputCompilationOptions? options = null)
        {
            if (recording == null)
            {
                throw new ArgumentNullException(nameof(recording));
            }

            if (durationTicks < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(durationTicks));
            }

            options = options ?? new BotInputCompilationOptions();
            options.Validate();

            var builder = new BotProgramBuilder(_serializer);
            BotInputSample previous = BotInputSample.Neutral;
            int previousToolIndex = BotInputSample.NoToolChange;
            double secondsPerTick = 1.0 / recording.TicksPerSecond;

            for (long tick = 0; tick <= durationTicks; tick++)
            {
                double atTime = tick * secondsPerTick;
                BotInputSample current = recording.GetSampleAtTick(tick);

                if ((current.Buttons & BotInputButtons.Primary) != 0)
                {
                    builder.AddExcavate(
                        atTime,
                        options.PlayerIndex,
                        options.Chamber,
                        new GemChunkCoordinate(options.Chamber, options.TargetX, options.TargetY, options.TargetZ),
                        options.Radius,
                        options.MaxCountPerTick,
                        options.PrimaryTool);
                }

                bool interactNow = (current.Buttons & BotInputButtons.Interact) != 0;
                bool interactBefore = (previous.Buttons & BotInputButtons.Interact) != 0;
                if (interactNow && !interactBefore)
                {
                    builder.AddFenceBag(atTime, options.PlayerIndex);
                }

                if (current.ToolIndex != BotInputSample.NoToolChange && current.ToolIndex != previousToolIndex)
                {
                    ToolId tool = ToolIndexToKind(current.ToolIndex);
                    builder.AddSelectTool(atTime, options.PlayerIndex, tool);
                    previousToolIndex = current.ToolIndex;
                }

                if (options.InsertInvariantAssertions && options.InvariantIntervalTicks > 0 && tick % options.InvariantIntervalTicks == 0)
                {
                    builder.AddAssertInvariants(atTime);
                }

                previous = current;
            }

            return builder.Build();
        }

        private static ToolId ToolIndexToKind(int toolIndex)
        {
            switch (toolIndex)
            {
                case 0: return ToolId.BareHands;
                case 1: return ToolId.Bucket;
                case 2: return ToolId.Suitcase;
                case 3: return ToolId.GemVac;
                case 4: return ToolId.BackpackVac;
                case 5: return ToolId.CargoNet;
                case 6: return ToolId.NetLauncher;
                case 7: return ToolId.TubeLance;
                case 8: return ToolId.LaserPointer;
                default: throw new ArgumentOutOfRangeException(nameof(toolIndex), "Input tool index must be in the canonical 0-8 range.");
            }
        }
    }
}
