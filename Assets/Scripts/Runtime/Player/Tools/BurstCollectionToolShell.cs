#nullable enable

using StealEveryGem.Data;
using StealEveryGem.Player.Integration;

namespace StealEveryGem.Player.Tools
{
    /// <summary>Shared click/cooldown implementation for manual grab and scoop-container tools.</summary>
    public class BurstCollectionToolShell : IPlayerToolShell
    {
        public BurstCollectionToolShell(ToolId toolId)
        {
            ToolId = toolId;
        }

        public virtual ToolId ToolId { get; }

        public virtual void OnSelected(PlayerToolState state, in PlayerToolFrame frame, IPlayerToolEnvironment environment)
        {
        }

        public virtual void OnDeselected(PlayerToolState state, in PlayerToolFrame frame, IPlayerToolEnvironment environment)
        {
        }

        public virtual void FixedTick(PlayerToolState state, in PlayerToolFrame frame, IPlayerToolEnvironment environment)
        {
            if (state.CooldownRemaining > 0.0f)
            {
                state.CooldownRemaining -= (float)frame.DeltaTime;
                if (state.CooldownRemaining < 0.0f)
                {
                    state.CooldownRemaining = 0.0f;
                }
            }

            if (!frame.PrimaryPressed || state.CooldownRemaining > 0.0f)
            {
                return;
            }

            state.OperationSerial++;
            if (!frame.Aim.HasHit)
            {
                state.CooldownRemaining = frame.Definition.InteractionSeconds;
                environment.PublishToolAction(new PlayerToolActionEvent(
                    frame.PlayerIndex,
                    frame.Definition.Id,
                    PlayerToolActionKind.Whiff,
                    frame.EyePosition,
                    frame.Aim.Normal,
                    0L,
                    state.OperationSerial,
                    frame.FixedStepIndex));
                return;
            }

            long freeCapacity = environment.GetFreeBagCapacity(frame.PlayerIndex);
            if (freeCapacity <= 0L)
            {
                state.CooldownRemaining = frame.Definition.InteractionSeconds * 0.5f;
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

            long requested = PlayerToolShellUtility.GetBurstCount(frame.Definition, environment.GetBurstMultiplier(frame.PlayerIndex, frame.Definition.Id));
            if (requested > freeCapacity)
            {
                requested = freeCapacity;
            }

            state.CooldownRemaining = frame.Definition.InteractionSeconds;
            PlayerToolExtractionResult result;
            bool extracted = PlayerToolShellUtility.TryExcavateAtAim(
                state,
                frame,
                environment,
                PlayerToolShellUtility.GetMode(frame.Definition),
                requested,
                out result);

            PlayerToolActionKind kind = extracted ? PlayerToolActionKind.BurstCompleted : PlayerToolActionKind.Blocked;
            if (!extracted && result.Status == PlayerExtractionStatus.BagFull)
            {
                kind = PlayerToolActionKind.BagFull;
                environment.PublishBagFull(frame.PlayerIndex, frame.Aim.Point);
            }

            if (extracted)
            {
                PlayerToolShellUtility.RecordExtraction(state, result);
                environment.PublishCollectionPresentation(
                    frame.PlayerIndex,
                    frame.Definition,
                    result,
                    frame.Aim.Point,
                    frame.ToolOutputPosition,
                    frame.Aim.Normal,
                    frame.FixedStepIndex);
            }

            environment.PublishToolAction(new PlayerToolActionEvent(
                frame.PlayerIndex,
                frame.Definition.Id,
                kind,
                frame.Aim.Point,
                frame.Aim.Normal,
                result.ExtractedCount,
                state.OperationSerial,
                frame.FixedStepIndex));
        }
    }

    public sealed class BareHandsToolShell : BurstCollectionToolShell
    {
        public BareHandsToolShell() : base(ToolId.BareHands)
        {
        }
    }

    public sealed class BucketToolShell : BurstCollectionToolShell
    {
        public BucketToolShell() : base(ToolId.Bucket)
        {
        }

        public BucketToolShell(ToolId toolId) : base(toolId)
        {
        }
    }

    public sealed class SuitcaseToolShell : BurstCollectionToolShell
    {
        public SuitcaseToolShell() : base(ToolId.Suitcase)
        {
        }
    }
}
