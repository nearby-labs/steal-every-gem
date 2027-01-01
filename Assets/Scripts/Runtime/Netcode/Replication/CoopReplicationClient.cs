#nullable enable

using System;

namespace StealEveryGem.Netcode
{
    public enum CoopEventApplyStatus
    {
        Applied = 0,
        DuplicateIgnored = 1,
        BufferedOutOfOrder = 2,
        EpochMismatch = 3,
        InvalidEvent = 4
    }

    public enum CoopCheckpointValidation
    {
        Match = 0,
        LocalBehind = 1,
        DigestMismatch = 2,
        EpochMismatch = 3
    }

    /// <summary>Projection hook owned by gameplay/presentation lanes. Implementations must not mutate authoritative state.</summary>
    public interface ICoopEventProjection
    {
        void ApplyExcavationEvent(in CoopExcavationEvent evt);

        void ApplyCheckpoint(in CoopCheckpoint checkpoint, CoopCheckpointValidation validation);

        void ApplySnapshot(CoopSnapshotApplyResult snapshot);
    }

    /// <summary>
    /// Client-side ordered replication stream. It buffers limited out-of-order extraction events without allocating
    /// per event, maintains the same incremental digest as the authority, and exposes exact gap information for repair.
    /// </summary>
    public sealed class CoopReplicationClient
    {
        private readonly ICoopEventProjection? _projection;
        private readonly CoopExcavationEvent[] _pending;
        private readonly bool[] _pendingValid;
        private readonly ulong[] _pendingSequences;
        private CoopDigest64 _digest;
        private ulong _runEpoch;
        private uint _authorityEpoch;
        private ulong _lastContiguousSequence;
        private int _pendingCount;
        private bool _synchronized = true;

        public CoopReplicationClient(ICoopEventProjection? projection, int pendingCapacity = 512)
        {
            if (pendingCapacity <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(pendingCapacity));
            }

            _projection = projection;
            _pending = new CoopExcavationEvent[pendingCapacity];
            _pendingValid = new bool[pendingCapacity];
            _pendingSequences = new ulong[pendingCapacity];
            _digest = CoopDigest64.Create();
        }

        public ulong RunEpoch => _runEpoch;

        public uint AuthorityEpoch => _authorityEpoch;

        public ulong LastContiguousSequence => _lastContiguousSequence;

        public ulong NextExpectedSequence => _lastContiguousSequence + 1UL;

        public ulong Digest => _digest.Value;

        public int PendingCount => _pendingCount;

        public bool HasRunContext => _runEpoch != 0UL;

        public void Reset(ulong runEpoch, uint authorityEpoch, ulong lastContiguousSequence, ulong digest, bool synchronized = true)
        {
            if (runEpoch == 0UL || authorityEpoch == 0U)
            {
                throw new ArgumentException("Run and authority epochs must be non-zero.");
            }

            _runEpoch = runEpoch;
            _authorityEpoch = authorityEpoch;
            _lastContiguousSequence = lastContiguousSequence;
            _digest = CoopDigest64.Create();
            // FNV digests cannot be reconstructed from a final value without replaying history. Snapshot sync carries
            // the authority digest as the continuation value, so seed the private state through a dedicated constructor path.
            _digest.SetContinuationValue(digest);
            Array.Clear(_pendingValid, 0, _pendingValid.Length);
            Array.Clear(_pendingSequences, 0, _pendingSequences.Length);
            Array.Clear(_pending, 0, _pending.Length);
            _pendingCount = 0;
            _synchronized = synchronized;
        }

        /// <summary>Releases events intentionally held while a late-join snapshot was being restored.</summary>
        public void MarkSynchronized()
        {
            _synchronized = true;
            FlushPending();
        }

        public CoopEventApplyStatus Accept(in CoopExcavationEvent evt)
        {
            if (_runEpoch == 0UL || evt.RunEpoch != _runEpoch || evt.AuthorityEpoch != _authorityEpoch)
            {
                return CoopEventApplyStatus.EpochMismatch;
            }

            if (evt.Sequence == 0UL || evt.ExtractedTotal < 0L)
            {
                return CoopEventApplyStatus.InvalidEvent;
            }

            if (evt.Sequence <= _lastContiguousSequence)
            {
                return CoopEventApplyStatus.DuplicateIgnored;
            }

            if (_synchronized && evt.Sequence == NextExpectedSequence)
            {
                ApplyContiguous(evt);
                FlushPending();
                return CoopEventApplyStatus.Applied;
            }

            int index = PendingIndex(evt.Sequence);
            if (_pendingValid[index])
            {
                if (_pendingSequences[index] == evt.Sequence)
                {
                    return CoopEventApplyStatus.DuplicateIgnored;
                }

                return CoopEventApplyStatus.InvalidEvent;
            }

            _pending[index] = evt;
            _pendingSequences[index] = evt.Sequence;
            _pendingValid[index] = true;
            _pendingCount++;
            return CoopEventApplyStatus.BufferedOutOfOrder;
        }

        public int AcceptBatch(CoopExcavationEvent[] events, int count)
        {
            if (events == null)
            {
                throw new ArgumentNullException(nameof(events));
            }

            if (count < 0 || count > events.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(count));
            }

            int applied = 0;
            for (int i = 0; i < count; i++)
            {
                if (Accept(events[i]) == CoopEventApplyStatus.Applied)
                {
                    applied++;
                }
            }

            return applied;
        }

        public CoopCheckpointValidation ValidateCheckpoint(in CoopCheckpoint checkpoint)
        {
            if (checkpoint.RunEpoch != _runEpoch || checkpoint.AuthorityEpoch != _authorityEpoch)
            {
                return CoopCheckpointValidation.EpochMismatch;
            }

            if (checkpoint.EventHighWatermark > _lastContiguousSequence)
            {
                return CoopCheckpointValidation.LocalBehind;
            }

            CoopCheckpointValidation validation = checkpoint.EventStreamDigest == _digest.Value ? CoopCheckpointValidation.Match : CoopCheckpointValidation.DigestMismatch;
            _projection?.ApplyCheckpoint(checkpoint, validation);
            return validation;
        }

        public void NotifySnapshotApplied(CoopSnapshotApplyResult snapshot)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            // Projection ordering matters: restore the point-in-time snapshot before replaying extraction events that
            // arrived while fragments were still transferring. The ring index is sequence-derived, so entries remain
            // addressable after rewinding the contiguous watermark to the snapshot watermark.
            _projection?.ApplySnapshot(snapshot);
            _runEpoch = snapshot.Metadata.RunEpoch;
            _authorityEpoch = snapshot.Metadata.AuthorityEpoch;
            _lastContiguousSequence = snapshot.Metadata.EventHighWatermark;
            _digest = CoopDigest64.Create();
            _digest.SetContinuationValue(snapshot.Metadata.EventStreamDigest);
            for (int i = 0; i < _pending.Length; i++)
            {
                if (_pendingValid[i] && _pendingSequences[i] <= _lastContiguousSequence)
                {
                    _pendingValid[i] = false;
                    _pendingSequences[i] = 0UL;
                    _pending[i] = default;
                    _pendingCount--;
                }
            }

            _synchronized = true;
            FlushPending();
        }

        private void ApplyContiguous(in CoopExcavationEvent evt)
        {
            _lastContiguousSequence = evt.Sequence;
            evt.WriteToDigest(ref _digest);
            _projection?.ApplyExcavationEvent(evt);
        }

        private void FlushPending()
        {
            for (;;)
            {
                ulong expected = NextExpectedSequence;
                int index = PendingIndex(expected);
                if (!_pendingValid[index] || _pendingSequences[index] != expected)
                {
                    return;
                }

                CoopExcavationEvent evt = _pending[index];
                _pendingValid[index] = false;
                _pendingSequences[index] = 0UL;
                _pending[index] = default;
                _pendingCount--;
                ApplyContiguous(evt);
            }
        }

        private int PendingIndex(ulong sequence)
        {
            return unchecked((int)((sequence - 1UL) % (ulong)_pending.Length));
        }
    }
}
