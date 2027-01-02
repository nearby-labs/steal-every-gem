#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Core.Bootstrap;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Events;
using StealEveryGem.Core.Random;
using StealEveryGem.Core.Services;
using StealEveryGem.Core.Time;
using StealEveryGem.Data;
using StealEveryGem.Machines;
using StealEveryGem.Machines.Automation;
using StealEveryGem.Machines.Tooling;

namespace StealEveryGem.Tests.Machines
{
    internal sealed class MachineTestHarness : IDisposable
    {
        private long _stepIndex;

        private MachineTestHarness(GameCatalogSet? catalogs, Action<ServiceRegistry>? configureServices)
        {
            Catalogs = catalogs ?? GameCatalogSet.CreateDefault();
            Ledger = new FakeGemLedger();
            Inventory = new FakeInventoryService();
            Economy = new FakeEconomyService();
            Events = new EventBus();
            Clock = new DeterministicGameClock(1.0 / 60.0);
            Registry = new ServiceRegistry();
            Registry.RegisterSingleton<IGemLedger>(Ledger);
            Registry.RegisterSingleton<IInventoryService>(Inventory);
            Registry.RegisterSingleton<IEconomyService>(Economy);
            Machines = new MachineAutomationService(Catalogs);
            Tools = new MachineToolAutomationService(Catalogs);
            Registry.RegisterSingleton<MachineAutomationService>(Machines);
            Registry.RegisterSingleton<IMachineAutomationService>(Machines);
            Registry.RegisterSingleton<IMachineUpgradeService>(Machines);
            Registry.RegisterSingleton<ITubePortLogistics>(Machines);
            Registry.RegisterSingleton<ITransportDroneFleet>(Machines);
            Registry.RegisterSingleton<IPhantomCrewControl>(Machines);
            Registry.RegisterSingleton<IIntakeBellSwitchboard>(Machines);
            Registry.RegisterSingleton<IFloorChuteSluiceBoard>(Machines);
            Registry.RegisterSingleton<IRepairLogisticsService>(Machines);
            Registry.RegisterSingleton<ITeleportButtonService>(Machines);
            if (configureServices != null)
            {
                configureServices(Registry);
            }

            Context = new GameRuntimeContext(Registry, Events, Clock, new XorShift64Random(0x5EEDUL));
            Machines.Initialize(Context);
            Tools.Initialize(Context);
        }

        public GameCatalogSet Catalogs { get; }

        public FakeGemLedger Ledger { get; }

        public FakeInventoryService Inventory { get; }

        public FakeEconomyService Economy { get; }

        public EventBus Events { get; }

        public DeterministicGameClock Clock { get; }

        public ServiceRegistry Registry { get; }

        public GameRuntimeContext Context { get; }

        public MachineAutomationService Machines { get; }

        public MachineToolAutomationService Tools { get; }

        public static MachineTestHarness Create(GameCatalogSet? catalogs = null, Action<ServiceRegistry>? configureServices = null)
        {
            return new MachineTestHarness(catalogs, configureServices);
        }

        public void Tick(double seconds)
        {
            if (seconds < 0.0)
            {
                throw new ArgumentOutOfRangeException(nameof(seconds));
            }

            int steps = Math.Max(1, (int)Math.Ceiling(seconds / Clock.FixedDeltaTime));
            for (int i = 0; i < steps; i++)
            {
                _stepIndex++;
                var step = new FixedSimulationStep(_stepIndex, Clock.FixedDeltaTime, _stepIndex * Clock.FixedDeltaTime);
                Machines.FixedTick(step);
                Tools.FixedTick(step);
            }
        }

        public void Dispose()
        {
            Tools.Shutdown();
            Machines.Shutdown();
            Events.Clear();
        }
    }

    internal sealed class FakeGemLedger : IGemLedger
    {
        private readonly Dictionary<ChamberId, long> _remaining = new Dictionary<ChamberId, long>
        {
            { ChamberId.Vault, 1000000L },
            { ChamberId.Strongroom, 10000000L },
            { ChamberId.Hoard, 100000000L }
        };

        public List<GemExcavationRequest> Requests { get; } = new List<GemExcavationRequest>();

        public long GetOriginalCount(ChamberId chamber)
        {
            switch (chamber)
            {
                case ChamberId.Vault: return 1000000L;
                case ChamberId.Strongroom: return 10000000L;
                case ChamberId.Hoard: return 100000000L;
                default: return 0L;
            }
        }

        public long GetRemainingCount(ChamberId chamber)
        {
            long value;
            return _remaining.TryGetValue(chamber, out value) ? value : 0L;
        }

        public long GetRemainingCount(ChamberId chamber, GemId gem)
        {
            return gem == GetChamberGem(chamber) ? GetRemainingCount(chamber) : 0L;
        }

        public IReadOnlyList<GemStack> GetRemainingByGem(ChamberId chamber)
        {
            long remaining = GetRemainingCount(chamber);
            return remaining > 0L ? new[] { new GemStack(GetChamberGem(chamber), remaining) } : Array.Empty<GemStack>();
        }

        public bool IsChamberEmpty(ChamberId chamber)
        {
            return GetRemainingCount(chamber) <= 0L;
        }

        public GemExcavationResult Excavate(GemExcavationRequest request)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            Requests.Add(request);
            long remaining = GetRemainingCount(request.Center.Chamber);
            long count = Math.Min(request.MaxCount, remaining);
            GemStack[] extracted = count > 0L
                ? new[] { new GemStack(GetChamberGem(request.Center.Chamber), count) }
                : Array.Empty<GemStack>();
            if (count > 0L)
            {
                _remaining[request.Center.Chamber] = remaining - count;
            }

            return new GemExcavationResult(request, extracted, remaining - count, remaining - count <= 0L, false, -1);
        }

        public GemLedgerSnapshot CaptureState()
        {
            return new GemLedgerSnapshot();
        }

        public void RestoreState(GemLedgerSnapshot snapshot)
        {
        }

        private static GemId GetChamberGem(ChamberId chamber)
        {
            switch (chamber)
            {
                case ChamberId.Vault: return GemId.Sapphire;
                case ChamberId.Strongroom: return GemId.Topaz;
                case ChamberId.Hoard: return GemId.Peridot;
                default: return GemId.None;
            }
        }
    }

    internal sealed class FakeInventoryService : IInventoryService
    {
        private readonly Dictionary<int, FakeInventoryBag> _bags = new Dictionary<int, FakeInventoryBag>();

        public IReadOnlyList<int> PlayerIndices
        {
            get
            {
                var keys = new List<int>(_bags.Keys);
                keys.Sort();
                return keys;
            }
        }

        public bool TryGetBag(int playerIndex, out IInventoryBag bag)
        {
            FakeInventoryBag? found;
            if (_bags.TryGetValue(playerIndex, out found))
            {
                bag = found;
                return true;
            }

            bag = null!;
            return false;
        }

        public IInventoryBag GetOrCreateBag(int playerIndex, long initialCapacity)
        {
            FakeInventoryBag? bag;
            if (!_bags.TryGetValue(playerIndex, out bag))
            {
                bag = new FakeInventoryBag(playerIndex, initialCapacity);
                _bags.Add(playerIndex, bag);
            }

            return bag;
        }

        public FakeInventoryBag GetFakeBag(int playerIndex, long initialCapacity = 1000L)
        {
            return (FakeInventoryBag)GetOrCreateBag(playerIndex, initialCapacity);
        }

        public InventoryServiceSnapshot CaptureState()
        {
            return new InventoryServiceSnapshot();
        }

        public void RestoreState(InventoryServiceSnapshot snapshot)
        {
        }
    }

    internal sealed class FakeInventoryBag : IInventoryBag
    {
        private readonly List<GemStack> _contents = new List<GemStack>();

        public FakeInventoryBag(int playerIndex, long capacity)
        {
            PlayerIndex = playerIndex;
            Capacity = capacity;
        }

        public int PlayerIndex { get; }

        public long Capacity { get; private set; }

        public long UsedCapacity => Sum(_contents);

        public long FreeCapacity => Math.Max(0L, Capacity - UsedCapacity);

        public bool IsFull => FreeCapacity <= 0L;

        public IReadOnlyList<GemStack> Contents => _contents;

        public void SetCapacity(long capacity)
        {
            if (capacity < UsedCapacity)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity));
            }

            Capacity = capacity;
        }

        public GemTransferResult Add(GemStack requested, BagChangeReason reason)
        {
            if (!requested.IsValid || requested.Count < 0L)
            {
                return new GemTransferResult(requested, 0L);
            }

            long accepted = Math.Min(requested.Count, FreeCapacity);
            if (accepted > 0L)
            {
                int index = IndexOfGem(requested.Gem);
                if (index >= 0)
                {
                    _contents[index] = new GemStack(requested.Gem, _contents[index].Count + accepted);
                }
                else
                {
                    _contents.Add(new GemStack(requested.Gem, accepted));
                }
            }

            return new GemTransferResult(requested, accepted);
        }

        public GemTransferResult Remove(GemStack requested, BagChangeReason reason)
        {
            int index = IndexOfGem(requested.Gem);
            if (index < 0)
            {
                return new GemTransferResult(requested, 0L);
            }

            long removed = Math.Min(requested.Count, _contents[index].Count);
            long remaining = _contents[index].Count - removed;
            if (remaining == 0L)
            {
                _contents.RemoveAt(index);
            }
            else
            {
                _contents[index] = new GemStack(requested.Gem, remaining);
            }

            return new GemTransferResult(requested, removed);
        }

        public GemStack[] Empty(BagChangeReason reason)
        {
            var copy = _contents.ToArray();
            _contents.Clear();
            return copy;
        }

        public InventoryBagSnapshot CaptureState()
        {
            return new InventoryBagSnapshot
            {
                PlayerIndex = PlayerIndex,
                Capacity = Capacity,
                Contents = _contents.ToArray()
            };
        }

        public void RestoreState(InventoryBagSnapshot snapshot)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            Capacity = snapshot.Capacity;
            _contents.Clear();
            if (snapshot.Contents != null)
            {
                _contents.AddRange(snapshot.Contents);
            }
        }

        public long CountGem(GemId gem)
        {
            int index = IndexOfGem(gem);
            return index >= 0 ? _contents[index].Count : 0L;
        }

        private int IndexOfGem(GemId gem)
        {
            for (int i = 0; i < _contents.Count; i++)
            {
                if (_contents[i].Gem == gem)
                {
                    return i;
                }
            }

            return -1;
        }

        private static long Sum(IEnumerable<GemStack> stacks)
        {
            long total = 0L;
            foreach (GemStack stack in stacks)
            {
                total += stack.Count;
            }

            return total;
        }
    }

    internal sealed class FakeEconomyService : IEconomyService
    {
        private readonly Dictionary<string, ShopOffer> _offers = new Dictionary<string, ShopOffer>(StringComparer.Ordinal);
        private readonly FakeWallet _wallet = new FakeWallet();

        public List<GemStack[]> Sales { get; } = new List<GemStack[]>();

        public List<int> SalePlayers { get; } = new List<int>();

        public List<string> PurchasedOffers { get; } = new List<string>();

        public int SaleAttempts { get; private set; }

        public bool FailNextSale { get; set; }

        public IWallet SharedWallet => _wallet;

        public void AddOffer(string offerId, long costCents = 0L, ShopOfferKind kind = ShopOfferKind.MachineUnlock)
        {
            _offers[offerId] = new ShopOffer(offerId, offerId, kind, offerId, costCents);
        }

        public SaleQuote QuoteGemSale(IReadOnlyList<GemStack> gems)
        {
            var lines = new List<SaleLine>();
            long total = 0L;
            if (gems != null)
            {
                for (int i = 0; i < gems.Count; i++)
                {
                    GemStack stack = gems[i];
                    if (!stack.IsValid || stack.Count <= 0L)
                    {
                        continue;
                    }

                    long subtotal = stack.Count * 2L;
                    total += subtotal;
                    lines.Add(new SaleLine(stack, 2L, subtotal));
                }
            }

            return new SaleQuote(lines.ToArray(), total);
        }

        public SaleResult FenceGems(int playerIndex, IReadOnlyList<GemStack> gems)
        {
            SaleAttempts++;
            SaleQuote quote = QuoteGemSale(gems);
            if (FailNextSale)
            {
                FailNextSale = false;
                return new SaleResult(playerIndex, quote, false, "Configured sale failure.");
            }

            GemStack[] copy = gems == null ? Array.Empty<GemStack>() : new List<GemStack>(gems).ToArray();
            Sales.Add(copy);
            SalePlayers.Add(playerIndex);
            _wallet.Deposit(new CurrencyAmount(CurrencyKind.Dollars, quote.TotalCents), CurrencyTransactionReason.GemSale);
            return new SaleResult(playerIndex, quote, true, string.Empty);
        }

        public bool TryGetOffer(string offerId, out ShopOffer offer)
        {
            return _offers.TryGetValue(offerId, out offer!);
        }

        public PurchaseResult TryPurchase(string offerId, int playerIndex)
        {
            ShopOffer? offer;
            if (!_offers.TryGetValue(offerId, out offer))
            {
                return new PurchaseResult(offerId, false, 0L, "Missing offer.");
            }

            var amount = new CurrencyAmount(CurrencyKind.Dollars, offer.CostCents);
            if (!_wallet.TrySpend(amount, CurrencyTransactionReason.Purchase))
            {
                return new PurchaseResult(offerId, false, 0L, "Insufficient funds.");
            }

            PurchasedOffers.Add(offerId);
            return new PurchaseResult(offerId, true, offer.CostCents, string.Empty);
        }

        public EconomySnapshot CaptureState()
        {
            return new EconomySnapshot();
        }

        public void RestoreState(EconomySnapshot snapshot)
        {
        }

        public static long CountGem(IEnumerable<GemStack> stacks, GemId gem)
        {
            long total = 0L;
            foreach (GemStack stack in stacks)
            {
                if (stack.Gem == gem)
                {
                    total += stack.Count;
                }
            }

            return total;
        }

        public static long CountAll(IEnumerable<GemStack> stacks)
        {
            long total = 0L;
            foreach (GemStack stack in stacks)
            {
                total += stack.Count;
            }

            return total;
        }
    }

    internal sealed class FakeWallet : IWallet
    {
        private long _dollars = long.MaxValue / 4L;

        public long GetBalance(CurrencyKind kind)
        {
            return kind == CurrencyKind.Dollars ? _dollars : 0L;
        }

        public bool CanAfford(CurrencyAmount amount)
        {
            return amount.Kind == CurrencyKind.Dollars && amount.MinorUnits <= _dollars;
        }

        public void Deposit(CurrencyAmount amount, CurrencyTransactionReason reason)
        {
            if (amount.Kind == CurrencyKind.Dollars)
            {
                _dollars += amount.MinorUnits;
            }
        }

        public bool TrySpend(CurrencyAmount amount, CurrencyTransactionReason reason)
        {
            if (!CanAfford(amount))
            {
                return false;
            }

            _dollars -= amount.MinorUnits;
            return true;
        }

        public WalletSnapshot CaptureState()
        {
            return new WalletSnapshot { DollarCents = _dollars };
        }

        public void RestoreState(WalletSnapshot snapshot)
        {
            if (snapshot != null)
            {
                _dollars = snapshot.DollarCents;
            }
        }
    }
}
