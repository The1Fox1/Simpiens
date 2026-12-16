using System;
using System.Collections.Generic;
using Simpiens.Simulation.World;

namespace Simpiens.Presentation.Art
{
    /// <summary>A class of small things scattered on a ground (Epic PLACES plan 4, L.4): a value never reused, as its sprites' names hold it.</summary>
    public enum ScatterClass : byte
    {
        None = 0,
        Pebbles = 1,
        Stones = 2,
        OreChips = 3,
        Tufts = 4,
        Clover = 5,
        Flowers = 6,
        Puddles = 7,
        Slime = 8,
        Scraps = 9,
        Bones = 10,
        Ferns = 11,
        Sprigs = 12,
        Toadstools = 13,
        Leaves = 14,
        Crystals = 15,
        Straw = 16,
        Webs = 17,
        Masonry = 18,
        Slag = 19,
        Shavings = 20,
        Boulders = 21,
    }

    /// <summary>
    /// How a class of scatter looks on a ground (L.4): how many variants it has, whether it stands (sorted among the props by depth) or lies
    /// (under whoever walks over it), whether it sways in the wind (L.6) and whether it glows (a crystal's light, kept out of the contrast
    /// band and lit at night).
    /// </summary>
    public readonly struct ScatterLook
    {
        public ScatterLook(ScatterClass scatter, int variants, bool stands, bool sways = false, bool glows = false)
        {
            Class = scatter;
            Variants = variants;
            Stands = stands;
            Sways = sways;
            Glows = glows;
        }

        public ScatterClass Class { get; }
        public int Variants { get; }
        public bool Stands { get; }
        public bool Sways { get; }
        public bool Glows { get; }
    }

    /// <summary>
    /// The scatter's sprites (Epic PLACES plan 4, L.4; the living floor's third layer): for each ground kind its classes of small things
    /// (pebbles, tufts, puddles, bones, crystals), each in a few variants made by <see cref="DressingKit"/>'s generators from a seed. The
    /// colours are drawn from the ground's own look (<see cref="GroundSprites.LookOf"/>) in a soft ramp, so the scatter stays within a band
    /// of its ground and crawlers stay the brightest things on it. One sprite serves both view modes: scatter faces the screen. A
    /// generator: it reads the grounds' looks and no table or sheet.
    /// </summary>
    public static class ScatterSprites
    {
        /// <summary>A piece's tones each this many percent from its base: louder than its ground's; stone's louder still, so it reads as a solid thing.</summary>
        public const int Spread = 18, StoneSpread = 26;

        private static readonly List<PixelSprite> _all = new List<PixelSprite>();
        private static readonly Dictionary<string, PixelSprite> _byName = new Dictionary<string, PixelSprite>(StringComparer.Ordinal);

        /// <summary>Every scatter sprite, kind by kind, class by class, variant by variant.</summary>
        public static IReadOnlyList<PixelSprite> All => _all;

        /// <summary>The sprite of a kind's class's variant.</summary>
        public static PixelSprite Get(GroundKind kind, ScatterClass scatter, int variant) => _byName[Name(kind, scatter, variant)];

        /// <summary>A sprite by its name.</summary>
        public static PixelSprite Named(string name) => _byName[name];

        /// <summary>The name of a kind's class's variant: "Scatter_Rubble_Pebbles_2".</summary>
        public static string Name(GroundKind kind, ScatterClass scatter, int variant) => "Scatter_" + kind + "_" + scatter + "_" + variant;

        /// <summary>The name of a swaying variant's frame leaning <paramref name="lean"/> (-1 or 1; L.6): "Scatter_Garden_Tufts_2_SwayR".</summary>
        public static string SwayName(GroundKind kind, ScatterClass scatter, int variant, int lean) => Name(kind, scatter, variant) + (lean > 0 ? "_SwayR" : "_SwayL");

        /// <summary>
        /// A swaying variant's frames in the order they play (L.6): straight, leaning right, straight, leaning left; one sprite where it doesn't
        /// sway. Its tops bend a pixel, its roots hold.
        /// </summary>
        public static string[] FramesOf(GroundKind kind, in ScatterLook look, int variant)
        {
            string straight = Name(kind, look.Class, variant);
            return look.Sways ? new[] { straight, SwayName(kind, look.Class, variant, 1), straight, SwayName(kind, look.Class, variant, -1) } : new[] { straight };
        }

        /// <summary>Each ground kind's classes and how they look, the largest first (built once: the draw reads them every frame).</summary>
        public static IReadOnlyList<ScatterLook> LooksOf(GroundKind kind) => (int)kind < _looks.Length ? _looks[(int)kind] : Array.Empty<ScatterLook>();

        private static readonly ScatterLook[][] _looks = BuildLooks();

        private static ScatterLook[][] BuildLooks()
        {
            var looks = new ScatterLook[byte.MaxValue + 1][];
            for (int k = 0; k < looks.Length; k++) looks[k] = Looks((GroundKind)k);
            return looks;
        }

        private static ScatterLook[] Looks(GroundKind kind) => kind switch
        {
            GroundKind.Worked => new[] { new ScatterLook(ScatterClass.Straw, 4, stands: false), new ScatterLook(ScatterClass.Pebbles, 4, stands: false) },
            GroundKind.Garden => new[]
            {
                new ScatterLook(ScatterClass.Flowers, 4, stands: true, sways: true), new ScatterLook(ScatterClass.Tufts, 5, stands: true, sways: true),
                new ScatterLook(ScatterClass.Clover, 4, stands: false),
            },
            GroundKind.Rubble => new[]
            {
                new ScatterLook(ScatterClass.Boulders, 4, stands: true), new ScatterLook(ScatterClass.Stones, 4, stands: true), new ScatterLook(ScatterClass.OreChips, 4, stands: false),
                new ScatterLook(ScatterClass.Pebbles, 6, stands: false),
            },
            GroundKind.Damp => new[]
            {
                new ScatterLook(ScatterClass.Puddles, 4, stands: false), new ScatterLook(ScatterClass.Slime, 3, stands: false),
                new ScatterLook(ScatterClass.Bones, 3, stands: false), new ScatterLook(ScatterClass.Scraps, 3, stands: false),
            },
            GroundKind.Overgrown => new[]
            {
                new ScatterLook(ScatterClass.Ferns, 4, stands: true, sways: true), new ScatterLook(ScatterClass.Toadstools, 3, stands: true),
                new ScatterLook(ScatterClass.Sprigs, 4, stands: true, sways: true), new ScatterLook(ScatterClass.Leaves, 4, stands: false),
            },
            GroundKind.Crystal => new[] { new ScatterLook(ScatterClass.Crystals, 4, stands: true, glows: true), new ScatterLook(ScatterClass.Pebbles, 4, stands: false) },
            GroundKind.Dirt => new[] { new ScatterLook(ScatterClass.Tufts, 4, stands: true, sways: true), new ScatterLook(ScatterClass.Pebbles, 4, stands: false) },
            GroundKind.Ancient => new[]
            {
                new ScatterLook(ScatterClass.Masonry, 3, stands: true), new ScatterLook(ScatterClass.Webs, 3, stands: false),
                new ScatterLook(ScatterClass.Bones, 3, stands: false), new ScatterLook(ScatterClass.Pebbles, 3, stands: false),
            },
            _ => Array.Empty<ScatterLook>(),
        };

        /// <summary>The look of <paramref name="kind"/>'s class <paramref name="scatter"/>, or null where the kind has no such class.</summary>
        public static ScatterLook? LookOf(GroundKind kind, ScatterClass scatter)
        {
            foreach (var look in LooksOf(kind)) if (look.Class == scatter) return look;
            return null;
        }

        static ScatterSprites()
        {
            foreach (var kind in GroundSprites.Kinds)
                foreach (var look in LooksOf(kind))
                    for (int v = 0; v < look.Variants; v++)
                    {
                        var sprite = Make(kind, look.Class, v, 0);
                        _all.Add(sprite);
                        _byName.Add(sprite.Name, sprite);
                        if (!look.Sways) continue;
                        foreach (int lean in new[] { 1, -1 }) // its sway's frames (L.6)
                        {
                            var frame = Make(kind, look.Class, v, lean);
                            frame = new PixelSprite(SwayName(kind, look.Class, v, lean), frame.Width, frame.Height, frame.Pixels);
                            _all.Add(frame);
                            _byName.Add(frame.Name, frame);
                        }
                    }
        }

        /// <summary>Colours drawn from a ground's look, so a piece belongs to the ground it lies on.</summary>
        private static Ramp Of(Rgba32 colour) => DressingKit.SoftRamp(colour, Spread);

        private static PixelSprite Make(GroundKind kind, ScatterClass scatter, int variant, int lean)
        {
            var look = GroundSprites.LookOf(kind);
            string name = Name(kind, scatter, variant);
            uint seed = (uint)kind * 1009u + (uint)scatter * 131u + (uint)variant * 17u + 1u;
            var dice = new DressingKit.Dice(seed);
            var stone = DressingKit.SoftRamp(DressingKit.Scale(look.Base, 120), StoneSpread); // loose stone a little lighter than the ground it came from
            switch (scatter)
            {
                case ScatterClass.Pebbles: return DressingKit.Pebble(name, seed, dice.Between(3, 7), dice.Between(2, 5), stone);
                case ScatterClass.Stones: return DressingKit.Grounded(DressingKit.Heap(name, seed, dice.Between(12, 16), dice.Between(7, 10), dice.Between(4, 6), DressingKit.SoftRamp(DressingKit.Scale(look.Base, 115), StoneSpread)));
                case ScatterClass.Boulders: return DressingKit.Grounded(DressingKit.Pebble(name, seed, dice.Between(11, 15), dice.Between(8, 11), DressingKit.SoftRamp(DressingKit.Scale(look.Base, 112), StoneSpread)));
                case ScatterClass.OreChips: return DressingKit.Chips(name, seed, dice.Between(4, 6), dice.Between(3, 4), stone, new Rgba32(178, 114, 66));
                case ScatterClass.Slag: return DressingKit.Chips(name, seed, dice.Between(4, 6), dice.Between(3, 4), Of(new Rgba32(70, 64, 66)), new Rgba32(164, 100, 62));
                case ScatterClass.Tufts: return DressingKit.Tuft(name, seed, dice.Between(5, 7), dice.Between(6, 9), Of(kind == GroundKind.Dirt ? new Rgba32(118, 120, 70) : new Rgba32(92, 126, 62)), lean);
                case ScatterClass.Sprigs: return DressingKit.Tuft(name, seed, dice.Between(5, 7), dice.Between(6, 8), Of(new Rgba32(104, 130, 70)), lean);
                case ScatterClass.Clover: return DressingKit.Leaves(name, seed, dice.Between(5, 7), dice.Between(3, 4), dice.Between(2, 3), Of(new Rgba32(80, 118, 58)));
                case ScatterClass.Leaves: return DressingKit.Leaves(name, seed, dice.Between(5, 8), dice.Between(3, 5), dice.Between(2, 4), Of(new Rgba32(126, 100, 60)));
                case ScatterClass.Flowers:
                    var petals = variant % 2 == 0 ? new Rgba32(168, 150, 108) : new Rgba32(156, 116, 122); // muted, so they don't outshout what walks among them
                    return DressingKit.Flowers(name, seed, dice.Between(5, 7), dice.Between(6, 8), Of(new Rgba32(90, 124, 58)), Of(petals), lean);
                case ScatterClass.Ferns: return DressingKit.Fern(name, seed, dice.Between(7, 10), dice.Between(7, 9), Of(new Rgba32(72, 112, 56)), lean);
                case ScatterClass.Toadstools: return DressingKit.Toadstools(name, seed, dice.Between(5, 7), dice.Between(5, 6), dice.Between(1, 3), Of(new Rgba32(168, 160, 140)), Of(new Rgba32(146, 84, 66)));
                case ScatterClass.Puddles: return DressingKit.Puddle(name, seed, dice.Between(9, 14), dice.Between(4, 6), Of(DressingKit.Scale(look.Accent, 110)));
                case ScatterClass.Slime: return DressingKit.Puddle(name, seed, dice.Between(6, 9), dice.Between(3, 5), Of(new Rgba32(84, 106, 58)));
                case ScatterClass.Scraps: return DressingKit.Pebble(name, seed, dice.Between(3, 5), dice.Between(2, 3), Of(new Rgba32(118, 80, 56)));
                case ScatterClass.Bones: return DressingKit.Bone(name, seed, dice.Between(5, 8), dice.Between(3, 4), Of(new Rgba32(160, 154, 136)));
                case ScatterClass.Crystals: return DressingKit.Shards(name, seed, dice.Between(5, 8), dice.Between(7, 11), dice.Between(2, 3), SpriteKit.RampOf(look.Accent)); // they glow: the one loud thing
                case ScatterClass.Straw: return DressingKit.Strands(name, seed, dice.Between(6, 9), dice.Between(2, 4), dice.Between(3, 5), Of(new Rgba32(158, 136, 90)));
                case ScatterClass.Shavings: return DressingKit.Strands(name, seed, dice.Between(5, 8), dice.Between(2, 3), dice.Between(2, 4), Of(new Rgba32(150, 116, 76)));
                case ScatterClass.Webs: return DressingKit.Web(name, seed, dice.Between(10, 13), dice.Between(6, 8), new Rgba32(176, 176, 186, 120));
                case ScatterClass.Masonry: return DressingKit.Grounded(DressingKit.Blocks(name, seed, dice.Between(10, 14), dice.Between(6, 9), dice.Between(2, 3), DressingKit.SoftRamp(DressingKit.Scale(look.Base, 118), StoneSpread)));
                default: throw new ArgumentOutOfRangeException(nameof(scatter), scatter, "No look for that class.");
            }
        }
    }
}
