#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Events;
using StealEveryGem.Core.Save;
using StealEveryGem.Core.Time;
using StealEveryGem.Data;
using UnityEngine;

namespace StealEveryGem.World
{
    /// <summary>
    /// Authoritative deterministic world and exact virtual gem ledger for all three chambers.
    /// Contract radius units are logical horizontal chunks; use ConvertMetersToChunkRadius when consuming tool data.
    /// </summary>
    public sealed class GemWorldLedger : IWorldLedger, ISaveSectionSource
    {
        public const string SaveKey = "world.ledger";
        public const int CurrentSaveVersion = 1;

        private readonly VaultComplexDefinition _vaultComplex;
        private readonly WorldGenerationSettings _settings;
        private readonly IEventBus? _events;
        private readonly IGameClock? _clock;
        private readonly ChamberWorld?[] _chambers = new ChamberWorld?[4];
        private readonly List<ChamberId> _chamberOrder = new List<ChamberId>();
        private readonly ExcavationPlanBuffer _scratch;
        private ulong _generationSeed;

        public GemWorldLedger(
            VaultComplexDefinition vaultComplex,
            WorldGenerationSettings settings,
            IEventBus? events = null,
            IGameClock? clock = null)
        {
            _vaultComplex = vaultComplex ?? throw new ArgumentNullException(nameof(vaultComplex));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _events = events;
            _clock = clock;

            var validationErrors = new List<string>();
            if (!_vaultComplex.Validate(validationErrors))
            {
                throw new ArgumentException("Vault complex definition is invalid: " + string.Join(" ", validationErrors), nameof(vaultComplex));
            }

            int maxSlots = 1;
            int maxActive = 1;
            for (int i = 0; i < _settings.Profiles.Count; i++)
            {
                maxSlots = Math.Max(maxSlots, _settings.Profiles[i].HorizontalCellCount);
                maxActive = Math.Max(maxActive, _settings.Profiles[i].ActiveColumnCount);
            }

            _scratch = new ExcavationPlanBuffer(maxSlots, maxActive);
            RebuildWorld(_settings.Seed);
        }

        public ulong GenerationSeed => _generationSeed;

        public string SaveSectionKey => SaveKey;

        public int SaveSectionVersion => CurrentSaveVersion;

        public long GetOriginalCount(ChamberId chamber)
        {
            return GetChamber(chamber).OriginalTotal;
        }

        public long GetRemainingCount(ChamberId chamber)
        {
            return GetChamber(chamber).RemainingTotal;
        }

        public long GetRemainingCount(ChamberId chamber, GemId gem)
        {
            ChamberWorld world = GetChamber(chamber);
            return world.TryGetLayerIndex(gem, out int layer) ? world.GetRemainingByLayer(layer) : 0L;
        }

        public IReadOnlyList<GemStack> GetRemainingByGem(ChamberId chamber)
        {
            ChamberWorld world = GetChamber(chamber);
            int nonZero = 0;
            for (int layer = 0; layer < WorldUnits.LayerCount; layer++)
            {
                if (world.GetRemainingByLayer(layer) > 0L)
                {
                    nonZero++;
                }
            }

            var result = new GemStack[nonZero];
            int write = 0;
            for (int layer = 0; layer < WorldUnits.LayerCount; layer++)
            {
                long count = world.GetRemainingByLayer(layer);
                if (count > 0L)
                {
                    result[write++] = new GemStack(world.Definition.Layers[layer].Gem, count);
                }
            }

            return result;
        }

        public bool IsChamberEmpty(ChamberId chamber)
        {
            return GetChamber(chamber).RemainingTotal == 0L;
        }

        public GemExcavationResult Excavate(GemExcavationRequest request)
        {
            ChamberWorld chamber = ValidateRequest(request);
            ChamberMutationSummary mutation;
            GemExcavationResult result;
            _scratch.Begin();
            try
            {
                chamber.PlanExcavation(request, _scratch);
                GemStack[] extracted = BuildExtractedComposition(_scratch);
                mutation = chamber.ApplyPlan(_scratch);
                result = new GemExcavationResult(
                    request,
                    extracted,
                    mutation.ChamberRemainingAfter,
                    mutation.ChamberRemainingAfter == 0L,
                    mutation.AnyLayerDepleted,
                    mutation.DeepestNewlyExposedLayer);
            }
            finally
            {
                _scratch.End();
            }

            if (result.ExtractedTotal > 0L)
            {
                _events?.Publish(new GemsExcavatedEvent(request, result));
                PublishMutationEvents(chamber, mutation);
            }

            return result;
        }

        public GemExcavationPlan PreviewExcavation(GemExcavationRequest request)
        {
            ChamberWorld chamber = ValidateRequest(request);
            _scratch.Begin();
            try
            {
                chamber.PlanExcavation(request, _scratch);
                GemStack[] projected = BuildExtractedComposition(_scratch);
                int affectedColumns = 0;
                for (int entry = 0; entry < _scratch.EntryCount; entry++)
                {
                    long amount = 0L;
                    for (int layer = 0; layer < WorldUnits.LayerCount; layer++)
                    {
                        amount += _scratch.AmountsByColumnLayer[entry * WorldUnits.LayerCount + layer];
                    }

                    if (amount > 0L)
                    {
                        affectedColumns++;
                    }
                }

                return new GemExcavationPlan(request, projected, _scratch.AvailableAmount, affectedColumns);
            }
            finally
            {
                _scratch.End();
            }
        }

        public GemExcavationResult ExcavateBulk(
            ChamberId chamber,
            long maxCount,
            ExcavationSourceKind sourceKind,
            ToolId tool,
            int playerIndex)
        {
            GemChunkCoordinate center = GetFirstActiveChunkCoordinate(chamber, 0);
            var request = new GemExcavationRequest(center, 0.0f, maxCount, ExcavationMode.Bulk, sourceKind, playerIndex, tool);
            return Excavate(request);
        }

        public GemStack RemoveExact(ChamberId chamberId, GemId gem, long count, ExcavationSourceKind sourceKind)
        {
            if (count <= 0L)
            {
                throw new ArgumentOutOfRangeException(nameof(count));
            }

            if (!Enum.IsDefined(typeof(GemId), gem) || gem == GemId.None)
            {
                throw new ArgumentOutOfRangeException(nameof(gem));
            }

            ChamberWorld chamber = GetChamber(chamberId);
            ChamberMutationSummary mutation;
            long removed;
            _scratch.Begin();
            try
            {
                chamber.PlanRemoveExact(gem, count, _scratch);
                mutation = chamber.ApplyPlan(_scratch);
                removed = _scratch.TotalAmount;
            }
            finally
            {
                _scratch.End();
            }

            if (removed > 0L)
            {
                _events?.Publish(new ExactGemsRemovedEvent(chamberId, gem, count, removed, mutation.ChamberRemainingAfter, sourceKind, TickIndex));
                PublishMutationEvents(chamber, mutation);
            }

            return new GemStack(gem, removed);
        }

        public GemLedgerSnapshot CaptureState()
        {
            var chambers = new ChamberLedgerSnapshot[_chamberOrder.Count];
            for (int i = 0; i < _chamberOrder.Count; i++)
            {
                ChamberWorld world = GetChamber(_chamberOrder[i]);
                var chunks = new GemChunkLedgerState[world.ActiveChunkCount];
                int write = 0;
                for (int active = 0; active < world.GetActiveColumnCount(); active++)
                {
                    int column = world.GetActiveColumnAt(active);
                    int x = world.Profile.GetX(column);
                    int z = world.Profile.GetZ(column);
                    for (int layer = 0; layer < WorldUnits.LayerCount; layer++)
                    {
                        long remaining = world.GetRemaining(column, layer);
                        GemId gem = world.Definition.Layers[layer].Gem;
                        chunks[write++] = new GemChunkLedgerState
                        {
                            Coordinate = new GemChunkCoordinate(world.Definition.Id, x, layer, z),
                            OriginalCount = world.GetOriginal(column, layer),
                            RemainingCount = remaining,
                            RemainingByGem = new[] { new GemStack(gem, remaining) }
                        };
                    }
                }

                chambers[i] = new ChamberLedgerSnapshot
                {
                    Chamber = world.Definition.Id,
                    OriginalCount = world.OriginalTotal,
                    RemainingCount = world.RemainingTotal,
                    RemainingByGem = CopyStacks(GetRemainingByGem(world.Definition.Id)),
                    Chunks = chunks
                };
            }

            return new GemLedgerSnapshot { Chambers = chambers };
        }

        public void RestoreState(GemLedgerSnapshot snapshot)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            ValidateContractSnapshot(snapshot);
            for (int chamberIndex = 0; chamberIndex < snapshot.Chambers.Length; chamberIndex++)
            {
                ChamberLedgerSnapshot chamberSnapshot = snapshot.Chambers[chamberIndex];
                ChamberWorld world = GetChamber(chamberSnapshot.Chamber);
                world.ClearRemaining();
                for (int i = 0; i < chamberSnapshot.Chunks.Length; i++)
                {
                    GemChunkLedgerState chunk = chamberSnapshot.Chunks[i];
                    world.SetRemainingCell(chunk.Coordinate, chunk.RemainingCount);
                }

                world.RebuildTotals();
                world.RebuildDiscoveryFromCurrentState();
            }
        }

        public WorldLedgerSnapshot CaptureWorldState()
        {
            var chambers = new ChamberWorldSnapshot[_chamberOrder.Count];
            for (int i = 0; i < _chamberOrder.Count; i++)
            {
                ChamberWorld world = GetChamber(_chamberOrder[i]);
                var flat = new long[world.Profile.HorizontalCellCount * WorldUnits.LayerCount];
                world.CaptureFlat(flat);
                var discovered = new bool[WorldUnits.LayerCount];
                for (int layer = 0; layer < WorldUnits.LayerCount; layer++)
                {
                    discovered[layer] = world.IsLayerDiscovered(layer);
                }

                chambers[i] = new ChamberWorldSnapshot
                {
                    Chamber = world.Definition.Id,
                    RemainingByColumnLayer = flat,
                    LayerDiscovered = discovered
                };
            }

            return new WorldLedgerSnapshot
            {
                GenerationSeedBits = unchecked((long)_generationSeed),
                Chambers = chambers
            };
        }

        public void RestoreWorldState(WorldLedgerSnapshot snapshot)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            ulong seed = unchecked((ulong)snapshot.GenerationSeedBits);
            if (seed == 0UL)
            {
                throw new ArgumentException("World snapshot seed must be non-zero.", nameof(snapshot));
            }

            if (seed != _generationSeed)
            {
                RebuildWorld(seed);
            }

            if (snapshot.Chambers == null || snapshot.Chambers.Length != _chamberOrder.Count)
            {
                throw new ArgumentException($"World snapshot must contain exactly {_chamberOrder.Count} chambers.", nameof(snapshot));
            }

            var seen = new bool[4];
            for (int i = 0; i < snapshot.Chambers.Length; i++)
            {
                ChamberWorldSnapshot chamberSnapshot = snapshot.Chambers[i];
                if (chamberSnapshot == null)
                {
                    throw new ArgumentException("World snapshot contains a null chamber.", nameof(snapshot));
                }

                int index = (int)chamberSnapshot.Chamber;
                if (index <= 0 || index >= seen.Length || seen[index] || _chambers[index] == null)
                {
                    throw new ArgumentException($"World snapshot has missing or duplicate chamber {chamberSnapshot.Chamber}.", nameof(snapshot));
                }

                seen[index] = true;
                _chambers[index]!.RestoreFlat(chamberSnapshot.RemainingByColumnLayer, chamberSnapshot.LayerDiscovered);
            }

            for (int i = 0; i < _chamberOrder.Count; i++)
            {
                int index = (int)_chamberOrder[i];
                if (!seen[index])
                {
                    throw new ArgumentException($"World snapshot is missing chamber {_chamberOrder[i]}.", nameof(snapshot));
                }
            }
        }

        public string CaptureSaveSection(ISaveJsonSerializer serializer)
        {
            if (serializer == null)
            {
                throw new ArgumentNullException(nameof(serializer));
            }

            return serializer.Serialize(CaptureWorldState());
        }

        public void RestoreSaveSection(string json, int version, ISaveJsonSerializer serializer)
        {
            if (serializer == null)
            {
                throw new ArgumentNullException(nameof(serializer));
            }

            if (version != CurrentSaveVersion)
            {
                throw new NotSupportedException($"World ledger save version {version} requires a registered migration.");
            }

            WorldLedgerSnapshot snapshot = serializer.Deserialize<WorldLedgerSnapshot>(json);
            RestoreWorldState(snapshot);
        }

        public bool TryGetSpatialProfile(ChamberId chamber, out ChamberSpatialProfile profile)
        {
            return _settings.TryGetProfile(chamber, out profile);
        }

        public bool IsValidChunkCoordinate(GemChunkCoordinate coordinate)
        {
            int index = (int)coordinate.Chamber;
            return index > 0 && index < _chambers.Length && _chambers[index] != null && _chambers[index]!.IsValidCoordinate(coordinate);
        }

        public long GetOriginalCount(GemChunkCoordinate coordinate)
        {
            ChamberWorld world = GetChamber(coordinate.Chamber);
            ValidateCoordinate(world, coordinate);
            return world.GetOriginal(world.Profile.GetColumnIndex(coordinate.X, coordinate.Z), coordinate.Y);
        }

        public long GetRemainingCount(GemChunkCoordinate coordinate)
        {
            ChamberWorld world = GetChamber(coordinate.Chamber);
            ValidateCoordinate(world, coordinate);
            return world.GetRemaining(world.Profile.GetColumnIndex(coordinate.X, coordinate.Z), coordinate.Y);
        }

        public GemColumnSummary GetColumnSummary(ChamberId chamber, int x, int z)
        {
            return GetChamber(chamber).BuildSummary(x, z);
        }

        public int GetExposedLayerIndex(ChamberId chamber, int x, int z)
        {
            ChamberWorld world = GetChamber(chamber);
            int column = RequireActiveColumn(world, x, z);
            return world.GetTopmostRemainingLayer(column);
        }

        public void CopyColumnOriginalCounts(ChamberId chamber, int x, int z, long[] destinationByLayer)
        {
            ChamberWorld world = GetChamber(chamber);
            world.CopyOriginalCounts(RequireActiveColumn(world, x, z), destinationByLayer);
        }

        public void CopyColumnRemainingCounts(ChamberId chamber, int x, int z, long[] destinationByLayer)
        {
            ChamberWorld world = GetChamber(chamber);
            world.CopyRemainingCounts(RequireActiveColumn(world, x, z), destinationByLayer);
        }

        public GemLayerState GetLayerState(ChamberId chamber, int layerIndex)
        {
            return GetChamber(chamber).BuildLayerState(layerIndex);
        }

        public bool IsLayerDiscovered(ChamberId chamber, int layerIndex)
        {
            return GetChamber(chamber).IsLayerDiscovered(layerIndex);
        }

        public int GetDeepestDiscoveredLayerIndex(ChamberId chamber)
        {
            return GetChamber(chamber).GetDeepestDiscoveredLayer();
        }

        public IReadOnlyList<GemLode> GetLodes(ChamberId chamber, int layerIndex)
        {
            if (layerIndex < 0 || layerIndex >= WorldUnits.LayerCount)
            {
                throw new ArgumentOutOfRangeException(nameof(layerIndex));
            }

            return GetChamber(chamber).Generated.LodesByLayer[layerIndex];
        }

        public float GetSurfaceDepth01(ChamberId chamber, int x, int z)
        {
            ChamberWorld world = GetChamber(chamber);
            return WorldUnits.FixedToFloat(world.GetSurfaceDepthFixed(RequireActiveColumn(world, x, z)));
        }

        public float GetLayerTopDepth01(ChamberId chamber, int x, int z, int layerIndex)
        {
            ChamberWorld world = GetChamber(chamber);
            return WorldUnits.FixedToFloat(world.GetLayerTopDepthFixed(RequireActiveColumn(world, x, z), layerIndex));
        }

        public float GetLayerBottomDepth01(ChamberId chamber, int x, int z, int layerIndex)
        {
            ChamberWorld world = GetChamber(chamber);
            return WorldUnits.FixedToFloat(world.GetLayerBottomDepthFixed(RequireActiveColumn(world, x, z), layerIndex));
        }

        public Vector3 GetColumnCenterLocal(ChamberId chamber, int x, int z)
        {
            ChamberWorld world = GetChamber(chamber);
            RequireActiveColumn(world, x, z);
            ChamberSpatialProfile profile = world.Profile;
            float x01 = (x + 0.5f) / profile.ColumnsX;
            float z01 = (z + 0.5f) / profile.ColumnsZ;
            return new Vector3((x01 * 2.0f - 1.0f) * profile.RadiusX, 0.0f, (z01 * 2.0f - 1.0f) * profile.RadiusZ);
        }

        public Vector3 GetSurfaceCenterLocal(ChamberId chamber, int x, int z)
        {
            ChamberWorld world = GetChamber(chamber);
            Vector3 center = GetColumnCenterLocal(chamber, x, z);
            center.y = -GetSurfaceDepth01(chamber, x, z) * world.Profile.FillDepth;
            return center;
        }

        public float ConvertMetersToChunkRadius(ChamberId chamber, float meters)
        {
            if (!IsFinite(meters) || meters < 0.0f)
            {
                throw new ArgumentOutOfRangeException(nameof(meters));
            }

            ChamberSpatialProfile profile = GetChamber(chamber).Profile;
            float averageCellSize = (profile.CellSizeX + profile.CellSizeZ) * 0.5f;
            return meters / averageCellSize;
        }

        public GemChunkCoordinate GetChunkCoordinateAtLocalPosition(ChamberId chamber, Vector3 localPosition)
        {
            ChamberWorld world = GetChamber(chamber);
            ChamberSpatialProfile profile = world.Profile;
            int x = Mathf.Clamp(Mathf.FloorToInt((localPosition.x / profile.RadiusX + 1.0f) * 0.5f * profile.ColumnsX), 0, profile.ColumnsX - 1);
            int z = Mathf.Clamp(Mathf.FloorToInt((localPosition.z / profile.RadiusZ + 1.0f) * 0.5f * profile.ColumnsZ), 0, profile.ColumnsZ - 1);
            if (!world.Generated.ActiveColumns[profile.GetColumnIndex(x, z)])
            {
                int bestColumn = world.GetFirstActiveColumn();
                float bestDistance = float.MaxValue;
                for (int i = 0; i < world.GetActiveColumnCount(); i++)
                {
                    int column = world.GetActiveColumnAt(i);
                    int cx = profile.GetX(column);
                    int cz = profile.GetZ(column);
                    Vector3 center = GetColumnCenterLocal(chamber, cx, cz);
                    float dx = center.x - localPosition.x;
                    float dz = center.z - localPosition.z;
                    float distance = dx * dx + dz * dz;
                    if (distance < bestDistance)
                    {
                        bestDistance = distance;
                        bestColumn = column;
                    }
                }

                x = profile.GetX(bestColumn);
                z = profile.GetZ(bestColumn);
            }

            int layer = GetLayerAtLocalDepth(world, profile.GetColumnIndex(x, z), localPosition.y);
            return new GemChunkCoordinate(chamber, x, layer, z);
        }

        public GemChunkCoordinate GetFirstActiveChunkCoordinate(ChamberId chamber, int layerIndex)
        {
            if (layerIndex < 0 || layerIndex >= WorldUnits.LayerCount)
            {
                throw new ArgumentOutOfRangeException(nameof(layerIndex));
            }

            ChamberWorld world = GetChamber(chamber);
            int column = world.GetFirstActiveColumn();
            return new GemChunkCoordinate(chamber, world.Profile.GetX(column), layerIndex, world.Profile.GetZ(column));
        }

        public WorldLedgerValidationReport Validate()
        {
            var errors = new List<string>();
            long original = 0L;
            long remaining = 0L;
            for (int i = 0; i < _chamberOrder.Count; i++)
            {
                ChamberWorld world = GetChamber(_chamberOrder[i]);
                world.Validate(errors);
                original += world.OriginalTotal;
                remaining += world.RemainingTotal;
            }

            return new WorldLedgerValidationReport(errors, original, remaining, ComputeDeterministicDigest());
        }

        public string ComputeDeterministicDigest()
        {
            using (var stream = new MemoryStream())
            {
                WriteLong(stream, unchecked((long)_generationSeed));
                for (int i = 0; i < _chamberOrder.Count; i++)
                {
                    ChamberWorld world = GetChamber(_chamberOrder[i]);
                    WriteLong(stream, (int)world.Definition.Id);
                    int flatLength = world.Profile.HorizontalCellCount * WorldUnits.LayerCount;
                    var flat = new long[flatLength];
                    world.CaptureFlat(flat);
                    WriteLong(stream, flatLength);
                    for (int valueIndex = 0; valueIndex < flat.Length; valueIndex++)
                    {
                        WriteLong(stream, flat[valueIndex]);
                    }

                    for (int layer = 0; layer < WorldUnits.LayerCount; layer++)
                    {
                        stream.WriteByte(world.IsLayerDiscovered(layer) ? (byte)1 : (byte)0);
                    }
                }

                using (SHA256 sha = SHA256.Create())
                {
                    byte[] hash = sha.ComputeHash(stream.ToArray());
                    var builder = new StringBuilder(hash.Length * 2);
                    for (int i = 0; i < hash.Length; i++)
                    {
                        builder.Append(hash[i].ToString("x2", System.Globalization.CultureInfo.InvariantCulture));
                    }

                    return builder.ToString();
                }
            }
        }

        private void RebuildWorld(ulong seed)
        {
            _generationSeed = seed;
            Array.Clear(_chambers, 0, _chambers.Length);
            _chamberOrder.Clear();
            for (int i = 0; i < _vaultComplex.Chambers.Count; i++)
            {
                ChamberDefinition definition = _vaultComplex.Chambers[i];
                if (definition == null)
                {
                    throw new ArgumentException("Vault complex contains a null chamber definition.", nameof(_vaultComplex));
                }

                int index = (int)definition.Id;
                if (index <= 0 || index >= _chambers.Length || _chambers[index] != null)
                {
                    throw new ArgumentException($"Vault complex contains invalid or duplicate chamber {definition.Id}.", nameof(_vaultComplex));
                }

                if (!_settings.TryGetProfile(definition.Id, out ChamberSpatialProfile profile))
                {
                    throw new ArgumentException($"No spatial profile is registered for chamber {definition.Id}.", nameof(_settings));
                }

                GeneratedChamberWorld generated = ChamberWorldGenerator.Generate(definition, profile, seed);
                _chambers[index] = new ChamberWorld(generated);
                _chamberOrder.Add(definition.Id);
            }
        }

        private ChamberWorld ValidateRequest(GemExcavationRequest request)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            ChamberWorld chamber = GetChamber(request.Center.Chamber);
            ValidateCoordinate(chamber, request.Center);
            if (request.PlayerIndex < -1 || request.PlayerIndex >= GameplayConstraints.MaxPlayers)
            {
                throw new ArgumentOutOfRangeException(nameof(request), "Player index must be -1 for no player or a valid zero-based player index.");
            }

            if (!Enum.IsDefined(typeof(ExcavationMode), request.Mode))
            {
                throw new ArgumentOutOfRangeException(nameof(request), "Unknown excavation mode.");
            }

            if (request.HasPreferredGem && (!Enum.IsDefined(typeof(GemId), request.PreferredGem) || request.PreferredGem == GemId.None))
            {
                throw new ArgumentOutOfRangeException(nameof(request), "Preferred gem must be a defined gem id.");
            }

            if (request.Mode == ExcavationMode.SpecificGem)
            {
                if (!request.HasPreferredGem)
                {
                    throw new ArgumentException("Specific-gem excavation requires a preferred gem.", nameof(request));
                }

                if (!chamber.TryGetLayerIndex(request.PreferredGem, out _))
                {
                    throw new ArgumentException($"Gem {request.PreferredGem} does not occur in {request.Center.Chamber}.", nameof(request));
                }
            }

            return chamber;
        }

        private ChamberWorld GetChamber(ChamberId chamber)
        {
            int index = (int)chamber;
            if (index <= 0 || index >= _chambers.Length || _chambers[index] == null)
            {
                throw new ArgumentException($"Unknown chamber {chamber}.", nameof(chamber));
            }

            return _chambers[index]!;
        }

        private static void ValidateCoordinate(ChamberWorld world, GemChunkCoordinate coordinate)
        {
            if (!world.IsValidCoordinate(coordinate))
            {
                throw new ArgumentException(
                    $"Invalid chunk coordinate {coordinate.X},{coordinate.Y},{coordinate.Z} for {coordinate.Chamber}; Y is logical layer index.",
                    nameof(coordinate));
            }
        }

        private static int RequireActiveColumn(ChamberWorld world, int x, int z)
        {
            if (!world.Profile.ContainsColumn(x, z))
            {
                throw new ArgumentOutOfRangeException(nameof(x), $"Column {x},{z} is outside {world.Definition.Id}.");
            }

            int column = world.Profile.GetColumnIndex(x, z);
            if (!world.Generated.ActiveColumns[column])
            {
                throw new ArgumentException($"Column {x},{z} is outside the active elliptical footprint of {world.Definition.Id}.", nameof(x));
            }

            return column;
        }

        private static GemStack[] BuildExtractedComposition(ExcavationPlanBuffer plan)
        {
            int count = 0;
            for (int gem = 1; gem < plan.ExtractedByGem.Length; gem++)
            {
                if (plan.ExtractedByGem[gem] > 0L)
                {
                    count++;
                }
            }

            var result = new GemStack[count];
            int write = 0;
            for (int gem = 1; gem < plan.ExtractedByGem.Length; gem++)
            {
                long amount = plan.ExtractedByGem[gem];
                if (amount > 0L)
                {
                    result[write++] = new GemStack((GemId)gem, amount);
                }
            }

            return result;
        }

        private static GemStack[] CopyStacks(IReadOnlyList<GemStack> stacks)
        {
            var result = new GemStack[stacks.Count];
            for (int i = 0; i < stacks.Count; i++)
            {
                result[i] = stacks[i];
            }

            return result;
        }

        private void PublishMutationEvents(ChamberWorld chamber, ChamberMutationSummary mutation)
        {
            for (int i = 0; i < mutation.NewlyExposedCount; i++)
            {
                int layer = mutation.NewlyExposedLayers[i];
                GemId gem = chamber.Definition.Layers[layer].Gem;
                _events?.Publish(new GemLayerExposedEvent(chamber.Definition.Id, layer, gem, TickIndex));
            }

            if (mutation.ChamberBecameEmpty)
            {
                _events?.Publish(new ChamberEmptiedEvent(chamber.Definition.Id, TickIndex));
            }
        }

        private long TickIndex => _clock == null ? 0L : _clock.TickIndex;

        private void ValidateContractSnapshot(GemLedgerSnapshot snapshot)
        {
            if (snapshot.Chambers == null || snapshot.Chambers.Length != _chamberOrder.Count)
            {
                throw new ArgumentException($"Ledger snapshot must contain exactly {_chamberOrder.Count} chambers.", nameof(snapshot));
            }

            var chambersSeen = new bool[4];
            for (int chamberIndex = 0; chamberIndex < snapshot.Chambers.Length; chamberIndex++)
            {
                ChamberLedgerSnapshot chamberSnapshot = snapshot.Chambers[chamberIndex];
                if (chamberSnapshot == null)
                {
                    throw new ArgumentException("Ledger snapshot contains a null chamber.", nameof(snapshot));
                }

                int chamberIdIndex = (int)chamberSnapshot.Chamber;
                if (chamberIdIndex <= 0 || chamberIdIndex >= chambersSeen.Length || chambersSeen[chamberIdIndex] || _chambers[chamberIdIndex] == null)
                {
                    throw new ArgumentException($"Ledger snapshot has missing or duplicate chamber {chamberSnapshot.Chamber}.", nameof(snapshot));
                }

                chambersSeen[chamberIdIndex] = true;
                ChamberWorld world = _chambers[chamberIdIndex]!;
                if (chamberSnapshot.Chunks == null || chamberSnapshot.Chunks.Length != world.ActiveChunkCount)
                {
                    throw new ArgumentException($"Ledger snapshot for {world.Definition.Id} must contain exactly {world.ActiveChunkCount} active chunks.", nameof(snapshot));
                }

                var cellsSeen = new bool[world.Profile.HorizontalCellCount * WorldUnits.LayerCount];
                long remainingSum = 0L;
                long originalSum = 0L;
                for (int i = 0; i < chamberSnapshot.Chunks.Length; i++)
                {
                    GemChunkLedgerState chunk = chamberSnapshot.Chunks[i];
                    if (chunk == null)
                    {
                        throw new ArgumentException("Ledger snapshot contains a null chunk.", nameof(snapshot));
                    }

                    ValidateCoordinate(world, chunk.Coordinate);
                    int column = world.Profile.GetColumnIndex(chunk.Coordinate.X, chunk.Coordinate.Z);
                    int cell = column * WorldUnits.LayerCount + chunk.Coordinate.Y;
                    if (cellsSeen[cell])
                    {
                        throw new ArgumentException($"Ledger snapshot duplicates chunk {chunk.Coordinate.X},{chunk.Coordinate.Y},{chunk.Coordinate.Z}.", nameof(snapshot));
                    }

                    cellsSeen[cell] = true;
                    long original = world.GetOriginal(column, chunk.Coordinate.Y);
                    if (chunk.OriginalCount != original)
                    {
                        throw new ArgumentException($"Ledger snapshot original count mismatch at {chunk.Coordinate.X},{chunk.Coordinate.Y},{chunk.Coordinate.Z}.", nameof(snapshot));
                    }

                    long compositionTotal = 0L;
                    GemId expectedGem = world.Definition.Layers[chunk.Coordinate.Y].Gem;
                    if (chunk.RemainingByGem != null)
                    {
                        for (int stackIndex = 0; stackIndex < chunk.RemainingByGem.Length; stackIndex++)
                        {
                            GemStack stack = chunk.RemainingByGem[stackIndex];
                            if (stack.Gem != expectedGem || stack.Count < 0L)
                            {
                                throw new ArgumentException("Ledger snapshot chunk composition does not match its layer gem.", nameof(snapshot));
                            }

                            compositionTotal += stack.Count;
                        }
                    }

                    if (compositionTotal != chunk.RemainingCount)
                    {
                        throw new ArgumentException("Ledger snapshot chunk composition does not sum to its remaining count.", nameof(snapshot));
                    }

                    if (chunk.RemainingCount < 0L || chunk.RemainingCount > original)
                    {
                        throw new ArgumentException("Ledger snapshot chunk count is outside its original bounds.", nameof(snapshot));
                    }

                    remainingSum += chunk.RemainingCount;
                    originalSum += original;
                }

                if (remainingSum != chamberSnapshot.RemainingCount || originalSum != chamberSnapshot.OriginalCount)
                {
                    throw new ArgumentException($"Ledger snapshot aggregate mismatch in {world.Definition.Id}.", nameof(snapshot));
                }
            }
        }

        private static int GetLayerAtLocalDepth(ChamberWorld world, int column, float localY)
        {
            float depth01 = Mathf.Clamp01(-localY / world.Profile.FillDepth);
            long originalTotal = world.GetOriginalColumnTotal(column);
            if (originalTotal <= 0L)
            {
                return 0;
            }

            float cumulative = 0.0f;
            for (int layer = 0; layer < WorldUnits.LayerCount; layer++)
            {
                cumulative += world.GetOriginal(column, layer) / (float)originalTotal;
                if (depth01 <= cumulative)
                {
                    return layer;
                }
            }

            return WorldUnits.LayerCount - 1;
        }

        private static void WriteLong(Stream stream, long value)
        {
            unchecked
            {
                stream.WriteByte((byte)(value & 0xFF));
                stream.WriteByte((byte)((value >> 8) & 0xFF));
                stream.WriteByte((byte)((value >> 16) & 0xFF));
                stream.WriteByte((byte)((value >> 24) & 0xFF));
                stream.WriteByte((byte)((value >> 32) & 0xFF));
                stream.WriteByte((byte)((value >> 40) & 0xFF));
                stream.WriteByte((byte)((value >> 48) & 0xFF));
                stream.WriteByte((byte)((value >> 56) & 0xFF));
            }
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }
}
