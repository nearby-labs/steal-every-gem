using System.Collections.Generic;
using NUnit.Framework;
using StealEveryGem.PlayableCore;
using StealEveryGem.VerticalSlice;
using StealEveryGem.World.SpikeGemRender;
using UnityEngine;

namespace StealEveryGem.Tests.Vault
{
    public sealed class GemMoundSurfaceTests
    {
        private const float SemiWidth = 8.6f;
        private const float SemiDepth = 5.4f;

        [TestCase(true, 1_700)]
        [TestCase(false, 6_500)]
        public void Mesh_IsValidAndWithinTriangleBudget(bool software, int budget)
        {
            GemMoundSurface surface = CreateSurface(CreateField(), software);
            Assert.Less(surface.Triangles.Length / 3, budget);
            Assert.Less(surface.Vertices.Length, 65_535);
            for (int i = 0; i < surface.Triangles.Length; i += 3)
            {
                Vector3 a = surface.Vertices[surface.Triangles[i]];
                Vector3 b = surface.Vertices[surface.Triangles[i + 1]] - a;
                Vector3 c = surface.Vertices[surface.Triangles[i + 2]] - a;
                Assert.Greater(b.z * c.x - b.x * c.z, 0f, "Triangle must face up.");
            }

            for (int i = 0; i < surface.Vertices.Length; i++)
            {
                Assert.IsFalse(float.IsNaN(surface.Vertices[i].y));
                Assert.Greater(surface.Normals[i].y, 0f);
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public void Mesh_CoversPitWithoutHoles(bool software)
        {
            GemMoundSurface surface = CreateSurface(CreateField(), software);
            var edges = new Dictionary<long, int>();
            double area = 0d;
            for (int i = 0; i < surface.Triangles.Length; i += 3)
            {
                Vector3 a = surface.Vertices[surface.Triangles[i]];
                Vector3 b = surface.Vertices[surface.Triangles[i + 1]] - a;
                Vector3 c = surface.Vertices[surface.Triangles[i + 2]] - a;
                area += 0.5d * (b.z * c.x - b.x * c.z);
                for (int edge = 0; edge < 3; edge++)
                {
                    int from = surface.Triangles[i + edge];
                    int to = surface.Triangles[i + (edge + 1) % 3];
                    long key = ((long)Mathf.Min(from, to) << 32) | (long)Mathf.Max(from, to);
                    edges.TryGetValue(key, out int count);
                    edges[key] = count + 1;
                }
            }

            foreach (KeyValuePair<long, int> edge in edges)
            {
                Assert.LessOrEqual(edge.Value, 2);
                if (edge.Value == 1)
                {
                    Vector3 vertex = surface.Vertices[(int)(edge.Key >> 32)];
                    float x = vertex.x / SemiWidth;
                    float z = vertex.z / SemiDepth;
                    Assert.Greater(x * x + z * z, 0.97f, "An open edge may only lie at the pit wall.");
                }
            }

            Assert.AreEqual(System.Math.PI * SemiWidth * SemiDepth, area, 1.5d);
        }

        [Test]
        public void Surface_IsDeterministicAndNeverChangesGemCounts()
        {
            GemDensityField field = CreateField();
            long[] before = field.CreateRemainingCountSnapshot();
            GemMoundSurface first = CreateSurface(field, true);
            first.Refresh();
            GemMoundSurface second = CreateSurface(CreateField(), true);
            CollectionAssert.AreEqual(first.Vertices, second.Vertices);
            CollectionAssert.AreEqual(first.EvenLayers, second.EvenLayers);
            CollectionAssert.AreEqual(first.OddLayers, second.OddLayers);
            CollectionAssert.AreEqual(before, field.CreateRemainingCountSnapshot());
        }

        [Test]
        public void Excavation_LowersAndDarkensOnlyTheDugArea()
        {
            GemDensityField field = CreateField();
            GemMoundSurface surface = CreateSurface(field, true);
            float dug = surface.SampleHeight(0f, 0f);
            float untouched = surface.SampleHeight(5f, 0f);
            field.ExcavateCircle(new Vector3(0f, 0f, 0f), 1.6f, long.MaxValue);
            surface.Refresh();

            Assert.Less(surface.SampleHeight(0f, 0f), dug - 1f);
            Assert.AreEqual(untouched, surface.SampleHeight(5f, 0f), 0.0001f);
            Assert.Less(SampleRichness(surface, 0f, 0f), 0.05f);
            Assert.Greater(SampleRichness(surface, 5f, 0f), 0.95f);
        }

        [Test]
        public void RestoredSave_RebuildsTheSameSurface()
        {
            GemDensityField field = CreateField();
            field.ExcavateCircle(new Vector3(2f, 0f, 1f), 1.8f, 900_000_000L);
            GemMoundSurface expected = CreateSurface(field, true);
            GemDensityField restored = CreateField();
            GemMoundSurface actual = CreateSurface(restored, true);
            restored.RestoreRemainingCounts(field.CreateRemainingCountSnapshot());
            actual.Refresh();
            CollectionAssert.AreEqual(expected.Vertices, actual.Vertices);
            CollectionAssert.AreEqual(expected.EvenLayers, actual.EvenLayers);
        }

        [Test]
        public void SeatedGems_RestOnTheSurface()
        {
            GemDensityField field = CreateField();
            field.ExcavateCircle(new Vector3(1f, 0f, 0f), 1.5f, 400_000_000L);
            GemMoundSurface surface = CreateSurface(field, true);
            GemVisualPlanSettings plan = GemVisualPlanSettings.CreateForMound(true);
            int seated = 0;
            foreach (GemChunkCoord coord in field.GetChunkCoordsSorted())
            {
                field.TryGetChunk(coord, out GemDensityChunk chunk);
                var gems = new List<GemInstanceTransform>();
                GemVisibleInstancePlanner.PlanChunk(field, chunk, plan, 1, gems);
                Assert.LessOrEqual(gems.Count, plan.MaxInstancesPerChunk);
                surface.SeatInstances(gems);
                seated += gems.Count;
                foreach (GemInstanceTransform gem in gems)
                {
                    float gap = gem.Position.y - surface.SampleHeight(gem.Position.x, gem.Position.z);
                    Assert.That(gap, Is.InRange(-0.15f, 0.35f));
                }
            }

            Assert.Greater(seated, 500);
        }

        [TestCase(ChamberId.Vault)]
        [TestCase(ChamberId.Strongroom)]
        [TestCase(ChamberId.Hoard)]
        public void SpilloverAndSavedCells_ProduceTheSameMoundWithExactCounts(ChamberId chamber)
        {
            GemDensityFieldSettings settings = VerticalSliceGameController.CreateDensitySettings(chamber);
            var field = new GemDensityField(settings);
            GemMoundSurface surface = CreateSurface(field, true);
            var center = new Vector3(3.8f, 0f, 1.9f);
            long local = new GemDensityField(settings).ExcavateCircle(center, 0.85f, long.MaxValue).RemovedCount;
            long request = local + settings.TotalVirtualGems / 10L;

            GemExcavationResult result = field.ExcavateExact(center, 0.85f, (ulong)request);
            Assert.AreEqual(request, result.RemovedCount);
            long[] cells = field.CreateRemainingCountSnapshot();
            surface.Refresh();
            CollectionAssert.AreEqual(cells, field.CreateRemainingCountSnapshot());
            Assert.AreEqual(settings.TotalVirtualGems - request, field.RemainingCount);
            Assert.Less(SampleRichness(surface, center.x, center.z), 0.05f);

            VerticalSliceGameController.ValidateVisualCells(chamber, cells);
            var loaded = new GemDensityField(settings);
            GemMoundSurface loadedSurface = CreateSurface(loaded, true);
            loaded.RestoreRemainingCounts(cells);
            loadedSurface.Refresh();
            Assert.AreEqual(field.RemainingCount, loaded.RemainingCount);
            CollectionAssert.AreEqual(surface.Vertices, loadedSurface.Vertices);
            CollectionAssert.AreEqual(surface.EvenLayers, loadedSurface.EvenLayers);
            CollectionAssert.AreEqual(surface.OddLayers, loadedSurface.OddLayers);
        }

        [Test]
        public void RestoredFieldSnapshot_IsReadByAnExistingMound()
        {
            GemDensityField field = CreateField();
            GemMoundSurface surface = CreateSurface(field, true);
            var expected = (Vector3[])surface.Vertices.Clone();
            GemDensityFieldSnapshot full = field.CreateSnapshot();
            field.ExcavateExact(new Vector3(0f, 0f, 0f), 1.6f, 900_000_000UL);
            surface.Refresh();
            CollectionAssert.AreNotEqual(expected, surface.Vertices);
            field.RestoreSnapshot(full);
            surface.Refresh();
            CollectionAssert.AreEqual(expected, surface.Vertices);
        }

        [Test]
        public void VisualCells_IncompatibleSnapshotIsRejectedAndEmptyIsAllowed()
        {
            long[] cells = new GemDensityField(VerticalSliceGameController.CreateDensitySettings(ChamberId.Vault)).CreateRemainingCountSnapshot();
            Assert.DoesNotThrow(() => VerticalSliceGameController.ValidateVisualCells(ChamberId.Vault, null));
            Assert.DoesNotThrow(() => VerticalSliceGameController.ValidateVisualCells(ChamberId.Vault, new long[0]));
            Assert.Throws<System.ArgumentException>(() => VerticalSliceGameController.ValidateVisualCells(ChamberId.Vault, new long[cells.Length - 1]));

            // Same total in the wrong cells: the sum check alone would accept this.
            int first = System.Array.FindIndex(cells, count => count > 0L);
            int second = System.Array.FindIndex(cells, first + 1, count => count > 0L);
            cells[first] -= 1L;
            cells[second] += 1L;
            Assert.Throws<System.ArgumentOutOfRangeException>(() => VerticalSliceGameController.ValidateVisualCells(ChamberId.Vault, cells));
        }

        [TestCase(ChamberId.Vault)]
        [TestCase(ChamberId.Strongroom)]
        [TestCase(ChamberId.Hoard)]
        public void Colors_ComeFromTheChamberLayers(ChamberId chamber)
        {
            GemLayerVisual[] layers = VerticalSliceGameController.CreateGemLayerVisuals(chamber);
            var surface = new GemMoundSurface(CreateField(), layers, GemMoundSettings.CreateForPit(SemiWidth, SemiDepth, 2f, true));
            for (int i = 0; i < surface.Vertices.Length; i++)
            {
                Color even = surface.EvenLayers[i];
                Vector4 odd = surface.OddLayers[i];
                Assert.IsTrue(MatchesLayer(even.r, even.g, even.b, layers, 0), "Even slot holds a blended color.");
                Assert.IsTrue(MatchesLayer(odd.x, odd.y, odd.z, layers, 1), "Odd slot holds a blended color.");
                Assert.That(odd.w, Is.InRange(0f, 1f));
            }
        }

        [Test]
        public void SoftwareBudget_DrawsFewerAndSimplerGemsButKeepsTheCrust()
        {
            GemVisualPlanSettings software = GemVisualPlanSettings.CreateForMound(true);
            GemVisualPlanSettings hardware = GemVisualPlanSettings.CreateForMound(false);
            Assert.Less(software.MaxInstancesPerChunk, hardware.MaxInstancesPerChunk);
            Assert.Less(software.RadialSegments, hardware.RadialSegments);
            Assert.IsTrue(GemMoundSettings.CreateForPit(SemiWidth, SemiDepth, 2f, true).Enabled);
        }

        [Test]
        public void CrustTexture_IsDeterministicAndFaceted()
        {
            Color32[] pixels = GemCrustTextureBaker.Bake(7);
            CollectionAssert.AreEqual(pixels, GemCrustTextureBaker.Bake(7));
            var seeds = new HashSet<byte>();
            byte darkest = 255;
            byte brightest = 0;
            foreach (Color32 pixel in pixels)
            {
                seeds.Add(pixel.b);
                darkest = pixel.a < darkest ? pixel.a : darkest;
                brightest = pixel.a > brightest ? pixel.a : brightest;
            }

            Assert.Greater(seeds.Count, 60);
            Assert.Less(darkest, 80);
            Assert.AreEqual(255, brightest);
        }

        private static GemDensityField CreateField()
        {
            GemDensityFieldSettings settings = GemDensityFieldSettings.CreateVaultSpike();
            settings.ChunksX = 4;
            settings.ChunksZ = 3;
            settings.CellsPerChunk = 8;
            settings.ChunkSize = 3.6f;
            settings.ChamberRadius = 5.65f;
            settings.ChamberRadiusXScale = 1.42f;
            settings.ChamberRadiusZScale = 0.92f;
            settings.LayerCount = 5;
            settings.ExcavationDepthScale = 1.65f;
            settings.Center = new Vector2(0f, 0f);
            return new GemDensityField(settings);
        }

        private static GemMoundSurface CreateSurface(GemDensityField field, bool software)
        {
            return new GemMoundSurface(
                field,
                VerticalSliceGameController.CreateGemLayerVisuals(ChamberId.Vault),
                GemMoundSettings.CreateForPit(SemiWidth, SemiDepth, 2f, software));
        }

        private static float SampleRichness(GemMoundSurface surface, float x, float z)
        {
            int nearest = 0;
            float best = float.MaxValue;
            for (int i = 0; i < surface.Vertices.Length; i++)
            {
                float dx = surface.Vertices[i].x - x;
                float dz = surface.Vertices[i].z - z;
                if (dx * dx + dz * dz < best)
                {
                    best = dx * dx + dz * dz;
                    nearest = i;
                }
            }

            return surface.EvenLayers[nearest].a;
        }

        private static bool MatchesLayer(float r, float g, float b, GemLayerVisual[] layers, int parity)
        {
            for (int i = parity; i < layers.Length; i += 2)
            {
                float lr = Mathf.Pow(layers[i].Color.r, 2.2f);
                float lg = Mathf.Pow(layers[i].Color.g, 2.2f);
                float lb = Mathf.Pow(layers[i].Color.b, 2.2f);
                if (Mathf.Abs(r * lg - g * lr) < 0.001f && Mathf.Abs(g * lb - b * lg) < 0.001f && Mathf.Abs(r * lb - b * lr) < 0.001f)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
