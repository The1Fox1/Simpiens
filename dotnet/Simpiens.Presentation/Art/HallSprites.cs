using System.Collections.Generic;

namespace Simpiens.Presentation.Art
{
    /// <summary>
    /// The tavern hall's own stations (Epic PLACES plan 2, V.1, D14): the kitchen, a stone hearth with an iron stewpot over its fire,
    /// and the brew barrel, a barrel in its cradle with a tap. Each is seen from the front and a little above, as the hearth and the
    /// furniture are, so one sprite serves both view modes; its foot on row 14 of 16 as a standing 16-pixel sprite's. The bar keeps
    /// the tavern's counter (<c>ProceduralSprites.BarSprite</c>, <c>IsometricSprites.Bar</c>). A generator: it reads no table and no
    /// sheet.
    /// </summary>
    public static class HallSprites
    {
        public const string Kitchen = "Prop_Kitchen", BrewBarrel = "Prop_BrewBarrel", TrainingDummy = "Prop_TrainingDummy";

        private static readonly List<PixelSprite> _all = new List<PixelSprite>(3);

        public static IReadOnlyList<PixelSprite> All => _all;

        private static readonly Dictionary<char, Rgba32> Palette = new Dictionary<char, Rgba32>
        {
            { '.', Rgba32.Clear },
            { '~', new Rgba32(14, 12, 22, 84) }, // soft contact shadow (ART-1)
            { 'O', new Rgba32(34, 28, 26) },    // warm dark outline
            { 'S', new Rgba32(84, 88, 98) },    // hearth stone
            { 's', new Rgba32(112, 118, 130) }, // its lit top
            { 'f', new Rgba32(234, 88, 12) },   // fire
            { 'F', new Rgba32(153, 27, 27) },   // fire, dark
            { 'Y', new Rgba32(250, 204, 21) },  // fire, white hot
            { 'i', new Rgba32(52, 54, 60) },    // the pot's iron
            { 'I', new Rgba32(92, 96, 106) },   // its lit side
            { 'e', new Rgba32(139, 90, 43) },   // stew
            { 'E', new Rgba32(186, 126, 64) },  // stew, lit
            { 'b', new Rgba32(124, 78, 40) },   // a stave
            { 'B', new Rgba32(160, 108, 58) },  // a stave, lit
            { 'k', new Rgba32(70, 72, 78) },    // a hoop
            { 'p', new Rgba32(176, 140, 70) },  // the brass tap
            { 'w', new Rgba32(96, 60, 30) },    // the cradle's wood
            { 'W', new Rgba32(128, 82, 42) },   // timber, lit
            { 't', new Rgba32(214, 186, 112) }, // straw, lit
            { 'T', new Rgba32(168, 138, 70) },  // straw, dark
            { 'r', new Rgba32(161, 98, 7) },    // rope
        };

        private static readonly string[] KitchenPattern =
        {
            "................",
            "................",
            "................",
            ".....OOOOOO.....",
            "....OEeEeEeO....",
            "....OiiiiiiO....",
            "....OIiiiiiO....",
            "..OOOOOOOOOOOO..",
            "..OsSsSsSsSsSO..",
            "..OSSSOOOOSSSO..",
            "..OSSOfYfFOSSO..",
            "..OSSOFfYfOSSO..",
            "..OSSSSSSSSSSO..",
            "..OSSSSSSSSSSO..",
            "..OOOOOOOOOOOO..",
            "..~~~~~~~~~~~~..",
        };

        private static readonly string[] BrewBarrelPattern =
        {
            "................",
            "................",
            ".....OOOOOO.....",
            "....ObBbBbBO....",
            "...OkkkkkkkkO...",
            "...ObBbBbBbBO...",
            "...ObBbBbBbBO...",
            "...ObBbBbBbBOO..",
            "...ObBbBbBbBpO..",
            "...ObBbBbBbBOO..",
            "...OkkkkkkkkO...",
            "....ObBbBbBO....",
            ".....OOOOOO.....",
            "...OwwO..OwwO...",
            "...OOOO..OOOO...",
            "...~~~~~~~~~~...",
        };

        private static readonly string[] TrainingDummyPattern =
        {
            "................",
            "......OOOO......",
            ".....OtTtTO.....",
            ".....OtTtTO.....",
            "......OrrO......",
            "..OOOOOWwOOOOO..",
            ".OWwwwwwwwwwwwO.",
            "..OOOOTtTtOOOO..",
            ".....OtTtTO.....",
            ".....OrrrrO.....",
            ".....OtTtTO.....",
            "......OwwO......",
            "....OOOWwOOO....",
            "....OwwWWwwO....",
            "....OOOOOOOO....",
            "....~~~~~~~~....",
        };

        static HallSprites()
        {
            Add(Kitchen, KitchenPattern);
            Add(BrewBarrel, BrewBarrelPattern);
            Add(TrainingDummy, TrainingDummyPattern);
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
