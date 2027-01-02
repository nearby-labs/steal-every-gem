#nullable enable

using System;
using System.Collections.Generic;
using System.IO;

namespace StealEveryGem.Netcode
{
    public sealed class CoopReassembledBlock
    {
        public CoopReassembledBlock(int blockIndex, string key, byte[] uncompressedPayload, byte[] hash)
        {
            BlockIndex = blockIndex;
            Key = key;
            UncompressedPayload = uncompressedPayload;
            Hash = hash;
        }

        public int BlockIndex { get; }

        public string Key { get; }

        public byte[] UncompressedPayload { get; }

        public byte[] Hash { get; }
    }

    /// <summary>
    /// Reassembles application-owned snapshot fragments. Duplicate fragments are idempotently ignored, mismatched
    /// lengths/counts are rejected, and completion verifies SHA-256 before decompressing payload data.
    /// </summary>
    public sealed class CoopSnapshotReassembler
    {
        private sealed class BlockState
        {
            public readonly byte[][] Fragments;
            public readonly bool[] Received;
            public int ReceivedCount;

            public BlockState(int fragmentCount)
            {
                Fragments = new byte[fragmentCount][];
                Received = new bool[fragmentCount];
            }
        }

        private readonly CoopSnapshotManifest _manifest;
        private readonly Dictionary<int, BlockState> _states = new Dictionary<int, BlockState>();
        private readonly int _maxTotalWireBytes;
        private readonly CoopReassembledBlock?[] _completed;
        private int _totalWireBytes;

        public CoopSnapshotReassembler(CoopSnapshotManifest manifest, int maxTotalWireBytes)
        {
            _manifest = manifest ?? throw new ArgumentNullException(nameof(manifest));
            if (manifest.Blocks == null || manifest.Blocks.Length == 0)
            {
                throw new ArgumentException("Manifest must contain at least one block.", nameof(manifest));
            }

            for (int i = 0; i < manifest.Blocks.Length; i++)
            {
                _totalWireBytes += manifest.Blocks[i].WireLength;
            }

            if (_totalWireBytes > maxTotalWireBytes)
            {
                throw new InvalidOperationException($"Snapshot manifest wire size {_totalWireBytes} exceeds receiver budget {maxTotalWireBytes} bytes.");
            }

            _maxTotalWireBytes = maxTotalWireBytes;
            _completed = new CoopReassembledBlock?[manifest.Blocks.Length];
        }

        public int TotalWireBytes => _totalWireBytes;

        public int CompletedBlockCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _completed.Length; i++)
                {
                    if (_completed[i] != null)
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        public bool IsComplete => CompletedBlockCount == _completed.Length;

        public bool Accept(in CoopSnapshotFragment fragment, out CoopReassembledBlock? completedBlock, out string error)
        {
            completedBlock = null;
            error = string.Empty;
            if (fragment.RunEpoch != _manifest.RunEpoch || fragment.AuthorityEpoch != _manifest.AuthorityEpoch)
            {
                error = "Snapshot fragment epoch does not match the manifest.";
                return false;
            }

            if (fragment.BlockIndex < 0 || fragment.BlockIndex >= _manifest.Blocks.Length)
            {
                error = "Snapshot fragment block index is outside the manifest.";
                return false;
            }

            CoopSnapshotBlockManifest blockManifest = _manifest.Blocks[fragment.BlockIndex];
            if (fragment.FragmentCount != blockManifest.FragmentCount || fragment.FragmentIndex < 0 || fragment.FragmentIndex >= fragment.FragmentCount)
            {
                error = "Snapshot fragment count/index does not match the manifest.";
                return false;
            }

            if (!_states.TryGetValue(fragment.BlockIndex, out BlockState? state))
            {
                state = new BlockState(fragment.FragmentCount);
                _states.Add(fragment.BlockIndex, state);
            }

            if (state.Received[fragment.FragmentIndex])
            {
                return true;
            }

            byte[] copy = new byte[fragment.Payload.Length];
            Buffer.BlockCopy(fragment.Payload, 0, copy, 0, copy.Length);
            state.Fragments[fragment.FragmentIndex] = copy;
            state.Received[fragment.FragmentIndex] = true;
            state.ReceivedCount++;
            if (state.ReceivedCount != fragment.FragmentCount)
            {
                return true;
            }

            int wireLength = 0;
            for (int i = 0; i < state.Fragments.Length; i++)
            {
                byte[]? part = state.Fragments[i];
                if (part == null)
                {
                    error = "Snapshot fragment set completed with a missing part.";
                    return false;
                }

                wireLength += part.Length;
            }

            if (wireLength != blockManifest.WireLength)
            {
                error = $"Reassembled wire length {wireLength} did not match manifest length {blockManifest.WireLength}.";
                return false;
            }

            var wire = new byte[wireLength];
            int offset = 0;
            for (int i = 0; i < state.Fragments.Length; i++)
            {
                byte[] part = state.Fragments[i]!;
                Buffer.BlockCopy(part, 0, wire, offset, part.Length);
                offset += part.Length;
            }

            byte[] uncompressed;
            try
            {
                uncompressed = CoopBlockCompressor.Decompress(wire, blockManifest.Compressed, blockManifest.UncompressedLength);
            }
            catch (InvalidDataException exception)
            {
                error = "Snapshot block decompression failed: " + exception.Message;
                return false;
            }

            byte[] hash = CoopBlockCompressor.Sha256(uncompressed);
            if (!CoopBlockCompressor.HashEquals(hash, blockManifest.Hash))
            {
                error = "Snapshot block SHA-256 did not match the signed manifest hash.";
                return false;
            }

            completedBlock = new CoopReassembledBlock(fragment.BlockIndex, blockManifest.Key, uncompressed, hash);
            _completed[fragment.BlockIndex] = completedBlock;
            _states.Remove(fragment.BlockIndex);
            return true;
        }

        public int CopyCompleted(CoopReassembledBlock[] destination)
        {
            if (destination == null)
            {
                throw new ArgumentNullException(nameof(destination));
            }

            int count = 0;
            for (int i = 0; i < _completed.Length && count < destination.Length; i++)
            {
                if (_completed[i] != null)
                {
                    destination[count++] = _completed[i]!;
                }
            }

            return count;
        }

    }
}
