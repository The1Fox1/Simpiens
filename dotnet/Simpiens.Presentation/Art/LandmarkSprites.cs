using System;
using System.Collections.Generic;

namespace Simpiens.Presentation.Art
{
    /// <summary>
    /// Hand-drawn set pieces (Epic PLACES plan 4, L.7; the living floor's fifth layer): twelve landmarks in the Hearthlight palette,
    /// standing within one cell's width so isometric and top-down depth sorting stay exact, and grounded by a subtle contact shadow.
    /// A generator: it reads no table and no sheet.
    /// </summary>
    public static class LandmarkSprites
    {
        public const string
            Well = "Landmark_Well",
            Wheelbarrow = "Landmark_Wheelbarrow",
            MineCart = "Landmark_MineCart",
            CollapsedTimber = "Landmark_CollapsedTimber",
            MossyStump = "Landmark_MossyStump",
            RuinPillar = "Landmark_RuinPillar",
            Waystone = "Landmark_Waystone",
            DrainGrate = "Landmark_DrainGrate",
            CrystalSpire = "Landmark_CrystalSpire",
            TimberStack = "Landmark_TimberStack",
            WeaponRack = "Landmark_WeaponRack",
            FallenStatue = "Landmark_FallenStatue";

        private static readonly List<PixelSprite> _all = new List<PixelSprite>(12);
        private static readonly Dictionary<string, PixelSprite> _byName = new Dictionary<string, PixelSprite>(12, StringComparer.Ordinal);

        /// <summary>Every landmark sprite, in kind order.</summary>
        public static IReadOnlyList<PixelSprite> All => _all;

        /// <summary>A landmark sprite by its name.</summary>
        public static PixelSprite Named(string name) => _byName[name];

        private static readonly Dictionary<char, Rgba32> Palette = new Dictionary<char, Rgba32>
        {
            { '.', Rgba32.Clear },
            { '~', new Rgba32(0, 0, 0, 84) },       // contact shadow
            { 'O', new Rgba32(42, 30, 24) },      // outline
            { 'S', new Rgba32(138, 134, 128) },   // stone mid
            { 's', new Rgba32(98, 95, 92) },      // stone shade
            { 'L', new Rgba32(174, 170, 162) },   // stone highlight
            { 'D', new Rgba32(56, 52, 54) },      // deep stone / pit
            { 'W', new Rgba32(158, 114, 70) },    // wood mid
            { 'w', new Rgba32(106, 72, 42) },     // wood shade
            { 'H', new Rgba32(192, 146, 94) },    // wood highlight
            { 'I', new Rgba32(114, 112, 118) },   // iron mid
            { 'i', new Rgba32(72, 70, 78) },      // iron shade
            { 'B', new Rgba32(158, 158, 166) },   // iron highlight
            { 'M', new Rgba32(76, 114, 56) },     // moss mid
            { 'm', new Rgba32(52, 82, 40) },      // moss shade
            { 'g', new Rgba32(106, 148, 72) },    // moss highlight
            { 'C', new Rgba32(92, 186, 206) },    // crystal mid
            { 'c', new Rgba32(56, 132, 158) },    // crystal shade
            { 'K', new Rgba32(166, 238, 248) },   // crystal highlight
            { 'P', new Rgba32(54, 86, 112) },     // deep water
            { 'p', new Rgba32(82, 126, 154) },    // water glint
            { 'E', new Rgba32(178, 116, 66) },    // ore / bronze glint
            { 'R', new Rgba32(128, 72, 50) },     // warm earth / thatch
            { 'G', new Rgba32(182, 146, 68) },    // weathered brass / rune
        };

        // 16x22: stone well with twin posts and shingle roof
        private static readonly string[] WellPattern =
        {
            "....OOOOOOOO....",
            "...ORRRRRRRRO...",
            "..ORRRRRRRRRRO..",
            ".OOWWWWWWWWWWOO.",
            ".O.OW......WO.O.",
            "...OW..OO..WO...",
            "...OW..IH..WO...",
            "...Ow..OO..wO...",
            "...Ow..I...wO...",
            "..OOW..I...WOO..",
            ".OLLSSSSSSssSLO.",
            ".OLSPPPPPPPpsSO.",
            ".OOSSPPPPPPssOO.",
            "..OSSSSSSSSSsO..",
            "..OLSSsLSSssLO..",
            "..OSSSSsSSSSsO..",
            "..OsssSsSSsssO..",
            "...OssssssssO...",
            "....OOOOOOOO....",
            "....~~~~~~~~....",
            "................",
            "................",
        };

        // 16x16: timber wheelbarrow loaded with soil and herbs
        private static readonly string[] WheelbarrowPattern =
        {
            "................",
            "................",
            "....OOOOOO......",
            "...ORMMRMMRO....",
            "..OOHHHHHHHWO...",
            "..OHWWWWWWWwO...",
            "..OWwwwwwwwWO...",
            "...OOOOWWWOOO...",
            ".OOO..OwO..HHO..",
            "OIBO..OwO...HO..",
            "OBiOOOOOOO..wO..",
            "OIBO..OwO...wO..",
            ".OOO...O.....O..",
            ".~~~...~.....~..",
            "................",
            "................",
        };

        // 16x16: riveted iron mine cart overflowing with ore on short rails
        private static readonly string[] MineCartPattern =
        {
            "................",
            "................",
            "....OOOOOO......",
            "...OOSEESSO.....",
            "..OOBBBBBBBBO...",
            "..OBIIIIIIIIiO..",
            "..OIBIIIBIIIiO..",
            "..OIIIIIIIIIiO..",
            "..OIiBIIIBIiiO..",
            "...OOOOOOOOOO...",
            "...OIO....OIO...",
            "..OOWOOOOOOWOO..",
            ".OHWWWWWWWWWWwO.",
            ".OOOOOOOOOOOOOO.",
            "..~~~~~~~~~~~~..",
            "................",
        };

        // 16x18: fallen shoring beams wedged over rubble
        private static readonly string[] CollapsedTimberPattern =
        {
            "................",
            "................",
            "...OO...........",
            "..OHWO......OO..",
            "...OWwO....OHWO.",
            "....OWwO..OHWwO.",
            "..OO.OWwOOHWwO..",
            ".OHWWOOWWWWwO...",
            ".OwwwWWWWwOOSSO.",
            "..OOOWWWwOSssSO.",
            "...OSsOWwOsssSO.",
            "..OLSsOOOLssssO.",
            "..OsssOOOSsssO..",
            "...OOO....OOO...",
            "...~~~....~~~...",
            "................",
            "................",
            "................",
        };

        // 16x16: weathered stump ringed with moss and shelf fungi
        private static readonly string[] MossyStumpPattern =
        {
            "................",
            "................",
            "....OOOOOOOO....",
            "...OHHHHHHHwO...",
            "..OHWWWWWWWWwO..",
            "..OWWwwWWwwWWwO.",
            "..OOMgMMMMMMmO..",
            "..OMgmWWWWWWwO..",
            "..OMmWWWwwWWwO..",
            "..OWWWwwWWwwWO..",
            ".OOWWMmWWWWMwOO.",
            "OHWmmgMWWWmggmWO",
            "OWwwmMWWWWmmMwwO",
            ".OwwwOOWWwwOOwO.",
            "..OOO..OOOO..O..",
            "..~~~..~~~~..~..",
        };

        // 16x24: tall broken fluted stone column draped in moss
        private static readonly string[] RuinPillarPattern =
        {
            "................",
            ".....OOO........",
            "....OLLSO.......",
            "....OLSSsO......",
            "....OLSsSO......",
            "....OOMgSO......",
            "....OMmSsO......",
            "....OLSSsO......",
            "....OLSsSO......",
            "....OLSSsO......",
            "....OLsSsO......",
            "....OMgSSO......",
            "....OMmSsO......",
            "....OLSSsO......",
            "....OLSsSO......",
            "...OOLSSsOO.....",
            "..OLLSSSSssO....",
            "..OSSssSSSsO....",
            "..OssssssSsO....",
            ".OLSsOOOOssSO...",
            ".OsssO..OsssO...",
            "..OOO....OOO....",
            "..~~~....~~~....",
            "................",
        };

        // 16x22: upright carved road stone with weathered brass band
        private static readonly string[] WaystonePattern =
        {
            "................",
            ".....OOOOOO.....",
            "....OLLSSssO....",
            "...OLSSSSssSO...",
            "...OLSSGGSSsO...",
            "...OLSGLLGSsO...",
            "...OLSSGGSSsO...",
            "...OLSSSSssSO...",
            "...OLSSsSSssO...",
            "...OLSSSSssSO...",
            "...OLSssSSssO...",
            "...OLSSSSssSO...",
            "...OLSSsSSssO...",
            "..OOMgSSSssSOO..",
            "..OMMmSSSSsssO..",
            "..OSSSSSSSsssO..",
            "..OsssssSSsssO..",
            "...OOOOOOOOOO...",
            "...~~~~~~~~~~...",
            "................",
            "................",
            "................",
        };

        // 22x12: flat iron drain grate recessed into stone (Lies flat as a floor mark)
        private static readonly string[] DrainGratePattern =
        {
            "......................",
            "......OOOOOOOOOO......",
            "....OOLSSSSSSSSsOO....",
            "...OLSDDDDDDDDDDsSO...",
            "..OLSDDBiBiBiBiDDsSO..",
            "..OSSDDBiDiPiDiBDDsO..",
            "..OSSDDiBiDiPiBiDDsO..",
            "...OSSDDBiBiBiBDDsO...",
            "....OSSsDDDDDDsssO....",
            ".....OOssssssssOO.....",
            ".......OOOOOOOO.......",
            "......................",
        };

        // 16x24: tall cluster of glowing crystal spires rising from dark rock
        private static readonly string[] CrystalSpirePattern =
        {
            "................",
            ".......OO.......",
            "......OKCO......",
            "......OKCO......",
            ".....OKCCcO.....",
            ".....OKCCcO.....",
            "...OOOKCCcOOO...",
            "..OKCOKCCcOKCO..",
            "..OKCOKCCcOKCcO.",
            "..OKCcKCCcOKCcO.",
            "..OKCcKCCcOKCcO.",
            "..OKCcKCCcOKCcO.",
            "..OKCcKCCcOKCcO.",
            "..OCCcCCCcOCCcO.",
            ".OODCcCCCcOCCDO.",
            ".OLSCCCCCCCCssO.",
            ".OLSSSSSSSSSSsO.",
            "..OSSssSSsssSO..",
            "...OssssssssO...",
            "....OOOOOOOO....",
            "....~~~~~~~~....",
            "................",
            "................",
            "................",
        };

        // 16x16: stacked cut timber beams
        private static readonly string[] TimberStackPattern =
        {
            "................",
            "................",
            "................",
            "....OOOOOOO.....",
            "...OHHWWWWwO....",
            "..OHWOHHWWWwO...",
            "..OwWOHWWWWwO...",
            ".OOHWOOWWWWWwO..",
            "OHHWWOHHWWWWWwO.",
            "OHWHWOwwWWWWWwO.",
            "OwWWwOOHWWWWwWO.",
            ".OOWwOHHWWWWwO..",
            "..OwwOwwWWWWwO..",
            "...OO.OOOOOOO...",
            "...~~.~~~~~~~...",
            "................",
        };

        // 16x20: timber weapon rack holding blades and a tall halberd
        private static readonly string[] WeaponRackPattern =
        {
            "................",
            ".......OBO......",
            "......OBBO......",
            "......OBiO......",
            "..OOOOOBiOOOO...",
            ".OHWWWWWWWWWWwO.",
            ".OWOBOOWOBOOWwO.",
            ".OWOBiOWOBiO.wO.",
            ".OWOBiOWOBiO.wO.",
            ".OWOGiOWOGiO.wO.",
            ".OWOWOOWOWOO.wO.",
            ".OWOWOOWOWOO.wO.",
            ".OWOOOOWOOOO.wO.",
            ".OOWWWWWWWWWWOO.",
            ".OHWWWWWWWWWWwO.",
            ".OwOOOOOOOOOOwO.",
            ".OO..........OO.",
            ".~~..........~~.",
            "................",
            "................",
        };

        // 16x16: toppled stone guardian statue on mossy rubble
        private static readonly string[] FallenStatuePattern =
        {
            "................",
            "................",
            "................",
            "..OOOO..........",
            ".OLLSSsO........",
            ".OLSGGSsOOO.....",
            ".OLSSsSSLLSOO...",
            ".OOssSSSSSSssO..",
            "..OLSSSSSSssSSO.",
            "..OSSSSssSSSssO.",
            ".OOMgSSsSSssSsO.",
            ".OMMmSssssSsssO.",
            ".OSSssssssssOO..",
            "..OOOOOOOOOO....",
            "..~~~~~~~~~~....",
            "................",
        };

        static LandmarkSprites()
        {
            Add(Well, WellPattern);
            Add(Wheelbarrow, WheelbarrowPattern);
            Add(MineCart, MineCartPattern);
            Add(CollapsedTimber, CollapsedTimberPattern);
            Add(MossyStump, MossyStumpPattern);
            Add(RuinPillar, RuinPillarPattern);
            Add(Waystone, WaystonePattern);
            Add(DrainGrate, DrainGratePattern);
            Add(CrystalSpire, CrystalSpirePattern);
            Add(TimberStack, TimberStackPattern);
            Add(WeaponRack, WeaponRackPattern);
            Add(FallenStatue, FallenStatuePattern);
        }

        private static void Add(string name, string[] rows)
        {
            int width = rows[0].Length, height = rows.Length;
            var pixels = new Rgba32[width * height];
            for (int y = 0; y < height; y++)
            {
                if (rows[y].Length != width) throw new ArgumentException($"{name}'s row {y} is {rows[y].Length} wide, not {width}.");
                for (int x = 0; x < width; x++)
                    pixels[y * width + x] = Palette[rows[y][x]];
            }
            var sprite = new PixelSprite(name, width, height, pixels);
            _all.Add(sprite);
            _byName.Add(name, sprite);
        }
    }
}
