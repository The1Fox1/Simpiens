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
    /// The ground (Epic PLACES plan 4, L.1; the living floor's first layer): each zone's floor drawn as its ground's variants, picked by a
    /// hash of the cell and flipped at random, its value moved by a slow noise; the same map dressed the same on every build; a building's
    /// floor keeping its material; a map with no ground lines (the Dev Map) drawn exactly as before.
    /// </summary>
    public class GroundTests
    {
        [Fact]
        public void EveryZoneOfFloorOneDrawsItsGround()
        {
            var dressing = DressingLayer.Build(MapTileLayer.Build(Floor1Layout.Definition));
            var map = dressing.Map;
            var tiles = dressing.Tiles.Tiles;
            var seen = new HashSet<GroundKind>();
            for (int i = 0; i < tiles.Count; i++)
            {
                var tile = tiles[i];
                if (tile.Kind != TileKind.Floor) { Assert.Equal(GroundKind.None, dressing.GroundOf(i)); continue; }
                var centre = dressing.Tiles.CellCentre(tile.X, tile.Y);
                bool building = tile.Material != (byte)Simpiens.Simulation.Places.FloorMaterial.Flagstone;
                if (building || !MapTileLayer.TryGetSectorIndex(map, centre, out int sector)) { Assert.Equal(GroundKind.None, dressing.GroundOf(i)); continue; }
                Assert.Equal(map.GroundOf(map.Sectors[sector].Id).Kind, dressing.GroundOf(i));
                seen.Add(dressing.GroundOf(i));
            }
            Assert.Equal(map.Grounds.Select(g => g.Kind).Distinct().OrderBy(k => k), seen.OrderBy(k => k));
        }

        [Fact]
        public void TheSameMapIsDressedTheSame()
        {
            var a = DressingLayer.Build(MapTileLayer.Build(Floor1Layout.Definition));
            var b = DressingLayer.Build(MapTileLayer.Build(Floor1Layout.Definition));
            for (int i = 0; i < a.Tiles.Tiles.Count; i++)
            {
                Assert.Equal(a.VariantOf(i), b.VariantOf(i));
                Assert.Equal(a.Flip(i), b.Flip(i));
                Assert.Equal(a.Tint(i), b.Tint(i));
            }
        }

        [Fact]
        public void VariantsSpreadAndFeaturesGather()
        {
            var dressing = DressingLayer.Build(MapTileLayer.Build(Floor1Layout.Definition));
            var grounded = Enumerable.Range(0, dressing.Tiles.Tiles.Count).Where(i => dressing.GroundOf(i) != GroundKind.None).ToList();
            Assert.True(grounded.Count > 1500, $"Floor 1 has {grounded.Count} cells of ground.");
            var byVariant = grounded.GroupBy(dressing.VariantOf).ToDictionary(g => g.Key, g => g.Count());
            Assert.Equal(GroundSprites.Variants, byVariant.Count); // every variant drawn somewhere
            int featured = grounded.Count(i => dressing.VariantOf(i) >= GroundSprites.PlainVariants);
            Assert.InRange(featured * 100 / grounded.Count, 3, 25); // a feature now and then, not everywhere
            int flipped = grounded.Count(dressing.Flip);
            Assert.InRange(flipped * 100 / grounded.Count, 35, 65);
            var values = grounded.Select(i => dressing.Tint(i).G).Distinct().Count();
            Assert.True(values >= 12, $"The ground's value varies over the floor ({values} values).");
            Assert.All(grounded, i => Assert.InRange(dressing.Tint(i).G, (byte)(DressingLayer.DarkestValue * DressingLayer.DangerLean.G * DressingLayer.WornValue / 100f - 2), (byte)255)); // at darkest a worn cell of a hazard
        }

        [Fact]
        public void AMapWithNoGroundsDrawsAsBefore()
        {
            var layer = MapTileLayer.Build(DevMapLayout.Definition);
            var dressing = DressingLayer.Build(layer);
            foreach (var catalog in new[] { TopDownArtTable.Catalog, IsometricArtTable.Catalog })
            {
                dressing.Resolve(catalog);
                for (int i = 0; i < layer.Tiles.Count; i++)
                {
                    var tile = layer.Tiles[i];
                    Assert.Equal(GroundKind.None, dressing.GroundOf(i));
                    Assert.False(dressing.Flip(i));
                    Assert.Equal(Rgba32.From(tile.Tint), dressing.Tint(i));
                    if (tile.Kind == TileKind.Floor) Assert.Equal(catalog.Id(ArtKeys.TileFloorOf((Simpiens.Simulation.Places.FloorMaterial)tile.Material)), dressing.Art(i));
                }
            }
        }

        [Theory]
        [InlineData("top-down")]
        [InlineData("isometric")]
        public void AGroundCellDrawsItsGroundsVariant(string mode)
        {
            var catalog = mode == "isometric" ? IsometricArtTable.Catalog : TopDownArtTable.Catalog;
            var dressing = DressingLayer.Build(MapTileLayer.Build(Floor1Layout.Definition));
            dressing.Resolve(catalog);
            for (int i = 0; i < dressing.Tiles.Tiles.Count; i++)
            {
                if (dressing.GroundOf(i) == GroundKind.None) continue;
                Assert.Equal(catalog.Id(ArtKeys.Ground(dressing.GroundOf(i), dressing.VariantOf(i))), dressing.Art(i));
            }
            foreach (var kind in GroundSprites.Kinds)
                for (int v = 0; v < GroundSprites.Variants; v++)
                {
                    var piece = catalog.Piece(catalog.Id(ArtKeys.Ground(kind, v)), 0f);
                    var floor = catalog.Piece(catalog.Id(ArtKeys.TileFloor), 0f);
                    Assert.Equal((floor.Width, floor.Height), (piece.Width, piece.Height)); // a ground tile covers its cell as the floor's does
                }
        }
    }
}
