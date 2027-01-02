#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Data;

namespace StealEveryGem.Machines.Automation
{
    /// <summary>
    /// JsonUtility-compatible primitive representation of MachineInstanceId. Flattening keeps the versioned
    /// machine save schema independent from incidental layout changes in shared contract structs.
    /// </summary>
    [Serializable]
    public sealed class MachineSaveMachineId
    {
        public int Kind;
        public int Chamber;
        public int Index;
    }

    [Serializable]
    public sealed class MachineSaveGemStack
    {
        public int Gem;
        public long Count;
    }

    [Serializable]
    public sealed class MachineSaveGemChunk
    {
        public int Chamber;
        public int X;
        public int Y;
        public int Z;
    }

    internal static class MachineSaveConversion
    {
        public static MachineSaveMachineId Capture(MachineInstanceId id)
        {
            return new MachineSaveMachineId
            {
                Kind = (int)id.Kind,
                Chamber = (int)id.Chamber,
                Index = id.Index
            };
        }

        public static MachineInstanceId Restore(MachineSaveMachineId? entry)
        {
            if (entry == null ||
                !Enum.IsDefined(typeof(MachineKind), entry.Kind) ||
                !Enum.IsDefined(typeof(ChamberId), entry.Chamber))
            {
                throw new ArgumentException("Saved machine identifier is missing or contains an unknown enum value.");
            }

            return new MachineInstanceId((MachineKind)entry.Kind, (ChamberId)entry.Chamber, entry.Index);
        }

        public static MachineSaveGemChunk Capture(GemChunkCoordinate coordinate)
        {
            return new MachineSaveGemChunk
            {
                Chamber = (int)coordinate.Chamber,
                X = coordinate.X,
                Y = coordinate.Y,
                Z = coordinate.Z
            };
        }

        public static GemChunkCoordinate Restore(MachineSaveGemChunk? entry)
        {
            if (entry == null || !Enum.IsDefined(typeof(ChamberId), entry.Chamber))
            {
                return new GemChunkCoordinate(ChamberId.None, 0, 0, 0);
            }

            return new GemChunkCoordinate((ChamberId)entry.Chamber, entry.X, entry.Y, entry.Z);
        }

        public static MachineSaveGemStack[] Capture(IEnumerable<GemStack> stacks)
        {
            GemStack[] valid = GemCompositionUtility.CloneNonEmpty(stacks);
            var output = new MachineSaveGemStack[valid.Length];
            for (int i = 0; i < valid.Length; i++)
            {
                output[i] = new MachineSaveGemStack
                {
                    Gem = (int)valid[i].Gem,
                    Count = valid[i].Count
                };
            }

            return output;
        }

        public static GemStack[] Restore(MachineSaveGemStack[]? entries)
        {
            if (entries == null || entries.Length == 0)
            {
                return Array.Empty<GemStack>();
            }

            var output = new List<GemStack>(entries.Length);
            for (int i = 0; i < entries.Length; i++)
            {
                MachineSaveGemStack entry = entries[i];
                if (entry == null || entry.Count <= 0L || !Enum.IsDefined(typeof(GemId), entry.Gem))
                {
                    continue;
                }

                var stack = new GemStack((GemId)entry.Gem, entry.Count);
                if (stack.IsValid)
                {
                    output.Add(stack);
                }
            }

            return output.Count == 0 ? Array.Empty<GemStack>() : output.ToArray();
        }
    }
}
