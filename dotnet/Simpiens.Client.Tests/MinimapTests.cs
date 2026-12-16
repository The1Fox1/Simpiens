using System.Linq;
using Simpiens.Core.Session.Layouts;
using Simpiens.Presentation;
using Simpiens.Presentation.Dashboard;
using Xunit;

namespace Simpiens.Client.Tests
{
    /// <summary>
    /// Compact corner Minimap: sector geometry, exploration sync, markers, click-to-pan and collapse toggle (Epic UI-6, UI6-3).
    /// </summary>
    public class MinimapTests
    {
        private const int Width = 1280, Height = 720;

        [Fact]
        public void MinimapShowsFloorSectorsMarkersAndSupportsClickToPanAndCollapse()
        {
            var ui = UiDriver.Start(new ClientOptions(), Width, Height);
            ui.Ticks(20);
            var game = ui.Game;
            var minimap = game.Play.Dashboard.Minimap;
            var model = game.Session.DashboardModel.Minimap;

            Assert.True(minimap.IsShown);
            Assert.True(minimap.IsCanvasShown);
            Assert.True(minimap.RoomsShown >= game.Session.Simulation.Sectors.All.Count(s => s.Id != 0));
            Assert.True(minimap.MarkersShown > 0);
            Assert.True(model.CameraBox.Valid);

            // Follow a crawler first, then pan via Minimap -> stops following and moves camera toward target point
            var crawler = game.Session.Simulation.Registry.ActiveEntities.First(e => e.Agent != null);
            game.Session.Selection.SelectCrawler(crawler.Id, follow: true);
            ui.Frame();
            Assert.True(game.Session.Selection.Following);

            var oldSump = game.Session.Simulation.Sectors.All.First(s => s.Id == Floor1Layout.SumpSectorId);
            var norm = model.WorldToNormalized(oldSump.Bounds.Center);
            model.PanToNormalized(norm.X, norm.Y);
            ui.Frame();

            Assert.False(game.Session.Selection.Following);
            Assert.True(Vec2.Distance(game.World.Rig.Position, oldSump.Bounds.Center) < 12f);

            // Toggle collapse hides canvas while keeping header bar
            model.Collapsed = true;
            game.Play.Dashboard.Refresh();
            Assert.True(minimap.IsShown);
            Assert.False(minimap.IsCanvasShown);
            model.Collapsed = false;

            // Ledger view hides minimap completely
            game.Play.Dashboard.TogglePanels();
            ui.Frame();
            Assert.False(minimap.IsShown);
        }
    }
}
