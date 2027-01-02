#nullable enable

using System;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Data;

namespace StealEveryGem.Netcode
{
    /// <summary>Binary codecs for small authoritative snapshot blocks whose shape is owned by the netcode lane.</summary>
    public static class CoopSnapshotPayloadCodec
    {
        public static byte[] EncodeMetadata(in CoopSnapshotMetadata metadata)
        {
            var writer = new CoopBinaryWriter();
            writer.Reset(new byte[128]);
            writer.WriteVarInt32(metadata.FormatVersion);
            writer.WriteVarInt32(metadata.ProtocolVersion);
            writer.WriteVarInt32(metadata.GenerationVersion);
            writer.WriteVarUInt64(metadata.RunEpoch);
            writer.WriteVarUInt32(metadata.AuthorityEpoch);
            writer.WriteVarInt64(metadata.ServerTick);
            writer.WriteVarUInt64(metadata.EventHighWatermark);
            writer.WriteUInt64(metadata.EventStreamDigest);
            return CopyWritten(writer);
        }

        public static bool TryDecodeMetadata(byte[] payload, out CoopSnapshotMetadata metadata)
        {
            metadata = default;
            var reader = new CoopBinaryReader(payload, 0, payload.Length);
            if (!reader.ReadVarInt32(out int formatVersion) ||
                !reader.ReadVarInt32(out int protocolVersion) ||
                !reader.ReadVarInt32(out int generationVersion) ||
                !reader.ReadVarUInt64(out ulong runEpoch) ||
                !reader.ReadVarUInt32(out uint authorityEpoch) ||
                !reader.ReadVarInt64(out long serverTick) ||
                !reader.ReadVarUInt64(out ulong eventHighWatermark) ||
                !reader.ReadUInt64(out ulong digest) ||
                !reader.ConsumeExactly())
            {
                return false;
            }

            metadata = new CoopSnapshotMetadata(formatVersion, protocolVersion, generationVersion, runEpoch, authorityEpoch, serverTick, eventHighWatermark, digest);
            return true;
        }

        public static byte[] EncodeTeamEconomy(in CoopTeamEconomySnapshot economy)
        {
            var writer = new CoopBinaryWriter();
            writer.Reset(new byte[64]);
            WriteTeamEconomy(writer, economy);
            return CopyWritten(writer);
        }

        public static void WriteTeamEconomy(CoopBinaryWriter writer, in CoopTeamEconomySnapshot economy)
        {
            writer.WriteVarInt64(economy.Revision);
            writer.WriteVarInt64(economy.DollarCents);
            writer.WriteVarInt64(economy.CaratMilliUnits);
        }

        public static bool TryDecodeTeamEconomy(byte[] payload, out CoopTeamEconomySnapshot economy)
        {
            var reader = new CoopBinaryReader(payload, 0, payload.Length);
            return TryReadTeamEconomy(ref reader, out economy) && reader.ConsumeExactly();
        }

        public static bool TryReadTeamEconomy(ref CoopBinaryReader reader, out CoopTeamEconomySnapshot economy)
        {
            economy = default;
            if (!reader.ReadVarInt64(out long revision) || !reader.ReadVarInt64(out long dollars) || !reader.ReadVarInt64(out long carats))
            {
                return false;
            }

            economy = new CoopTeamEconomySnapshot { Revision = revision, DollarCents = dollars, CaratMilliUnits = carats };
            return true;
        }

        public static byte[] EncodePlayers(CoopPlayerSnapshot[] players, int count)
        {
            if (players == null)
            {
                throw new ArgumentNullException(nameof(players));
            }

            if (count < 0 || count > players.Length || count > CoopNetworkConstants.MaxPlayers)
            {
                throw new ArgumentOutOfRangeException(nameof(count));
            }

            var writer = new CoopBinaryWriter();
            writer.Reset(new byte[4096]);
            WritePlayers(writer, players, count);
            return CopyWritten(writer);
        }

        public static void WritePlayers(CoopBinaryWriter writer, CoopPlayerSnapshot[] players, int count)
        {
            writer.WriteVarUInt32(unchecked((uint)count));
            for (int i = 0; i < count; i++)
            {
                CoopPlayerSnapshot player = players[i];
                writer.WriteString(player.Key.Value, CoopNetworkConstants.MaxStableKeyLength);
                writer.WriteVarInt32(player.Slot);
                writer.WriteString(player.DisplayName ?? string.Empty, CoopNetworkConstants.MaxDisplayNameLength);
                writer.WriteBool(player.Connected);
                writer.WriteBool(player.SyncComplete);
                writer.WriteByte((byte)player.ActiveTool);
                writer.WriteByte((byte)player.Zone);
                writer.WriteVarUInt64(player.LastAppliedActionId);
                writer.WriteVarInt64(player.BagCapacity);
                WriteComposition(writer, player.BagContents);
            }
        }

        public static bool TryDecodePlayers(byte[] payload, CoopPlayerSnapshot[] destination, out int count)
        {
            var reader = new CoopBinaryReader(payload, 0, payload.Length);
            return TryReadPlayers(ref reader, destination, out count) && reader.ConsumeExactly();
        }

        public static bool TryReadPlayers(ref CoopBinaryReader reader, CoopPlayerSnapshot[] destination, out int count)
        {
            count = 0;
            if (destination == null)
            {
                throw new ArgumentNullException(nameof(destination));
            }

            if (!reader.ReadVarUInt32(out uint rawCount) || rawCount > CoopNetworkConstants.MaxPlayers || rawCount > destination.Length)
            {
                return false;
            }

            for (int i = 0; i < rawCount; i++)
            {
                if (!reader.ReadString(out string key, CoopNetworkConstants.MaxStableKeyLength) || !CoopPlayerKey.IsValidValue(key) ||
                    !reader.ReadVarInt32(out int slot) || slot < 0 || slot >= CoopNetworkConstants.MaxPlayers ||
                    !reader.ReadString(out string displayName, CoopNetworkConstants.MaxDisplayNameLength) ||
                    !reader.ReadBool(out bool connected) ||
                    !reader.ReadBool(out bool syncComplete) ||
                    !reader.ReadByte(out byte tool) ||
                    !reader.ReadByte(out byte zone) ||
                    !reader.ReadVarUInt64(out ulong lastAction) ||
                    !reader.ReadVarInt64(out long bagCapacity) ||
                    !TryReadComposition(ref reader, out CoopGemComposition composition) ||
                    !Enum.IsDefined(typeof(ToolId), unchecked((int)tool)) ||
                    !Enum.IsDefined(typeof(CoopZone), zone) ||
                    bagCapacity < 0)
                {
                    return false;
                }

                destination[i] = new CoopPlayerSnapshot
                {
                    Key = new CoopPlayerKey(key),
                    Slot = slot,
                    DisplayName = displayName,
                    Connected = connected,
                    SyncComplete = syncComplete,
                    ActiveTool = (ToolId)tool,
                    Zone = (CoopZone)zone,
                    LastAppliedActionId = lastAction,
                    BagCapacity = bagCapacity,
                    BagContents = composition
                };
            }

            count = unchecked((int)rawCount);
            return true;
        }

        public static byte[] EncodeOwnership(AutomationOwnershipEntry[] entries, int count)
        {
            if (entries == null)
            {
                throw new ArgumentNullException(nameof(entries));
            }

            if (count < 0 || count > entries.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(count));
            }

            var writer = new CoopBinaryWriter();
            writer.Reset(new byte[2048]);
            WriteOwnership(writer, entries, count);
            return CopyWritten(writer);
        }

        public static void WriteOwnership(CoopBinaryWriter writer, AutomationOwnershipEntry[] entries, int count)
        {
            writer.WriteVarUInt32(unchecked((uint)count));
            for (int i = 0; i < count; i++)
            {
                AutomationOwnershipEntry entry = entries[i];
                WriteMachineInstanceId(writer, entry.Unit);
                writer.WriteString(entry.Owner.Value ?? string.Empty, CoopNetworkConstants.MaxStableKeyLength);
                writer.WriteVarInt32(entry.OwnerSlot);
                writer.WriteVarUInt32(entry.AuthorityEpoch);
                writer.WriteVarInt64(entry.AssignedAtTick);
                writer.WriteVarInt64(entry.LeaseExpiresTick);
                writer.WriteBool(entry.Parked);
            }
        }

        public static bool TryDecodeOwnership(byte[] payload, AutomationOwnershipEntry[] destination, out int count)
        {
            var reader = new CoopBinaryReader(payload, 0, payload.Length);
            return TryReadOwnership(ref reader, destination, out count) && reader.ConsumeExactly();
        }

        public static bool TryReadOwnership(ref CoopBinaryReader reader, AutomationOwnershipEntry[] destination, out int count)
        {
            count = 0;
            if (destination == null)
            {
                throw new ArgumentNullException(nameof(destination));
            }

            if (!reader.ReadVarUInt32(out uint rawCount) || rawCount > destination.Length)
            {
                return false;
            }

            for (int i = 0; i < rawCount; i++)
            {
                if (!TryReadMachineInstanceId(ref reader, out MachineInstanceId unit) ||
                    !reader.ReadString(out string owner, CoopNetworkConstants.MaxStableKeyLength) ||
                    !reader.ReadVarInt32(out int ownerSlot) ||
                    !reader.ReadVarUInt32(out uint authorityEpoch) ||
                    !reader.ReadVarInt64(out long assignedAt) ||
                    !reader.ReadVarInt64(out long leaseExpires) ||
                    !reader.ReadBool(out bool parked))
                {
                    return false;
                }

                if (owner.Length == 0)
                {
                    destination[i] = new AutomationOwnershipEntry
                    {
                        Unit = unit,
                        Owner = CoopPlayerKey.Invalid,
                        OwnerSlot = -1,
                        AuthorityEpoch = authorityEpoch,
                        AssignedAtTick = assignedAt,
                        LeaseExpiresTick = leaseExpires,
                        Parked = parked
                    };
                }
                else
                {
                    if (!CoopPlayerKey.IsValidValue(owner) || ownerSlot < 0 || ownerSlot >= CoopNetworkConstants.MaxPlayers)
                    {
                        return false;
                    }

                    destination[i] = new AutomationOwnershipEntry
                    {
                        Unit = unit,
                        Owner = new CoopPlayerKey(owner),
                        OwnerSlot = ownerSlot,
                        AuthorityEpoch = authorityEpoch,
                        AssignedAtTick = assignedAt,
                        LeaseExpiresTick = leaseExpires,
                        Parked = parked
                    };
                }
            }

            count = unchecked((int)rawCount);
            return true;
        }

        private static void WriteComposition(CoopBinaryWriter writer, in CoopGemComposition composition)
        {
            ushort mask = composition.BuildNonZeroMask();
            writer.WriteUInt16(mask);
            for (int i = 1; i <= CoopNetworkConstants.MaxGemTypes; i++)
            {
                if ((mask & (1U << (i - 1))) != 0)
                {
                    writer.WriteVarInt64(composition.GetCount((GemId)i));
                }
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

                if (!reader.ReadVarInt64(out long count) || count < 0)
                {
                    return false;
                }

                composition.SetCount((GemId)i, count);
            }

            return true;
        }

        private static void WriteMachineInstanceId(CoopBinaryWriter writer, in MachineInstanceId id)
        {
            writer.WriteByte((byte)id.Kind);
            writer.WriteByte((byte)id.Chamber);
            writer.WriteVarInt32(id.Index);
        }

        private static bool TryReadMachineInstanceId(ref CoopBinaryReader reader, out MachineInstanceId id)
        {
            id = default;
            if (!reader.ReadByte(out byte kind) || !reader.ReadByte(out byte chamber) || !reader.ReadVarInt32(out int index) ||
                !Enum.IsDefined(typeof(MachineKind), unchecked((int)kind)) || chamber > (byte)ChamberId.Hoard || index < 0)
            {
                return false;
            }

            id = new MachineInstanceId((MachineKind)kind, (ChamberId)chamber, index);
            return true;
        }

        private static byte[] CopyWritten(CoopBinaryWriter writer)
        {
            ArraySegment<byte> segment = writer.WrittenSegment();
            var result = new byte[segment.Count];
            Buffer.BlockCopy(segment.Array!, segment.Offset, result, 0, segment.Count);
            return result;
        }
    }
}
