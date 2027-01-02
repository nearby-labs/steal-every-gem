#nullable enable

using System;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Data;

namespace StealEveryGem.Netcode
{
    /// <summary>Compact codec for client-to-authority commands. All gameplay validation happens server-side after decoding.</summary>
    public static class CoopClientCommandCodec
    {
        private const uint Magic = 0x31434347U; // GCC1 marker value
        private const byte Version = 1;
        private const int MaxOfferIdBytes = 96;

        public static int Encode(in CoopClientCommand command, byte[] destination)
        {
            var writer = new CoopBinaryWriter();
            writer.Reset(destination);
            writer.WriteUInt32(Magic);
            writer.WriteByte(Version);
            writer.WriteByte((byte)command.Kind);
            switch (command.Kind)
            {
                case CoopClientCommandKind.Excavation:
                    WriteAction(writer, command.Excavation);
                    break;
                case CoopClientCommandKind.SelectTool:
                    WriteKey(writer, command.Player);
                    writer.WriteByte((byte)command.Tool);
                    break;
                case CoopClientCommandKind.FenceBag:
                    WriteKey(writer, command.Player);
                    break;
                case CoopClientCommandKind.Purchase:
                    WriteKey(writer, command.Player);
                    writer.WriteString(command.OfferId ?? string.Empty, MaxOfferIdBytes);
                    break;
                case CoopClientCommandKind.MachineCommand:
                    if (command.Machine == null)
                    {
                        throw new InvalidOperationException("Machine command kind requires a MachineCommand payload.");
                    }

                    WriteKey(writer, command.Player);
                    WriteMachineCommand(writer, command.Machine);
                    break;
                case CoopClientCommandKind.ClaimAutomation:
                case CoopClientCommandKind.ReleaseAutomation:
                    WriteKey(writer, command.Player);
                    WriteMachineInstanceId(writer, command.AutomationUnit);
                    break;
                default:
                    throw new InvalidOperationException($"Unsupported client command kind {command.Kind}.");
            }

            return CoopCodecUtil.FinishWithCrc(writer);
        }

        public static bool TryDecode(byte[] data, int count, out CoopClientCommand command)
        {
            command = default;
            if (!CoopCodecUtil.HasValidCrc(data, 0, count, 8))
            {
                return false;
            }

            var reader = new CoopBinaryReader(data, 0, count - 4);
            if (!CoopCodecUtil.ReadMagicAndVersion(ref reader, Magic, Version) ||
                !reader.ReadByte(out byte rawKind))
            {
                return false;
            }

            var kind = (CoopClientCommandKind)rawKind;
            bool success;
            CoopExcavationAction action = default;
            CoopPlayerKey player = default;
            ToolId selectedTool = ToolId.None;
            byte rawTool = 0;
            string offerId = string.Empty;
            MachineCommand? machine = null;
            MachineInstanceId unit = default;
            switch (kind)
            {
                case CoopClientCommandKind.Excavation:
                    success = TryReadAction(ref reader, out action);
                    command.Kind = kind;
                    command.Excavation = action;
                    break;
                case CoopClientCommandKind.SelectTool:
                    success = TryReadKey(ref reader, out player) && reader.ReadByte(out rawTool) && Enum.IsDefined(typeof(ToolId), unchecked((int)rawTool));
                    selectedTool = (ToolId)rawTool;
                    command.Kind = kind;
                    command.Player = player;
                    command.Tool = selectedTool;
                    break;
                case CoopClientCommandKind.FenceBag:
                    success = TryReadKey(ref reader, out player);
                    command.Kind = kind;
                    command.Player = player;
                    break;
                case CoopClientCommandKind.Purchase:
                    success = TryReadKey(ref reader, out player) && reader.ReadString(out offerId, MaxOfferIdBytes) && !string.IsNullOrEmpty(offerId);
                    command.Kind = kind;
                    command.Player = player;
                    command.OfferId = offerId;
                    break;
                case CoopClientCommandKind.MachineCommand:
                    success = TryReadKey(ref reader, out player) && TryReadMachineCommand(ref reader, out machine) && machine != null;
                    command.Kind = kind;
                    command.Player = player;
                    command.Machine = machine;
                    break;
                case CoopClientCommandKind.ClaimAutomation:
                case CoopClientCommandKind.ReleaseAutomation:
                    success = TryReadKey(ref reader, out player) && TryReadMachineInstanceId(ref reader, out unit);
                    command.Kind = kind;
                    command.Player = player;
                    command.AutomationUnit = unit;
                    break;
                default:
                    return false;
            }

            return success && reader.ConsumeExactly();
        }

        private static void WriteKey(CoopBinaryWriter writer, CoopPlayerKey key)
        {
            if (!key.IsValid)
            {
                throw new InvalidOperationException("Client command requires a valid stable player key.");
            }

            writer.WriteString(key.Value, CoopNetworkConstants.MaxStableKeyLength);
        }

        private static bool TryReadKey(ref CoopBinaryReader reader, out CoopPlayerKey key)
        {
            key = default;
            if (!reader.ReadString(out string value, CoopNetworkConstants.MaxStableKeyLength) || !CoopPlayerKey.IsValidValue(value))
            {
                return false;
            }

            key = new CoopPlayerKey(value);
            return true;
        }

        private static void WriteAction(CoopBinaryWriter writer, in CoopExcavationAction action)
        {
            writer.WriteVarUInt64(action.RunEpoch);
            writer.WriteVarUInt32(action.AuthorityEpoch);
            WriteKey(writer, action.Actor);
            writer.WriteVarUInt64(action.ActionId);
            writer.WriteByte((byte)action.Center.Chamber);
            writer.WriteVarInt32(action.Center.X);
            writer.WriteVarInt32(action.Center.Y);
            writer.WriteVarInt32(action.Center.Z);
            writer.WriteVarUInt32(action.RadiusMillimeters);
            if (action.MaxCount <= 0)
            {
                throw new InvalidOperationException("Excavation action must request a positive gem count.");
            }

            writer.WriteVarUInt64(unchecked((ulong)action.MaxCount));
            writer.WriteByte((byte)action.Mode);
            writer.WriteByte((byte)action.SourceKind);
            writer.WriteByte((byte)action.Tool);
            writer.WriteByte((byte)action.PreferredGem);
        }

        private static bool TryReadAction(ref CoopBinaryReader reader, out CoopExcavationAction action)
        {
            action = default;
            if (!reader.ReadVarUInt64(out ulong runEpoch) ||
                !reader.ReadVarUInt32(out uint authorityEpoch) ||
                !TryReadKey(ref reader, out CoopPlayerKey actor) ||
                !reader.ReadVarUInt64(out ulong actionId) ||
                !reader.ReadByte(out byte chamber) ||
                !reader.ReadVarInt32(out int x) ||
                !reader.ReadVarInt32(out int y) ||
                !reader.ReadVarInt32(out int z) ||
                !reader.ReadVarUInt32(out uint radiusMillimeters) ||
                !reader.ReadVarUInt64(out ulong maxCount) ||
                !reader.ReadByte(out byte mode) ||
                !reader.ReadByte(out byte sourceKind) ||
                !reader.ReadByte(out byte tool) ||
                !reader.ReadByte(out byte preferredGem) ||
                chamber == 0 || chamber > (byte)ChamberId.Hoard ||
                actionId == 0 || maxCount == 0 || maxCount > long.MaxValue ||
                !Enum.IsDefined(typeof(ExcavationMode), unchecked((int)mode)) ||
                !Enum.IsDefined(typeof(ExcavationSourceKind), unchecked((int)sourceKind)) ||
                !Enum.IsDefined(typeof(ToolId), unchecked((int)tool)) ||
                !Enum.IsDefined(typeof(GemId), unchecked((int)preferredGem)))
            {
                return false;
            }

            action = new CoopExcavationAction(
                runEpoch,
                authorityEpoch,
                actor,
                actionId,
                new GemChunkCoordinate((ChamberId)chamber, x, y, z),
                radiusMillimeters,
                unchecked((long)maxCount),
                (ExcavationMode)mode,
                (ExcavationSourceKind)sourceKind,
                (ToolId)tool,
                (GemId)preferredGem);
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
                !Enum.IsDefined(typeof(MachineKind), unchecked((int)kind)) ||
                chamber > (byte)ChamberId.Hoard || index < 0)
            {
                return false;
            }

            id = new MachineInstanceId((MachineKind)kind, (ChamberId)chamber, index);
            return true;
        }

        private static void WriteMachineCommand(CoopBinaryWriter writer, MachineCommand command)
        {
            WriteMachineInstanceId(writer, command.Target);
            writer.WriteByte((byte)command.CommandType);
            writer.WriteVarInt32(command.IntPayload);
            byte[] floatBytes = BitConverter.GetBytes(command.FloatPayload);
            if (!BitConverter.IsLittleEndian)
            {
                Array.Reverse(floatBytes);
            }

            writer.WriteBytes(floatBytes);
        }

        private static bool TryReadMachineCommand(ref CoopBinaryReader reader, out MachineCommand? command)
        {
            command = null;
            if (!TryReadMachineInstanceId(ref reader, out MachineInstanceId target) ||
                !reader.ReadByte(out byte type) ||
                !reader.ReadVarInt32(out int intPayload) ||
                !reader.ReadUInt32(out uint floatBits) ||
                !Enum.IsDefined(typeof(MachineCommandType), unchecked((int)type)))
            {
                return false;
            }

            byte[] floatBytes = BitConverter.GetBytes(floatBits);
            float floatPayload = BitConverter.ToSingle(floatBytes, 0);
            if (float.IsNaN(floatPayload) || float.IsInfinity(floatPayload))
            {
                return false;
            }

            command = new MachineCommand(target, (MachineCommandType)type, intPayload, floatPayload);
            return true;
        }
    }
}
