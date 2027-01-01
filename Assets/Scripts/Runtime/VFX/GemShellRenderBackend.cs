#nullable enable

using System;
using System.Runtime.InteropServices;
using StealEveryGem.Data;
using UnityEngine;
using UnityEngine.Rendering;

namespace StealEveryGem.VFX
{
    /// <summary>48-byte GPU layout mirrored by the SEG gem instanced shader.</summary>
    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    public struct GemGpuInstance
    {
        public Vector4 PositionScale;
        public Vector4 RotationQuaternion;
        public uint PackedGemShape;
        public uint PackedPrimaryColor;
        public uint PackedSecondaryColor;
        public uint VariationSeed;
    }

    internal sealed class GemShellRenderBackend : IDisposable
    {
        private sealed class ShapeResources
        {
            public GraphicsBuffer? InstanceBuffer;
            public readonly GraphicsBuffer[] ArgumentBuffers = new GraphicsBuffer[ProceduralGemMeshFactory.LodCount];
            public readonly GraphicsBuffer.IndirectDrawIndexedArgs[][] Arguments = new GraphicsBuffer.IndirectDrawIndexedArgs[ProceduralGemMeshFactory.LodCount][];
            public readonly MaterialPropertyBlock[] PropertyBlocks = new MaterialPropertyBlock[ProceduralGemMeshFactory.LodCount];
            public readonly int[] LodStarts = new int[ProceduralGemMeshFactory.LodCount];
            public readonly int[] LodCounts = new int[ProceduralGemMeshFactory.LodCount];
            public Bounds Bounds;
        }

        private readonly GemMeshLibrary _meshLibrary;
        private readonly Material _material;
        private readonly int _capacityPerShape;
        private readonly ShapeResources[] _resources;
        private readonly bool _useIndirect;
        private bool _disposed;
        private int _lastDrawCount;
        private int _lastRenderedInstances;

        public GemShellRenderBackend(GemMeshLibrary meshLibrary, Material material, int capacityPerShape)
        {
            _meshLibrary = meshLibrary ?? throw new ArgumentNullException(nameof(meshLibrary));
            _material = material ?? throw new ArgumentNullException(nameof(material));
            if (capacityPerShape <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(capacityPerShape));
            }

            _capacityPerShape = capacityPerShape;
            _useIndirect = SystemInfo.supportsComputeShaders && SystemInfo.supportsIndirectArgumentsBuffer;
            _resources = new ShapeResources[GemMeshLibrary.ShapeCount];
            for (int shape = 0; shape < _resources.Length; shape++)
            {
                var resources = new ShapeResources
                {
                    InstanceBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, capacityPerShape, Marshal.SizeOf<GemGpuInstance>()),
                    Bounds = new Bounds(Vector3.zero, Vector3.one)
                };
                resources.InstanceBuffer.name = $"SEG_GemInstances_Shape{shape}";
                for (int lod = 0; lod < ProceduralGemMeshFactory.LodCount; lod++)
                {
                    resources.ArgumentBuffers[lod] = new GraphicsBuffer(GraphicsBuffer.Target.IndirectArguments, 1, GraphicsBuffer.IndirectDrawIndexedArgs.size);
                    resources.ArgumentBuffers[lod].name = $"SEG_GemArgs_Shape{shape}_Lod{lod}";
                    resources.Arguments[lod] = new GraphicsBuffer.IndirectDrawIndexedArgs[1];
                    resources.PropertyBlocks[lod] = new MaterialPropertyBlock();
                }

                _resources[shape] = resources;
            }
        }

        public GemRenderBackendKind BackendKind => !_useIndirect ? GemRenderBackendKind.ProceduralInstancedFallback : GemRenderBackendKind.IndirectGraphicsBuffer;
        public int LastDrawCount => _lastDrawCount;
        public int LastRenderedInstances => _lastRenderedInstances;
        public long GpuInstanceBytes => (long)GemMeshLibrary.ShapeCount * _capacityPerShape * Marshal.SizeOf<GemGpuInstance>();

        public void UploadShape(
            int shapeIndex,
            GemGpuInstance[] source,
            int sourceStart,
            int[] lodStarts,
            int[] lodCounts,
            Bounds bounds)
        {
            if (_disposed)
            {
                return;
            }

            ShapeResources resources = _resources[shapeIndex];
            int totalCount = 0;
            for (int lod = 0; lod < ProceduralGemMeshFactory.LodCount; lod++)
            {
                resources.LodStarts[lod] = lodStarts[lod];
                resources.LodCounts[lod] = lodCounts[lod];
                totalCount += lodCounts[lod];
            }

            resources.Bounds = bounds;
            if (totalCount > 0)
            {
                resources.InstanceBuffer!.SetData(source, sourceStart, 0, totalCount);
            }

            for (int lod = 0; lod < ProceduralGemMeshFactory.LodCount; lod++)
            {
                MaterialPropertyBlock block = resources.PropertyBlocks[lod];
                block.Clear();
                block.SetBuffer(Shader.PropertyToID("_GemInstances"), resources.InstanceBuffer);
                block.SetInt(Shader.PropertyToID("_InstanceIndexOffset"), lodStarts[lod]);

                Mesh mesh = _meshLibrary.GetMesh(shapeIndex, lod);
                GraphicsBuffer.IndirectDrawIndexedArgs args = resources.Arguments[lod][0];
                args.indexCountPerInstance = mesh.GetIndexCount(0);
                args.instanceCount = (uint)lodCounts[lod];
                args.startIndex = mesh.GetIndexStart(0);
                args.baseVertexIndex = mesh.GetBaseVertex(0);
                args.startInstance = 0;
                resources.Arguments[lod][0] = args;
                resources.ArgumentBuffers[lod].SetData(resources.Arguments[lod]);
            }
        }

        public void Render()
        {
            if (_disposed)
            {
                return;
            }

            _lastDrawCount = 0;
            _lastRenderedInstances = 0;
            for (int shape = 0; shape < _resources.Length; shape++)
            {
                ShapeResources resources = _resources[shape];
                for (int lod = 0; lod < ProceduralGemMeshFactory.LodCount; lod++)
                {
                    int count = resources.LodCounts[lod];
                    if (count <= 0)
                    {
                        continue;
                    }

                    Mesh mesh = _meshLibrary.GetMesh(shape, lod);
                    var renderParams = new RenderParams(_material)
                    {
                        worldBounds = resources.Bounds,
                        shadowCastingMode = ShadowCastingMode.Off,
                        receiveShadows = true,
                        lightProbeUsage = LightProbeUsage.BlendProbes,
                        reflectionProbeUsage = ReflectionProbeUsage.BlendProbes,
                        matProps = resources.PropertyBlocks[lod]
                    };

                    if (_useIndirect)
                    {
                        Graphics.RenderMeshIndirect(in renderParams, mesh, resources.ArgumentBuffers[lod], 1, 0);
                    }
                    else
                    {
                        Graphics.RenderMeshPrimitives(in renderParams, mesh, 0, count);
                    }

                    _lastDrawCount++;
                    _lastRenderedInstances += count;
                }
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            for (int shape = 0; shape < _resources.Length; shape++)
            {
                ShapeResources resources = _resources[shape];
                resources.InstanceBuffer?.Release();
                resources.InstanceBuffer = null;
                for (int lod = 0; lod < ProceduralGemMeshFactory.LodCount; lod++)
                {
                    resources.ArgumentBuffers[lod]?.Release();
                }
            }

            _disposed = true;
        }
    }

    internal sealed class GemShellRenderer : IDisposable
    {
        private readonly GemVisualQualitySettings _settings;
        private readonly GemMeshLibrary _meshLibrary;
        private readonly GemShellRenderBackend _backend;
        private readonly GemGpuInstance[] _scratch;
        private readonly int[] _keyCounts;
        private readonly int[] _keyOffsets;
        private readonly int[] _keyCursors;
        private readonly int[] _shapeLodStarts;
        private readonly int[] _shapeLodCounts;
        private GemVisualInstance[] _instances = Array.Empty<GemVisualInstance>();
        private Vector3 _lastCameraPosition;
        private bool _selectionDirty = true;
        private uint _contentRevision;
        private uint _preparedRevision;
        private Bounds _allBounds = new Bounds(Vector3.zero, Vector3.one);
        private int _renderedShellInstances;

        public GemShellRenderer(GemVisualQualitySettings settings, GemMeshLibrary meshLibrary, Material material)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _meshLibrary = meshLibrary ?? throw new ArgumentNullException(nameof(meshLibrary));
            _backend = new GemShellRenderBackend(meshLibrary, material, settings.MaxShellInstances);
            int keyCount = GemMeshLibrary.ShapeCount * ProceduralGemMeshFactory.LodCount;
            _scratch = new GemGpuInstance[settings.MaxShellInstances];
            _keyCounts = new int[keyCount];
            _keyOffsets = new int[keyCount];
            _keyCursors = new int[keyCount];
            _shapeLodStarts = new int[ProceduralGemMeshFactory.LodCount];
            _shapeLodCounts = new int[ProceduralGemMeshFactory.LodCount];
        }

        public GemRenderBackendKind BackendKind => _backend.BackendKind;
        public int LastDrawCount => _backend.LastDrawCount;
        public int RenderedShellInstances => _renderedShellInstances;
        public long GpuInstanceBytes => _backend.GpuInstanceBytes;

        public void SetContent(GemVisualInstance[] instances, uint contentRevision)
        {
            _instances = instances ?? Array.Empty<GemVisualInstance>();
            _contentRevision = contentRevision;
            _selectionDirty = true;
            if (_instances.Length == 0)
            {
                _allBounds = new Bounds(Vector3.zero, Vector3.one);
                return;
            }

            _allBounds = new Bounds(_instances[0].Position, Vector3.zero);
            for (int i = 1; i < _instances.Length; i++)
            {
                _allBounds.Encapsulate(_instances[i].Position);
            }

            float padding = _settings.BaseGemDiameter * 3.0f;
            _allBounds.Expand(padding);
        }

        public void ForceRefresh()
        {
            _selectionDirty = true;
        }

        public void Render(Camera? camera)
        {
            Vector3 cameraPosition = camera != null ? camera.transform.position : Vector3.zero;
            if (_selectionDirty || _preparedRevision != _contentRevision ||
                (cameraPosition - _lastCameraPosition).sqrMagnitude >= _settings.CameraRebuildHysteresis * _settings.CameraRebuildHysteresis)
            {
                Prepare(cameraPosition);
                _lastCameraPosition = cameraPosition;
                _selectionDirty = false;
                _preparedRevision = _contentRevision;
            }

            _backend.Render();
        }

        private void Prepare(Vector3 cameraPosition)
        {
            Array.Clear(_keyCounts, 0, _keyCounts.Length);
            Array.Clear(_keyCursors, 0, _keyCursors.Length);
            float detailRadiusSquared = _settings.DetailRadius * _settings.DetailRadius;
            float nearSquared = _settings.NearLodDistance * _settings.NearLodDistance;
            float midSquared = _settings.MidLodDistance * _settings.MidLodDistance;

            for (int i = 0; i < _instances.Length; i++)
            {
                float distanceSquared = (_instances[i].Position - cameraPosition).sqrMagnitude;
                if (distanceSquared > detailRadiusSquared)
                {
                    continue;
                }

                int lod = distanceSquared <= nearSquared ? 0 : distanceSquared <= midSquared ? 1 : 2;
                int shape = GemMeshLibrary.GetShapeIndex(_instances[i].Shape);
                _keyCounts[shape * ProceduralGemMeshFactory.LodCount + lod]++;
            }

            int offset = 0;
            for (int key = 0; key < _keyCounts.Length; key++)
            {
                _keyOffsets[key] = offset;
                offset += _keyCounts[key];
            }

            for (int i = 0; i < _instances.Length; i++)
            {
                GemVisualInstance instance = _instances[i];
                float distanceSquared = (instance.Position - cameraPosition).sqrMagnitude;
                if (distanceSquared > detailRadiusSquared)
                {
                    continue;
                }

                int lod = distanceSquared <= nearSquared ? 0 : distanceSquared <= midSquared ? 1 : 2;
                int shape = GemMeshLibrary.GetShapeIndex(instance.Shape);
                int key = shape * ProceduralGemMeshFactory.LodCount + lod;
                int destination = _keyOffsets[key] + _keyCursors[key]++;
                _scratch[destination] = Convert(instance);
            }

            _renderedShellInstances = 0;
            for (int shape = 0; shape < GemMeshLibrary.ShapeCount; shape++)
            {
                int firstKey = shape * ProceduralGemMeshFactory.LodCount;
                int shapeStart = _keyOffsets[firstKey];
                int totalShapeCount = 0;
                for (int lod = 0; lod < ProceduralGemMeshFactory.LodCount; lod++)
                {
                    int key = firstKey + lod;
                    _shapeLodStarts[lod] = _keyOffsets[key] - shapeStart;
                    _shapeLodCounts[lod] = _keyCounts[key];
                    totalShapeCount += _keyCounts[key];
                }

                _backend.UploadShape(shape, _scratch, shapeStart, _shapeLodStarts, _shapeLodCounts, _allBounds);
                _renderedShellInstances += totalShapeCount;
            }
        }

        private static GemGpuInstance Convert(GemVisualInstance instance)
        {
            Quaternion rotation = instance.Rotation;
            return new GemGpuInstance
            {
                PositionScale = new Vector4(instance.Position.x, instance.Position.y, instance.Position.z, instance.Scale),
                RotationQuaternion = new Vector4(rotation.x, rotation.y, rotation.z, rotation.w),
                PackedGemShape = GemGpuPacking.PackGemAndShape(instance.Gem, instance.Shape),
                PackedPrimaryColor = GemGpuPacking.PackColor(instance.PrimaryColor),
                PackedSecondaryColor = GemGpuPacking.PackColor(instance.SecondaryColor),
                VariationSeed = instance.VariationSeed
            };
        }

        public void Dispose()
        {
            _backend.Dispose();
        }
    }
}
