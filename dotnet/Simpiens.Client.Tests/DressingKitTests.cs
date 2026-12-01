using System;
using System.Collections.Generic;
using System.Linq;
using Simpiens.Presentation;
using Simpiens.Presentation.Art;
using Xunit;

namespace Simpiens.Client.Tests
{
    /// <summary>
    /// The dressing's generators (Epic PLACES plan 4, L.S, LF3): the same seed makes the same bytes, seeds make variants, a size is kept,
    /// a piece is painted in its ramp's tones only, a tuft's sway frames bend only its tops, and the noise reads as patches.
    /// </summary>
    public class DressingKitTests
    {
        private static readonly Ramp Stone = SpriteKit.RampOf(new Rgba32(120, 110, 96));

        public static IEnumerable<object[]> Generators() => new[]
        {
            new object[] { "pebble" }, new object[] { "heap" }, new object[] { "tuft" }, new object[] { "puddle" }, new object[] { "shards" },
        };

        private static PixelSprite Make(string generator, uint seed) => generator switch
        {
            "pebble" => DressingKit.Pebble("p", seed, 6, 4, Stone),
            "heap" => DressingKit.Heap("h", seed, 10, 7, 4, Stone),
            "tuft" => DressingKit.Tuft("t", seed, 7, 8, Stone),
            "puddle" => DressingKit.Puddle("w", seed, 10, 5, Stone),
            "shards" => DressingKit.Shards("s", seed, 7, 10, 3, Stone),
            _ => throw new ArgumentOutOfRangeException(nameof(generator)),
        };

        [Theory]
        [MemberData(nameof(Generators))]
        public void TheSameSeedMakesTheSameBytes(string generator)
        {
            for (uint seed = 1; seed <= 16; seed++)
                Assert.Equal(Make(generator, seed).Pixels, Make(generator, seed).Pixels);
        }

        [Theory]
        [MemberData(nameof(Generators))]
        public void SeedsMakeVariantsOfTheSizeAsked(string generator)
        {
            var made = Enumerable.Range(1, 12).Select(seed => Make(generator, (uint)seed)).ToList();
            var first = made[0];
            Assert.All(made, m => Assert.Equal((first.Width, first.Height), (m.Width, m.Height)));
            Assert.All(made, m => Assert.Contains(m.Pixels, p => p.A != 0));
            int distinct = made.Select(m => string.Join(",", m.Pixels.Select(p => p.GetHashCode()))).Distinct().Count();
            Assert.True(distinct >= 6, $"{generator}: only {distinct} distinct pieces from 12 seeds.");
        }

        [Theory]
        [MemberData(nameof(Generators))]
        public void APieceIsPaintedInItsRampsTonesOnly(string generator)
        {
            var tones = new HashSet<(byte, byte, byte)> { Key(Stone.Highlight), Key(Stone.Base), Key(Stone.Shade), Key(Stone.Deep) };
            for (uint seed = 1; seed <= 8; seed++)
                foreach (var p in Make(generator, seed).Pixels.Where(p => p.A != 0))
                    Assert.Contains(Key(p), tones);
        }

        [Fact]
        public void ATuftsSwayBendsOnlyItsTops()
        {
            for (uint seed = 1; seed <= 8; seed++)
            {
                var straight = DressingKit.Tuft("t", seed, 7, 9, Stone);
                foreach (int lean in new[] { -1, 1 })
                {
                    var leaning = DressingKit.Tuft("t", seed, 7, 9, Stone, lean);
                    Assert.NotEqual(straight.Pixels, leaning.Pixels);
                    for (int y = 9 - 3; y < 9; y++) // the roots stay where they stand
                        for (int x = 0; x < 7; x++)
                            Assert.Equal(straight.Pixels[y * 7 + x], leaning.Pixels[y * 7 + x]);
                }
            }
        }

        [Fact]
        public void NoiseReadsAsPatches()
        {
            const int scale = 6;
            for (int y = -20; y < 20; y++)
                for (int x = -20; x < 20; x++)
                {
                    int here = DressingKit.Noise(x, y, scale, 7u);
                    Assert.InRange(here, 0, 255);
                    Assert.Equal(here, DressingKit.Noise(x, y, scale, 7u));
                    Assert.True(Math.Abs(here - DressingKit.Noise(x + 1, y, scale, 7u)) <= 255 / scale + 1, "Neighbours differ by little.");
                    Assert.True(Math.Abs(here - DressingKit.Noise(x, y + 1, scale, 7u)) <= 255 / scale + 1, "Neighbours differ by little.");
                }
            var field7 = Enumerable.Range(0, 40).Select(x => DressingKit.Noise(x * 2, x, scale, 7u)).ToArray();
            var field8 = Enumerable.Range(0, 40).Select(x => DressingKit.Noise(x * 2, x, scale, 8u)).ToArray();
            Assert.NotEqual(field7, field8); // a salt is its own field
            Assert.True(Enumerable.Range(0, 60).Select(x => DressingKit.Noise(x * 3, 0, scale, 9u)).Distinct().Count() > 20, "The field varies.");
        }

        [Fact]
        public void AMapsNameSaltsItsDressing()
        {
            Assert.Equal(DressingKit.HashOf("Floor 1"), DressingKit.HashOf("Floor 1"));
            Assert.NotEqual(DressingKit.HashOf("Floor 1"), DressingKit.HashOf("Dev Map"));
        }

        private static (byte, byte, byte) Key(Rgba32 c) => (c.R, c.G, c.B);
    }
}
