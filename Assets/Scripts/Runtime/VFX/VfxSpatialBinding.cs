#nullable enable

using StealEveryGem.Core.Contracts;
using StealEveryGem.Data;
using UnityEngine;

namespace StealEveryGem.VFX
{
    public enum VfxPlayerAnchorKind : byte
    {
        Camera = 0,
        ToolTip = 1,
        Bag = 2
    }

    public enum VfxChamberLandmark : byte
    {
        Center = 0,
        Hatch = 1,
        Fence = 2,
        BlackMarket = 3,
        FacetsBoard = 4,
        RopeDrop = 5
    }

    /// <summary>
    /// Spatial lookup supplied by world/player/machine presentation integration. VFX consumes positions through this
    /// interface so ledger chunk coordinates and machine identifiers remain owned by their authoritative lanes.
    /// </summary>
    public interface IVfxSpatialBinding
    {
        bool TryResolveChunk(GemChunkCoordinate coordinate, out Vector3 position, out Vector3 normal);

        bool TryResolveMachine(MachineInstanceId machine, out Vector3 position, out Vector3 normal);

        bool TryResolvePlayerAnchor(int playerIndex, VfxPlayerAnchorKind anchor, out Vector3 position, out Vector3 forward);

        bool TryResolveLayerCenter(ChamberId chamber, int layerIndex, out Vector3 position, out Vector3 normal);

        bool TryResolveChamberLandmark(ChamberId chamber, VfxChamberLandmark landmark, out Vector3 position, out Vector3 normal);
    }

    /// <summary>
    /// Deterministic stand-in used only until world/player lanes register real spatial bindings. It keeps isolated
    /// playmode smoke tests visible; it is not world generation and must not become spatial truth.
    /// </summary>
    public sealed class FallbackVfxSpatialBinding : IVfxSpatialBinding
    {
        public const float ChunkSizeXZ = 2.0f;
        public const float ChunkSizeY = 0.65f;

        public bool TryResolveChunk(GemChunkCoordinate coordinate, out Vector3 position, out Vector3 normal)
        {
            ResolveChunkFallback(coordinate, out position, out normal);
            return true;
        }

        public bool TryResolveMachine(MachineInstanceId machine, out Vector3 position, out Vector3 normal)
        {
            ResolveMachineFallback(machine, out position, out normal);
            return true;
        }

        public bool TryResolvePlayerAnchor(int playerIndex, VfxPlayerAnchorKind anchor, out Vector3 position, out Vector3 forward)
        {
            ResolvePlayerAnchorFallback(playerIndex, anchor, out position, out forward);
            return true;
        }

        public bool TryResolveLayerCenter(ChamberId chamber, int layerIndex, out Vector3 position, out Vector3 normal)
        {
            ResolveLayerCenterFallback(chamber, layerIndex, out position, out normal);
            return true;
        }

        public bool TryResolveChamberLandmark(ChamberId chamber, VfxChamberLandmark landmark, out Vector3 position, out Vector3 normal)
        {
            ResolveChamberLandmarkFallback(chamber, landmark, out position, out normal);
            return true;
        }

        public static Vector3 ChamberCenterFallback(ChamberId chamber)
        {
            switch (chamber)
            {
                case ChamberId.Strongroom:
                    return new Vector3(0.0f, -42.0f, 0.0f);
                case ChamberId.Hoard:
                    return new Vector3(0.0f, -96.0f, 0.0f);
                case ChamberId.Vault:
                default:
                    return Vector3.zero;
            }
        }

        public static void ResolveChunkFallback(GemChunkCoordinate coordinate, out Vector3 position, out Vector3 normal)
        {
            Vector3 center = ChamberCenterFallback(coordinate.Chamber);
            position = center + new Vector3(coordinate.X * ChunkSizeXZ, coordinate.Y * ChunkSizeY, coordinate.Z * ChunkSizeXZ);
            normal = Vector3.up;
        }

        public static void ResolveLayerCenterFallback(ChamberId chamber, int layerIndex, out Vector3 position, out Vector3 normal)
        {
            position = ChamberCenterFallback(chamber) + new Vector3(0.0f, -1.4f * Mathf.Max(0, layerIndex), 0.0f);
            normal = Vector3.up;
        }

        public static void ResolveChamberLandmarkFallback(ChamberId chamber, VfxChamberLandmark landmark, out Vector3 position, out Vector3 normal)
        {
            Vector3 center = ChamberCenterFallback(chamber);
            normal = Vector3.up;
            switch (landmark)
            {
                case VfxChamberLandmark.Hatch:
                    position = center + new Vector3(0.0f, -1.0f, 0.0f);
                    break;
                case VfxChamberLandmark.Fence:
                    position = center + new Vector3(8.0f, 7.5f, 16.0f);
                    break;
                case VfxChamberLandmark.BlackMarket:
                    position = center + new Vector3(-8.0f, 7.5f, 16.0f);
                    break;
                case VfxChamberLandmark.FacetsBoard:
                    position = center + new Vector3(0.0f, 7.5f, 18.0f);
                    break;
                case VfxChamberLandmark.RopeDrop:
                    position = center + new Vector3(0.0f, 3.0f, 0.0f);
                    normal = Vector3.down;
                    break;
                case VfxChamberLandmark.Center:
                default:
                    position = center;
                    break;
            }
        }

        public static void ResolvePlayerAnchorFallback(int playerIndex, VfxPlayerAnchorKind anchor, out Vector3 position, out Vector3 forward)
        {
            float lateral = (playerIndex - 1.5f) * 0.7f;
            forward = new Vector3(0.0f, -0.15f, -1.0f).normalized;
            switch (anchor)
            {
                case VfxPlayerAnchorKind.ToolTip:
                    position = new Vector3(lateral + 0.28f, 1.35f, 10.4f);
                    break;
                case VfxPlayerAnchorKind.Bag:
                    position = new Vector3(lateral - 0.24f, 1.0f, 10.0f);
                    break;
                case VfxPlayerAnchorKind.Camera:
                default:
                    position = new Vector3(lateral, 1.65f, 11.0f);
                    break;
            }
        }

        public static void ResolveMachineFallback(MachineInstanceId machine, out Vector3 position, out Vector3 normal)
        {
            Vector3 center = ChamberCenterFallback(machine.Chamber);
            int index = Mathf.Max(0, machine.Index);
            normal = Vector3.up;
            switch (machine.Kind)
            {
                case MachineKind.IntakeBell:
                {
                    float angle = index * (Mathf.PI * 2.0f / 16.0f);
                    position = center + new Vector3(Mathf.Cos(angle) * 9.0f, 9.0f, Mathf.Sin(angle) * 9.0f);
                    normal = Vector3.down;
                    break;
                }
                case MachineKind.FloorChute:
                {
                    int x = index % 8;
                    int z = index / 8;
                    position = center + new Vector3((x - 3.5f) * 2.2f, -1.1f, (z - 3.5f) * 2.2f);
                    break;
                }
                case MachineKind.TransportDrone:
                    position = center + new Vector3(-6.0f + index * 2.4f, 7.0f, 14.0f);
                    break;
                case MachineKind.Phantom:
                {
                    float angle = index * (Mathf.PI * 2.0f / 6.0f);
                    position = center + new Vector3(Mathf.Cos(angle) * 5.5f, 0.8f, Mathf.Sin(angle) * 5.5f);
                    break;
                }
                case MachineKind.FloorFence:
                {
                    float angle = index * (Mathf.PI * 0.5f);
                    position = center + new Vector3(Mathf.Cos(angle) * 12.0f, 0.4f, Mathf.Sin(angle) * 12.0f);
                    break;
                }
                case MachineKind.CargoLift:
                    position = center + new Vector3(13.0f, 2.5f, 0.0f);
                    break;
                case MachineKind.TeleportButton:
                {
                    float angle = index * (Mathf.PI * 0.5f) + Mathf.PI * 0.25f;
                    position = center + new Vector3(Mathf.Cos(angle) * 13.5f, 1.0f, Mathf.Sin(angle) * 13.5f);
                    break;
                }
                case MachineKind.TubePort:
                default:
                {
                    float angle = index * (Mathf.PI * 0.5f);
                    position = center + new Vector3(Mathf.Cos(angle) * 11.0f, 2.0f, Mathf.Sin(angle) * 11.0f);
                    break;
                }
            }
        }
    }
}
