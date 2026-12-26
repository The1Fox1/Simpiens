using System.Collections.Generic;

namespace Simpiens.Presentation.Art
{
    /// <summary>
    /// Furniture (Epic PLACES plan 1, F.5): a table, a stool, a chair and a bench, in warm wood, each a sprite seen from the front
    /// and a little above as the hearth and the cairn are, so one sprite serves both view modes; its foot on row 14 of 16 as a
    /// standing 16-pixel sprite's (the bench is two cells wide). Bunks keep their own sprites (their beds' bunks draw them). A
    /// generator: it reads no table and no sheet.
    /// </summary>
    public static class FurnitureSprites
    {
        public const string Table = "Furniture_Table", Stool = "Furniture_Stool", Chair = "Furniture_Chair", Bench = "Furniture_Bench";

        private static readonly List<PixelSprite> _all = new List<PixelSprite>(4);

        public static IReadOnlyList<PixelSprite> All => _all;

        private static readonly Dictionary<char, Rgba32> Palette = new Dictionary<char, Rgba32>
        {
            { '.', Rgba32.Clear },
            { '~', new Rgba32(14, 12, 22, 84) }, // soft contact shadow (ART-1)
            { 'O', new Rgba32(52, 34, 22) },     // warm umber outline
            { 'H', new Rgba32(204, 158, 106) },  // sunlit bevel
            { 'T', new Rgba32(178, 132, 84) },   // lit wood top
            { 'G', new Rgba32(152, 110, 68) },   // top grain
            { 't', new Rgba32(114, 74, 40) },    // shaded front lip
            { 'L', new Rgba32(92, 58, 30) },     // shaded legs
        };

        private static readonly string[] TablePattern =
        {
            "................",
            "................",
            "................",
            "................",
            "..OOOOOOOOOOOO..",
            ".OHHHHHHHHHHHTO.",
            ".OTGGTTTTGGTTtO.",
            ".OTTTTTTTTTTTtO.",
            ".OttttttttttttO.",
            "..OOOOOOOOOOOO..",
            "..OLO......OLO..",
            "..OLO......OLO..",
            "..OLO......OLO..",
            "..OLO......OLO..",
            ".~OOO~~~~~~OOO~.",
            "..~~~~~~~~~~~~..",
        };

        private static readonly string[] StoolPattern =
        {
            "................",
            "................",
            "................",
            "................",
            "................",
            "................",
            "................",
            "................",
            "....OOOOOOOO....",
            "...OHHHHHHTTO...",
            "...OttttttttO...",
            "....OOOOOOOO....",
            ".....OL..LO.....",
            ".....OL..LO.....",
            "....~OO~~OO~....",
            ".....~~~~~~.....",
        };

        private static readonly string[] ChairPattern =
        {
            "................",
            "................",
            "................",
            ".....OOOOOO.....",
            ".....OHGGTO.....",
            ".....OTTTtO.....",
            ".....OTGGtO.....",
            ".....OTTTtO.....",
            "....OOOOOOOO....",
            "...OHHHHHHTTO...",
            "...OttttttttO...",
            "....OOOOOOOO....",
            ".....OL..LO.....",
            ".....OL..LO.....",
            "....~OO~~OO~....",
            ".....~~~~~~.....",
        };

        private static readonly string[] BenchPattern =
        {
            "................................",
            "................................",
            "................................",
            "................................",
            "................................",
            "................................",
            "................................",
            "................................",
            "..OOOOOOOOOOOOOOOOOOOOOOOOOOOO..",
            ".OHHHHGGHHHHHHHHHHHHHHGGTTTTTTO.",
            ".OttttttttttttttttttttttttttttO.",
            "..OOOOOOOOOOOOOOOOOOOOOOOOOOOO..",
            "...OLO..................OLO.....",
            "...OLO..................OLO.....",
            "..~OOO~~~~~~~~~~~~~~~~~~OOO~....",
            "...~~~~~~~~~~~~~~~~~~~~~~~~.....",
        };

        static FurnitureSprites()
        {
            Add(Table, TablePattern);
            Add(Stool, StoolPattern);
            Add(Chair, ChairPattern);
            Add(Bench, BenchPattern);
        }

        private static void Add(string name, string[] rows)
        {
            int width = rows[0].Length, height = rows.Length;
            var pixels = new Rgba32[width * height];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    pixels[y * width + x] = Palette[rows[y][x]];
            _all.Add(new PixelSprite(name, width, height, pixels));
        }
    }
}
