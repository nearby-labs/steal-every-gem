using System;
using UnityEngine;

namespace StealEveryGem.World.SpikeGemRender
{
    [Serializable]
    public struct GemChunkCoord : IEquatable<GemChunkCoord>
    {
        [SerializeField] private int x;
        [SerializeField] private int z;

        public GemChunkCoord(int x, int z)
        {
            this.x = x;
            this.z = z;
        }

        public int X => x;
        public int Z => z;

        public bool Equals(GemChunkCoord other)
        {
            return x == other.x && z == other.z;
        }

        public override bool Equals(object obj)
        {
            return obj is GemChunkCoord other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                return (x * 397) ^ z;
            }
        }

        public override string ToString()
        {
            return $"({x}, {z})";
        }
    }
}
