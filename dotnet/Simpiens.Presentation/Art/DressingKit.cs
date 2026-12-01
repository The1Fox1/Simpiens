using System;

namespace Simpiens.Presentation.Art
{
    /// <summary>
    /// The dressing's generators (Epic PLACES plan 4, L.S, the living floor's LF3): small pieces of ground cover made from a seed, a size
    /// and a ramp (<see cref="SpriteKit.RampOf"/>), so a class of scatter has as many variants as seeds without a pattern typed for each.
    /// Integer arithmetic throughout, as the sprite kit's, so the same inputs make the same bytes on any machine (pinned by name in the
    /// art pins). Dressing has no outline: its darkest tone rims its lower edge, so it stays quieter than what stands on it.
    /// </summary>
    public static class DressingKit
    {
        /// <summary>A deterministic stream of numbers from a seed (xorshift), for one sprite's choices.</summary>
        public struct Dice
        {
            private uint _state;

            public Dice(uint seed) => _state = Mix(seed) | 1u; // never zero

            /// <summary>The next 32 bits.</summary>
            public uint Next()
            {
                uint x = _state;
                x ^= x << 13;
                x ^= x >> 17;
                x ^= x << 5;
                _state = x;
                return x;
            }

            /// <summary>0 to <paramref name="count"/> - 1.</summary>
            public int Below(int count) => count <= 1 ? 0 : (int)(Next() % (uint)count);

            /// <summary><paramref name="min"/> to <paramref name="max"/>, both included.</summary>
            public int Between(int min, int max) => max <= min ? min : min + Below(max - min + 1);

            /// <summary>True <paramref name="percent"/> times in a hundred.</summary>
            public bool Chance(int percent) => Below(100) < percent;
        }

        /// <summary>A fixed hash of a cell and a salt (view only).</summary>
        public static uint Hash(int x, int y, uint salt)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263) ^ Mix(salt);
                h = (h ^ (h >> 13)) * 1274126177u;
                return h ^ (h >> 16);
            }
        }

        /// <summary>A fixed hash of a text (FNV-1a), to salt a map's dressing by its name.</summary>
        public static uint HashOf(string text)
        {
            unchecked
            {
                uint h = 2166136261u;
                if (text != null)
                    for (int i = 0; i < text.Length; i++) h = (h ^ text[i]) * 16777619u;
                return h;
            }
        }

        private static uint Mix(uint v)
        {
            unchecked
            {
                v ^= v >> 16;
                v *= 0x7FEB352Du;
                v ^= v >> 15;
                v *= 0x846CA68Bu;
                return v ^ (v >> 16);
            }
        }

        /// <summary>
        /// Value noise, 0 to 255, at cell (<paramref name="x"/>, <paramref name="y"/>): a lattice every <paramref name="scale"/> cells,
        /// each corner a hash of <paramref name="salt"/>, blended between corners in integers, so neighbouring cells differ by little and
        /// a field of it reads as patches.
        /// </summary>
        public static int Noise(int x, int y, int scale, uint salt)
        {
            if (scale < 1) throw new ArgumentOutOfRangeException(nameof(scale), scale, "Noise has a lattice of one cell or more.");
            int cx = FloorDiv(x, scale), cy = FloorDiv(y, scale);
            int fx = x - cx * scale, fy = y - cy * scale; // 0 .. scale - 1
            int a = (int)(Hash(cx, cy, salt) & 0xFF), b = (int)(Hash(cx + 1, cy, salt) & 0xFF);
            int c = (int)(Hash(cx, cy + 1, salt) & 0xFF), d = (int)(Hash(cx + 1, cy + 1, salt) & 0xFF);
            int top = a * (scale - fx) + b * fx, bottom = c * (scale - fx) + d * fx; // times scale
            return (top * (scale - fy) + bottom * fy) / (scale * scale);
        }

        private static int FloorDiv(int a, int b) => a >= 0 ? a / b : -((-a + b - 1) / b);

        /// <summary>
        /// Where pixel (<paramref name="x"/>, <paramref name="y"/>) of a floor tile <paramref name="width"/> by <paramref name="height"/> lies in its
        /// cell, by the world's axes, -0.5 to 0.5 each way: in isometric, +x runs down to the right and +y down to the left (the projection's
        /// screen right is x - y and its screen down x + y); in top-down, +y runs up the screen.
        /// </summary>
        public static void CellOffset(int x, int y, int width, int height, bool isometric, out float fx, out float fy)
        {
            float u = (2f * x + 1f - width) / width, v = (2f * y + 1f - height) / height; // -1 .. 1 across the sprite, v down the screen
            if (isometric)
            {
                fx = (u + v) * 0.5f;
                fy = (v - u) * 0.5f;
            }
            else
            {
                fx = u * 0.5f;
                fy = -v * 0.5f;
            }
        }

        /// <summary>How far a point at (<paramref name="fx"/>, <paramref name="fy"/>) in its cell lies in from the cell's <paramref name="side"/>, in parts of a cell.</summary>
        public static float Inward(FloorSide side, float fx, float fy) => side switch
        {
            FloorSide.East => 0.5f - fx,
            FloorSide.West => fx + 0.5f,
            FloorSide.North => 0.5f - fy,
            _ => fy + 0.5f,
        };

        /// <summary>
        /// A quiet ramp from <paramref name="baseColour"/>: each tone the colour scaled by a few percent (<paramref name="spread"/>) lighter or
        /// darker, keeping its hue and saturation, so a ground or a piece of dressing never outshouts what stands on it. Its deep tone is two
        /// spreads down. Where <see cref="SpriteKit.RampOf"/> is a prop's ramp, this is the floor's.
        /// </summary>
        public static Ramp SoftRamp(Rgba32 baseColour, int spread)
        {
            if (spread < 1 || spread > 40) throw new ArgumentOutOfRangeException(nameof(spread), spread, "A soft ramp spreads 1 to 40 percent.");
            return new Ramp(Scale(baseColour, 100 + spread), baseColour, Scale(baseColour, 100 - spread), Scale(baseColour, 100 - 2 * spread));
        }

        /// <summary><paramref name="colour"/> with each channel times <paramref name="percent"/>, held within 0–255.</summary>
        public static Rgba32 Scale(Rgba32 colour, int percent)
            => new Rgba32((byte)Math.Clamp(colour.R * percent / 100, 0, 255), (byte)Math.Clamp(colour.G * percent / 100, 0, 255), (byte)Math.Clamp(colour.B * percent / 100, 0, 255), colour.A);

        /// <summary>
        /// A pebble or a stone lying on the ground, <paramref name="width"/> by <paramref name="height"/>: an ellipse made irregular row
        /// by row, lit on its upper left, shaded toward its lower right, its lower edge rimmed in the ramp's deepest tone.
        /// </summary>
        public static PixelSprite Pebble(string name, uint seed, int width, int height, in Ramp ramp)
        {
            Check(width, height, 2);
            var dice = new Dice(seed);
            var inside = Ellipse(width, height, ref dice, ragged: Math.Max(1, width / 4));
            var pixels = ShadeBlob(inside, width, height, ramp, ref dice);
            return new PixelSprite(name, width, height, pixels);
        }

        /// <summary>
        /// A heap of stones, <paramref name="width"/> by <paramref name="height"/>: <paramref name="stones"/> pebbles of its ramp,
        /// larger behind and smaller in front, each shaded as a pebble is.
        /// </summary>
        public static PixelSprite Heap(string name, uint seed, int width, int height, int stones, in Ramp ramp)
        {
            Check(width, height, 3);
            var dice = new Dice(seed);
            var pixels = new Rgba32[width * height];
            for (int s = 0; s < stones; s++)
            {
                int w = Math.Max(2, width * dice.Between(35, 60) / 100), h = Math.Max(2, height * dice.Between(40, 65) / 100);
                int left = dice.Between(0, width - w), top = height - h - dice.Between(0, Math.Max(0, (height - h) * (stones - 1 - s) / Math.Max(1, stones - 1)));
                var stone = Ellipse(w, h, ref dice, ragged: 1);
                var shaded = ShadeBlob(stone, w, h, ramp, ref dice);
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                        if (shaded[y * w + x].A != 0) pixels[(top + y) * width + left + x] = shaded[y * w + x];
            }
            return new PixelSprite(name, width, height, pixels);
        }

        /// <summary>
        /// A tuft of blades standing on its bottom row, <paramref name="width"/> by <paramref name="height"/>: blades of different
        /// heights, each a pixel wide, deep at the root and lit at the tip. <paramref name="lean"/> (-1, 0 or 1) bends every blade's upper
        /// third a pixel to the side (never the canvas's lowest third), for the frames of its sway (L.6); the same seed gives the same blades in every lean.
        /// </summary>
        public static PixelSprite Tuft(string name, uint seed, int width, int height, in Ramp ramp, int lean = 0)
        {
            Check(width, height, 3);
            if (lean < -1 || lean > 1) throw new ArgumentOutOfRangeException(nameof(lean), lean, "A tuft leans by a pixel at most.");
            var dice = new Dice(seed);
            var pixels = new Rgba32[width * height];
            int blades = Math.Max(2, width * 2 / 3);
            for (int b = 0; b < blades; b++)
            {
                int root = 1 + (width - 2) * b / Math.Max(1, blades - 1) + dice.Between(-1, 1);
                int tall = dice.Between(height / 2, height - 1);
                int slant = dice.Between(-1, 1); // a blade's own slant over its height
                for (int up = 0; up < tall; up++)
                {
                    int y = height - 1 - up;
                    int x = root + slant * up / Math.Max(1, tall - 1) + (up >= Math.Max(tall * 2 / 3, height / 3) ? lean : 0); // its roots hold
                    if (x < 0 || x >= width) continue;
                    int tone = up < tall / 3 ? 3 : up >= tall - 1 ? 1 : 2;
                    if (up == 0) tone = 4;
                    pixels[y * width + x] = ramp[tone];
                }
            }
            return new PixelSprite(name, width, height, pixels);
        }

        /// <summary>
        /// Standing water, <paramref name="width"/> by <paramref name="height"/>: a flat ellipse, its rim a shade deeper than its body,
        /// a streak of light across its upper half; the body a little clear, so the ground shows through.
        /// </summary>
        public static PixelSprite Puddle(string name, uint seed, int width, int height, in Ramp ramp)
        {
            Check(width, height, 3);
            var dice = new Dice(seed);
            var inside = Ellipse(width, height, ref dice, ragged: Math.Max(1, width / 5));
            var pixels = new Rgba32[width * height];
            int streakY = height / 3, streakFrom = width / 4 + dice.Between(0, 1), streakTo = width / 2 + dice.Between(0, width / 4);
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    if (!inside[y * width + x]) continue;
                    bool rim = !At(inside, width, height, x - 1, y) || !At(inside, width, height, x + 1, y) || !At(inside, width, height, x, y - 1) || !At(inside, width, height, x, y + 1);
                    var tone = rim ? ramp.Shade : y == streakY && x >= streakFrom && x <= streakTo ? ramp.Highlight : ramp.Base;
                    pixels[y * width + x] = new Rgba32(tone.R, tone.G, tone.B, rim ? (byte)230 : (byte)190);
                }
            return new PixelSprite(name, width, height, pixels);
        }

        /// <summary>
        /// A cluster of crystal shards standing on its bottom row, <paramref name="width"/> by <paramref name="height"/>: each shard a
        /// narrow point, its left face lit and its right face shaded, its tip the ramp's highlight.
        /// </summary>
        public static PixelSprite Shards(string name, uint seed, int width, int height, int shards, in Ramp ramp)
        {
            Check(width, height, 3);
            var dice = new Dice(seed);
            var pixels = new Rgba32[width * height];
            for (int s = 0; s < shards; s++)
            {
                int half = dice.Between(1, Math.Max(1, width / 4));
                int centre = half + (width - 2 * half - 1) * (s * 2 + 1) / (shards * 2) + dice.Between(-1, 1);
                int tall = s == shards / 2 ? height : dice.Between(height / 2, height - 1);
                for (int up = 0; up < tall; up++)
                {
                    int y = height - 1 - up;
                    int reach = up >= tall - half - 1 ? Math.Max(0, tall - 1 - up) : half; // tapers to a point
                    for (int dx = -reach; dx <= reach; dx++)
                    {
                        int x = centre + dx;
                        if (x < 0 || x >= width) continue;
                        var tone = up >= tall - 1 ? ramp.Highlight : dx < 0 ? ramp.Highlight : dx == 0 ? ramp.Base : ramp.Shade;
                        if (up == 0 && dx > 0) tone = ramp.Deep;
                        pixels[y * width + x] = tone;
                    }
                }
            }
            return new PixelSprite(name, width, height, pixels);
        }

        /// <summary>Which pixels of a <paramref name="width"/> by <paramref name="height"/> canvas an irregular ellipse covers: its half-width wavers row by row by up to <paramref name="ragged"/>.</summary>
        private static bool[] Ellipse(int width, int height, ref Dice dice, int ragged)
        {
            var inside = new bool[width * height];
            int cx2 = width, cy2 = height; // the centre, doubled
            for (int y = 0; y < height; y++)
            {
                int dy = 2 * y + 1 - cy2; // doubled
                int waver = dice.Between(-ragged, 0);
                for (int x = 0; x < width; x++)
                {
                    int dx = 2 * x + 1 - cx2;
                    // (dx / width)^2 + (dy / height)^2 <= 1, in integers, with the row's half-width wavering by up to a pixel or two
                    long w = width + 2 * waver;
                    if (w <= 0) continue;
                    long lhs = (long)dx * dx * height * height + (long)dy * dy * w * w;
                    if (lhs <= w * w * height * height) inside[y * width + x] = true;
                }
            }
            return inside;
        }

        /// <summary>The blob's tones: its lower edge the deepest, the upper left lit, the lower right shaded, the rest its base, with a speck now and then.</summary>
        private static Rgba32[] ShadeBlob(bool[] inside, int width, int height, in Ramp ramp, ref Dice dice)
        {
            var pixels = new Rgba32[width * height];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    if (!inside[y * width + x]) continue;
                    Rgba32 tone;
                    if (!At(inside, width, height, x, y + 1)) tone = ramp.Deep; // its lower edge, on the ground
                    else if (!At(inside, width, height, x, y - 1) || !At(inside, width, height, x - 1, y)) tone = 2 * x < width ? ramp.Highlight : ramp.Base; // lit from the upper left
                    else if (2 * x >= width && 2 * y >= height) tone = ramp.Shade;
                    else tone = dice.Chance(12) ? ramp.Shade : ramp.Base;
                    pixels[y * width + x] = tone;
                }
            return pixels;
        }

        private static bool At(bool[] inside, int width, int height, int x, int y) => x >= 0 && y >= 0 && x < width && y < height && inside[y * width + x];

        private static void Check(int width, int height, int least)
        {
            if (width < least || height < least) throw new ArgumentException($"A piece of {width}x{height} is smaller than {least}x{least}.");
        }
    }
}
