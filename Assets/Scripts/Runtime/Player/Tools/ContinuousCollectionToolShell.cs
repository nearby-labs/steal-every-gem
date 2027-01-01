#nullable enable

using System;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Data;
using StealEveryGem.Player.Integration;

namespace StealEveryGem.Player.Tools
{
    /// <summary>Shared hold-to-extract implementation for vacuum-style tools.</summary>
    public class ContinuousCollectionToolShell : IPlayerToolShell
    {
        private readonly PlayerToolTuning _tuning;

        public ContinuousCollectionToolShell(ToolId toolId, PlayerToolTuning tuning)
        {
            ToolId = toolId;
            _tuning = tuning ?? throw new ArgumentNullException(nameof(tuning));
        }

        public virtual ToolId ToolId { get; }

        public virtual void OnSelected(PlayerToolState state, in PlayerToolFrame frame, IPlayerToolEnvironment environment)
        {
        }

        public virtual void OnDeselected(PlayerToolState state, in PlayerToolFrame frame, IPlayerToolEnvironment environment)
        {
            StopContinuous(state, frame, environment);
            state.RateAccumulator = 0.0;
            state.BatchAccumulatorSeconds = 0.0;
            state.HeldSeconds = 0.0f;
            state.Momentum01 = 0.0f;
        }

        public virtual void FixedTick(PlayerToolState state, in PlayerToolFrame frame, IPlayerToolEnvironment environment)
        {
            if (!frame.PrimaryHeld)
            {
                state.Momentum01 = Math.Max(0.0f, state.Momentum01 - (float)(frame.DeltaTime / _tuning.MomentumDecaySeconds));
                state.HeldSeconds = 0.0f;
                state.BatchAccumulatorSeconds = 0.0;
                StopContinuous(state, frame, environment);
                return;
            }

            if (!state.ContinuousEngaged)
            {
                state.ContinuousEngaged = true;
                state.OperationSerial++;
                environment.PublishToolAction(new PlayerToolActionEvent(
                    frame.PlayerIndex,
                    frame.Definition.Id,
                    PlayerToolActionKind.ContinuousStarted,
                    frame.Aim.HasHit ? frame.Aim.Point : frame.EyePosition,
                    frame.Aim.Normal,
                    0L,
                    state.OperationSerial,
                    frame.FixedStepIndex));
            }

            state.HeldSeconds += (float)frame.DeltaTime;
            bool hasTarget = frame.Aim.HasHit && PlayerToolShellUtility.TryGetAimChunk(frame, environment, out _);
            if (!hasTarget)
            {
                return;
            }

            float momentumCap = environment.GetMomentumBonusCap(frame.PlayerIndex, frame.Definition.Id);
            if (momentumCap > 0.0f)
            {
                state.Momentum01 = Math.Min(1.0f, state.Momentum01 + (float)(frame.DeltaTime / _tuning.MomentumBuildSeconds));
            }
            else
            {
                state.Momentum01 = 0.0f;
            }

            float rate = GetSustainedRate(state, frame, environment);
            rate *= environment.GetRateMultiplier(frame.PlayerIndex, frame.Definition.Id);
            rate *= 1.0f + momentumCap * state.Momentum01;
            if (rate <= 0.0f)
            {
                return;
            }

            state.RateAccumulator += rate * frame.DeltaTime;
            state.BatchAccumulatorSeconds += frame.DeltaTime;
            if (state.BatchAccumulatorSeconds < _tuning.ContinuousBatchSeconds || state.RateAccumulator < 1.0)
            {
                return;
            }

            state.BatchAccumulatorSeconds = 0.0;
            long count = (long)Math.Floor(state.RateAccumulator);
            long freeCapacity = environment.GetFreeBagCapacity(frame.PlayerIndex);
            if (UsesBag(frame, environment) && count > freeCapacity)
            {
                count = freeCapacity;
            }

            if (count <= 0L)
            {
                state.RateAccumulator = 0.0;
                environment.PublishBagFull(frame.PlayerIndex, frame.Aim.Point);
                return;
            }

            PlayerToolExtractionResult result = ExtractContinuous(state, frame, environment, count);
            state.RateAccumulator = Math.Max(0.0, state.RateAccumulator - count);
            if (result.Status == PlayerExtractionStatus.BagFull)
            {
                state.RateAccumulator = 0.0;
                environment.PublishBagFull(frame.PlayerIndex, frame.Aim.Point);
            }

            if (!result.HasExtraction)
            {
                return;
            }

            PlayerToolShellUtility.RecordExtraction(state, result);
            environment.PublishCollectionPresentation(
                frame.PlayerIndex,
                frame.Definition,
                result,
                frame.Aim.Point,
                frame.ToolOutputPosition,
                frame.Aim.Normal,
                frame.FixedStepIndex);
            environment.PublishToolAction(new PlayerToolActionEvent(
                frame.PlayerIndex,
                frame.Definition.Id,
                PlayerToolActionKind.ContinuousBatch,
                frame.Aim.Point,
                frame.Aim.Normal,
                result.ExtractedCount,
                state.OperationSerial,
                frame.FixedStepIndex));
        }

        protected virtual float GetSustainedRate(PlayerToolState state, in PlayerToolFrame frame, IPlayerToolEnvironment environment)
        {
            return frame.Definition.NominalBaseGemsPerSecond;
        }

        protected virtual bool UsesBag(in PlayerToolFrame frame, IPlayerToolEnvironment environment)
        {
            return true;
        }

        protected virtual PlayerToolExtractionResult ExtractContinuous(
            PlayerToolState state,
            in PlayerToolFrame frame,
            IPlayerToolEnvironment environment,
            long count)
        {
            PlayerToolExtractionResult result;
            PlayerToolShellUtility.TryExcavateAtAim(
                state,
                frame,
                environment,
                PlayerToolShellUtility.GetMode(frame.Definition),
                count,
                out result);
            return result;
        }

        protected void StopContinuous(PlayerToolState state, in PlayerToolFrame frame, IPlayerToolEnvironment environment)
        {
            if (!state.ContinuousEngaged)
            {
                return;
            }

            state.ContinuousEngaged = false;
            environment.PublishToolAction(new PlayerToolActionEvent(
                frame.PlayerIndex,
                frame.Definition.Id,
                PlayerToolActionKind.ContinuousStopped,
                frame.Aim.HasHit ? frame.Aim.Point : frame.EyePosition,
                frame.Aim.Normal,
                0L,
                state.OperationSerial,
                frame.FixedStepIndex));
        }
    }

    public sealed class VacuumToolShell : ContinuousCollectionToolShell
    {
        public VacuumToolShell(ToolId toolId, PlayerToolTuning tuning) : base(toolId, tuning)
        {
        }
    }

    /// <summary>
    /// Industrial suction lance. A tube coupling switches it from bag extraction to bag-bypassing automated extraction;
    /// machine/economy lanes own sale routing through IAutomatedExtractionSink.
    /// </summary>
    public sealed class TubeLanceToolShell : ContinuousCollectionToolShell
    {
        public TubeLanceToolShell(PlayerToolTuning tuning) : base(ToolId.TubeLance, tuning)
        {
        }

        protected override float GetSustainedRate(PlayerToolState state, in PlayerToolFrame frame, IPlayerToolEnvironment environment)
        {
            bool connected = environment.TryGetTubeConnection(frame.PlayerIndex, frame.EyePosition, frame.Aim.Point, out _);
            if (connected && frame.Definition.UpgradedGemsPerSecond > frame.Definition.NominalBaseGemsPerSecond)
            {
                return frame.Definition.UpgradedGemsPerSecond;
            }

            return frame.Definition.NominalBaseGemsPerSecond;
        }

        protected override bool UsesBag(in PlayerToolFrame frame, IPlayerToolEnvironment environment)
        {
            return !environment.TryGetTubeConnection(frame.PlayerIndex, frame.EyePosition, frame.Aim.Point, out _);
        }

        protected override PlayerToolExtractionResult ExtractContinuous(
            PlayerToolState state,
            in PlayerToolFrame frame,
            IPlayerToolEnvironment environment,
            long count)
        {
            if (!PlayerToolShellUtility.TryGetAimChunk(frame, environment, out GemChunkCoordinate chunk))
            {
                return PlayerToolExtractionResult.None(PlayerExtractionStatus.NoTarget, count);
            }

            float radius = PlayerToolShellUtility.GetRadius(frame.Definition, environment, frame.PlayerIndex);
            if (environment.TryGetTubeConnection(frame.PlayerIndex, frame.EyePosition, frame.Aim.Point, out _))
            {
                return environment.ExtractAutomated(
                    frame.PlayerIndex,
                    frame.Definition,
                    chunk,
                    radius,
                    count,
                    frame.Aim.Point,
                    frame.FixedStepIndex);
            }

            return environment.ExcavateToBag(
                frame.PlayerIndex,
                frame.Definition,
                chunk,
                ExcavationMode.Volume,
                radius,
                count,
                frame.Aim.Point,
                frame.Aim.Normal,
                frame.FixedStepIndex);
        }
    }
}
