#nullable enable

using System.Globalization;
using System.Threading;
using NUnit.Framework;
using StealEveryGem.PlayableCore;
using StealEveryGem.VerticalSlice;

namespace StealEveryGem.Tests.VerticalSlice
{
    public sealed class VerticalSliceMarketAndLedgerTests
    {
        [Test]
        public void BuildMarket_MapsAllCatalogToolsAndBags_WithAccurateSequentialStates()
        {
            var sim = new GameSimulation();
            BlackMarketViewModel initial = VerticalSliceMarketPresenter.BuildMarket(sim);

            Assert.That(initial.Tools.Count, Is.EqualTo(EconomyCatalog.ToolCount));
            Assert.That(initial.Bags.Count, Is.EqualTo(EconomyCatalog.BagCount));
            Assert.That(initial.NextUnownedToolIndex, Is.EqualTo((int)ToolId.Bucket));
            Assert.That(initial.NextUnownedBagIndex, Is.EqualTo(1));

            // BareHands owned/equipped; Bucket too expensive; Suitcase prerequisite-locked; NetLauncher chamber-locked.
            Assert.That(initial.Tools[(int)ToolId.BareHands].State, Is.EqualTo(BlackMarketOfferState.Owned));
            Assert.That(initial.Tools[(int)ToolId.BareHands].CanPurchase, Is.False);
            Assert.That(initial.Tools[(int)ToolId.Bucket].State, Is.EqualTo(BlackMarketOfferState.TooExpensive));
            Assert.That(initial.Tools[(int)ToolId.Suitcase].State, Is.EqualTo(BlackMarketOfferState.LockedPrerequisite));
            Assert.That(initial.Tools[(int)ToolId.NetLauncher].State, Is.EqualTo(BlackMarketOfferState.LockedChamber));
            Assert.That(initial.Tools[(int)ToolId.LaserPointer].State, Is.EqualTo(BlackMarketOfferState.LockedChamber));

            // Bags: index 0 owned, index 1 too expensive, index 2 prerequisite-locked.
            Assert.That(initial.Bags[0].State, Is.EqualTo(BlackMarketOfferState.Owned));
            Assert.That(initial.Bags[1].State, Is.EqualTo(BlackMarketOfferState.TooExpensive));
            Assert.That(initial.Bags[2].State, Is.EqualTo(BlackMarketOfferState.LockedPrerequisite));
        }

        [Test]
        public void BuildMarket_TransitionsToAffordableAndOwned_ThroughAuthoritativeEconomy()
        {
            var sim = new GameSimulation();

            // Extract and fence enough gems to afford Pouch ($1,500) and Bucket ($4,200).
            while (sim.Economy.WalletCents < EconomyCatalog.GetTool(ToolId.Bucket).PriceCents + EconomyCatalog.GetBag(1).PriceCents)
            {
                sim.ExtractBurst();
                sim.Tick(1_000_000);
                if (sim.Economy.IsBagFull)
                {
                    sim.FenceBag();
                }
            }

            BlackMarketViewModel beforeBuy = VerticalSliceMarketPresenter.BuildMarket(sim);
            Assert.That(beforeBuy.Tools[(int)ToolId.Bucket].State, Is.EqualTo(BlackMarketOfferState.Affordable));
            Assert.That(beforeBuy.Tools[(int)ToolId.Bucket].CanPurchase, Is.True);
            Assert.That(beforeBuy.Bags[1].State, Is.EqualTo(BlackMarketOfferState.Affordable));
            Assert.That(beforeBuy.Bags[1].CanPurchase, Is.True);

            Assert.That(sim.Economy.TryPurchaseTool(ToolId.Bucket), Is.True);
            Assert.That(sim.Economy.TryPurchaseNextBag(), Is.True);

            BlackMarketViewModel afterBuy = VerticalSliceMarketPresenter.BuildMarket(sim);
            Assert.That(afterBuy.Tools[(int)ToolId.Bucket].State, Is.EqualTo(BlackMarketOfferState.Owned));
            Assert.That(afterBuy.Tools[(int)ToolId.Bucket].StateLabel, Is.EqualTo("EQUIPPED"));
            Assert.That(afterBuy.NextUnownedToolIndex, Is.EqualTo((int)ToolId.Suitcase));
            Assert.That(afterBuy.Bags[1].State, Is.EqualTo(BlackMarketOfferState.Owned));
            Assert.That(afterBuy.Bags[1].StateLabel, Is.EqualTo("EQUIPPED"));
            Assert.That(afterBuy.NextUnownedBagIndex, Is.EqualTo(2));
        }

        [Test]
        public void BuildFenceReceipt_FormatsActualSaleReceiptLines_WithInvariantCulture()
        {
            CultureInfo previous = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = new CultureInfo("de-DE");
                var sim = new GameSimulation();
                for (int i = 0; i < 10; i++)
                {
                    sim.ExtractBurst();
                    sim.Tick(1_000_000);
                }

                SaleReceipt receipt = sim.FenceBag();
                FenceLedgerReceiptViewModel vm = VerticalSliceMarketPresenter.BuildFenceReceipt(
                    receipt,
                    sim.Economy.WalletCents,
                    expiresAtTime: 10f);

                Assert.That(vm.HasLines, Is.True);
                Assert.That(vm.TotalGems, Is.GreaterThan(0UL));
                Assert.That(vm.TotalCents, Is.EqualTo(receipt.TotalCents));
                Assert.That(vm.TotalMoneyText, Does.StartWith("$"));
                Assert.That(vm.TotalMoneyText, Does.Not.Contain(",00"));
                Assert.That(VerticalSliceMarketPresenter.FormatExactMoney(123_450L), Is.EqualTo("$1,234.50"));

                ulong summed = 0UL;
                long summedCents = 0L;
                foreach (FenceLedgerLineViewModel line in vm.Lines)
                {
                    summed += line.Count;
                    summedCents += line.SubtotalCents;
                    Assert.That(line.GemName, Is.Not.Empty);
                    Assert.That(line.UnitPriceText, Does.StartWith("$"));
                    Assert.That(line.SubtotalText, Does.StartWith("$"));
                }

                Assert.That(summed, Is.EqualTo(vm.TotalGems));
                Assert.That(summedCents, Is.EqualTo(vm.TotalCents));

                // Market formatting also stays invariant under de-DE.
                BlackMarketViewModel market = VerticalSliceMarketPresenter.BuildMarket(sim);
                Assert.That(market.Tools[(int)ToolId.CargoNet].EffectSummary, Does.Contain("3,500"));
                Assert.That(market.Tools[(int)ToolId.CargoNet].EffectSummary, Does.Not.Contain("3.500"));
                Assert.That(market.Bags[5].EffectSummary, Does.Contain("1,000"));
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = previous;
            }
        }

        [Test]
        public void BlackMarketState_OpenCloseAndToolBridgeGating_PreventInputLeakage()
        {
            var sim = new GameSimulation();
            var marketState = new VerticalSliceBlackMarketState();
            Assert.That(marketState.IsOpen, Is.False);

            using var composition = new VerticalSliceRuntimeComposition(sim, includeFoundationCatalogs: false);
            using var bridge = new VerticalSliceToolUseBridge(
                composition.Toolbelt,
                isInputAllowed: () => !marketState.IsOpen);

            // While closed, click extraction works.
            bridge.OnToolUsePulsed("hands");
            Assert.That(bridge.HasPendingClickBurst, Is.True);
            Assert.That(bridge.ConsumeClickBurst(), Is.True);

            // Opening market auto-focuses next unowned tool and blocks tool input.
            marketState.Open(sim);
            Assert.That(marketState.IsOpen, Is.True);
            Assert.That(marketState.ActiveCategory, Is.EqualTo(BlackMarketCategory.Tools));
            Assert.That(marketState.SelectedIndex, Is.EqualTo((int)ToolId.Bucket));

            bridge.OnToolUsePulsed("hands");
            Assert.That(bridge.HasPendingClickBurst, Is.False);

            // Category switching and selection bounds work deterministically.
            marketState.ToggleCategory();
            Assert.That(marketState.ActiveCategory, Is.EqualTo(BlackMarketCategory.Bags));
            Assert.That(marketState.SelectedIndex, Is.EqualTo(1));

            marketState.MoveSelection(100, EconomyCatalog.BagCount);
            Assert.That(marketState.SelectedIndex, Is.EqualTo(EconomyCatalog.BagCount - 1));
            marketState.MoveSelection(-100, EconomyCatalog.BagCount);
            Assert.That(marketState.SelectedIndex, Is.EqualTo(0));

            // Closing market cleanly re-enables tool input with no stale pending burst.
            marketState.Close();
            Assert.That(marketState.IsOpen, Is.False);
            Assert.That(bridge.HasPendingClickBurst, Is.False);

            bridge.OnToolUsePulsed("hands");
            Assert.That(bridge.HasPendingClickBurst, Is.True);
        }
    }
}
