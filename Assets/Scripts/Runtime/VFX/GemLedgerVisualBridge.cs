#nullable enable

using System;
using StealEveryGem.Core.Bootstrap;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Events;
using StealEveryGem.Core.Services;
using StealEveryGem.Core.Time;

namespace StealEveryGem.VFX
{
    public interface IGemLedgerVisualBridge
    {
        bool IsLedgerConnected { get; }

        uint AppliedSnapshotCount { get; }

        void RequestRefresh();

        void ConfigurePlacementSource(IGemVisualChunkPlacementSource? placementSource);
    }

    /// <summary>
    /// Presentation-side pump from the authoritative ledger into the bounded density renderer.
    /// CaptureState remains owned by the world/ledger implementation; this bridge only schedules and forwards snapshots.
    /// </summary>
    public sealed class GemLedgerVisualBridge : IGemLedgerVisualBridge, IInitializableService, ITickableService, IShutdownService, IDisposable
    {
        private readonly IGemDensityRenderService _densityRenderer;
        private IGemLedger? _ledger;
        private IGemVisualChunkPlacementSource? _placementSource;
        private EventSubscription _excavationSubscription;
        private bool _refreshRequested = true;
        private bool _disposed;
        private uint _appliedSnapshotCount;

        public GemLedgerVisualBridge(IGemDensityRenderService densityRenderer)
        {
            _densityRenderer = densityRenderer ?? throw new ArgumentNullException(nameof(densityRenderer));
        }

        public bool IsLedgerConnected => _ledger != null;
        public uint AppliedSnapshotCount => _appliedSnapshotCount;

        public void Initialize(GameRuntimeContext context)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            if (context.Services.TryResolve<IGemLedger>(out IGemLedger? ledger))
            {
                _ledger = ledger;
            }

            _excavationSubscription = context.Events.Subscribe<GemsExcavatedEvent>(OnGemsExcavated);
        }

        public void RequestRefresh()
        {
            _refreshRequested = true;
        }

        public void ConfigurePlacementSource(IGemVisualChunkPlacementSource? placementSource)
        {
            _placementSource = placementSource;
            RequestRefresh();
        }

        public void Tick(GameTick tick)
        {
            if (!_refreshRequested || _ledger == null || _disposed)
            {
                return;
            }

            _refreshRequested = false;
            GemLedgerSnapshot snapshot = _ledger.CaptureState();
            _densityRenderer.ApplySnapshot(snapshot, _placementSource);
            unchecked
            {
                _appliedSnapshotCount++;
            }
        }

        public void Shutdown()
        {
            Dispose();
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            if (_excavationSubscription.IsValid)
            {
                _excavationSubscription.Dispose();
            }

            _ledger = null;
            _disposed = true;
        }

        private void OnGemsExcavated(GemsExcavatedEvent excavationEvent)
        {
            RequestRefresh();
        }
    }
}
