using System.Collections.Generic;
using System.Linq;
using Simpiens.Core.Session.Layouts;
using Simpiens.Presentation;
using Simpiens.Presentation.Dressing;
using Simpiens.Simulation.World;
using Simpiens.Testing.Sessions;
using Xunit;

namespace Simpiens.Client.Tests
{
    /// <summary>
    /// The clear mask (Epic PLACES plan 4, L.3) on every shipped map:
    /// <list type="bullet">
    /// <item>every doorway, walk line and building is clear, and so is what matters;</item>
    /// <item>each zone's walk lines join its doorways;</item>
    /// <item>the same map makes the same mask;</item>
    /// <item>enough of each zone is left for scatter;</item>
    /// <item>the worn cells are the walk lines and their edges, drawn darker.</item>
    /// </list>
    /// </summary>
    public class ClearMaskTests
    {
        public static IEnumerable<object[]> Maps() => new[] { new object[] { "floor1" }, new object[] { "devmap" } };

        private static MapDefinition MapOf(string which) => which == "floor1" ? Floor1Layout.Definition : DevMapLayout.Definition;

        private static (int X, int Y) Cell(MapTileLayer tiles, Vec2 point) => (SimMath.RoundToInt(point.X - tiles.Origin.X), SimMath.RoundToInt(point.Y - tiles.Origin.Y));

        [Theory]
        [MemberData(nameof(Maps))]
        public void DoorwaysWalkLinesAndWhatMattersAreClear(string which)
        {
            var tiles = MapTileLayer.Build(MapOf(which));
            var mask = ClearMask.Build(tiles);
            var map = tiles.Map;
            Assert.NotEmpty(mask.Doorways);
            Assert.All(mask.Doorways, d => Assert.True(mask.IsClear(d.X, d.Y), $"{which}: doorway {d} is clear."));
            Assert.All(mask.Lines, l => Assert.True(mask.IsClear(l.X, l.Y), $"{which}: walk line {l} is clear."));
            foreach (var point in map.ResourceNodes.Select(n => n.Position).Concat(map.Pois.Select(p => p.Position)).Concat(map.Stations.Select(s => s.Position))
                         .Concat(map.Beds.Select(b => b.Position)).Concat(map.Venues.SelectMany(v => v.Seats)).Concat(map.Furniture.Select(f => f.Position)).Concat(map.Lairs.Select(l => l.Position)))
            {
                var (x, y) = Cell(tiles, point);
                Assert.True(mask.IsClear(x, y), $"{which}: what stands at {point} is clear.");
            }
            foreach (var tile in tiles.Tiles.Where(t => t.Kind == TileKind.Floor))
            {
                bool built = tile.Material != (byte)Simpiens.Simulation.Places.FloorMaterial.Flagstone || map.BuildingAt(tiles.CellCentre(tile.X, tile.Y)) >= 0;
                if (built) Assert.True(mask.IsClear(tile.X, tile.Y), $"{which}: a building's floor at {(tile.X, tile.Y)} is clear.");
            }
            foreach (var point in map.CaravanRoute)
            {
                var (x, y) = Cell(tiles, point);
                Assert.True(mask.IsClear(x, y), $"{which}: the caravan's road at {point} is clear.");
            }
        }

        [Fact]
        public void EachZonesWalkLinesJoinItsDoorways()
        {
            var tiles = MapTileLayer.Build(Floor1Layout.Definition);
            var mask = ClearMask.Build(tiles);
            var lines = mask.Lines.ToHashSet();
            foreach (var sector in tiles.Map.Sectors)
            {
                var doorways = mask.Doorways.Where(d => mask.SectorOf(d.X, d.Y) == sector.Id).ToList();
                if (doorways.Count == 0) continue;
                // Every doorway of the zone touches a walk line, and the zone's lines are one piece
                Assert.All(doorways, d => Assert.True(Near(lines, d, 2), $"{sector.Name}: doorway {d} meets a walk line."));
                var own = lines.Where(l => mask.SectorOf(l.X, l.Y) == sector.Id).ToHashSet();
                if (own.Count == 0) continue;
                var seen = new HashSet<(int, int)> { own.First() };
                var stack = new Stack<(int X, int Y)>(seen);
                while (stack.Count > 0)
                {
                    var (x, y) = stack.Pop();
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                            if (own.Contains((x + dx, y + dy)) && seen.Add((x + dx, y + dy))) stack.Push((x + dx, y + dy));
                }
                Assert.True(seen.Count == own.Count, $"{sector.Name}: its walk lines are one piece ({seen.Count} of {own.Count} cells joined).");
            }
        }

        [Theory]
        [MemberData(nameof(Maps))]
        public void TheSameMapMakesTheSameMask(string which)
        {
            var a = ClearMask.Build(MapTileLayer.Build(MapOf(which)));
            var b = ClearMask.Build(MapTileLayer.Build(MapOf(which)));
            Assert.Equal(a.Doorways, b.Doorways);
            Assert.Equal(a.Lines, b.Lines);
            foreach (var tile in MapTileLayer.Build(MapOf(which)).Tiles)
            {
                Assert.Equal(a.IsClear(tile.X, tile.Y), b.IsClear(tile.X, tile.Y));
                Assert.Equal(a.Wear(tile.X, tile.Y), b.Wear(tile.X, tile.Y));
            }
        }

        [Fact]
        public void EachZoneKeepsGroundForScatter()
        {
            var tiles = MapTileLayer.Build(Floor1Layout.Definition);
            var mask = ClearMask.Build(tiles);
            foreach (var sector in tiles.Map.Sectors)
            {
                var ground = tiles.Tiles.Where(t => t.Kind == TileKind.Floor && mask.IsGround(t.X, t.Y) && mask.SectorOf(t.X, t.Y) == sector.Id).ToList();
                int free = ground.Count(t => !mask.IsClear(t.X, t.Y));
                Assert.True(free * 100 >= ground.Count * 30, $"{sector.Name}: {free} of {ground.Count} cells free for scatter.");
            }
        }

        [Fact]
        public void TheWalkLinesAreWornAndDrawnDarker()
        {
            var dressing = DressingLayer.Build(MapTileLayer.Build(Floor1Layout.Definition));
            var mask = dressing.Clear;
            var lines = mask.Lines.ToHashSet();
            var tiles = dressing.Tiles.Tiles;
            int darker = 0, worn = 0;
            for (int i = 0; i < tiles.Count; i++)
            {
                var tile = tiles[i];
                int wear = mask.Wear(tile.X, tile.Y);
                Assert.Equal(lines.Contains((tile.X, tile.Y)), wear == 2);
                if (wear == 1) Assert.True(Near(lines, (tile.X, tile.Y), 1), "A cell worn a little is beside a walk line.");
                if (wear != 2 || dressing.GroundOf(i) == GroundKind.None) continue;
                worn++;
                // A worn cell is darker than its own value would be: its green channel at most the worn share of the brightest
                if (dressing.Tint(i).G <= 255 * DressingLayer.WornValue / 100 + 1) darker++;
            }
            Assert.True(worn > 100, $"{worn} worn cells of ground.");
            Assert.Equal(worn, darker);
        }

        private static bool Near(HashSet<(int X, int Y)> cells, (int X, int Y) at, int reach)
        {
            for (int dy = -reach; dy <= reach; dy++)
                for (int dx = -reach; dx <= reach; dx++)
                    if (cells.Contains((at.X + dx, at.Y + dy))) return true;
            return false;
        }
    }
}
