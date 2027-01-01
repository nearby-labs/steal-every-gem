#nullable enable

using StealEveryGem.Core.Contracts;

namespace StealEveryGem.Testing.Commands
{
    /// <summary>
    /// Result of one bot/QA command. Rejection means the game rules correctly refused an action; an error means
    /// the command itself, its payload, or an integration service failed and fast-forward must stop.
    /// </summary>
    public sealed class SimulationCommandResult
    {
        private SimulationCommandResult(bool accepted, bool isError, string message)
        {
            Accepted = accepted;
            IsError = isError;
            Message = message ?? string.Empty;
        }

        public bool Accepted { get; }

        public bool IsError { get; }

        public string Message { get; }

        public static SimulationCommandResult Executed(string message = "")
        {
            return new SimulationCommandResult(true, false, message);
        }

        public static SimulationCommandResult Rejected(string message)
        {
            return new SimulationCommandResult(false, false, message);
        }

        public static SimulationCommandResult Error(string message)
        {
            return new SimulationCommandResult(false, true, message);
        }
    }

    public readonly struct BotCommandExecutedEvent
    {
        public BotCommandExecutedEvent(ScheduledSimulationCommand command, SimulationCommandResult result, double simulationTime)
        {
            Command = command;
            Result = result;
            SimulationTime = simulationTime;
        }

        public ScheduledSimulationCommand Command { get; }

        public SimulationCommandResult Result { get; }

        public double SimulationTime { get; }
    }
}
