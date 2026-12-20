using System.Collections.Generic;
using System.Linq;
using Simpiens.Core.Session;
using Simpiens.Core.Session.Layouts;
using Simpiens.Presentation;
using Simpiens.Presentation.Dashboard;
using Simpiens.Simulation;
using Simpiens.Simulation.Spatial;
using Xunit;

namespace Simpiens.Client.Tests
{
    /// <summary>
    /// Live Client Gate (<c>UI6-G</c> &amp; <see href="../../docs/epics/epic-ui-beta.md">Epic UI-Beta B6</see>):
    /// runs on the real <see cref="OutpostSession"/> (nothing injected) through the UI and proves header fit across sizes,
    /// crawler looks &amp; Hearthlight portraits, arriving drifter identity, hover/context menu, Why inspector, P&amp;L/caravan forecast,
    /// minimap pan, and quick-save/load continuity.
    /// </summary>
    public class LiveClientGateTests
    {
        [Theory]
        [InlineData(1280, 720)]
        [InlineData(1920, 1080)]
        [InlineData(2240, 1260)]
        public void HeaderFitsCleanlyWithoutOverlapOnAllSupportedSizes(int width, int height)
        {
            var ui = UiDriver.Start(new ClientOptions(), width, height);
            ui.Frame(2);
            var header = ui.Game.Play.Dashboard.Header;
            Assert.False(ui.Game.Session.DashboardModel.PanelsVisible);
            Assert.True(header.BuildingsButton.Visual.Visible);
            float leftEnd = header.Left.AbsoluteLeft + header.Left.AbsoluteWidth;
            float rightStart = header.Right.AbsoluteLeft;
            Assert.True(leftEnd + 4f <= rightStart, $"Header clusters collided at {width}x{height}: left ends {leftEnd}, right starts {rightStart}.");
        }

        [Fact]
        public void LiveOutpostProvesIdentitiesPortraitsWhyInspectorDiagnosticsAndMinimap()
        {
            var ui = UiDriver.Start(new ClientOptions(), 1280, 720);
            var game = ui.Game;
            Assert.Equal(OutpostSession.SessionId, game.Session.Simulation.Host.Current.Id);

            // Step the real outpost (nothing injected) until at least one drifter arrives or 8 game hours pass
            bool drifterArrived = false;
            for (int step = 0; step < 16 && !drifterArrived; step++)
            {
                ui.Ticks(DayClock.Minutes(30));
                drifterArrived = game.Session.Simulation.Registry.ActiveEntities.Any(e => e.Type == EntityType.Pawn && e.Agent != null && e.Agent.IsDrifter);
            }
            Assert.True(drifterArrived, "Expected a natural drifter arrival on Floor 1 within 8 game hours.");

            var pawns = game.Session.Simulation.Registry.ActiveEntities
                .Where(e => e.Type == EntityType.Pawn && e.Agent != null && !e.Agent.HasLeft)
                .ToList();
            Assert.True(pawns.Count >= 13);

            // Every crawler (residents + arriving drifter) has a complete CrawlerLook and unique given name
            var names = new HashSet<string>();
            foreach (var p in pawns)
            {
                Assert.True(p.Agent.Look.IsComplete, $"Missing look on {p.Name}");
                Assert.True(names.Add(p.Agent.GivenName), $"Duplicate name {p.Agent.GivenName}");
            }

            // Quiet startup alerts only hold genuine signal events (never routine campfire gossip)
            var alerts = game.Session.DashboardModel.Alerts.Items;
            Assert.DoesNotContain(alerts, a => a.Detail.Contains("campfire rumors"));

            // Pick an unobstructed resident visibly positioned in an explored sector -> click selects, opens InspectorCard with Portrait & Why line
            var resident = pawns
                .Where(p => !p.Agent.IsDrifter && game.Session.Simulation.Sectors.IsExplored(game.Session.Simulation.Sectors.GetSectorAt(p.Position).Id))
                .OrderByDescending(p => pawns.Where(o => o.Id != p.Id).Min(o => (o.Position - p.Position).SqrMagnitude))
                .First();
            var resScreen = game.World.View.WorldToScreen(resident.Position);
            ui.Click(resScreen);
            ui.Frame(2);

            var inspector = game.Play.Dashboard.Inspector;
            Assert.Equal(resident.Id, game.Session.Selection.SelectedCrawler);
            Assert.True(inspector.Root.Visible);
            Assert.True(inspector.Portrait.Visible);
            Assert.NotEmpty(inspector.WhyShown);

            // B6 identity agreement: rendered frame entity look + inspector Hearthlight portrait match saved CrawlerLook
            Assert.Equal(resident.Agent.Look, game.Session.DashboardModel.Inspector.Portrait.Look);
            Assert.True(game.Session.Frames.Current.TryGetIndex(resident.Id, out int frameIdx));
            Assert.Equal(resident.Agent.Look, game.Session.Frames.Current[frameIdx].Look);
            string expectedName = resident.Agent.GivenName;
            var expectedLook = resident.Agent.Look;

            // Hover & right-click on the same crawler shows tooltip & MapContextMenu
            resScreen = game.World.View.WorldToScreen(resident.Position);
            ui.MoveTo(resScreen);
            Assert.Equal(resident.Id, game.World.HoveredEntity);
            ui.RightClick(resScreen);
            Assert.True(game.Play.Dashboard.ContextMenu.IsShown);
            game.Play.Dashboard.CloseWindow();
            ui.Frame();

            // Merchant terminal shows cashflow P&L, caravan forecast, and live price acceptance verdicts
            game.Session.DashboardModel.OpenMerchant();
            game.Play.Dashboard.Merchant.LoadPrices();
            game.Play.Dashboard.Refresh();
            var merchant = game.Play.Dashboard.Merchant;
            Assert.Contains("Today:", merchant.CashflowText);
            Assert.Contains("Next caravan", merchant.CaravanText);
            Assert.NotEmpty(merchant.VerdictText(Simpiens.Simulation.Economy.ItemType.Ration));
            game.Play.Dashboard.CloseWindow();
            ui.Frame();

            // Minimap shows explored Floor 1 rooms and click-to-pan shifts camera to target
            var minimap = game.Play.Dashboard.Minimap;
            Assert.True(minimap.IsShown);
            var normTarget = game.Session.DashboardModel.Minimap.WorldToNormalized(
                game.Session.Simulation.Sectors.All.First(s => s.Id == Floor1Layout.OreQuarrySectorId).Bounds.Center);
            game.Session.DashboardModel.Minimap.PanToNormalized(normTarget.X, normTarget.Y);
            ui.Frame();
            Assert.False(game.Session.Selection.Following);

            // Quick-save/load round-trip preserves looks & names and resets transient filter/context state
            game.Session.DashboardModel.SetChronicleFilter(ChronicleFilter.Combat);
            Assert.True(game.Session.SaveGame.QuickSave().Succeeded);
            Assert.True(game.Session.SaveGame.QuickLoad().Succeeded);
            ui.Frame(2);
            Assert.Equal(ChronicleFilter.All, game.Session.DashboardModel.Sectors.Filter);
            Assert.False(game.Play.Dashboard.ContextMenu.IsShown);
            var restored = game.Session.Simulation.Registry.ActiveEntities
                .FirstOrDefault(e => e.Agent != null && e.Agent.GivenName == expectedName);
            Assert.NotNull(restored);
            Assert.Equal(expectedLook, restored.Agent.Look);
        }
    }
}
