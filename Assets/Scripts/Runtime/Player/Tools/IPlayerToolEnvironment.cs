#nullable enable

using StealEveryGem.Core.Contracts;
using StealEveryGem.Data;
using StealEveryGem.Player.Integration;
using UnityEngine;

namespace StealEveryGem.Player.Tools
{
    /// <summary>
    /// Narrow service surface consumed by pure tool shells. Keeping shells against this interface makes them testable
    /// without Unity physics, inventory, machines, or a scene while preserving foundation-owned authoritative rules.
    /// </summary>
    public interface IPlayerToolEnvironment
    {
        bool TryGetChunk(Vector3 worldPosition, out GemChunkCoordinate coordinate);

        long GetFreeBagCapacity(int playerIndex);

        PlayerToolExtractionResult ExcavateToBag(
            int playerIndex,
            ToolDefinition definition,
            GemChunkCoordinate center,
            ExcavationMode mode,
            float radius,
            long maxCount,
            Vector3 hitPoint,
            Vector3 hitNormal,
            long fixedStepIndex);

        PlayerToolExtractionResult ExtractAutomated(
            int playerIndex,
            ToolDefinition definition,
            GemChunkCoordinate center,
            float radius,
            long maxCount,
            Vector3 hitPoint,
            long fixedStepIndex);

        bool TryGetTubeConnection(int playerIndex, Vector3 playerPosition, Vector3 targetPoint, out TubeLanceConnection connection);

        DroneSwarmDesignationResult SubmitDroneDesignation(in DroneSwarmDesignationCommand command);

        float GetRateMultiplier(int playerIndex, ToolId tool);

        float GetBurstMultiplier(int playerIndex, ToolId tool);

        float GetRadiusMultiplier(int playerIndex, ToolId tool);

        float GetRangeMultiplier(int playerIndex, ToolId tool);

        float GetMomentumBonusCap(int playerIndex, ToolId tool);

        void PublishToolAction(in PlayerToolActionEvent actionEvent);

        void PublishCollectionPresentation(
            int playerIndex,
            ToolDefinition definition,
            in PlayerToolExtractionResult result,
            Vector3 sourcePosition,
            Vector3 destinationPosition,
            Vector3 normal,
            long fixedStepIndex);

        void PublishBagFull(int playerIndex, Vector3 position);
    }
}
