#nullable enable

using System;
using System.Runtime.InteropServices;
using StealEveryGem.Core.Bootstrap;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Events;
using StealEveryGem.Core.Services;
using StealEveryGem.Core.Time;
using StealEveryGem.Data;
using UnityEngine;
using UnityEngine.Rendering;

namespace StealEveryGem.VFX
{
    public readonly struct GemStreamVisualMetrics
    {
        public GemStreamVisualMetrics(int capacity, int activeCount, int spawnedThisSecond, int droppedCount, int drawCount)
        {
            Capacity = capacity;
            ActiveCount = activeCount;
            SpawnedThisSecond = spawnedThisSecond;
            DroppedCount = droppedCount;
            DrawCount = drawCount;
        }

        public int Capacity { get; }
        public int ActiveCount { get; }
        public int SpawnedThisSecond { get; }
        public int DroppedCount { get; }
        public int DrawCount { get; }
    }

    public interface IGemCollectionStreamVisualService
    {
        GemStreamVisualMetrics Metrics { get; }

        int SpawnStream(GemCollectionStreamRequestedEvent streamEvent);
    }

    /// <summary>
    /// Fixed-capacity pooled cosmetic gem flights. Flights visualize already-committed ledger transactions;
    /// they carry no inventory value and never mutate gameplay state.
    /// </summary>
    public sealed class GemCollectionStreamVisualService : IGemCollectionStreamVisualService, IInitializableService, ITickableService, IShutdownService, IDisposable
    {
        private const int MaxActiveGems = 768;
        private const int MaxSpawnedPerEvent = 48;

        private struct StreamGem
        {
            public Vector3 Start;
            public Vector3 Control;
            public Vector3 End;
            public Quaternion Rotation;
            public Vector3 SpinAxis;
            public float SpinDegreesPerSecond;
            public float Age;
            public float Duration;
            public float Scale;
            public GemVisualShapeHint Shape;
            public Color32 PrimaryColor;
            public Color32 SecondaryColor;
            public uint Seed;
            public bool Active;
        }

        private readonly GemCatalog _catalog;
        private readonly GemVisualQualitySettings _settings;
        private readonly GemDefinition[][] _chamberGems;
        private readonly StreamGem[] _gems = new StreamGem[MaxActiveGems];
        private readonly GemGpuInstance[][] _shapeInstances = new GemGpuInstance[GemMeshLibrary.ShapeCount][];
        private readonly int[] _shapeCounts = new int[GemMeshLibrary.ShapeCount];
        private readonly GraphicsBuffer?[] _shapeBuffers = new GraphicsBuffer?[GemMeshLibrary.ShapeCount];
        private readonly MaterialPropertyBlock[] _propertyBlocks = new MaterialPropertyBlock[GemMeshLibrary.ShapeCount];
        private GemMeshLibrary? _meshLibrary;
        private Material? _material;
        private EventSubscription _streamSubscription;
        private Bounds _bounds = new Bounds(Vector3.zero, Vector3.one);
        private int _activeCount;
        private int _droppedCount;
        private int _spawnedThisSecond;
        private float _metricSecondTimer;
        private int _lastDrawCount;
        private bool _initialized;
        private bool _disposed;

        public GemCollectionStreamVisualService(GemCatalog catalog, GemVisualQualitySettings settings)
        {
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _chamberGems = new GemDefinition[4][];
            for (int chamber = 1; chamber <= 3; chamber++)
            {
                var gems = catalog.GetGemsForChamber((ChamberId)chamber);
                _chamberGems[chamber] = gems.Count == 0 ? Array.Empty<GemDefinition>() : new GemDefinition[gems.Count];
                for (int i = 0; i < gems.Count; i++)
                {
                    _chamberGems[chamber][i] = gems[i];
                }
            }

            for (int shape = 0; shape < GemMeshLibrary.ShapeCount; shape++)
            {
                _shapeInstances[shape] = new GemGpuInstance[MaxActiveGems];
            }
        }

        public GemStreamVisualMetrics Metrics => new GemStreamVisualMetrics(MaxActiveGems, _activeCount, _spawnedThisSecond, _droppedCount, _lastDrawCount);

        public void Initialize(GameRuntimeContext context)
        {
            if (_initialized)
            {
                return;
            }

            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            _meshLibrary = new GemMeshLibrary();
            _material = VaultArtMaterialFactory.CreateGemShellMaterial();
            for (int shape = 0; shape < GemMeshLibrary.ShapeCount; shape++)
            {
                _shapeBuffers[shape] = new GraphicsBuffer(GraphicsBuffer.Target.Structured, MaxActiveGems, Marshal.SizeOf<GemGpuInstance>());
                _shapeBuffers[shape]!.name = $"SEG_StreamGemInstances_Shape{shape}";
                _propertyBlocks[shape] = new MaterialPropertyBlock();
                _propertyBlocks[shape].SetBuffer(Shader.PropertyToID("_GemInstances"), _shapeBuffers[shape]);
                _propertyBlocks[shape].SetInt(Shader.PropertyToID("_InstanceIndexOffset"), 0);
            }

            _streamSubscription = context.Events.Subscribe<GemCollectionStreamRequestedEvent>(OnStreamRequested);
            _initialized = true;
        }

        public int SpawnStream(GemCollectionStreamRequestedEvent streamEvent)
        {
            if (!_initialized || _disposed)
            {
                return 0;
            }

            if (!IsFinite(streamEvent.SourcePosition) || !IsFinite(streamEvent.DestinationPosition) || streamEvent.GemCount <= 0L)
            {
                return 0;
            }

            int desired = Mathf.Clamp(Mathf.CeilToInt(Mathf.Sqrt((float)Math.Min(streamEvent.GemCount, 100000000L))), 1, MaxSpawnedPerEvent);
            float duration = Mathf.Clamp(streamEvent.DurationSeconds, 0.18f, 2.8f);
            int spawned = 0;
            for (int i = 0; i < desired; i++)
            {
                ulong seed = GemVisualHash.Hash((uint)streamEvent.DeterministicSeed, i, (int)streamEvent.Tool, (int)streamEvent.Chamber, 919);
                SpawnOne(streamEvent, duration, seed);
                spawned++;
            }

            _spawnedThisSecond += spawned;
            return spawned;
        }

        public void Tick(GameTick tick)
        {
            if (!_initialized || _disposed)
            {
                return;
            }

            float deltaTime = (float)tick.DeltaTime;
            _metricSecondTimer += deltaTime;
            if (_metricSecondTimer >= 1.0f)
            {
                _metricSecondTimer = 0.0f;
                _spawnedThisSecond = 0;
            }

            UpdateGems(deltaTime);
            UploadAndRender();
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

            if (_streamSubscription.IsValid)
            {
                _streamSubscription.Dispose();
            }

            for (int shape = 0; shape < GemMeshLibrary.ShapeCount; shape++)
            {
                _shapeBuffers[shape]?.Release();
                _shapeBuffers[shape] = null;
            }

            _meshLibrary?.Dispose();
            if (_material != null)
            {
                UnityEngine.Object.DestroyImmediate(_material);
                _material = null;
            }

            _disposed = true;
        }

        private void OnStreamRequested(GemCollectionStreamRequestedEvent streamEvent)
        {
            SpawnStream(streamEvent);
        }

        private void SpawnOne(GemCollectionStreamRequestedEvent streamEvent, float duration, ulong seed)
        {
            int index = FindReusableIndex();
            if (index < 0)
            {
                _droppedCount++;
                return;
            }

            GemDefinition definition = SelectGemDefinition(streamEvent.Chamber, seed);
            float side = GemVisualHash.Range(seed ^ 0x10UL, -1.0f, 1.0f);
            float lift = GemVisualHash.Range(seed ^ 0x20UL, 0.8f, 2.2f) + Vector3.Distance(streamEvent.SourcePosition, streamEvent.DestinationPosition) * 0.12f;
            Vector3 midpoint = (streamEvent.SourcePosition + streamEvent.DestinationPosition) * 0.5f;
            Vector3 lateral = Vector3.Cross(Vector3.up, streamEvent.DestinationPosition - streamEvent.SourcePosition);
            if (lateral.sqrMagnitude > 0.001f)
            {
                lateral.Normalize();
                lateral *= side * GemVisualHash.Range(seed ^ 0x30UL, 0.15f, 0.85f);
            }

            Vector3 start = streamEvent.SourcePosition + new Vector3(
                GemVisualHash.Range(seed ^ 0x40UL, -0.16f, 0.16f),
                GemVisualHash.Range(seed ^ 0x50UL, -0.03f, 0.10f),
                GemVisualHash.Range(seed ^ 0x60UL, -0.16f, 0.16f));

            _gems[index] = new StreamGem
            {
                Start = start,
                Control = midpoint + Vector3.up * lift + lateral,
                End = streamEvent.DestinationPosition,
                Rotation = GemVisualMath.EulerZxy(
                    GemVisualHash.Range(seed ^ 0x70UL, 0.0f, 360.0f),
                    GemVisualHash.Range(seed ^ 0x80UL, 0.0f, 360.0f),
                    GemVisualHash.Range(seed ^ 0x90UL, 0.0f, 360.0f)),
                SpinAxis = NormalizedSpinAxis(new Vector3(
                    GemVisualHash.Range(seed ^ 0xA0UL, -1.0f, 1.0f),
                    GemVisualHash.Range(seed ^ 0xB0UL, -1.0f, 1.0f),
                    GemVisualHash.Range(seed ^ 0xC0UL, -1.0f, 1.0f))),
                SpinDegreesPerSecond = GemVisualHash.Range(seed ^ 0xD0UL, 240.0f, 920.0f),
                Age = -GemVisualHash.Range(seed ^ 0xE0UL, 0.0f, 0.12f),
                Duration = duration * GemVisualHash.Range(seed ^ 0xF0UL, 0.82f, 1.18f),
                Scale = _settings.BaseGemDiameter * GemVisualHash.Range(seed ^ 0x100UL, 0.78f, 1.08f),
                Shape = definition.ShapeHint,
                PrimaryColor = definition.PrimaryColor,
                SecondaryColor = definition.SecondaryColor,
                Seed = GemVisualHash.QuantizeToUInt(seed),
                Active = true
            };
        }

        private int FindReusableIndex()
        {
            for (int i = 0; i < MaxActiveGems; i++)
            {
                if (!_gems[i].Active)
                {
                    return i;
                }
            }

            float oldestAge = float.MinValue;
            int oldest = 0;
            for (int i = 0; i < MaxActiveGems; i++)
            {
                float normalizedAge = _gems[i].Age / Mathf.Max(0.001f, _gems[i].Duration);
                if (normalizedAge > oldestAge)
                {
                    oldestAge = normalizedAge;
                    oldest = i;
                }
            }

            return oldest;
        }

        private static Vector3 NormalizedSpinAxis(Vector3 value)
        {
            if (value.sqrMagnitude <= 0.000001f)
            {
                return Vector3.up;
            }

            return value.normalized;
        }

        private GemDefinition SelectGemDefinition(ChamberId chamber, ulong seed)
        {
            GemDefinition[]? gems = (int)chamber >= 0 && (int)chamber < _chamberGems.Length ? _chamberGems[(int)chamber] : null;
            if (gems == null || gems.Length == 0)
            {
                gems = _chamberGems[(int)ChamberId.Vault];
            }

            if ((gems == null || gems.Length == 0) && _catalog.TryGet(GemId.Sapphire, out GemDefinition fallback))
            {
                return fallback;
            }

            if (gems == null || gems.Length == 0)
            {
                throw new InvalidOperationException("The gem catalog contains no renderable gem definitions.");
            }

            return gems[(int)(seed % (ulong)gems.Length)];
        }

        private void UpdateGems(float deltaTime)
        {
            _activeCount = 0;
            bool first = true;
            for (int i = 0; i < MaxActiveGems; i++)
            {
                if (!_gems[i].Active)
                {
                    continue;
                }

                _gems[i].Age += deltaTime;
                if (_gems[i].Age >= _gems[i].Duration)
                {
                    _gems[i].Active = false;
                    continue;
                }

                if (_gems[i].Age < 0.0f)
                {
                    continue;
                }

                float t = Mathf.Clamp01(_gems[i].Age / _gems[i].Duration);
                float eased = t * t * (3.0f - 2.0f * t);
                Vector3 position = Bezier(_gems[i].Start, _gems[i].Control, _gems[i].End, eased);
                if (first)
                {
                    _bounds = new Bounds(position, Vector3.one * 0.2f);
                    first = false;
                }
                else
                {
                    _bounds.Encapsulate(position);
                }

                _activeCount++;
            }
        }

        private void UploadAndRender()
        {
            Array.Clear(_shapeCounts, 0, _shapeCounts.Length);
            for (int i = 0; i < MaxActiveGems; i++)
            {
                if (!_gems[i].Active || _gems[i].Age < 0.0f)
                {
                    continue;
                }

                float t = Mathf.Clamp01(_gems[i].Age / _gems[i].Duration);
                float eased = t * t * (3.0f - 2.0f * t);
                Vector3 position = Bezier(_gems[i].Start, _gems[i].Control, _gems[i].End, eased);
                Quaternion spin = GemVisualMath.AxisAngle(_gems[i].SpinAxis, _gems[i].SpinDegreesPerSecond * Mathf.Max(0.0f, _gems[i].Age)) * _gems[i].Rotation;
                float scale = _gems[i].Scale * Mathf.Lerp(1.0f, 0.46f, eased);
                int shape = GemMeshLibrary.GetShapeIndex(_gems[i].Shape);
                int write = _shapeCounts[shape]++;
                _shapeInstances[shape][write] = new GemGpuInstance
                {
                    PositionScale = new Vector4(position.x, position.y, position.z, scale),
                    RotationQuaternion = new Vector4(spin.x, spin.y, spin.z, spin.w),
                    PackedGemShape = GemGpuPacking.PackGemAndShape(GemId.None, _gems[i].Shape),
                    PackedPrimaryColor = GemGpuPacking.PackColor(_gems[i].PrimaryColor),
                    PackedSecondaryColor = GemGpuPacking.PackColor(_gems[i].SecondaryColor),
                    VariationSeed = _gems[i].Seed
                };
            }

            _lastDrawCount = 0;
            if (_activeCount == 0)
            {
                return;
            }

            _bounds.Expand(_settings.BaseGemDiameter * 4.0f);
            for (int shape = 0; shape < GemMeshLibrary.ShapeCount; shape++)
            {
                int count = _shapeCounts[shape];
                if (count == 0)
                {
                    continue;
                }

                _shapeBuffers[shape]!.SetData(_shapeInstances[shape], 0, 0, count);
                Mesh mesh = _meshLibrary!.GetMesh(shape, (int)GemVisualLod.Near);
                var renderParams = new RenderParams(_material!)
                {
                    worldBounds = _bounds,
                    shadowCastingMode = ShadowCastingMode.Off,
                    receiveShadows = true,
                    lightProbeUsage = LightProbeUsage.BlendProbes,
                    reflectionProbeUsage = ReflectionProbeUsage.BlendProbes,
                    matProps = _propertyBlocks[shape]
                };
                Graphics.RenderMeshPrimitives(in renderParams, mesh, 0, count);
                _lastDrawCount++;
            }
        }

        private static Vector3 Bezier(Vector3 start, Vector3 control, Vector3 end, float t)
        {
            float inverse = 1.0f - t;
            return start * (inverse * inverse) + control * (2.0f * inverse * t) + end * (t * t);
        }

        private static bool IsFinite(Vector3 value)
        {
            return IsFinite(value.x) && IsFinite(value.y) && IsFinite(value.z);
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }
}
