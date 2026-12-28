using System;
using System.IO;
using System.Linq;
using Simpiens.Entities;
using Simpiens.Core.Session;
using Simpiens.Hosting;
using Simpiens.Presentation;
using Simpiens.Presentation.Art;
using Simpiens.Simulation;
using Xunit;

namespace Simpiens.Client.Tests
{
    /// <summary>The isometric placeholders and their art catalogue (M3 design D5, plan step 1.2; graphics V2).</summary>
    public class IsometricArtTests
    {
        private static readonly ArtCatalog Art = IsometricArtTable.Catalog;

        [Fact]
        public void FloorTilesMeetWithNoGapAndNoOverlap()
        {
            // A 5x5 patch of floor placed by the projection at zoom 1: each pixel is covered at most once, and around
            // the middle cell (whose neighbours fill its corners) every pixel is covered
            var projection = ViewMode.Isometric.Projection;
            int canvasW = IsometricSprites.TileWidth * 5, canvasH = IsometricSprites.TileHeight * 6;
            var view = new View(projection, new ViewCamera(new Vec2(2f, 2f), projection.ArtPixelsPerUnit, canvasW, canvasH)).SnappedToPixels();
            var floor = Art.Tile(TileKind.Floor);
            var sprite = IsometricSprites.Floor;
            var coverage = new int[canvasW * canvasH];
            for (int cy = 0; cy < 5; cy++)
            {
                for (int cx = 0; cx < 5; cx++)
                {
                    var quad = ScreenQuad.Of(new DrawItem { X = cx, Y = cy, Width = floor.Width, Height = floor.Height, PivotX = floor.PivotX, PivotY = floor.PivotY }, view);
                    int left = (int)MathF.Round(quad.Left), top = (int)MathF.Round(quad.Top);
                    Assert.Equal(quad.Left, left, 3); // whole pixels at zoom 1
                    Assert.Equal(quad.Top, top, 3);
                    for (int y = 0; y < sprite.Height; y++)
                        for (int x = 0; x < sprite.Width; x++)
                            if (sprite.Pixels[y * sprite.Width + x].A > 0) coverage[(top + y) * canvasW + left + x]++;
                }
            }
            Assert.True(coverage.Max() == 1, "two floor tiles share a pixel");
            var centre = view.WorldToScreen(new Vec2(2f, 2f));
            int halfW = IsometricSprites.TileWidth / 2, halfH = IsometricSprites.TileHeight / 2;
            for (int y = (int)centre.Y - halfH; y < (int)centre.Y + halfH; y++)
                for (int x = (int)centre.X - halfW; x < (int)centre.X + halfW; x++)
                    Assert.True(coverage[y * canvasW + x] == 1, $"a gap at {x}, {y}");
        }

        [Fact]
        public void StandingThingsStandOnTheirFeetAndNothingIsWiderThanACell()
        {
            int cell = IsometricSprites.TileWidth;
            var pose = new CrawlerPose(AgentVisualState.Idle, 0, 0f, 1f, 1f);
            foreach (var piece in new[] { Art.Tile(TileKind.Wall), Art.LowWall, Art.Bunk, Art.Hearth(0f), Art.Resource(Simpiens.Simulation.Economy.ItemType.IronOre), Art.Crawler(pose) })
            {
                Assert.True(piece.Width <= cell, $"a piece {piece.Width} wide");
                Assert.True(piece.PivotY > 0.5f, "standing things hang above their point");
                Assert.Equal(DrawSheet.World, piece.Sheet);
            }
            Assert.Equal(15f / 16f, Art.Crawler(pose).PivotY); // the bottom of its feet, row 14
            // A wall block's pivot is its footprint's centre: the cell's diamond, at the bottom of the block
            var wall = Art.Tile(TileKind.Wall);
            Assert.Equal(IsometricSprites.WallRise + IsometricSprites.TileHeight / 2, wall.PivotY * wall.Height, 3);
            foreach (var flat in new[] { Art.Tile(TileKind.Floor), Art.Tile(TileKind.Rock), Art.SelectionRing, Art.CrawlerShadow })
                Assert.Equal((0.5f, 0.5f), (flat.PivotX, flat.PivotY));
        }

        [Fact]
        public void EveryCrawlerStateHasFramesInBothArtSets()
        {
            // Review R5: a new AgentVisualState without frames would draw as another
            foreach (AgentVisualState state in Enum.GetValues(typeof(AgentVisualState)))
            {
                for (int frame = 0; frame < 2; frame++)
                {
                    var sprite = ProceduralSprites.GetAgentSprite(state, frame);
                    Assert.NotNull(sprite);
                    var pose = new CrawlerPose(state, frame, 0f, 1f, 1f);
                    Assert.Same(sprite, SpriteSheets.World[TopDownArtTable.Catalog.Crawler(pose).Sprite]);
                    Assert.Same(sprite, SpriteSheets.World[Art.Crawler(pose).Sprite]);
                }
            }
        }

        [Fact]
        public void TheIsometricOutpostDrawsFromOneSheetBesideTheFog()
        {
            using var sim = LocalSimulation.Create(SimulationSettings.DefaultSeed);
            sim.Respawn(OutpostSession.SessionId);
            var scene = new WorldScene { Mode = ViewMode.Isometric };
            scene.Build(sim.Host.Current.Map, TestFrames.Of(sim), 0f);
            var items = Enumerable.Range(0, scene.Items.Count).Select(i => scene.Items[i]).ToList();
            Assert.All(items, i => Assert.Contains(i.Sheet, new[] { DrawSheet.World, DrawSheet.Fog }));
            int isoWallSprite = IsometricArtTable.Catalog.Piece(IsometricArtTable.Catalog.Id(ArtKeys.TileWall), 0f).Sprite;
            Assert.Contains(items, i => i.SpriteIndex == isoWallSprite);
            Assert.All(items.Where(i => i.Sheet == DrawSheet.World), i => Assert.InRange(i.SpriteIndex, 0, SpriteSheets.World.Count - 1));
        }

        [Fact]
        public void TheWorldSheetHoldsThe16x16ArtThenThePlaceholdersThenTheMissingArtThenTheItemsThenTheWornThenTheHazardsThenTheCaravanThenTheCreaturesThenTheShotsThenTheBadgesThenTheActivitiesThenTheBuildingsThenTheFurnitureThenTheHallsStationsThenTheDecorThenTheGroundsThenTheShadowsThenTheScatterThenTheWallsThenTheAmbientLifeThenTheBodies()
        {
            var world = SpriteSheets.World;
            int missing = ProceduralSprites.All.Count + IsometricSprites.All.Count;
            int hazards = missing + 1 + ItemSprites.World.Count + WornSprites.All.Count;
            int caravan = hazards + HazardSprites.All.Count; // the hazards' animations (Epic 10 Part 2, D69)
            int creatures = caravan + CaravanSprites.All.Count; // the caravan (D70)
            int shots = creatures + CreatureSprites.All.Count; // the creatures (Epic 10 Part 3, K2.5)
            int effects = shots + ShotSprites.All.Count; // shots in flight (K8.4a)
            int bars = effects + EffectSprites.All.Count; // combat & world juice effects (Epic ATMOSPHERE, ATM-2)
            int gates = bars + BarSprites.All.Count; // a boss's health bar (K10.5b)
            int badges = gates + GateSprites.All.Count; // the descent gate (K10.5c)
            int activities = badges + BadgeSprites.All.Count; // a guild member's role badge (Epic 11, S5.8)
            int buildings = activities + ActivitySprites.All.Count; // what a crawler is doing (Epic LIFE-1 plan 3, V.4)
            int furniture = buildings + BuildingSprites.All.Count; // buildings' walls, floors and signs (Epic PLACES plan 1, B.3–B.4)
            int hall = furniture + FurnitureSprites.All.Count; // furniture (F.5)
            int decor = hall + HallSprites.All.Count; // the tavern hall's kitchen and barrel (Epic PLACES plan 2, V.1)
            int grounds = decor + DecorSprites.All.Count; // decor (Epic PLACES plan 4, E.1)
            int shadows = grounds + GroundSprites.All.Count; // the grounds' tiles and fringes (L.1–L.2)
            int scatter = shadows + ShadowSprites.All.Count; // the walls' foot shadows (L.2)
            int walls = scatter + ScatterSprites.All.Count; // the scatter (L.4)
            int ambient = walls + WallSprites.All.Count; // the walls dressed (L.5)
            int landmarks = ambient + AmbientSprites.All.Count; // ambient life's motes and smoke (L.6)
            int fauna = landmarks + LandmarkSprites.All.Count; // set pieces (L.7)
            int baked = fauna + AmbientFaunaSprites.All.Count; // ambient fauna (Epic LIFE-3, L8.4); BodySlots moved to DrawSheet.Bodies (ART-4A)
            for (int i = 0; i < AmbientFaunaSprites.All.Count; i++) Assert.Same(AmbientFaunaSprites.All[i], world[fauna + i]);
            for (int i = 0; i < LandmarkSprites.All.Count; i++) Assert.Same(LandmarkSprites.All[i], world[landmarks + i]);
            for (int i = 0; i < AmbientSprites.All.Count; i++) Assert.Same(AmbientSprites.All[i], world[ambient + i]);
            for (int i = 0; i < WallSprites.All.Count; i++) Assert.Same(WallSprites.All[i], world[walls + i]);
            for (int i = 0; i < ScatterSprites.All.Count; i++) Assert.Same(ScatterSprites.All[i], world[scatter + i]);
            for (int i = 0; i < ShadowSprites.All.Count; i++) Assert.Same(ShadowSprites.All[i], world[shadows + i]);
            for (int i = 0; i < GroundSprites.All.Count; i++) Assert.Same(GroundSprites.All[i], world[grounds + i]);
            for (int i = 0; i < BuildingSprites.All.Count; i++) Assert.Same(BuildingSprites.All[i], world[buildings + i]);
            for (int i = 0; i < FurnitureSprites.All.Count; i++) Assert.Same(FurnitureSprites.All[i], world[furniture + i]);
            for (int i = 0; i < HallSprites.All.Count; i++) Assert.Same(HallSprites.All[i], world[hall + i]);
            for (int i = 0; i < DecorSprites.All.Count; i++) Assert.Same(DecorSprites.All[i], world[decor + i]);
            for (int i = 0; i < BadgeSprites.All.Count; i++) Assert.Same(BadgeSprites.All[i], world[badges + i]);
            for (int i = 0; i < ActivitySprites.All.Count; i++) Assert.Same(ActivitySprites.All[i], world[activities + i]);
            for (int i = 0; i < BarSprites.All.Count; i++) Assert.Same(BarSprites.All[i], world[bars + i]);
            for (int i = 0; i < GateSprites.All.Count; i++) Assert.Same(GateSprites.All[i], world[gates + i]);
            for (int i = 0; i < ShotSprites.All.Count; i++) Assert.Same(ShotSprites.All[i], world[shots + i]);
            for (int i = 0; i < EffectSprites.All.Count; i++) Assert.Same(EffectSprites.All[i], world[effects + i]);
            for (int i = 0; i < HazardSprites.All.Count; i++) Assert.Same(HazardSprites.All[i], world[hazards + i]);
            for (int i = 0; i < CaravanSprites.All.Count; i++) Assert.Same(CaravanSprites.All[i], world[caravan + i]);
            for (int i = 0; i < CreatureSprites.All.Count; i++) Assert.Same(CreatureSprites.All[i], world[creatures + i]);
            Assert.Equal(baked + Simpiens.Presentation.Art.Baked.BakedSprites.Pack.WorldSprites.Count, world.Count);
            Assert.Same(MissingArt.Sprite, world[missing]);
            for (int i = 0; i < ItemSprites.World.Count; i++) Assert.Same(ItemSprites.World[i], world[missing + 1 + i]);
            for (int i = 0; i < WornSprites.All.Count; i++) Assert.Same(WornSprites.All[i], world[missing + 1 + ItemSprites.World.Count + i]);
            Assert.Equal(Simpiens.Presentation.Art.People.BodySlots.All.Count, SpriteSheets.Bodies.Count);
            for (int i = 0; i < Simpiens.Presentation.Art.People.BodySlots.All.Count; i++) Assert.Same(Simpiens.Presentation.Art.People.BodySlots.All[i], SpriteSheets.Bodies[i]);
            for (int i = 0; i < Simpiens.Presentation.Art.Baked.BakedSprites.Pack.WorldSprites.Count; i++) Assert.Same(Simpiens.Presentation.Art.Baked.BakedSprites.Pack.WorldSprites[i], world[baked + i]);
            for (int i = 0; i < ProceduralSprites.All.Count; i++) Assert.Same(ProceduralSprites.All[i], world[i]);
            for (int i = 0; i < IsometricSprites.All.Count; i++) Assert.Same(IsometricSprites.All[i], world[ProceduralSprites.All.Count + i]);
        }
    }
}
