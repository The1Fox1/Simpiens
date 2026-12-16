using System;
using System.Linq;
using Simpiens.Client.Ui;
using Simpiens.Core.Session.Layouts;
using Simpiens.Narrative;
using Simpiens.Presentation.Dashboard;
using Simpiens.Simulation.Spatial;
using Xunit;

namespace Simpiens.Client.Tests
{
    /// <summary>
    /// Signal-tiered, filterable chronicle &amp; campfire chatter collapsing (Epic UI-6, UI6-2).
    /// </summary>
    public class ChronicleFilterTests
    {
        private const int Width = 1280, Height = 720;

        [Fact]
        public void EveryChronicleEventTypeHasADefinedTier()
        {
            foreach (ChronicleEventType type in Enum.GetValues(typeof(ChronicleEventType)))
            {
                var evt = new ChronicleEvent(type, default, default, 1, 10, ChronicleIntensity.Notable, 0f, 1);
                var tier = ChronicleCategories.TierOf(evt);
                Assert.True(Enum.IsDefined(typeof(ChronicleTier), tier));
            }
        }

        [Fact]
        public void FilterButtonsAndChatterCollapseWorkTogether()
        {
            var ui = UiDriver.Start(new ClientOptions(), Width, Height);
            ui.Ticks(100);
            var game = ui.Game;
            var crawler = game.Session.Simulation.Registry.ActiveEntities.First(e => e.Type == EntityType.Pawn);
            int sector = Floor1Layout.RoadGateSectorId;
            uint tick = (uint)game.Session.Simulation.Clock.CurrentTick;

            // Record 3 consecutive campfire chatter beats + 1 combat beat + 1 economy beat
            game.Session.Simulation.Chronicle.RecordEvent(new ChronicleEvent(ChronicleEventType.CampfireGossip, crawler.Id, default, sector, tick));
            game.Session.Simulation.Chronicle.RecordEvent(new ChronicleEvent(ChronicleEventType.CampfireCompanionship, crawler.Id, default, sector, tick + 1));
            game.Session.Simulation.Chronicle.RecordEvent(new ChronicleEvent(ChronicleEventType.CampfireGossip, crawler.Id, default, sector, tick + 2));
            game.Session.Simulation.Chronicle.RecordEvent(new ChronicleEvent(ChronicleEventType.CreatureSlain, crawler.Id, default, sector, tick + 3));
            game.Session.Simulation.Chronicle.RecordEvent(new ChronicleEvent(ChronicleEventType.StationBuilt, crawler.Id, default, sector, tick + 4));

            game.Session.DashboardModel.SelectSector(sector);
            game.Play.Dashboard.TogglePanels();
            ui.Frame(2);

            var panels = game.Play.Dashboard.Panels;
            var sectors = game.Session.DashboardModel.Sectors;
            Assert.Equal(ChronicleFilter.All, panels.ChronicleFilterShown);

            // On All: consecutive gossip/companionship is collapsed to one summary line
            int chatterIdx = sectors.Events.ToList().FindIndex(e => e.Contains("Campfire chatter") && e.Contains("(3 exchanges)"));
            Assert.True(chatterIdx >= 0, "Expected collapsed Campfire chatter line.");
            Assert.Equal(UiStyle.Accent, panels.EventStripeColor(0)); // StationBuilt = Notable
            Assert.Equal(UiStyle.Stock, panels.EventStripeColor(chatterIdx)); // Campfire chatter = Routine

            // Combat filter shows CreatureSlain and hides economy/social chatter
            game.Session.DashboardModel.SetChronicleFilter(ChronicleFilter.Combat);
            panels.Bind();
            Assert.Equal(ChronicleFilter.Combat, panels.ChronicleFilterShown);
            Assert.True(panels.EventsShown >= 1);
            Assert.DoesNotContain(sectors.Events, e => e.Contains("Campfire chatter"));

            // Social filter expands individual gossip events (doesn't collapse when filtered away from All)
            game.Session.DashboardModel.SetChronicleFilter(ChronicleFilter.Social);
            panels.Bind();
            Assert.Equal(ChronicleFilter.Social, panels.ChronicleFilterShown);
            Assert.DoesNotContain(sectors.Events, e => e.Contains("Campfire chatter"));
            Assert.True(panels.EventsShown >= 3);
        }
    }
}
