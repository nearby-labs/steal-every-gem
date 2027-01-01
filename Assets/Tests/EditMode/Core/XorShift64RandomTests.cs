#nullable enable

using NUnit.Framework;
using StealEveryGem.Core.Random;

namespace StealEveryGem.Tests.Core
{
    public sealed class XorShift64RandomTests
    {
        [Test]
        public void Sequence_MatchesXorShift64StarGoldenValues()
        {
            var random = new XorShift64Random(123456789123456789UL);
            ulong[] expected =
            {
                1158825489356119387UL,
                9895966111453786738UL,
                16243329313320182473UL,
                3769113514209145730UL,
                1152405177534653929UL,
                4814883048280731463UL
            };

            for (int i = 0; i < expected.Length; i++)
            {
                Assert.AreEqual(expected[i], random.NextUInt64(), "sequence index " + i);
            }
        }

        [Test]
        public void SameSeed_ProducesIdenticalStreams()
        {
            var left = new XorShift64Random(42UL);
            var right = new XorShift64Random(42UL);
            for (int i = 0; i < 128; i++)
            {
                Assert.AreEqual(left.NextUInt64(), right.NextUInt64(), "sequence index " + i);
            }
        }

        [Test]
        public void StateRoundTrip_ContinuesSameSequence()
        {
            var random = new XorShift64Random(99UL);
            random.NextUInt64();
            random.NextUInt64();
            RandomSourceState state = random.CaptureState();
            ulong expected = random.NextUInt64();

            var restored = new XorShift64Random(7UL);
            restored.RestoreState(state);
            Assert.AreEqual(expected, restored.NextUInt64());
        }

        [Test]
        public void BoundedIntegers_AreInRangeAndDeterministic()
        {
            var random = new XorShift64Random(12345UL);
            for (int i = 0; i < 512; i++)
            {
                int value = random.NextInt32(-17, 43);
                Assert.GreaterOrEqual(value, -17);
                Assert.Less(value, 43);
            }

            var left = new XorShift64Random(12345UL);
            var right = new XorShift64Random(12345UL);
            for (int i = 0; i < 128; i++)
            {
                Assert.AreEqual(left.NextInt32(0, 1000), right.NextInt32(0, 1000));
            }
        }

        [Test]
        public void DerivedStreamSeed_IsStableAndNonZero()
        {
            ulong first = DeterministicRandomUtility.DeriveSeed(77UL, "world/vault/lodes");
            ulong second = DeterministicRandomUtility.DeriveSeed(77UL, "world/vault/lodes");
            ulong other = DeterministicRandomUtility.DeriveSeed(77UL, "world/vault/chunks");
            Assert.AreEqual(first, second);
            Assert.AreNotEqual(0UL, first);
            Assert.AreNotEqual(first, other);
        }
    }
}
