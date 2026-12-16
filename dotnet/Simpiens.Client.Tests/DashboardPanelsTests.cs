using System.Linq;
using Simpiens.Core.Session.Layouts;
using Simpiens.Presentation;
using Simpiens.Simulation.Spatial;
using Xunit;

namespace Simpiens.Client.Tests
{
    /// <summary>The Tab dashboard (Epic CLIENT M2.6): its three panels, in step with the map, driven with the scripted pointer.</summary>
    public class DashboardPanelsTests
    {
        private const int Width = 1280, Height = 720;

        private static Vec2 Centre(Gum.Wireframe.GraphicalUiElement element)
            => new Vec2(element.AbsoluteLeft + element.AbsoluteWidth * 0.5f, element.AbsoluteTop + element.AbsoluteHeight * 0.5f);

        private static Vec2 Centre(Gum.Forms.Controls.FrameworkElement control)
            => new Vec2(control.AbsoluteLeft + control.ActualWidth * 0.5f, control.AbsoluteTop + control.ActualHeight * 0.5f);

        [Fact]
        public void TheGameStartsOnTheMapAndThePanelsKeepClicksOffTheMap()
        {
            var ui = UiDriver.Start(width: Width, height: Height);
            var game = ui.Game;
            Assert.False(game.Session.DashboardModel.PanelsVisible, "The game starts on the map view.");
            Assert.False(game.Play.Dashboard.Panels.IsShown);
            game.Play.Dashboard.TogglePanels();
            ui.Frame();
            Assert.True(game.Session.DashboardModel.PanelsVisible);
            Assert.True(game.Play.Dashboard.Panels.IsShown);
            Assert.Equal(game.Session.Simulation.Sectors.All.Count, game.Play.Dashboard.Panels.SectorCards.Count(c => c.Root.Visible));

            var crawler = game.Session.Simulation.Registry.ActiveEntities.First(e => e.Type == EntityType.Pawn);
            ui.Click(game.World.View.WorldToScreen(crawler.Position));
            Assert.Equal(default, game.Session.Selection.SelectedCrawler);
            Assert.True(game.Ui.PointerOverUi);
        }

        [Fact]
        public void ASectorAndAResidentPickedHereAreSelectedOnTheMap()
        {
            var ui = UiDriver.Start(width: Width, height: Height);
            var game = ui.Game;
            game.Play.Dashboard.TogglePanels();
            ui.Frame();
            var panels = game.Play.Dashboard.Panels;

            var gate = panels.SectorCards.First(c => c.SectorId == Floor1Layout.RoadGateSectorId);
            ui.Click(Centre(gate.Root));
            Assert.Equal("ROAD GATE", panels.SectorTitle);
            Assert.True(gate.Selected);
            Assert.Equal(Floor1Layout.RoadGateSectorId, game.Session.Selection.SelectedSector);
            Assert.Equal(12, panels.ResidentsShown);

            var resident = panels.ResidentCards[3];
            ui.Click(Centre(resident.Root));
            Assert.Equal(resident.CrawlerId, game.Session.Selection.SelectedCrawler);
            Assert.True(game.Session.Selection.Following, "Back on the map, the camera follows the dossier's crawler.");
            Assert.True(panels.DossierShown);
            var agent = game.Session.Simulation.Registry.GetEntity(resident.CrawlerId).Agent;
            Assert.Equal(agent.Hunger, panels.HungerShown);
            Assert.StartsWith(game.Session.DashboardModel.Context.FriendlyName(resident.CrawlerId, game.Session.Simulation.Registry.GetEntity(resident.CrawlerId).Name), panels.DossierName);
            Assert.DoesNotContain("[", panels.DossierName); // debug ids only in development builds (Epic UI-Beta B5)
            Assert.True(panels.ResidentCards[3].Selected);
        }

        [Fact]
        public void AClickOnTheMapShowsThatCrawlerAndItsRoomOnThePanels()
        {
            var ui = UiDriver.Start(width: Width, height: Height);
            var game = ui.Game;
            ui.Ticks(300);
            ui.Frame();
            // A crawler out of the Road Gate, in a charted sector (the fog hides the rest), with nobody beside it, so the click
            // can only mean it (picking takes what is drawn on top)
            var sectors = game.Session.Simulation.Sectors;
            var pawns = game.Session.Simulation.Registry.ActiveEntities.Where(e => e.Type == EntityType.Pawn).ToList();
            var walker = pawns.First(e => sectors.GetSectorAt(e.Position).Id != Floor1Layout.RoadGateSectorId && sectors.IsExplored(sectors.GetSectorAt(e.Position).Id)
                                          && pawns.All(o => o == e || Vec2.Distance(o.Position, e.Position) > 2f));
            ui.Click(game.World.View.WorldToScreen(walker.Position));
            Assert.Equal(walker.Id, game.Session.Selection.SelectedCrawler);

            game.Play.Dashboard.TogglePanels();
            ui.Frame();
            var room = game.Session.Simulation.Sectors.GetSectorAt(walker.Position);
            Assert.Equal(room.Name.ToUpperInvariant(), game.Play.Dashboard.Panels.SectorTitle);
            Assert.True(game.Play.Dashboard.Panels.DossierShown);
            Assert.Contains(game.Session.DashboardModel.Context.FriendlyName(walker.Id, walker.Name), game.Play.Dashboard.Panels.DossierName);
        }

        /// <summary>Calm, one of the playtest tools since the producer named it a debug action (2026-11-21), calms on the next tick.</summary>
        [Fact]
        public void CalmFrustrationCalmsTheCrawlerOnTheNextTick()
        {
            var ui = UiDriver.Start(new ClientOptions { PlaytestTools = true }, Width, Height);
            var game = ui.Game;
            game.Play.Dashboard.TogglePanels();
            var crawler = game.Session.Simulation.Registry.ActiveEntities.First(e => e.Type == EntityType.Pawn);
            game.Session.DashboardModel.SelectCrawler(crawler.Id);
            ui.Frame();
            crawler.Agent.Frustration = 90f; // the precondition, by hand: this checks the button's path
            ui.Click(Centre(game.Play.Dashboard.Panels.CalmButton));
            Assert.Equal(90f, crawler.Agent.Frustration);
            ui.Ticks(1);
            Assert.Equal(0f, crawler.Agent.Frustration);
        }

        /// <summary>
        /// What a crawler wears shows on the dossier's gear line, a piece for each slot that holds one (Epic 10 Part 2, W1.6b's
        /// tool; every slot from the table since Epic 10 Part 3, K1.5), "Gear: None" with nothing worn.
        /// </summary>
        [Fact]
        public void TheDossierShowsEachWornPiece()
        {
            var ui = UiDriver.Start(width: Width, height: Height);
            var game = ui.Game;
            game.Play.Dashboard.TogglePanels();
            var crawler = game.Session.Simulation.Registry.ActiveEntities.First(e => e.Type == EntityType.Pawn);
            game.Session.DashboardModel.SelectCrawler(crawler.Id);
            ui.Frame();
            Assert.Equal("Gear: None", game.Play.Dashboard.Panels.GearShown);
            crawler.Agent.Inventory.TryEquip(new Simpiens.Simulation.Economy.ItemInstance(Simpiens.Simulation.Economy.ItemType.ToolPickaxe, 1, 30, durability: 32)); // by hand
            game.Play.Dashboard.Refresh();
            ui.Frame();
            Assert.Equal("Gear: Pickaxe 80%", game.Play.Dashboard.Panels.GearShown);
            RenderTests.CompareWithReference("render-outpost-dossier-tool", FrameCapture.Capture(game, Width, Height), Width, Height);
        }

        [Fact]
        public void TheDashboardLooksAsRecorded()
        {
            var game = Offscreen.Start(new ClientOptions { TicksPerUpdate = 100 }, frames: 3, Width, Height);
            game.Play.Dashboard.TogglePanels();
            game.Session.Simulation.Clock.SetTimeMultiplier(1f);
            // A crawler in the hub, or the first crawler where it is: where they are at t300 moves with behaviour (W5.2)
            var sectors = game.Session.Simulation.Sectors;
            var pawns = game.Session.Simulation.Registry.ActiveEntities.Where(e => e.Type == EntityType.Pawn).ToList();
            var crawler = pawns.FirstOrDefault(e => sectors.GetSectorAt(e.Position).Id == Floor1Layout.SquareSectorId) ?? pawns[0];
            game.Session.DashboardModel.SelectSector(sectors.GetSectorAt(crawler.Position).Id);
            game.Session.DashboardModel.SelectCrawler(crawler.Id);
            game.Play.Dashboard.Refresh();
            game.RunOneFrame();
            RenderTests.CompareWithReference("render-outpost-dashboard-t300", FrameCapture.Capture(game, Width, Height), Width, Height);
        }

        /// <summary>
        /// The dossier's Mind and Today tabs (Epic LIFE-1, L1.7, D10), on the dashboard's crawler at t4000 (about 15:30, so the day
        /// holds meals and talk): its mood with its reason and what weighs on it, then its day since midnight.
        /// </summary>
        [Theory]
        [InlineData(1, "render-outpost-dossier-mind-t4000")]
        [InlineData(2, "render-outpost-dossier-today-t4000")]
        public void TheDossiersTabsLookAsRecorded(int tab, string name)
        {
            var game = Offscreen.Start(new ClientOptions { TicksPerUpdate = 100 }, frames: 40, Width, Height);
            game.Play.Dashboard.TogglePanels();
            game.Session.Simulation.Clock.SetTimeMultiplier(1f);
            var sectors = game.Session.Simulation.Sectors;
            var pawns = game.Session.Simulation.Registry.ActiveEntities.Where(e => e.Type == EntityType.Pawn).ToList();
            var crawler = pawns.FirstOrDefault(e => sectors.GetSectorAt(e.Position).Id == Floor1Layout.SquareSectorId) ?? pawns[0];
            game.Session.DashboardModel.SelectSector(sectors.GetSectorAt(crawler.Position).Id);
            game.Session.DashboardModel.SelectCrawler(crawler.Id);
            game.Play.Dashboard.Panels.ShowTab(tab);
            game.Play.Dashboard.Refresh();
            game.RunOneFrame();
            RenderTests.CompareWithReference(name, FrameCapture.Capture(game, Width, Height), Width, Height);
        }
    }
}
