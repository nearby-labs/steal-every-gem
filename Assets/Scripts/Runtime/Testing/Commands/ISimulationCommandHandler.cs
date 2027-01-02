#nullable enable

using StealEveryGem.Core.Contracts;

namespace StealEveryGem.Testing.Commands
{
    /// <summary>
    /// Deterministic interpreter for one scheduled command verb. Handlers must mutate state only through the
    /// authoritative foundation service contracts; they must not read player input, rendering, or wall-clock time.
    /// </summary>
    public interface ISimulationCommandHandler
    {
        string Verb { get; }

        int Order { get; }

        SimulationCommandResult Execute(ScheduledSimulationCommand command, SimulationCommandContext context);
    }
}
