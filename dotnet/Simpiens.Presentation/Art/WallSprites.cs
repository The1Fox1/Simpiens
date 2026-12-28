using System;
using System.Collections.Generic;
using Simpiens.Simulation.World;

namespace Simpiens.Presentation.Art
{
    /// <summary>The wall's three shapes: isometric's full block, its cut-away stub, and top-down's flat wall.</summary>
    public enum WallShape : byte
    {
        Full = 0,
        Low = 1,
        Flat = 2,
    }

    /// <summary>
    /// The walls' dressing (Epic PLACES plan 4, L.5; the living floor's fourth layer): <see cref="Variants"/> dressed variants of the stone wall
    /// in each of its shapes for each ground kind, drawn over the plain wall:
    /// <list type="bullet">
    /// <item>cracks and tool marks in rubble;</item>
    /// <item>damp streaks and glowstone crust in the damp;</item>
    /// <item>moss and hanging vines where things grow;</item>
    /// <item>glowing seams in the crystal caves;</item>
    /// <item>a stone gone from an old course;</item>
    /// <item>worn bricks where the stone is worked.</item>
    /// </list>
    /// A wall cell takes its zone's kind and, by a hash, a plain or a dressed variant, so no run of wall repeats. A generator: it reads the
    /// plain walls' sprites and the grounds' looks, and no table or sheet.
    /// </summary>
    public static class WallSprites
    {
        public const int Variants = 3;

        private static readonly List<PixelSprite> _all = new List<PixelSprite>();
        private static readonly Dictionary<string, PixelSprite> _byName = new Dictionary<string, PixelSprite>(StringComparer.Ordinal);

        /// <summary>Every dressed wall: each kind's flat, full and low variants.</summary>
        public static IReadOnlyList<PixelSprite> All => _all;

        /// <summary>The name of <paramref name="kind"/>'s dressed wall <paramref name="variant"/> (1 to <see cref="Variants"/>) in a shape.</summary>
        public static string Name(GroundKind kind, WallShape shape, int variant) => "Wall_" + shape + "_" + kind + "_" + variant;

        public static PixelSprite Get(GroundKind kind, WallShape shape, int variant) => _byName[Name(kind, shape, variant)];

        static WallSprites()
        {
            foreach (var kind in GroundSprites.Kinds)
                foreach (WallShape shape in new[] { WallShape.Flat, WallShape.Full, WallShape.Low })
                    for (int v = 1; v <= Variants; v++)
                    {
                        var sprite = Dress(kind, shape, v);
                        _all.Add(sprite);
                        _byName.Add(sprite.Name, sprite);
                    }
        }

        private static PixelSprite Plain(WallShape shape)
        {
            if (shape == WallShape.Full && Baked.BakedSprites.TryGetOverride(ArtKeys.TileWall, out var fullBaked))
            {
                var layer = Baked.BakedArtOverlays.PrimaryLayerOf(fullBaked);
                if (layer != null && layer.FrameCount > 0 && layer.Frames[0].Width == IsometricSprites.Wall.Width && layer.Frames[0].Height == IsometricSprites.Wall.Height)
                    return layer.Frames[0];
            }
            if (shape == WallShape.Low && Baked.BakedSprites.TryGetOverride(ArtKeys.TileWallLow, out var lowBaked))
            {
                var layer = Baked.BakedArtOverlays.PrimaryLayerOf(lowBaked);
                if (layer != null && layer.FrameCount > 0 && layer.Frames[0].Width == IsometricSprites.LowWall.Width && layer.Frames[0].Height == IsometricSprites.LowWall.Height)
                    return layer.Frames[0];
            }
            return shape switch
            {
                WallShape.Full => IsometricSprites.Wall,
                WallShape.Low => IsometricSprites.LowWall,
                _ => ProceduralSprites.WallSprite,
            };
        }

        private static PixelSprite Dress(GroundKind kind, WallShape shape, int variant)
        {
            var plain = Plain(shape);
            int width = plain.Width, height = plain.Height;
            var pixels = (Rgba32[])plain.Pixels.Clone();
            var dice = new DressingKit.Dice((uint)kind * 7717u + (uint)shape * 389u + (uint)variant * 53u + 11u);
            var look = GroundSprites.LookOf(kind);
            var canvas = new Canvas(pixels, width, height, shape);
            switch (kind)
            {
                case GroundKind.Rubble:
                    canvas.Crack(ref dice, DressingKit.Scale(Darkest(pixels), 70));
                    canvas.Crack(ref dice, DressingKit.Scale(Darkest(pixels), 70));
                    if (variant != 2) canvas.Scratches(ref dice, dice.Between(3, 5));
                    if (variant == 3) canvas.Timber(ref dice, DressingKit.SoftRamp(new Rgba32(112, 80, 50), 20)); // a prop holding the worked face
                    break;
                case GroundKind.Dirt:
                    canvas.Crack(ref dice, DressingKit.Scale(Darkest(pixels), 70));
                    break;
                case GroundKind.Damp:
                    canvas.Streaks(ref dice, dice.Between(2, 4));
                    if (variant != 1) canvas.Specks(ref dice, dice.Between(3, 6), new Rgba32(150, 176, 92)); // glowstone crust
                    break;
                case GroundKind.Overgrown:
                case GroundKind.Garden:
                    canvas.Moss(ref dice, DressingKit.SoftRamp(new Rgba32(78, 112, 58), 18), dice.Between(4, 8));
                    if (variant != 3) canvas.Vines(ref dice, DressingKit.SoftRamp(new Rgba32(72, 108, 54), 20), dice.Between(1, 3));
                    break;
                case GroundKind.Crystal:
                    canvas.Seam(ref dice, SpriteKit.RampOf(look.Accent));
                    break;
                case GroundKind.Ancient:
                    if (variant == 1) canvas.Hole(ref dice, Darkest(pixels));
                    canvas.Crack(ref dice, DressingKit.Scale(Darkest(pixels), 70));
                    if (variant == 3) canvas.Moss(ref dice, DressingKit.SoftRamp(new Rgba32(84, 104, 66), 16), dice.Between(2, 4));
                    break;
                default: // worked stone: bricks worn lighter and darker here and there
                    canvas.Wear(ref dice, dice.Between(3, 6));
                    break;
            }
            return new PixelSprite(Name(kind, shape, variant), width, height, pixels);
        }

        /// <summary>The darkest opaque colour of a wall: its mortar.</summary>
        private static Rgba32 Darkest(Rgba32[] pixels)
        {
            var darkest = new Rgba32(255, 255, 255);
            int least = int.MaxValue;
            foreach (var p in pixels)
            {
                if (p.A == 0) continue;
                int v = p.R + p.G + p.B;
                if (v < least) { least = v; darkest = p; }
            }
            return darkest;
        }

        /// <summary>A wall's pixels with what is drawn on them: where its top lies and where its faces, by its shape.</summary>
        private readonly struct Canvas
        {
            private readonly Rgba32[] _pixels;
            private readonly int _width, _height;
            private readonly WallShape _shape;

            public Canvas(Rgba32[] pixels, int width, int height, WallShape shape)
            {
                _pixels = pixels;
                _width = width;
                _height = height;
                _shape = shape;
            }

            private bool Opaque(int x, int y) => x >= 0 && y >= 0 && x < _width && y < _height && _pixels[y * _width + x].A != 0;

            /// <summary>Whether a pixel is on the wall's top: the raised diamond in isometric; top-down's wall is all top.</summary>
            private bool OnTop(int x, int y) => _shape == WallShape.Flat || IsometricSprites.InDiamond(x, y, _width * 0.5f, IsometricSprites.TileHeight * 0.5f, _width, IsometricSprites.TileHeight);

            /// <summary>Whether a pixel is on a face, below the top (isometric's full wall and stub); top-down's flat wall counts as one.</summary>
            private bool OnFace(int x, int y) => Opaque(x, y) && (_shape == WallShape.Flat || !OnTop(x, y));

            private void Put(int x, int y, Rgba32 colour)
            {
                if (Opaque(x, y)) _pixels[y * _width + x] = colour;
            }

            private (int X, int Y) SomeFace(ref DressingKit.Dice dice)
            {
                for (int tries = 0; tries < 80; tries++)
                {
                    int x = dice.Below(_width), y = dice.Below(_height);
                    if (OnFace(x, y)) return (x, y);
                }
                return (_width / 2, _height - 4);
            }

            /// <summary>
            /// A timber prop up one face (the full wall's; a stub keeps only its foot): a post two pixels wide from the face's top to the floor, lit
            /// on its left, with a darker cap where it meets the top.
            /// </summary>
            public void Timber(ref DressingKit.Dice dice, in Ramp wood)
            {
                int scale = _shape == WallShape.Flat ? 1 : 2;
                int x = dice.Chance(50) ? dice.Between(4 * scale, _width / 2 - 6 * scale) : dice.Between(_width / 2 + 4 * scale, _width - 7 * scale);
                for (int w = 0; w < 2 * scale; w++)
                {
                    int column = x + w;
                    int y = 0;
                    while (y < _height && !OnFace(column, y)) y++;
                    bool first = true;
                    for (; y < _height && OnFace(column, y); y++)
                    {
                        Put(column, y, first ? wood.Deep : w < scale ? wood.Highlight : wood.Shade);
                        first = false;
                    }
                }
            }

            /// <summary>A jagged crack down a face.</summary>
            public void Crack(ref DressingKit.Dice dice, Rgba32 colour)
            {
                int scale = _shape == WallShape.Flat ? 1 : 2;
                var (x, y) = SomeFace(ref dice);
                int steps = _shape == WallShape.Low ? 3 * scale : dice.Between(7 * scale, 13 * scale);
                for (int i = 0; i < steps; i++)
                {
                    if (OnFace(x, y)) Put(x, y, colour);
                    y++;
                    if (dice.Chance(45)) x += dice.Chance(50) ? 1 : -1;
                }
            }

            /// <summary>Short pale chisel marks across a face.</summary>
            public void Scratches(ref DressingKit.Dice dice, int count)
            {
                int len = _shape == WallShape.Flat ? 3 : 5;
                for (int s = 0; s < count; s++)
                {
                    var (x, y) = SomeFace(ref dice);
                    var lit = DressingKit.Scale(_pixels[y * _width + x], 122);
                    for (int i = 0; i < len; i++) if (OnFace(x + i, y - i / 2)) Put(x + i, y - i / 2, lit);
                }
            }

            /// <summary>Dark streaks of damp run down the faces from their top.</summary>
            public void Streaks(ref DressingKit.Dice dice, int count)
            {
                int width = _shape == WallShape.Flat ? 2 : 3;
                for (int s = 0; s < count; s++)
                {
                    int x = dice.Below(_width), length = dice.Between(_height / 4, _height * 2 / 3);
                    int y = 0;
                    while (y < _height && !OnFace(x, y)) y++; // the face's top edge in this column
                    for (int i = 0; i < length && y + i < _height; i++)
                        for (int w = 0; w < width; w++)
                            if (OnFace(x + w, y + i)) Put(x + w, y + i, DressingKit.Scale(_pixels[(y + i) * _width + x + w], i < length / 2 ? 62 : 76));
                }
            }

            /// <summary>Bright specks on the faces: glowstone's crust.</summary>
            public void Specks(ref DressingKit.Dice dice, int count, Rgba32 colour)
            {
                for (int s = 0; s < count; s++)
                {
                    var (x, y) = SomeFace(ref dice);
                    Put(x, y, colour);
                    if (_shape != WallShape.Flat) Put(x + 1, y, colour);
                }
            }

            /// <summary>Moss on the top and where the faces meet it: patches of a green, ragged.</summary>
            public void Moss(ref DressingKit.Dice dice, in Ramp moss, int patches)
            {
                int scale = _shape == WallShape.Flat ? 1 : 2;
                for (int p = 0; p < patches; p++)
                {
                    int cx = dice.Below(_width), cy = _shape == WallShape.Flat ? dice.Below(_height) : dice.Between(0, Math.Min(_height - 1, IsometricSprites.TileHeight + 6));
                    int r = dice.Between(1 * scale, 3 * scale);
                    for (int dy = -r; dy <= r; dy++)
                        for (int dx = -r * 2; dx <= r * 2; dx++)
                        {
                            if (dx * dx + 4 * dy * dy > 4 * r * r || !dice.Chance(70)) continue;
                            Put(cx + dx, cy + dy, dy < 0 ? moss.Highlight : dx > 0 ? moss.Shade : moss.Base);
                        }
                }
            }

            /// <summary>Vines hanging down the faces from the wall's top, a leaf now and then.</summary>
            public void Vines(ref DressingKit.Dice dice, in Ramp vine, int count)
            {
                if (_shape == WallShape.Low) return; // a stub is too low to hang from
                for (int v = 0; v < count; v++)
                {
                    int x = dice.Between(2, _width - 3), y = 0;
                    while (y < _height && !OnFace(x, y)) y++;
                    int length = dice.Between(_height / 4, _height * 3 / 4);
                    for (int i = 0; i < length && y + i < _height; i++)
                    {
                        if (!OnFace(x, y + i)) break;
                        Put(x, y + i, i % 3 == 0 ? vine.Shade : vine.Base);
                        if (_shape != WallShape.Flat) Put(x + 1, y + i, i % 3 == 0 ? vine.Shade : vine.Base);
                        if (i % 3 == 1) Put(x + (dice.Chance(50) ? (_shape == WallShape.Flat ? 1 : 2) : -1), y + i, vine.Highlight);
                        if (dice.Chance(20)) x += dice.Chance(50) ? 1 : -1;
                    }
                }
            }

            /// <summary>A glowing seam along a face, lit here and there.</summary>
            public void Seam(ref DressingKit.Dice dice, in Ramp glow)
            {
                int scale = _shape == WallShape.Flat ? 1 : 2;
                var (x, y) = SomeFace(ref dice);
                int steps = _shape == WallShape.Low ? 4 * scale : dice.Between(8 * scale, 14 * scale), dx = dice.Chance(50) ? 1 : -1;
                for (int i = 0; i < steps; i++)
                {
                    if (OnFace(x, y)) Put(x, y, dice.Chance(30) ? glow.Highlight : glow.Base);
                    x += dx;
                    if (dice.Chance(35)) y += dice.Chance(60) ? 1 : -1;
                }
            }

            /// <summary>A stone gone from a course: a dark hole in a face, lit on its lower lip.</summary>
            public void Hole(ref DressingKit.Dice dice, Rgba32 dark)
            {
                if (_shape == WallShape.Low) return;
                int scale = _shape == WallShape.Flat ? 1 : 2;
                var (x, y) = SomeFace(ref dice);
                int hh = 3 * scale, ww = 4 * scale;
                for (int dy = 0; dy < hh; dy++)
                    for (int dx = 0; dx < ww; dx++)
                        if (OnFace(x + dx, y + dy)) Put(x + dx, y + dy, dy == hh - 1 ? DressingKit.Scale(_pixels[(y + dy) * _width + x + dx], 115) : DressingKit.Scale(dark, 70));
            }

            /// <summary>Bricks worn a shade lighter or darker, here and there.</summary>
            public void Wear(ref DressingKit.Dice dice, int count)
            {
                int scale = _shape == WallShape.Flat ? 1 : 2;
                for (int s = 0; s < count; s++)
                {
                    var (x, y) = SomeFace(ref dice);
                    int percent = dice.Chance(50) ? 112 : 88;
                    for (int dy = 0; dy < scale; dy++)
                        for (int dx = 0; dx < 3 * scale; dx++)
                            if (OnFace(x + dx, y + dy)) Put(x + dx, y + dy, DressingKit.Scale(_pixels[(y + dy) * _width + x + dx], percent));
                }
            }
        }
    }
}
