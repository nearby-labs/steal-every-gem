#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Core.Bootstrap;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Events;
using StealEveryGem.Core.Services;
using StealEveryGem.Core.Time;
using StealEveryGem.Data;
using UnityEngine;

namespace StealEveryGem.UI
{
    /// <summary>
    /// Aggregates authoritative economy, inventory, ledger, progression, and machine events into a local-player HUD
    /// snapshot. It never mutates simulation state and batches high-frequency gem pickup feedback deterministically.
    /// </summary>
    public sealed class HudStateService : IInitializableService, IStartableService, ITickableService, IShutdownService
    {
        private const double TickerBatchSeconds = 0.5;
        private const double TickerVisibleSeconds = 1.6;

        private readonly UiSubscriptionBag _subscriptions = new UiSubscriptionBag();
        private readonly Dictionary<GemId, long> _bagContents = new Dictionary<GemId, long>();
        private readonly Dictionary<MachineInstanceId, MachineVisualState> _machineStates = new Dictionary<MachineInstanceId, MachineVisualState>();

        private IServiceResolver? _services;
        private IEventBus? _events;
        private IGameClock? _clock;
        private IEconomyService? _economy;
        private IInventoryService? _inventory;
        private IGemLedger? _ledger;
        private IMachineAutomationService? _machines;
        private IProgressionService? _progression;
        private GemCatalog? _gemCatalog;

        private long _dollarCents;
        private long _caratMilliUnits;
        private long _bagUsed;
        private long _bagCapacity;
        private bool _bagFull;
        private long _estimatedSaleCents;
        private ChamberId _currentChamber = ChamberId.Vault;
        private long _chamberRemaining;
        private long _chamberOriginal;
        private long _pendingTickerGems;
        private long _visibleTickerGems;
        private double _tickerWindowStart = -1.0;
        private double _tickerVisibleUntil;
        private string _automationStatus = string.Empty;
        private float _automationRate;
        private bool _dirty = true;
        private bool _started;

        public int LocalPlayerIndex { get; set; }

        public int StateVersion { get; private set; }

        public bool BagFull => _bagFull;

        public long BagUsedCapacity => _bagUsed;

        public long BagCapacity => _bagCapacity;

        public void Initialize(GameRuntimeContext context)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            _services = context.Services;
            _events = context.Events;
            _clock = context.Clock;

            context.Services.TryResolve(out _economy);
            context.Services.TryResolve(out _inventory);
            context.Services.TryResolve(out _ledger);
            context.Services.TryResolve(out _machines);
            context.Services.TryResolve(out _progression);
            context.Services.TryResolve(out _gemCatalog);

            _subscriptions.Add(context.Events.Subscribe<WalletBalanceChangedEvent>(OnWalletBalanceChanged));
            _subscriptions.Add(context.Events.Subscribe<BagContentsChangedEvent>(OnBagContentsChanged));
            _subscriptions.Add(context.Events.Subscribe<BagFilledEvent>(OnBagFilled));
            _subscriptions.Add(context.Events.Subscribe<BagEmptiedEvent>(OnBagEmptied));
            _subscriptions.Add(context.Events.Subscribe<GemsExcavatedEvent>(OnGemsExcavated));
            _subscriptions.Add(context.Events.Subscribe<ChamberEmptiedEvent>(OnChamberEmptied));
            _subscriptions.Add(context.Events.Subscribe<MachineStateChangedEvent>(OnMachineStateChanged));
            _subscriptions.Add(context.Events.Subscribe<MachineProcessedGemsEvent>(OnMachineProcessedGems));
        }

        public void Start()
        {
            _started = true;
            SyncFromServices();
            FlushChanges();
        }

        public void Tick(GameTick tick)
        {
            double now = _clock != null ? _clock.UnscaledTime : tick.UnscaledTime;
            if (_pendingTickerGems > 0L && _tickerWindowStart >= 0.0 && now - _tickerWindowStart >= TickerBatchSeconds)
            {
                _visibleTickerGems = _pendingTickerGems;
                _pendingTickerGems = 0L;
                _tickerWindowStart = -1.0;
                _tickerVisibleUntil = now + TickerVisibleSeconds;
                MarkDirty();
            }

            if (_visibleTickerGems != 0L && now >= _tickerVisibleUntil)
            {
                _visibleTickerGems = 0L;
                MarkDirty();
            }

            FlushChanges();
        }

        public void Shutdown()
        {
            _subscriptions.Dispose();
        }

        public void SyncFromServices()
        {
            if (_economy != null)
            {
                _dollarCents = _economy.SharedWallet.GetBalance(CurrencyKind.Dollars);
                _caratMilliUnits = _economy.SharedWallet.GetBalance(CurrencyKind.Carats);
            }

            if (_inventory != null && _inventory.TryGetBag(LocalPlayerIndex, out IInventoryBag bag))
            {
                SyncBag(bag);
            }

            if (_progression != null)
            {
                ProgressionSnapshot progression = _progression.CaptureState();
                if (progression.CurrentChamber != ChamberId.None)
                {
                    _currentChamber = progression.CurrentChamber;
                }
            }

            if (_ledger != null)
            {
                _chamberOriginal = _ledger.GetOriginalCount(_currentChamber);
                _chamberRemaining = _ledger.GetRemainingCount(_currentChamber);
            }

            if (_machines != null)
            {
                _machineStates.Clear();
                foreach (MachineKind kind in Enum.GetValues(typeof(MachineKind)))
                {
                    IReadOnlyList<MachineStateSnapshot> states = _machines.GetStates(kind);
                    for (int i = 0; i < states.Count; i++)
                    {
                        if (states[i] != null)
                        {
                            _machineStates[states[i].Id] = MachineVisualState.FromSnapshot(states[i]);
                        }
                    }
                }

                RebuildAutomationStatus();
            }

            MarkDirty();
        }

        public HudStateSnapshot CaptureSnapshot()
        {
            return new HudStateSnapshot(
                _dollarCents,
                _caratMilliUnits,
                _bagUsed,
                _bagCapacity,
                _bagFull,
                _estimatedSaleCents,
                _automationStatus,
                _automationRate,
                _currentChamber,
                _chamberRemaining,
                _chamberOriginal,
                _visibleTickerGems,
                _tickerVisibleUntil,
                BuildCompositionArray(),
                StateVersion);
        }

        public void FlushChanges()
        {
            if (!_dirty)
            {
                return;
            }

            _dirty = false;
            StateVersion++;
            _events?.Publish(new HudStateChangedEvent(StateVersion));
        }

        private void OnWalletBalanceChanged(WalletBalanceChangedEvent eventData)
        {
            if (eventData.Kind == CurrencyKind.Dollars)
            {
                _dollarCents = eventData.BalanceMinorUnits;
            }
            else if (eventData.Kind == CurrencyKind.Carats)
            {
                _caratMilliUnits = eventData.BalanceMinorUnits;
            }

            MarkDirty();
        }

        private void OnBagContentsChanged(BagContentsChangedEvent eventData)
        {
            if (eventData.PlayerIndex != LocalPlayerIndex)
            {
                return;
            }

            _bagUsed = eventData.UsedCapacity;
            _bagCapacity = eventData.Capacity;
            _bagFull = _bagCapacity > 0L && _bagUsed >= _bagCapacity;
            if (_inventory != null && _inventory.TryGetBag(LocalPlayerIndex, out IInventoryBag bag))
            {
                SyncBag(bag);
            }

            MarkDirty();
        }

        private void OnBagFilled(BagFilledEvent eventData)
        {
            if (eventData.PlayerIndex != LocalPlayerIndex)
            {
                return;
            }

            _bagCapacity = eventData.Capacity;
            _bagFull = true;
            MarkDirty();
        }

        private void OnBagEmptied(BagEmptiedEvent eventData)
        {
            if (eventData.PlayerIndex != LocalPlayerIndex)
            {
                return;
            }

            _bagContents.Clear();
            _bagUsed = 0L;
            _bagFull = false;
            _estimatedSaleCents = 0L;
            MarkDirty();
        }

        private void OnGemsExcavated(GemsExcavatedEvent eventData)
        {
            GemExcavationRequest request = eventData.Request;
            GemExcavationResult result = eventData.Result;
            if (request.PlayerIndex == LocalPlayerIndex && result.ExtractedTotal > 0L)
            {
                double now = _clock != null ? _clock.UnscaledTime : 0.0;
                if (_pendingTickerGems == 0L)
                {
                    _tickerWindowStart = now;
                }

                _pendingTickerGems = checked(_pendingTickerGems + result.ExtractedTotal);
                MarkDirty();
            }

            ChamberId chamber = request.Center.Chamber;
            if (chamber == _currentChamber)
            {
                _chamberRemaining = result.ChamberRemaining;
                MarkDirty();
            }
        }

        private void OnChamberEmptied(ChamberEmptiedEvent eventData)
        {
            if (eventData.Chamber == _currentChamber)
            {
                _chamberRemaining = 0L;
                MarkDirty();
            }
        }

        private void OnMachineStateChanged(MachineStateChangedEvent eventData)
        {
            if (eventData.After != null)
            {
                _machineStates[eventData.After.Id] = MachineVisualState.FromSnapshot(eventData.After);
                RebuildAutomationStatus();
                MarkDirty();
            }
        }

        private void OnMachineProcessedGems(MachineProcessedGemsEvent eventData)
        {
            MachineVisualState state;
            if (_machineStates.TryGetValue(eventData.Machine, out state))
            {
                state.LastProcessedTick = eventData.TickIndex;
                _machineStates[eventData.Machine] = state;
            }
        }

        private void SyncBag(IInventoryBag bag)
        {
            _bagCapacity = bag.Capacity;
            _bagUsed = bag.UsedCapacity;
            _bagFull = bag.IsFull;
            _bagContents.Clear();
            IReadOnlyList<GemStack> contents = bag.Contents;
            long total = 0L;
            for (int i = 0; i < contents.Count; i++)
            {
                if (contents[i].Gem != GemId.None && contents[i].Count > 0L)
                {
                    _bagContents[contents[i].Gem] = contents[i].Count;
                    total = checked(total + contents[i].Count);
                }
            }

            _estimatedSaleCents = 0L;
            if (_economy != null && contents.Count > 0)
            {
                SaleQuote quote = _economy.QuoteGemSale(contents);
                _estimatedSaleCents = quote.TotalCents;
            }

            if (total != _bagUsed)
            {
                _bagUsed = total;
            }
        }

        private BagCompositionSlice[] BuildCompositionArray()
        {
            if (_bagContents.Count == 0)
            {
                return Array.Empty<BagCompositionSlice>();
            }

            var slices = new List<BagCompositionSlice>(_bagContents.Count);
            long total = Math.Max(1L, _bagUsed);
            foreach (KeyValuePair<GemId, long> pair in _bagContents)
            {
                GemDefinition? definition = null;
                if (_gemCatalog != null)
                {
                    GemDefinition resolved;
                    if (_gemCatalog.TryGet(pair.Key, out resolved))
                    {
                        definition = resolved;
                    }
                }

                string displayName = definition != null ? definition.DisplayName : UiTextUtility.HumanizeIdentifier(pair.Key.ToString());
                Color32 primary = definition != null ? definition.PrimaryColor : new Color32(150, 150, 150, 255);
                Color32 secondary = definition != null ? definition.SecondaryColor : new Color32(220, 220, 220, 255);
                char tag = displayName.Length > 0 ? char.ToUpperInvariant(displayName[0]) : '?';
                slices.Add(new BagCompositionSlice(pair.Key, pair.Value, pair.Value / (float)total, primary, secondary, displayName, tag));
            }

            slices.Sort(CompareCompositionSlices);
            return slices.ToArray();
        }

        private static int CompareCompositionSlices(BagCompositionSlice left, BagCompositionSlice right)
        {
            int count = right.Count.CompareTo(left.Count);
            return count != 0 ? count : left.Gem.CompareTo(right.Gem);
        }

        private void RebuildAutomationStatus()
        {
            float rate = 0.0f;
            int activeDrones = 0;
            int readyDrones = 0;
            int activeTubes = 0;
            int activePhantoms = 0;
            int activeAutomation = 0;
            foreach (KeyValuePair<MachineInstanceId, MachineVisualState> pair in _machineStates)
            {
                MachineVisualState state = pair.Value;
                if (state.OperationalState == MachineOperationalState.Active)
                {
                    activeAutomation++;
                    rate += Math.Max(0.0f, state.NominalGemsPerSecond);
                    if (pair.Key.Kind == MachineKind.TransportDrone)
                    {
                        activeDrones++;
                    }
                    else if (pair.Key.Kind == MachineKind.TubePort)
                    {
                        activeTubes++;
                    }
                    else if (pair.Key.Kind == MachineKind.Phantom)
                    {
                        activePhantoms++;
                    }
                }
                else if ((state.OperationalState == MachineOperationalState.Idle || state.OperationalState == MachineOperationalState.Repaired) && pair.Key.Kind == MachineKind.TransportDrone)
                {
                    readyDrones++;
                }
            }

            _automationRate = rate;
            if (activeTubes > 0)
            {
                _automationStatus = "TUBE CONNECTED";
            }
            else if (activeDrones > 0)
            {
                _automationStatus = "DRONE EN ROUTE";
            }
            else if (activePhantoms > 0)
            {
                _automationStatus = "PHANTOMS ACTIVE";
            }
            else if (readyDrones > 0)
            {
                _automationStatus = "DRONE READY";
            }
            else if (activeAutomation > 0)
            {
                _automationStatus = "AUTOMATION ACTIVE";
            }
            else
            {
                _automationStatus = "NO AUTOMATION";
            }
        }

        private void MarkDirty()
        {
            if (_started)
            {
                _dirty = true;
            }
            else
            {
                _dirty = true;
            }
        }

        private struct MachineVisualState
        {
            public MachineOperationalState OperationalState;
            public float NominalGemsPerSecond;
            public long LastProcessedTick;

            public static MachineVisualState FromSnapshot(MachineStateSnapshot snapshot)
            {
                return new MachineVisualState
                {
                    OperationalState = snapshot.OperationalState,
                    NominalGemsPerSecond = snapshot.NominalGemsPerSecond,
                    LastProcessedTick = -1L
                };
            }
        }
    }
}
