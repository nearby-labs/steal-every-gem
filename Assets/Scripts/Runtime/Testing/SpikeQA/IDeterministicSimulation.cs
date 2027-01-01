using System.Collections.Generic;

namespace StealEveryGem.Testing.SpikeQA
{
    /// <summary>
    /// Minimal contract a gameplay simulation must satisfy to be checkpointed, replayed, and fast-forwarded by the QA harness.
    /// Implementations advance exactly one fixed tick per Step call and serialize every bit of state that can affect future behavior.
    /// </summary>
    public interface IDeterministicSimulation
    {
        long CurrentTick { get; }
        double FixedDeltaTime { get; }

        void Step(IReadOnlyList<SimulationCommand> commandsForCurrentTick);

        /// <summary>Returns a stable cryptographic or otherwise collision-resistant hash of SerializeState.</summary>
        string CaptureStateHash();

        /// <summary>Serializes canonical simulation state. Output must be byte-stable for identical states.</summary>
        string SerializeState();

        /// <summary>Restores state produced by SerializeState, including RNG state and the current tick.</summary>
        void RestoreState(string serializedState);
    }
}
