using System.Collections.Generic;
using System.Linq;
using Simpiens.Core.Session.Layouts;
using Simpiens.Presentation;
using Simpiens.Presentation.Art;
using Simpiens.Presentation.Dressing;
using Simpiens.Simulation.World;
using Simpiens.Testing.Sessions;
using Xunit;

namespace Simpiens.Client.Tests
{
    /// <summary>
    /// The living floor's edges (Epic PLACES plan 4, L.2): a wall's foot shadow on every side of a floor cell where wall or rock stands and on
    /// no other; a fringe only where two grounds meet on open floor, the stronger reaching over the weaker; their sprites reaching as far
    /// into a cell as they should, the shadow fading out from the wall.
    /// </summary>
    public class EdgeTests
    {
        [Theory]
        [InlineData("floor1")]
        [InlineData("devmap")]
        public void AShadowLiesAtTheFootOfEveryWallAndNowhereElse(string which)
        {
            var dressing = DressingLayer.Build(MapTileLayer.Build(which == "floor1" ? Floor1Layout.Definition : DevMapLayout.Definition));
            var tiles = dressing.Tiles.Tiles;
            var shadows = dressing.Shadows.Select(s => (s.Tile, s.Side)).ToHashSet();
            Assert.Equal(dressing.Shadows.Count, shadows.Count); // one a side
            int expected = 0;
            for (int i = 0; i < tiles.Count; i++)
            {
                for (int side = 0; side < 4; side++)
                {
                    var (x, y) = DressingLayer.Beside(tiles[i].X, tiles[i].Y, (FloorSide)side);
                    int there = dressing.TileAt(x, y);
                    bool walled = tiles[i].Kind == TileKind.Floor && there >= 0 && tiles[there].Kind != TileKind.Floor;
                    Assert.Equal(walled, shadows.Contains((i, (FloorSide)side)));
                    if (walled) expected++;
                }
            }
            Assert.True(expected > 200, $"{which}: {expected} walled sides.");
        }

        [Fact]
        public void AFringeLiesOnlyWhereTwoGroundsMeet()
        {
            var dressing = DressingLayer.Build(MapTileLayer.Build(Floor1Layout.Definition));
            var tiles = dressing.Tiles.Tiles;
            Assert.NotEmpty(dressing.Fringes); // Floor 1's zones meet in doorways and open edges
            foreach (var fringe in dressing.Fringes)
            {
                var here = dressing.GroundOf(fringe.Tile);
                var (x, y) = DressingLayer.Beside(tiles[fringe.Tile].X, tiles[fringe.Tile].Y, fringe.Side);
                int there = dressing.TileAt(x, y);
                Assert.True(there >= 0 && dressing.GroundOf(there) == fringe.Ground, "A fringe is its neighbour's ground, reaching in from its side.");
                Assert.True(GroundSprites.Priority(fringe.Ground) > GroundSprites.Priority(here), $"{fringe.Ground} reaches over {here} only if it is the stronger.");
            }
            Assert.Equal(dressing.Fringes.Count, dressing.Fringes.Select(f => (f.Tile, f.Side)).Distinct().Count());
            Assert.Empty(DressingLayer.Build(MapTileLayer.Build(DevMapLayout.Definition)).Fringes); // no grounds, no fringes
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void AFringeReachesInFromItsSide(bool isometric)
        {
            var sheet = SpriteSheets.World;
            foreach (var kind in GroundSprites.Kinds)
                for (int side = 0; side < 4; side++)
                {
                    var fringe = sheet[sheet.IndexOf(GroundSprites.FringeName(kind, (FloorSide)side, isometric))];
                    int opaque = 0;
                    for (int y = 0; y < fringe.Height; y++)
                        for (int x = 0; x < fringe.Width; x++)
                        {
                            if (fringe.Pixels[y * fringe.Width + x].A == 0) continue;
                            opaque++;
                            DressingKit.CellOffset(x, y, fringe.Width, fringe.Height, isometric, out float fx, out float fy);
                            Assert.True(DressingKit.Inward((FloorSide)side, fx, fy) < GroundSprites.FringeMost + 1e-4f, $"{fringe.Name}: a pixel reaches past the fringe's most.");
                        }
                    Assert.True(opaque >= fringe.Width * fringe.Height * GroundSprites.FringeLeast / (isometric ? 2f : 1f) * 0.8f, $"{fringe.Name}: only {opaque} pixels.");
                }
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void AShadowFadesOutFromItsWall(bool isometric)
        {
            var sheet = SpriteSheets.World;
            for (int side = 0; side < 4; side++)
            {
                var band = sheet[sheet.IndexOf(ShadowSprites.Name((FloorSide)side, isometric))];
                var byInward = new List<(float Inward, byte Alpha)>();
                for (int y = 0; y < band.Height; y++)
                    for (int x = 0; x < band.Width; x++)
                    {
                        var p = band.Pixels[y * band.Width + x];
                        DressingKit.CellOffset(x, y, band.Width, band.Height, isometric, out float fx, out float fy);
                        float inward = DressingKit.Inward((FloorSide)side, fx, fy);
                        if (inward >= ShadowSprites.Depth) Assert.Equal(0, p.A);
                        else if (p.A > 0) byInward.Add((inward, p.A));
                    }
                var ordered = byInward.OrderBy(b => b.Inward).ToList();
                for (int i = 1; i < ordered.Count; i++) Assert.True(ordered[i].Alpha <= ordered[i - 1].Alpha, $"{band.Name}: darker further from its wall.");
                Assert.True(ordered[0].Alpha >= ShadowSprites.Strongest * 0.7f, $"{band.Name}: dark at its wall ({ordered[0].Alpha}).");
            }
        }
    }
}
