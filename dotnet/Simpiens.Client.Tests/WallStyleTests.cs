using System.Linq;
using Simpiens.Core.Session;
using Simpiens.Hosting;
using Simpiens.Presentation;
using Simpiens.Presentation.Art;
using Simpiens.Simulation;
using Xunit;

namespace Simpiens.Client.Tests
{
    /// <summary>Walls in the way (M3 design D7, plan step 1.4; producer P2: cutaway).</summary>
    public class WallStyleTests
    {
        private static WorldScene Outpost(ViewMode mode, WallStyle style)
        {
            using var sim = LocalSimulation.Create(SimulationSettings.DefaultSeed);
            sim.Respawn(OutpostSession.SessionId);
            var scene = new WorldScene { Mode = mode, WallStyle = style };
            scene.Build(sim.Host.Current.Map, TestFrames.Of(sim), 0f);
            return scene;
        }

        // A wall's sprites by its material (Epic PLACES plan 1, B.3): Floor 1's bunkhouse is timber
        private static int Sprite(string name) => SpriteSheets.World.IndexOf(BuildingSprites.All.First(s => s.Name == name));
        // A lot's foundations (Floor 1's since Epic PLACES plan 2, M.3) are a low course in every style: standing and stub alike
        private const byte Timber = (byte)Simpiens.Simulation.Places.WallMaterial.Timber, Foundations = (byte)Simpiens.Simulation.Places.WallMaterial.Foundations;
        private static int IsoSprite(string key) => IsometricArtTable.Catalog.Piece(IsometricArtTable.Catalog.Id(key), 0f).Sprite;
        private static int Standing(byte material) => material == Timber ? IsoSprite(ArtKeys.TileWallTimber) : material == Foundations ? IsoSprite(ArtKeys.TileWallFoundations) : IsoSprite(ArtKeys.TileWall);
        private static int Stub(byte material) => material == Timber ? IsoSprite(ArtKeys.TileWallLowTimber) : material == Foundations ? IsoSprite(ArtKeys.TileWallFoundations) : IsoSprite(ArtKeys.TileWallLow);
        private static int FromAbove(byte material) => material == Timber ? Sprite(BuildingSprites.TimberWall) : material == Foundations ? Sprite(BuildingSprites.Foundations) : SpriteSheets.World.IndexOf(ProceduralSprites.WallSprite);

        // A stone wall dressed for its zone's ground (Epic PLACES plan 4, L.5) is drawn as its dressed variant, standing or cut away as the plain one;
        // architectural corners/doorway jambs draw their stone or timber pillar in isometric (ART-4B Wave 3D).
        private static int Dressed(WorldScene scene, int tile, WallShape shape)
            => SpriteSheets.World.IndexOf(WallSprites.Get(scene.Dressing.WallKindOf(tile), shape, scene.Dressing.WallVariantOf(tile)));
        private static int Standing(WorldScene scene, int tile)
        {
            byte mat = scene.Tiles.Tiles[tile].Material;
            if (scene.Dressing.IsWallPillar(tile))
            {
                if (mat == (byte)Simpiens.Simulation.Places.WallMaterial.Stone) return IsoSprite(ArtKeys.TileWallStonePillar);
                if (mat == Timber) return IsoSprite(ArtKeys.TileWallTimberPillar);
            }
            return scene.Dressing.WallVariantOf(tile) > 0 ? Dressed(scene, tile, WallShape.Full) : Standing(mat);
        }
        private static int Stub(WorldScene scene, int tile)
        {
            byte mat = scene.Tiles.Tiles[tile].Material;
            if (scene.Dressing.IsWallPillar(tile))
            {
                if (mat == (byte)Simpiens.Simulation.Places.WallMaterial.Stone) return IsoSprite(ArtKeys.TileWallLowStonePillar);
                if (mat == Timber) return IsoSprite(ArtKeys.TileWallLowTimberPillar);
            }
            return scene.Dressing.WallVariantOf(tile) > 0 ? Dressed(scene, tile, WallShape.Low) : Stub(mat);
        }
        private static int FromAbove(WorldScene scene, int tile) => scene.Dressing.WallVariantOf(tile) > 0 ? Dressed(scene, tile, WallShape.Flat) : FromAbove(scene.Tiles.Tiles[tile].Material);

        private static (int Full, int Low) Walls(WorldScene scene)
        {
            var walls = Enumerable.Range(0, scene.Items.Count).Select(i => scene.Items[i]).Where(i => DrawSortKey.Role(i.SortKey) == DrawRole.Wall).ToList();
            var standing = new[] { IsoSprite(ArtKeys.TileWall), IsoSprite(ArtKeys.TileWallTimber), IsoSprite(ArtKeys.TileWallStonePillar), IsoSprite(ArtKeys.TileWallTimberPillar) }
                .Concat(WallSprites.All.Where(w => w.Name.StartsWith("Wall_Full_")).Select(SpriteSheets.World.IndexOf)).ToArray();
            var stubs = new[] { IsoSprite(ArtKeys.TileWallLow), IsoSprite(ArtKeys.TileWallLowTimber), IsoSprite(ArtKeys.TileWallLowStonePillar), IsoSprite(ArtKeys.TileWallLowTimberPillar) }
                .Concat(WallSprites.All.Where(w => w.Name.StartsWith("Wall_Low_")).Select(SpriteSheets.World.IndexOf)).ToArray();
            return (walls.Count(w => standing.Contains(w.SpriteIndex)), walls.Count(w => stubs.Contains(w.SpriteIndex)));
        }

        private static int TileAt(WorldScene scene, float x, float y)
        {
            var tiles = scene.Tiles;
            return Enumerable.Range(0, tiles.Tiles.Count).Single(i => tiles.Tiles[i].Kind == TileKind.Wall && tiles.CellCentre(tiles.Tiles[i].X, tiles.Tiles[i].Y) == new Vec2(x, y));
        }

        [Fact]
        public void TheCutawayKeepsExactlyTheWallsWithNoFloorBehindThem()
        {
            var scene = Outpost(ViewMode.Isometric, WallStyle.Cutaway);
            var tiles = scene.Tiles;
            var walls = Enumerable.Range(0, scene.Items.Count).Select(i => scene.Items[i]).Where(i => DrawSortKey.Role(i.SortKey) == DrawRole.Wall).ToList();
            int standing = 0;
            foreach (int i in Enumerable.Range(0, tiles.Tiles.Count).Where(i => tiles.Tiles[i].Kind == TileKind.Wall))
            {
                var tile = tiles.Tiles[i];
                var centre = tiles.CellCentre(tile.X, tile.Y);
                var item = walls.Single(w => w.X == centre.X && w.Y == centre.Y);
                // Behind, in the fixed isometric view (depth x + y): the cells one step down in x, in y, or both
                bool floorBehind = tiles.IsFloor(tile.X - 1, tile.Y) || tiles.IsFloor(tile.X, tile.Y - 1) || tiles.IsFloor(tile.X - 1, tile.Y - 1);
                Assert.Equal(floorBehind ? Stub(scene, i) : Standing(scene, i), item.SpriteIndex);
                if (!floorBehind) standing++;
            }
            Assert.InRange(standing, 1, walls.Count - 1); // the far walls stand, the rest are stubs
        }

        [Fact]
        public void FullAndLowAreEveryWallAlikeAndTopDownIsUnchanged()
        {
            var full = Walls(Outpost(ViewMode.Isometric, WallStyle.Full));
            var low = Walls(Outpost(ViewMode.Isometric, WallStyle.Low));
            Assert.Equal(0, full.Low);
            Assert.Equal(0, low.Full);
            Assert.Equal(full.Full, low.Low);

            foreach (WallStyle style in new[] { WallStyle.Cutaway, WallStyle.Full, WallStyle.Low })
            {
                var scene = Outpost(ViewMode.TopDown, style);
                Assert.All(Enumerable.Range(0, scene.Items.Count).Select(i => scene.Items[i]).Where(i => DrawSortKey.Role(i.SortKey) == DrawRole.Wall),
                    w => Assert.Equal(FromAbove(scene, TileAt(scene, w.X, w.Y)), w.SpriteIndex));
            }
        }

        [Fact]
        public void TheCKeyCyclesTheWallStyles()
        {
            var ui = UiDriver.Start();
            Assert.Equal(WallStyle.Cutaway, ui.Game.World.Scene.WallStyle);
            foreach (var next in new[] { WallStyle.Full, WallStyle.Low, WallStyle.Cutaway })
            {
                ui.Script.Keys = new KeyInput { WallStylePressed = true };
                ui.Frame();
                ui.Script.Keys = default;
                Assert.Equal(next, ui.Game.World.Scene.WallStyle);
            }
        }
    }
}
