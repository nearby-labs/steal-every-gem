#nullable enable

using System;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Data;
using StealEveryGem.Player.Integration;

namespace StealEveryGem.Player.Tools
{
    /// <summary>
    /// Laser-pointer designation shell. Holding primary paints a preview; secondary commits a persistent swarm beacon.
    /// Machine automation owns the swarm itself through IDroneSwarmDesignationSink.
    /// </summary>
    public sealed class LaserPointerToolShell : IPlayerToolShell
    {
        private readonly PlayerToolTuning _tuning;

        public LaserPointerToolShell(PlayerToolTuning tuning)
        {
            _tuning = tuning ?? throw new ArgumentNullException(nameof(tuning));
        }

        public ToolId ToolId => ToolId.LaserPointer;

        public void OnSelected(PlayerToolState state, in PlayerToolFrame frame, IPlayerToolEnvironment environment)
        {
        }

        public void OnDeselected(PlayerToolState state, in PlayerToolFrame frame, IPlayerToolEnvironment environment)
        {
            ClearPreview(state, frame, environment);
        }

        public void FixedTick(PlayerToolState state, in PlayerToolFrame frame, IPlayerToolEnvironment environment)
        {
            if (state.CooldownRemaining > 0.0f)
            {
                state.CooldownRemaining = Math.Max(0.0f, state.CooldownRemaining - (float)frame.DeltaTime);
            }

            bool hasChunk = PlayerToolShellUtility.TryGetAimChunk(frame, environment, out GemChunkCoordinate chunk);
            if (frame.SecondaryPressed && state.CooldownRemaining <= 0.0f)
            {
                state.OperationSerial++;
                if (!hasChunk)
                {
                    environment.PublishToolAction(new PlayerToolActionEvent(
                        frame.PlayerIndex,
                        frame.Definition.Id,
                        PlayerToolActionKind.Whiff,
                        frame.Aim.HasHit ? frame.Aim.Point : frame.EyePosition,
                        frame.Aim.Normal,
                        0L,
                        state.OperationSerial,
                        frame.FixedStepIndex));
                }
                else
                {
                    var command = new DroneSwarmDesignationCommand(
                        DroneSwarmDesignationKind.CommitBeacon,
                        frame.PlayerIndex,
                        frame.Aim.Point,
                        frame.Aim.Normal,
                        chunk,
                        true,
                        frame.FixedStepIndex);
                    DroneSwarmDesignationResult result = environment.SubmitDroneDesignation(command);
                    state.CooldownRemaining = 0.25f;
                    environment.PublishToolAction(new PlayerToolActionEvent(
                        frame.PlayerIndex,
                        frame.Definition.Id,
                        result.Accepted ? PlayerToolActionKind.PointerBeaconCommitted : PlayerToolActionKind.Blocked,
                        frame.Aim.Point,
                        frame.Aim.Normal,
                        0L,
                        state.OperationSerial,
                        frame.FixedStepIndex));
                }
            }

            if (!frame.PrimaryHeld)
            {
                ClearPreview(state, frame, environment);
                return;
            }

            if (!hasChunk)
            {
                ClearPreview(state, frame, environment);
                return;
            }

            bool chunkChanged = state.PointerPreviewActive && !PlayerToolShellUtility.SameChunk(state.LastPointerChunk, chunk);
            bool refreshDue = frame.SimulationTime - state.LastPointerPreviewTime >= _tuning.PointerPreviewSeconds;
            if (!state.PointerPreviewActive || chunkChanged || refreshDue)
            {
                var command = new DroneSwarmDesignationCommand(
                    DroneSwarmDesignationKind.Preview,
                    frame.PlayerIndex,
                    frame.Aim.Point,
                    frame.Aim.Normal,
                    chunk,
                    true,
                    frame.FixedStepIndex);
                DroneSwarmDesignationResult result = environment.SubmitDroneDesignation(command);
                bool wasPreviewActive = state.PointerPreviewActive;
                state.PointerPreviewActive = true;
                state.LastPointerChunk = PlayerToolShellUtility.ToLite(chunk);
                state.LastPointerPreviewTime = frame.SimulationTime;
                if (!result.Accepted && !wasPreviewActive)
                {
                    environment.PublishToolAction(new PlayerToolActionEvent(
                        frame.PlayerIndex,
                        frame.Definition.Id,
                        PlayerToolActionKind.Blocked,
                        frame.Aim.Point,
                        frame.Aim.Normal,
                        0L,
                        state.OperationSerial,
                        frame.FixedStepIndex));
                }
                else if (!wasPreviewActive || chunkChanged)
                {
                    environment.PublishToolAction(new PlayerToolActionEvent(
                        frame.PlayerIndex,
                        frame.Definition.Id,
                        PlayerToolActionKind.PointerPreview,
                        frame.Aim.Point,
                        frame.Aim.Normal,
                        0L,
                        state.OperationSerial,
                        frame.FixedStepIndex));
                }
            }
        }

        private static void ClearPreview(PlayerToolState state, in PlayerToolFrame frame, IPlayerToolEnvironment environment)
        {
            if (!state.PointerPreviewActive)
            {
                return;
            }

            var command = new DroneSwarmDesignationCommand(
                DroneSwarmDesignationKind.Clear,
                frame.PlayerIndex,
                frame.Aim.HasHit ? frame.Aim.Point : frame.EyePosition,
                frame.Aim.Normal,
                default,
                false,
                frame.FixedStepIndex);
            environment.SubmitDroneDesignation(command);
            state.PointerPreviewActive = false;
            environment.PublishToolAction(new PlayerToolActionEvent(
                frame.PlayerIndex,
                frame.Definition.Id,
                PlayerToolActionKind.PointerCleared,
                command.Point,
                command.Normal,
                0L,
                state.OperationSerial,
                frame.FixedStepIndex));
        }
    }
}
