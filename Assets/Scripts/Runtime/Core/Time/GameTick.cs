#nullable enable

namespace StealEveryGem.Core.Time
{
    public readonly struct GameTick
    {
        public GameTick(long tickIndex, double deltaTime, double unscaledDeltaTime, double scaledTime, double unscaledTime, double timeScale)
        {
            TickIndex = tickIndex;
            DeltaTime = deltaTime;
            UnscaledDeltaTime = unscaledDeltaTime;
            ScaledTime = scaledTime;
            UnscaledTime = unscaledTime;
            TimeScale = timeScale;
        }

        public long TickIndex { get; }

        public double DeltaTime { get; }

        public double UnscaledDeltaTime { get; }

        public double ScaledTime { get; }

        public double UnscaledTime { get; }

        public double TimeScale { get; }
    }

    public readonly struct FixedSimulationStep
    {
        public FixedSimulationStep(long stepIndex, double deltaTime, double simulationTime)
        {
            StepIndex = stepIndex;
            DeltaTime = deltaTime;
            SimulationTime = simulationTime;
        }

        public long StepIndex { get; }

        public double DeltaTime { get; }

        public double SimulationTime { get; }
    }
}
