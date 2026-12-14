using System.Linq;
using Simpiens.Cognition.Social;
using Simpiens.Core.Session;
using Simpiens.Core.Session.Layouts;
using Simpiens.Hosting;
using Simpiens.Presentation.Dashboard;
using Simpiens.Simulation;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Guild;
using Simpiens.Simulation.Items;
using Simpiens.Simulation.Places;
using Xunit;

namespace Simpiens.Client.Tests
{
    /// <summary>
    /// A crawler's place in words and why a place's beauty reads as it does (Epic PLACES plan 4, W.1, D9):
    /// "At the Tavern Hall" inside a building, "In the Outpost Square" in a zone, on every card and in the dossier.
    /// </summary>
    public class PlaceTextsTests
    {
        [Fact]
        public void PlaceTextsNamesBuildingsAndZonesWithoutDoubleArticle()
        {
            var map = Floor1Layout.Definition;
            Assert.Equal("At the Tavern Hall", PlaceTexts.Of(map, new Vec2(-4f, 13f)));
            Assert.Equal("At the Bunkhouse", PlaceTexts.Of(map, new Vec2(-4f, -9f)));
            Assert.Equal("At the Barracks", PlaceTexts.Of(map, new Vec2(19f, -26f)));
            Assert.Equal("In the Outpost Square", PlaceTexts.Of(map, new Vec2(0f, 0f)));
            Assert.Equal("In the Sump", PlaceTexts.Of(map, new Vec2(-16f, -12f)));
            Assert.Equal("In the Drowned Gallery", PlaceTexts.Of(map, new Vec2(-16f, -21f)));
            Assert.Equal("In the Old Stair", PlaceTexts.Of(map, new Vec2(-30f, 12f)));
            Assert.Equal(string.Empty, PlaceTexts.Of(null, Vec2.Zero));
        }

        [Fact]
        public void BeautyReasonListsDecorAndBeautifiedFurniture()
        {
            var map = Floor1Layout.Definition;
            int tavern = IndexOfBuilding(map, Floor1Layout.TavernHall);
            int lot = IndexOfBuilding(map, Floor1Layout.SquareLot);

            Assert.Equal("Nothing here: plain", PlaceTexts.BeautyReason(map, lot, System.Array.Empty<DecorKind>(), 0));

            // Floor 1's Tavern Hall starts with 1 lantern, 1 banner, 1 rug and 2 beauty-bearing tables (beauty 2)
            var initial = new DecorKind[map.DecorSlots.Count];
            PlaceRules.FirstPieces(map, initial);
            Assert.Equal("A lantern, a banner, a rug, two tables: plain", PlaceTexts.BeautyReason(map, tavern, initial, 2));

            // Adding a torch + trophy tests irregular plurals and the pleasant band
            var decorated = new DecorKind[map.DecorSlots.Count];
            int east = IndexOfSlot(map, "tavern.decor.east");
            int west = IndexOfSlot(map, "tavern.decor.west");
            int corner = IndexOfSlot(map, "tavern.decor.corner");
            decorated[0] = DecorKind.Torch;
            decorated[west] = DecorKind.Torch;
            decorated[east] = DecorKind.Trophy;
            decorated[corner] = DecorKind.Trophy;
            Assert.Equal("Two torches, two trophies, two tables: pleasant", PlaceTexts.BeautyReason(map, tavern, decorated, 3));
            Assert.Equal("Two torches, two trophies, two tables: dreary", PlaceTexts.BeautyReason(map, tavern, decorated, -3));
        }

        [Fact]
        public void PlaceAppearsBesideDoingOnEveryCardAndInDossier()
        {
            using var sim = LocalSimulation.Create(SimulationSettings.DefaultSeed);
            sim.Respawn(OutpostSession.SessionId);
            var map = Floor1Layout.Definition;
            var model = new DashboardModel(DashboardContext.From(sim.Services));
            var manager = (SimulationManager)sim.Simulation;

            var crawler = sim.Host.CrawlerStates.First(s => !s.IsDrifter);
            var node = sim.Registry.GetEntity(crawler.AgentId);
            var insideHall = new Vec2(-4f, 13f);
            node.SetPosition(insideHall);

            // Resident card & Dossier & Inspector & Guild roster & Station artisan
            crawler.Memory.SetAffinity(WorldRegistry.PlayerEntityId, new AffinityRecord(warmth: 60, trust: 80, fear: 0, respect: 40, interactionCount: 1, lastInteractionTick: 0));
            Assert.Equal(GuildRules.Check.Ok, sim.Simulation.Guild.Recruit((IGuildHost)sim.Simulation, crawler.AgentId, 5, 0));
            model.SelectSector(Floor1Layout.SquareSectorId);
            model.SelectCrawler(crawler.AgentId);
            model.OpenGuild();
            model.Refresh();

            var resident = model.Sectors.Residents.First(r => r.CrawlerId == crawler.AgentId);
            Assert.Equal("At the Tavern Hall", resident.Place);
            Assert.EndsWith("· At the Tavern Hall", resident.Activity);
            Assert.Equal("At the Tavern Hall", model.Dossier.Place);
            Assert.Equal("At the Tavern Hall", model.Guild.Rows.First(r => r.CrawlerId == crawler.AgentId).Place);
            Assert.EndsWith("· At the Tavern Hall", model.Guild.Rows.First(r => r.CrawlerId == crawler.AgentId).Doing);

            model.PanelsVisible = false;
            model.Refresh();
            Assert.Equal("At the Tavern Hall", model.Inspector.Place);

            // Move to Outpost Square & test artisan card at the Bar
            var bar = manager.Workshops.IndexOf(StationKind.Bar);
            var barArtisan = manager.Workshops.ArtisanAt(bar);
            Assert.NotEqual(default, barArtisan);
            sim.Registry.GetEntity(barArtisan).SetPosition(insideHall);
            model.OpenStation(bar);
            model.Refresh();
            Assert.EndsWith("· At the Tavern Hall", model.Stations.ArtisanDoing);

            node.SetPosition(new Vec2(0f, 0f));
            model.PanelsVisible = true;
            model.Refresh();
            Assert.Equal("In the Outpost Square", model.Dossier.Place);
            Assert.Equal("In the Outpost Square", model.Sectors.Residents.First(r => r.CrawlerId == crawler.AgentId).Place);
        }

        private static int IndexOfBuilding(Simpiens.Simulation.World.MapDefinition map, string key)
        {
            for (int i = 0; i < map.Buildings.Count; i++) if (map.Buildings[i].Key == key) return i;
            throw new System.InvalidOperationException($"No building '{key}'.");
        }

        private static int IndexOfSlot(Simpiens.Simulation.World.MapDefinition map, string key)
        {
            for (int i = 0; i < map.DecorSlots.Count; i++) if (map.DecorSlots[i].Key == key) return i;
            throw new System.InvalidOperationException($"No decor slot '{key}'.");
        }
    }
}
