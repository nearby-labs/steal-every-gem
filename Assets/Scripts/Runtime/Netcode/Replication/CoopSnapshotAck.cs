#nullable enable

using System;
using System.Collections.Generic;

namespace StealEveryGem.Netcode
{
    public readonly struct CoopSnapshotAck
    {
        public CoopSnapshotAck(ulong runEpoch, uint authorityEpoch, int blockIndex, int firstFragmentIndex, ulong fragmentBits)
        {
            RunEpoch = runEpoch;
            AuthorityEpoch = authorityEpoch;
            BlockIndex = blockIndex;
            FirstFragmentIndex = firstFragmentIndex;
            FragmentBits = fragmentBits;
        }

        public ulong RunEpoch { get; }
        public uint AuthorityEpoch { get; }
        public int BlockIndex { get; }
        public int FirstFragmentIndex { get; }
        public ulong FragmentBits { get; }
    }

    /// <summary>Compact acknowledgement bitmaps. Each message covers up to sixty-four fragments in one snapshot block.</summary>
    public sealed class CoopSnapshotAckCodec
    {
        private const uint Magic = 0x314B4341U; // "ACK1"

        public byte[] Encode(in CoopSnapshotAck ack)
        {
            var writer = new CoopBinaryWriter();
            writer.Reset(new byte[96]);
            writer.WriteUInt32(Magic);
            writer.WriteByte((byte)CoopNetworkConstants.SnapshotFormatVersion);
            writer.WriteVarUInt64(ack.RunEpoch);
            writer.WriteVarUInt32(ack.AuthorityEpoch);
            writer.WriteVarInt32(ack.BlockIndex);
            writer.WriteVarInt32(ack.FirstFragmentIndex);
            writer.WriteUInt64(ack.FragmentBits);
            CoopCodecUtil.FinalizeWithCrc(writer, Magic, (byte)CoopNetworkConstants.SnapshotFormatVersion);
            return CoopCodecUtil.CopyWrittenBytes(writer);
        }

        public bool TryDecode(byte[] payload, out CoopSnapshotAck ack)
        {
            return TryDecode(payload, payload?.Length ?? 0, out ack);
        }

        public bool TryDecode(byte[] payload, int count, out CoopSnapshotAck ack)
        {
            ack = default;
            if (!CoopCodecUtil.TryValidateHeaderAndCrc(payload, count, Magic, (byte)CoopNetworkConstants.SnapshotFormatVersion, out int bodyLength))
            {
                return false;
            }

            var reader = new CoopBinaryReader(payload, CoopCodecUtil.HeaderBytes, bodyLength);
            if (!reader.ReadVarUInt64(out ulong runEpoch) ||
                !reader.ReadVarUInt32(out uint authorityEpoch) ||
                !reader.ReadVarInt32(out int blockIndex) ||
                !reader.ReadVarInt32(out int firstFragment) ||
                !reader.ReadUInt64(out ulong bits) ||
                !reader.ConsumeExactly() ||
                blockIndex < 0 || firstFragment < 0)
            {
                return false;
            }

            ack = new CoopSnapshotAck(runEpoch, authorityEpoch, blockIndex, firstFragment, bits);
            return true;
        }
    }

    /// <summary>Receiver-side acknowledgement tracker fed only by fragments accepted by the reassembler.</summary>
    public sealed class CoopSnapshotAckTracker
    {
        private readonly CoopSnapshotManifest _manifest;
        private readonly bool[][] _received;

        public CoopSnapshotAckTracker(CoopSnapshotManifest manifest)
        {
            _manifest = manifest ?? throw new ArgumentNullException(nameof(manifest));
            _received = new bool[manifest.Blocks.Length][];
            for (int i = 0; i < _received.Length; i++)
            {
                _received[i] = new bool[manifest.Blocks[i].FragmentCount];
            }
        }

        public void MarkReceived(in CoopSnapshotFragment fragment)
        {
            if (fragment.BlockIndex < 0 || fragment.BlockIndex >= _received.Length || fragment.FragmentIndex < 0 || fragment.FragmentIndex >= _received[fragment.BlockIndex].Length)
            {
                return;
            }

            _received[fragment.BlockIndex][fragment.FragmentIndex] = true;
        }

        public bool TryCreateAckForFragment(in CoopSnapshotFragment fragment, out CoopSnapshotAck ack)
        {
            ack = default;
            if (fragment.BlockIndex < 0 || fragment.BlockIndex >= _received.Length || fragment.FragmentIndex < 0 || fragment.FragmentIndex >= _received[fragment.BlockIndex].Length)
            {
                return false;
            }

            int first = (fragment.FragmentIndex / 64) * 64;
            int count = Math.Min(64, _received[fragment.BlockIndex].Length - first);
            ulong bits = 0UL;
            for (int i = 0; i < count; i++)
            {
                if (_received[fragment.BlockIndex][first + i])
                {
                    bits |= 1UL << i;
                }
            }

            ack = new CoopSnapshotAck(_manifest.RunEpoch, _manifest.AuthorityEpoch, fragment.BlockIndex, first, bits);
            return true;
        }

        /// <summary>Writes up to maxAcks non-empty acknowledgement windows into destination and returns their count.</summary>
        public int WriteAcks(CoopSnapshotAck[] destination)
        {
            if (destination == null)
            {
                throw new ArgumentNullException(nameof(destination));
            }

            int written = 0;
            for (int block = 0; block < _received.Length && written < destination.Length; block++)
            {
                for (int window = 0; window < _received[block].Length && written < destination.Length; window += 64)
                {
                    ulong bits = 0UL;
                    int count = Math.Min(64, _received[block].Length - window);
                    for (int i = 0; i < count; i++)
                    {
                        if (_received[block][window + i])
                        {
                            bits |= 1UL << i;
                        }
                    }

                    if (bits != 0UL)
                    {
                        destination[written++] = new CoopSnapshotAck(_manifest.RunEpoch, _manifest.AuthorityEpoch, block, window, bits);
                    }
                }
            }

            return written;
        }
    }

    /// <summary>
    /// Sender-side fragment/ack state for one client. Reliable sequenced delivery makes loss unlikely, but bitmaps
    /// provide exact completion evidence and deterministic retransmission of holes after the initial ordered pass.
    /// </summary>
    public sealed class CoopSnapshotSendState
    {
        private readonly CoopSnapshotPackage _package;
        private readonly int[] _order;
        private readonly bool[][] _sent;
        private readonly bool[][] _acked;
        private readonly int _maxInFlightFragments;
        private int _orderCursor;
        private int _fragmentCursor;
        private bool _initialPassComplete;

        public CoopSnapshotSendState(CoopSnapshotPackage package, int[] order, int orderCount, int maxInFlightFragments = 8)
        {
            _package = package ?? throw new ArgumentNullException(nameof(package));
            if (order == null)
            {
                throw new ArgumentNullException(nameof(order));
            }

            if (orderCount != package.Blocks.Length || orderCount > order.Length)
            {
                throw new ArgumentException("Snapshot send order must cover every package block exactly once.", nameof(order));
            }

            if (maxInFlightFragments <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxInFlightFragments));
            }

            _maxInFlightFragments = maxInFlightFragments;
            _order = new int[orderCount];
            Array.Copy(order, _order, orderCount);
            _sent = new bool[package.Blocks.Length][];
            _acked = new bool[package.Blocks.Length][];
            for (int i = 0; i < package.Blocks.Length; i++)
            {
                int fragments = package.Manifest.Blocks[i].FragmentCount;
                _sent[i] = new bool[fragments];
                _acked[i] = new bool[fragments];
            }
        }

        public bool InitialPassComplete => _initialPassComplete;

        public bool IsCompleteAcked
        {
            get
            {
                for (int block = 0; block < _acked.Length; block++)
                {
                    for (int fragment = 0; fragment < _acked[block].Length; fragment++)
                    {
                        if (!_acked[block][fragment])
                        {
                            return false;
                        }
                    }
                }

                return true;
            }
        }

        public bool TryCreateNextFragment(CoopSnapshotFragmenter fragmenter, out CoopSnapshotFragment fragment)
        {
            fragment = default;
            if (fragmenter == null)
            {
                throw new ArgumentNullException(nameof(fragmenter));
            }

            if (_initialPassComplete)
            {
                return TryCreateRetransmitFragment(fragmenter, out fragment);
            }

            if (CountInFlightFragments() >= _maxInFlightFragments)
            {
                return false;
            }

            while (_orderCursor < _order.Length)
            {
                int blockIndex = _order[_orderCursor];
                int fragmentCount = _package.Manifest.Blocks[blockIndex].FragmentCount;
                if (_fragmentCursor >= fragmentCount)
                {
                    _orderCursor++;
                    _fragmentCursor = 0;
                    continue;
                }

                fragment = fragmenter.CreateFragment(_package.Manifest, _package.Blocks[blockIndex], _fragmentCursor);
                _sent[blockIndex][_fragmentCursor] = true;
                _fragmentCursor++;
                if (_orderCursor == _order.Length - 1 && _fragmentCursor >= fragmentCount)
                {
                    _initialPassComplete = true;
                }

                return true;
            }

            _initialPassComplete = true;
            return false;
        }

        public void AcceptAck(in CoopSnapshotAck ack)
        {
            if (ack.BlockIndex < 0 || ack.BlockIndex >= _acked.Length)
            {
                return;
            }

            bool[] block = _acked[ack.BlockIndex];
            for (int i = 0; i < 64; i++)
            {
                int fragmentIndex = ack.FirstFragmentIndex + i;
                if (fragmentIndex >= block.Length)
                {
                    break;
                }

                if ((ack.FragmentBits & (1UL << i)) != 0UL)
                {
                    block[fragmentIndex] = true;
                }
            }
        }

        private int CountInFlightFragments()
        {
            int count = 0;
            for (int block = 0; block < _sent.Length; block++)
            {
                for (int fragment = 0; fragment < _sent[block].Length; fragment++)
                {
                    if (_sent[block][fragment] && !_acked[block][fragment])
                    {
                        count++;
                    }
                }
            }

            return count;
        }

        private bool TryCreateRetransmitFragment(CoopSnapshotFragmenter fragmenter, out CoopSnapshotFragment fragment)
        {
            fragment = default;
            for (int orderIndex = 0; orderIndex < _order.Length; orderIndex++)
            {
                int blockIndex = _order[orderIndex];
                for (int fragmentIndex = 0; fragmentIndex < _sent[blockIndex].Length; fragmentIndex++)
                {
                    if (_sent[blockIndex][fragmentIndex] && !_acked[blockIndex][fragmentIndex])
                    {
                        fragment = fragmenter.CreateFragment(_package.Manifest, _package.Blocks[blockIndex], fragmentIndex);
                        return true;
                    }
                }
            }

            return false;
        }
    }
}
