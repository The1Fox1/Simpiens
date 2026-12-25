using System;
using System.Linq;
using Simpiens.Core.Session;
using Simpiens.Entities;
using Simpiens.Hosting;
using Simpiens.Presentation;
using Simpiens.Presentation.Art;
using Simpiens.Simulation;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Spatial;
using Xunit;

namespace Simpiens.Client.Tests
{
    /// <summary>
    /// Art catalogues (M3 design D4, plan step 1.1; graphics V2): the scene draws what its view mode's catalogue says
    /// (sprite, size, pivot) and where the projection says, deciding neither itself.
    /// </summary>
    public class ArtSetTests
    {
        /// <summary>
        /// A catalogue whose every row is recognisable by its size: mark m (100 and up) is m/10 by m/5 art pixels, with
        /// its pivot on its feet. The sprites are real (any will do); the marks are what the test reads back.
        /// </summary>
        private static ArtCatalog Marked()
        {
            var art = new ArtCatalog.Builder("marked") { NameOffset = new Vec2(0.25f, 0f), NameHeight = 1.5f };
            void Row(string key, int mark, int frames = 1)
            {
                var sprites = new string[frames];
                for (int f = 0; f < frames; f++) sprites[f] = "Map_Floor";
                art.Add(key, DrawSheet.World, sprites, mark / 10f, mark / 5f, pivotY: 1f);
            }
            Row(ArtKeys.TileFloor, 100);
            Row(ArtKeys.TileRock, 101);
            Row(ArtKeys.TileWall, 102);
            Row(ArtKeys.TileWallLow, 102); // top-down's: the wall
            Row(ArtKeys.TileWallTimber, 102); // a building's walls and floors, marked as the zone's (Epic PLACES plan 1, B.3)
            Row(ArtKeys.TileWallLowTimber, 102);
            Row(ArtKeys.TileWallFoundations, 102);
            for (int v = 0; v < BuildingSprites.PlankVariants; v++) Row(ArtKeys.TileFloorPlanksVariant(v), 100);
            Row(ArtKeys.TileFloorBare, 100);
            foreach (var kind in GroundSprites.Kinds) // the grounds' tiles (Epic PLACES plan 4, L.1), marked as the floor
                for (int v = 0; v < GroundSprites.Variants; v++) Row(ArtKeys.Ground(kind, v), 100);
            foreach (var kind in GroundSprites.Kinds) // their fringes (L.2), marked as the floor
                for (int side = 0; side < 4; side++) Row(ArtKeys.Fringe(kind, (FloorSide)side), 100);
            for (int side = 0; side < 4; side++) Row(ArtKeys.WallFoot((FloorSide)side), 100); // the walls' foot shadows (L.2), marked as the floor
            foreach (var kind in GroundSprites.Kinds) // the walls dressed (L.5), marked as walls
                for (int v = 1; v <= WallSprites.Variants; v++) { Row(ArtKeys.WallDressed(kind, false, v), 102); Row(ArtKeys.WallDressed(kind, true, v), 102); }
            for (int size = 0; size < AmbientSprites.SmokeSizes; size++) Row(ArtKeys.Smoke(size), 111); // ambient life (L.6), marked as props
            foreach (var kind in GroundSprites.Kinds)
                for (int v = 0; v < AmbientSprites.MoteVariants; v++) Row(ArtKeys.Mote(kind, v), 111);
            Row(ArtKeys.FaunaFirefly, 111, frames: 2); // ambient fauna (Epic LIFE-3, L8.4), marked as props
            Row(ArtKeys.FaunaMoth, 111, frames: 2);
            Row(ArtKeys.FaunaMouse, 111, frames: 2);
            foreach (var kind in GroundSprites.Kinds) // the scatter (L.4), marked as a prop
                foreach (var look in ScatterSprites.LooksOf(kind))
                    for (int v = 0; v < look.Variants; v++) Row(ArtKeys.Scatter(kind, look.Class, v), 111);
            foreach (var row in Simpiens.Simulation.World.LandmarkTable.All) Row(ArtKeys.Landmark(row.ArtKey), 111); // set pieces (L.7), marked as props
            Row(ArtKeys.DecorSign, 111); // a building's sign (B.4), marked as a prop
            foreach (var row in Simpiens.Simulation.Places.FurnitureTable.All) if (row.Beds.Count == 0) Row(ArtKeys.Furniture(row.ArtKey), 111); // furniture (F.5), marked as a prop
            foreach (var row in Simpiens.Simulation.Places.DecorTable.All) Row(ArtKeys.Decor(row.ArtKey), 111); // decor (Epic PLACES plan 4, E.1), marked as a prop
            Row(ArtKeys.Missing, 109); // never drawn on a shipped map
            Row(ArtKeys.Node("ration"), 110);
            Row(ArtKeys.Node("iron-ore"), 110);
            Row(ArtKeys.Node("medicinal-herb"), 110);
            Row(ArtKeys.Node("glowstone"), 110);
            Row(ArtKeys.PropHearth, 111, frames: 2);
            Row(ArtKeys.PropBunk, 112);
            foreach (AgentVisualState state in Enum.GetValues(typeof(AgentVisualState))) Row(ArtKeys.Crawler(state), 113, frames: 2);
            Row(ArtKeys.SelectionRing, 114);
            Row(ArtKeys.CrawlerShadow, 115);
            return art.Build();
        }

        [Fact]
        public void TheSceneDrawsWhatItsCatalogueSays()
        {
            using var sim = LocalSimulation.Create(SimulationSettings.DefaultSeed);
            sim.Respawn(OutpostSession.SessionId);
            var frames = TestFrames.Of(sim);
            var crawler = sim.Registry.ActiveEntities.First(e => e.Type == EntityType.Pawn && sim.Sectors.IsExplored(sim.Sectors.GetSectorAt(e.Position).Id));
            var selection = new WorldSelection(frames);
            selection.SelectCrawler(crawler.Id, follow: false);

            var scene = new WorldScene { Mode = new ViewMode("marked", TopDownProjection.Instance, Marked()) };
            scene.Build(sim.Host.Current.Map, frames, 0f, selection);

            // A rug lies on the floor at its footprint, not the catalogue's size (Epic PLACES plan 4, E.2)
            var map = sim.Host.Current.Map;
            var floor = Enumerable.Range(0, scene.Items.Count).Select(i => scene.Items[i]).Where(i => i.Sheet == DrawSheet.World && i.OnFloor).ToList();
            var rugs = map.DecorSlots.Where(s => s.Piece != Simpiens.Simulation.Places.DecorKind.None && Simpiens.Simulation.Places.DecorTable.Get(s.Piece).LiesFlat
                && scene.Fog.Visibility(s.Position, 0f) > 0f).Select(s => s.FootprintOf(s.Piece)).ToList();
            Assert.NotEmpty(rugs);
            Assert.Equal(rugs.Select(r => (r.Center.X, r.Center.Y, r.Width, r.Height)).OrderBy(r => r).ToList(), floor.Select(i => (i.X, i.Y, i.Width, i.Height)).OrderBy(r => r).ToList());

            var items = Enumerable.Range(0, scene.Items.Count).Select(i => scene.Items[i]).Where(i => i.Sheet == DrawSheet.World && !i.OnFloor).ToList();
            Assert.NotEmpty(items);
            var marks = items.Select(item =>
            {
                int mark = (int)MathF.Round(item.Width * 10f);
                Assert.InRange(mark, 100, 115);
                Assert.Equal((mark / 10f, mark / 5f, 0.5f, 1f), (item.Width, item.Height, item.PivotX, item.PivotY));
                return mark;
            }).ToHashSet();
            // Floor and wall tiles; Floor 1 has no rock tiles since Epic 10 G2 (the rock became the hazard sectors)
            foreach (int mark in new[] { 100, 102, 110, 111, 112, 113, 114, 115 }) Assert.Contains(mark, marks);
            Assert.DoesNotContain(109, marks); // nothing on Floor 1 lacks art

            var name = scene.Labels.Single(l => l.Kind == LabelKind.Name);
            Assert.True(selection.TryGetCrawlerPosition(out var at));
            Assert.Equal(at + new Vec2(0.25f, 0f), name.At);
            Assert.Equal(1.5f, name.Height);
        }

        [Fact]
        public void TopDownsArtIsUnitysSizesCentredOnTheirPoints()
        {
            var art = TopDownArtTable.Catalog;
            Assert.Equal((16f, 16f, 0.5f, 0.5f), Shape(art.Tile(TileKind.Wall)));
            Assert.Equal((12.8f, 12.8f, 0.5f, 0.5f), Shape(art.Resource(ItemType.IronOre)));
            Assert.Equal((14.4f, 14.4f, 0.5f, 0.5f), Shape(art.Bunk));
            Assert.Equal((14.4f, 14.4f, 0.5f, 0.5f), Shape(art.SelectionRing));
            Assert.True(art.CrawlerShadow.IsNone);
            Assert.Equal(new Vec2(0f, 0.65f), art.NameOffset);
            Assert.Equal(0f, art.NameHeight);
        }

        private static (float, float, float, float) Shape(ArtPiece piece) => (piece.Width, piece.Height, piece.PivotX, piece.PivotY);
    }
}
