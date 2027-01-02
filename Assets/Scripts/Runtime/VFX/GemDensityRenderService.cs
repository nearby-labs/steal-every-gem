#nullable enable

using System;
using StealEveryGem.Core.Bootstrap;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Services;
using StealEveryGem.Core.Time;
using StealEveryGem.Data;
using UnityEngine;

namespace StealEveryGem.VFX
{
    /// <summary>
    /// Presentation adapter for exact world snapshots. It never mutates ledger state and never infers logical totals
    /// from rendered instance counts.
    /// </summary>
    public sealed class GemDensityRenderService : IGemDensityRenderService, IInitializableService, ITickableService, IShutdownService, IDisposable
    {
        private readonly GemCatalog _catalog;
        private readonly GemVisualQualitySettings _settings;
        private GemMeshLibrary? _meshLibrary;
        private Material? _shellMaterial;
        private Material? _aggregateMaterial;
        private GemShellRenderer? _shellRenderer;
        private GemAggregateSurfaceRenderer? _aggregateRenderer;
        private GemDensityVisualBuildResult? _content;
        private Camera? _camera;
        private uint _revision;
        private bool _initialized;
        private bool _disposed;

        public GemDensityRenderService(GemCatalog catalog)
            : this(catalog, GemVisualQualitySettings.CreateDefault())
        {
        }

        public GemDensityRenderService(GemCatalog catalog, GemVisualQualitySettings settings)
        {
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            if (!_settings.Validate())
            {
                throw new ArgumentException("Gem visual quality settings are invalid.", nameof(settings));
            }
        }

        public GemDensityRenderMetrics Metrics
        {
            get
            {
                if (_shellRenderer == null)
                {
                    return default;
                }

                return new GemDensityRenderMetrics(
                    _shellRenderer.BackendKind,
                    _content?.GeneratedInstanceCount ?? 0,
                    _shellRenderer.RenderedShellInstances,
                    _shellRenderer.LastDrawCount,
                    _content?.VisualizedChunkCount ?? 0,
                    _content?.LogicalRemainingCount ?? 0L,
                    _shellRenderer.GpuInstanceBytes,
                    _revision);
            }
        }

        public void Initialize(GameRuntimeContext context)
        {
            if (_initialized)
            {
                return;
            }

            _meshLibrary = new GemMeshLibrary();
            _shellMaterial = VaultArtMaterialFactory.CreateGemShellMaterial();
            _aggregateMaterial = VaultArtMaterialFactory.CreateAggregateSurfaceMaterial();
            _shellRenderer = new GemShellRenderer(_settings, _meshLibrary, _shellMaterial);
            _aggregateRenderer = new GemAggregateSurfaceRenderer(_catalog, _settings, _aggregateMaterial);
            _initialized = true;
        }

        public void ApplySnapshot(GemLedgerSnapshot snapshot, IGemVisualChunkPlacementSource? placementSource = null)
        {
            EnsureInitialized();
            GemDensityVisualBuildResult result = GemDensityVisualBuilder.Build(snapshot, _catalog, _settings, placementSource);
            _content = result;
            _revision++;
            _shellRenderer!.SetContent(result.Instances, _revision);
            _aggregateRenderer!.Apply(result);
        }

        public void Clear()
        {
            _content = null;
            _revision++;
            _shellRenderer?.SetContent(Array.Empty<GemVisualInstance>(), _revision);
            _aggregateRenderer?.Clear();
        }

        public void ForceRefresh()
        {
            _shellRenderer?.ForceRefresh();
        }

        public void Tick(GameTick tick)
        {
            if (!_initialized || _disposed)
            {
                return;
            }

            if (_camera == null || !_camera.isActiveAndEnabled)
            {
                _camera = Camera.main;
            }

            _shellRenderer?.Render(_camera);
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

            _shellRenderer?.Dispose();
            _aggregateRenderer?.Dispose();
            _meshLibrary?.Dispose();
            DestroyMaterial(_shellMaterial);
            DestroyMaterial(_aggregateMaterial);
            _shellRenderer = null;
            _aggregateRenderer = null;
            _meshLibrary = null;
            _shellMaterial = null;
            _aggregateMaterial = null;
            _disposed = true;
        }

        private void EnsureInitialized()
        {
            if (!_initialized)
            {
                throw new InvalidOperationException("GemDensityRenderService must be initialized by the runtime before snapshots are applied.");
            }
        }

        private static void DestroyMaterial(Material? material)
        {
            if (material != null)
            {
                UnityEngine.Object.DestroyImmediate(material);
            }
        }
    }
}
