using System;
using System.Collections.Generic;
using Simpiens.Entities;
using Simpiens.Presentation.Art.Baked;
using Simpiens.Presentation.Art.People;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.People;

namespace Simpiens.Presentation.Cutscenes
{
    /// <summary>
    /// Backdrops and docked dialogue bust portraits for hard cutscenes (M3 design D9, Epic ART Plan 4 Option 1B/1A):
    /// baked 320x180 CG backdrops paired with eye-level 64x80 Tactics Ogre story busts (and framed 52x52 Hearthlight
    /// <see cref="PortraitKit"/> fallback busts for procedural characters).
    /// </summary>
    public static class CutsceneArt
    {
        public const int BackdropWidth = 160, BackdropHeight = 90;
        public const string Outpost = "outpost";
        public const string DeepSeam = "deep-seam";
        /// <summary>The Old Stair, its gate broken open (Epic 10 Part 3, K10.5d): the breach's backdrop.</summary>
        public const string OldStair = "old-stair";
        /// <summary>Packing up and descending to Floor 2: The Sunken Galleries (Epic 12, D3.3).</summary>
        public const string Descent = "descent";
        /// <summary>The Deep Sanctum conquered after defeating the Warden of the Deep (Epic 12, D3.3).</summary>
        public const string Victory = "victory";

        private static readonly List<PixelSprite> _backdrops = new List<PixelSprite>(5);
        private static readonly Dictionary<string, PixelSprite> _byName = new Dictionary<string, PixelSprite>();
        private static readonly List<PixelSprite> _busts = new List<PixelSprite>(8);
        private static readonly Dictionary<string, PixelSprite> _bustsById = new Dictionary<string, PixelSprite>(StringComparer.OrdinalIgnoreCase);
        private static readonly PixelSprite[] _fallbackBusts = new PixelSprite[4];

        /// <summary>Every backdrop, first on the backdrop sheet (<see cref="DrawSheet.Backdrop"/>).</summary>
        public static IReadOnlyList<PixelSprite> Backdrops => _backdrops;

        /// <summary>Every story and fallback dialogue bust, mounted after <see cref="Backdrops"/> on <see cref="DrawSheet.Backdrop"/>.</summary>
        public static IReadOnlyList<PixelSprite> Busts => _busts;

        static CutsceneArt()
        {
            Add(Outpost, OutpostAtDusk());
            Add(DeepSeam, Cave());
            Add(OldStair, BrokenGate());
            Add(Descent, DescentFallback());
            Add(Victory, VictoryFallback());
            LoadBusts();
        }

        public static bool TryGetBackdrop(string name, out PixelSprite sprite) => _byName.TryGetValue(name ?? string.Empty, out sprite);

        /// <summary>Returns the baked story bust for <paramref name="characterId"/>, or a deterministic framed Hearthlight fallback bust.</summary>
        public static PixelSprite BustFor(string characterId)
        {
            if (!string.IsNullOrEmpty(characterId) && _bustsById.TryGetValue(characterId, out var story))
                return story;
            uint h = 2166136261u;
            if (!string.IsNullOrEmpty(characterId))
                for (int i = 0; i < characterId.Length; i++) h = (h ^ characterId[i]) * 16777619u;
            return _fallbackBusts[h % (uint)_fallbackBusts.Length];
        }

        /// <summary>True when <paramref name="backdropSheetIndex"/> refers to a cutscene bust rather than a backdrop.</summary>
        public static bool IsCutsceneBust(int backdropSheetIndex) => backdropSheetIndex >= _backdrops.Count && backdropSheetIndex < _backdrops.Count + _busts.Count;

        private static void LoadBusts()
        {
            var assets = BakedSprites.Pack.Assets;
            for (int i = 0; i < assets.Length; i++)
            {
                var a = assets[i];
                if (!string.Equals(a.Category, "bust", StringComparison.Ordinal)) continue;
                var layer = BakedArtOverlays.PrimaryLayerOf(a);
                if (layer == null || layer.FrameCount == 0) continue;
                var f0 = layer.Frames[0];
                string key = !string.IsNullOrEmpty(a.ArtKey) && a.ArtKey.StartsWith("bust/", StringComparison.OrdinalIgnoreCase)
                    ? a.ArtKey.Substring(5)
                    : a.Id;
                var sprite = new PixelSprite("Bust_" + key, f0.Width, f0.Height, (Rgba32[])f0.Pixels.Clone());
                _busts.Add(sprite);
                _bustsById[key] = sprite;
            }

            // Deterministic framed Hearthlight fallback busts for procedural or unauthored characters (Option 1A)
            ulong[] seeds = { 101UL, 202UL, 303UL, 404UL };
            CrawlerStanding[] standings = { CrawlerStanding.Resident, CrawlerStanding.Resident, CrawlerStanding.GuildMember, CrawlerStanding.Drifter };
            for (int i = 0; i < _fallbackBusts.Length; i++)
            {
                var id = new EntityId((uint)(1000 + i), 0u, 0u, 0u);
                var look = CrawlerLook.Generate(seeds[i], id);
                var key = new PortraitKey(look, Mood.Content, standings[i], default);
                var px = new Rgba32[PortraitKit.FramedSize * PortraitKit.FramedSize];
                PortraitKit.BakeFramed(key, px);
                var sprite = new PixelSprite("CutsceneFallbackBust_" + i, PortraitKit.FramedSize, PortraitKit.FramedSize, px);
                _fallbackBusts[i] = sprite;
                _busts.Add(sprite);
            }
        }

        private static void Add(string name, Rgba32[] pixels)
        {
            if (BakedSprites.TryGetOverride("backdrop/" + name, out var baked))
            {
                var layer = BakedArtOverlays.PrimaryLayerOf(baked);
                if (layer != null && layer.FrameCount > 0)
                {
                    var f0 = layer.Frames[0];
                    var bakedSprite = new PixelSprite("Backdrop_" + name, f0.Width, f0.Height, (Rgba32[])f0.Pixels.Clone());
                    _backdrops.Add(bakedSprite);
                    _byName[name] = bakedSprite;
                    return;
                }
            }
            var sprite = new PixelSprite("Backdrop_" + name, BackdropWidth, BackdropHeight, pixels);
            _backdrops.Add(sprite);
            _byName[name] = sprite;
        }

        /// <summary>The outpost at dusk: a sky from indigo to ember, a far ridge, the outpost's blocks with lit windows, the ground.</summary>
        private static Rgba32[] OutpostAtDusk()
        {
            var pixels = new Rgba32[BackdropWidth * BackdropHeight];
            int horizon = 62;
            for (int y = 0; y < BackdropHeight; y++)
            {
                for (int x = 0; x < BackdropWidth; x++)
                {
                    Rgba32 c;
                    if (y < horizon)
                    {
                        float t = y / (float)horizon;
                        c = Lerp(new Rgba32(28, 25, 58), new Rgba32(196, 104, 72), t * t);
                        if (y < 30 && Hash(x, y, 7u) % 97 == 0) c = new Rgba32(230, 226, 210); // a few stars
                    }
                    else c = Lerp(new Rgba32(48, 36, 30), new Rgba32(28, 22, 20), (y - horizon) / (float)(BackdropHeight - horizon));
                    // A far ridge
                    int ridge = horizon - 6 - (int)(5f * (0.5f + 0.5f * MathF.Sin(x * 0.07f)) + 3f * (0.5f + 0.5f * MathF.Sin(x * 0.19f + 1.3f)));
                    if (y >= ridge && y < horizon) c = new Rgba32(52, 38, 60);
                    pixels[y * BackdropWidth + x] = c;
                }
            }
            // The outpost: blocks on the horizon with lit windows
            int[,] blocks = { { 52, 14, 16 }, { 68, 10, 22 }, { 80, 18, 12 }, { 100, 12, 18 } };
            for (int b = 0; b < blocks.GetLength(0); b++)
            {
                int left = blocks[b, 0], width = blocks[b, 1], height = blocks[b, 2];
                for (int y = horizon - height; y < horizon; y++)
                {
                    for (int x = left; x < left + width; x++)
                    {
                        bool window = (x - left) % 4 == 2 && (y - (horizon - height)) % 5 == 2 && Hash(x, y, 3u) % 3 != 0;
                        pixels[y * BackdropWidth + x] = window ? new Rgba32(250, 204, 21) : new Rgba32(30, 24, 36);
                    }
                }
            }
            return pixels;
        }

        private const int CaveFloor = 68;

        /// <summary>The deep seam: a dark cave with hanging rock and glowing crystals on its floor.</summary>
        private static Rgba32[] Cave()
        {
            var pixels = new Rgba32[BackdropWidth * BackdropHeight];
            for (int y = 0; y < BackdropHeight; y++)
            {
                for (int x = 0; x < BackdropWidth; x++)
                {
                    var c = Lerp(new Rgba32(18, 16, 26), new Rgba32(40, 34, 46), y / (float)BackdropHeight);
                    if (Hash(x, y, 11u) % 13 == 0) c = new Rgba32(30, 27, 38);
                    // Hanging rock from the ceiling
                    int hang = 6 + (int)(10f * MathF.Abs(MathF.Sin(x * 0.11f)) + 4f * MathF.Abs(MathF.Sin(x * 0.37f)));
                    if (y < hang) c = new Rgba32(14, 12, 20);
                    // The floor, where the characters stand (their feet are at row 69, above the text box)
                    if (y > CaveFloor) c = new Rgba32(26, 22, 30);
                    pixels[y * BackdropWidth + x] = c;
                }
            }
            // Crystal clusters on the floor
            int[] clusters = { 20, 47, 88, 121, 143 };
            foreach (int cx in clusters)
            {
                int height = 6 + (int)(Hash(cx, 0, 5u) % 7);
                var glow = Hash(cx, 1, 5u) % 2 == 0 ? new Rgba32(103, 232, 249) : new Rgba32(192, 132, 252);
                for (int y = CaveFloor - height; y <= CaveFloor; y++)
                {
                    int half = (y - (CaveFloor - height)) / 3;
                    for (int x = cx - half; x <= cx + half; x++)
                    {
                        if (x >= 0 && x < BackdropWidth) pixels[y * BackdropWidth + x] = (x + y) % 3 == 0 ? new Rgba32(230, 250, 255) : glow;
                    }
                }
            }
            return pixels;
        }

        /// <summary>
        /// The Old Stair, breached (Epic 10 Part 3, K10.5d): a hall of dressed stone, the great arch in its middle, one door
        /// fallen against it, and through it stairs going down into the dark, an ember glow from the cracks of the floor.
        /// </summary>
        private static Rgba32[] BrokenGate()
        {
            var pixels = new Rgba32[BackdropWidth * BackdropHeight];
            const int floor = 68, archLeft = 58, archRight = 102, archTop = 12;
            for (int y = 0; y < BackdropHeight; y++)
            {
                for (int x = 0; x < BackdropWidth; x++)
                {
                    // Dressed stone: courses of blocks, each row's joints offset
                    var c = Lerp(new Rgba32(46, 42, 44), new Rgba32(62, 56, 54), y / (float)floor);
                    bool course = y % 8 == 0;
                    bool joint = (x + (y / 8 % 2) * 6) % 12 == 0;
                    if (course || joint) c = new Rgba32(30, 27, 30);
                    if (Hash(x, y, 17u) % 19 == 0) c = new Rgba32(38, 34, 36);
                    if (y > floor) c = Lerp(new Rgba32(40, 36, 38), new Rgba32(28, 25, 28), (y - floor) / (float)(BackdropHeight - floor));
                    pixels[y * BackdropWidth + x] = c;
                }
            }
            // The arch: its stones, then the dark within, rounded at the top
            int centre = (archLeft + archRight) / 2, radius = (archRight - archLeft) / 2;
            for (int y = archTop - 4; y <= floor; y++)
            {
                for (int x = archLeft - 4; x <= archRight + 4; x++)
                {
                    float dy = y < archTop + radius ? archTop + radius - y : 0f;
                    float dx = x - centre;
                    float d = MathF.Sqrt(dx * dx + dy * dy);
                    if (d <= radius) pixels[y * BackdropWidth + x] = new Rgba32(6, 6, 10); // the dark beyond
                    else if (d <= radius + 4) pixels[y * BackdropWidth + x] = (int)d % 3 == 0 ? new Rgba32(96, 90, 84) : new Rgba32(124, 118, 108);
                }
            }
            // Stairs going down: steps narrowing and darkening toward the dark
            for (int step = 0; step < 6; step++)
            {
                int y = floor - step * 4;
                int half = radius - 2 - step * 3;
                byte shade = (byte)(84 - step * 13);
                for (int x = centre - half; x <= centre + half; x++)
                    for (int dy = 0; dy < 2; dy++) pixels[(y - dy) * BackdropWidth + x] = new Rgba32(shade, (byte)(shade - 4), (byte)(shade - 8));
            }
            // The fallen door against the arch's left, iron with brass rivets
            for (int y = 34; y <= floor; y++)
            {
                int lean = (y - 34) / 4;
                for (int x = archLeft - 14 + lean; x <= archLeft - 4 + lean; x++)
                {
                    bool rivet = (x - archLeft) % 4 == 0 && y % 6 == 0;
                    pixels[y * BackdropWidth + x] = rivet ? new Rgba32(200, 168, 88) : x == archLeft - 14 + lean ? new Rgba32(24, 22, 28) : new Rgba32(92, 98, 110);
                }
            }
            // Embers in the floor's cracks
            for (int x = 0; x < BackdropWidth; x++)
            {
                if (Hash(x, 0, 23u) % 9 != 0) continue;
                int y = floor + 2 + (int)(Hash(x, 1, 23u) % (BackdropHeight - floor - 4));
                pixels[y * BackdropWidth + x] = new Rgba32(255, 140, 60);
            }
            return pixels;
        }

        /// <summary>Fallback procedural backdrop for the Descent cutscene (overridden by baked backdrop/descent in D3.4).</summary>
        private static Rgba32[] DescentFallback()
        {
            var pixels = new Rgba32[BackdropWidth * BackdropHeight];
            for (int y = 0; y < BackdropHeight; y++)
            {
                float t = y / (float)BackdropHeight;
                for (int x = 0; x < BackdropWidth; x++)
                {
                    var c = Lerp(new Rgba32(18, 26, 42), new Rgba32(10, 14, 24), t);
                    if (y < 68 && Math.Abs(x - BackdropWidth / 2) < 18 + y / 4)
                    {
                        float lantern = 1f - Math.Abs(x - BackdropWidth / 2) / (float)(18 + y / 4);
                        c = Lerp(c, new Rgba32(186, 128, 68), lantern * (1f - t) * 0.45f);
                    }
                    if (y > 68) c = Lerp(new Rgba32(28, 36, 52), new Rgba32(16, 20, 32), (y - 68) / 22f);
                    pixels[y * BackdropWidth + x] = c;
                }
            }
            return pixels;
        }

        /// <summary>Fallback procedural backdrop for the Victory cutscene (overridden by baked backdrop/victory in D3.4).</summary>
        private static Rgba32[] VictoryFallback()
        {
            var pixels = new Rgba32[BackdropWidth * BackdropHeight];
            for (int y = 0; y < BackdropHeight; y++)
            {
                float t = y / (float)BackdropHeight;
                for (int x = 0; x < BackdropWidth; x++)
                {
                    var c = Lerp(new Rgba32(22, 32, 54), new Rgba32(42, 48, 72), t);
                    float dx = Math.Abs(x - BackdropWidth / 2) / 56f;
                    if (dx < 1f && y < 70)
                        c = Lerp(c, new Rgba32(236, 198, 122), (1f - dx) * (1f - t * 0.7f) * 0.55f);
                    if (y > 68) c = Lerp(new Rgba32(52, 58, 74), new Rgba32(28, 32, 44), (y - 68) / 22f);
                    pixels[y * BackdropWidth + x] = c;
                }
            }
            return pixels;
        }

        private static Rgba32 Lerp(Rgba32 a, Rgba32 b, float t)
        {
            t = SimMath.Clamp01(t);
            return new Rgba32((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));
        }

        private static uint Hash(int x, int y, uint salt)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263) ^ salt;
                h = (h ^ (h >> 13)) * 1274126177u;
                return h ^ (h >> 16);
            }
        }
    }

    /// <summary>
    /// A hard cutscene's picture as a draw list in screen space (<see cref="ScreenProjection"/>): the 320x180 CG backdrop
    /// over the virtual screen, and eye-level bust portraits docked flush to the top border of <see cref="TextBox"/>
    /// (Epic ART Plan 4 Option 1B/1A). Non-speaking busts dim and settle slightly behind the box rim while the active
    /// speaker lifts subtly to the foreground. Engine-free, zero allocations per frame, and leaves <see cref="DrawSheet.World"/> untouched.
    /// </summary>
    public sealed class CutsceneStage
    {
        /// <summary>Unified 2x pixel density matching 320x180 CG backdrops on the 640x360 virtual screen.</summary>
        public const float BustScale = 2f;

        /// <summary>Where busts dock: tucked 1 virtual unit behind the top border of <see cref="TextBox"/> so zero gap ever shows.</summary>
        public const float BustBaseY = 283f;

        /// <summary>Vertical tuck added to non-speaking busts so the active speaker lifts subtly forward.</summary>
        public const float InactiveDropY = 4f;

        /// <summary>The text box's place on the virtual screen, along its bottom.</summary>
        public static readonly RectF TextBox = new RectF(16f, 282f, 608f, 70f);

        private static readonly Rgba32 White = new Rgba32(255, 255, 255, 255);
        private static readonly Rgba32 Dimmed = new Rgba32(140, 140, 158, 255);

        public DrawList Items { get; } = new DrawList();

        /// <summary>Horizontal dock center hugging the outer sides of the dialogue box so the CG center stays open.</summary>
        public static float SlotX(StageSlot slot) => slot == StageSlot.Left ? 92f : slot == StageSlot.Right ? 548f : 320f;

        /// <summary>Where a bust slides in from: off the screen's nearer side.</summary>
        public static float OffstageX(StageSlot slot) => slot == StageSlot.Right ? ScreenProjection.VirtualWidth + 80f : -80f;

        public void Build(CutscenePlayer player)
        {
            Items.Clear();
            var projection = ScreenProjection.Instance;
            if (player != null && CutsceneArt.TryGetBackdrop(player.Backdrop, out var backdrop))
            {
                Items.Add(projection.LayerOf(DrawRole.Floor), DrawRole.Floor, 0f, Art.SpriteSheets.Backdrop.IndexOf(backdrop), ScreenProjection.VirtualWidth * 0.5f, ScreenProjection.VirtualHeight * 0.5f,
                    ScreenProjection.VirtualWidth, ScreenProjection.VirtualHeight, White, 0f, DrawSheet.Backdrop);
            }
            if (player == null) return;

            var stage = player.Stage;
            for (int i = 0; i < stage.Count; i++)
            {
                var staged = stage[i];
                float t = player.SlideIn(staged);
                t = 1f - (1f - t) * (1f - t); // eases to a stop
                float x = OffstageX(staged.Slot) + (SlotX(staged.Slot) - OffstageX(staged.Slot)) * t;
                bool hasLine = player.Line != null;
                bool speaking = hasLine && (player.Speaker == null || player.Speaker == staged.Character.Id);
                var tint = speaking ? White : Dimmed;
                float y = !hasLine ? ScreenProjection.VirtualHeight : (speaking ? BustBaseY : BustBaseY + InactiveDropY);
                var bust = CutsceneArt.BustFor(staged.Character.Id);
                int index = Art.SpriteSheets.Backdrop.IndexOf(bust);
                ref var item = ref Items.Add(projection.LayerOf(DrawRole.Crawler), DrawRole.Crawler, speaking ? 1f : 0f, index,
                    x, y, bust.Width * BustScale, bust.Height * BustScale, tint, 0f, DrawSheet.Backdrop);
                item.PivotX = 0.5f;
                item.PivotY = 1f;
                item.FlipX = staged.FacingLeft;
                item.SnapToPixel = true;
            }
            Items.Sort();
        }
    }
}
