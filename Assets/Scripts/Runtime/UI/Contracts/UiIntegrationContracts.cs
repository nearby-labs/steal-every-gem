#nullable enable

using System;
using UnityEngine;

namespace StealEveryGem.UI
{
    /// <summary>
    /// UI-facing adapter supplied by the player/interaction lane when it can provide the exact current prompt frame.
    /// The fallback prompt service can approximate from IPlayerInteractionService, but this adapter preserves the
    /// original hit context, hold progress, and device-specific verb copy.
    /// </summary>
    public interface IInteractionPromptSource
    {
        bool TryGetPrompt(int playerIndex, out InteractionPromptFrame frame);
    }

    public readonly struct InteractionPromptFrame
    {
        public InteractionPromptFrame(
            string targetId,
            string actionText,
            PromptInputKind inputKind,
            string customInputText,
            bool canInteract,
            string unavailableReason,
            float holdProgress,
            bool isHoldInteraction,
            bool isUrgent)
        {
            TargetId = targetId ?? string.Empty;
            ActionText = actionText ?? string.Empty;
            InputKind = inputKind;
            CustomInputText = customInputText ?? string.Empty;
            CanInteract = canInteract;
            UnavailableReason = unavailableReason ?? string.Empty;
            HoldProgress = Mathf.Clamp01(holdProgress);
            IsHoldInteraction = isHoldInteraction;
            IsUrgent = isUrgent;
        }

        public string TargetId { get; }

        public string ActionText { get; }

        public PromptInputKind InputKind { get; }

        public string CustomInputText { get; }

        public bool CanInteract { get; }

        public string UnavailableReason { get; }

        public float HoldProgress { get; }

        public bool IsHoldInteraction { get; }

        public bool IsUrgent { get; }

        public static InteractionPromptFrame Hidden => new InteractionPromptFrame(
            string.Empty,
            string.Empty,
            PromptInputKind.None,
            string.Empty,
            false,
            string.Empty,
            0.0f,
            false,
            false);
    }

    /// <summary>
    /// Temporary UI-side command adapter for FACETS until the progression lane exposes an authoritative mutation
    /// contract in Core. Implementations must remain rule-owning progression services, not presentation logic.
    /// </summary>
    public interface IFacetCutCommandService
    {
        bool CanCut(string stoneId, int playerIndex, out string unavailableReason);

        FacetCutCommandResult TryCut(string stoneId, int playerIndex);
    }

    public readonly struct FacetCutCommandResult
    {
        public FacetCutCommandResult(bool accepted, string failureReason)
        {
            Accepted = accepted;
            FailureReason = failureReason ?? string.Empty;
        }

        public bool Accepted { get; }

        public string FailureReason { get; }
    }

    /// <summary>
    /// Supplies authored, data-backed FACETS preview copy and cost. The foundation snapshot only exposes progress;
    /// progression/data lanes should implement this adapter so no upgrade is ever bought blind.
    /// </summary>
    public interface IFacetPresentationProvider
    {
        bool TryGetPresentation(string stoneId, int nextCutIndex, out FacetPresentation presentation);
    }

    public readonly struct FacetPresentation
    {
        public FacetPresentation(
            string displayName,
            string category,
            string effectSummary,
            string currentValueText,
            string nextValueText,
            long nextCutCostMilliCarats,
            bool isLocked,
            string lockedReason)
        {
            DisplayName = displayName ?? string.Empty;
            Category = category ?? string.Empty;
            EffectSummary = effectSummary ?? string.Empty;
            CurrentValueText = currentValueText ?? string.Empty;
            NextValueText = nextValueText ?? string.Empty;
            NextCutCostMilliCarats = Math.Max(0L, nextCutCostMilliCarats);
            IsLocked = isLocked;
            LockedReason = lockedReason ?? string.Empty;
        }

        public string DisplayName { get; }

        public string Category { get; }

        public string EffectSummary { get; }

        public string CurrentValueText { get; }

        public string NextValueText { get; }

        public long NextCutCostMilliCarats { get; }

        public bool IsLocked { get; }

        public string LockedReason { get; }
    }

    /// <summary>
    /// Data-backed black-market presentation adapter. Economy owns prices and purchase execution; this interface only
    /// exposes authored effect previews, ownership, locks, and deterministic stat deltas to the UI.
    /// </summary>
    public interface IShopOfferPresentationProvider
    {
        bool TryGetPresentation(string offerId, int playerIndex, out ShopOfferPresentation presentation);
    }

    public readonly struct ShopOfferPresentation
    {
        public ShopOfferPresentation(
            string title,
            string category,
            string primaryEffectLine,
            string secondaryEffectLine,
            bool isOwned,
            bool isLocked,
            string lockedReason)
        {
            Title = title ?? string.Empty;
            Category = category ?? string.Empty;
            PrimaryEffectLine = primaryEffectLine ?? string.Empty;
            SecondaryEffectLine = secondaryEffectLine ?? string.Empty;
            IsOwned = isOwned;
            IsLocked = isLocked;
            LockedReason = lockedReason ?? string.Empty;
        }

        public string Title { get; }

        public string Category { get; }

        public string PrimaryEffectLine { get; }

        public string SecondaryEffectLine { get; }

        public bool IsOwned { get; }

        public bool IsLocked { get; }

        public string LockedReason { get; }
    }

    [Flags]
    public enum GameFlowCapabilities
    {
        None = 0,
        NewVault = 1 << 0,
        Continue = 1 << 1,
        Coop = 1 << 2,
        Leaderboards = 1 << 3,
        ReturnToTitle = 1 << 4,
        Quit = 1 << 5,
        Pause = 1 << 6
    }

    /// <summary>
    /// Game-flow adapter implemented by the integration/game-session owner. UI invokes these methods but does not
    /// invent run-reset, scene, network, or leaderboard rules when they are absent.
    /// </summary>
    public interface IGameFlowUiGateway
    {
        GameFlowCapabilities Capabilities { get; }

        bool TryStartNewVault(out string errorMessage);

        bool TryContinue(out string errorMessage);

        bool TryOpenCoopLobby(out string errorMessage);

        bool TryOpenLeaderboards(out string errorMessage);

        bool TryReturnToTitle(out string errorMessage);

        bool TryQuit(out string errorMessage);

        bool TrySetPaused(bool paused, out string errorMessage);
    }

    public readonly struct ObjectivePresentation
    {
        public ObjectivePresentation(string title, string waypointId, bool isTutorialHint)
        {
            Title = title ?? string.Empty;
            WaypointId = waypointId ?? string.Empty;
            IsTutorialHint = isTutorialHint;
        }

        public string Title { get; }

        public string WaypointId { get; }

        public bool IsTutorialHint { get; }
    }

    public interface IObjectivePresentationProvider
    {
        bool TryGetPresentation(string objectiveId, out ObjectivePresentation presentation);
    }

    public readonly struct RareGemPresentation
    {
        public RareGemPresentation(string rareGemId, string displayName, string benefitText, string flavorText, Color32 accentColor)
        {
            RareGemId = rareGemId ?? string.Empty;
            DisplayName = displayName ?? string.Empty;
            BenefitText = benefitText ?? string.Empty;
            FlavorText = flavorText ?? string.Empty;
            AccentColor = accentColor;
        }

        public string RareGemId { get; }

        public string DisplayName { get; }

        public string BenefitText { get; }

        public string FlavorText { get; }

        public Color32 AccentColor { get; }
    }

    /// <summary>
    /// Supplies authored rare-gem names, exact permanent-benefit copy, hints, and accents. Progression/data owns the
    /// values; UI must not invent bonuses that the simulation does not apply.
    /// </summary>
    public interface IRareGemPresentationProvider
    {
        bool TryGetPresentation(string rareGemId, out RareGemPresentation presentation);
    }

    /// <summary>
    /// Optional world-space wayfinding adapter. World/player lanes own actual transforms; UI only renders markers.
    /// </summary>
    public interface IWaypointPresentationSource
    {
        bool TryGetWaypoint(string waypointId, out Vector3 worldPosition, out string label);
    }

    /// <summary>
    /// World-generation adapter that maps implementation-independent ledger chunk coordinates to world positions.
    /// UI uses it only to place ephemeral extraction count text; it never infers spatial rules itself.
    /// </summary>
    public interface IGemChunkWorldPositionProvider
    {
        bool TryGetWorldPosition(StealEveryGem.Core.Contracts.GemChunkCoordinate coordinate, out Vector3 worldPosition);
    }
}
