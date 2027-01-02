#nullable enable

using System;
using StealEveryGem.Data;
using UnityEngine;

namespace StealEveryGem.VFX
{
    /// <summary>Original procedural architecture dimensions for one chamber. Coordinates are local to the chamber root.</summary>
    [Serializable]
    public struct VaultArchitectureSpec
    {
        public ChamberId Chamber;
        public Vector3 Center;
        public float PitRadius;
        public float LobbyOuterRadius;
        public float PitDepth;
        public float WallHeight;
        public int RadialSegments;
        public int TerraceCount;
        public int RibCount;
        public int RailPostCount;
        public uint Seed;

        public static VaultArchitectureSpec ForChamber(ChamberId chamber)
        {
            return chamber switch
            {
                ChamberId.Vault => new VaultArchitectureSpec
                {
                    Chamber = chamber,
                    Center = Vector3.zero,
                    PitRadius = 11.5f,
                    LobbyOuterRadius = 17.5f,
                    PitDepth = 4.5f,
                    WallHeight = 8.0f,
                    RadialSegments = 96,
                    TerraceCount = 3,
                    RibCount = 24,
                    RailPostCount = 48,
                    Seed = 0xA17C11u
                },
                ChamberId.Strongroom => new VaultArchitectureSpec
                {
                    Chamber = chamber,
                    Center = new Vector3(0.0f, -18.0f, 0.0f),
                    PitRadius = 18.0f,
                    LobbyOuterRadius = 25.5f,
                    PitDepth = 6.0f,
                    WallHeight = 11.0f,
                    RadialSegments = 112,
                    TerraceCount = 4,
                    RibCount = 32,
                    RailPostCount = 64,
                    Seed = 0xB17C22u
                },
                ChamberId.Hoard => new VaultArchitectureSpec
                {
                    Chamber = chamber,
                    Center = new Vector3(0.0f, -44.0f, 0.0f),
                    PitRadius = 29.0f,
                    LobbyOuterRadius = 40.0f,
                    PitDepth = 8.0f,
                    WallHeight = 15.0f,
                    RadialSegments = 144,
                    TerraceCount = 5,
                    RibCount = 40,
                    RailPostCount = 80,
                    Seed = 0xC17C33u
                },
                _ => throw new ArgumentOutOfRangeException(nameof(chamber))
            };
        }

        public bool Validate()
        {
            return Chamber != ChamberId.None
                && PitRadius > 1.0f
                && LobbyOuterRadius > PitRadius + 1.0f
                && PitDepth > 0.5f
                && WallHeight > 2.0f
                && RadialSegments >= 24
                && TerraceCount >= 1
                && RibCount >= 8
                && RailPostCount >= 12
                && Seed != 0u;
        }
    }

    public readonly struct VaultArchitectureStats
    {
        public VaultArchitectureStats(int meshCount, int vertexCount, int triangleCount, int estimatedDrawCount)
        {
            MeshCount = meshCount;
            VertexCount = vertexCount;
            TriangleCount = triangleCount;
            EstimatedDrawCount = estimatedDrawCount;
        }

        public int MeshCount { get; }
        public int VertexCount { get; }
        public int TriangleCount { get; }
        public int EstimatedDrawCount { get; }
    }

    public interface IVaultArchitecturePresentation
    {
        VaultArchitectureInstance Generate(VaultArchitectureSpec spec, Transform? parent = null);

        void Clear();
    }
}
