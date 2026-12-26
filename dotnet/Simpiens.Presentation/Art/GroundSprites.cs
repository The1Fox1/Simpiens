using System;
using System.Collections.Generic;
using Simpiens.Simulation.World;

namespace Simpiens.Presentation.Art
{
    /// <summary>What can lie in a ground's texture, beside its mottled base (Epic PLACES plan 4, L.1).</summary>
    [Flags]
    public enum GroundFeature : ushort
    {
        None = 0,
        /// <summary>Small stones: a lit pixel over a deep one.</summary>
        Pebbles = 1,
        /// <summary>A jagged crack across part of the tile.</summary>
        Crack = 2,
        /// <summary>Tilled rows along one of the floor's axes.</summary>
        Furrows = 4,
        /// <summary>A patch of the accent: grass, moss, loam, a wet stain.</summary>
        Patch = 8,
        /// <summary>A glowing vein of the accent's highlight across the tile.</summary>
        Vein = 16,
        /// <summary>A flagstone's joints, on one or both of its far edges and sometimes through it.</summary>
        Joints = 32,
        /// <summary>Two wheel ruts along one of the floor's axes.</summary>
        Ruts = 64,
        /// <summary>One larger stone set in the ground.</summary>
        Stone = 128,
    }

    /// <summary>
    /// A ground kind's look (L.1): its base and accent colours, how mottled it is, and what lies in its plain and its featured variants.
    /// The colours sit between the floor's old tints and its props', so what stands on the ground stays the brighter.
    /// </summary>
    public readonly struct GroundLook
    {
        public GroundLook(Rgba32 baseColour, Rgba32 accent, int mottle, GroundFeature plain, GroundFeature featured)
        {
            Base = baseColour;
            Accent = accent;
            Mottle = mottle;
            Plain = plain;
            Featured = featured;
        }

        public Rgba32 Base { get; }
        public Rgba32 Accent { get; }
        /// <summary>How much of the base is mottled into its lighter and darker tones, in percent.</summary>
        public int Mottle { get; }
        public GroundFeature Plain { get; }
        public GroundFeature Featured { get; }
    }

    /// <summary>
    /// The grounds' tiles (Epic PLACES plan 4, L.1; the living floor's first layer): for each ground kind, <see cref="Variants"/> variants
    /// of its tile in both view modes, the first <see cref="PlainVariants"/> plain (its base mottled, a few of its plain features) and the
    /// rest featured (a crack, a stone, a vein, a patch). The dressing picks one per cell by a hash and flips it at random, so a zone never
    /// lines up into a grid. Generated on the CPU in integers and pinned; the looks are this class's own data, so it reads no table.
    /// </summary>
    public static class GroundSprites
    {
        public const int Variants = 6;
        public const int PlainVariants = 4;

        /// <summary>A ground's tones each this many percent from its base (<see cref="DressingKit.SoftRamp"/>), and its mottle's lattice in pixels.</summary>
        public const int Spread = 12, MottleScale = 4;

        private static readonly List<PixelSprite> _all = new List<PixelSprite>();

        /// <summary>Every ground tile: each kind's top-down variants, then its isometric ones, in the kinds' order.</summary>
        public static IReadOnlyList<PixelSprite> All => _all;

        /// <summary>The kinds with a look: every <see cref="GroundKind"/> but None, which draws the old tinted flagstone.</summary>
        public static IReadOnlyList<GroundKind> Kinds { get; } = new[]
        {
            GroundKind.Worked, GroundKind.Garden, GroundKind.Rubble, GroundKind.Damp, GroundKind.Overgrown, GroundKind.Crystal, GroundKind.Dirt, GroundKind.Ancient,
        };

        /// <summary>Each kind's look.</summary>
        public static GroundLook LookOf(GroundKind kind) => kind switch
        {
            GroundKind.Worked => new GroundLook(new Rgba32(112, 106, 94), new Rgba32(92, 84, 72), 18, GroundFeature.None, GroundFeature.Joints | GroundFeature.Crack),
            GroundKind.Garden => new GroundLook(new Rgba32(92, 70, 50), new Rgba32(78, 110, 52), 22, GroundFeature.Furrows, GroundFeature.Furrows | GroundFeature.Patch),
            GroundKind.Rubble => new GroundLook(new Rgba32(108, 94, 78), new Rgba32(86, 80, 76), 26, GroundFeature.Pebbles, GroundFeature.Pebbles | GroundFeature.Stone),
            GroundKind.Damp => new GroundLook(new Rgba32(66, 78, 76), new Rgba32(48, 66, 72), 24, GroundFeature.Pebbles, GroundFeature.Patch | GroundFeature.Crack),
            GroundKind.Overgrown => new GroundLook(new Rgba32(72, 90, 56), new Rgba32(90, 74, 54), 30, GroundFeature.Patch, GroundFeature.Patch | GroundFeature.Stone),
            GroundKind.Crystal => new GroundLook(new Rgba32(58, 56, 72), new Rgba32(96, 196, 214), 20, GroundFeature.Pebbles, GroundFeature.Vein | GroundFeature.Crack),
            GroundKind.Dirt => new GroundLook(new Rgba32(118, 98, 74), new Rgba32(96, 80, 60), 22, GroundFeature.Pebbles, GroundFeature.Ruts | GroundFeature.Pebbles),
            GroundKind.Ancient => new GroundLook(new Rgba32(98, 96, 96), new Rgba32(72, 84, 64), 16, GroundFeature.Crack, GroundFeature.Joints | GroundFeature.Crack | GroundFeature.Patch),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "No ground look."),
        };

        /// <summary>The name of <paramref name="kind"/>'s tile <paramref name="variant"/> in a view mode (<paramref name="isometric"/>).</summary>
        public static string Name(GroundKind kind, int variant, bool isometric) => (isometric ? "Iso_Ground_" : "Ground_") + kind + "_" + variant;

        /// <summary>The name of <paramref name="kind"/>'s fringe reaching in from <paramref name="side"/> of a cell (L.2), in a view mode.</summary>
        public static string FringeName(GroundKind kind, FloorSide side, bool isometric) => (isometric ? "Iso_Fringe_" : "Fringe_") + kind + "_" + side;

        /// <summary>
        /// Which ground lies over which where two meet on open floor (L.2; Age of Empires II's priority): growth over soil, damp over dry, loose
        /// over laid. A ground's fringe is drawn over a neighbour of lower priority.
        /// </summary>
        public static int Priority(GroundKind kind) => kind switch
        {
            GroundKind.Overgrown => 8,
            GroundKind.Garden => 7,
            GroundKind.Damp => 6,
            GroundKind.Crystal => 5,
            GroundKind.Dirt => 4,
            GroundKind.Rubble => 3,
            GroundKind.Ancient => 2,
            GroundKind.Worked => 1,
            _ => 0,
        };

        /// <summary>How far a fringe reaches into its cell, in parts of a cell: at least, and at most where its ragged edge pushes in.</summary>
        public const float FringeLeast = 0.12f, FringeMost = 0.42f;

        static GroundSprites()
        {
            foreach (var kind in Kinds)
            {
                var look = LookOf(kind);
                for (int v = 0; v < Variants; v++) _all.Add(Tile(kind, look, v, isometric: false));
                for (int v = 0; v < Variants; v++) _all.Add(Tile(kind, look, v, isometric: true));
            }
            foreach (var kind in Kinds)
                foreach (bool isometric in new[] { false, true })
                {
                    var plain = Tile(kind, LookOf(kind), 0, isometric); // the fringe's pixels are the kind's first plain tile's
                    for (int side = 0; side < 4; side++) _all.Add(Fringe(kind, plain, (FloorSide)side, isometric));
                }
        }

        /// <summary>
        /// <paramref name="kind"/>'s ground reaching into a cell from its <paramref name="side"/> (L.2): the kind's own pixels in a band along that
        /// edge, its inner edge ragged by a noise along the edge, the rest clear; drawn over a lower-priority neighbour's tile, it softens
        /// the line where two grounds meet. A pixel's place in the cell is found from the view mode's tile shape: in isometric, +x runs down
        /// to the right and +y down to the left, so the east edge is the diamond's lower right.
        /// </summary>
        private static PixelSprite Fringe(GroundKind kind, PixelSprite plain, FloorSide side, bool isometric)
        {
            int width = plain.Width, height = plain.Height;
            uint salt = (uint)kind * 31u + (uint)side * 977u + (isometric ? 7u : 0u);
            var pixels = new Rgba32[width * height];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    var p = plain.Pixels[y * width + x];
                    if (p.A == 0) continue;
                    DressingKit.CellOffset(x, y, width, height, isometric, out float fx, out float fy); // -0.5 .. 0.5 across the cell, by the world's axes
                    float inward = DressingKit.Inward(side, fx, fy);
                    float along = side == FloorSide.East || side == FloorSide.West ? fy : fx;
                    int step = (int)((along + 0.5f) * 24f); // the noise along the edge, a few steps a cell
                    float reach = FringeLeast + (FringeMost - FringeLeast) * DressingKit.Noise(step, 0, 3, salt) / 255f;
                    if (inward < reach) pixels[y * width + x] = p;
                }
            return new PixelSprite(FringeName(kind, side, isometric), width, height, pixels);
        }

        private static PixelSprite Tile(GroundKind kind, in GroundLook look, int variant, bool isometric)
        {
            int width = isometric ? IsometricSprites.TileWidth : 16, height = isometric ? IsometricSprites.TileHeight : 16;
            uint salt = (uint)kind * 7919u + (uint)variant * 104729u + (isometric ? 1u : 0u);
            var ramp = DressingKit.SoftRamp(look.Base, Spread); // the floor's quiet ramp: what stands on it stays the brighter
            var accent = DressingKit.SoftRamp(look.Accent, Spread + 2);
            var glow = SpriteKit.RampOf(look.Accent); // a vein's light is the one loud thing a ground has
            var dice = new DressingKit.Dice(salt);
            var pixels = new Rgba32[width * height];

            // The base, mottled at two scales: patches of its lighter and darker tones, and specks (scaled lattice for 64x32 iso)
            int mottleScale = isometric ? MottleScale * 2 : MottleScale;
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    if (!Inside(x, y, width, height, isometric)) continue;
                    int n = DressingKit.Noise(x, y, mottleScale, salt);
                    uint h = DressingKit.Hash(x, y, salt ^ 0x5EEDu) % 100;
                    var tone = ramp.Base;
                    if (n < 128 - look.Mottle * 2) tone = ramp.Shade;
                    else if (n > 128 + look.Mottle * 3) tone = ramp.Highlight;
                    if (h < 2) tone = ramp.Shade;
                    else if (h < 3) tone = ramp.Highlight;
                    pixels[y * width + x] = tone;
                }

            var features = variant < PlainVariants ? look.Plain : look.Featured;
            if ((features & GroundFeature.Patch) != 0 && variant >= PlainVariants) Patch(pixels, width, height, isometric, accent, ref dice);
            if ((features & GroundFeature.Furrows) != 0) Furrows(pixels, width, height, isometric, ramp, variant);
            if ((features & GroundFeature.Ruts) != 0) Ruts(pixels, width, height, isometric, ramp, ref dice);
            if ((features & GroundFeature.Joints) != 0) Joints(pixels, width, height, isometric, ramp, variant, ref dice);
            if ((features & GroundFeature.Pebbles) != 0) Pebbles(pixels, width, height, isometric, ramp, dice.Between(2, isometric ? 6 : 4), ref dice);
            if ((features & GroundFeature.Stone) != 0) Stone(pixels, width, height, isometric, ramp, ref dice);
            if ((features & GroundFeature.Crack) != 0 && (variant >= PlainVariants || variant == PlainVariants - 1)) Crack(pixels, width, height, isometric, ramp.Deep, ref dice);
            if ((features & GroundFeature.Vein) != 0) Vein(pixels, width, height, isometric, glow, ref dice);
            return new PixelSprite(Name(kind, variant, isometric), width, height, pixels);
        }

        /// <summary>Inside the tile: the 2:1 diamond in isometric (the floor tile's own shape), the whole square in top-down.</summary>
        private static bool Inside(int x, int y, int width, int height, bool isometric)
            => x >= 0 && y >= 0 && x < width && y < height && (!isometric || Math.Abs(2 * x + 1 - width) * height + Math.Abs(2 * y + 1 - height) * width < width * height);

        private static void Set(Rgba32[] pixels, int width, int height, bool isometric, int x, int y, Rgba32 colour)
        {
            if (Inside(x, y, width, height, isometric)) pixels[y * width + x] = colour;
        }

        /// <summary>A point inside the tile, kept off its edge by <paramref name="margin"/> pixels.</summary>
        private static (int X, int Y) SomewhereInside(int width, int height, bool isometric, int margin, ref DressingKit.Dice dice)
        {
            for (int tries = 0; tries < 64; tries++)
            {
                int x = dice.Between(margin, width - 1 - margin), y = dice.Between(margin / 2, height - 1 - margin / 2);
                if (Inside(x - margin, y, width, height, isometric) && Inside(x + margin, y, width, height, isometric) && Inside(x, y - margin / 2, width, height, isometric) && Inside(x, y + margin / 2, width, height, isometric)) return (x, y);
            }
            return (width / 2, height / 2);
        }

        private static void Patch(Rgba32[] pixels, int width, int height, bool isometric, in Ramp accent, ref DressingKit.Dice dice)
        {
            var (cx, cy) = SomewhereInside(width, height, isometric, isometric ? 12 : 4, ref dice);
            int rx = isometric ? dice.Between(8, 16) : dice.Between(3, 5), ry = isometric ? rx / 2 + 1 : rx;
            for (int y = cy - ry; y <= cy + ry; y++)
                for (int x = cx - rx; x <= cx + rx; x++)
                {
                    int dx = x - cx, dy = y - cy;
                    if (dx * dx * ry * ry + dy * dy * rx * rx > rx * rx * ry * ry) continue;
                    uint h = DressingKit.Hash(x, y, (uint)(cx * 31 + cy)) % 100;
                    if (h < 30) continue; // ragged
                    Set(pixels, width, height, isometric, x, y, h < 45 ? accent.Shade : h > 88 ? accent.Highlight : accent.Base);
                }
        }

        private static void Furrows(Rgba32[] pixels, int width, int height, bool isometric, in Ramp ramp, int variant)
        {
            int phase = variant % 4;
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    if (!Inside(x, y, width, height, isometric)) continue;
                    int along = isometric ? x + 2 * y : y; // a floor axis: a 2:1 line in isometric
                    int row = (along + phase * (isometric ? 2 : 1)) % (isometric ? 16 : 4);
                    if (row == 0 || (isometric && row == 1)) pixels[y * width + x] = ramp.Deep;
                    else if ((isometric ? row == 2 : row == 1) && pixels[y * width + x] != ramp.Shade) pixels[y * width + x] = ramp.Highlight;
                }
        }

        private static void Ruts(Rgba32[] pixels, int width, int height, bool isometric, in Ramp ramp, ref DressingKit.Dice dice)
        {
            int offset = dice.Between(0, 2);
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    if (!Inside(x, y, width, height, isometric)) continue;
                    int across = isometric ? x - 2 * y + offset * 4 : x + offset; // across the road
                    int period = isometric ? 32 : 8;
                    int m = ((across % period) + period) % period;
                    if (isometric)
                    {
                        if (m == 4 || m == 5 || m == 6 || m == period - 6 || m == period - 5 || m == period - 4)
                            pixels[y * width + x] = m == 4 || m == period - 6 ? ramp.Deep : ramp.Shade;
                    }
                    else if (m == 2 || m == 3 || m == period - 3 || m == period - 2)
                    {
                        pixels[y * width + x] = m == 2 || m == period - 3 ? ramp.Deep : ramp.Shade;
                    }
                }
        }

        /// <summary>
        /// A laid stone's joints (a featured variant): a run along part of one far edge, and a split part way through along a floor axis, both
        /// in its shade, so stones read here and there and never as a grid.
        /// </summary>
        private static void Joints(Rgba32[] pixels, int width, int height, bool isometric, in Ramp ramp, int variant, ref DressingKit.Dice dice)
        {
            bool left = variant % 2 == 0;
            int from = dice.Between(0, width / 4), to = from + dice.Between(width / 3, width / 2);
            for (int y = 0; y < height; y++)
                for (int x = from; x <= to && x < width; x++)
                {
                    if (!Inside(x, y, width, height, isometric)) continue;
                    bool edge = isometric ? y < height / 2 && !Inside(x, y - 1, width, height, isometric) && (x < width / 2) == left : left ? x == 0 : y == 0;
                    if (edge) pixels[y * width + x] = ramp.Shade;
                }
            int at = isometric ? dice.Between(-12, 10) : dice.Between(5, 10); // through the tile's middle
            int start = dice.Between(0, height / 3), end = start + dice.Between(height / 3, height / 2);
            for (int y = start; y <= end && y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    if (!Inside(x, y, width, height, isometric)) continue;
                    int along = x - 2 * y; // in isometric a floor axis is a 2:1 line, two pixels a row
                    if (isometric ? along == at || along == at + 1 : x == at) pixels[y * width + x] = ramp.Shade;
                }
        }

        private static void Pebbles(Rgba32[] pixels, int width, int height, bool isometric, in Ramp ramp, int count, ref DressingKit.Dice dice)
        {
            for (int i = 0; i < count; i++)
            {
                var (x, y) = SomewhereInside(width, height, isometric, isometric ? 4 : 2, ref dice);
                Set(pixels, width, height, isometric, x, y, ramp.Highlight);
                if (isometric || dice.Chance(50)) Set(pixels, width, height, isometric, x + 1, y, ramp.Highlight);
                Set(pixels, width, height, isometric, x, y + 1, ramp.Deep);
                Set(pixels, width, height, isometric, x + 1, y + 1, ramp.Deep);
            }
        }

        private static void Stone(Rgba32[] pixels, int width, int height, bool isometric, in Ramp ramp, ref DressingKit.Dice dice)
        {
            var (cx, cy) = SomewhereInside(width, height, isometric, isometric ? 10 : 5, ref dice);
            int rx = isometric ? 6 : 2, ry = isometric ? 4 : 2;
            for (int y = cy - ry; y <= cy + ry; y++)
                for (int x = cx - rx; x <= cx + rx; x++)
                {
                    int dx = x - cx, dy = y - cy;
                    if (dx * dx * ry * ry + dy * dy * rx * rx > rx * rx * ry * ry) continue;
                    var tone = dy == ry || (dy == ry - 1 && Math.Abs(dx) == rx) ? ramp.Deep : dy < 0 && dx <= 0 ? ramp.Highlight : dx > 0 && dy >= 0 ? ramp.Shade : ramp.Base;
                    Set(pixels, width, height, isometric, x, y, tone);
                }
        }

        /// <summary>A glowing vein: a long meandering line across the tile in the accent's shade, lit here and there in its base.</summary>
        private static void Vein(Rgba32[] pixels, int width, int height, bool isometric, in Ramp glow, ref DressingKit.Dice dice)
        {
            var (x, y) = SomewhereInside(width, height, isometric, isometric ? 4 : 2, ref dice);
            int steps = isometric ? dice.Between(28, 44) : dice.Between(10, 16);
            int dx = dice.Chance(50) ? 1 : -1, dy = dice.Chance(50) ? 1 : -1;
            for (int i = 0; i < steps; i++)
            {
                Set(pixels, width, height, isometric, x, y, dice.Chance(25) ? glow.Base : glow.Shade);
                if (isometric) Set(pixels, width, height, isometric, x + 1, y, glow.Shade);
                if (dice.Chance(isometric ? 60 : 50)) x += dx;
                else y += dy;
                if (dice.Chance(20)) dy = -dy;
                if (dice.Chance(8)) dx = -dx;
            }
        }

        private static void Crack(Rgba32[] pixels, int width, int height, bool isometric, Rgba32 colour, ref DressingKit.Dice dice)
        {
            var (x, y) = SomewhereInside(width, height, isometric, isometric ? 6 : 3, ref dice);
            int steps = isometric ? dice.Between(14, 24) : dice.Between(5, 9);
            int dx = dice.Chance(50) ? 1 : -1;
            for (int i = 0; i < steps; i++)
            {
                Set(pixels, width, height, isometric, x, y, colour);
                if (dice.Chance(isometric ? 65 : 50)) x += dx;
                else y += dice.Chance(50) ? 1 : -1;
                if (dice.Chance(15)) dx = -dx;
            }
        }
    }
}
