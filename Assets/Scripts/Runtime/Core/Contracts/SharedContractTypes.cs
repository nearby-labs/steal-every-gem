#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Data;

namespace StealEveryGem.Core.Contracts
{
    public static class GameplayConstraints
    {
        public const int MaxPlayers = 4;
    }

    /// <summary>
    /// Serializable count of one gem variety. Counts are exact ledger units, never rendered-object counts.
    /// </summary>
    [Serializable]
    public struct GemStack : IEquatable<GemStack>
    {
        public GemId Gem;
        public long Count;

        public GemStack(GemId gem, long count)
        {
            Gem = gem;
            Count = count;
        }

        public bool IsValid => Gem != GemId.None && Count >= 0;

        public bool Equals(GemStack other)
        {
            return Gem == other.Gem && Count == other.Count;
        }

        public override bool Equals(object? obj)
        {
            return obj is GemStack other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                return ((int)Gem * 397) ^ Count.GetHashCode();
            }
        }

        public override string ToString()
        {
            return Count + "x " + Gem;
        }
    }

    /// <summary>
    /// Implementation-independent integer coordinate for a ledger chunk/cell inside one chamber.
    /// World generation owns the spatial mapping.
    /// </summary>
    [Serializable]
    public struct GemChunkCoordinate : IEquatable<GemChunkCoordinate>
    {
        public ChamberId Chamber;
        public int X;
        public int Y;
        public int Z;

        public GemChunkCoordinate(ChamberId chamber, int x, int y, int z)
        {
            Chamber = chamber;
            X = x;
            Y = y;
            Z = z;
        }

        public bool Equals(GemChunkCoordinate other)
        {
            return Chamber == other.Chamber && X == other.X && Y == other.Y && Z == other.Z;
        }

        public override bool Equals(object? obj)
        {
            return obj is GemChunkCoordinate other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = (int)Chamber;
                hash = (hash * 397) ^ X;
                hash = (hash * 397) ^ Y;
                hash = (hash * 397) ^ Z;
                return hash;
            }
        }
    }

    public interface IStatefulSimulation<TSnapshot>
    {
        TSnapshot CaptureState();

        void RestoreState(TSnapshot snapshot);
    }

    public static class GemStackUtility
    {
        public static long SumCounts(IEnumerable<GemStack> stacks)
        {
            if (stacks == null)
            {
                throw new ArgumentNullException(nameof(stacks));
            }

            long total = 0L;
            foreach (GemStack stack in stacks)
            {
                total = checked(total + stack.Count);
            }

            return total;
        }
    }
}
