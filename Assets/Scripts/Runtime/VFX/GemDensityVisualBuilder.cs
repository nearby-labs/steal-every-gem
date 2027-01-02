#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Data;
using UnityEngine;

namespace StealEveryGem.VFX
{
    /// <summary>
    /// Converts exact ledger snapshots into a bounded deterministic visual shell plus aggregate density fields.
    /// Generated instances are representative visual quanta, never logical inventory units.
    /// </summary>
    public static class GemDensityVisualBuilder
    {
        private struct ChunkWorkItem
        {
            public ChamberId Chamber;
            public int ChamberIndex;
            public int ChunkIndex;
            public GemVisualChunkVisual Visual;
            public float AllocationWeight;
            public int AllocatedSamples;
            public double ExactShare;
            public double Remainder;
        }

        public static GemDensityVisualBuildResult Build(
            GemLedgerSnapshot snapshot,
            GemCatalog catalog,
            GemVisualQualitySettings settings,
            IGemVisualChunkPlacementSource? placementSource = null)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            if (ReferenceEquals(catalog, null))
            {
                throw new ArgumentNullException(nameof(catalog));
            }

            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            if (!settings.Validate())
            {
                throw new ArgumentException("Gem visual quality settings are invalid.", nameof(settings));
            }

            placementSource ??= new CircularVaultChunkPlacementSource();
            GemDefinition?[] definitions = BuildDefinitionLookup(catalog);
            ChamberLedgerSnapshot[] sourceChambers = snapshot.Chambers ?? Array.Empty<ChamberLedgerSnapshot>();
            var orderedChambers = new List<ChamberLedgerSnapshot>(sourceChambers.Length);
            for (int i = 0; i < sourceChambers.Length; i++)
            {
                if (sourceChambers[i] != null && sourceChambers[i].Chamber != ChamberId.None)
                {
                    orderedChambers.Add(sourceChambers[i]);
                }
            }

            orderedChambers.Sort(static (left, right) => left.Chamber.CompareTo(right.Chamber));

            var workItems = new List<ChunkWorkItem>(256);
            var chamberFrames = new List<GemVisualChamberFrame>(orderedChambers.Count);
            var chamberChunkCounts = new List<int>(orderedChambers.Count);
            long logicalOriginal = 0L;
            long logicalRemaining = 0L;

            for (int chamberIndex = 0; chamberIndex < orderedChambers.Count; chamberIndex++)
            {
                ChamberLedgerSnapshot chamber = orderedChambers[chamberIndex];
                logicalOriginal = checked(logicalOriginal + chamber.OriginalCount);
                logicalRemaining = checked(logicalRemaining + chamber.RemainingCount);
                GemChunkLedgerState[] chunks = chamber.Chunks ?? Array.Empty<GemChunkLedgerState>();
                var orderedChunks = new List<GemChunkLedgerState>(chunks.Length);
                for (int i = 0; i < chunks.Length; i++)
                {
                    if (chunks[i] != null)
                    {
                        orderedChunks.Add(chunks[i]);
                    }
                }

                orderedChunks.Sort(CompareChunks);
                if (orderedChunks.Count == 0)
                {
                    chamberFrames.Add(default);
                    chamberChunkCounts.Add(0);
                    continue;
                }

                GemVisualChunkFieldContext context = CreateContext(chamber.Chamber, orderedChunks);
                GemVisualChamberFrame frame = placementSource.GetFrame(context);
                chamberFrames.Add(frame);
                chamberChunkCounts.Add(orderedChunks.Count);

                for (int chunkIndex = 0; chunkIndex < orderedChunks.Count; chunkIndex++)
                {
                    GemChunkLedgerState chunk = orderedChunks[chunkIndex];
                    GemVisualChunkPlacement placement = placementSource.GetPlacement(context, chunk.Coordinate);
                    GemVisualComposition composition = CreateComposition(chunk.RemainingByGem, definitions);
                    float density = chunk.OriginalCount > 0L
                        ? Mathf.Clamp01(chunk.RemainingCount / (float)chunk.OriginalCount)
                        : 0.0f;

                    var visual = new GemVisualChunkVisual
                    {
                        Coordinate = chunk.Coordinate,
                        Center = placement.Center,
                        Size = placement.Size,
                        SurfaceY = placement.SurfaceY,
                        Density = density,
                        OriginalCount = chunk.OriginalCount,
                        RemainingCount = chunk.RemainingCount,
                        Composition = composition
                    };

                    float allocationWeight = chunk.RemainingCount > 0L
                        ? 0.12f + 0.88f * Mathf.Sqrt(density)
                        : 0.0f;

                    workItems.Add(new ChunkWorkItem
                    {
                        Chamber = chamber.Chamber,
                        ChamberIndex = chamberIndex,
                        ChunkIndex = chunkIndex,
                        Visual = visual,
                        AllocationWeight = allocationWeight,
                        AllocatedSamples = 0,
                        ExactShare = 0.0,
                        Remainder = 0.0
                    });
                }
            }

            AllocateSamples(workItems, settings.MaxShellInstances, settings.MaxSamplesPerChunk, settings.LayoutSeed);

            int totalInstances = 0;
            int visualizedChunks = 0;
            for (int i = 0; i < workItems.Count; i++)
            {
                totalInstances += workItems[i].AllocatedSamples;
                if (workItems[i].AllocatedSamples > 0)
                {
                    visualizedChunks++;
                }
            }

            var instances = new GemVisualInstance[totalInstances];
            var chamberFields = new GemVisualChamberField[orderedChambers.Count];
            var chamberChunkArrays = new GemVisualChunkVisual[orderedChambers.Count][];
            var chamberInstanceStarts = new int[orderedChambers.Count];
            var chamberInstanceCounts = new int[orderedChambers.Count];
            for (int i = 0; i < chamberChunkArrays.Length; i++)
            {
                chamberChunkArrays[i] = new GemVisualChunkVisual[chamberChunkCounts[i]];
            }

            uint digest = 2166136261u;
            int instanceCursor = 0;
            for (int i = 0; i < workItems.Count; i++)
            {
                ChunkWorkItem item = workItems[i];
                chamberChunkArrays[item.ChamberIndex][item.ChunkIndex] = item.Visual;
                if (item.AllocatedSamples == 0)
                {
                    continue;
                }

                if (chamberInstanceCounts[item.ChamberIndex] == 0)
                {
                    chamberInstanceStarts[item.ChamberIndex] = instanceCursor;
                }

                for (int sample = 0; sample < item.AllocatedSamples; sample++)
                {
                    GemVisualInstance instance = CreateInstance(item.Visual, sample, settings, definitions);
                    instances[instanceCursor++] = instance;
                    chamberInstanceCounts[item.ChamberIndex]++;
                    digest = DigestInstance(digest, instance);
                }
            }

            for (int chamberIndex = 0; chamberIndex < orderedChambers.Count; chamberIndex++)
            {
                ChamberLedgerSnapshot chamber = orderedChambers[chamberIndex];
                chamberFields[chamberIndex] = new GemVisualChamberField(
                    chamber.Chamber,
                    chamberFrames[chamberIndex],
                    chamberChunkArrays[chamberIndex],
                    chamber.OriginalCount,
                    chamber.RemainingCount,
                    chamberInstanceStarts[chamberIndex],
                    chamberInstanceCounts[chamberIndex]);
            }

            return new GemDensityVisualBuildResult(
                instances,
                chamberFields,
                logicalOriginal,
                logicalRemaining,
                totalInstances,
                visualizedChunks,
                workItems.Count,
                digest);
        }

        public static void GetHexLatticeUv(int slot, int capacity, ulong seed, out float u, out float v)
        {
            if (capacity <= 0)
            {
                u = 0.5f;
                v = 0.5f;
                return;
            }

            int columns = Mathf.CeilToInt(Mathf.Sqrt(capacity));
            int rows = Mathf.CeilToInt(capacity / (float)columns);
            int column = slot % columns;
            int row = slot / columns;
            float offset = (row & 1) == 0 ? 0.0f : 0.5f;
            u = (column + 0.5f + offset) / columns;
            if (u >= 1.0f)
            {
                u -= 1.0f;
            }

            v = (row + 0.5f) / rows;
            float jitterU = GemVisualHash.Range(seed ^ 0xA53A9D01UL, -0.28f, 0.28f) / columns;
            float jitterV = GemVisualHash.Range(seed ^ 0x9E3779B9UL, -0.28f, 0.28f) / rows;
            u = Mathf.Clamp01(u + jitterU);
            v = Mathf.Clamp01(v + jitterV);
        }

        public static int GetStableLatticeSlot(int sampleIndex, int capacity, ulong seed)
        {
            if (capacity <= 1)
            {
                return 0;
            }

            int step = 17 + (int)(seed % 5UL);
            while (GreatestCommonDivisor(step, capacity) != 1)
            {
                step++;
            }

            int offset = (int)(seed % (ulong)capacity);
            return (int)(((long)sampleIndex * step + offset) % capacity);
        }

        private static GemDefinition?[] BuildDefinitionLookup(GemCatalog catalog)
        {
            var definitions = new GemDefinition?[16];
            for (int i = 1; i < definitions.Length; i++)
            {
                if (catalog.TryGet((GemId)i, out GemDefinition definition))
                {
                    definitions[i] = definition;
                }
            }

            return definitions;
        }

        private static int CompareChunks(GemChunkLedgerState left, GemChunkLedgerState right)
        {
            int chamber = left.Coordinate.Chamber.CompareTo(right.Coordinate.Chamber);
            if (chamber != 0)
            {
                return chamber;
            }

            int y = left.Coordinate.Y.CompareTo(right.Coordinate.Y);
            if (y != 0)
            {
                return y;
            }

            int z = left.Coordinate.Z.CompareTo(right.Coordinate.Z);
            return z != 0 ? z : left.Coordinate.X.CompareTo(right.Coordinate.X);
        }

        private static GemVisualChunkFieldContext CreateContext(ChamberId chamber, List<GemChunkLedgerState> chunks)
        {
            GemChunkCoordinate first = chunks[0].Coordinate;
            int minX = first.X;
            int minY = first.Y;
            int minZ = first.Z;
            int maxX = first.X;
            int maxY = first.Y;
            int maxZ = first.Z;
            for (int i = 1; i < chunks.Count; i++)
            {
                GemChunkCoordinate coordinate = chunks[i].Coordinate;
                minX = Math.Min(minX, coordinate.X);
                minY = Math.Min(minY, coordinate.Y);
                minZ = Math.Min(minZ, coordinate.Z);
                maxX = Math.Max(maxX, coordinate.X);
                maxY = Math.Max(maxY, coordinate.Y);
                maxZ = Math.Max(maxZ, coordinate.Z);
            }

            return new GemVisualChunkFieldContext(
                chamber,
                new GemChunkCoordinate(chamber, minX, minY, minZ),
                new GemChunkCoordinate(chamber, maxX, maxY, maxZ),
                chunks.Count);
        }

        private static GemVisualComposition CreateComposition(GemStack[]? stacks, GemDefinition?[] definitions)
        {
            var composition = new GemVisualComposition();
            if (stacks != null)
            {
                for (int i = 0; i < stacks.Length; i++)
                {
                    GemStack stack = stacks[i];
                    if (!stack.IsValid || stack.Count == 0L || (int)stack.Gem >= definitions.Length || definitions[(int)stack.Gem] == null)
                    {
                        continue;
                    }

                    composition.Add(stack.Gem, stack.Count);
                }
            }

            composition.Normalize();
            return composition;
        }

        private static void AllocateSamples(List<ChunkWorkItem> items, int budget, int maxSamplesPerChunk, uint seed)
        {
            double totalWeight = 0.0;
            for (int i = 0; i < items.Count; i++)
            {
                totalWeight += items[i].AllocationWeight;
            }

            if (budget <= 0 || totalWeight <= 0.0)
            {
                return;
            }

            int assigned = 0;
            for (int i = 0; i < items.Count; i++)
            {
                ChunkWorkItem item = items[i];
                if (item.AllocationWeight <= 0.0f)
                {
                    continue;
                }

                double exact = budget * (item.AllocationWeight / totalWeight);
                int baseCount = Math.Min(maxSamplesPerChunk, (int)Math.Floor(exact));
                item.ExactShare = exact;
                item.Remainder = exact - Math.Floor(exact);
                item.AllocatedSamples = baseCount;
                assigned += baseCount;
                items[i] = item;
            }

            int remaining = budget - assigned;
            if (remaining <= 0)
            {
                return;
            }

            var order = new int[items.Count];
            for (int i = 0; i < order.Length; i++)
            {
                order[i] = i;
            }

            Array.Sort(order, (left, right) =>
            {
                int remainder = items[right].Remainder.CompareTo(items[left].Remainder);
                if (remainder != 0)
                {
                    return remainder;
                }

                ulong leftHash = GemVisualHash.Hash(seed, items[left].Visual.Coordinate, 811);
                ulong rightHash = GemVisualHash.Hash(seed, items[right].Visual.Coordinate, 811);
                return leftHash.CompareTo(rightHash);
            });

            for (int pass = 0; pass < order.Length && remaining > 0; pass++)
            {
                int index = order[pass];
                ChunkWorkItem item = items[index];
                if (item.AllocationWeight <= 0.0f || item.AllocatedSamples >= maxSamplesPerChunk)
                {
                    continue;
                }

                item.AllocatedSamples++;
                remaining--;
                items[index] = item;
            }
        }

        private static GemVisualInstance CreateInstance(
            GemVisualChunkVisual chunk,
            int sample,
            GemVisualQualitySettings settings,
            GemDefinition?[] definitions)
        {
            ulong seed = GemVisualHash.Hash(settings.LayoutSeed, chunk.Coordinate, sample);
            int slot = GetStableLatticeSlot(sample, settings.MaxSamplesPerChunk, seed);
            GetHexLatticeUv(slot, settings.MaxSamplesPerChunk, seed ^ 0xC0FFEEUL, out float u, out float v);

            float localX = (u - 0.5f) * chunk.Size.x * 0.92f;
            float localZ = (v - 0.5f) * chunk.Size.z * 0.92f;
            float excavationOffset = (1.0f - chunk.Density) * settings.MaxVisualExcavationDepth;
            float surfaceJitter = GemVisualHash.Range(seed ^ 0x51EEDUL, -0.025f, 0.035f);
            Vector3 position = new Vector3(
                chunk.Center.x + localX,
                chunk.SurfaceY - excavationOffset + surfaceJitter,
                chunk.Center.z + localZ);

            GemId gem = SelectGem(chunk.Composition, seed);
            GemDefinition? definition = (int)gem < definitions.Length ? definitions[(int)gem] : null;
            GemVisualShapeHint shape = definition != null ? definition.ShapeHint : GemVisualShapeHint.BrilliantCut;
            Color32 primary = definition != null ? definition.PrimaryColor : new Color32(210, 231, 241, 255);
            Color32 secondary = definition != null ? definition.SecondaryColor : new Color32(255, 255, 255, 255);

            float yaw = GemVisualHash.Range(seed ^ 0x1001UL, 0.0f, 360.0f);
            float tiltX = GemVisualHash.Range(seed ^ 0x2002UL, -16.0f, 16.0f);
            float tiltZ = GemVisualHash.Range(seed ^ 0x3003UL, -16.0f, 16.0f);
            Quaternion rotation = GemVisualMath.EulerZxy(tiltX, yaw, tiltZ);
            float shapeScale = shape == GemVisualShapeHint.CrystalCluster ? 1.18f : shape == GemVisualShapeHint.RectangularCut ? 1.06f : 1.0f;
            float scale = settings.BaseGemDiameter * shapeScale * GemVisualHash.Range(seed ^ 0x4004UL, 0.84f, 1.16f);

            return new GemVisualInstance
            {
                Position = position,
                Rotation = rotation,
                Scale = scale,
                Gem = gem,
                Shape = shape,
                PrimaryColor = primary,
                SecondaryColor = secondary,
                VariationSeed = GemVisualHash.QuantizeToUInt(seed)
            };
        }

        private static GemId SelectGem(GemVisualComposition composition, ulong seed)
        {
            if (composition.Count == 0)
            {
                return GemId.None;
            }

            float pick = GemVisualHash.Unit(seed ^ 0x77AA55UL);
            float cumulative = 0.0f;
            for (int i = 0; i < composition.Count; i++)
            {
                cumulative += composition.GetWeightAt(i);
                if (pick <= cumulative)
                {
                    return composition.GetGemAt(i);
                }
            }

            return composition.GetGemAt(composition.Count - 1);
        }

        private static uint DigestInstance(uint digest, GemVisualInstance instance)
        {
            unchecked
            {
                digest = (digest ^ (uint)Mathf.RoundToInt(instance.Position.x * 4096.0f)) * 16777619u;
                digest = (digest ^ (uint)Mathf.RoundToInt(instance.Position.y * 4096.0f)) * 16777619u;
                digest = (digest ^ (uint)Mathf.RoundToInt(instance.Position.z * 4096.0f)) * 16777619u;
                digest = (digest ^ (uint)instance.Gem) * 16777619u;
                digest = (digest ^ instance.VariationSeed) * 16777619u;
                return digest;
            }
        }

        private static int GreatestCommonDivisor(int left, int right)
        {
            while (right != 0)
            {
                int remainder = left % right;
                left = right;
                right = remainder;
            }

            return Math.Abs(left);
        }
    }
}
