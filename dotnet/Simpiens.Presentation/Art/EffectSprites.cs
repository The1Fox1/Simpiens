using System.Collections.Generic;

namespace Simpiens.Presentation.Art
{
    /// <summary>
    /// World-space combat and ambient effect sprites (Epic ATMOSPHERE, ATM-2): a curved melee slash arc, a tintable diamond
    /// spark/mote, and a soft dust/steam puff. Generated on the CPU; reads no table and no sheet.
    /// </summary>
    public static class EffectSprites
    {
        public const string SlashName = "Fx_Slash";
        public const string SparkName = "Fx_Spark";
        public const string DustName = "Fx_Dust";

        public static PixelSprite Slash { get; } = BuildSlash();
        public static PixelSprite Spark { get; } = BuildSpark();
        public static PixelSprite Dust { get; } = BuildDust();

        public static IReadOnlyList<PixelSprite> All { get; } = new[] { Slash, Spark, Dust };

        private static PixelSprite BuildSlash()
        {
            const int Size = 12;
            string[] pattern =
            {
                "............",
                "....www.....",
                "...aWWWww...",
                ".....aaWWw..",
                "........aWw.",
                "........aWw.",
                "........aWw.",
                ".....aaWWw..",
                "...aWWWww...",
                "....www.....",
                "............",
                "............",
            };
            var pixels = new Rgba32[Size * Size];
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    pixels[y * Size + x] = pattern[y][x] switch
                    {
                        'W' => new Rgba32(255, 250, 232, 245),
                        'w' => new Rgba32(236, 224, 198, 175),
                        'a' => new Rgba32(255, 196, 118, 130),
                        _ => Rgba32.Clear,
                    };
                }
            }
            return new PixelSprite(SlashName, Size, Size, pixels);
        }

        private static PixelSprite BuildSpark()
        {
            const int Size = 4;
            string[] pattern =
            {
                ".s..",
                "sWS.",
                ".s..",
                "....",
            };
            var pixels = new Rgba32[Size * Size];
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    pixels[y * Size + x] = pattern[y][x] switch
                    {
                        'W' => new Rgba32(255, 255, 255, 255),
                        'S' => new Rgba32(255, 255, 255, 210),
                        's' => new Rgba32(255, 255, 255, 125),
                        _ => Rgba32.Clear,
                    };
                }
            }
            return new PixelSprite(SparkName, Size, Size, pixels);
        }

        private static PixelSprite BuildDust()
        {
            const int Size = 6;
            string[] pattern =
            {
                ".oooo.",
                "ommmmo",
                "omMMmo",
                "omMMmo",
                "ommmmo",
                ".oooo.",
            };
            var pixels = new Rgba32[Size * Size];
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    pixels[y * Size + x] = pattern[y][x] switch
                    {
                        'M' => new Rgba32(255, 255, 255, 215),
                        'm' => new Rgba32(255, 255, 255, 145),
                        'o' => new Rgba32(255, 255, 255, 70),
                        _ => Rgba32.Clear,
                    };
                }
            }
            return new PixelSprite(DustName, Size, Size, pixels);
        }
    }
}
