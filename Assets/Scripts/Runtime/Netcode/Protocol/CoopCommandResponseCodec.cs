#nullable enable

using System.Text;

namespace StealEveryGem.Netcode
{
    /// <summary>Small authoritative acknowledgement for non-persistent command UX. Persistent effects still replicate through events/state.</summary>
    public struct CoopCommandResponse
    {
        public ulong RunEpoch;
        public uint AuthorityEpoch;
        public CoopClientCommandKind Kind;
        public bool Accepted;
        public ulong ActionId;
        public long StateRevision;
        public string FailureReason;
    }

    public static class CoopCommandResponseCodec
    {
        private const uint Magic = 0x31524347U; // "GCR1"
        private const byte Version = 1;
        private const int MaxFailureBytes = 192;

        public static int Encode(in CoopCommandResponse response, byte[] destination)
        {
            var writer = new CoopBinaryWriter();
            writer.Reset(destination);
            writer.WriteUInt32(Magic);
            writer.WriteByte(Version);
            writer.WriteVarUInt64(response.RunEpoch);
            writer.WriteVarUInt32(response.AuthorityEpoch);
            writer.WriteByte((byte)response.Kind);
            writer.WriteBool(response.Accepted);
            writer.WriteVarUInt64(response.ActionId);
            writer.WriteVarInt64(response.StateRevision);
            writer.WriteString(TrimFailure(response.FailureReason), MaxFailureBytes);
            return CoopCodecUtil.FinishWithCrc(writer);
        }

        public static bool TryDecode(byte[] data, int count, out CoopCommandResponse response)
        {
            response = default;
            if (!CoopCodecUtil.HasValidCrc(data, 0, count, 12))
            {
                return false;
            }

            var reader = new CoopBinaryReader(data, 0, count - 4);
            if (!CoopCodecUtil.ReadMagicAndVersion(ref reader, Magic, Version) ||
                !reader.ReadVarUInt64(out ulong runEpoch) ||
                !reader.ReadVarUInt32(out uint authorityEpoch) ||
                !reader.ReadByte(out byte kind) ||
                !reader.ReadBool(out bool accepted) ||
                !reader.ReadVarUInt64(out ulong actionId) ||
                !reader.ReadVarInt64(out long revision) ||
                !reader.ReadString(out string failure, MaxFailureBytes) ||
                !reader.ConsumeExactly() ||
                !System.Enum.IsDefined(typeof(CoopClientCommandKind), kind))
            {
                return false;
            }

            response = new CoopCommandResponse
            {
                RunEpoch = runEpoch,
                AuthorityEpoch = authorityEpoch,
                Kind = (CoopClientCommandKind)kind,
                Accepted = accepted,
                ActionId = actionId,
                StateRevision = revision,
                FailureReason = failure
            };
            return true;
        }

        private static string TrimFailure(string? value)
        {
            value ??= string.Empty;
            if (Encoding.UTF8.GetByteCount(value) <= MaxFailureBytes)
            {
                return value;
            }

            int bytes = 0;
            int chars = 0;
            while (chars < value.Length)
            {
                int charBytes = Encoding.UTF8.GetByteCount(value, chars, 1);
                if (bytes + charBytes > MaxFailureBytes)
                {
                    break;
                }

                bytes += charBytes;
                chars++;
            }

            return value.Substring(0, chars);
        }

        public static CoopCommandResponse FromAuthorityResult(ulong runEpoch, uint authorityEpoch, in CoopClientCommand command, in CoopAuthorityCommandResult result)
        {
            return new CoopCommandResponse
            {
                RunEpoch = runEpoch,
                AuthorityEpoch = authorityEpoch,
                Kind = result.Kind,
                Accepted = result.Accepted,
                ActionId = command.Kind == CoopClientCommandKind.Excavation ? command.Excavation.ActionId : 0UL,
                StateRevision = result.StateRevision,
                FailureReason = result.FailureReason ?? string.Empty
            };
        }
    }
}
