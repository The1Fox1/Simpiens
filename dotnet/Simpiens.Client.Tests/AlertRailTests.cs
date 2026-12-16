using System.Linq;
using Simpiens.Core.Session.Layouts;
using Simpiens.Narrative;
using Simpiens.Presentation.Dashboard;
using Simpiens.Simulation.Spatial;
using Xunit;

namespace Simpiens.Client.Tests
{
    /// <summary>
    /// Map-view clickable alert stack: quiet at startup, high-signal classification, jump/pan/window activation, dismissal and reset (Epic UI-6, UI6-2).
    /// </summary>
    public class AlertRailTests
    {
        private const int Width = 1280, Height = 720;

        [Fact]
        public void QuietOutpostStartHasZeroAlertsAndRoutineGossipIsNeverPromoted()
        {
            var ui = UiDriver.Start(new ClientOptions(), Width, Height);
            ui.Ticks(300);

            var game = ui.Game;
            var crawler = game.Session.Simulation.Registry.ActiveEntities.First(e => e.Type == EntityType.Pawn);
            game.Session.Simulation.Chronicle.RecordEvent(new ChronicleEvent(
                ChronicleEventType.CampfireGossip,
                crawler.Id, default,
                Floor1Layout.RoadGateSectorId,
                (uint)game.Session.Simulation.Clock.CurrentTick));

            ui.Frame(2);
            game.Play.Dashboard.Refresh();

            Assert.Empty(game.Session.DashboardModel.Alerts.Items);
            Assert.Equal(0, game.Play.Dashboard.Alerts.ShownCount);
        }

        [Fact]
        public void CrisisAndWarningEventsAppearOnRailClickJumpsOrOpensWindowAndDismissWorks()
        {
            var ui = UiDriver.Start(new ClientOptions(), Width, Height);
            ui.Ticks(100);
            var game = ui.Game;
            var chronicle = game.Session.Simulation.Chronicle;
            var crawler = game.Session.Simulation.Registry.ActiveEntities.First(e => e.Type == EntityType.Pawn);
            uint tick = (uint)game.Session.Simulation.Clock.CurrentTick;

            chronicle.RecordEvent(new ChronicleEvent(ChronicleEventType.UpkeepUnpaid, crawler.Id, default, Floor1Layout.RoadGateSectorId, tick));
            chronicle.RecordEvent(new ChronicleEvent(ChronicleEventType.CrawlerDowned, crawler.Id, default, Floor1Layout.RoadGateSectorId, tick + 1));
            chronicle.RecordEvent(new ChronicleEvent(ChronicleEventType.MasterpieceMade, crawler.Id, default, Floor1Layout.RoadGateSectorId, tick + 2));

            ui.Frame(2);
            game.Play.Dashboard.Refresh();

            var rail = game.Play.Dashboard.Alerts;
            Assert.Equal(3, rail.ShownCount);

            // Most recent is MasterpieceMade (focus crawler) -> clicking finds crawler on map
            rail.ClickCard(0);
            ui.Frame();
            Assert.Equal(crawler.Id, game.Session.Selection.SelectedCrawler);
            Assert.True(game.Session.Selection.Following);

            // Ledger view hides the rail
            game.Play.Dashboard.TogglePanels();
            ui.Frame();
            Assert.Equal(0, rail.ShownCount);
            game.Play.Dashboard.TogglePanels();
            ui.Frame();
            Assert.Equal(3, rail.ShownCount);

            // UpkeepUnpaid (last/oldest in recent list) routes to Merchant Stall
            rail.ClickCard(2);
            ui.Frame();
            Assert.True(game.Session.DashboardModel.Merchant.IsOpen);
            game.Play.Dashboard.CloseWindow();
            ui.Frame();

            // Dismissing hides the item permanently until session reset
            rail.DismissCard(0);
            ui.Frame();
            Assert.Equal(2, rail.ShownCount);

            rail.ClearAll();
            ui.Frame();
            Assert.Equal(0, rail.ShownCount);
        }
    }
}
