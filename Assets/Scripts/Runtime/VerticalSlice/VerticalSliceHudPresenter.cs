#nullable enable

using System;
using System.Globalization;
using StealEveryGem.Core.Bootstrap;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Events;
using StealEveryGem.Core.Services;
using StealEveryGem.PlayableCore;
using PlayableChamberId = StealEveryGem.PlayableCore.ChamberId;
using PlayableToolId = StealEveryGem.PlayableCore.ToolId;

namespace StealEveryGem.VerticalSlice
{
    public readonly struct VerticalSliceHudContext
    {
        public VerticalSliceHudContext(
            bool nearFence,
            bool nearMarket,
            bool digTargetValid,
            float currentTimeSeconds,
            bool nearFacets = false,
            bool nearHatch = false)
        {
            NearFence = nearFence;
            NearMarket = nearMarket;
            NearFacets = nearFacets;
            NearHatch = nearHatch;
            DigTargetValid = digTargetValid;
            CurrentTimeSeconds = currentTimeSeconds;
        }

        public bool NearFence { get; }

        public bool NearMarket { get; }

        public bool NearFacets { get; }

        public bool NearHatch { get; }

        public bool DigTargetValid { get; }

        public float CurrentTimeSeconds { get; }
    }

    public sealed class VerticalSliceHudState
    {
        public string HeaderText { get; set; } = "STEAL EVERY GEM";
        public string WalletText { get; set; } = string.Empty;
        public string BagText { get; set; } = string.Empty;
        public float BagFillRatio { get; set; }
        public bool IsBagFull { get; set; }
        public string VaultText { get; set; } = string.Empty;
        public string CaratsText { get; set; } = string.Empty;
        public string ToolText { get; set; } = string.Empty;
        public string ControlsHintText { get; set; } =
            "ESC Menu · E Use · R Bag · Q/] Tool · F5/F9 Save";
        public string PromptText { get; set; } = string.Empty;
        public bool CrosshairTargetValid { get; set; }
        public string StatusMessage { get; set; } = string.Empty;
        public bool HasActiveStatus { get; set; }
    }

    /// <summary>
    /// Presentation-only HUD state service. Reads authoritative GameSimulation state and subscribes
    /// to IEventBus notifications to produce deterministic UI view models without mutating simulation.
    /// </summary>
    public sealed class VerticalSliceHudPresenter : IInitializableService, IShutdownService
    {
        private EventSubscription _bagFilledSub;
        private EventSubscription _hatchOpenedSub;
        private string _statusMessage = string.Empty;
        private float _statusExpiresAt = -1f;
        private float _lastObservedTimeSeconds;

        public string CurrentStatusMessage => _statusMessage;

        public float StatusExpiresAt => _statusExpiresAt;

        public void Initialize(GameRuntimeContext context)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            Unsubscribe();
            _bagFilledSub = context.Events.Subscribe<BagFilledEvent>(HandleBagFilled);
            _hatchOpenedSub = context.Events.Subscribe<HatchOpenedEvent>(HandleHatchOpened);
        }

        public void Shutdown()
        {
            Unsubscribe();
        }

        public void ShowStatus(string message, float durationSeconds, float currentTimeSeconds)
        {
            _lastObservedTimeSeconds = currentTimeSeconds;
            _statusMessage = message ?? string.Empty;
            _statusExpiresAt = currentTimeSeconds + Math.Max(0f, durationSeconds);
        }

        public void ClearStatus()
        {
            _statusMessage = string.Empty;
            _statusExpiresAt = -1f;
        }

        public VerticalSliceHudState BuildState(GameSimulation simulation, in VerticalSliceHudContext context)
        {
            if (simulation == null)
            {
                throw new ArgumentNullException(nameof(simulation));
            }

            _lastObservedTimeSeconds = context.CurrentTimeSeconds;

            ChamberDefinition chamber = GemCatalog.GetChamber(simulation.CurrentChamber);
            ulong remaining = simulation.Vault.Remaining(simulation.CurrentChamber);
            ulong excavated = chamber.TotalGems - remaining;

            ToolDefinition tool = EconomyCatalog.GetTool(simulation.Economy.EquippedTool);
            string toolMode = FormatToolMode(simulation, tool);
            string prompt = BuildPrompt(simulation, tool, context);

            float bagFill = (float)((double)simulation.Economy.BagTotal / Math.Max(1UL, simulation.Economy.BagCapacity));
            if (bagFill < 0f)
            {
                bagFill = 0f;
            }
            else if (bagFill > 1f)
            {
                bagFill = 1f;
            }

            bool hasActiveStatus = !string.IsNullOrEmpty(_statusMessage) && context.CurrentTimeSeconds <= _statusExpiresAt;
            string chamberLabel = FormatChamberShortLabel(simulation.CurrentChamber);

            return new VerticalSliceHudState
            {
                HeaderText = $"STEAL EVERY GEM  ·  {chamber.DisplayName.ToUpperInvariant()}",
                WalletText = $"MONEY   {FormatMoney(simulation.Economy.WalletCents)}",
                BagText = $"BAG     {FormatCount(simulation.Economy.BagTotal)} / {FormatCount(simulation.Economy.BagCapacity)}",
                BagFillRatio = bagFill,
                IsBagFull = simulation.Economy.IsBagFull,
                VaultText = $"{chamberLabel}   {FormatCount(remaining)} LEFT  ({FormatCount(excavated)} TAKEN)",
                CaratsText = $"CARATS  {FormatCount(simulation.CaratBalance)}  ·  NEXT IN {FormatCount(simulation.GemsUntilNextCarat)}",
                ToolText = $"TOOL    {tool.DisplayName.ToUpperInvariant()}  ·  {toolMode}",
                PromptText = prompt,
                CrosshairTargetValid = context.DigTargetValid,
                StatusMessage = hasActiveStatus ? _statusMessage : string.Empty,
                HasActiveStatus = hasActiveStatus
            };
        }

        public static int FindNextUnownedToolIndex(GameSimulation simulation)
        {
            for (int i = 1; i < EconomyCatalog.ToolCount; i++)
            {
                if (!simulation.Economy.OwnsTool((PlayableToolId)i))
                {
                    return i;
                }
            }

            return -1;
        }

        public static string FormatCount(ulong value)
        {
            return value.ToString("N0", CultureInfo.InvariantCulture);
        }

        public static string FormatMoney(long cents)
        {
            decimal dollars = cents / 100m;
            decimal absolute = Math.Abs(dollars);
            if (absolute >= 1_000_000_000m)
            {
                return "$" + (dollars / 1_000_000_000m).ToString("0.##", CultureInfo.InvariantCulture) + "B";
            }

            if (absolute >= 1_000_000m)
            {
                return "$" + (dollars / 1_000_000m).ToString("0.##", CultureInfo.InvariantCulture) + "M";
            }

            if (absolute >= 10_000m)
            {
                return "$" + (dollars / 1_000m).ToString("0.#", CultureInfo.InvariantCulture) + "K";
            }

            return "$" + dollars.ToString("0.00", CultureInfo.InvariantCulture);
        }

        private static string FormatChamberShortLabel(PlayableChamberId chamberId)
        {
            return chamberId switch
            {
                PlayableChamberId.Vault => "VAULT",
                PlayableChamberId.Strongroom => "STRONGROOM",
                PlayableChamberId.Hoard => "HOARD",
                _ => chamberId.ToString().ToUpperInvariant()
            };
        }

        private static string FormatToolMode(GameSimulation simulation, ToolDefinition tool)
        {
            decimal toolOutput = simulation.GetToolOutputMicroGems(tool.Id) / (decimal)GameSimulation.MicroGemsPerGem;
            string outputText = toolOutput.ToString("#,0.##", CultureInfo.InvariantCulture);
            if (tool.UseMode == ToolUseMode.Click)
            {
                float cooldownSeconds = simulation.MicrosecondsUntilNextBurstUse / (float)GameSimulation.MicrosecondsPerSecond;
                return cooldownSeconds > 0.01f
                    ? $"CLICK {outputText}/USE · {cooldownSeconds.ToString("0.0", CultureInfo.InvariantCulture)}s"
                    : $"CLICK {outputText}/USE · READY";
            }

            return $"HOLD {outputText}/S";
        }

        private static string BuildPrompt(GameSimulation simulation, ToolDefinition equippedTool, in VerticalSliceHudContext context)
        {
            if (context.NearFence)
            {
                return simulation.Economy.BagTotal > 0
                    ? $"E — FENCE {FormatCount(simulation.Economy.BagTotal)} GEMS"
                    : "FENCE MACHINE — BRING GEMS";
            }

            if (context.NearMarket)
            {
                string toolText = "ALL TOOLS OWNED";
                int nextToolIndex = FindNextUnownedToolIndex(simulation);
                if (nextToolIndex >= 0)
                {
                    ToolDefinition nextTool = EconomyCatalog.GetTool((PlayableToolId)nextToolIndex);
                    toolText = simulation.CurrentChamber < nextTool.UnlockChamber
                        ? $"{nextTool.DisplayName.ToUpperInvariant()} UNLOCKS IN {GemCatalog.GetChamber(nextTool.UnlockChamber).DisplayName.ToUpperInvariant()}"
                        : $"E BUY {nextTool.DisplayName.ToUpperInvariant()} {FormatMoney(nextTool.PriceCents)}";
                }

                string bagText = "MAX BAG";
                int nextBagIndex = simulation.Economy.BagIndex + 1;
                if (nextBagIndex < EconomyCatalog.BagCount)
                {
                    BagDefinition nextBag = EconomyCatalog.GetBag(nextBagIndex);
                    bagText = $"R BUY {nextBag.DisplayName.ToUpperInvariant()} {FormatMoney(nextBag.PriceCents)}";
                }

                return toolText + "\n" + bagText;
            }

            if (context.NearFacets)
            {
                return $"E — OPEN FACETS BOARD ({FormatCount(simulation.CaratBalance)} CARATS)";
            }

            if (context.NearHatch)
            {
                if (simulation.CurrentChamber == PlayableChamberId.Hoard)
                {
                    return "THE FINAL HOARD — FENCE EVERY GEM";
                }

                if (simulation.IsHatchOpen(simulation.CurrentChamber))
                {
                    ChamberDefinition nextChamber = GemCatalog.GetChamber((PlayableChamberId)((int)simulation.CurrentChamber + 1));
                    return $"E — USE ROPE: DESCEND INTO {nextChamber.DisplayName.ToUpperInvariant()}";
                }

                return $"DESCENT ROPE — HATCH SEALED, {FormatCount(UnfencedGemsInCurrentChamber(simulation))} GEMS REMAIN";
            }

            if (simulation.Economy.IsBagFull)
            {
                return "BAG FULL — GO TO THE GREEN FENCE MACHINE";
            }

            if (context.DigTargetValid)
            {
                return equippedTool.UseMode == ToolUseMode.Click
                    ? "CLICK LMB — STEAL GEMS"
                    : "HOLD LMB — STEAL GEMS";
            }

            return "AIM INTO THE GEM PIT";
        }

        public static ulong UnfencedGemsInCurrentChamber(GameSimulation simulation)
        {
            ChamberDefinition chamber = GemCatalog.GetChamber(simulation.CurrentChamber);
            ulong fenced = simulation.Economy.FencedTotalForChamber(simulation.CurrentChamber);
            return fenced >= chamber.TotalGems ? 0UL : chamber.TotalGems - fenced;
        }

        public static bool IsHeistComplete(GameSimulation simulation)
        {
            return simulation.Economy.IsChamberFenced(PlayableChamberId.Vault)
                && simulation.Economy.IsChamberFenced(PlayableChamberId.Strongroom)
                && simulation.Economy.IsChamberFenced(PlayableChamberId.Hoard);
        }

        private void HandleBagFilled(BagFilledEvent _)
        {
            ShowStatus("Bag full — fence it at the green machine.", 3.5f, _lastObservedTimeSeconds);
        }

        private void HandleHatchOpened(HatchOpenedEvent hatchEvent)
        {
            if (hatchEvent.Chamber == StealEveryGem.Data.ChamberId.Hoard)
            {
                ShowStatus("EVERY GEM IS FENCED — the heist is complete.", 8f, _lastObservedTimeSeconds);
                return;
            }

            PlayableChamberId playableChamber = hatchEvent.Chamber == StealEveryGem.Data.ChamberId.Strongroom
                ? PlayableChamberId.Strongroom
                : PlayableChamberId.Vault;
            string chamberName = GemCatalog.GetChamber(playableChamber).DisplayName.ToUpperInvariant();
            ShowStatus($"{chamberName} IS CLEAN — hatch unlocked.", 6f, _lastObservedTimeSeconds);
        }

        private void Unsubscribe()
        {
            _bagFilledSub.Dispose();
            _hatchOpenedSub.Dispose();
        }
    }
}
