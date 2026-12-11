using System;
using System.Collections.Generic;

namespace Simpiens.Presentation.Art
{
    /// <summary>
    /// Hand-drawn set pieces (Epic PLACES plan 4, L.7; the living floor's fifth layer): twelve landmarks in the Hearthlight palette,
    /// larger than scatter and grounded by a subtle contact shadow. A generator: it reads no table and no sheet.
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

        // 24x24: a stone rimmed well with two timber posts, crossbeam and shingle roof
        private static readonly string[] WellPattern =
        {
            "........................",
            "........OOOOOOOO........",
            "......OORRRRRRRRO.......",
            ".....ORRRRRRRRRRRO......",
            "....OOWWWWWWWWWWWOO.....",
            "....O.OW.......WO.O.....",
            "......OW..OOO..WO.......",
            "......OW..OHO..WO.......",
            "......Ow..OOO..wO.......",
            "......Ow...I...wO.......",
            "......Ow...I...wO.......",
            ".....OOW...I...WOO......",
            "....OLLLSSSSSSssSLO.....",
            "...OLSSPPPPPPPPssSLO....",
            "...OLSPpPPPPPPPPsSLO....",
            "...OOSSPPPPPPPPssSOO....",
            "....OSSSSSSSSSSSSsO.....",
            "....OLSssLSSSssLSSoO....".Replace('o', 's'),
            "....OSSSSsSSSSsSSsO.....",
            "....OsssSsSSssSsssO.....",
            ".....OsssssssssssO......",
            "......OOOOOOOOOOO.......",
            "......~~~~~~~~~~~.......",
            "........................",
        };

        // 24x24: a timber wheelbarrow loaded with soil and herbs, wheel forward left
        private static readonly string[] WheelbarrowPattern =
        {
            "........................",
            "........................",
            "........................",
            "........................",
            "........................",
            "........................",
            "........................",
            ".........OOOOOO.........",
            ".......OORRRRRROO.......",
            "......ORRMMRMMMRRO......",
            ".....OOHHHHHHHHHHWO.....",
            ".....OHWWWWWWWWWWwO.....",
            "....OHWWWWWWWWWWWwO.....",
            "....OWwwwwwwwwwwwWO.....",
            ".....OOOOOWWWWWOOOO.....",
            "...OOOO...OwwO..OHHO....",
            "..OIBBO...OwwO...OHO....",
            "..OBiBOOOOOOOOO..OwO....",
            "..OIBBO..OwwO....OwO....",
            "...OOOO...OO......OO....",
            "...~~~~...~~......~~....",
            "........................",
            "........................",
            "........................",
        };

        // 24x24: a riveted iron mine cart overflowing with iron ore, resting on short timber rails
        private static readonly string[] MineCartPattern =
        {
            "........................",
            "........................",
            "........................",
            "........................",
            "........................",
            "........................",
            "........OOOOOOO.........",
            "......OOSSEESSSO........",
            ".....OOSEESSSESSO.......",
            "....OOBBBBBBBBBBBO......",
            "....OBIIIIIIIIIIiO......",
            "....OIBIIIIBIIIIiO......",
            "....OIIIIIIIIIIIiO......",
            "....OIiBIIIIIBIiiO......",
            "....OIIIIIIIIiiiIO......",
            ".....OOOOOOOOOOOO.......",
            ".....OIIO....OIIO.......",
            ".....OBiO....OBiO.......",
            "....OOWWOOOOOOWWOO......",
            "...OHWWWWWWWWWWWWwO.....",
            "...OOOOOOOOOOOOOOOO.....",
            "....~~~~~~~~~~~~~~......",
            "........................",
            "........................",
        };

        // 24x24: fallen mine shoring beams and shattered planks wedged over rubble
        private static readonly string[] CollapsedTimberPattern =
        {
            "........................",
            "........................",
            "........................",
            "........................",
            "........................",
            "......OOO...............",
            ".....OHWO...............",
            ".....OWwO.......OOO.....",
            "......OWwO.....OHWO.....",
            ".......OWwO...OHWwO.....",
            "........OWwO.OHWwO......",
            "....OOO..OWwOHWwO.......",
            "...OHWWO..OWWWwO..OOO...",
            "..OHWWWwOOOHWWwO.OSSO...",
            "..OwwwwWWWWWwwOOOSssSO..",
            "...OOOOWWWWWwOSSssSSsO..",
            "....OSSsOWwWOSSssssssO..",
            "...OLSSsOOOOOLLSsSSSsO..",
            "...OsssSsOOOOSssssssO...",
            "....OOOOO....OOOOOOO....",
            "....~~~~~....~~~~~~~....",
            "........................",
            "........................",
            "........................",
        };

        // 24x24: a wide weathered stump ringed with moss and shelf fungi
        private static readonly string[] MossyStumpPattern =
        {
            "........................",
            "........................",
            "........................",
            "........................",
            "........................",
            "........................",
            ".......OOOOOOOOOO.......",
            ".....OOHHHHHHHHHwOO.....",
            "....OHHWWWWWWWWWWwwO....",
            "....OWWWwwWWWWwwWWwO....",
            "....OWwwwwwwwwwwwwWO....",
            "....OOMMgMMMMMMMMmO.....",
            "....OMggmWWWWWWWWwO.....",
            "....OMMmWWWWwwWWWwO.....",
            "....OWWWwwwwWWwwWWwO....",
            "...OOWWWMMmWWWWMMwwOO...",
            "..OHWWWmmgMWWWmggmwwWO..",
            "..OWwwwmMMWWWWmmMMwwwO..",
            "..OwwwwOOWWWwwOOwwwwO...",
            "...OOOO..OOOOO..OOOO....",
            "...~~~~..~~~~~..~~~~....",
            "........................",
            "........................",
            "........................",
        };

        // 24x24: a broken fluted stone column draped in creeping moss
        private static readonly string[] RuinPillarPattern =
        {
            "........................",
            "........................",
            "........OOOO............",
            ".......OLLSSOO..........",
            ".......OLSSSSsO.........",
            ".......OLSSssSO.........",
            ".......OOMMgSsO.........",
            ".......OMgmSSsO.........",
            ".......OLSSSSsO.........",
            ".......OLSssSsO.........",
            ".......OLSSsSSO.........",
            ".......OLsSSssO.........",
            ".......OMgSSSSO.........",
            ".......OMmSsSsO.........",
            "......OOLSSSSsOO........",
            ".....OLLSSSSSSssO.......",
            ".....OSSSSssSSSsO.......",
            "....OOssssssssssOO......",
            "...OLSSssOOOOOsssSO.....",
            "...OssssO.....OsssO.....",
            "....OOOO.......OOO......",
            "....~~~~.......~~~......",
            "........................",
            "........................",
        };

        // 24x24: an upright carved road stone with a weathered brass band and moss at its base
        private static readonly string[] WaystonePattern =
        {
            "........................",
            "........................",
            ".........OOOOOO.........",
            "........OLLSSSsO........",
            ".......OLSSSSssSO.......",
            ".......OLSSGGSSsO.......",
            ".......OLSGLLGSsO.......",
            ".......OLSSGGSSsO.......",
            ".......OLSSSSssSO.......",
            ".......OLSSsSSssO.......",
            ".......OLSSSSssSO.......",
            ".......OLSssSSssO.......",
            ".......OLSSSSssSO.......",
            ".......OLSSsSSssO.......",
            "......OOMgSSSssSOO......",
            ".....OLMMmSSSSsssSO.....",
            ".....OSSSSSSSSssssO.....",
            ".....OssssssSSssssO.....",
            "......OOOOOOOOOOOO......",
            "......~~~~~~~~~~~~......",
            "........................",
            "........................",
            "........................",
            "........................",
        };

        // 24x14: a flat iron drain grate recessed into stone framing (Lies flat as a floor mark)
        private static readonly string[] DrainGratePattern =
        {
            "........................",
            ".......OOOOOOOOOO.......",
            ".....OOLSSSSSSSSsOO.....",
            "....OLSSDDDDDDDDssSO....",
            "...OLSDDBiBiBiBiDDsSO...",
            "..OLSDDiBiDiDiBiBiDsSO..",
            "..OSSDDBiDiPiDiBiBDDsO..",
            "..OSSDDiBiDiPiBiBiDDsO..",
            "...OSSDDBiBiBiBiDDssO...",
            "....OSSsDDDDDDDDsssO....",
            ".....OOssssssssssOO.....",
            ".......OOOOOOOOOO.......",
            "........................",
            "........................",
        };

        // 24x24: a tall cluster of glowing crystal spires rising from dark rock
        private static readonly string[] CrystalSpirePattern =
        {
            "........................",
            "...........OO...........",
            "..........OKCO..........",
            "..........OKCO..........",
            ".........OKCCcO.........",
            ".........OKCCcO.........",
            "......OO.OKCCcO.OO......",
            ".....OKCOKCCCcOOKCO.....",
            ".....OKCOKCCCcOKCCcO....",
            "....OKCCcKCCCcOKCCcO....",
            "....OKCCcKCCCcOKCCcO....",
            "....OKCCcKCCCcOKCCcO....",
            "....OKCCcKCCCcOKCCcO....",
            "....OCCCcCCCCcOCCCcO....",
            "...OODCCcCCCCcOCCDDOO...",
            "..OLSSCCCCCCCCCCcssSLO..",
            "..OLSSSSSSSSSSSSsssSLO..",
            "...OSSssSSSSSSssssSSO...",
            "....OssssssssssssssO....",
            ".....OOOOOOOOOOOOOO.....",
            ".....~~~~~~~~~~~~~~.....",
            "........................",
            "........................",
            "........................",
        };

        // 24x24: stacked cut timber beams bound for the workshops
        private static readonly string[] TimberStackPattern =
        {
            "........................",
            "........................",
            "........................",
            "........................",
            "........................",
            "........................",
            "........................",
            ".......OOOOOOOOOO.......",
            "......OHHWWWWWWWWwO.....",
            ".....OHWWOHHHWWWWwO.....",
            ".....OwwWOHWWWWWWwO.....",
            "....OOHWWOOWWWWWWWwOO...",
            "...OHHWWWWOHHWWWWWWWwO..",
            "..OHWWHWWWOwwWWWWWWWwO..",
            "..OwwWWwwWOOHWWWWWWWwO..",
            "..OOHWWWWwOHHWWWWWWWwO..",
            "..OHWWWWwWOwwWWWWWWWwO..",
            "..OwwwwwWWOOWWWWWwwwWO..",
            "...OOOOOO..OOOOOOOOOO...",
            "...~~~~~~..~~~~~~~~~~...",
            "........................",
            "........................",
            "........................",
            "........................",
        };

        // 24x24: a timber weapon rack holding two iron blades and a halberd for the guildhall
        private static readonly string[] WeaponRackPattern =
        {
            "........................",
            "........................",
            "........................",
            "..........OBO...........",
            ".........OBBO...........",
            ".........OBiO...........",
            ".....OOOOOBiOOOOOO......",
            "....OHWWWWWWWWWWWwO.....",
            "....OWWOBOOWWOBOOWO.....",
            "....OW.OBiOW.OBiO.O.....",
            "....OW.OBiOW.OBiO.O.....",
            "....OW.OGiOW.OGiO.O.....",
            "....OW.OWOOW.OWOOWO.....",
            "....OW.OWOOW.OWOOWO.....",
            "....OW.OOOOW.OOOOwO.....",
            "...OOWWWWWWWWWWWWWOO....",
            "...OHWWWWWWWWWWWWwWO....",
            "...OwwOOOOOOOOOOOwwO....",
            "...OOO...........OOO....",
            "...~~~...........~~~....",
            "........................",
            "........................",
            "........................",
            "........................",
        };

        // 24x24: a toppled stone guardian statue resting broken on mossy rubble
        private static readonly string[] FallenStatuePattern =
        {
            "........................",
            "........................",
            "........................",
            "........................",
            "........................",
            "........................",
            "......OOOOO.............",
            ".....OLLSSsO............",
            "....OLSSGGSsOOOO........",
            "....OLSSssSSLLSSOO......",
            "....OOsssSSSSSSSsSO.....",
            ".....OLLSSSSSSSSssSO....",
            "....OLSSSSssSSSSssSSO...",
            "....OSSSSSSSSssSSSssSO..",
            "...OOMMgSSSSsSSssSSssO..",
            "..OLMMmSSsssssSSsssssO..",
            "..OSSssssssssssOOOOOO...",
            "...OOOOOOOOOOOO.........",
            "...~~~~~~~~~~~~.........",
            "........................",
            "........................",
            "........................",
            "........................",
            "........................",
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
