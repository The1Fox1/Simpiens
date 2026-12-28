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
    /// The walls' dressing (Epic PLACES plan 4, L.5): only stone walls, each by the ground of a zone it faces, about half of them dressed;
    /// only the live grounds' on a shipped map, every ground's on the review sheet; none on a map with no grounds; and each drawn with its
    /// dressed art, full and cut away, in both view modes.
    /// </summary>
    public class WallDressingTests
    {
        [Fact]
        public void AStoneWallIsDressedForAZoneItFaces()
        {
            var dressing = DressingLayer.Build(MapTileLayer.Build(Floor1Layout.Definition), everyKind: true);
            var tiles = dressing.Tiles.Tiles;
            int candidates = 0, dressed = 0;
            for (int i = 0; i < tiles.Count; i++)
            {
                var kind = dressing.WallKindOf(i);
                if (kind == GroundKind.None) { Assert.Equal(0, dressing.WallVariantOf(i)); continue; }
                Assert.Equal(TileKind.Wall, tiles[i].Kind);
                Assert.Equal((byte)Simpiens.Simulation.Places.WallMaterial.Stone, tiles[i].Material); // a building's timber is never dressed
                bool faces = false;
                for (int dy = -1; dy <= 1 && !faces; dy++)
                    for (int dx = -1; dx <= 1 && !faces; dx++)
                    {
                        byte sector = dressing.Clear.SectorOf(tiles[i].X + dx, tiles[i].Y + dy);
                        faces = sector != 0 && dressing.Clear.IsGround(tiles[i].X + dx, tiles[i].Y + dy) && dressing.Map.GroundOf(sector).Kind == kind;
                    }
                Assert.True(faces, $"The wall at {(tiles[i].X, tiles[i].Y)} is dressed as {kind}, a zone it doesn't face.");
                candidates++;
                if (dressing.WallVariantOf(i) > 0) dressed++;
            }
            Assert.True(candidates > 200, $"{candidates} stone walls face a ground.");
            Assert.InRange(dressed * 100 / candidates, DressingLayer.DressedWallShare - 12, DressingLayer.DressedWallShare + 12);
            var kinds = Enumerable.Range(0, tiles.Count).Where(i => dressing.WallVariantOf(i) > 0).Select(dressing.WallKindOf).Distinct().ToList();
            Assert.Equal(dressing.Map.Grounds.Select(g => g.Kind).Distinct().OrderBy(k => k), kinds.OrderBy(k => k)); // every ground's walls on the review sheet
        }

        [Fact]
        public void OnlyTheLiveGroundsWallsAreDressedOnAShippedMap()
        {
            var dressing = DressingLayer.Build(MapTileLayer.Build(Floor1Layout.Definition));
            var dressedKinds = Enumerable.Range(0, dressing.Tiles.Tiles.Count).Where(i => dressing.WallVariantOf(i) > 0).Select(dressing.WallKindOf).Distinct().ToList();
            Assert.NotEmpty(dressedKinds);
            Assert.All(dressedKinds, k => Assert.True(DressingTable.Get(k).Live, $"{k}'s walls are under review, yet dressed."));
            Assert.Equal(dressing.Map.Grounds.Select(g => g.Kind).Distinct().OrderBy(k => k), dressedKinds.OrderBy(k => k)); // every ground on Floor 1 is live
            var devMap = DressingLayer.Build(MapTileLayer.Build(DevMapLayout.Definition), everyKind: true);
            Assert.All(Enumerable.Range(0, devMap.Tiles.Tiles.Count), i => Assert.Equal(GroundKind.None, devMap.WallKindOf(i))); // no grounds, no dressing
        }

        [Theory]
        [InlineData("top-down")]
        [InlineData("isometric")]
        public void ADressedWallIsDrawnWithItsArt(string mode)
        {
            var catalog = mode == "isometric" ? IsometricArtTable.Catalog : TopDownArtTable.Catalog;
            var dressing = DressingLayer.Build(MapTileLayer.Build(Floor1Layout.Definition), everyKind: true);
            dressing.Resolve(catalog);
            var plain = catalog.Piece(catalog.Id(ArtKeys.TileWall), 0f);
            var plainLow = catalog.Piece(catalog.Id(ArtKeys.TileWallLow), 0f);
            for (int i = 0; i < dressing.Tiles.Tiles.Count; i++)
            {
                if (dressing.WallVariantOf(i) == 0) continue;
                if (mode == "isometric" && dressing.IsWallPillar(i)) continue; // architectural corners/doorway jambs draw stone piers (ART-4B Wave 3D)
                var kind = dressing.WallKindOf(i);
                Assert.Equal(catalog.Id(ArtKeys.WallDressed(kind, low: false, dressing.WallVariantOf(i))), dressing.Art(i));
                Assert.Equal(catalog.Id(ArtKeys.WallDressed(kind, low: true, dressing.WallVariantOf(i))), dressing.Low(i));
                var full = catalog.Piece(dressing.Art(i), 0f);
                var low = catalog.Piece(dressing.Low(i), 0f);
                Assert.Equal((plain.Width, plain.Height, plain.PivotY), (full.Width, full.Height, full.PivotY)); // it stands as the plain wall does
                Assert.Equal((plainLow.Width, plainLow.Height, plainLow.PivotY), (low.Width, low.Height, low.PivotY));
            }
        }
    }
}
