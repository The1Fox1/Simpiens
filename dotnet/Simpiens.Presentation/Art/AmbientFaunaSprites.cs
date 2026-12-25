using System.Collections.Generic;

namespace Simpiens.Presentation.Art
{
    /// <summary>
    /// Procedural micro-sprites for the 3 presentation-only ambient fauna species (Epic LIFE-3, L8.4, Q6, A4):
    /// dusk/night Garden fireflies, night lamp moths, and tiny darting outskirt mice (distinct from BurrowRat).
    /// Pure generator: reads no table and no sheet.
    /// </summary>
    public static class AmbientFaunaSprites
    {
        public const int FramesPerSpecies = 2;

        private static readonly List<PixelSprite> _all = new List<PixelSprite>(6);

        public static IReadOnlyList<PixelSprite> All => _all;

        public static string FireflyName(int frame) => "Fauna_Firefly_" + frame;
        public static string MothName(int frame) => "Fauna_Moth_" + frame;
        public static string MouseName(int frame) => "Fauna_Mouse_" + frame;

        public static string[] FireflyFrames { get; } = { FireflyName(0), FireflyName(1) };
        public static string[] MothFrames { get; } = { MothName(0), MothName(1) };
        public static string[] MouseFrames { get; } = { MouseName(0), MouseName(1) };

        static AmbientFaunaSprites()
        {
            _all.Add(MakeFirefly(0));
            _all.Add(MakeFirefly(1));
            _all.Add(MakeMoth(0));
            _all.Add(MakeMoth(1));
            _all.Add(MakeMouse(0));
            _all.Add(MakeMouse(1));
        }

        // 3x3 warm golden-green glowing speck (bright core + soft halo, pulsing on frame 1)
        private static PixelSprite MakeFirefly(int frame)
        {
            var c = Rgba32.Clear;
            var core = frame == 0 ? new Rgba32(236, 250, 134, 255) : new Rgba32(198, 224, 108, 200);
            var halo = frame == 0 ? new Rgba32(190, 228, 92, 115) : new Rgba32(160, 198, 80, 60);
            return new PixelSprite(FireflyName(frame), 3, 3, new[]
            {
                c,    halo, c,
                halo, core, halo,
                c,    halo, c,
            });
        }

        // 3x2 pale cream moth (frame 0 wings spread, frame 1 wings folded)
        private static PixelSprite MakeMoth(int frame)
        {
            var c = Rgba32.Clear;
            var wing = new Rgba32(232, 224, 202, 225);
            var body = new Rgba32(196, 184, 158, 235);
            return frame == 0
                ? new PixelSprite(MothName(0), 3, 2, new[]
                {
                    wing, body, wing,
                    c,    body, c,
                })
                : new PixelSprite(MothName(1), 3, 2, new[]
                {
                    c,    wing, c,
                    c,    body, c,
                });
        }

        // 4x2 tiny muted warm-grey outskirt mouse (no red eye; visually far smaller & calmer than BurrowRat)
        private static PixelSprite MakeMouse(int frame)
        {
            var c = Rgba32.Clear;
            var tail = new Rgba32(158, 144, 132, 180);
            var fur = new Rgba32(128, 118, 110, 240);
            var ear = new Rgba32(162, 148, 138, 245);
            var foot = new Rgba32(94, 86, 80, 235);
            return frame == 0
                ? new PixelSprite(MouseName(0), 4, 2, new[]
                {
                    c,    fur,  ear,  c,
                    tail, fur,  fur,  foot,
                })
                : new PixelSprite(MouseName(1), 4, 2, new[]
                {
                    c,    fur,  ear,  c,
                    tail, foot, fur,  c,
                });
        }
    }
}
