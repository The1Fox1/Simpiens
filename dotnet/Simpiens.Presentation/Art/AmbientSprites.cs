using System;
using System.Collections.Generic;
using Simpiens.Simulation.World;

namespace Simpiens.Presentation.Art
{
    /// <summary>
    /// Ambient life's sprites (Epic PLACES plan 4, L.6; the living floor's sixth layer): each ground's motes, a speck or two of its colour
    /// (dust over rubble and stone, spores over growth, pollen over the garden, drips over the damp, glints over the crystal), in
    /// <see cref="MoteVariants"/> shapes; and smoke's puffs in <see cref="SmokeSizes"/> sizes, growing as they rise. Drawn faded by the
    /// time of their loop. A generator: it reads no table and no sheet.
    /// </summary>
    public static class AmbientSprites
    {
        public const int MoteVariants = 3, SmokeSizes = 4;

        private static readonly List<PixelSprite> _all = new List<PixelSprite>();

        /// <summary>Each ground's motes, then the smoke's puffs.</summary>
        public static IReadOnlyList<PixelSprite> All => _all;

        public static string MoteName(GroundKind kind, int variant) => "Mote_" + kind + "_" + variant;

        public static string SmokeName(int size) => "Smoke_" + size;

        /// <summary>The colour of a ground's motes.</summary>
        public static Rgba32 MoteColour(GroundKind kind) => kind switch
        {
            GroundKind.Overgrown => new Rgba32(196, 214, 146),
            GroundKind.Garden => new Rgba32(222, 210, 142),
            GroundKind.Damp => new Rgba32(160, 192, 212),
            GroundKind.Crystal => new Rgba32(178, 240, 250),
            _ => new Rgba32(204, 192, 168), // dust
        };

        static AmbientSprites()
        {
            foreach (var kind in GroundSprites.Kinds)
                for (int v = 0; v < MoteVariants; v++) _all.Add(Mote(kind, v));
            for (int size = 0; size < SmokeSizes; size++) _all.Add(Puff(size));
        }

        /// <summary>A speck (ART-1): softened warm translucency so motes read as delicate airborne dust/spores rather than bright white noise dots.</summary>
        private static PixelSprite Mote(GroundKind kind, int variant)
        {
            var baseColour = MoteColour(kind);
            var colour = new Rgba32(baseColour.R, baseColour.G, baseColour.B, 148);
            var soft = new Rgba32(baseColour.R, baseColour.G, baseColour.B, 64);
            Rgba32[] pixels;
            int width, height;
            if (kind == GroundKind.Damp)
            {
                width = 1;
                height = 2 + variant;
                pixels = new Rgba32[height];
                for (int y = 0; y < height; y++) pixels[y] = y == height - 1 ? colour : soft; // a drop and its tail above it
            }
            else
            {
                switch (variant)
                {
                    case 0: width = 1; height = 1; pixels = new[] { colour }; break;
                    case 1: width = 2; height = 1; pixels = new[] { colour, soft }; break;
                    default:
                        width = 3; height = 3;
                        pixels = new[] { Rgba32.Clear, soft, Rgba32.Clear, soft, colour, soft, Rgba32.Clear, soft, Rgba32.Clear };
                        break;
                }
            }
            return new PixelSprite(MoteName(kind, variant), width, height, pixels);
        }

        /// <summary>A puff of smoke: a soft round blob, its core denser than its rim, larger at each size.</summary>
        private static PixelSprite Puff(int size)
        {
            int width = 3 + size * 2, height = 3 + size + size / 2;
            var core = new Rgba32(222, 220, 226, 210); // whiter than the floor it rises over, so it reads over stone
            var rim = new Rgba32(206, 204, 212, 130);
            var pixels = new Rgba32[width * height];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    int dx = 2 * x + 1 - width, dy = 2 * y + 1 - height;
                    long d = (long)dx * dx * height * height + (long)dy * dy * width * width, r = (long)width * width * height * height;
                    if (d > r) continue;
                    pixels[y * width + x] = d * 2 < r ? core : rim;
                }
            return new PixelSprite(SmokeName(size), width, height, pixels);
        }
    }
}
