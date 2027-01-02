#nullable enable

using System;
using StealEveryGem.Core.Contracts;
using UnityEngine;
using DataChamberId = StealEveryGem.Data.ChamberId;
using DataGemId = StealEveryGem.Data.GemId;
using PlayableChamberId = StealEveryGem.PlayableCore.ChamberId;
using PlayableGemTypeId = StealEveryGem.PlayableCore.GemTypeId;

namespace StealEveryGem.VerticalSlice
{
    /// <summary>
    /// Deterministic machine layout for the self-bootstrapping vertical slice. The positions are authored constants,
    /// not random spawn data; extraction cells use the same pit footprint as the density renderer.
    /// </summary>
    public static class VerticalSliceMachineLayout
    {
        public const int LocalPlayerIndex = 0;
        public const float DroneDockInteractionRadius = 2.6f;
        public const float TubePortInteractionRadius = 2.4f;
        public const int PlayerTargetGridColumns = 4;
        public const int PlayerTargetGridRows = 3;

        private const float ExtractionGridHalfWidth = 4.8f;
        private const float ExtractionGridHalfDepth = 3.0f;

        public static readonly Vector3 TransportDroneDockPosition = new Vector3(-4.8f, 0.08f, 8.9f);

        public static Vector3 GetTubePortPosition(int index)
        {
            if (index < 0 || index >= 4)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }

            return new Vector3(-8.15f, 0.08f, -4.8f + index * 1.25f);
        }

        public static Vector3 GetTransportDronePosition(int index)
        {
            if (index < 0 || index >= 6)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }

            int column = index % 3;
            int row = index / 3;
            return TransportDroneDockPosition + new Vector3((column - 1) * 0.52f, 0.52f + row * 0.18f, -0.18f - row * 0.46f);
        }

        public static GemChunkCoordinate GetIntakeBellTarget(int index, out float radius)
        {
            if (index < 0 || index >= 16)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }

            radius = 1.5f;
            return new GemChunkCoordinate(DataChamberId.Strongroom, index % 4, 0, index / 4);
        }

        public static GemChunkCoordinate GetFloorChuteTarget(int index, out float radius)
        {
            if (index < 0 || index >= 64)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }

            radius = 1.75f;
            return new GemChunkCoordinate(DataChamberId.Hoard, index % 8, 0, index / 8);
        }

        public static Vector3 GetExtractionCellWorldPosition(MachineInstanceId machine)
        {
            switch (machine.Kind)
            {
                case MachineKind.IntakeBell:
                    return GetGridCellWorldPosition(machine.Index % 4, machine.Index / 4, 4, 4);
                case MachineKind.FloorChute:
                    return GetGridCellWorldPosition(machine.Index % 8, machine.Index / 8, 8, 8);
                default:
                    throw new ArgumentException("Machine kind has no extraction cell.", nameof(machine));
            }
        }

        public static Vector3 GetExtractionTargetWorldPosition(GemChunkCoordinate coordinate, ExcavationSourceKind sourceKind)
        {
            int columns = PlayerTargetGridColumns;
            int rows = PlayerTargetGridRows;
            if (sourceKind == ExcavationSourceKind.Machine)
            {
                if (coordinate.Chamber == DataChamberId.Strongroom)
                {
                    columns = 4;
                    rows = 4;
                }
                else if (coordinate.Chamber == DataChamberId.Hoard)
                {
                    columns = 8;
                    rows = 8;
                }
            }

            int column = Math.Max(0, Math.Min(columns - 1, coordinate.X));
            int row = Math.Max(0, Math.Min(rows - 1, coordinate.Z));
            return GetGridCellWorldPosition(column, row, columns, rows);
        }

        public static GemChunkCoordinate GetPlayerTargetCoordinate(PlayableChamberId chamber, Vector3 worldPosition)
        {
            float normalizedX = Mathf.Clamp01((worldPosition.x + ExtractionGridHalfWidth) / (ExtractionGridHalfWidth * 2.0f));
            float normalizedZ = Mathf.Clamp01((worldPosition.z + ExtractionGridHalfDepth) / (ExtractionGridHalfDepth * 2.0f));
            int x = Math.Min(PlayerTargetGridColumns - 1, Mathf.FloorToInt(normalizedX * PlayerTargetGridColumns));
            int z = Math.Min(PlayerTargetGridRows - 1, Mathf.FloorToInt(normalizedZ * PlayerTargetGridRows));
            return new GemChunkCoordinate(ToDataChamber(chamber), x, 0, z);
        }

        public static DataChamberId ToDataChamber(PlayableChamberId chamber)
        {
            switch (chamber)
            {
                case PlayableChamberId.Vault: return DataChamberId.Vault;
                case PlayableChamberId.Strongroom: return DataChamberId.Strongroom;
                case PlayableChamberId.Hoard: return DataChamberId.Hoard;
                default: throw new ArgumentOutOfRangeException(nameof(chamber));
            }
        }

        public static bool TryToPlayableChamber(DataChamberId chamber, out PlayableChamberId playableChamber)
        {
            switch (chamber)
            {
                case DataChamberId.Vault:
                    playableChamber = PlayableChamberId.Vault;
                    return true;
                case DataChamberId.Strongroom:
                    playableChamber = PlayableChamberId.Strongroom;
                    return true;
                case DataChamberId.Hoard:
                    playableChamber = PlayableChamberId.Hoard;
                    return true;
                default:
                    playableChamber = PlayableChamberId.Vault;
                    return false;
            }
        }

        public static DataGemId ToDataGem(PlayableGemTypeId gem)
        {
            if (!Enum.IsDefined(typeof(PlayableGemTypeId), gem))
            {
                throw new ArgumentOutOfRangeException(nameof(gem));
            }

            return (DataGemId)((int)gem + 1);
        }

        public static bool TryToPlayableGem(DataGemId gem, out PlayableGemTypeId playableGem)
        {
            if (gem == DataGemId.None || !Enum.IsDefined(typeof(DataGemId), gem))
            {
                playableGem = PlayableGemTypeId.Sapphire;
                return false;
            }

            playableGem = (PlayableGemTypeId)((int)gem - 1);
            return true;
        }

        private static Vector3 GetGridCellWorldPosition(int column, int row, int columns, int rows)
        {
            float x = Mathf.Lerp(-ExtractionGridHalfWidth, ExtractionGridHalfWidth, (column + 0.5f) / columns);
            float z = Mathf.Lerp(-ExtractionGridHalfDepth, ExtractionGridHalfDepth, (row + 0.5f) / rows);
            return new Vector3(x, 0.05f, z);
        }
    }
}
