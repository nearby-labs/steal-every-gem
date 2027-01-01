#nullable enable

using NUnit.Framework;
using StealEveryGem.VFX;
using UnityEngine;

namespace StealEveryGem.Tests.VFX
{
    public sealed class VfxCommandBufferTests
    {
        [Test]
        public void Queue_DequeuesInFifoOrderWithoutAllocatingGrowth()
        {
            var buffer = new VfxCommandBuffer(3);
            for (int i = 0; i < 3; i++)
            {
                VfxCommand command = VfxCommand.SpawnBurst(VfxBurstKind.Sparkle, Vector3.zero, Vector3.up, 1.0f, 1.0f, Color.white, 0L, i + 1);
                Assert.IsTrue(buffer.TryEnqueue(command));
            }

            for (int i = 0; i < 3; i++)
            {
                Assert.IsTrue(buffer.TryDequeue(out VfxCommand command));
                Assert.AreEqual(i + 1, command.Seed);
            }

            Assert.IsFalse(buffer.TryDequeue(out _));
            Assert.AreEqual(3L, buffer.EnqueuedCount);
            Assert.AreEqual(3L, buffer.DequeuedCount);
        }

        [Test]
        public void FullQueue_DropsNormalCommandsButCriticalCommandsOverwriteOldest()
        {
            var buffer = new VfxCommandBuffer(2);
            Assert.IsTrue(buffer.TryEnqueue(VfxCommand.SpawnBurst(VfxBurstKind.Generic, Vector3.zero, Vector3.up, 1.0f, 1.0f, Color.white, 0L, 1)));
            Assert.IsTrue(buffer.TryEnqueue(VfxCommand.SpawnBurst(VfxBurstKind.Generic, Vector3.zero, Vector3.up, 1.0f, 1.0f, Color.white, 0L, 2)));

            Assert.IsFalse(buffer.TryEnqueue(VfxCommand.SpawnBurst(VfxBurstKind.Generic, Vector3.zero, Vector3.up, 1.0f, 1.0f, Color.white, 0L, 3)));
            VfxCommand critical = VfxCommand.HatchReveal(StealEveryGem.Data.ChamberId.Vault, StealEveryGem.Data.ChamberId.Strongroom, Vector3.zero, 5.0f, 4, 9L);
            Assert.IsTrue(buffer.TryEnqueue(critical));

            Assert.AreEqual(2, buffer.Count);
            Assert.AreEqual(1L, buffer.OverwrittenCount);
            Assert.IsTrue(buffer.TryDequeue(out VfxCommand first));
            Assert.AreEqual(2, first.Seed);
            Assert.IsTrue(buffer.TryDequeue(out VfxCommand second));
            Assert.AreEqual(VfxCommandKind.HatchReveal, second.Kind);
            Assert.AreEqual(4, second.Seed);
        }
    }
}
