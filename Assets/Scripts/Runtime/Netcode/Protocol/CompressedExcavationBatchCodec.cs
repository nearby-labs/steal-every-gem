#nullable enable

using System;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Data;

namespace StealEveryGem.Netcode
{
    /// <summary>
    /// Compact, allocation-light excavation batch codec. Compression is structural rather than a zip wrapper:
    /// contiguous sequence numbers are emitted once, server ticks are delta encoded, actor keys are tabled,
    /// integer coordinates/counts use varints/zig-zag encoding, radius is quantized millimeters, and gem
    /// compositions use a fifteen-bit presence mask followed only by non-zero counts. A CRC32 rejects corruption.
    /// </summary>
    public sealed class CompressedExcavationBatchCodec
    {
        public const uint Magic = 0x31424547U; // GEB1 marker value
        public const byte Version = 1;

        private readonly string[] _encodeActorKeys = new string[CoopNetworkConstants.MaxPlayers];
        private readonly string?[] _decodeActorKeys = new string?[CoopNetworkConstants.MaxPlayers];
        private readonly CoopBinaryWriter _writer = new CoopBinaryWriter();

        public int Encode(CoopExcavationEvent[] events, int eventCount, ulong eventHighWatermark, byte[] destination)
        {
            if (events == null)
            {
                throw new ArgumentNullException(nameof(events));
            }

            if (destination == null)
            {
                throw new ArgumentNullException(nameof(destination));
            }

            if (eventCount <= 0 || eventCount > events.Length || eventCount > CoopNetworkConstants.MaxBatchEvents)
            {
                throw new ArgumentOutOfRangeException(nameof(eventCount), "Batch must contain 1..MaxBatchEvents events.");
            }

            int actorCount = BuildActorTable(events, eventCount);
            ulong firstSequence = events[0].Sequence;
            long baseTick = events[0].ServerTick;

            try
            {
                _writer.Reset(destination);
                _writer.WriteUInt32(Magic);
                _writer.WriteByte(Version);
                _writer.WriteVarUInt64(events[0].RunEpoch);
                _writer.WriteVarUInt32(events[0].AuthorityEpoch);
                _writer.WriteVarUInt64(eventHighWatermark);
                _writer.WriteVarUInt64(firstSequence);
                _writer.WriteVarInt64(baseTick);
                _writer.WriteVarUInt32(unchecked((uint)eventCount));
                _writer.WriteVarUInt32(unchecked((uint)actorCount));
                for (int i = 0; i < actorCount; i++)
                {
                    _writer.WriteString(_encodeActorKeys[i], CoopNetworkConstants.MaxStableKeyLength);
                }

                for (int i = 0; i < eventCount; i++)
                {
                    EncodeEvent(events[i], firstSequence, baseTick, i);
                }

                return CoopCodecUtil.FinishWithCrc(_writer);
            }
            finally
            {
                for (int i = 0; i < CoopNetworkConstants.MaxPlayers; i++)
                {
                    _encodeActorKeys[i] = string.Empty;
                }
            }
        }

        public bool TryDecode(
            byte[] data,
            int count,
            CoopExcavationEvent[] destination,
            out int eventCount,
            out ulong eventHighWatermark)
        {
            eventCount = 0;
            eventHighWatermark = 0UL;
            if (data == null || destination == null || !CoopCodecUtil.HasValidCrc(data, 0, count, 12))
            {
                return false;
            }

            var reader = new CoopBinaryReader(data, 0, count - 4);
            if (!CoopCodecUtil.ReadMagicAndVersion(ref reader, Magic, Version) ||
                !reader.ReadVarUInt64(out ulong runEpoch) ||
                !reader.ReadVarUInt32(out uint authorityEpoch) ||
                !reader.ReadVarUInt64(out eventHighWatermark) ||
                !reader.ReadVarUInt64(out ulong firstSequence) ||
                !reader.ReadVarInt64(out long baseTick) ||
                !reader.ReadVarUInt32(out uint rawEventCount) ||
                !reader.ReadVarUInt32(out uint rawActorCount) ||
                rawEventCount == 0 || rawEventCount > CoopNetworkConstants.MaxBatchEvents ||
                rawActorCount == 0 || rawActorCount > CoopNetworkConstants.MaxPlayers ||
                rawEventCount > destination.Length)
            {
                return false;
            }

            for (int i = 0; i < rawActorCount; i++)
            {
                if (!reader.ReadString(out string actor, CoopNetworkConstants.MaxStableKeyLength) || !CoopPlayerKey.IsValidValue(actor))
                {
                    ClearDecodeActors();
                    return false;
                }

                _decodeActorKeys[i] = actor;
            }

            for (int i = 0; i < rawEventCount; i++)
            {
                if (!TryDecodeEvent(ref reader, runEpoch, authorityEpoch, firstSequence, baseTick, i, unchecked((int)rawActorCount), out destination[i]))
                {
                    ClearDecodeActors();
                    return false;
                }
            }

            bool complete = reader.ConsumeExactly();
            ClearDecodeActors();
            if (!complete)
            {
                return false;
            }

            eventCount = unchecked((int)rawEventCount);
            return true;
        }

        private int BuildActorTable(CoopExcavationEvent[] events, int eventCount)
        {
            int actorCount = 0;
            for (int i = 0; i < eventCount; i++)
            {
                string actor = events[i].Actor.Value ?? string.Empty;
                if (!CoopPlayerKey.IsValidValue(actor))
                {
                    throw new InvalidOperationException("Cannot encode an excavation event without a valid stable actor key.");
                }

                int existing = -1;
                for (int j = 0; j < actorCount; j++)
                {
                    if (string.Equals(_encodeActorKeys[j], actor, StringComparison.Ordinal))
                    {
                        existing = j;
                        break;
                    }
                }

                if (existing < 0)
                {
                    if (actorCount >= CoopNetworkConstants.MaxPlayers)
                    {
                        throw new InvalidOperationException("A batch cannot contain more distinct actors than the four-player maximum.");
                    }

                    _encodeActorKeys[actorCount++] = actor;
                }
            }

            return actorCount;
        }

        private void EncodeEvent(in CoopExcavationEvent evt, ulong firstSequence, long baseTick, int ordinal)
        {
            if (evt.Sequence != firstSequence + unchecked((ulong)ordinal))
            {
                throw new InvalidOperationException("Compressed excavation batches require contiguous event sequences.");
            }

            int actorIndex = -1;
            for (int i = 0; i < CoopNetworkConstants.MaxPlayers; i++)
            {
                if (string.Equals(_encodeActorKeys[i], evt.Actor.Value, StringComparison.Ordinal))
                {
                    actorIndex = i;
                    break;
                }
            }

            if (actorIndex < 0)
            {
                throw new InvalidOperationException("Actor table construction failed.");
            }

            _writer.WriteVarUInt32(unchecked((uint)actorIndex));
            _writer.WriteVarUInt64(evt.ActionId);
            _writer.WriteVarInt64(evt.ServerTick - baseTick);
            WriteCoordinate(evt.Center);
            _writer.WriteVarUInt32(evt.RadiusMillimeters);
            WriteNonNegativeInt64(evt.RequestedCount, nameof(evt.RequestedCount));
            WriteNonNegativeInt64(evt.ExtractedTotal, nameof(evt.ExtractedTotal));
            WriteNonNegativeInt64(evt.ChamberRemaining, nameof(evt.ChamberRemaining));
            _writer.WriteByte((byte)evt.Flags);
            _writer.WriteVarInt32(evt.ExposedLayerIndex);
            _writer.WriteByte((byte)evt.Mode);
            _writer.WriteByte((byte)evt.SourceKind);
            _writer.WriteByte((byte)evt.Tool);
            _writer.WriteByte((byte)evt.PreferredGem);
            _writer.WriteUInt32(evt.PresentationSeed);
            WriteComposition(evt.Extracted);
        }

        private bool TryDecodeEvent(
            ref CoopBinaryReader reader,
            ulong runEpoch,
            uint authorityEpoch,
            ulong firstSequence,
            long baseTick,
            int ordinal,
            int actorCount,
            out CoopExcavationEvent evt)
        {
            evt = default;
            if (!reader.ReadVarUInt32(out uint actorIndex) || actorIndex >= actorCount ||
                !reader.ReadVarUInt64(out ulong actionId) ||
                !reader.ReadVarInt64(out long tickDelta) ||
                !TryReadCoordinate(ref reader, out GemChunkCoordinate center) ||
                !reader.ReadVarUInt32(out uint radiusMillimeters) ||
                !reader.ReadVarUInt64(out ulong requestedCount) ||
                !reader.ReadVarUInt64(out ulong extractedTotal) ||
                !reader.ReadVarUInt64(out ulong chamberRemaining) ||
                !reader.ReadByte(out byte flags) ||
                !reader.ReadVarInt32(out int exposedLayerIndex) ||
                !reader.ReadByte(out byte mode) ||
                !reader.ReadByte(out byte sourceKind) ||
                !reader.ReadByte(out byte tool) ||
                !reader.ReadByte(out byte preferredGem) ||
                !reader.ReadUInt32(out uint presentationSeed) ||
                !TryReadComposition(ref reader, out CoopGemComposition composition))
            {
                return false;
            }

            if (requestedCount > long.MaxValue || extractedTotal > long.MaxValue || chamberRemaining > long.MaxValue ||
                extractedTotal > requestedCount || exposedLayerIndex < -1 || exposedLayerIndex > 127 ||
                (flags & ~(byte)(CoopExcavationEventFlags.FullySatisfied | CoopExcavationEventFlags.ChamberEmpty | CoopExcavationEventFlags.LayerDepleted | CoopExcavationEventFlags.AutomationGenerated)) != 0 ||
                !IsDefinedEnum<ExcavationMode>(mode) || !IsDefinedEnum<ExcavationSourceKind>(sourceKind) ||
                !IsDefinedEnum<ToolId>(tool) || !IsDefinedEnum<GemId>(preferredGem))
            {
                return false;
            }

            string actor = _decodeActorKeys[actorIndex] ?? string.Empty;
            if (!CoopPlayerKey.IsValidValue(actor))
            {
                return false;
            }

            evt = new CoopExcavationEvent
            {
                RunEpoch = runEpoch,
                AuthorityEpoch = authorityEpoch,
                Sequence = firstSequence + unchecked((ulong)ordinal),
                ServerTick = baseTick + tickDelta,
                Actor = new CoopPlayerKey(actor),
                ActionId = actionId,
                Center = center,
                RadiusMillimeters = radiusMillimeters,
                RequestedCount = unchecked((long)requestedCount),
                ExtractedTotal = unchecked((long)extractedTotal),
                Extracted = composition,
                ChamberRemaining = unchecked((long)chamberRemaining),
                Flags = (CoopExcavationEventFlags)flags,
                ExposedLayerIndex = unchecked((sbyte)exposedLayerIndex),
                Mode = (ExcavationMode)mode,
                SourceKind = (ExcavationSourceKind)sourceKind,
                Tool = (ToolId)tool,
                PreferredGem = (GemId)preferredGem,
                PresentationSeed = presentationSeed
            };

            long compositionTotal = composition.TotalCount;
            return compositionTotal == evt.ExtractedTotal && evt.ExtractedTotal >= 0 && evt.RequestedCount >= 0 && evt.ChamberRemaining >= 0;
        }

        private void WriteCoordinate(in GemChunkCoordinate coordinate)
        {
            _writer.WriteByte((byte)coordinate.Chamber);
            _writer.WriteVarInt32(coordinate.X);
            _writer.WriteVarInt32(coordinate.Y);
            _writer.WriteVarInt32(coordinate.Z);
        }

        private static bool TryReadCoordinate(ref CoopBinaryReader reader, out GemChunkCoordinate coordinate)
        {
            coordinate = default;
            if (!reader.ReadByte(out byte chamber) ||
                !reader.ReadVarInt32(out int x) ||
                !reader.ReadVarInt32(out int y) ||
                !reader.ReadVarInt32(out int z) ||
                chamber == 0 || chamber > (byte)ChamberId.Hoard)
            {
                return false;
            }

            coordinate = new GemChunkCoordinate((ChamberId)chamber, x, y, z);
            return true;
        }

        private void WriteComposition(in CoopGemComposition composition)
        {
            ushort mask = composition.BuildNonZeroMask();
            _writer.WriteUInt16(mask);
            for (int i = 1; i <= CoopNetworkConstants.MaxGemTypes; i++)
            {
                if ((mask & (1U << (i - 1))) == 0)
                {
                    continue;
                }

                WriteNonNegativeInt64(composition.GetCount((GemId)i), nameof(composition));
            }
        }

        private static bool TryReadComposition(ref CoopBinaryReader reader, out CoopGemComposition composition)
        {
            composition = default;
            if (!reader.ReadUInt16(out ushort mask) || (mask & 0x8000U) != 0)
            {
                return false;
            }

            for (int i = 1; i <= CoopNetworkConstants.MaxGemTypes; i++)
            {
                if ((mask & (1U << (i - 1))) == 0)
                {
                    continue;
                }

                if (!reader.ReadVarUInt64(out ulong count) || count > long.MaxValue)
                {
                    return false;
                }

                composition.SetCount((GemId)i, unchecked((long)count));
            }

            return true;
        }

        private void WriteNonNegativeInt64(long value, string name)
        {
            if (value < 0)
            {
                throw new InvalidOperationException($"Cannot encode negative {name}.");
            }

            _writer.WriteVarUInt64(unchecked((ulong)value));
        }

        private static bool IsDefinedEnum<T>(byte value) where T : Enum
        {
            return Enum.IsDefined(typeof(T), unchecked((int)value));
        }

        private void ClearDecodeActors()
        {
            for (int i = 0; i < _decodeActorKeys.Length; i++)
            {
                _decodeActorKeys[i] = null;
            }
        }
    }
}
