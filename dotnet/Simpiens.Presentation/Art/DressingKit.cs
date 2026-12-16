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

        /// <summary>The colour of a standing piece's contact shadow (<see cref="Grounded"/>): black at a third.</summary>
        public static readonly Rgba32 ContactShadow = new Rgba32(0, 0, 0, 84);

        /// <summary>
        /// <paramref name="sprite"/> on a canvas a row deeper, with a contact shadow under it: below each column's lowest pixel and a pixel to its
        /// right (the light is from the upper left), so a standing stone sits on the ground instead of hovering over it.
        /// </summary>
        public static PixelSprite Grounded(PixelSprite sprite)
        {
            int width = sprite.Width, height = sprite.Height + 1;
            var pixels = new Rgba32[width * height];
            Array.Copy(sprite.Pixels, pixels, sprite.Pixels.Length);
            for (int x = 0; x < width; x++)
            {
                int lowest = -1;
                for (int y = sprite.Height - 1; y >= 0 && lowest < 0; y--) if (sprite.Pixels[y * width + x].A != 0) lowest = y;
                if (lowest < 0) continue;
                foreach (int sx in new[] { x, x + 1 })
                    if (sx < width && pixels[(lowest + 1) * width + sx].A == 0) pixels[(lowest + 1) * width + sx] = ContactShadow;
            }
            return new PixelSprite(sprite.Name, width, height, pixels);
        }

        /// <summary>A pebble with a glint or two of <paramref name="glint"/> on its lit side: ore chips, slag with its embers.</summary>
        public static PixelSprite Chips(string name, uint seed, int width, int height, in Ramp ramp, Rgba32 glint)
        {
            var pebble = Pebble(name, seed, width, height, ramp);
            var pixels = (Rgba32[])pebble.Pixels.Clone();
            var dice = new Dice(seed ^ 0xC41Bu);
            int glints = dice.Between(1, 2), placed = 0;
            for (int tries = 0; tries < 40 && placed < glints; tries++)
            {
                int x = dice.Below(width), y = dice.Below(height);
                if (pixels[y * width + x].A == 0 || pixels[y * width + x] == ramp.Deep) continue;
                pixels[y * width + x] = glint;
                placed++;
            }
            return new PixelSprite(name, width, height, pixels);
        }

        /// <summary>A few small leaves lying, <paramref name="width"/> by <paramref name="height"/>: each a lit pixel, its body and a deep tip, at a turn of its own.</summary>
        public static PixelSprite Leaves(string name, uint seed, int width, int height, int leaves, in Ramp ramp)
        {
            Check(width, height, 3);
            var dice = new Dice(seed);
            var pixels = new Rgba32[width * height];
            for (int l = 0; l < leaves; l++)
            {
                int x = dice.Between(0, width - 3), y = dice.Between(0, height - 2);
                bool along = dice.Chance(50);
                // A leaf three pixels long, two across at its middle
                var body = along ? new[] { (0, 0, 1), (1, 0, 2), (2, 0, 2), (1, 1, 3), (2, 1, 4) } : new[] { (0, 1, 1), (1, 0, 2), (1, 1, 2), (2, 0, 3), (2, 1, 4) };
                foreach (var (dx, dy, tone) in body)
                {
                    int px = x + dx, py = y + dy;
                    if (px < width && py < height) pixels[py * width + px] = ramp[tone];
                }
            }
            return new PixelSprite(name, width, height, pixels);
        }

        /// <summary>
        /// A fern standing on its bottom row, <paramref name="width"/> by <paramref name="height"/>: fronds rising from one root, each a stem in
        /// the ramp's shade with leaflets either side in its base and a lit tip. <paramref name="lean"/> bends its upper third by a pixel, as a
        /// tuft's (its sway's frames).
        /// </summary>
        public static PixelSprite Fern(string name, uint seed, int width, int height, in Ramp ramp, int lean = 0)
        {
            Check(width, height, 5);
            if (lean < -1 || lean > 1) throw new ArgumentOutOfRangeException(nameof(lean), lean, "A fern leans by a pixel at most.");
            var dice = new Dice(seed);
            var pixels = new Rgba32[width * height];
            int root = width / 2, fronds = dice.Between(3, 5);
            for (int f = 0; f < fronds; f++)
            {
                int tipX = 1 + (width - 3) * f / Math.Max(1, fronds - 1) + dice.Between(0, 1), tipY = dice.Between(0, height / 3);
                int steps = height - 1 - tipY;
                for (int s = 0; s <= steps; s++)
                {
                    int y = height - 1 - s;
                    int x = root + (tipX - root) * s / Math.Max(1, steps) + (s >= Math.Max(steps * 2 / 3, height / 3) ? lean : 0);
                    if (x < 0 || x >= width) continue;
                    pixels[y * width + x] = s == steps ? ramp.Highlight : s == 0 ? ramp.Deep : ramp.Shade;
                    if (s > 1 && s < steps && s % 2 == 0) // a leaflet either side
                    {
                        if (x - 1 >= 0 && pixels[y * width + x - 1].A == 0) pixels[y * width + x - 1] = ramp.Base;
                        if (x + 1 < width && pixels[y * width + x + 1].A == 0) pixels[y * width + x + 1] = ramp.Base;
                    }
                }
            }
            return new PixelSprite(name, width, height, pixels);
        }

        /// <summary>A tuft with blossoms: <see cref="Tuft"/>'s blades, and a petal of <paramref name="petals"/> at the tips of some, lit on top.</summary>
        public static PixelSprite Flowers(string name, uint seed, int width, int height, in Ramp blades, in Ramp petals, int lean = 0)
        {
            var tuft = Tuft(name, seed, width, height, blades, lean);
            var pixels = (Rgba32[])tuft.Pixels.Clone();
            var dice = new Dice(seed ^ 0xF10Bu);
            int blossoms = dice.Between(1, 3), placed = 0;
            for (int x = 0; x < width && placed < blossoms; x++)
            {
                for (int y = 0; y < height; y++) // the top of each blade, from the left
                {
                    if (pixels[y * width + x].A == 0) continue;
                    if (dice.Chance(55))
                    {
                        pixels[y * width + x] = petals.Base;
                        if (y > 0) pixels[(y - 1) * width + x] = petals.Highlight;
                        if (x + 1 < width && pixels[y * width + x + 1].A == 0) pixels[y * width + x + 1] = petals.Shade;
                        placed++;
                    }
                    break;
                }
            }
            return new PixelSprite(name, width, height, pixels);
        }

        /// <summary>A cluster of toadstools standing on its bottom row: each a pale stem a pixel wide and a cap of <paramref name="cap"/>, lit on its upper left, a spot on top.</summary>
        public static PixelSprite Toadstools(string name, uint seed, int width, int height, int count, in Ramp stem, in Ramp cap)
        {
            Check(width, height, 4);
            var dice = new Dice(seed);
            var pixels = new Rgba32[width * height];
            for (int t = 0; t < count; t++)
            {
                int half = dice.Between(1, Math.Max(1, Math.Min(2, width / 3)));
                int x = dice.Between(half, width - 1 - half), tall = dice.Between(2, Math.Max(2, height - 2));
                for (int s = 0; s < tall - 1; s++) pixels[(height - 1 - s) * width + x] = s == 0 ? stem.Shade : stem.Base;
                int capY = height - tall;
                for (int dx = -half; dx <= half; dx++)
                {
                    pixels[capY * width + x + dx] = dx < 0 ? cap.Highlight : cap.Base;
                    if (capY + 1 < height) pixels[(capY + 1) * width + x + dx] = Math.Abs(dx) == half ? cap.Deep : cap.Shade;
                }
                if (half >= 1) pixels[capY * width + x] = stem.Highlight; // a spot
            }
            return new PixelSprite(name, width, height, pixels);
        }

        /// <summary>A bone lying, <paramref name="width"/> by <paramref name="height"/>: a shaft from end to end, a knob of two at each, lit along its top.</summary>
        public static PixelSprite Bone(string name, uint seed, int width, int height, in Ramp ramp)
        {
            Check(width, height, 3);
            var dice = new Dice(seed);
            var pixels = new Rgba32[width * height];
            int y0 = dice.Between(0, height - 3), slope = height >= 4 && dice.Chance(50) ? 1 : 0;
            for (int x = 1; x < width - 1; x++)
            {
                int y = y0 + 1 + slope * x / Math.Max(1, width - 1);
                if (y >= height) continue;
                pixels[y * width + x] = ramp.Base;
                if (y + 1 < height && dice.Chance(30)) pixels[(y + 1) * width + x] = ramp.Shade;
            }
            foreach (int end in new[] { 0, width - 1 })
            {
                int y = y0 + 1 + slope * end / Math.Max(1, width - 1);
                if (y - 1 >= 0) pixels[(y - 1) * width + end] = ramp.Highlight;
                if (y + 1 < height) pixels[(y + 1) * width + end] = ramp.Shade;
                if (y < height) pixels[y * width + end] = ramp.Base;
            }
            return new PixelSprite(name, width, height, pixels);
        }

        /// <summary>Strands lying, <paramref name="width"/> by <paramref name="height"/>: straw or shavings, each a short straight line along or across, lit at one end.</summary>
        public static PixelSprite Strands(string name, uint seed, int width, int height, int strands, in Ramp ramp)
        {
            Check(width, height, 2);
            var dice = new Dice(seed);
            var pixels = new Rgba32[width * height];
            for (int s = 0; s < strands; s++)
            {
                int length = dice.Between(Math.Max(2, width / 3), Math.Max(2, width - 2));
                int x = dice.Between(0, width - length), y = dice.Between(0, height - 1);
                int climb = dice.Between(-1, 1); // a pixel up or down over its length, or none
                for (int i = 0; i < length; i++)
                {
                    int py = Math.Clamp(y + climb * i / Math.Max(1, length - 1), 0, height - 1);
                    pixels[py * width + x + i] = i == 0 ? ramp.Highlight : i == length - 1 ? ramp.Shade : ramp.Base;
                }
            }
            return new PixelSprite(name, width, height, pixels);
        }

        /// <summary>
        /// A web lying in a corner, <paramref name="width"/> by <paramref name="height"/>: threads out from its upper left and two arcs across
        /// them, in <paramref name="colour"/> at its own alpha, so the ground shows through.
        /// </summary>
        public static PixelSprite Web(string name, uint seed, int width, int height, Rgba32 colour)
        {
            Check(width, height, 5);
            var dice = new Dice(seed);
            var pixels = new Rgba32[width * height];
            int threads = dice.Between(3, 5);
            for (int t = 0; t < threads; t++)
            {
                int ex = (width - 1) * (t + 1) / threads, ey = (height - 1) * (threads - t) / threads; // fanned from the corner
                int steps = Math.Max(ex, ey);
                for (int i = 0; i <= steps; i++) pixels[(ey * i / Math.Max(1, steps)) * width + ex * i / Math.Max(1, steps)] = colour;
            }
            foreach (int ring in new[] { width / 3, width * 2 / 3 })
            {
                for (int x = 0; x <= ring && x < width; x++)
                {
                    int y = (ring - x) * height / Math.Max(1, width); // a line across the threads, near enough an arc at this size
                    if (y >= 0 && y < height) pixels[y * width + x] = colour;
                }
            }
            return new PixelSprite(name, width, height, pixels);
        }

        /// <summary>Cut stones fallen in a heap: <paramref name="blocks"/> blocks, each a lit top, a front in its base and its right side in shade.</summary>
        public static PixelSprite Blocks(string name, uint seed, int width, int height, int blocks, in Ramp ramp)
        {
            Check(width, height, 4);
            var dice = new Dice(seed);
            var pixels = new Rgba32[width * height];
            for (int b = 0; b < blocks; b++)
            {
                int w = dice.Between(3, Math.Max(3, width / 2 + 1)), h = dice.Between(2, Math.Max(2, height / 2 + 1));
                int left = dice.Between(0, width - w), top = height - h - dice.Between(0, Math.Max(0, (height - h) * (blocks - 1 - b) / Math.Max(1, blocks - 1)));
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        var tone = y == 0 ? ramp.Highlight : x == w - 1 ? ramp.Shade : y == h - 1 ? ramp.Deep : ramp.Base;
                        pixels[(top + y) * width + left + x] = tone;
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
