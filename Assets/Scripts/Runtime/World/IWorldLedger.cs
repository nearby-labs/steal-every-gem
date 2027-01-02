#nullable enable

using System.Collections.Generic;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Data;
using UnityEngine;

namespace StealEveryGem.World
{
    /// <summary>
    /// Extended world-lane surface over the foundation exact gem ledger. The implementation is authoritative for
    /// counts; spatial height/density queries are deterministic derived representations for rendering and targeting.
    /// </summary>
    public interface IWorldLedger : IGemLedger
    {
        ulong GenerationSeed { get; }

        bool TryGetSpatialProfile(ChamberId chamber, out ChamberSpatialProfile profile);

        bool IsValidChunkCoordinate(GemChunkCoordinate coordinate);

        long GetOriginalCount(GemChunkCoordinate coordinate);

        long GetRemainingCount(GemChunkCoordinate coordinate);

        GemColumnSummary GetColumnSummary(ChamberId chamber, int x, int z);

        int GetExposedLayerIndex(ChamberId chamber, int x, int z);

        void CopyColumnOriginalCounts(ChamberId chamber, int x, int z, long[] destinationByLayer);

        void CopyColumnRemainingCounts(ChamberId chamber, int x, int z, long[] destinationByLayer);

        GemLayerState GetLayerState(ChamberId chamber, int layerIndex);

        bool IsLayerDiscovered(ChamberId chamber, int layerIndex);

        int GetDeepestDiscoveredLayerIndex(ChamberId chamber);

        IReadOnlyList<GemLode> GetLodes(ChamberId chamber, int layerIndex);

        float GetSurfaceDepth01(ChamberId chamber, int x, int z);

        float GetLayerTopDepth01(ChamberId chamber, int x, int z, int layerIndex);

        float GetLayerBottomDepth01(ChamberId chamber, int x, int z, int layerIndex);

        Vector3 GetColumnCenterLocal(ChamberId chamber, int x, int z);

        Vector3 GetSurfaceCenterLocal(ChamberId chamber, int x, int z);

        /// <summary>Converts metres to the logical horizontal chunk units expected by GemExcavationRequest.Radius.</summary>
        float ConvertMetersToChunkRadius(ChamberId chamber, float meters);

        /// <summary>
        /// Finds the nearest active column and infers the logical layer from local depth. Chamber-local space has
        /// origin at rim center, positive Y upward, and fill extending downward to -FillDepth.
        /// </summary>
        GemChunkCoordinate GetChunkCoordinateAtLocalPosition(ChamberId chamber, Vector3 localPosition);

        GemChunkCoordinate GetFirstActiveChunkCoordinate(ChamberId chamber, int layerIndex);

        GemExcavationPlan PreviewExcavation(GemExcavationRequest request);

        GemExcavationResult ExcavateBulk(
            ChamberId chamber,
            long maxCount,
            ExcavationSourceKind sourceKind,
            ToolId tool,
            int playerIndex);

        GemStack RemoveExact(ChamberId chamber, GemId gem, long count, ExcavationSourceKind sourceKind);

        WorldLedgerSnapshot CaptureWorldState();

        void RestoreWorldState(WorldLedgerSnapshot snapshot);

        WorldLedgerValidationReport Validate();

        string ComputeDeterministicDigest();
    }
}
