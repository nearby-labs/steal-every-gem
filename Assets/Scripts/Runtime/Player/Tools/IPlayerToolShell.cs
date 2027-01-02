#nullable enable

using System;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Data;
using StealEveryGem.Player.Integration;
using StealEveryGem.Player.Interaction;
using UnityEngine;

namespace StealEveryGem.Player.Tools
{
    public interface IPlayerToolShell
    {
        ToolId ToolId { get; }

        void OnSelected(PlayerToolState state, in PlayerToolFrame frame, IPlayerToolEnvironment environment);

        void OnDeselected(PlayerToolState state, in PlayerToolFrame frame, IPlayerToolEnvironment environment);

        void FixedTick(PlayerToolState state, in PlayerToolFrame frame, IPlayerToolEnvironment environment);
    }

    public static class PlayerToolShellUtility
    {
        public static bool TryGetAimChunk(in PlayerToolFrame frame, IPlayerToolEnvironment environment, out GemChunkCoordinate coordinate)
        {
            if (!frame.Aim.HasHit)
            {
                coordinate = default;
                return false;
            }

            return environment.TryGetChunk(frame.Aim.Point, out coordinate);
        }

        public static long GetBurstCount(ToolDefinition definition, float multiplier)
        {
            double count;
            if (definition.BurstGemCount > 0L)
            {
                count = definition.BurstGemCount;
            }
            else
            {
                double seconds = definition.InteractionSeconds > 0.0f ? definition.InteractionSeconds : 1.0f;
                count = definition.NominalBaseGemsPerSecond * seconds;
            }

            count *= multiplier;
            return Math.Max(1L, (long)Math.Floor(count + 0.5));
        }

        public static float GetRadius(ToolDefinition definition, IPlayerToolEnvironment environment, int playerIndex)
        {
            return Mathf.Max(0.01f, definition.EffectiveRadius * environment.GetRadiusMultiplier(playerIndex, definition.Id));
        }

        public static float GetRange(ToolDefinition definition, IPlayerToolEnvironment environment, int playerIndex)
        {
            return Mathf.Max(0.1f, definition.MaxRange * environment.GetRangeMultiplier(playerIndex, definition.Id));
        }

        public static ExcavationMode GetMode(ToolDefinition definition)
        {
            return definition.CollectionModel == ToolCollectionModel.ManualGrab ? ExcavationMode.Surface : ExcavationMode.Volume;
        }

        public static bool TryExcavateAtAim(
            PlayerToolState state,
            in PlayerToolFrame frame,
            IPlayerToolEnvironment environment,
            ExcavationMode mode,
            long requestedCount,
            out PlayerToolExtractionResult result)
        {
            if (!TryGetAimChunk(frame, environment, out GemChunkCoordinate chunk))
            {
                result = PlayerToolExtractionResult.None(PlayerExtractionStatus.NoTarget, requestedCount);
                return false;
            }

            result = environment.ExcavateToBag(
                frame.PlayerIndex,
                frame.Definition,
                chunk,
                mode,
                GetRadius(frame.Definition, environment, frame.PlayerIndex),
                requestedCount,
                frame.Aim.Point,
                frame.Aim.Normal,
                frame.FixedStepIndex);
            return result.HasExtraction;
        }

        public static void RecordExtraction(PlayerToolState state, in PlayerToolExtractionResult result)
        {
            if (!result.HasExtraction)
            {
                return;
            }

            state.LastExtractedTotal = result.ExtractedCount;
            state.TotalExtractedByPlayer = checked(state.TotalExtractedByPlayer + result.ExtractedCount);
        }

        public static GemChunkCoordinateLite ToLite(GemChunkCoordinate coordinate)
        {
            return new GemChunkCoordinateLite(coordinate.Chamber, coordinate.X, coordinate.Y, coordinate.Z);
        }

        public static bool SameChunk(GemChunkCoordinateLite lite, GemChunkCoordinate coordinate)
        {
            return lite.Chamber == coordinate.Chamber && lite.X == coordinate.X && lite.Y == coordinate.Y && lite.Z == coordinate.Z;
        }
    }
}
