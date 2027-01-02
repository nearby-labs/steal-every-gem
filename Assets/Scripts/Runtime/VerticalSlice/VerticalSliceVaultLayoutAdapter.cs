#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.World.SpikeVault;
using UnityEngine;

namespace StealEveryGem.VerticalSlice
{
    public readonly struct VerticalSliceVaultAnchorRecord
    {
        public VerticalSliceVaultAnchorRecord(VaultAnchorRole role, Vector3 position, string displayLabel)
        {
            Role = role;
            Position = position;
            DisplayLabel = displayLabel ?? string.Empty;
        }

        public VaultAnchorRole Role { get; }

        public Vector3 Position { get; }

        public string DisplayLabel { get; }
    }

    public readonly struct VerticalSliceVaultLayout
    {
        public VerticalSliceVaultLayout(
            Vector3 fencePosition,
            Vector3 marketPosition,
            Vector3 facetsPosition,
            Vector3 hatchPosition,
            Vector3 descentRopePosition,
            float pitHalfWidth,
            float pitHalfDepth,
            int anchorCount,
            bool architectureValidated)
        {
            FencePosition = fencePosition;
            MarketPosition = marketPosition;
            FacetsPosition = facetsPosition;
            HatchPosition = hatchPosition;
            DescentRopePosition = descentRopePosition;
            PitHalfWidth = pitHalfWidth;
            PitHalfDepth = pitHalfDepth;
            AnchorCount = anchorCount;
            ArchitectureValidated = architectureValidated;
        }

        public Vector3 FencePosition { get; }

        public Vector3 MarketPosition { get; }

        public Vector3 FacetsPosition { get; }

        public Vector3 HatchPosition { get; }

        public Vector3 DescentRopePosition { get; }

        public float PitHalfWidth { get; }

        public float PitHalfDepth { get; }

        public int AnchorCount { get; }

        public bool ArchitectureValidated { get; }
    }

    /// <summary>
    /// Resolves playable station coordinates and pit bounds from VaultArchitectureGenerator's
    /// integration anchors, preserving exact fallback coordinates when anchors are absent.
    /// </summary>
    public static class VerticalSliceVaultLayoutAdapter
    {
        public const float DefaultFloorY = 0.08f;
        public const float DefaultPitHalfWidth = 8.6f;
        public const float DefaultPitHalfDepth = 5.5f;
        public const float WallStationInwardOffset = 0.67f;

        public static readonly Vector3 DefaultFencePosition = new Vector3(4.8f, DefaultFloorY, 8.9f);
        public static readonly Vector3 DefaultMarketPosition = new Vector3(14.15f, DefaultFloorY, 3.8f);
        public static readonly Vector3 DefaultFacetsPosition = new Vector3(-14.15f, DefaultFloorY, -2.8f);
        public static readonly Vector3 DefaultHatchPosition = new Vector3(1.3f, -7.15f, 0.15f);
        public static readonly Vector3 DefaultDescentRopePosition = new Vector3(9.35f, DefaultFloorY, -1.6f);

        public static VerticalSliceVaultLayout ResolveFromGenerator(VaultArchitectureGenerator? generator)
        {
            if (generator == null)
            {
                return CreateDefault();
            }

            VaultArchitectureAnchor[] anchors = generator.GetComponentsInChildren<VaultArchitectureAnchor>(true);
            var records = new VerticalSliceVaultAnchorRecord[anchors.Length];
            for (int i = 0; i < anchors.Length; i++)
            {
                records[i] = new VerticalSliceVaultAnchorRecord(
                    anchors[i].Role,
                    anchors[i].transform.position,
                    anchors[i].DisplayLabel);
            }

            float pitHalfWidth = generator.Definition != null ? generator.Definition.pitSemiWidth : DefaultPitHalfWidth;
            float pitHalfDepth = generator.Definition != null
                ? Math.Max(generator.Definition.pitSemiDepth, DefaultPitHalfDepth)
                : DefaultPitHalfDepth;
            Vector3 descentRopePosition = generator.Definition != null
                ? new Vector3(generator.Definition.ropeAnchorOffset.x, DefaultFloorY, generator.Definition.ropeAnchorOffset.y)
                : DefaultDescentRopePosition;
            bool validated = generator.LastValidationReport != null && generator.LastValidationReport.IsValid;

            return ResolveFromAnchors(records, pitHalfWidth, pitHalfDepth, validated, descentRopePosition);
        }

        public static VerticalSliceVaultLayout ResolveFromAnchors(
            IReadOnlyList<VerticalSliceVaultAnchorRecord>? anchors,
            float pitHalfWidth = DefaultPitHalfWidth,
            float pitHalfDepth = DefaultPitHalfDepth,
            bool architectureValidated = false,
            Vector3? descentRopeOverride = null)
        {
            Vector3 fence = DefaultFencePosition;
            Vector3 market = DefaultMarketPosition;
            Vector3 facets = DefaultFacetsPosition;
            Vector3 hatch = DefaultHatchPosition;
            Vector3 descentRope = descentRopeOverride ?? DefaultDescentRopePosition;
            int count = anchors != null ? anchors.Count : 0;

            if (anchors != null)
            {
                for (int i = 0; i < anchors.Count; i++)
                {
                    VerticalSliceVaultAnchorRecord anchor = anchors[i];
                    switch (anchor.Role)
                    {
                        case VaultAnchorRole.FenceStation:
                            fence = new Vector3(anchor.Position.x, DefaultFloorY, anchor.Position.z);
                            break;
                        case VaultAnchorRole.BlackMarketWall:
                            market = ProjectWallMountToFloor(anchor.Position, WallStationInwardOffset);
                            break;
                        case VaultAnchorRole.FacetsBoard:
                            facets = ProjectWallMountToFloor(anchor.Position, WallStationInwardOffset);
                            break;
                        case VaultAnchorRole.Hatch:
                            hatch = anchor.Position;
                            break;
                    }
                }
            }

            float resolvedWidth = pitHalfWidth > 0.5f && float.IsFinite(pitHalfWidth) ? pitHalfWidth : DefaultPitHalfWidth;
            float resolvedDepth = pitHalfDepth > 0.5f && float.IsFinite(pitHalfDepth) ? pitHalfDepth : DefaultPitHalfDepth;

            return new VerticalSliceVaultLayout(
                fence,
                market,
                facets,
                hatch,
                descentRope,
                resolvedWidth,
                resolvedDepth,
                count,
                architectureValidated);
        }

        public static VerticalSliceVaultLayout CreateDefault()
        {
            return new VerticalSliceVaultLayout(
                DefaultFencePosition,
                DefaultMarketPosition,
                DefaultFacetsPosition,
                DefaultHatchPosition,
                DefaultDescentRopePosition,
                DefaultPitHalfWidth,
                DefaultPitHalfDepth,
                0,
                false);
        }

        private static Vector3 ProjectWallMountToFloor(Vector3 wallMount, float inwardOffset)
        {
            float inwardX = wallMount.x;
            if (Math.Abs(wallMount.x) > inwardOffset)
            {
                inwardX = wallMount.x - Math.Sign(wallMount.x) * inwardOffset;
            }

            return new Vector3(inwardX, DefaultFloorY, wallMount.z);
        }
    }
}
