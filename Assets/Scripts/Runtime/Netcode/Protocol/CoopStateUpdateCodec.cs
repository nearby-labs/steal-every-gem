#nullable enable

using System;

namespace StealEveryGem.Netcode
{
    /// <summary>Incremental lightweight authoritative mirror for roster, individual bags, shared wallet, and automation ownership.</summary>
    public sealed class CoopStateUpdate
    {
        public ulong RunEpoch;
        public uint AuthorityEpoch;
        public long ServerTick;
        public long Revision;
        public CoopTeamEconomySnapshot TeamEconomy;
        public CoopPlayerSnapshot[] Players = new CoopPlayerSnapshot[CoopNetworkConstants.MaxPlayers];
        public int PlayerCount;
        public AutomationOwnershipEntry[] AutomationOwnership = new AutomationOwnershipEntry[64];
        public int AutomationOwnershipCount;
    }

    public static class CoopStateUpdateCodec
    {
        private const uint Magic = 0x31555453U; // "STU1"
        private const byte Version = 1;

        public static int Encode(CoopStateUpdate update, byte[] destination)
        {
            if (update == null)
            {
                throw new ArgumentNullException(nameof(update));
            }

            if (update.PlayerCount < 0 || update.PlayerCount > update.Players.Length || update.PlayerCount > CoopNetworkConstants.MaxPlayers ||
                update.AutomationOwnershipCount < 0 || update.AutomationOwnershipCount > update.AutomationOwnership.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(update), "State update collection counts are outside their backing arrays.");
            }

            var writer = new CoopBinaryWriter();
            writer.Reset(destination);
            writer.WriteUInt32(Magic);
            writer.WriteByte(Version);
            writer.WriteVarUInt64(update.RunEpoch);
            writer.WriteVarUInt32(update.AuthorityEpoch);
            writer.WriteVarInt64(update.ServerTick);
            writer.WriteVarInt64(update.Revision);
            CoopSnapshotPayloadCodec.WriteTeamEconomy(writer, update.TeamEconomy);
            CoopSnapshotPayloadCodec.WritePlayers(writer, update.Players, update.PlayerCount);
            CoopSnapshotPayloadCodec.WriteOwnership(writer, update.AutomationOwnership, update.AutomationOwnershipCount);
            return CoopCodecUtil.FinishWithCrc(writer);
        }

        public static bool TryDecode(byte[] data, int count, CoopStateUpdate destination)
        {
            if (destination == null)
            {
                throw new ArgumentNullException(nameof(destination));
            }

            if (!CoopCodecUtil.HasValidCrc(data, 0, count, 12))
            {
                return false;
            }

            var reader = new CoopBinaryReader(data, 0, count - 4);
            if (!CoopCodecUtil.ReadMagicAndVersion(ref reader, Magic, Version) ||
                !reader.ReadVarUInt64(out ulong runEpoch) ||
                !reader.ReadVarUInt32(out uint authorityEpoch) ||
                !reader.ReadVarInt64(out long serverTick) ||
                !reader.ReadVarInt64(out long revision) ||
                !CoopSnapshotPayloadCodec.TryReadTeamEconomy(ref reader, out CoopTeamEconomySnapshot team) ||
                !CoopSnapshotPayloadCodec.TryReadPlayers(ref reader, destination.Players, out int playerCount) ||
                !CoopSnapshotPayloadCodec.TryReadOwnership(ref reader, destination.AutomationOwnership, out int ownershipCount) ||
                !reader.ConsumeExactly())
            {
                return false;
            }

            destination.RunEpoch = runEpoch;
            destination.AuthorityEpoch = authorityEpoch;
            destination.ServerTick = serverTick;
            destination.Revision = revision;
            destination.TeamEconomy = team;
            destination.PlayerCount = playerCount;
            destination.AutomationOwnershipCount = ownershipCount;
            return true;
        }
    }
}
