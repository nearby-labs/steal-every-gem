#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Events;
using StealEveryGem.Core.Services;

namespace StealEveryGem.Testing.Commands
{
    /// <summary>
    /// Verb-dispatching execution boundary for replay/bot commands. Unknown or malformed commands are harness
    /// errors; ordinary gameplay refusal is reported as a non-error rejection.
    /// </summary>
    public sealed class SimulationCommandDispatcher
    {
        private readonly IServiceResolver _services;
        private readonly IEventBus _events;
        private ISimulationCommandHandler[]? _handlers;

        public SimulationCommandDispatcher(IServiceResolver services, IEventBus events)
        {
            _services = services ?? throw new ArgumentNullException(nameof(services));
            _events = events ?? throw new ArgumentNullException(nameof(events));
        }

        public IReadOnlyList<ISimulationCommandHandler> Handlers
        {
            get
            {
                EnsureHandlers();
                return _handlers!;
            }
        }

        public SimulationCommandResult Execute(ScheduledSimulationCommand command, SimulationCommandContext context)
        {
            if (command == null)
            {
                return SimulationCommandResult.Error("Command is null.");
            }

            if (context == null)
            {
                return SimulationCommandResult.Error("Command context is null.");
            }

            EnsureHandlers();
            ISimulationCommandHandler? handler = null;
            for (int i = 0; i < _handlers!.Length; i++)
            {
                if (string.Equals(_handlers[i].Verb, command.Verb, StringComparison.Ordinal))
                {
                    handler = _handlers[i];
                    break;
                }
            }

            SimulationCommandResult result;
            if (handler == null)
            {
                result = SimulationCommandResult.Error("Unknown simulation command verb '" + command.Verb + "'.");
            }
            else
            {
                try
                {
                    result = handler.Execute(command, context) ?? SimulationCommandResult.Error("Command handler returned null.");
                }
                catch (Exception ex)
                {
                    result = SimulationCommandResult.Error(handler.GetType().Name + " failed: " + ex.GetType().Name + ": " + ex.Message);
                }
            }

            _events.Publish(new BotCommandExecutedEvent(command, result, context.SimulationTime));
            return result;
        }

        private void EnsureHandlers()
        {
            if (_handlers != null)
            {
                return;
            }

            IReadOnlyList<ISimulationCommandHandler> resolved = _services.ResolveAll<ISimulationCommandHandler>();
            var handlers = new List<ISimulationCommandHandler>(resolved.Count);
            for (int i = 0; i < resolved.Count; i++)
            {
                ISimulationCommandHandler handler = resolved[i];
                if (handler == null || string.IsNullOrWhiteSpace(handler.Verb))
                {
                    throw new InvalidOperationException("A simulation command handler has an empty verb.");
                }

                handlers.Add(handler);
            }

            handlers.Sort(CompareHandlers);
            for (int i = 1; i < handlers.Count; i++)
            {
                if (string.Equals(handlers[i - 1].Verb, handlers[i].Verb, StringComparison.Ordinal))
                {
                    throw new InvalidOperationException("Duplicate simulation command verb '" + handlers[i].Verb + "'.");
                }
            }

            _handlers = handlers.ToArray();
        }

        private static int CompareHandlers(ISimulationCommandHandler left, ISimulationCommandHandler right)
        {
            int order = left.Order.CompareTo(right.Order);
            return order != 0 ? order : string.CompareOrdinal(left.Verb, right.Verb);
        }
    }
}
