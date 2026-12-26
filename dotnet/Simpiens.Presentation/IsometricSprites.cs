using System;
using System.Collections.Generic;
using Simpiens.Presentation.Art;

namespace Simpiens.Presentation
{
    /// <summary>
    /// Generated isometric placeholders (M3 design D5), for 2:1 tiles of <see cref="TileWidth"/> by <see cref="TileHeight"/>
    /// art pixels: floor and rock diamonds, wall blocks full and low, a bunk, and the ring and shadow that lie on the
    /// floor. Every pixel is decided at its centre against the projection's exact diamond, so floor tiles meet with no gap
    /// and no overlap. Crawlers, the hearth and resource nodes stand as their 16x16 top-down sprites. Colours are top-down's.
    /// They follow the 16x16 sprites in the world sheet (<see cref="Art.SpriteSheets.World"/>).
    /// </summary>
    public static class IsometricSprites
    {
        // Epic ART Plan 3 (ART-3, D3): Tactics Ogre 64x32 isometric pixel budget
        public const int TileWidth = 64;
        public const int TileHeight = 32;
        /// <summary>A full wall's height in art pixels (64x68 total): clean Tactics Ogre architectural framing over 32x48 crawlers.</summary>
        public const int WallRise = 36;
        /// <summary>A cut-away wall's stub (64x42 total; M3 design D7).</summary>
        public const int LowWallRise = 10;
        public const int BunkWidth = 48, BunkHeight = 24, BunkRise = 10;
        /// <summary>The trade stall's counter (graphics V5): a block a tile and a half across, with a striped cloth on top.</summary>
        public const int StallWidth = 96, StallHeight = 48, StallRise = 16;
        /// <summary>The workshop row's stations (Epic 10 Part 2, W1.6a): the forge's hearth, the still's copper, a plot's roped square.</summary>
        public const int ForgeWidth = 64, ForgeHeight = 32, ForgeRise = 20;
        public const int StillWidth = 48, StillHeight = 24, StillRise = 32;
        public const int PlotWidth = 64, PlotHeight = 32;
        /// <summary>The drill yard (Epic 11, S3.4): a post standing on a sanded footprint.</summary>
        public const int DrillYardWidth = 48, DrillYardHeight = 24, DrillYardRise = 36;
        /// <summary>The tavern (Epic LIFE-1 plan 2, T.3): its counter standing on a planked footprint.</summary>
        public const int BarWidth = 64, BarHeight = 32, BarRise = 20;

        private static readonly List<PixelSprite> _all = new List<PixelSprite>(8);

        public static IReadOnlyList<PixelSprite> All => _all;

        public static PixelSprite Floor { get; }
        public static PixelSprite Rock { get; }
        public static PixelSprite Wall { get; }
        public static PixelSprite LowWall { get; }
        public static PixelSprite Bunk { get; }
        /// <summary>A gold ellipse on the floor around the selected crawler's feet.</summary>
        public static PixelSprite SelectionRing { get; }
        /// <summary>A soft dark ellipse under a standing crawler.</summary>
        public static PixelSprite Shadow { get; }
        public static PixelSprite Stall { get; }
        public static PixelSprite Forge { get; }
        public static PixelSprite Still { get; }
        public static PixelSprite StationPlot { get; }
        public static PixelSprite DrillYard { get; }
        public static PixelSprite Bar { get; }

        // Hearthlight & Deep Stone palette (Epic ART Plan 1, ART-1): quiet bedrock, warm weathered stone walls, rich oak/linen props
        private static readonly Rgba32 Flagstone = new Rgba32(232, 232, 232), Speckle = new Rgba32(212, 212, 212), Joint = new Rgba32(190, 190, 190);
        private static readonly Rgba32 RockBase = new Rgba32(22, 21, 28), RockDark = new Rgba32(16, 15, 21), RockLight = new Rgba32(29, 28, 37);
        private static readonly Rgba32 Mortar = new Rgba32(38, 37, 46), BaseEdge = new Rgba32(28, 27, 35);
        private static readonly Rgba32 StoneCap = new Rgba32(102, 98, 95), StoneCapGrain = new Rgba32(92, 88, 86), StoneCapLip = new Rgba32(118, 113, 108);
        private static readonly Rgba32 LowCap = new Rgba32(72, 70, 76), LowCapGrain = new Rgba32(64, 62, 68), LowCapLip = new Rgba32(84, 81, 86);
        private static readonly Rgba32 BrickLit = new Rgba32(96, 92, 89), BrickLitAlt = new Rgba32(88, 84, 82), BrickLitHi = new Rgba32(106, 101, 97);
        private static readonly Rgba32 BrickShade = new Rgba32(65, 64, 74), BrickShadeAlt = new Rgba32(58, 57, 67);
        private static readonly Rgba32 WoodLit = new Rgba32(138, 92, 50), Wood = new Rgba32(118, 76, 40), WoodShadow = new Rgba32(84, 52, 26), WoodDeep = new Rgba32(50, 32, 18);
        private static readonly Rgba32 Pillow = new Rgba32(228, 220, 202), PillowShade = new Rgba32(196, 186, 166);
        private static readonly Rgba32 BlanketLit = new Rgba32(96, 118, 154), Blanket = new Rgba32(76, 96, 130), BlanketFold = new Rgba32(58, 74, 104);
        private static readonly Rgba32 Gold = new Rgba32(250, 204, 21);
        private static readonly Rgba32 ContactCore = new Rgba32(12, 10, 20, 108), ContactRim = new Rgba32(12, 10, 20, 48);

        static IsometricSprites()
        {
            Floor = Add("Iso_Floor", FloorPixels(), TileWidth, TileHeight);
            Rock = Add("Iso_Rock", RockPixels(), TileWidth, TileHeight);
            Wall = Add("Iso_Wall", WallPixels(WallRise), TileWidth, TileHeight + WallRise);
            LowWall = Add("Iso_Wall_Low", WallPixels(LowWallRise), TileWidth, TileHeight + LowWallRise);
            Bunk = Add("Iso_Bunk", BunkPixels(), BunkWidth, BunkHeight + BunkRise);
            SelectionRing = Add("Iso_Selection_Ring", EllipsePixels(44, 24, 22f, 12f, ring: true, Gold), 44, 24);
            Shadow = Add("Iso_Shadow", SoftShadowPixels(24, 12), 24, 12);
            Stall = Add("Iso_Stall", StallPixels(), StallWidth, StallHeight + StallRise);
            Forge = Add("Iso_Forge", ForgePixels(), ForgeWidth, ForgeHeight + ForgeRise);
            Still = Add("Iso_Still", StillPixels(), StillWidth, StillHeight + StillRise);
            StationPlot = Add("Iso_StationPlot", PlotPixels(), PlotWidth, PlotHeight);
            DrillYard = Add("Iso_DrillYard", DrillYardPixels(), DrillYardWidth, DrillYardHeight + DrillYardRise); // Epic 11, S3.4
            Bar = Add("Iso_Bar", BarPixels(), BarWidth, BarHeight + BarRise); // the tavern's counter (Epic LIFE-1 plan 2, T.3), the bar since Epic PLACES plan 2's V.1
        }

        /// <summary>The pivot of a block <paramref name="rise"/> pixels tall on a <paramref name="height"/>-pixel footprint: its footprint's centre.</summary>
        public static float BlockPivotY(int height, int rise) => (rise + height * 0.5f) / (height + rise);

        private static PixelSprite Add(string name, Rgba32[] pixels, int width, int height)
        {
            var sprite = new PixelSprite(name, width, height, pixels);
            _all.Add(sprite);
            return sprite;
        }

        /// <summary>True when the pixel's centre lies inside the 2:1 diamond of <paramref name="width"/> by <paramref name="height"/> centred at <paramref name="cx"/>, <paramref name="cy"/>.</summary>
        internal static bool InDiamond(int x, int y, float cx, float cy, int width, int height)
            => MathF.Abs(x + 0.5f - cx) / (width * 0.5f) + MathF.Abs(y + 0.5f - cy) / (height * 0.5f) < 1f;

        /// <summary>A fixed per-pixel hash (view only), for speckles.</summary>
        internal static uint Hash(int x, int y, uint salt)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263) ^ salt;
                h = (h ^ (h >> 13)) * 1274126177u;
                return h ^ (h >> 16);
            }
        }

        /// <summary>Flagstone, tinted per sector when drawn; a joint along its two upper edges, so each seam is one pixel.</summary>
        private static Rgba32[] FloorPixels()
        {
            var pixels = new Rgba32[TileWidth * TileHeight];
            for (int y = 0; y < TileHeight; y++)
            {
                for (int x = 0; x < TileWidth; x++)
                {
                    if (!InDiamond(x, y, TileWidth * 0.5f, TileHeight * 0.5f, TileWidth, TileHeight)) continue;
                    bool upperEdge = y < TileHeight / 2 && !InDiamond(x, y - 1, TileWidth * 0.5f, TileHeight * 0.5f, TileWidth, TileHeight);
                    pixels[y * TileWidth + x] = upperEdge ? Joint : Hash(x, y, 0xF1u) % 11 == 0 ? Speckle : Flagstone;
                }
            }
            return pixels;
        }

        private static Rgba32[] RockPixels()
        {
            var pixels = new Rgba32[TileWidth * TileHeight];
            for (int y = 0; y < TileHeight; y++)
            {
                for (int x = 0; x < TileWidth; x++)
                {
                    if (!InDiamond(x, y, TileWidth * 0.5f, TileHeight * 0.5f, TileWidth, TileHeight)) continue;
                    uint h = Hash(x, y, 0x2Bu) % 17;
                    pixels[y * TileWidth + x] = h == 0 ? RockDark : h == 1 ? RockLight : RockBase;
                }
            }
            return pixels;
        }

        /// <summary>
        /// A weathered Hearthlight stone wall over one cell, <paramref name="rise"/> pixels tall (Epic ART Plan 1, ART-1):
        /// seamless cap and masonry courses with no per-tile Lego perimeter box, warm lit left face, cool shaded right face,
        /// subtle bevel lip along the front crest, darkened cap on cutaway stubs, and a grounded base shadow edge.
        /// </summary>
        private static Rgba32[] WallPixels(int rise)
        {
            int width = TileWidth, height = TileHeight + rise;
            bool isLow = rise <= LowWallRise;
            var pixels = new Rgba32[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    if (!InBlock(x, y, width, TileHeight, rise)) continue;
                    bool bottom = !InBlock(x, y + 1, width, TileHeight, rise);
                    bool topFace = InDiamond(x, y, width * 0.5f, TileHeight * 0.5f, width, TileHeight);
                    Rgba32 colour;
                    if (topFace)
                    {
                        // Front lip where the cap meets the vertical faces gets a crisp 1px bevel highlight; no tile-edge black box
                        bool frontLip = y >= TileHeight / 2 - 1 && !InDiamond(x, y + 1, width * 0.5f, TileHeight * 0.5f, width, TileHeight);
                        uint grain = Hash(x, y, isLow ? 0x91u : 0x53u) % 7;
                        if (isLow)
                            colour = frontLip ? (x < width / 2 ? LowCapLip : LowCap) : grain == 0 ? LowCapGrain : LowCap;
                        else
                            colour = frontLip ? (x < width / 2 ? StoneCapLip : StoneCap) : grain == 0 ? StoneCapGrain : grain == 1 && x < width / 2 ? StoneCapLip : StoneCap;
                    }
                    else if (bottom)
                    {
                        colour = BaseEdge;
                    }
                    else
                    {
                        // Staggered Tactics Ogre masonry courses (9px tall, 16px wide on 64x68 block); seamless across tile seams
                        float dx = MathF.Abs(x + 0.5f - width * 0.5f) / (width * 0.5f);
                        float topEdge = TileHeight * 0.5f + TileHeight * 0.5f * (1f - dx);
                        int down = Math.Max(0, (int)(y + 0.5f - topEdge));
                        int course = down / 9;
                        int along = (x < width / 2 ? x : x - width / 2) + (course & 1) * 8;
                        int brickId = along / 16;
                        bool horizJoint = down % 9 == 8;
                        bool vertJoint = (along % 16 == 0) && x > 0 && x < width - 1 && !(x == width / 2 - 1 || x == width / 2);
                        if (horizJoint || vertJoint)
                        {
                            colour = Mortar;
                        }
                        else if (x < width / 2)
                        {
                            uint h = Hash(brickId + 3, course + 11, 0xA1u) % 5;
                            colour = down % 9 == 0 && h == 0 ? BrickLitHi : h == 1 ? BrickLitAlt : BrickLit;
                        }
                        else
                        {
                            uint h = Hash(brickId + 17, course + 5, 0xB2u) % 4;
                            colour = h == 0 ? BrickShadeAlt : BrickShade;
                        }
                    }
                    pixels[y * width + x] = colour;
                }
            }
            return pixels;
        }

        /// <summary>Inside the block: the cell's diamond swept from <paramref name="rise"/> pixels up down to the floor.</summary>
        internal static bool InBlock(int x, int y, int width, int footprintHeight, int rise)
        {
            if (x < 0 || x >= width || y < 0 || y >= footprintHeight + rise) return false;
            float dx = MathF.Abs(x + 0.5f - width * 0.5f) / (width * 0.5f);
            if (dx >= 1f) return false;
            float reach = footprintHeight * 0.5f * (1f - dx);
            float py = y + 0.5f;
            return py > footprintHeight * 0.5f - reach && py < footprintHeight * 0.5f + rise + reach;
        }

        /// <summary>The stall's counter (ART-1): panelled oak counter with a draped weathered burgundy-and-linen striped cloth, corner trim, and grounded base.</summary>
        private static Rgba32[] StallPixels()
        {
            int width = StallWidth, height = StallHeight + StallRise;
            var burgundy = new Rgba32(158, 48, 44);
            var burgundyShade = new Rgba32(118, 34, 32);
            var linen = new Rgba32(226, 212, 180);
            var linenShade = new Rgba32(188, 172, 142);
            var pixels = new Rgba32[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    if (!InBlock(x, y, width, StallHeight, StallRise)) continue;
                    bool bottom = !InBlock(x, y + 1, width, StallHeight, StallRise);
                    bool outerSide = !InBlock(x - 1, y, width, StallHeight, StallRise) || !InBlock(x + 1, y, width, StallHeight, StallRise);
                    bool topFace = InDiamond(x, y, width * 0.5f, StallHeight * 0.5f, width, StallHeight);
                    bool stripe = ((x + 2 * y) / 10 & 1) == 0;
                    Rgba32 colour;
                    if (topFace)
                    {
                        bool topEdge = !InDiamond(x, y - 1, width * 0.5f, StallHeight * 0.5f, width, StallHeight);
                        bool shadeRight = x >= width / 2;
                        colour = topEdge ? WoodDeep : stripe ? (shadeRight ? burgundyShade : burgundy) : (shadeRight ? linenShade : linen);
                    }
                    else if (bottom)
                    {
                        colour = WoodDeep;
                    }
                    else
                    {
                        float dx = MathF.Abs(x + 0.5f - width * 0.5f) / (width * 0.5f);
                        float topEdge = StallHeight * 0.5f + StallHeight * 0.5f * (1f - dx);
                        int down = Math.Max(0, (int)(y + 0.5f - topEdge));
                        if (down <= 3)
                        {
                            // Draped cloth overhang lip with scalloped fringe feel
                            bool drape = down <= 1 || ((x / 3) & 1) == 0;
                            if (drape) colour = stripe ? burgundyShade : linenShade;
                            else colour = WoodDeep;
                        }
                        else if (outerSide || x == width / 2 - 1 || x == width / 2)
                        {
                            colour = WoodDeep;
                        }
                        else
                        {
                            bool plankSeam = x % 8 == 0 || down == 4;
                            colour = plankSeam ? WoodDeep : x < width / 2 ? (x % 16 < 8 ? WoodLit : Wood) : WoodShadow;
                        }
                    }
                    pixels[y * width + x] = colour;
                }
            }
            return pixels;
        }

        /// <summary>The forge (ART-1): weathered stone hearth with recessed glowing firebox arch, hot ember pit, and a dark iron anvil on the side ledge.</summary>
        private static Rgba32[] ForgePixels()
        {
            int width = ForgeWidth, height = ForgeHeight + ForgeRise;
            var iron = new Rgba32(58, 62, 72);
            var ironLit = new Rgba32(94, 98, 110);
            var ironDark = new Rgba32(30, 32, 38);
            var coal = new Rgba32(228, 92, 22);
            var coalDark = new Rgba32(142, 30, 24);
            var hot = new Rgba32(252, 202, 62);
            var pixels = new Rgba32[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    if (!InBlock(x, y, width, ForgeHeight, ForgeRise)) continue;
                    bool bottom = !InBlock(x, y + 1, width, ForgeHeight, ForgeRise);
                    bool outerSide = !InBlock(x - 1, y, width, ForgeHeight, ForgeRise) || !InBlock(x + 1, y, width, ForgeHeight, ForgeRise);
                    bool topFace = InDiamond(x, y, width * 0.5f, ForgeHeight * 0.5f, width, ForgeHeight);
                    bool coalPit = InDiamond(x, y, width * 0.5f - 1f, ForgeHeight * 0.5f, width * 54 / 100, ForgeHeight * 54 / 100);
                    bool pitRim = !coalPit && InDiamond(x, y, width * 0.5f - 1f, ForgeHeight * 0.5f, width * 68 / 100, ForgeHeight * 68 / 100);
                    Rgba32 colour;
                    if (coalPit)
                        colour = Hash(x, y, 0xF0F0u) % 6 == 0 ? hot : Hash(x, y, 0x0F0Fu) % 3 == 0 ? coalDark : coal;
                    else if (pitRim)
                        colour = Mortar;
                    else if (topFace)
                        colour = !InDiamond(x, y - 1, width * 0.5f, ForgeHeight * 0.5f, width, ForgeHeight) ? Mortar : x < width / 2 ? StoneCapLip : StoneCap;
                    else if (bottom || outerSide)
                        colour = BaseEdge;
                    else
                    {
                        float dx = MathF.Abs(x + 0.5f - width * 0.5f) / (width * 0.5f);
                        float topEdge = ForgeHeight * 0.5f + ForgeHeight * 0.5f * (1f - dx);
                        int down = Math.Max(0, (int)(y + 0.5f - topEdge));
                        bool joint = down % 8 == 7 || (x + (down / 8) * 6) % 12 == 0;
                        colour = joint ? Mortar : x < width / 2 ? BrickLit : BrickShade;
                    }
                    pixels[y * width + x] = colour;
                }
            }
            // Recessed firebox arch on front-left face glowing with embers (64x52 fallback; live uses baked 64x56 Forge)
            for (int y = 32; y <= 40; y++)
            {
                for (int x = 12; x <= 22; x++)
                {
                    if (!InBlock(x, y, width, ForgeHeight, ForgeRise)) continue;
                    bool archRim = y == 32 || x == 12 || x == 22;
                    if (archRim) pixels[y * width + x] = BaseEdge;
                    else pixels[y * width + x] = (x + y) % 3 == 0 ? hot : y <= 34 ? coalDark : coal;
                }
            }
            // Wrought-iron anvil perched on the right stone ledge
            for (int x = 42; x <= 56; x++)
            {
                if (x >= 44 && x <= 54) { pixels[14 * width + x] = ironLit; pixels[15 * width + x] = ironLit; }
                pixels[16 * width + x] = x == 42 || x == 56 ? ironDark : iron;
                pixels[17 * width + x] = x == 42 || x == 56 ? ironDark : iron;
            }
            for (int x = 46; x <= 52; x++) { pixels[18 * width + x] = ironDark; pixels[19 * width + x] = ironDark; }
            for (int x = 44; x <= 54; x++) pixels[20 * width + x] = x == 44 || x == 54 ? ironDark : iron;
            return pixels;
        }

        /// <summary>
        /// The still (64x32 budget): a squat stone firebox with glowing fire mouth, round copper alembic pot, neck,
        /// condenser pipe down its right side, and a luminous cyan drop of draught.
        /// </summary>
        private static Rgba32[] StillPixels()
        {
            int width = StillWidth, height = StillHeight + StillRise;
            const int boxRise = 12, boxTop = StillRise - boxRise; // the firebox stands on the station's footprint
            var stone = new Rgba32(96, 110, 131);
            var stoneDark = new Rgba32(71, 85, 105);
            var fire = new Rgba32(234, 88, 12);
            var hot = new Rgba32(250, 204, 21);
            var lit = new Rgba32(217, 119, 6);
            var copper = new Rgba32(180, 83, 9);
            var shade = new Rgba32(120, 53, 15);
            var rim = new Rgba32(69, 26, 3);
            var pipe = new Rgba32(148, 163, 184);
            var pipeDark = new Rgba32(100, 116, 139);
            var draught = new Rgba32(103, 232, 249);
            var pixels = new Rgba32[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    if (!InBlock(x, y - boxTop, width, StillHeight, boxRise)) continue;
                    bool top = InDiamond(x, y - boxTop, width * 0.5f, StillHeight * 0.5f, width, StillHeight);
                    pixels[y * width + x] = top ? stone : x < width / 2 ? stone : stoneDark;
                }
            }
            // The fire's mouth, in the firebox's lit face
            for (int y = 40; y <= 45; y++)
                for (int x = 8; x <= 15; x++) pixels[y * width + x] = y == 40 ? rim : (x + y) % 3 == 0 ? hot : fire;

            // The pot: round, lit from the top left
            const float cx = 22f, cy = 22f, rx = 14f, ry = 13f;
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float nx = (x + 0.5f - cx) / rx, ny = (y + 0.5f - cy) / ry;
                    float d = nx * nx + ny * ny;
                    if (d > 1f) continue;
                    float light = nx + ny;
                    pixels[y * width + x] = d > 0.80f ? rim : light < -0.6f ? lit : light > 0.5f ? shade : copper;
                }
            }
            // Its neck, and the pipe from it, over and down the right side
            for (int y = 4; y <= 10; y++)
                for (int x = 20; x <= 23; x++) pixels[y * width + x] = x < 22 ? copper : shade;
            for (int x = 20; x <= 40; x++)
            {
                pixels[2 * width + x] = pipe;
                pixels[3 * width + x] = pipe;
                pixels[4 * width + x] = x <= 23 ? copper : pipeDark;
            }
            for (int y = 2; y <= 26; y++)
            {
                pixels[y * width + 39] = pipe;
                pixels[y * width + 40] = pipe;
                pixels[y * width + 41] = pipeDark;
            }
            pixels[27 * width + 39] = draught; pixels[27 * width + 40] = draught;
            pixels[28 * width + 39] = draught; pixels[28 * width + 40] = draught;
            return pixels;
        }

        /// <summary>
        /// The drill yard (Epic 11, S3.4; 64x32 budget): a sanded footprint, and on it a wooden post with a straw body
        /// bound with rope and its arms out, lit from the top left.
        /// </summary>
        private static Rgba32[] DrillYardPixels()
        {
            int width = DrillYardWidth, height = DrillYardHeight + DrillYardRise;
            var sand = new Rgba32(176, 156, 118);
            var sandDark = new Rgba32(146, 126, 92);
            var wood = new Rgba32(120, 72, 32);
            var woodDark = new Rgba32(78, 45, 18);
            var straw = new Rgba32(214, 186, 112);
            var strawDark = new Rgba32(168, 138, 70);
            var rope = new Rgba32(161, 98, 7);
            var pixels = new Rgba32[width * height];
            // The sanded footprint, on the floor
            for (int y = 0; y < DrillYardHeight; y++)
                for (int x = 0; x < width; x++)
                    if (InDiamond(x, y, width * 0.5f, DrillYardHeight * 0.5f, width, DrillYardHeight))
                        pixels[(y + DrillYardRise) * width + x] = Hash(x, y, 7u) % 5 == 0 ? sandDark : sand;
            // The post, from the footprint's centre up
            int cx = width / 2, foot = DrillYardRise + DrillYardHeight / 2;
            for (int y = 12; y <= foot; y++)
            {
                pixels[y * width + cx - 2] = wood; pixels[y * width + cx - 1] = wood;
                pixels[y * width + cx] = woodDark; pixels[y * width + cx + 1] = woodDark;
            }
            // Its arms
            for (int x = cx - 14; x <= cx + 12; x++)
            {
                pixels[18 * width + x] = wood; pixels[19 * width + x] = wood;
                pixels[20 * width + x] = woodDark; pixels[21 * width + x] = woodDark;
            }
            // The straw body, round, bound twice with rope
            for (int y = 4; y <= 32; y++)
            {
                for (int x = cx - 8; x <= cx + 7; x++)
                {
                    float nx = (x + 0.5f - cx) / 8f, ny = (y + 0.5f - 18f) / 15f;
                    if (nx * nx + ny * ny > 1f) continue;
                    pixels[y * width + x] = (y == 12 || y == 13 || y == 25 || y == 26) ? rope : nx + ny * 0.5f > 0.2f ? strawDark : straw;
                }
            }
            return pixels;
        }

        /// <summary>
        /// The tavern bar (ART-3; 64x32 budget): a grounded panelled oak counter with overhanging polished lip, brass footrail,
        /// squat pewter tankards with handles and creamy foam, and an amber tavern bottle.
        /// </summary>
        private static Rgba32[] BarPixels()
        {
            int width = BarWidth, height = BarHeight + BarRise;
            var topLit = new Rgba32(182, 134, 82);
            var top = new Rgba32(156, 108, 62);
            var face = new Rgba32(118, 74, 38);
            var faceDark = new Rgba32(82, 48, 24);
            var brass = new Rgba32(188, 148, 64);
            var pewter = new Rgba32(142, 146, 156);
            var pewterDark = new Rgba32(84, 88, 98);
            var foam = new Rgba32(242, 232, 202);
            var bottle = new Rgba32(168, 108, 42);
            var bottleHi = new Rgba32(226, 174, 92);
            var pixels = new Rgba32[width * height];
            // Soft contact shadow around the bar footprint
            for (int y = 0; y < BarHeight; y++)
                for (int x = 0; x < width; x++)
                    if (InDiamond(x, y, width * 0.5f, BarHeight * 0.5f, width - 4, BarHeight))
                        pixels[(y + BarRise) * width + x] = InDiamond(x, y, width * 0.5f, BarHeight * 0.5f, width - 16, BarHeight - 6) ? ContactCore : ContactRim;
            // Panelled oak counter
            int counterWidth = 48, counterHeight = 24;
            float cx = width * 0.5f, cy = BarRise + BarHeight * 0.5f - 2f;
            for (int x = 0; x < width; x++)
            {
                int lowest = -1;
                for (int y = 0; y < height; y++)
                {
                    if (!InDiamond(x, y, cx, cy - BarRise + 4f, counterWidth, counterHeight)) continue;
                    bool rim = !InDiamond(x, y - 1, cx, cy - BarRise + 4f, counterWidth, counterHeight);
                    pixels[y * width + x] = rim ? WoodDeep : x < cx ? topLit : top;
                    lowest = y;
                }
                if (lowest < 0) continue;
                int bodyEnd = Math.Min(height - 1, lowest + BarRise - 4);
                for (int y = lowest + 1; y <= bodyEnd; y++)
                {
                    int down = y - lowest;
                    if (y == bodyEnd) pixels[y * width + x] = WoodDeep;
                    else if (down <= 2) pixels[y * width + x] = WoodDeep; // overhang shadow under bar lip
                    else if ((down == BarRise - 6 || down == BarRise - 5) && MathF.Abs(x - cx) < counterWidth * 0.4f) pixels[y * width + x] = brass; // brass footrail
                    else if ((x % 8 == 0) || x == (int)cx) pixels[y * width + x] = WoodDeep;
                    else pixels[y * width + x] = x < cx ? face : faceDark;
                }
            }
            // Two squat tankards with dark outline, handle, and foam cap
            foreach (int mx in new[] { (int)cx - 12, (int)cx + 6 })
            {
                int my = (int)(cy - BarRise + 4f);
                for (int dx = 0; dx < 4; dx++)
                {
                    pixels[(my - 6) * width + mx + dx] = foam;
                    pixels[(my - 5) * width + mx + dx] = foam;
                    pixels[(my - 4) * width + mx + dx] = dx < 2 ? pewter : pewterDark;
                    pixels[(my - 3) * width + mx + dx] = dx < 2 ? pewter : pewterDark;
                    pixels[(my - 2) * width + mx + dx] = dx < 2 ? pewter : pewterDark;
                    pixels[(my - 1) * width + mx + dx] = WoodDeep;
                }
                pixels[(my - 4) * width + mx + 4] = pewterDark;
                pixels[(my - 3) * width + mx + 4] = pewterDark;
            }
            // Amber tavern bottle in the middle
            int bx = (int)cx - 2, by = (int)(cy - BarRise + 2f);
            pixels[(by - 6) * width + bx + 1] = bottleHi;
            pixels[(by - 5) * width + bx + 1] = bottleHi;
            for (int dy = 4; dy >= 2; dy--)
                for (int dx = 0; dx < 3; dx++) pixels[(by - dy) * width + bx + dx] = dx == 0 ? bottleHi : bottle;
            for (int dx = 0; dx < 3; dx++) pixels[(by - 1) * width + bx + dx] = WoodDeep;
            return pixels;
        }

        /// <summary>A station's empty plot (ART-3; 64x32): weathered oak corner stakes, coiled hemp rope perimeter, and dusted bounds.</summary>
        private static Rgba32[] PlotPixels()
        {
            int width = PlotWidth, height = PlotHeight;
            var rope = new Rgba32(174, 138, 82);
            var ropeShade = new Rgba32(118, 86, 46);
            var stakeLit = new Rgba32(138, 92, 50);
            var stakeShade = new Rgba32(72, 46, 24);
            var pixels = new Rgba32[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    bool outer = InDiamond(x, y, width * 0.5f, height * 0.5f, width - 4, height - 2);
                    bool inner = InDiamond(x, y, width * 0.5f, height * 0.5f, width - 12, height - 6);
                    if (!outer || inner) continue;
                    bool corner = x < 8 || x >= width - 8 || y < 4 || y >= height - 4;
                    if (corner) pixels[y * width + x] = y < height / 2 ? stakeLit : stakeShade;
                    else if (((x + y) / 3 & 1) == 0) pixels[y * width + x] = ((x / 2) & 1) == 0 ? rope : ropeShade;
                }
            }
            return pixels;
        }

        /// <summary>A warm oak bunk (ART-3; 48x34): headboard posts, shaded linen pillow, muted woven wool quilt with folds, and grounded base.</summary>
        private static Rgba32[] BunkPixels()
        {
            int width = BunkWidth, height = BunkHeight + BunkRise;
            var pixels = new Rgba32[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    if (!InBlock(x, y, width, BunkHeight, BunkRise)) continue;
                    bool bottom = !InBlock(x, y + 1, width, BunkHeight, BunkRise);
                    bool sideEdge = !InBlock(x - 1, y, width, BunkHeight, BunkRise) || !InBlock(x + 1, y, width, BunkHeight, BunkRise);
                    bool topFace = InDiamond(x, y, width * 0.5f, BunkHeight * 0.5f, width, BunkHeight);
                    Rgba32 colour;
                    if (topFace)
                    {
                        bool farEdge = y < BunkHeight / 2 && !InDiamond(x, y - 1, width * 0.5f, BunkHeight * 0.5f, width, BunkHeight);
                        if (farEdge) colour = WoodDeep; // timber headboard rim
                        else if (y < 8) colour = y >= 6 || x > width / 2 + 4 ? PillowShade : Pillow;
                        else if (y <= 9) colour = PillowShade; // folded sheet turn-down
                        else colour = (x + y) % 8 == 0 ? BlanketFold : x < width / 2 ? BlanketLit : Blanket;
                    }
                    else if (bottom || sideEdge)
                    {
                        colour = WoodDeep;
                    }
                    else
                    {
                        colour = x < width / 2 ? Wood : WoodShadow;
                    }
                    pixels[y * width + x] = colour;
                }
            }
            return pixels;
        }

        /// <summary>Two-tier feathered elliptical contact shadow in warm dark indigo (ART-1).</summary>
        private static Rgba32[] SoftShadowPixels(int width, int height)
        {
            var pixels = new Rgba32[width * height];
            float rx = width * 0.5f, ry = height * 0.5f;
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float dx = (x + 0.5f - rx) / rx, dy = (y + 0.5f - ry) / ry;
                    float d = MathF.Sqrt(dx * dx + dy * dy);
                    if (d < 1f) pixels[y * width + x] = d < 0.65f ? ContactCore : ContactRim;
                }
            }
            return pixels;
        }

        /// <summary>A 2:1 ellipse with radii <paramref name="rx"/>, <paramref name="ry"/>: filled, or a thin ring.</summary>
        private static Rgba32[] EllipsePixels(int width, int height, float rx, float ry, bool ring, Rgba32 colour)
        {
            var pixels = new Rgba32[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float dx = (x + 0.5f - width * 0.5f) / rx, dy = (y + 0.5f - height * 0.5f) / ry;
                    float d = MathF.Sqrt(dx * dx + dy * dy);
                    if (d < 1f && (!ring || d > 0.78f)) pixels[y * width + x] = colour;
                }
            }
            return pixels;
        }
    }
}
