#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Core.Contracts;

namespace StealEveryGem.Testing.Commands
{
    /// <summary>
    /// Stable time-ordered command schedule. Equal timestamps execute in original scenario order, making replay
    /// behavior independent of sort implementation or hash ordering.
    /// </summary>
    public sealed class ScheduledSimulationCommandQueue
    {
        private readonly Entry[] _entries;
        private int _position;

        public ScheduledSimulationCommandQueue(IReadOnlyList<ScheduledSimulationCommand> commands)
        {
            if (commands == null)
            {
                throw new ArgumentNullException(nameof(commands));
            }

            _entries = new Entry[commands.Count];
            for (int i = 0; i < commands.Count; i++)
            {
                ScheduledSimulationCommand command = commands[i] ?? throw new ArgumentException("Commands cannot contain null entries.", nameof(commands));
                if (!IsFinite(command.AtTime) || command.AtTime < 0.0)
                {
                    throw new ArgumentOutOfRangeException(nameof(commands), "Command times must be finite and non-negative.");
                }

                if (string.IsNullOrWhiteSpace(command.Verb))
                {
                    throw new ArgumentException("Commands must have a non-empty verb.", nameof(commands));
                }

                _entries[i] = new Entry(command, i);
            }

            Array.Sort(_entries, CompareEntries);
        }

        public int RemainingCount => _entries.Length - _position;

        public bool TryPeekDue(double horizonTime, out ScheduledSimulationCommand command)
        {
            if (_position < _entries.Length && _entries[_position].Command.AtTime <= horizonTime)
            {
                command = _entries[_position].Command;
                return true;
            }

            command = null!;
            return false;
        }

        public ScheduledSimulationCommand DequeueDue(double horizonTime)
        {
            if (!TryPeekDue(horizonTime, out ScheduledSimulationCommand command))
            {
                throw new InvalidOperationException("No scheduled command is due at the requested horizon.");
            }

            _position++;
            return command;
        }

        private static int CompareEntries(Entry left, Entry right)
        {
            int time = left.Command.AtTime.CompareTo(right.Command.AtTime);
            return time != 0 ? time : left.OriginalIndex.CompareTo(right.OriginalIndex);
        }

        private static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }

        private readonly struct Entry
        {
            public Entry(ScheduledSimulationCommand command, int originalIndex)
            {
                Command = command;
                OriginalIndex = originalIndex;
            }

            public ScheduledSimulationCommand Command { get; }

            public int OriginalIndex { get; }
        }
    }
}
