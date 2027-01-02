#nullable enable

using System;

namespace StealEveryGem.Netcode
{
    /// <summary>
    /// Pulls newly sequenced authoritative extraction events into compact budgeted batches. It owns no transport and
    /// allocates no event or actor arrays while batching.
    /// </summary>
    public sealed class CoopEventBroadcastPlanner
    {
        private readonly CoopEventJournal _journal;
        private readonly CompressedExcavationBatchCodec _codec;
        private readonly CoopExcavationEvent[] _batchEvents;
        private ulong _nextSequence = 1UL;

        public CoopEventBroadcastPlanner(CoopEventJournal journal, CompressedExcavationBatchCodec codec)
        {
            _journal = journal ?? throw new ArgumentNullException(nameof(journal));
            _codec = codec ?? throw new ArgumentNullException(nameof(codec));
            _batchEvents = new CoopExcavationEvent[CoopNetworkConstants.MaxBatchEvents];
        }

        public ulong NextSequence => _nextSequence;

        public void Reset(ulong firstUnsentSequence = 1UL)
        {
            if (firstUnsentSequence == 0UL)
            {
                throw new ArgumentOutOfRangeException(nameof(firstUnsentSequence));
            }

            _nextSequence = firstUnsentSequence;
            Array.Clear(_batchEvents, 0, _batchEvents.Length);
        }

        public bool TryBuildNextBatch(byte[] destination, out int bytesWritten, out int eventCount, out ulong eventHighWatermark)
        {
            bytesWritten = 0;
            eventCount = 0;
            eventHighWatermark = _journal.LatestSequence;
            if (destination == null)
            {
                throw new ArgumentNullException(nameof(destination));
            }

            if (!_journal.Contains(_nextSequence))
            {
                return false;
            }

            int available = unchecked((int)Math.Min((ulong)_batchEvents.Length, _journal.LatestSequence - _nextSequence + 1UL));
            for (int i = 0; i < available; i++)
            {
                if (!_journal.TryGet(_nextSequence + unchecked((ulong)i), out _batchEvents[i]))
                {
                    available = i;
                    break;
                }
            }

            if (available == 0)
            {
                return false;
            }

            int count = available;
            while (count > 0)
            {
                try
                {
                    bytesWritten = _codec.Encode(_batchEvents, count, eventHighWatermark, destination);
                    eventCount = count;
                    _nextSequence += unchecked((ulong)count);
                    return true;
                }
                catch (InvalidOperationException)
                {
                    count /= 2;
                }
            }

            return false;
        }
    }
}
