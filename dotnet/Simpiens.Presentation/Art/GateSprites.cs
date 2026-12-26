using System.Collections.Generic;

namespace Simpiens.Presentation.Art
{
    /// <summary>
    /// The descent gate (Epic 10 Part 3, K10.5c, Q13), a 32-pixel prop standing in the Old Stair's west wall: sealed, its iron
    /// doors riveted in brass with an ember seal between them; breached, a door hanging aside and stairs going down into the
    /// dark. Its base at fifteen sixteenths of its height, so it stands in isometric as a crawler does. A generator: it reads
    /// no table and no sheet.
    /// </summary>
    public static class GateSprites
    {
        public const int Size = 32;
        public const string Sealed = "Prop_Gate";
        public const string Open = "Prop_GateOpen";

        private static readonly List<PixelSprite> _all = new List<PixelSprite>(2);

        public static IReadOnlyList<PixelSprite> All => _all;

        private static readonly Dictionary<char, Rgba32> Palette = new Dictionary<char, Rgba32>
        {
            { '.', Rgba32.Clear },
            { '~', new Rgba32(12, 10, 20, 96) },     // grounded shadow (ART-1)
            { 'O', new Rgba32(28, 25, 34, 255) },    // stone outline
            { 'U', new Rgba32(152, 144, 134, 255) }, // lit carved stone
            { 'T', new Rgba32(112, 106, 100, 255) }, // weathered stone
            { 't', new Rgba32(74, 71, 76, 255) },    // shaded stone
            { 'm', new Rgba32(66, 94, 54, 255) },    // ancient moss tuft
            { 'I', new Rgba32(84, 88, 100, 255) },   // forged iron door
            { 'J', new Rgba32(114, 118, 132, 255) }, // lit iron bevel
            { 'i', new Rgba32(46, 48, 58, 255) },    // recessed door seam
            { 'Y', new Rgba32(204, 166, 82, 255) },  // brass rivets
            { 'E', new Rgba32(246, 128, 48, 255) },  // ember seal outer
            { 'F', new Rgba32(255, 224, 116, 255) }, // ember seal heart
            { 'k', new Rgba32(8, 8, 14, 255) },      // the dark beyond
        };

        private static readonly string[] SealedPattern =
        {
            "................................",
            "................................",
            "..........OOOOOOOOOOOO..........",
            "........OOUUUUUUUUUTTTUO........",
            ".......OUUTTmTTTTTTTtTTtO.......",
            "......OUTTOOOOOOOOOOOOTtUO......",
            ".....OUTTOiJJJJiiJJJJiOTtUO.....",
            ".....OUTOiJIIIIiiIIIIiOOTUO.....",
            "....OUTTOiJYIIIiiIIIYiOtTUO.....",
            "....OUTTOiJIIIIiiIIIIiOtTUO.....",
            "....OUtTOiJIIIIiiIIIIiOttUO.....",
            "....OTTTOiJIIIIiiIIIIiOtTTO.....",
            "....OTTTOiJYIIIiiIIIYiOtTTO.....",
            "....OTTtOiJIIIEiiEIIIiOttTO.....",
            "....OTTtOiJIIEFiiFEIIiOttTO.....",
            "....OTmtOiJIIIEiiEIIIiOttTO.....",
            "....OTmTOiJYIIIiiIIIYiOtTTO.....",
            "....OTTTOiJIIIIiiIIIIiOtTTO.....",
            "....OTTtOiJIIIIiiIIIIiOttTO.....",
            "....OTTtOiJIIIIiiIIIIiOttTO.....",
            "....OTTTOiJYIIIiiIIIYiOtTTO.....",
            "....OTTTOiJIIIIiiIIIIiOtTTO.....",
            "....OTTtOiJIIIIiiIIIIiOttTO.....",
            "....OTTtOiJIIIIiiIIIIiOttTO.....",
            "...OUTTTOiiiiiiiiiiiiiiOTtUO....",
            "..OUUUUUOOOOOOOOOOOOOOOTUUUO....",
            "..OTTTTTTTTTTTTTTTTTTTTTttTO....",
            "..OttttttttttttttttttttttttO....",
            "..OOOOOOOOOOOOOOOOOOOOOOOOOO....",
            ".~~~~~~~~~~~~~~~~~~~~~~~~~~~~...",
            "..~~~~~~~~~~~~~~~~~~~~~~~~~~....",
            "................................",
        };

        private static readonly string[] OpenPattern =
        {
            "................................",
            "................................",
            "..........OOOOOOOOOOOO..........",
            "........OOUUUUUUUUUTTTUO........",
            ".......OUUTTmTTTTTTTtTTtO.......",
            "......OUTTOOOOOOOOOOOOTtUO......",
            ".....OUTTOkkkkkkkkkkkkOTtUO.....",
            "...OOUTOkkkkkkkkkkkkkkkOTUO.....",
            "..OJOUTTkkkkkkkkkkkkkkkOtTUO....",
            "..OJIOTTkkkkkkkkkkkkkkkOtTUO....",
            "..OJYOTTkkkkkkkkkkkkkkkOttUO....",
            "..OJIOTTkkkkkkkkkkkkkkkOtTTO....",
            "..OJIOTTkkkkkkkkkkkkkkkOtTTO....",
            "..OJIOTtkkkkkkkkkkkkkkkOttTO....",
            "..OJYOTtkkkkkkkkkkkkkkkOttTO....",
            "..OJIOTtkkkkkkkkkkkkkkkOttTO....",
            "..OJIOTtkkkkkkkkkkkkkkkOtTTO....",
            "..OJIOTTkkkkkkkkkkkkkkkOtTTO....",
            "..OJYOTtkkkkkkkkkkkkkkkOttTO....",
            "..OJIOTtkkUUUUUUUUUUUkkOttTO....",
            "..OJIOTTkkkttttttttttkkOtTTO....",
            "..OJIOTTkkkkUUUUUUUUkkkOtTTO....",
            "..OJIOTtkkkkkttttttkkkkOttTO....",
            "..OOOOTtkkkkkkUUUUkkkkkOttTO....",
            "...OUTTTkkkkkkkttkkkkkkOTtUO....",
            "..OUUUUUOOOOOOOOOOOOOOOTUUUO....",
            "..OTTTTTTTTTTTTTTTTTTTTTttTO....",
            "..OttttttttttttttttttttttttO....",
            "..OOOOOOOOOOOOOOOOOOOOOOOOOO....",
            ".~~~~~~~~~~~~~~~~~~~~~~~~~~~~...",
            "..~~~~~~~~~~~~~~~~~~~~~~~~~~....",
            "................................",
        };

        static GateSprites()
        {
            _all.Add(Build(Sealed, SealedPattern));
            _all.Add(Build(Open, OpenPattern));
        }

        private static PixelSprite Build(string name, string[] pattern)
        {
            var pixels = new Rgba32[Size * Size];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++) pixels[y * Size + x] = Palette[pattern[y][x]];
            return new PixelSprite(name, Size, Size, pixels);
        }
    }
}
