#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Core.Bootstrap;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Events;
using StealEveryGem.Core.Services;
using StealEveryGem.Core.Time;
using StealEveryGem.Data;

namespace StealEveryGem.UI
{
    /// <summary>
    /// Fixed-order nine-slot tool hotbar state. Selection is delegated to IPlayerToolbelt; this service only mirrors
    /// unlock/active/attention state and adds presentation timing.
    /// </summary>
    public sealed class ToolHotbarStateService : IInitializableService, IStartableService, ITickableService, IShutdownService
    {
        private const double ActiveLabelSeconds = 2.5;
        private const double ToolbeltRefreshSeconds = 1.0;

        private readonly UiSubscriptionBag _subscriptions = new UiSubscriptionBag();
        private readonly bool[] _unlocked = new bool[ToolCatalog.CanonicalToolCount];
        private readonly bool[] _visible = new bool[ToolCatalog.CanonicalToolCount];
        private readonly HashSet<ToolId> _attentionTools = new HashSet<ToolId>();

        private IEventBus? _events;
        private IGameClock? _clock;
        private IServiceResolver? _services;
        private ToolCatalog? _toolCatalog;
        private IEconomyService? _economy;
        private IPlayerToolbelt? _toolbelt;
        private ToolId _activeTool = ToolId.BareHands;
        private double _activeLabelUntil;
        private double _nextToolbeltRefresh;
        private bool _dirty = true;

        public int LocalPlayerIndex { get; set; }

        public int StateVersion { get; private set; }

        public void Initialize(GameRuntimeContext context)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            _events = context.Events;
            _clock = context.Clock;
            _services = context.Services;
            context.Services.TryResolve(out _toolCatalog);
            context.Services.TryResolve(out _economy);
            ResolveToolbelt();

            _subscriptions.Add(context.Events.Subscribe<ActiveToolChangedEvent>(OnActiveToolChanged));
            _subscriptions.Add(context.Events.Subscribe<PurchaseCompletedEvent>(OnPurchaseCompleted));
            _subscriptions.Add(context.Events.Subscribe<GemsExcavatedEvent>(OnGemsExcavated));
            _subscriptions.Add(context.Events.Subscribe<InteractionPerformedEvent>(OnInteractionPerformed));
        }

        public void Start()
        {
            _visible[0] = true;
            _unlocked[0] = true;
            SyncToolbelt(true);
            FlushChanges();
        }

        public void Tick(GameTick tick)
        {
            double now = _clock != null ? _clock.UnscaledTime : tick.UnscaledTime;
            if (_activeLabelUntil > 0.0 && now >= _activeLabelUntil)
            {
                _activeLabelUntil = 0.0;
                MarkDirty();
            }

            if (now >= _nextToolbeltRefresh)
            {
                _nextToolbeltRefresh = now + ToolbeltRefreshSeconds;
                SyncToolbelt(false);
            }

            FlushChanges();
        }

        public void Shutdown()
        {
            _subscriptions.Dispose();
        }

        public bool TrySelectSlot(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= ToolCatalog.CanonicalToolCount)
            {
                return false;
            }

            ToolId tool = ToolCatalog.GetCanonicalToolId(slotIndex);
            int canonicalIndex = CanonicalIndex(tool);
            if (canonicalIndex < 0 || !_unlocked[canonicalIndex])
            {
                return false;
            }

            return _toolbelt != null && _toolbelt.TrySelectTool(tool);
        }

        public void PreviewTool(ToolId tool)
        {
            int index = CanonicalIndex(tool);
            if (index >= 0 && !_visible[index])
            {
                _visible[index] = true;
                MarkDirty();
            }
        }

        public HotbarStateSnapshot CaptureSnapshot()
        {
            var slots = new HotbarSlotViewModel[ToolCatalog.CanonicalToolCount];
            for (int i = 0; i < slots.Length; i++)
            {
                ToolId tool = ToolCatalog.GetCanonicalToolId(i);
                string displayName = GetToolDisplayName(tool);
                long costCents = GetToolCostCents(tool);
                bool canAfford = costCents > 0L && _economy != null && _economy.SharedWallet.CanAfford(new CurrencyAmount(CurrencyKind.Dollars, costCents));
                slots[i] = new HotbarSlotViewModel(
                    i,
                    tool,
                    displayName,
                    (i + 1).ToString(),
                    _visible[i],
                    _unlocked[i],
                    _activeTool == tool,
                    _attentionTools.Contains(tool),
                    _toolbelt != null && _unlocked[i],
                    costCents,
                    canAfford);
            }

            return new HotbarStateSnapshot(
                slots,
                _activeTool,
                GetToolDisplayName(_activeTool).ToUpperInvariant(),
                _activeLabelUntil > CurrentUnscaledTime(),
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
            _events?.Publish(new HotbarStateChangedEvent(StateVersion));
        }

        private void ResolveToolbelt()
        {
            if (_services == null)
            {
                return;
            }

            IReadOnlyList<IPlayerToolbelt> toolbelts = _services.ResolveAll<IPlayerToolbelt>();
            for (int i = 0; i < toolbelts.Count; i++)
            {
                if (toolbelts[i] != null && toolbelts[i].PlayerIndex == LocalPlayerIndex)
                {
                    _toolbelt = toolbelts[i];
                    return;
                }
            }

            if (toolbelts.Count > 0)
            {
                _toolbelt = toolbelts[0];
            }
        }

        private void SyncToolbelt(bool force)
        {
            if (_toolbelt == null)
            {
                ResolveToolbelt();
            }

            bool changed = force;
            if (_toolbelt != null)
            {
                if (_activeTool != _toolbelt.ActiveTool)
                {
                    _activeTool = _toolbelt.ActiveTool;
                    _activeLabelUntil = CurrentUnscaledTime() + ActiveLabelSeconds;
                    changed = true;
                }

                for (int i = 0; i < ToolCatalog.CanonicalToolCount; i++)
                {
                    ToolId tool = ToolCatalog.GetCanonicalToolId(i);
                    bool unlocked = i == 0 || _toolbelt.IsToolUnlocked(tool);
                    if (_unlocked[i] != unlocked)
                    {
                        _unlocked[i] = unlocked;
                        changed = true;
                    }

                    bool visible = unlocked || _attentionTools.Contains(tool) || i == 0;
                    if (_visible[i] != visible)
                    {
                        _visible[i] = visible;
                        changed = true;
                    }
                }
            }

            if (changed)
            {
                MarkDirty();
            }
        }

        private void OnActiveToolChanged(ActiveToolChangedEvent eventData)
        {
            if (eventData.PlayerIndex != LocalPlayerIndex)
            {
                return;
            }

            _activeTool = eventData.ActiveTool;
            _activeLabelUntil = CurrentUnscaledTime() + ActiveLabelSeconds;
            MarkDirty();
        }

        private void OnPurchaseCompleted(PurchaseCompletedEvent eventData)
        {
            if (!eventData.Result.Completed || eventData.PlayerIndex != LocalPlayerIndex)
            {
                return;
            }

            ShopOffer offer;
            if (_economy == null || !_economy.TryGetOffer(eventData.Result.OfferId, out offer) || offer.Kind != ShopOfferKind.Tool)
            {
                return;
            }

            ToolId tool;
            if (!UiTextUtility.TryParseEnumTarget(offer.TargetId, out tool) || tool == ToolId.None)
            {
                return;
            }

            int index = CanonicalIndex(tool);
            if (index >= 0)
            {
                _attentionTools.Add(tool);
                _visible[index] = true;
                MarkDirty();
            }
        }

        private void OnGemsExcavated(GemsExcavatedEvent eventData)
        {
            if (eventData.Request.PlayerIndex == LocalPlayerIndex && eventData.Result.ExtractedTotal > 0L && _attentionTools.Remove(eventData.Request.Tool))
            {
                MarkDirty();
            }
        }

        private void OnInteractionPerformed(InteractionPerformedEvent eventData)
        {
            if (eventData.PlayerIndex == LocalPlayerIndex && eventData.Result.Performed && _attentionTools.Remove(_activeTool))
            {
                MarkDirty();
            }
        }

        private long GetToolCostCents(ToolId tool)
        {
            ToolDefinition definition;
            if (_toolCatalog != null && _toolCatalog.TryGet(tool, out definition) && definition != null)
            {
                return Math.Max(0L, definition.UnlockCostCents);
            }

            return 0L;
        }

        private string GetToolDisplayName(ToolId tool)
        {
            ToolDefinition definition;
            if (_toolCatalog != null && _toolCatalog.TryGet(tool, out definition) && definition != null)
            {
                return definition.DisplayName;
            }

            return UiTextUtility.HumanizeIdentifier(tool.ToString(), "Tool");
        }

        private static int CanonicalIndex(ToolId tool)
        {
            for (int i = 0; i < ToolCatalog.CanonicalToolCount; i++)
            {
                if (ToolCatalog.GetCanonicalToolId(i) == tool)
                {
                    return i;
                }
            }

            return -1;
        }

        private double CurrentUnscaledTime()
        {
            return _clock != null ? _clock.UnscaledTime : 0.0;
        }

        private void MarkDirty()
        {
            _dirty = true;
        }
    }
}
