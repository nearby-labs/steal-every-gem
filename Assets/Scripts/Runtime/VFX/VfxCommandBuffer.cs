#nullable enable

using System;

namespace StealEveryGem.VFX
{
    /// <summary>
    /// Preallocated FIFO command ring. Normal commands drop when full; high/critical commands overwrite the oldest
    /// queued command so signature moments (layer reveal, hatch reveal) are not lost during collection storms.
    /// </summary>
    public sealed class VfxCommandBuffer
    {
        private readonly VfxCommand[] _commands;
        private int _head;
        private int _tail;
        private int _count;

        public VfxCommandBuffer(int capacity)
        {
            if (capacity <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity), "Command buffer capacity must be positive.");
            }

            _commands = new VfxCommand[capacity];
        }

        public int Capacity => _commands.Length;

        public int Count => _count;

        public long EnqueuedCount { get; private set; }

        public long DequeuedCount { get; private set; }

        public long DroppedCount { get; private set; }

        public long OverwrittenCount { get; private set; }

        public bool TryEnqueue(in VfxCommand command)
        {
            if (_count < _commands.Length)
            {
                _commands[_tail] = command;
                _tail = (_tail + 1) % _commands.Length;
                _count++;
                EnqueuedCount++;
                return true;
            }

            DroppedCount++;
            if (command.Priority < VfxCommandPriority.High)
            {
                return false;
            }

            _commands[_tail] = command;
            _tail = (_tail + 1) % _commands.Length;
            _head = (_head + 1) % _commands.Length;
            OverwrittenCount++;
            EnqueuedCount++;
            return true;
        }

        public bool TryDequeue(out VfxCommand command)
        {
            if (_count == 0)
            {
                command = default;
                return false;
            }

            command = _commands[_head];
            _commands[_head] = default;
            _head = (_head + 1) % _commands.Length;
            _count--;
            DequeuedCount++;
            return true;
        }

        public bool TryPeek(out VfxCommand command)
        {
            if (_count == 0)
            {
                command = default;
                return false;
            }

            command = _commands[_head];
            return true;
        }

        public void Clear()
        {
            if (_count > 0)
            {
                Array.Clear(_commands, 0, _commands.Length);
            }

            _head = 0;
            _tail = 0;
            _count = 0;
        }
    }
}
