#nullable enable

using System;

namespace StealEveryGem.Netcode
{
    /// <summary>
    /// Fixed-capacity ordered journal for authoritative extraction events. The ring allocates once and supports
    /// sequence-gap repair without scanning or per-event allocations.
    /// </summary>
    public sealed class CoopEventJournal
    {
        private readonly CoopExcavationEvent[] _events;
        private ulong _firstSequence;
        private ulong _nextSequence = 1UL;
        private int _count;

        public CoopEventJournal(int capacity)
        {
            if (capacity <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity), "Journal capacity must be positive.");
            }

            _events = new CoopExcavationEvent[capacity];
        }

        public int Capacity => _events.Length;

        public int Count => _count;

        public bool IsEmpty => _count == 0;

        public ulong FirstSequence => _count == 0 ? 0UL : _firstSequence;

        public ulong LatestSequence => _count == 0 ? 0UL : _nextSequence - 1UL;

        public ulong NextSequence => _nextSequence;

        public void Append(in CoopExcavationEvent evt)
        {
            if (evt.Sequence != _nextSequence)
            {
                throw new InvalidOperationException($"Journal expected sequence {_nextSequence} but received {evt.Sequence}.");
            }

            int index = unchecked((int)((evt.Sequence - 1UL) % (ulong)_events.Length));
            _events[index] = evt;
            _nextSequence++;
            if (_count < _events.Length)
            {
                _count++;
                if (_count == 1)
                {
                    _firstSequence = evt.Sequence;
                }
            }
            else
            {
                _firstSequence = _nextSequence - unchecked((ulong)_events.Length);
            }
        }

        public bool TryGet(ulong sequence, out CoopExcavationEvent evt)
        {
            if (!Contains(sequence))
            {
                evt = default;
                return false;
            }

            int index = unchecked((int)((sequence - 1UL) % (ulong)_events.Length));
            evt = _events[index];
            return true;
        }

        public bool Contains(ulong sequence)
        {
            return _count > 0 && sequence >= _firstSequence && sequence < _nextSequence;
        }

        public int CopyRange(ulong firstSequence, CoopExcavationEvent[] destination)
        {
            if (destination == null)
            {
                throw new ArgumentNullException(nameof(destination));
            }

            if (!Contains(firstSequence))
            {
                return 0;
            }

            ulong available = LatestSequence - firstSequence + 1UL;
            int count = unchecked((int)Math.Min((ulong)destination.Length, available));
            for (int i = 0; i < count; i++)
            {
                TryGet(firstSequence + unchecked((ulong)i), out destination[i]);
            }

            return count;
        }

        public bool HasRangeStartingAt(ulong firstSequence)
        {
            return Contains(firstSequence);
        }

        public void Clear()
        {
            Array.Clear(_events, 0, _events.Length);
            _firstSequence = 0UL;
            _nextSequence = 1UL;
            _count = 0;
        }
    }
}
