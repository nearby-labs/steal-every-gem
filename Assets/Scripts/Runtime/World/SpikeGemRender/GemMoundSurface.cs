using System;
using System.Collections.Generic;
using UnityEngine;

namespace StealEveryGem.World.SpikeGemRender
{
    /// <summary>
    /// Deterministic continuous surface derived from the density field: one welded mesh from pit wall to pit wall, plus
    /// the height query that seats instanced gems on it. It only reads the field, so it can never change gem counts.
    /// </summary>
    public sealed class GemMoundSurface
    {
        private const float EmptyBedShade = 0.16f;
        private const float CrustShade = 0.74f;
        private const float MinimumFleckShare = 0.07f;

        private readonly GemDensityField _field;
        private readonly GemMoundSettings _settings;
        private readonly GemDensityChunk[] _chunks;
        private readonly Color[] _layerColors;
        private readonly int _cellsX;
        private readonly int _cellsZ;
        private readonly int _side;
        private readonly int[] _sourceCells;
        private readonly float[] _cornerHeights;
        private readonly CellLook[] _cellLooks;
        private readonly float[] _layerWeights;

        public GemMoundSurface(GemDensityField field, IReadOnlyList<GemLayerVisual> layers, GemMoundSettings settings)
        {
            _field = field ?? throw new ArgumentNullException(nameof(field));
            if (layers == null || layers.Count < field.Settings.LayerCount)
            {
                throw new ArgumentException("The mound needs one visual per gem layer.", nameof(layers));
            }

            settings.Validate();
            _settings = settings;
            _side = field.Settings.CellsPerChunk;
            _cellsX = field.Settings.ChunksX * _side;
            _cellsZ = field.Settings.ChunksZ * _side;
            _chunks = new GemDensityChunk[field.Settings.ChunksX * field.Settings.ChunksZ];
            ResolveChunks();

            _layerColors = new Color[field.Settings.LayerCount];
            for (var i = 0; i < _layerColors.Length; i++)
            {
                _layerColors[i] = ToLinear(layers[i].Color);
            }

            _sourceCells = BuildSourceCells();
            _cornerHeights = new float[(_cellsX + 1) * (_cellsZ + 1)];
            _cellLooks = new CellLook[_cellsX * _cellsZ];
            _layerWeights = new float[field.Settings.LayerCount];
            BuildTopology();
            Refresh();
        }

        public Vector3[] Vertices { get; private set; }
        public Vector3[] Normals { get; private set; }
        /// <summary>Linear color of the even-numbered layer nearby. Alpha is 1 on treasure and 0 on a mined-out bed.</summary>
        public Color[] EvenLayers { get; private set; }
        /// <summary>
        /// Linear color of the odd-numbered layer nearby, with the share of crust gems that use it in w. Keeping each
        /// parity in its own slot means interpolation never averages two gem colors into grey.
        /// </summary>
        public Vector4[] OddLayers { get; private set; }
        public int[] Triangles { get; private set; }

        /// <summary>Re-reads the density field. Topology never changes, so callers can reuse their buffers.</summary>
        public void Refresh()
        {
            ResolveChunks();
            ReadCells();
            for (var z = 0; z <= _cellsZ; z++)
            {
                for (var x = 0; x <= _cellsX; x++)
                {
                    _cornerHeights[z * (_cellsX + 1) + x] = 0.25f
                        * (ReadHeight(x - 1, z - 1) + ReadHeight(x, z - 1) + ReadHeight(x - 1, z) + ReadHeight(x, z));
                }
            }

            const float probe = 0.12f;
            for (var i = 0; i < Vertices.Length; i++)
            {
                var vertex = Vertices[i];
                vertex.y = SampleHeight(vertex.x, vertex.z) - _settings.CrustOffset;
                Vertices[i] = vertex;
                var slopeX = SampleHeight(vertex.x - probe, vertex.z) - SampleHeight(vertex.x + probe, vertex.z);
                var slopeZ = SampleHeight(vertex.x, vertex.z - probe) - SampleHeight(vertex.x, vertex.z + probe);
                Normals[i] = new Vector3(slopeX, 2f * probe, slopeZ).normalized;
                SampleColors(vertex.x, vertex.z, out EvenLayers[i], out OddLayers[i]);
            }
        }

        /// <summary>Gem surface height, continuous across cells, chunks and the field edge.</summary>
        public float SampleHeight(float x, float z)
        {
            var gridX = Mathf.Clamp((x - _field.Settings.OriginX) / _field.Settings.CellSize, 0f, _cellsX);
            var gridZ = Mathf.Clamp((z - _field.Settings.OriginZ) / _field.Settings.CellSize, 0f, _cellsZ);
            var x0 = Mathf.Min((int)gridX, _cellsX - 1);
            var z0 = Mathf.Min((int)gridZ, _cellsZ - 1);
            var tx = gridX - x0;
            var tz = gridZ - z0;
            var row = z0 * (_cellsX + 1) + x0;
            var near = GemDensityMath.Lerp(_cornerHeights[row], _cornerHeights[row + 1], tx);
            var far = GemDensityMath.Lerp(_cornerHeights[row + _cellsX + 1], _cornerHeights[row + _cellsX + 2], tx);
            var rim = GemDensityMath.Smoothstep01((PlanRadius01(x, z) - 0.8f) / 0.2f);
            return Mathf.Min(
                GemDensityMath.Lerp(near, far, tz) - rim * _settings.RimDrop,
                GemDensityMath.Lerp(1f, -0.05f, rim));
        }

        /// <summary>Moves planned gems from their flat cell height onto the continuous surface.</summary>
        public void SeatInstances(IList<GemInstanceTransform> instances)
        {
            if (instances == null)
            {
                throw new ArgumentNullException(nameof(instances));
            }

            for (var i = 0; i < instances.Count; i++)
            {
                var gem = instances[i];
                var cellX = (int)((gem.Position.x - _field.Settings.OriginX) / _field.Settings.CellSize);
                var cellZ = (int)((gem.Position.z - _field.Settings.OriginZ) / _field.Settings.CellSize);
                var lift = gem.Position.y - ReadHeight(cellX, cellZ);
                var position = new Vector3(gem.Position.x, SampleHeight(gem.Position.x, gem.Position.z) + lift, gem.Position.z);
                instances[i] = new GemInstanceTransform(position, gem.Rotation, gem.Scale, gem.LayerIndex, gem.CellIndex, gem.SlotIndex);
            }
        }

        // Restoring a field snapshot replaces its chunk objects, so they are looked up again on every refresh.
        private void ResolveChunks()
        {
            for (var i = 0; i < _chunks.Length; i++)
            {
                _field.TryGetChunk(new GemChunkCoord(i % _field.Settings.ChunksX, i / _field.Settings.ChunksX), out _chunks[i]);
            }
        }

        private float PlanRadius01(float x, float z)
        {
            var exponent = _settings.ShapeExponent;
            var offsetX = Mathf.Abs(x - _field.Settings.Center.x) / _settings.SemiWidth;
            var offsetZ = Mathf.Abs(z - _field.Settings.Center.y) / _settings.SemiDepth;
            return Mathf.Pow(Mathf.Pow(offsetX, exponent) + Mathf.Pow(offsetZ, exponent), 1f / exponent);
        }

        private GemDepositCell ReadCell(int flatIndex)
        {
            var x = flatIndex % _cellsX;
            var z = flatIndex / _cellsX;
            return _chunks[z / _side * _field.Settings.ChunksX + x / _side].GetCell(z % _side * _side + x % _side);
        }

        private float ReadHeight(int cellX, int cellZ)
        {
            var flatIndex = Mathf.Clamp(cellZ, 0, _cellsZ - 1) * _cellsX + Mathf.Clamp(cellX, 0, _cellsX - 1);
            return _field.GetCellSurfaceHeight(ReadCell(_sourceCells[flatIndex]));
        }

        private void ReadCells()
        {
            var stride = Mathf.Max(0.01f, _field.Settings.LayerDepthStride);
            var lastLayer = _layerColors.Length - 1;
            for (var i = 0; i < _cellLooks.Length; i++)
            {
                var cell = ReadCell(_sourceCells[i]);
                var depth = Mathf.Clamp(cell.LayerCoordinate + cell.Depletion / stride, 0f, _layerColors.Length - 0.001f);
                var layer = _field.GetVisibleLayerIndex(cell);
                var offset = (depth - layer) * 2f - 1f;
                var neighbor = offset >= 0f ? layer + 1 : layer - 1;
                if (neighbor < 0 || neighbor > lastLayer)
                {
                    neighbor = Mathf.Clamp(2 * layer - neighbor, 0, lastLayer);
                    offset = 0f;
                }

                var share = 0.5f * GemDensityMath.Smoothstep01((Mathf.Abs(offset) - 0.25f) / 0.75f);

                // Mined-out cells keep the crust closed but read as a dark bed, so remaining treasure stands out.
                var richness = GemDensityMath.Smoothstep01(cell.Density / 0.1f);
                _cellLooks[i] = new CellLook
                {
                    Layer = layer,
                    Neighbor = neighbor,
                    NeighborShare = Mathf.Max(MinimumFleckShare, share),
                    Richness = richness,
                    Shade = GemDensityMath.Lerp(EmptyBedShade, CrustShade * GemDensityMath.Lerp(1f, 0.8f, cell.Depletion), richness)
                };
            }
        }

        private void SampleColors(float x, float z, out Color even, out Vector4 odd)
        {
            var gridX = Mathf.Clamp((x - _field.Settings.OriginX) / _field.Settings.CellSize - 0.5f, 0f, _cellsX - 1);
            var gridZ = Mathf.Clamp((z - _field.Settings.OriginZ) / _field.Settings.CellSize - 0.5f, 0f, _cellsZ - 1);
            var x0 = Mathf.Max(0, Mathf.Min((int)gridX, _cellsX - 2));
            var z0 = Mathf.Max(0, Mathf.Min((int)gridZ, _cellsZ - 2));
            var tx = gridX - x0;
            var tz = gridZ - z0;
            var richness = 0f;
            var shade = 0f;
            Array.Clear(_layerWeights, 0, _layerWeights.Length);
            for (var corner = 0; corner < 4; corner++)
            {
                var weight = ((corner & 1) == 0 ? 1f - tx : tx) * ((corner & 2) == 0 ? 1f - tz : tz);
                var look = _cellLooks[Mathf.Min(z0 + (corner >> 1), _cellsZ - 1) * _cellsX + Mathf.Min(x0 + (corner & 1), _cellsX - 1)];
                richness += look.Richness * weight;
                shade += look.Shade * weight;
                _layerWeights[look.Layer] += weight * (1f - look.NeighborShare);
                _layerWeights[look.Neighbor] += weight * look.NeighborShare;
            }

            var evenLayer = HeaviestLayer(0);
            var oddLayer = _layerWeights.Length > 1 ? HeaviestLayer(1) : 0;
            var evenWeight = _layerWeights[evenLayer];
            var oddWeight = oddLayer == evenLayer ? 0f : _layerWeights[oddLayer];
            var evenColor = _layerColors[evenLayer] * shade;
            var oddColor = _layerColors[oddLayer] * shade;
            even = new Color(evenColor.r, evenColor.g, evenColor.b, richness);
            odd = new Vector4(oddColor.r, oddColor.g, oddColor.b, oddWeight / Mathf.Max(0.0001f, evenWeight + oddWeight));
        }

        private int HeaviestLayer(int parity)
        {
            var best = parity;
            for (var layer = parity + 2; layer < _layerWeights.Length; layer += 2)
            {
                if (_layerWeights[layer] > _layerWeights[best])
                {
                    best = layer;
                }
            }

            return best;
        }

        // Cells outside the deposit hold no gems and count as fully depleted; they borrow the nearest gem-bearing cell.
        private int[] BuildSourceCells()
        {
            var source = new int[_cellsX * _cellsZ];
            var queue = new Queue<int>();
            for (var i = 0; i < source.Length; i++)
            {
                var hasGems = ReadCell(i).InitialCount > 0;
                source[i] = hasGems ? i : -1;
                if (hasGems)
                {
                    queue.Enqueue(i);
                }
            }

            if (queue.Count == 0)
            {
                for (var i = 0; i < source.Length; i++)
                {
                    source[i] = i;
                }

                return source;
            }

            while (queue.Count > 0)
            {
                var index = queue.Dequeue();
                var x = index % _cellsX;
                var z = index / _cellsX;
                Spread(x - 1, z, source[index], source, queue);
                Spread(x + 1, z, source[index], source, queue);
                Spread(x, z - 1, source[index], source, queue);
                Spread(x, z + 1, source[index], source, queue);
            }

            return source;
        }

        private void Spread(int x, int z, int value, int[] source, Queue<int> queue)
        {
            if (x < 0 || x >= _cellsX || z < 0 || z >= _cellsZ || source[z * _cellsX + x] >= 0)
            {
                return;
            }

            source[z * _cellsX + x] = value;
            queue.Enqueue(z * _cellsX + x);
        }

        private void BuildTopology()
        {
            var step = _field.Settings.CellSize / _settings.Subdivisions;
            var halfX = (int)Math.Ceiling(_settings.SemiWidth / step);
            var halfZ = (int)Math.Ceiling(_settings.SemiDepth / step);
            var columns = halfX * 2 + 1;
            var rows = halfZ * 2 + 1;
            var remap = new int[columns * rows];
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            var center = _field.Settings.Center;
            for (var z = 0; z < rows; z++)
            {
                for (var x = 0; x < columns; x++)
                {
                    remap[z * columns + x] = -1;
                }
            }

            for (var z = 0; z < rows - 1; z++)
            {
                for (var x = 0; x < columns - 1; x++)
                {
                    if (!IsQuadInside(x - halfX, z - halfZ, step))
                    {
                        continue;
                    }

                    var a = AddVertex(x, z, columns, halfX, halfZ, step, center, remap, vertices);
                    var b = AddVertex(x + 1, z, columns, halfX, halfZ, step, center, remap, vertices);
                    var c = AddVertex(x, z + 1, columns, halfX, halfZ, step, center, remap, vertices);
                    var d = AddVertex(x + 1, z + 1, columns, halfX, halfZ, step, center, remap, vertices);
                    AddTriangle(triangles, vertices, a, c, d);
                    AddTriangle(triangles, vertices, a, d, b);
                }
            }

            Vertices = vertices.ToArray();
            Normals = new Vector3[Vertices.Length];
            EvenLayers = new Color[Vertices.Length];
            OddLayers = new Vector4[Vertices.Length];
            Triangles = triangles.ToArray();
        }

        private bool IsQuadInside(int x, int z, float step)
        {
            var nearX = Mathf.Max(0, Mathf.Max(x, -(x + 1))) * step;
            var nearZ = Mathf.Max(0, Mathf.Max(z, -(z + 1))) * step;
            return PlanRadius01(_field.Settings.Center.x + nearX, _field.Settings.Center.y + nearZ) < 1f;
        }

        // Vertices past the outline are pulled onto it, which welds the crust to the pit wall.
        private int AddVertex(int x, int z, int columns, int halfX, int halfZ, float step, Vector2 center, int[] remap, List<Vector3> vertices)
        {
            var key = z * columns + x;
            if (remap[key] < 0)
            {
                var offsetX = (x - halfX) * step;
                var offsetZ = (z - halfZ) * step;
                var radius = PlanRadius01(center.x + offsetX, center.y + offsetZ);
                var scale = radius > 1f ? 1f / radius : 1f;
                remap[key] = vertices.Count;
                vertices.Add(new Vector3(center.x + offsetX * scale, 0f, center.y + offsetZ * scale));
            }

            return remap[key];
        }

        private static void AddTriangle(List<int> triangles, List<Vector3> vertices, int a, int b, int c)
        {
            var ab = vertices[b] - vertices[a];
            var ac = vertices[c] - vertices[a];
            if (ab.z * ac.x - ab.x * ac.z <= 0.00001f)
            {
                return;
            }

            triangles.Add(a);
            triangles.Add(b);
            triangles.Add(c);
        }

        private struct CellLook
        {
            public int Layer;
            public int Neighbor;
            public float NeighborShare;
            public float Richness;
            public float Shade;
        }

        private static Color ToLinear(Color color)
        {
            return new Color(Mathf.Pow(color.r, 2.2f), Mathf.Pow(color.g, 2.2f), Mathf.Pow(color.b, 2.2f), 1f);
        }
    }
}
