#nullable enable

using System;
using StealEveryGem.Data;
using UnityEngine;

namespace StealEveryGem.Core.Contracts
{
    public enum InteractionKind
    {
        GemExcavation = 0,
        Machine = 1,
        Shop = 2,
        Fence = 3,
        Collectible = 4,
        Traversal = 5,
        UiPanel = 6
    }

    public readonly struct PlayerInteractionContext
    {
        public PlayerInteractionContext(int playerIndex, ToolId activeTool, Vector3 hitPoint, Vector3 hitNormal, float distance)
        {
            PlayerIndex = playerIndex;
            ActiveTool = activeTool;
            HitPoint = hitPoint;
            HitNormal = hitNormal;
            Distance = distance;
        }

        public int PlayerIndex { get; }

        public ToolId ActiveTool { get; }

        public Vector3 HitPoint { get; }

        public Vector3 HitNormal { get; }

        public float Distance { get; }
    }

    public readonly struct InteractionAvailability
    {
        public InteractionAvailability(bool canInteract, string unavailableReason)
        {
            CanInteract = canInteract;
            UnavailableReason = unavailableReason ?? string.Empty;
        }

        public bool CanInteract { get; }

        public string UnavailableReason { get; }

        public static InteractionAvailability Available => new InteractionAvailability(true, string.Empty);

        public static InteractionAvailability Unavailable(string reason)
        {
            return new InteractionAvailability(false, reason);
        }
    }

    public readonly struct InteractionResult
    {
        public InteractionResult(bool performed, bool consumedInput, string feedbackText)
        {
            Performed = performed;
            ConsumedInput = consumedInput;
            FeedbackText = feedbackText ?? string.Empty;
        }

        public bool Performed { get; }

        public bool ConsumedInput { get; }

        public string FeedbackText { get; }

        public static InteractionResult Ignored => new InteractionResult(false, false, string.Empty);
    }

    /// <summary>
    /// Implemented by interactable world objects/services. Player input code targets this contract without owning game rules.
    /// </summary>
    public interface IInteractionTarget
    {
        string InteractionId { get; }

        InteractionKind Kind { get; }

        string GetPrompt(PlayerInteractionContext context);

        InteractionAvailability Evaluate(PlayerInteractionContext context);

        InteractionResult Interact(PlayerInteractionContext context);
    }

    [Serializable]
    public sealed class PlayerToolbeltSnapshot
    {
        public int PlayerIndex;
        public ToolId ActiveTool;
        public ToolId[] UnlockedTools = Array.Empty<ToolId>();
    }

    public interface IPlayerToolbelt : IStatefulSimulation<PlayerToolbeltSnapshot>
    {
        int PlayerIndex { get; }

        ToolId ActiveTool { get; }

        bool IsToolUnlocked(ToolId tool);

        bool TrySelectTool(ToolId tool);

        void UnlockTool(ToolId tool);
    }

    public interface IPlayerInteractionService
    {
        bool TryGetCurrentTarget(int playerIndex, out IInteractionTarget? target);

        InteractionResult TryInteract(int playerIndex);
    }

    public readonly struct InteractionTargetChangedEvent
    {
        public InteractionTargetChangedEvent(int playerIndex, string previousTargetId, string currentTargetId)
        {
            PlayerIndex = playerIndex;
            PreviousTargetId = previousTargetId;
            CurrentTargetId = currentTargetId;
        }

        public int PlayerIndex { get; }

        public string PreviousTargetId { get; }

        public string CurrentTargetId { get; }
    }

    public readonly struct InteractionPerformedEvent
    {
        public InteractionPerformedEvent(int playerIndex, string targetId, InteractionResult result)
        {
            PlayerIndex = playerIndex;
            TargetId = targetId;
            Result = result;
        }

        public int PlayerIndex { get; }

        public string TargetId { get; }

        public InteractionResult Result { get; }
    }

    public readonly struct ActiveToolChangedEvent
    {
        public ActiveToolChangedEvent(int playerIndex, ToolId previousTool, ToolId activeTool)
        {
            PlayerIndex = playerIndex;
            PreviousTool = previousTool;
            ActiveTool = activeTool;
        }

        public int PlayerIndex { get; }

        public ToolId PreviousTool { get; }

        public ToolId ActiveTool { get; }
    }
}
