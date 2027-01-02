using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace StealEveryGem.World.SpikeGemRender
{
    /// <summary>
    /// Self-contained rendering spike driver. It owns chunk render data and indirect/direct GPU batches,
    /// while individual gems remain matrix records rather than GameObjects.
    /// Density coordinates are generated once in world XZ space; moving the transform after initialization
    /// does not move the deposit field.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Steal Every Gem/World/Spike Gem Render Controller")]
    public sealed class SpikeGemRenderController : MonoBehaviour
    {
        [SerializeField] private GemDensityFieldSettings densitySettings = GemDensityFieldSettings.CreateVaultSpike();
        [SerializeField] private GemVisualPlanSettings visualPlanSettings = GemVisualPlanSettings.CreateDefault();
        [SerializeField] private GemLayerVisual[] layerVisuals = GemLayerVisual.CreateVaultDefaults();
        [SerializeField] private bool generateOnEnable = true;
        [SerializeField] private bool useTransformPositionAsCenter = true;
        [SerializeField] private bool preferIndirectRendering = true;
        [SerializeField] private Shader indirectGemShader = null;
        [SerializeField] private Camera overrideCamera = null;
        [SerializeField] private int meshSeed = 911;
        [SerializeField] private int radialSegments = ProceduralGemMeshBaker.DefaultRadialSegments;
        [SerializeField] private float cullingDistance = 105f;
        [SerializeField] private float refreshInterval = 0.2f;
        [SerializeField] private float lodNearDistance = 28f;
        [SerializeField] private float lodMidDistance = 58f;

        private readonly Dictionary<GemChunkCoord, ChunkRenderData> _chunkRenderData = new Dictionary<GemChunkCoord, ChunkRenderData>();
        private readonly List<GemInstanceTransform> _instanceScratch = new List<GemInstanceTransform>(512);
        private GemDensityField _densityField;
        private ProceduralGemMeshFactory _meshFactory;
        private Dictionary<GemVisualShape, Mesh> _meshes;
        private Material[] _materials;
        private Plane[] _frustumPlanes;
        private bool _initialized;
        private bool _useIndirect;
        private GemMoundSettings _moundSettings;
        private GemMoundRenderer _mound;
        private bool _chamberEmptied;
        private float _nextRefreshTime;

        public event Action<GemExcavationResult> Excavated;

        public GemDensityField DensityField => _densityField;
        public bool IsInitialized => _initialized;
        public bool UsingIndirectRendering => _useIndirect;
        public long RemainingVirtualGems => _densityField != null ? _densityField.RemainingCount : 0L;
        public int RenderedInstanceBudgetPerChunk => visualPlanSettings.MaxInstancesPerChunk;

        public bool HasAvailableGems(Vector3 center, float radius)
        {
            EnsureInitialized();
            return _densityField.HasAvailableGemsInCircle(center, radius);
        }

        private void OnEnable()
        {
            if (generateOnEnable && !_initialized)
            {
                Initialize();
            }
        }

        private void OnDestroy()
        {
            DisposeRenderResources();
            _initialized = false;
        }

        public void Initialize()
        {
            DisposeRenderResources();

            var generationSettings = densitySettings;
            if (useTransformPositionAsCenter)
            {
                generationSettings.Center = new Vector2(transform.position.x, transform.position.z);
            }

            generationSettings.Validate();
            visualPlanSettings.Validate();
            EnsureLayerVisuals(generationSettings.LayerCount);

            _densityField = new GemDensityField(generationSettings);
            _meshFactory = new ProceduralGemMeshFactory();
            _meshes = new Dictionary<GemVisualShape, Mesh>();
            _useIndirect = CanUseIndirectRendering(out var indirectShader);
            CreateMeshes();
            CreateMaterials(indirectShader);
            CreateChunkRenderData();
            _mound = GemMoundRenderer.TryCreate(transform, _densityField, layerVisuals, _moundSettings);
            _nextRefreshTime = 0f;
            _initialized = true;
        }

        public void Configure(
            GemDensityFieldSettings density,
            GemVisualPlanSettings visualPlan,
            GemLayerVisual[] visuals,
            bool generateWhenEnabled = true)
        {
            densitySettings = density;
            visualPlanSettings = visualPlan;
            layerVisuals = visuals != null && visuals.Length != 0 ? visuals : GemLayerVisual.CreateVaultDefaults();
            generateOnEnable = generateWhenEnabled;
        }

        /// <summary>Adds the continuous crust under the gems. Takes effect on the next initialize or rebuild.</summary>
        public void ConfigureMound(GemMoundSettings mound)
        {
            mound.Validate();
            _moundSettings = mound;
        }

        /// <summary>
        /// Hides leftover visual gems once the authoritative ledger reports an empty chamber. The density field is untouched.
        /// </summary>
        public void SetChamberEmptied(bool emptied)
        {
            _chamberEmptied = emptied;
            if (_mound != null)
            {
                _mound.Visible = !emptied;
            }
        }

        public void RebuildFromSettings()
        {
            _initialized = false;
            Initialize();
        }

        public GemExcavationResult Excavate(Vector3 center, float radius, long requestedCount)
        {
            EnsureInitialized();
            return FinalizeExcavation(_densityField.ExcavateCircle(center, radius, requestedCount));
        }

        public GemExcavationResult ExcavateExact(Vector3 center, float radius, ulong requestedCount)
        {
            EnsureInitialized();
            return FinalizeExcavation(_densityField.ExcavateExact(center, radius, requestedCount));
        }

        private GemExcavationResult FinalizeExcavation(GemExcavationResult result)
        {
            for (var i = 0; i < result.Chunks.Length; i++)
            {
                if (_chunkRenderData.TryGetValue(result.Chunks[i].Coord, out var data))
                {
                    data.IsDirty = true;
                }
            }

            if (result.RemovedAny)
            {
                Excavated?.Invoke(result);
            }

            return result;
        }

        public void MarkAllChunksDirty()
        {
            _mound?.Invalidate();
            MarkChunkPlansDirty();
        }

        private void MarkChunkPlansDirty()
        {
            foreach (var pair in _chunkRenderData)
            {
                pair.Value.IsDirty = true;
            }
        }

        private void LateUpdate()
        {
            if (!_initialized || _densityField == null || _chamberEmptied)
            {
                return;
            }

            if (Time.unscaledTime >= _nextRefreshTime)
            {
                RefreshVisibleChunks();
                _nextRefreshTime = Time.unscaledTime + Mathf.Max(0.05f, refreshInterval);
            }

            DrawVisibleChunks();
        }

        private void EnsureInitialized()
        {
            if (!_initialized)
            {
                Initialize();
            }
        }

        private void RefreshVisibleChunks()
        {
            if (_mound != null && _mound.RefreshIfChanged())
            {
                // Seated heights blend across chunk borders, so neighbors of an excavated chunk move too.
                MarkChunkPlansDirty();
            }

            var camera = overrideCamera != null ? overrideCamera : Camera.main;
            var cameraPosition = camera != null ? camera.transform.position : new Vector3(_densityField.Settings.Center.x, 30f, _densityField.Settings.Center.y);
            if (camera != null)
            {
                _frustumPlanes = GeometryUtility.CalculateFrustumPlanes(camera);
            }

            foreach (var pair in _chunkRenderData)
            {
                var data = pair.Value;
                var bounds = _densityField.GetChunkWorldBounds(pair.Key);
                var horizontalDistance = Vector2.Distance(
                    new Vector2(cameraPosition.x, cameraPosition.z),
                    new Vector2(bounds.center.x, bounds.center.z));
                var chunkRadius = Mathf.Sqrt(2f) * densitySettings.ChunkSize * 0.5f;
                var edgeDistance = Mathf.Max(0f, horizontalDistance - chunkRadius);
                var visible = edgeDistance <= cullingDistance;
                if (visible && camera != null)
                {
                    visible = GeometryUtility.TestPlanesAABB(_frustumPlanes, bounds);
                }

                data.IsVisible = visible;
                if (!visible)
                {
                    continue;
                }

                var lodStride = GetLodStride(edgeDistance);
                if (data.IsDirty || data.BuiltVersion != data.Chunk.Version || data.BuiltLodStride != lodStride)
                {
                    RebuildChunk(data, lodStride);
                }
            }
        }

        private int GetLodStride(float edgeDistance)
        {
            if (edgeDistance >= lodMidDistance)
            {
                return 4;
            }

            return edgeDistance >= lodNearDistance ? 2 : 1;
        }

        private void RebuildChunk(ChunkRenderData data, int lodStride)
        {
            data.ClearBatches();
            _instanceScratch.Clear();
            GemVisibleInstancePlanner.PlanChunk(_densityField, data.Chunk, visualPlanSettings, lodStride, _instanceScratch);
            _mound?.Surface.SeatInstances(_instanceScratch);
            var batches = GemInstanceBatchBuilder.Build(_instanceScratch, layerVisuals);
            data.Batches.AddRange(batches);

            if (_useIndirect)
            {
                for (var i = 0; i < batches.Count; i++)
                {
                    var batch = batches[i];
                    var indirectBatch = new GemIndirectDrawBatch(Mathf.Max(1, batch.Count));
                    indirectBatch.Update(_meshes[batch.Shape], _materials[batch.LayerIndex], batch.Bounds, batch.Matrices, batch.Count);
                    data.IndirectBatches.Add(indirectBatch);
                }
            }

            data.BuiltVersion = data.Chunk.Version;
            data.BuiltLodStride = lodStride;
            data.IsDirty = false;
        }

        private void DrawVisibleChunks()
        {
            foreach (var pair in _chunkRenderData)
            {
                var data = pair.Value;
                if (!data.IsVisible)
                {
                    continue;
                }

                for (var batchIndex = 0; batchIndex < data.Batches.Count; batchIndex++)
                {
                    var batch = data.Batches[batchIndex];
                    if (batch.Count == 0)
                    {
                        continue;
                    }

                    if (_useIndirect)
                    {
                        data.IndirectBatches[batchIndex].Draw(gameObject.layer);
                        continue;
                    }

                    Graphics.DrawMeshInstanced(
                        _meshes[batch.Shape],
                        0,
                        _materials[batch.LayerIndex],
                        batch.Matrices,
                        batch.Count,
                        null,
                        ShadowCastingMode.Off,
                        true,
                        gameObject.layer);
                }
            }
        }

        private bool CanUseIndirectRendering(out Shader shader)
        {
            shader = indirectGemShader != null ? indirectGemShader : Shader.Find("StealEveryGem/ProceduralGemInstanced");
            return preferIndirectRendering
                && shader != null
                && SystemInfo.supportsInstancing
                && SystemInfo.supportsComputeShaders
                && SystemInfo.supportsIndirectArgumentsBuffer;
        }

        private void CreateMeshes()
        {
            var boundsCenter = new Vector3(_densityField.Settings.Center.x, -_densityField.Settings.ExcavationDepthScale * 0.5f, _densityField.Settings.Center.y);
            var boundsSize = new Vector3(
                _densityField.Settings.SpanX + 2f,
                _densityField.Settings.ExcavationDepthScale + _densityField.Settings.SurfaceAmplitude * 2f + 5f,
                _densityField.Settings.SpanZ + 2f);

            for (var i = 0; i < layerVisuals.Length; i++)
            {
                var shape = layerVisuals[i].Shape;
                if (_meshes.ContainsKey(shape))
                {
                    continue;
                }

                var mesh = _meshFactory.GetMesh(shape, meshSeed + (int)shape * 1000, visualPlanSettings.RadialSegments > 0 ? visualPlanSettings.RadialSegments : radialSegments);
                mesh.bounds = new Bounds(boundsCenter, boundsSize);
                _meshes.Add(shape, mesh);
            }
        }

        private void CreateMaterials(Shader indirectShader)
        {
            Shader shader;
            if (_useIndirect)
            {
                shader = indirectShader;
            }
            else
            {
                shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null)
                {
                    shader = Shader.Find("Standard");
                }
            }

            if (shader == null)
            {
                throw new InvalidOperationException("No compatible gem material shader was found.");
            }

            _materials = new Material[layerVisuals.Length];
            for (var i = 0; i < layerVisuals.Length; i++)
            {
                var visual = layerVisuals[i];
                var material = new Material(shader)
                {
                    name = $"ProceduralGem_{visual.Id}",
                    hideFlags = HideFlags.HideAndDontSave,
                    enableInstancing = true
                };

                if (material.HasProperty("_BaseColor"))
                {
                    material.SetColor("_BaseColor", visual.Color);
                }

                if (material.HasProperty("_Color"))
                {
                    material.SetColor("_Color", visual.Color);
                }

                if (material.HasProperty("_DeepColor"))
                {
                    material.SetColor("_DeepColor", visual.DeepColor);
                }

                if (material.HasProperty("_FireColor"))
                {
                    material.SetColor("_FireColor", visual.FireColor);
                }

                if (material.HasProperty("_Smoothness"))
                {
                    material.SetFloat("_Smoothness", visual.Smoothness);
                }

                if (material.HasProperty("_Metallic"))
                {
                    material.SetFloat("_Metallic", visual.Metallic);
                }

                if (material.HasProperty("_EmissionIntensity"))
                {
                    material.SetFloat("_EmissionIntensity", visual.Emission);
                }

                if (visual.Emission > 0f && material.HasProperty("_EmissionColor"))
                {
                    material.EnableKeyword("_EMISSION");
                    material.SetColor("_EmissionColor", visual.Color * visual.Emission);
                }

                _materials[i] = material;
            }
        }

        private void CreateChunkRenderData()
        {
            _chunkRenderData.Clear();
            var coords = _densityField.GetChunkCoordsSorted();
            for (var i = 0; i < coords.Length; i++)
            {
                if (!_densityField.TryGetChunk(coords[i], out var densityChunk))
                {
                    continue;
                }

                _chunkRenderData.Add(coords[i], new ChunkRenderData(densityChunk));
            }
        }

        private void EnsureLayerVisuals(int layerCount)
        {
            var defaults = layerCount <= GemLayerVisual.CreateVaultDefaults().Length
                ? GemLayerVisual.CreateVaultDefaults()
                : GemLayerVisual.CreateFullDefaults();

            if (layerVisuals == null || layerVisuals.Length != layerCount)
            {
                var resized = new GemLayerVisual[layerCount];
                for (var i = 0; i < resized.Length; i++)
                {
                    if (layerVisuals != null && i < layerVisuals.Length && layerVisuals[i] != null)
                    {
                        resized[i] = layerVisuals[i];
                    }
                    else
                    {
                        resized[i] = defaults[i % defaults.Length];
                    }
                }

                layerVisuals = resized;
                return;
            }

            for (var i = 0; i < layerVisuals.Length; i++)
            {
                if (layerVisuals[i] == null)
                {
                    layerVisuals[i] = defaults[i % defaults.Length];
                }
            }
        }

        private void DisposeRenderResources()
        {
            foreach (var pair in _chunkRenderData)
            {
                pair.Value.DisposeBatches();
            }

            _chunkRenderData.Clear();

            if (_materials != null)
            {
                for (var i = 0; i < _materials.Length; i++)
                {
                    DestroyUnityObject(_materials[i]);
                }

                _materials = null;
            }

            if (_meshFactory != null)
            {
                _meshFactory.Dispose();
                _meshFactory = null;
            }

            _mound?.Dispose();
            _mound = null;
            _meshes = null;
            _useIndirect = false;
        }

        private static void DestroyUnityObject(UnityEngine.Object value)
        {
            if (value == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(value);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(value);
            }
        }

        private sealed class ChunkRenderData
        {
            public ChunkRenderData(GemDensityChunk chunk)
            {
                Chunk = chunk;
                BuiltVersion = -1;
                BuiltLodStride = 0;
                IsDirty = true;
            }

            public GemDensityChunk Chunk { get; }
            public List<GemInstanceBatch> Batches { get; } = new List<GemInstanceBatch>();
            public List<GemIndirectDrawBatch> IndirectBatches { get; } = new List<GemIndirectDrawBatch>();
            public int BuiltVersion { get; set; }
            public int BuiltLodStride { get; set; }
            public bool IsDirty { get; set; }
            public bool IsVisible { get; set; }

            public void ClearBatches()
            {
                DisposeBatches();
                Batches.Clear();
            }

            public void DisposeBatches()
            {
                for (var i = 0; i < IndirectBatches.Count; i++)
                {
                    IndirectBatches[i].Dispose();
                }

                IndirectBatches.Clear();
                Batches.Clear();
            }
        }
    }
}
