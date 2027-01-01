#nullable enable

using StealEveryGem.Core.Time;

namespace StealEveryGem.Core.Events
{
    public readonly struct RuntimeInitializedEvent
    {
    }

    public readonly struct RuntimeStartedEvent
    {
    }

    public readonly struct RuntimeShutdownEvent
    {
    }

    public readonly struct GameTickedEvent
    {
        public GameTickedEvent(GameTick tick)
        {
            Tick = tick;
        }

        public GameTick Tick { get; }
    }

    public readonly struct FixedSimulationStepEvent
    {
        public FixedSimulationStepEvent(FixedSimulationStep step)
        {
            Step = step;
        }

        public FixedSimulationStep Step { get; }
    }
}
