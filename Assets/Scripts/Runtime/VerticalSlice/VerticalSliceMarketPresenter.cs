#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using StealEveryGem.PlayableCore;

namespace StealEveryGem.VerticalSlice
{
    public enum BlackMarketCategory
    {
        Tools = 0,
        Bags = 1,
    }

    public enum BlackMarketOfferState
    {
        Owned = 0,
        Affordable = 1,
        TooExpensive = 2,
        LockedPrerequisite = 3,
        LockedChamber = 4,
    }

    public sealed class BlackMarketOfferViewModel
    {
        public BlackMarketOfferViewModel(
            string id,
            BlackMarketCategory category,
            int catalogIndex,
            ToolId? toolId,
            string displayName,
            string effectSummary,
            long priceCents,
            string priceText,
            BlackMarketOfferState state,
            string stateLabel)
        {
            Id = id;
            Category = category;
            CatalogIndex = catalogIndex;
            ToolId = toolId;
            DisplayName = displayName;
            EffectSummary = effectSummary;
            PriceCents = priceCents;
            PriceText = priceText;
            State = state;
            StateLabel = stateLabel;
        }

        public string Id { get; }
        public BlackMarketCategory Category { get; }
        public int CatalogIndex { get; }
        public ToolId? ToolId { get; }
        public string DisplayName { get; }
        public string EffectSummary { get; }
        public long PriceCents { get; }
        public string PriceText { get; }
        public BlackMarketOfferState State { get; }
        public string StateLabel { get; }

        public bool CanPurchase => State == BlackMarketOfferState.Affordable;
    }

    public sealed class BlackMarketViewModel
    {
        public BlackMarketViewModel(
            long walletCents,
            string walletText,
            string currentChamberName,
            string activeToolName,
            string currentBagName,
            string currentBagCapacityText,
            IReadOnlyList<BlackMarketOfferViewModel> tools,
            IReadOnlyList<BlackMarketOfferViewModel> bags,
            int nextUnownedToolIndex,
            int nextUnownedBagIndex)
        {
            WalletCents = walletCents;
            WalletText = walletText;
            CurrentChamberName = currentChamberName;
            ActiveToolName = activeToolName;
            CurrentBagName = currentBagName;
            CurrentBagCapacityText = currentBagCapacityText;
            Tools = tools;
            Bags = bags;
            NextUnownedToolIndex = nextUnownedToolIndex;
            NextUnownedBagIndex = nextUnownedBagIndex;
        }

        public long WalletCents { get; }
        public string WalletText { get; }
        public string CurrentChamberName { get; }
        public string ActiveToolName { get; }
        public string CurrentBagName { get; }
        public string CurrentBagCapacityText { get; }
        public IReadOnlyList<BlackMarketOfferViewModel> Tools { get; }
        public IReadOnlyList<BlackMarketOfferViewModel> Bags { get; }
        public int NextUnownedToolIndex { get; }
        public int NextUnownedBagIndex { get; }

        public IReadOnlyList<BlackMarketOfferViewModel> GetOffers(BlackMarketCategory category)
        {
            return category == BlackMarketCategory.Tools ? Tools : Bags;
        }
    }

    public sealed class FenceLedgerLineViewModel
    {
        public FenceLedgerLineViewModel(
            GemTypeId gemType,
            string gemName,
            ulong count,
            string countText,
            long unitPriceCents,
            string unitPriceText,
            long subtotalCents,
            string subtotalText)
        {
            GemType = gemType;
            GemName = gemName;
            Count = count;
            CountText = countText;
            UnitPriceCents = unitPriceCents;
            UnitPriceText = unitPriceText;
            SubtotalCents = subtotalCents;
            SubtotalText = subtotalText;
        }

        public GemTypeId GemType { get; }
        public string GemName { get; }
        public ulong Count { get; }
        public string CountText { get; }
        public long UnitPriceCents { get; }
        public string UnitPriceText { get; }
        public long SubtotalCents { get; }
        public string SubtotalText { get; }
    }

    public sealed class FenceLedgerReceiptViewModel
    {
        public FenceLedgerReceiptViewModel(
            IReadOnlyList<FenceLedgerLineViewModel> lines,
            ulong totalGems,
            string totalGemsText,
            long totalCents,
            string totalMoneyText,
            long walletAfterCents,
            string walletAfterText,
            float expiresAtTime)
        {
            Lines = lines;
            TotalGems = totalGems;
            TotalGemsText = totalGemsText;
            TotalCents = totalCents;
            TotalMoneyText = totalMoneyText;
            WalletAfterCents = walletAfterCents;
            WalletAfterText = walletAfterText;
            ExpiresAtTime = expiresAtTime;
        }

        public IReadOnlyList<FenceLedgerLineViewModel> Lines { get; }
        public ulong TotalGems { get; }
        public string TotalGemsText { get; }
        public long TotalCents { get; }
        public string TotalMoneyText { get; }
        public long WalletAfterCents { get; }
        public string WalletAfterText { get; }
        public float ExpiresAtTime { get; }

        public bool HasLines => Lines.Count > 0;
    }

    /// <summary>
    /// Pure managed state machine for Black Market overlay navigation, category selection, and open/close lifecycle.
    /// </summary>
    public sealed class VerticalSliceBlackMarketState
    {
        public bool IsOpen { get; private set; }
        public BlackMarketCategory ActiveCategory { get; private set; } = BlackMarketCategory.Tools;
        public int SelectedToolIndex { get; private set; }
        public int SelectedBagIndex { get; private set; }

        public int SelectedIndex => ActiveCategory == BlackMarketCategory.Tools ? SelectedToolIndex : SelectedBagIndex;

        public void Open(GameSimulation simulation)
        {
            if (simulation == null)
            {
                throw new ArgumentNullException(nameof(simulation));
            }

            IsOpen = true;
            int nextTool = VerticalSliceHudPresenter.FindNextUnownedToolIndex(simulation);
            int nextBag = simulation.Economy.BagIndex + 1;
            bool hasNextBag = nextBag < EconomyCatalog.BagCount;

            if (nextTool >= 0)
            {
                ActiveCategory = BlackMarketCategory.Tools;
                SelectedToolIndex = nextTool;
            }
            else if (hasNextBag)
            {
                ActiveCategory = BlackMarketCategory.Bags;
                SelectedToolIndex = EconomyCatalog.ToolCount - 1;
            }
            else
            {
                ActiveCategory = BlackMarketCategory.Tools;
                SelectedToolIndex = EconomyCatalog.ToolCount - 1;
            }

            SelectedBagIndex = hasNextBag ? nextBag : EconomyCatalog.BagCount - 1;
        }

        public void Close()
        {
            IsOpen = false;
        }

        public void SetCategory(BlackMarketCategory category)
        {
            ActiveCategory = category;
        }

        public void ToggleCategory()
        {
            ActiveCategory = ActiveCategory == BlackMarketCategory.Tools
                ? BlackMarketCategory.Bags
                : BlackMarketCategory.Tools;
        }

        public void MoveSelection(int delta, int itemCount)
        {
            if (itemCount <= 0)
            {
                return;
            }

            int next = Math.Clamp(SelectedIndex + delta, 0, itemCount - 1);
            SetSelectedIndex(next, itemCount);
        }

        public void SetSelectedIndex(int index, int itemCount)
        {
            if (itemCount <= 0)
            {
                return;
            }

            int clamped = Math.Clamp(index, 0, itemCount - 1);
            if (ActiveCategory == BlackMarketCategory.Tools)
            {
                SelectedToolIndex = clamped;
            }
            else
            {
                SelectedBagIndex = clamped;
            }
        }
    }

    /// <summary>
    /// Presentation-only view-model builder for the Black Market catalog and Fencing Ledger receipts.
    /// Reads authoritative GameSimulation/EconomyCatalog state without mutating simulation.
    /// </summary>
    public static class VerticalSliceMarketPresenter
    {
        public static BlackMarketViewModel BuildMarket(GameSimulation simulation)
        {
            if (simulation == null)
            {
                throw new ArgumentNullException(nameof(simulation));
            }

            PlayerEconomy economy = simulation.Economy;
            ChamberDefinition chamber = GemCatalog.GetChamber(simulation.CurrentChamber);
            ToolDefinition activeTool = EconomyCatalog.GetTool(economy.EquippedTool);
            BagDefinition currentBag = EconomyCatalog.GetBag(economy.BagIndex);

            var tools = new List<BlackMarketOfferViewModel>(EconomyCatalog.ToolCount);
            int nextUnownedTool = -1;
            for (int i = 0; i < EconomyCatalog.ToolCount; i++)
            {
                var toolId = (ToolId)i;
                ToolDefinition definition = EconomyCatalog.GetTool(toolId);
                bool owned = economy.OwnsTool(toolId);
                if (!owned && nextUnownedTool < 0)
                {
                    nextUnownedTool = i;
                }

                BlackMarketOfferState state;
                string stateLabel;
                if (owned)
                {
                    state = BlackMarketOfferState.Owned;
                    stateLabel = economy.EquippedTool == toolId ? "EQUIPPED" : "OWNED";
                }
                else if (economy.ReachedChamber < definition.UnlockChamber)
                {
                    state = BlackMarketOfferState.LockedChamber;
                    stateLabel = $"LOCKED ({GemCatalog.GetChamber(definition.UnlockChamber).DisplayName.ToUpperInvariant()})";
                }
                else if (i > 1 && !economy.OwnsTool((ToolId)(i - 1)))
                {
                    state = BlackMarketOfferState.LockedPrerequisite;
                    ToolDefinition prereq = EconomyCatalog.GetTool((ToolId)(i - 1));
                    stateLabel = $"REQUIRES {prereq.DisplayName.ToUpperInvariant()}";
                }
                else if (economy.CanPurchaseTool(toolId))
                {
                    state = BlackMarketOfferState.Affordable;
                    stateLabel = "BUY";
                }
                else
                {
                    state = BlackMarketOfferState.TooExpensive;
                    stateLabel = $"NEED {VerticalSliceHudPresenter.FormatMoney(definition.PriceCents)}";
                }

                string effect = FormatToolEffect(simulation, definition);
                string priceText = definition.PriceCents <= 0L
                    ? "STARTER"
                    : VerticalSliceHudPresenter.FormatMoney(definition.PriceCents);

                tools.Add(new BlackMarketOfferViewModel(
                    "tool:" + toolId,
                    BlackMarketCategory.Tools,
                    i,
                    toolId,
                    definition.DisplayName,
                    effect,
                    definition.PriceCents,
                    priceText,
                    state,
                    stateLabel));
            }

            var bags = new List<BlackMarketOfferViewModel>(EconomyCatalog.BagCount);
            int nextUnownedBag = economy.BagIndex + 1 < EconomyCatalog.BagCount ? economy.BagIndex + 1 : -1;
            int bagBasisPoints = economy.GetBagCapacityBasisPoints();
            for (int i = 0; i < EconomyCatalog.BagCount; i++)
            {
                BagDefinition definition = EconomyCatalog.GetBag(i);
                ulong effectiveCapacity = ScaleCapacity(definition.Capacity, bagBasisPoints);
                bool owned = i <= economy.BagIndex;

                BlackMarketOfferState state;
                string stateLabel;
                if (owned)
                {
                    state = BlackMarketOfferState.Owned;
                    stateLabel = i == economy.BagIndex ? "EQUIPPED" : "OWNED";
                }
                else if (i > economy.BagIndex + 1)
                {
                    state = BlackMarketOfferState.LockedPrerequisite;
                    BagDefinition prereq = EconomyCatalog.GetBag(i - 1);
                    stateLabel = $"REQUIRES {prereq.DisplayName.ToUpperInvariant()}";
                }
                else if (economy.CanPurchaseNextBag())
                {
                    state = BlackMarketOfferState.Affordable;
                    stateLabel = "BUY";
                }
                else
                {
                    state = BlackMarketOfferState.TooExpensive;
                    stateLabel = $"NEED {VerticalSliceHudPresenter.FormatMoney(definition.PriceCents)}";
                }

                string effect;
                if (i == 0)
                {
                    effect = $"{VerticalSliceHudPresenter.FormatCount(effectiveCapacity)} gem capacity";
                }
                else
                {
                    ulong prevCap = ScaleCapacity(EconomyCatalog.GetBag(i - 1).Capacity, bagBasisPoints);
                    ulong delta = effectiveCapacity > prevCap ? effectiveCapacity - prevCap : 0UL;
                    effect = $"{VerticalSliceHudPresenter.FormatCount(effectiveCapacity)} capacity (+{VerticalSliceHudPresenter.FormatCount(delta)})";
                }

                string priceText = definition.PriceCents <= 0L
                    ? "STARTER"
                    : VerticalSliceHudPresenter.FormatMoney(definition.PriceCents);

                bags.Add(new BlackMarketOfferViewModel(
                    "bag:" + i,
                    BlackMarketCategory.Bags,
                    i,
                    null,
                    definition.DisplayName,
                    effect,
                    definition.PriceCents,
                    priceText,
                    state,
                    stateLabel));
            }

            return new BlackMarketViewModel(
                economy.WalletCents,
                VerticalSliceHudPresenter.FormatMoney(economy.WalletCents),
                chamber.DisplayName,
                activeTool.DisplayName,
                currentBag.DisplayName,
                VerticalSliceHudPresenter.FormatCount(economy.BagCapacity),
                tools,
                bags,
                nextUnownedTool,
                nextUnownedBag);
        }

        public static FenceLedgerReceiptViewModel BuildFenceReceipt(
            SaleReceipt receipt,
            long walletAfterCents,
            float expiresAtTime)
        {
            if (receipt == null)
            {
                throw new ArgumentNullException(nameof(receipt));
            }

            var lines = new List<FenceLedgerLineViewModel>(receipt.Lines.Count);
            ulong totalGems = 0UL;
            for (int i = 0; i < receipt.Lines.Count; i++)
            {
                SaleLine line = receipt.Lines[i];
                if (line.Count == 0UL)
                {
                    continue;
                }

                totalGems = checked(totalGems + line.Count);
                GemDefinition gem = GemCatalog.Get(line.Type);
                lines.Add(new FenceLedgerLineViewModel(
                    line.Type,
                    gem.DisplayName,
                    line.Count,
                    VerticalSliceHudPresenter.FormatCount(line.Count),
                    line.UnitPriceCents,
                    FormatExactMoney(line.UnitPriceCents),
                    line.SubtotalCents,
                    FormatExactMoney(line.SubtotalCents)));
            }

            return new FenceLedgerReceiptViewModel(
                lines,
                totalGems,
                VerticalSliceHudPresenter.FormatCount(totalGems),
                receipt.TotalCents,
                FormatExactMoney(receipt.TotalCents),
                walletAfterCents,
                FormatExactMoney(walletAfterCents),
                expiresAtTime);
        }

        public static string FormatExactMoney(long cents)
        {
            bool negative = cents < 0L;
            decimal dollars = Math.Abs((decimal)cents) / 100m;
            string formatted = dollars.ToString("N2", CultureInfo.InvariantCulture);
            return negative ? "-$" + formatted : "$" + formatted;
        }

        private static string FormatToolEffect(GameSimulation simulation, ToolDefinition definition)
        {
            long outputMicroGems = simulation.GetToolOutputMicroGems(definition.Id);
            decimal outputGems = outputMicroGems / (decimal)GameSimulation.MicroGemsPerGem;
            string outputText = outputGems >= 10m
                ? outputGems.ToString("N0", CultureInfo.InvariantCulture)
                : outputGems.ToString("0.##", CultureInfo.InvariantCulture);

            if (definition.UseMode == ToolUseMode.Click)
            {
                double recharge = simulation.GetToolRechargeMicroseconds(definition.Id) / (double)GameSimulation.MicrosecondsPerSecond;
                string rechargeText = recharge.ToString("0.##", CultureInfo.InvariantCulture);
                return $"CLICK  ·  {outputText} gems/burst  ·  {rechargeText}s recharge";
            }

            return $"HOLD  ·  {outputText} gems/s continuous";
        }

        private static ulong ScaleCapacity(ulong baseCapacity, int basisPoints)
        {
            return (ulong)(((decimal)baseCapacity * basisPoints) / 10_000m);
        }
    }
}
