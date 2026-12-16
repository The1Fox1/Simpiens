using System.Linq;
using Gum.Wireframe;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Simpiens.Core.Session;
using Simpiens.Core.Session.Layouts;
using Simpiens.Presentation;
using Simpiens.Simulation;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Places;
using Xunit;

namespace Simpiens.Client.Tests
{
    /// <summary>
    /// The building window in the real client (Epic PLACES plan 4, W.3, D11): opens from THE FLOOR's Open button or a
    /// building's sign on the map; switches tabs; jumps to a hosted station's window; buys and removes decor by button.
    /// </summary>
    public class BuildingWindowTests
    {
        private const int Width = 1280, Height = 720;

        private static Vec2 Centre(GraphicalUiElement element)
            => new Vec2(element.AbsoluteLeft + element.AbsoluteWidth * 0.5f, element.AbsoluteTop + element.AbsoluteHeight * 0.5f);

        private static Vec2 Centre(Gum.Forms.Controls.FrameworkElement control) => Centre(control.Visual);

        private static ClientOptions WealthyOptions(ViewMode mode) => new ClientOptions
        {
            View = mode,
            TicksPerUpdate = 100,
            ConfigureServices = services =>
            {
                services.RemoveAll<ISessionDefinition>();
                services.AddSingleton<ISessionDefinition>(new OutpostSession(OutpostSession.DefaultCrawlerCount, EconomyTuning.Default.WithStallTreasury(1000)));
            },
        };

        private static UiDriver Start() => UiDriver.Start(WealthyOptions(ViewMode.Isometric), width: Width, height: Height);

        private static int IndexOfBuilding(string key)
        {
            var buildings = Floor1Layout.Definition.Buildings;
            for (int i = 0; i < buildings.Count; i++) if (buildings[i].Key == key) return i;
            throw new System.InvalidOperationException($"No building '{key}'.");
        }

        [Fact]
        public void OpensFromFloorListAndSignJumpsToStationAndDecorates()
        {
            var ui = Start();
            var game = ui.Game;
            var dashboard = game.Play.Dashboard;
            dashboard.TogglePanels();
            ui.Frame();
            int tavern = IndexOfBuilding(Floor1Layout.TavernHall);
            int bunk = IndexOfBuilding(Floor1Layout.BunkhouseBuilding);

            // Open from THE FLOOR's Open button
            var hallCard = dashboard.Panels.BuildingCards.First(c => c.Root.Visible && c.BuildingIndex == tavern);
            ui.Click(Centre(hallCard.OpenButton));
            var window = dashboard.Buildings;
            Assert.True(window.Window.IsShown);
            Assert.Equal(tavern, game.Session.DashboardModel.Buildings.Index);
            Assert.StartsWith("The Tavern Hall · Outpost Square · Beauty +2", window.StatusText);
            Assert.Equal("A lantern, a banner, a rug, two tables: plain", window.BeautyReasonText);

            // Switch tabs
            ui.Click(Centre(window.Tab(bunk)));
            Assert.Equal(bunk, game.Session.DashboardModel.Buildings.Index);
            Assert.StartsWith("The Bunkhouse · Outpost Square", window.StatusText);

            // Close and click building sign on the map
            ui.Click(Centre(window.Window.CloseButton));
            Assert.False(window.Window.IsShown);
            dashboard.TogglePanels();
            ui.Frame();
            var hallSign = Floor1Layout.Definition.Buildings[tavern].Sign;
            game.World.Rig.ZoomAt(hallSign, 0.35f);
            game.World.Rig.Pan(hallSign - game.World.Rig.Position);
            ui.Frame();
            ui.Click(game.World.View.WorldToScreen(hallSign));
            Assert.True(window.Window.IsShown);
            Assert.Equal(tavern, game.Session.DashboardModel.Buildings.Index);

            // Click hosted station button -> closes building window and opens station window
            ui.Click(Centre(window.StationButton(0)));
            Assert.False(window.Window.IsShown);
            Assert.True(dashboard.Stations.Window.IsShown);

            // Back to Tavern Hall and buy Trophy (slot index 4 or 5 -> row of first empty slot)
            game.Session.DashboardModel.OpenBuilding(tavern);
            dashboard.Refresh();
            ui.Frame();
            int emptyRow = -1;
            for (int r = 0; r < game.Session.DashboardModel.Buildings.Slots.Count; r++)
            {
                if (game.Session.DashboardModel.Buildings.Slots[r].Piece == DecorKind.None) { emptyRow = r; break; }
            }
            Assert.True(emptyRow >= 0);
            int trophyOption = -1;
            var opts = game.Session.DashboardModel.Buildings.Slots[emptyRow].Options;
            for (int o = 0; o < opts.Count; o++) if (opts[o].Kind == DecorKind.Trophy) trophyOption = o;
            Assert.True(trophyOption >= 0);

            ui.Click(Centre(window.BuyButton(emptyRow, trophyOption)));
            ui.Ticks(1);
            ui.Frame();
            Assert.Contains("pleasant", window.BeautyReasonText);
            Assert.True(window.TakeOutButton(emptyRow).IsVisible);

            // Take out the piece
            ui.Click(Centre(window.TakeOutButton(emptyRow)));
            ui.Ticks(1);
            ui.Frame();
            Assert.Contains("plain", window.BeautyReasonText);
        }

        [Fact]
        public void TheBuildingWindowLooksAsRecorded()
        {
            var game = Offscreen.Start(WealthyOptions(ViewMode.Isometric), frames: 1, width: Width, height: Height);
            int tavern = IndexOfBuilding(Floor1Layout.TavernHall);
            game.Session.DashboardModel.OpenBuilding(tavern);
            game.Play.Dashboard.Refresh();
            game.RunOneFrame();
            RenderTests.CompareWithReference("render-iso-building-window", FrameCapture.Capture(game, Width, Height), Width, Height);
        }
    }
}
