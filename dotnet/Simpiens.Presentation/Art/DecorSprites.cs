using System.Collections.Generic;

namespace Simpiens.Presentation.Art
{
    /// <summary>
    /// Decor (Epic PLACES plan 4, E.1): a lantern, a torch, a banner, a rug, a potted plant and a trophy, each a sprite seen from the
    /// front and a little above as furniture is, so one sprite serves both view modes. What stands has its foot on row 14 of 16 as
    /// a standing 16-pixel sprite's; what hangs on a wall (the torch, the banner, the trophy) hangs higher. The rug is seen from
    /// above, its footprint's shape, and laid on the floor (E.2). A generator: it reads no table and no sheet.
    /// </summary>
    public static class DecorSprites
    {
        public const string Lantern = "Decor_Lantern", Torch = "Decor_Torch", Banner = "Decor_Banner", Rug = "Decor_Rug", IsoRug = "Decor_Iso_Rug", Plant = "Decor_Plant", Trophy = "Decor_Trophy";

        /// <summary>Native 2:1 isometric woven rug canvas (2×2 floor cells on 64×32 tiles, pixel-snapped with zero affine shear; ART-3).</summary>
        public const int IsoRugWidth = 128, IsoRugHeight = 64;

        private static readonly List<PixelSprite> _all = new List<PixelSprite>(7);

        public static IReadOnlyList<PixelSprite> All => _all;

        private static readonly Dictionary<char, Rgba32> Palette = new Dictionary<char, Rgba32>
        {
            { '.', Rgba32.Clear },
            { '~', new Rgba32(14, 12, 22, 84) }, // soft contact shadow (ART-1)
            { 'O', new Rgba32(44, 30, 22) },    // outline
            { 'I', new Rgba32(104, 98, 92) },   // iron
            { 'i', new Rgba32(70, 66, 62) },    // iron in shade
            { 'Y', new Rgba32(250, 190, 92) },  // a lit glass
            { 'W', new Rgba32(255, 242, 196) }, // a flame's heart
            { 'F', new Rgba32(236, 118, 40) },  // flame
            { 'T', new Rgba32(186, 140, 90) },  // lit wood
            { 't', new Rgba32(118, 78, 42) },   // wood in shade
            { 'C', new Rgba32(158, 42, 38) },   // a banner's cloth
            { 'c', new Rgba32(110, 28, 28) },   // its folds
            { 'G', new Rgba32(214, 170, 64) },  // gold thread
            { 'R', new Rgba32(140, 50, 42) },   // a rug's field
            { 'K', new Rgba32(222, 200, 150) }, // its border
            { 'B', new Rgba32(62, 84, 134) },   // its pattern
            { 'r', new Rgba32(96, 32, 28) },    // its edge
            { 'L', new Rgba32(46, 98, 44) },    // leaves in shade
            { 'l', new Rgba32(86, 148, 62) },   // lit leaves
            { 'P', new Rgba32(178, 94, 58) },   // a pot
            { 'p', new Rgba32(128, 64, 40) },   // the pot in shade
            { 'H', new Rgba32(228, 216, 182) }, // a mandible's chitin, bleached
            { 'h', new Rgba32(170, 156, 120) }, // its shade
        };

        private static readonly string[] LanternPattern =
        {
            "................",
            "................",
            "................",
            ".......OO.......",
            "......O..O......",
            ".......OO.......",
            ".....OOOOOO.....",
            "....OIIIIIIO....",
            "....OIYYYYiO....",
            "....OIYWWYiO....",
            "....OIYWWYiO....",
            "....OIYYYYiO....",
            "....OIIIIIiO....",
            ".....OOOOOO.....",
            "......OiiO......",
            ".....~~~~~~.....",
        };

        private static readonly string[] TorchPattern =
        {
            "................",
            "................",
            ".......F........",
            "......FYF.......",
            "......FWYF......",
            ".....FYWWF......",
            ".....FYWYF......",
            "......FYF.......",
            "......OIIO......",
            "......OiIO......",
            ".......OtO......",
            ".......OTO......",
            ".......OtO......",
            ".......OOO......",
            "................",
            "................",
        };

        private static readonly string[] BannerPattern =
        {
            "................",
            "..OOOOOOOOOOOO..",
            ".OIIIIIIIIIIIiO.",
            "..OOOOOOOOOOOO..",
            "...OCCCCCCCCcO..",
            "...OCCCCCCCCcO..",
            "...OCCGGGGCCcO..",
            "...OCGCCCCGCcO..",
            "...OCGCCCCGCcO..",
            "...OCCGGGGCCcO..",
            "...OCCCCCCCCcO..",
            "...OCCCCCCCCcO..",
            "...OCCCcOCCCcO..",
            "...OCcO..OCcO...",
            "...OOO....OOO...",
            "................",
        };

        /// <summary>A rug seen from above, its footprint's shape (2 x 1.4 units at 16 pixels a unit), laid on the floor through the view's floor transform.</summary>
        private static readonly string[] RugPattern =
        {
            "rrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrr",
            "rKKKKKKKKKKKKKKKKKKKKKKKKKKKKKKr",
            "rKRRRRRRRRRRRRRRRRRRRRRRRRRRRRKr",
            "rKRKKKKKKKKKKKKKKKKKKKKKKKKKKRKr",
            "rKRKRRRRRRRRRRRRRRRRRRRRRRRRKRKr",
            "rKRKRRRRRRRRRRRBBRRRRRRRRRRRKRKr",
            "rKRKRRRRRRRRRRBBBBRRRRRRRRRRKRKr",
            "rKRKRRRRRRRRRBBRRBBRRRRRRRRRKRKr",
            "rKRKRRRRBRRRBBRRRRBBRRRBRRRRKRKr",
            "rKRKRRRBBBRBBRRKKRRBBRBBBRRRKRKr",
            "rKRKRRBBRBBBRRKKKKRRBBBRBBRRKRKr",
            "rKRKRRBBRBBBRRKKKKRRBBBRBBRRKRKr",
            "rKRKRRRBBBRBBRRKKRRBBRBBBRRRKRKr",
            "rKRKRRRRBRRRBBRRRRBBRRRBRRRRKRKr",
            "rKRKRRRRRRRRRBBRRBBRRRRRRRRRKRKr",
            "rKRKRRRRRRRRRRBBBBRRRRRRRRRRKRKr",
            "rKRKRRRRRRRRRRRBBRRRRRRRRRRRKRKr",
            "rKRKRRRRRRRRRRRRRRRRRRRRRRRRKRKr",
            "rKRKKKKKKKKKKKKKKKKKKKKKKKKKKRKr",
            "rKRRRRRRRRRRRRRRRRRRRRRRRRRRRRKr",
            "rKKKKKKKKKKKKKKKKKKKKKKKKKKKKKKr",
            "rrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrr",
        };

        private static readonly string[] PlantPattern =
        {
            "................",
            "................",
            "......L.........",
            ".....LlL..L.....",
            "...L.LlL.LlL....",
            "..LlLLlLLLlL....",
            "..LlllLlLllL.L..",
            "...LLlllllLLLlL.",
            "....LLlllllLLL..",
            ".....LLLLLLLL...",
            ".....OOOOOOO....",
            "....OPPPPPPpO...",
            ".....OPPPPpO....",
            ".....OPPPPpO....",
            "......OOOOO.....",
            ".....~~~~~~~....",
        };

        private static readonly string[] TrophyPattern =
        {
            "................",
            "................",
            "..HO.......OH...",
            "..HHO.....OHH...",
            "...hHO...OHh....",
            "....hHOOOOHh....",
            ".....OTTTTO.....",
            "....OTTGGTtO....",
            "....OTTTTTtO....",
            "....OTGTTGtO....",
            "....OTTTTTtO....",
            ".....OTTTtO.....",
            "......OttO......",
            ".......OO.......",
            "................",
            "................",
        };

        static DecorSprites()
        {
            Add(Lantern, LanternPattern);
            Add(Torch, TorchPattern);
            Add(Banner, BannerPattern);
            Add(Rug, RugPattern);
            _all.Add(BuildIsoRug());
            Add(Plant, PlantPattern);
            Add(Trophy, TrophyPattern);
        }

        /// <summary>
        /// Native 2:1 isometric woven rug (ART-1): rendered directly on a 64×32 pixel-aligned isometric diamond so its border,
        /// fringe, and central medallion stay razor-crisp with zero affine skewing.
        /// </summary>
        private static PixelSprite BuildIsoRug()
        {
            const int w = IsoRugWidth, h = IsoRugHeight;
            var pixels = new Rgba32[w * h];
            var shadow = new Rgba32(14, 12, 22, 68);
            var edge = Palette['r'];
            var field = Palette['R'];
            var fieldLit = new Rgba32(158, 60, 50);
            var trim = Palette['K'];
            var trimShade = new Rgba32(182, 162, 120);
            var navy = Palette['B'];
            var gold = Palette['G'];
            float cx = w * 0.5f, cy = h * 0.5f;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    // Floor-axis coordinates (u, v) in [-1, 1] along the 2:1 diamond axes
                    float a = (x + 0.5f - cx) / (w * 0.5f);
                    float b = (y + 0.5f - cy) / (h * 0.5f);
                    float u = (a + b); // NW-SE axis (rug length: -0.92..0.92)
                    float v = (b - a); // NE-SW axis (rug width: -0.68..0.68)
                    float au = System.MathF.Abs(u), av = System.MathF.Abs(v);
                    if (au > 0.94f || av > 0.72f) continue;
                    // Soft 1-pixel ground shadow at bottom-right perimeter
                    if (au > 0.88f || av > 0.66f)
                    {
                        // Woven fringe tassels along the two ends (au > 0.88f)
                        if (au > 0.88f && av <= 0.64f && ((x + y) & 1) == 0) pixels[y * w + x] = trimShade;
                        else if (u > 0f || v > 0f) pixels[y * w + x] = shadow;
                        continue;
                    }
                    // Outer dark crimson hem, cream inner border, central navy/gold diamond medallion
                    float m = au * 1.15f + av * 1.55f;
                    Rgba32 c;
                    if (au > 0.81f || av > 0.59f) c = edge;
                    else if (au > 0.72f || av > 0.50f) c = (u + v) < 0f ? trim : trimShade;
                    else if (au > 0.66f || av > 0.44f) c = edge;
                    else if (m < 0.22f) c = gold;
                    else if (m < 0.44f) c = navy;
                    else if (m < 0.54f) c = trim;
                    else c = ((x + y) & 3) == 0 ? fieldLit : field;
                    pixels[y * w + x] = c;
                }
            }
            return new PixelSprite(IsoRug, w, h, pixels);
        }

        private static void Add(string name, string[] rows)
        {
            int width = rows[0].Length, height = rows.Length;
            var pixels = new Rgba32[width * height];
            for (int y = 0; y < height; y++)
            {
                if (rows[y].Length != width) throw new System.ArgumentException($"{name}'s row {y} is {rows[y].Length} wide, not {width}.");
                for (int x = 0; x < width; x++)
                    pixels[y * width + x] = Palette[rows[y][x]];
            }
            _all.Add(new PixelSprite(name, width, height, pixels));
        }
    }
}
