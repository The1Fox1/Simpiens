using System.Collections.Generic;

namespace Simpiens.Presentation.Art
{
    /// <summary>
    /// The night's sprites (Epic PLACES plan 4, N.1–N.2), in their own sheet (<see cref="SpriteSheets.Night"/>), sampled smoothly: a plain white shade, tinted by the hour
    /// and laid over the world at dusk and at night; and a white glow falling off from its centre, tinted by a light's colour and laid
    /// round each light. A generator: it reads no table and no sheet.
    /// </summary>
    public static class NightSprites
    {
        public const string ShadeName = "Night_Shade", GlowName = "Night_Glow";

        /// <summary>The glow's side, in pixels.</summary>
        public const int GlowSize = 32;

        public static PixelSprite Shade { get; } = BuildShade();
        public static PixelSprite Glow { get; } = BuildGlow();

        public static IReadOnlyList<PixelSprite> All { get; } = new[] { Shade, Glow };

        private static PixelSprite BuildShade()
        {
            var pixels = new Rgba32[4 * 4];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Rgba32(255, 255, 255, 255);
            return new PixelSprite(ShadeName, 4, 4, pixels);
        }

        /// <summary>Opaque at the centre, falling off as the square of the distance's complement to nothing at the edge's circle.</summary>
        private static PixelSprite BuildGlow()
        {
            var pixels = new Rgba32[GlowSize * GlowSize];
            float centre = (GlowSize - 1) * 0.5f, radius = GlowSize * 0.5f;
            for (int y = 0; y < GlowSize; y++)
            {
                for (int x = 0; x < GlowSize; x++)
                {
                    float dx = (x - centre) / radius, dy = (y - centre) / radius;
                    float r = SimMath.Sqrt(dx * dx + dy * dy);
                    float a = r >= 1f ? 0f : (1f - r) * (1f - r);
                    pixels[y * GlowSize + x] = new Rgba32(255, 255, 255, (byte)SimMath.RoundToInt(a * 255f));
                }
            }
            return new PixelSprite(GlowName, GlowSize, GlowSize, pixels);
        }
    }
}
