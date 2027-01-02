#nullable enable

using System;
using StealEveryGem.Core.Bootstrap;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Events;
using StealEveryGem.Core.Services;
using StealEveryGem.PlayableCore;
using PlayableToolId = StealEveryGem.PlayableCore.ToolId;

namespace StealEveryGem.VerticalSlice
{
    public readonly struct VerticalSliceHudContext
    {
        public VerticalSliceHudContext(bool nearFence, bool nearMarket, bool digTargetValid, float currentTimeSeconds)
        {
            NearFence = nearFence;
            NearMarket = nearMarket;
            DigTargetValid = digTargetValid;
            CurrentTimeSeconds = currentTimeSeconds;
        }

        public bool NearFence { get; }

        public bool NearMarket { get; }

        public bool DigTargetValid { get; }

        public float CurrentTimeSeconds { get; }
    }

    public sealed class VerticalSliceHudState
    {
        public string HeaderText { get; set; } = "STEAL EVERY GEM  //  FIRST PLAYABLE";
        public string WalletText { get; set; } = string.Empty;
        public string BagText { get; set; } = string.Empty;
        public float BagFillRatio { get; set; }
        public bool IsBagFull { get; set; }
        public string VaultText { get; set; } = string.Empty;
        public string CaratsText { get; set; } = string.Empty;
        public string ToolText { get; set; } = string.Empty;
        public string ControlsHintText { get; set; } =
            "WASD move · mouse look · LMB use tool\nE interact · R buy bag · Q/] cycle tools · F5/F9 save/load";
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

            return new VerticalSliceHudState
            {
                WalletText = $"MONEY   {FormatMoney(simulation.Economy.WalletCents)}",
                BagText = $"BAG     {simulation.Economy.BagTotal:N0} / {simulation.Economy.BagCapacity:N0}",
                BagFillRatio = bagFill,
                IsBagFull = simulation.Economy.IsBagFull,
                VaultText = $"VAULT   {remaining:N0} LEFT   ({excavated:N0} TAKEN)",
                CaratsText = $"CARATS  {simulation.CaratBalance:N0}   NEXT IN {simulation.GemsUntilNextCarat:N0}",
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

        public static string FormatMoney(long cents)
        {
            decimal dollars = cents / 100m;
            decimal absolute = Math.Abs(dollars);
            if (absolute >= 1_000_000_000m)
            {
                return $"${dollars / 1_000_000_000m:0.##}B";
            }

            if (absolute >= 1_000_000m)
            {
                return $"${dollars / 1_000_000m:0.##}M";
            }

            if (absolute >= 10_000m)
            {
                return $"${dollars / 1_000m:0.#}K";
            }

            return $"${dollars:0.00}";
        }

        private static string FormatToolMode(GameSimulation simulation, ToolDefinition tool)
        {
            if (tool.UseMode == ToolUseMode.Click)
            {
                float cooldownSeconds = simulation.MicrosecondsUntilNextBurstUse / (float)GameSimulation.MicrosecondsPerSecond;
                return cooldownSeconds > 0.01f
                    ? $"CLICK {tool.BurstGemCount:N0}/USE · {cooldownSeconds:0.0}s"
                    : $"CLICK {tool.BurstGemCount:N0}/USE · READY";
            }

            return $"HOLD {tool.BaseRateMicroGemsPerSecond / GameSimulation.MicroGemsPerGem:N0}/S";
        }

        private static string BuildPrompt(GameSimulation simulation, ToolDefinition equippedTool, in VerticalSliceHudContext context)
        {
            if (context.NearFence)
            {
                return simulation.Economy.BagTotal > 0
                    ? $"E — FENCE {simulation.Economy.BagTotal:N0} GEMS"
                    : "FENCE MACHINE — BRING GEMS";
            }

            if (context.NearMarket)
            {
                string toolText = "ALL TOOLS OWNED";
                int nextToolIndex = FindNextUnownedToolIndex(simulation);
                if (nextToolIndex >= 0)
                {
                    ToolDefinition nextTool = EconomyCatalog.GetTool((PlayableToolId)nextToolIndex);
                    toolText = $"E BUY {nextTool.DisplayName.ToUpperInvariant()} {FormatMoney(nextTool.PriceCents)}";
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

        private void HandleBagFilled(BagFilledEvent _)
        {
            ShowStatus("Bag full — fence it at the green machine.", 3.5f, _lastObservedTimeSeconds);
        }

        private void HandleHatchOpened(HatchOpenedEvent _)
        {
            ShowStatus("THE VAULT IS CLEAN — hatch unlocked.", 6f, _lastObservedTimeSeconds);
        }

        private void Unsubscribe()
        {
            _bagFilledSub.Dispose();
            _hatchOpenedSub.Dispose();
        }
    }
}
