using System;
using System.Collections.Generic;

namespace StealEveryGem.Economy.SpikeEconomy
{
    public sealed class EconomySession
    {
        private readonly BlackMarketCatalog _catalog;
        private readonly HashSet<string> _ownedItemIds;
        private FenceMachine _fence;

        public EconomySession()
            : this(BlackMarketCatalog.CreateDefault(), GemPriceBook.CreateBase(), FenceMachine.DefaultBatchCapacity)
        {
        }

        public EconomySession(BlackMarketCatalog catalog, GemPriceBook priceBook, long fenceBatchCapacity)
        {
            if (catalog == null)
            {
                throw new ArgumentNullException(nameof(catalog));
            }

            if (priceBook == null)
            {
                throw new ArgumentNullException(nameof(priceBook));
            }

            _catalog = catalog;
            _ownedItemIds = new HashSet<string>(StringComparer.Ordinal);
            Wallet = new Wallet();
            HighestChamber = VaultChamber.Vault;
            _fence = new FenceMachine(priceBook, fenceBatchCapacity);

            MarketItemDefinition startingBag = _catalog.GetRequiredItem(SpikeEconomyTuning.StartingBagItemId);
            MarketItemDefinition hands = _catalog.GetRequiredItem(SpikeEconomyTuning.HandsToolId);
            _ownedItemIds.Add(startingBag.Id);
            _ownedItemIds.Add(hands.Id);
            CurrentBagItem = startingBag;
            Bag = new LootBag(startingBag.Bag.Capacity);
            ActiveTool = hands.Tool;
        }

        public BlackMarketCatalog Catalog => _catalog;
        public Wallet Wallet { get; private set; }
        public LootBag Bag { get; private set; }
        public MarketItemDefinition CurrentBagItem { get; private set; }
        public ToolDefinition ActiveTool { get; private set; }
        public VaultChamber HighestChamber { get; private set; }
        public long LifetimeGemsFenced => _fence.LifetimeGemsFenced;
        public Money LifetimeMoneyFenced => _fence.LifetimeMoneyFenced;
        public int PendingFenceBatchCount => _fence.PendingBatchCount;
        public long PendingFenceGemCount => _fence.PendingGemCount;

        public long DepositCollectedGems(GemType gemType, long count)
        {
            return Bag.Add(gemType, count);
        }

        public long DepositCollectedGems(IEnumerable<GemStack> stacks)
        {
            return Bag.AddMany(stacks);
        }

        public EconomyProgressionContext CreateProgressionContext()
        {
            return new EconomyProgressionContext(
                _ownedItemIds,
                LifetimeGemsFenced,
                LifetimeMoneyFenced,
                HighestChamber);
        }

        public string[] CreateSortedOwnedItemArray()
        {
            var items = new string[_ownedItemIds.Count];
            _ownedItemIds.CopyTo(items);
            Array.Sort(items, StringComparer.Ordinal);
            return items;
        }

        public MarketItemState EvaluateMarketItem(string itemId)
        {
            return _catalog.Evaluate(itemId, CreateProgressionContext(), Wallet.Balance);
        }

        public IReadOnlyList<MarketItemState> EvaluateCatalog()
        {
            EconomyProgressionContext context = CreateProgressionContext();
            var states = new List<MarketItemState>();
            foreach (MarketItemDefinition item in _catalog.Items)
            {
                states.Add(_catalog.Evaluate(item.Id, context, Wallet.Balance));
            }

            return states;
        }

        public MarketPurchaseResult TryPurchase(string itemId)
        {
            MarketItemState state = EvaluateMarketItem(itemId);
            if (!state.CanPurchase)
            {
                return new MarketPurchaseResult(state);
            }

            if (state.Item.Category == MarketCategory.Bag && state.Item.Bag.Capacity < Bag.TotalCount)
            {
                throw new InvalidOperationException("Cannot purchase a bag that cannot contain the current inventory.");
            }

            if (!Wallet.TrySpend(state.Item.Price))
            {
                var failedState = new MarketItemState(state.Item, MarketPurchaseStatus.CannotAfford, null, Wallet.Balance);
                return new MarketPurchaseResult(failedState);
            }

            _ownedItemIds.Add(state.Item.Id);
            if (state.Item.Category == MarketCategory.Tool)
            {
                ActiveTool = state.Item.Tool;
            }
            else if (state.Item.Category == MarketCategory.Bag)
            {
                ReplaceBag(state.Item);
            }

            var purchasedState = new MarketItemState(state.Item, MarketPurchaseStatus.Purchased, null, Wallet.Balance);
            return new MarketPurchaseResult(purchasedState);
        }

        public bool TryEquipTool(string toolItemId)
        {
            MarketItemDefinition item;
            if (!_catalog.TryGetItem(toolItemId, out item) || item.Category != MarketCategory.Tool)
            {
                return false;
            }

            if (!_ownedItemIds.Contains(item.Id))
            {
                return false;
            }

            ActiveTool = item.Tool;
            return true;
        }

        public void SetHighestChamber(VaultChamber chamber)
        {
            if (!Enum.IsDefined(typeof(VaultChamber), chamber))
            {
                throw new ArgumentOutOfRangeException(nameof(chamber), chamber, "Unknown vault chamber.");
            }

            if ((int)chamber < (int)HighestChamber)
            {
                throw new InvalidOperationException("Highest chamber progression cannot move backwards.");
            }

            HighestChamber = chamber;
        }

        public FenceIntake LoadBagIntoFence()
        {
            return _fence.LoadBag(Bag);
        }

        public IReadOnlyList<FenceSaleBatch> GetPendingFenceBatches()
        {
            return _fence.GetPendingBatches();
        }

        public bool TryProcessNextFenceBatch(out FenceBatchSettlement settlement)
        {
            return _fence.TryProcessNextBatch(Wallet, out settlement);
        }

        public FenceSettlementSummary ProcessAllFenceBatches()
        {
            return _fence.ProcessAll(Wallet);
        }

        public EconomySessionSnapshot CreateSnapshot()
        {
            return new EconomySessionSnapshot
            {
                Wallet = Wallet.CreateSnapshot(),
                OwnedItemIds = CreateSortedOwnedItemArray(),
                ActiveToolId = ActiveTool.Id,
                CurrentBagItemId = CurrentBagItem.Id,
                HighestChamber = (int)HighestChamber,
                BagCapacity = Bag.Capacity,
                BagCounts = Bag.CreateCountArray(),
                Fence = _fence.CreateSnapshot()
            };
        }

        public static EconomySession Restore(EconomySessionSnapshot snapshot)
        {
            return Restore(snapshot, BlackMarketCatalog.CreateDefault(), GemPriceBook.CreateBase());
        }

        /// <summary>
        /// Restores deterministic economy state. Pending fence lines retain their quoted unit prices,
        /// but future sales use the supplied price book, so callers using facet-modified prices must pass that book here.
        /// </summary>
        public static EconomySession Restore(EconomySessionSnapshot snapshot, BlackMarketCatalog catalog, GemPriceBook priceBook)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            if (snapshot.Fence == null)
            {
                throw new ArgumentException("Economy snapshot is missing fence state.", nameof(snapshot));
            }

            var session = new EconomySession(catalog, priceBook, snapshot.Fence.BatchCapacity);
            session.Wallet = Wallet.Restore(snapshot.Wallet);
            session._ownedItemIds.Clear();
            if (snapshot.OwnedItemIds != null)
            {
                foreach (string itemId in snapshot.OwnedItemIds)
                {
                    MarketItemDefinition ownedItem = catalog.GetRequiredItem(itemId);
                    session._ownedItemIds.Add(ownedItem.Id);
                }
            }

            session.CurrentBagItem = catalog.GetRequiredItem(snapshot.CurrentBagItemId);
            if (session.CurrentBagItem.Category != MarketCategory.Bag)
            {
                throw new ArgumentException("Snapshot current bag id does not refer to a bag.", nameof(snapshot));
            }

            if (!session._ownedItemIds.Contains(session.CurrentBagItem.Id))
            {
                throw new ArgumentException("Snapshot does not own its current bag.", nameof(snapshot));
            }

            if (snapshot.BagCapacity != session.CurrentBagItem.Bag.Capacity)
            {
                throw new ArgumentException("Snapshot bag capacity does not match its bag definition.", nameof(snapshot));
            }

            session.Bag = LootBag.Restore(snapshot.BagCapacity, snapshot.BagCounts);

            MarketItemDefinition activeToolItem = catalog.GetRequiredItem(snapshot.ActiveToolId);
            if (activeToolItem.Category != MarketCategory.Tool || !session._ownedItemIds.Contains(activeToolItem.Id))
            {
                throw new ArgumentException("Snapshot active tool is missing or unowned.", nameof(snapshot));
            }

            session.ActiveTool = activeToolItem.Tool;
            session.HighestChamber = VaultChamber.Vault;
            session.SetHighestChamber((VaultChamber)snapshot.HighestChamber);
            session._fence = FenceMachine.Restore(snapshot.Fence, priceBook);
            return session;
        }

        private void ReplaceBag(MarketItemDefinition newBagItem)
        {
            var replacement = new LootBag(newBagItem.Bag.Capacity);
            foreach (GemStack stack in Bag.GetComposition())
            {
                long accepted = replacement.Add(stack.GemType, stack.Count);
                if (accepted != stack.Count)
                {
                    throw new InvalidOperationException("Upgraded bag could not preserve its existing inventory composition.");
                }
            }

            Bag = replacement;
            CurrentBagItem = newBagItem;
        }
    }
}
