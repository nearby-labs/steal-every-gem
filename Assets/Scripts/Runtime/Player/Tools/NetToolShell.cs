#nullable enable

using System;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Data;
using StealEveryGem.Player.Integration;

namespace StealEveryGem.Player.Tools
{
    /// <summary>
    /// Deterministic throw/drag/recover shell for cargo net and net launcher. The physical net visual can layer on top of
    /// the same operation timing; the extraction itself remains exact ledger counts.
    /// </summary>
    public class NetToolShell : IPlayerToolShell
    {
        private const int ReadyPhase = 0;
        private const int DeployedPhase = 1;

        public NetToolShell(ToolId toolId)
        {
            ToolId = toolId;
        }

        public virtual ToolId ToolId { get; }

        public bool IsOperationActive(PlayerToolState state)
        {
            return state.NetPhase != ReadyPhase;
        }

        public virtual void OnSelected(PlayerToolState state, in PlayerToolFrame frame, IPlayerToolEnvironment environment)
        {
        }

        public virtual void OnDeselected(PlayerToolState state, in PlayerToolFrame frame, IPlayerToolEnvironment environment)
        {
            CancelOperation(state);
        }

        public virtual void FixedTick(PlayerToolState state, in PlayerToolFrame frame, IPlayerToolEnvironment environment)
        {
            if (state.NetPhase == ReadyPhase)
            {
                if (!frame.PrimaryPressed)
                {
                    return;
                }

                state.OperationSerial++;
                if (!frame.Aim.HasHit || !PlayerToolShellUtility.TryGetAimChunk(frame, environment, out _))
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
                    return;
                }

                if (environment.GetFreeBagCapacity(frame.PlayerIndex) <= 0L)
                {
                    environment.PublishBagFull(frame.PlayerIndex, frame.Aim.Point);
                    environment.PublishToolAction(new PlayerToolActionEvent(
                        frame.PlayerIndex,
                        frame.Definition.Id,
                        PlayerToolActionKind.BagFull,
                        frame.Aim.Point,
                        frame.Aim.Normal,
                        0L,
                        state.OperationSerial,
                        frame.FixedStepIndex));
                    return;
                }

                state.NetPhase = DeployedPhase;
                state.NetElapsedSeconds = 0.0;
                state.NetTargetPoint = frame.Aim.Point;
                state.NetTargetNormal = frame.Aim.Normal;
                state.HasNetTarget = true;
                environment.PublishToolAction(new PlayerToolActionEvent(
                    frame.PlayerIndex,
                    frame.Definition.Id,
                    PlayerToolActionKind.NetStarted,
                    frame.Aim.Point,
                    frame.Aim.Normal,
                    0L,
                    state.OperationSerial,
                    frame.FixedStepIndex));
                return;
            }

            if (state.NetPhase != DeployedPhase)
            {
                state.NetPhase = ReadyPhase;
                return;
            }

            state.NetElapsedSeconds += frame.DeltaTime;
            double duration = Math.Max(0.05f, frame.Definition.InteractionSeconds);
            if (state.NetElapsedSeconds < duration)
            {
                return;
            }

            if (!environment.TryGetChunk(state.NetTargetPoint, out GemChunkCoordinate chunk))
            {
                state.NetPhase = ReadyPhase;
                state.HasNetTarget = false;
                environment.PublishToolAction(new PlayerToolActionEvent(
                    frame.PlayerIndex,
                    frame.Definition.Id,
                    PlayerToolActionKind.Blocked,
                    state.NetTargetPoint,
                    state.NetTargetNormal,
                    0L,
                    state.OperationSerial,
                    frame.FixedStepIndex));
                return;
            }

            long requested = PlayerToolShellUtility.GetBurstCount(frame.Definition, environment.GetBurstMultiplier(frame.PlayerIndex, frame.Definition.Id));
            long freeCapacity = environment.GetFreeBagCapacity(frame.PlayerIndex);
            if (requested > freeCapacity)
            {
                requested = freeCapacity;
            }

            PlayerToolExtractionResult result;
            if (requested <= 0L)
            {
                result = PlayerToolExtractionResult.None(PlayerExtractionStatus.BagFull, 0L);
                environment.PublishBagFull(frame.PlayerIndex, state.NetTargetPoint);
            }
            else
            {
                result = environment.ExcavateToBag(
                    frame.PlayerIndex,
                    frame.Definition,
                    chunk,
                    ExcavationMode.Volume,
                    PlayerToolShellUtility.GetRadius(frame.Definition, environment, frame.PlayerIndex),
                    requested,
                    state.NetTargetPoint,
                    state.NetTargetNormal,
                    frame.FixedStepIndex);
            }

            if (result.HasExtraction)
            {
                PlayerToolShellUtility.RecordExtraction(state, result);
                environment.PublishCollectionPresentation(
                    frame.PlayerIndex,
                    frame.Definition,
                    result,
                    state.NetTargetPoint,
                    frame.ToolOutputPosition,
                    state.NetTargetNormal,
                    frame.FixedStepIndex);
            }

            PlayerToolActionKind kind = result.HasExtraction
                ? PlayerToolActionKind.NetCompleted
                : result.Status == PlayerExtractionStatus.BagFull ? PlayerToolActionKind.BagFull : PlayerToolActionKind.Blocked;
            environment.PublishToolAction(new PlayerToolActionEvent(
                frame.PlayerIndex,
                frame.Definition.Id,
                kind,
                state.NetTargetPoint,
                state.NetTargetNormal,
                result.ExtractedCount,
                state.OperationSerial,
                frame.FixedStepIndex));

            state.NetPhase = ReadyPhase;
            state.HasNetTarget = false;
            state.NetElapsedSeconds = 0.0;
        }

        private static void CancelOperation(PlayerToolState state)
        {
            state.NetPhase = ReadyPhase;
            state.HasNetTarget = false;
            state.NetElapsedSeconds = 0.0;
        }
    }

    public sealed class CargoNetToolShell : NetToolShell
    {
        public CargoNetToolShell() : base(ToolId.CargoNet)
        {
        }
    }

    public sealed class NetLauncherToolShell : NetToolShell
    {
        public NetLauncherToolShell() : base(ToolId.NetLauncher)
        {
        }
    }
}
