using System;
using System.Collections.Generic;
using NUnit.Framework;
using StealEveryGem.World.SpikeGemRender;
using UnityEngine;

namespace StealEveryGem.Tests.EditMode.SpikeGemRender
{
    public sealed class GemInstanceBatchBuilderTests
    {
        [Test]
        public void Build_GroupsByLayerAndSplitsAtDrawLimit()
        {
            var layers = GemLayerVisual.CreateVaultDefaults();
            var instances = new List<GemInstanceTransform>();
            for (var i = 0; i < 50; i++)
            {
                instances.Add(new GemInstanceTransform(
                    new Vector3(i, i * 0.1f, -i),
                    Quaternion.identity,
                    Vector3.one,
                    0,
                    0,
                    i));
            }

            for (var i = 0; i < 12; i++)
            {
                instances.Add(new GemInstanceTransform(
                    new Vector3(-i, 0f, i),
                    Quaternion.identity,
                    Vector3.one,
                    1,
                    0,
                    i));
            }

            var batches = GemInstanceBatchBuilder.Build(instances, layers, 10);
            var layerZeroCount = 0;
            var layerOneCount = 0;
            for (var i = 0; i < batches.Count; i++)
            {
                Assert.That(batches[i].Count, Is.LessThanOrEqualTo(10));
                Assert.That(batches[i].Matrices.Length, Is.EqualTo(batches[i].Count));
                if (batches[i].LayerIndex == 0)
                {
                    layerZeroCount += batches[i].Count;
                }
                else if (batches[i].LayerIndex == 1)
                {
                    layerOneCount += batches[i].Count;
                }
                else
                {
                    Assert.Fail($"Unexpected layer batch {batches[i].LayerIndex}");
                }
            }

            Assert.That(layerZeroCount, Is.EqualTo(50));
            Assert.That(layerOneCount, Is.EqualTo(12));
            Assert.That(batches.Count, Is.EqualTo(7));
        }

        [Test]
        public void Build_AppliesLayerScaleAndPreservesWorldTranslation()
        {
            var layers = new[]
            {
                new GemLayerVisual("test", Color.red, GemVisualShape.FacetedOval, 0.25f)
            };
            var instances = new[]
            {
                new GemInstanceTransform(new Vector3(3f, 4f, 5f), Quaternion.identity, Vector3.one * 2f, 0, 0, 0)
            };

            var batches = GemInstanceBatchBuilder.Build(instances, layers, 10);
            var matrix = batches[0].Matrices[0];
            var translation = matrix.GetColumn(3);

            Assert.That(translation.x, Is.EqualTo(3f));
            Assert.That(translation.y, Is.EqualTo(4f));
            Assert.That(translation.z, Is.EqualTo(5f));
            Assert.That(matrix.m00, Is.EqualTo(0.5f).Within(0.0001f));
            Assert.That(matrix.m11, Is.EqualTo(0.5f).Within(0.0001f));
            Assert.That(matrix.m22, Is.EqualTo(0.5f).Within(0.0001f));
        }

        [Test]
        public void Build_InvalidLayerReferenceThrows()
        {
            var layers = GemLayerVisual.CreateVaultDefaults();
            var instances = new[]
            {
                new GemInstanceTransform(Vector3.zero, Quaternion.identity, Vector3.one, layers.Length + 1, 0, 0)
            };

            Assert.That(() => GemInstanceBatchBuilder.Build(instances, layers, 10), Throws.TypeOf<ArgumentOutOfRangeException>());
        }

        [Test]
        public void CreateIndirectArgs_UsesUnityIndexedDrawLayout()
        {
            var args = GemInstanceBatchBuilder.CreateIndirectArgs(36, 7);
            Assert.That(args, Has.Length.EqualTo(5));
            Assert.That(args[0], Is.EqualTo(36u));
            Assert.That(args[1], Is.EqualTo(7u));
            Assert.That(args[2], Is.EqualTo(0u));
            Assert.That(args[3], Is.EqualTo(0u));
            Assert.That(args[4], Is.EqualTo(0u));
        }

        [Test]
        public void LayerDefaults_AreDistinctAndUseValidShapesAndScales()
        {
            var layers = GemLayerVisual.CreateFullDefaults();
            var ids = new HashSet<string>();
            for (var i = 0; i < layers.Length; i++)
            {
                Assert.That(ids.Add(layers[i].Id), Is.True, $"Duplicate layer id {layers[i].Id}");
                Assert.That(layers[i].BaseScale, Is.GreaterThan(0.01f));
                Assert.That(System.Enum.IsDefined(typeof(GemVisualShape), layers[i].Shape), Is.True);
                Assert.That(layers[i].Color.a, Is.EqualTo(1f));
            }

            Assert.That(layers.Length, Is.EqualTo(15));
        }
    }
}
