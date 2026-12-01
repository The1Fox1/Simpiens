using System.Collections.Generic;

namespace Simpiens.Presentation.Art
{
    /// <summary>A side of a floor cell, by the world's axes: east is +x and north +y, as top-down shows them.</summary>
    public enum FloorSide : byte
    {
        East = 0,
        West = 1,
        North = 2,
        South = 3,
    }

    /// <summary>
    /// The wall's foot shadow (Epic PLACES plan 4, L.2; the living floor's edges): over a floor cell beside a wall, a dark band along the wall's
    /// side, darkest at the wall and gone <see cref="Depth"/> of a cell out, so walls stand on the ground instead of floating on it, and a
    /// corner darkens where two meet. The tile's own shape in each view mode, point-sampled pixel art in the world sheet as the tiles are,
    /// so the picture never depends on the atlas's layout; computed in the cell's coordinates, so the bands of a run of cells join with no
    /// seam. A generator: it reads no table and no sheet.
    /// </summary>
    public static class ShadowSprites
    {
        /// <summary>How far the band reaches into its cell, in parts of a cell; its alpha at the wall; and its colour.</summary>
        public const float Depth = 0.6f;
        public const int Strongest = 112;
        public static readonly Rgba32 Colour = new Rgba32(8, 6, 14);

        private static readonly List<PixelSprite> _all = new List<PixelSprite>();

        /// <summary>Each side's band in top-down, then in isometric.</summary>
        public static IReadOnlyList<PixelSprite> All => _all;

        /// <summary>The name of the band for a wall on <paramref name="side"/> of its cell, in a view mode.</summary>
        public static string Name(FloorSide side, bool isometric) => (isometric ? "Iso_Shadow_WallFoot_" : "Shadow_WallFoot_") + side;

        static ShadowSprites()
        {
            foreach (bool isometric in new[] { false, true })
                for (int side = 0; side < 4; side++) _all.Add(Band((FloorSide)side, isometric));
        }

        /// <summary>Its alpha falls off as the square of the way out, to nothing at <see cref="Depth"/>.</summary>
        private static PixelSprite Band(FloorSide side, bool isometric)
        {
            int width = isometric ? IsometricSprites.TileWidth : 16, height = isometric ? IsometricSprites.TileHeight : 16;
            var pixels = new Rgba32[width * height];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    if (isometric && System.Math.Abs(2 * x + 1 - width) * height + System.Math.Abs(2 * y + 1 - height) * width >= width * height) continue; // the floor tile's diamond
                    DressingKit.CellOffset(x, y, width, height, isometric, out float fx, out float fy);
                    float left = 1f - DressingKit.Inward(side, fx, fy) / Depth;
                    if (left <= 0f) continue;
                    pixels[y * width + x] = new Rgba32(Colour.R, Colour.G, Colour.B, (byte)SimMath.RoundToInt(Strongest * left * left));
                }
            return new PixelSprite(Name(side, isometric), width, height, pixels);
        }
    }
}
