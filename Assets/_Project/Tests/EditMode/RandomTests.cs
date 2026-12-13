using System;
using JewelForge.Core;
using NUnit.Framework;

namespace JewelForge.Core.Tests
{
    public class RandomTests
    {
        [Test]
        public void SameSeed_ProducesSameSequence()
        {
            var a = new Pcg32Random(12345);
            var b = new Pcg32Random(12345);

            for (int i = 0; i < 1000; i++)
            {
                Assert.AreEqual(a.NextUInt(), b.NextUInt(), $"Sequences diverged at index {i}.");
            }
        }

        [Test]
        public void DifferentSeeds_ProduceDifferentSequences()
        {
            var a = new Pcg32Random(1);
            var b = new Pcg32Random(2);

            int differences = 0;
            for (int i = 0; i < 100; i++)
            {
                if (a.NextUInt() != b.NextUInt()) differences++;
            }

            Assert.Greater(differences, 90);
        }

        [Test]
        public void MatchesReferenceImplementation()
        {
            // First outputs of the reference pcg32 demo (pcg32_srandom_r(&rng, 42u, 54u)).
            // Guards against accidental algorithm changes, which would silently change every
            // seeded board and break shared seeds and replays.
            var random = new Pcg32Random(42UL, 54UL);
            uint[] expected = { 0xa15c02b7u, 0x7b47f409u, 0xba1d3330u, 0x83d2f293u, 0xbfa4784bu, 0xcbed606eu };

            for (int i = 0; i < expected.Length; i++)
            {
                Assert.AreEqual(expected[i], random.NextUInt(), $"Output {i} differs from the reference.");
            }
        }

        [Test]
        public void NextInt_StaysWithinBounds_AndCoversRange()
        {
            var random = new Pcg32Random(7);
            var seen = new bool[6];

            for (int i = 0; i < 10000; i++)
            {
                int value = random.NextInt(6);
                Assert.That(value, Is.InRange(0, 5));
                seen[value] = true;
            }

            CollectionAssert.DoesNotContain(seen, false);
        }

        [Test]
        public void NextInt_WithNonPositiveBound_Throws()
        {
            var random = new Pcg32Random(1);
            Assert.Throws<ArgumentOutOfRangeException>(() => random.NextInt(0));
            Assert.Throws<ArgumentOutOfRangeException>(() => random.NextInt(-3));
        }
    }
}
