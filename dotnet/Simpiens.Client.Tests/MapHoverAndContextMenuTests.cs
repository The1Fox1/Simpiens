using System.Linq;
using Simpiens.Core.Session.Layouts;
using Simpiens.Presentation;
using Simpiens.Presentation.Dashboard;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Spatial;
using Xunit;

namespace Simpiens.Client.Tests
{
    /// <summary>
    /// Map hover highlights, hover tooltips, right-click quick-action menu, and right-drag vs right-click distinction (Epic UI-6, UI6-2).
    /// </summary>
    public class MapHoverAndContextMenuTests
    {
        private const int Width = 1280, Height = 720;

        [Fact]
        public void MovingOverACrawlerOrStallHighlightsItAndShowsAWorldTooltipAfterDwell()
        {
            var ui = UiDriver.Start(new ClientOptions(), Width, Height);
            ui.Ticks(10);
            var game = ui.Game;
            var crawler = game.Session.Simulation.Registry.ActiveEntities.First(e => e.Type == EntityType.Pawn);
            var screen = game.World.View.WorldToScreen(crawler.Position);

            ui.MoveTo(screen);
            Assert.Equal(crawler.Id, game.World.HoveredEntity);

            // Dwell for longer than Tooltips.WorldDelay so the hover tooltip appears
            game.Play.Tooltips.Update(Simpiens.Client.Ui.Tooltips.WorldDelay * 1.1, Width, Height);
            Assert.True(game.Play.Tooltips.Shown);
            Assert.Contains("Health", game.Play.Tooltips.Text);

            string hoverText = MapHoverTexts.Describe(game.Session.DashboardModel.Context, game.Session.Frames.Current, crawler.Id);
            Assert.Contains(game.Session.DashboardModel.Context.LegendName(crawler.Id, crawler.Name), hoverText);

            // Stall and station also have clear hover prose
            var frame = game.Session.Frames.Current;
            Assert.True(frame.StallCount > 0);
            string stallText = MapHoverTexts.Describe(game.Session.DashboardModel.Context, frame, frame.Stall(0).StallEntityId);
            Assert.Contains("Outpost Stall", stallText);
            Assert.Contains("Click to set prices", stallText);
        }

        [Fact]
        public void RightClickVsRightDragSeparatesMenuFromCameraPan()
        {
            var rig = new CameraRig();
            rig.Configure(Floor1Layout.Definition.CameraFrame, 16f / 9f, Height);
            rig.ZoomAt(rig.Frame.Center, 0.3f);
            var input = new CameraInput();
            var view = rig.ToView(Width, Height);

            // Short press & release -> RightClicked, not dragging
            var p = new Vec2(500f, 360f);
            input.Update(new PointerInput { Position = p, Right = true }, default, 0.016f, rig, view);
            var released = input.Update(new PointerInput { Position = p + new Vec2(2f, 1f) }, default, 0.016f, rig, view);
            Assert.True(released.RightClicked);

            // Drag beyond slop -> pans camera, RightClicked stays false on release
            input.Update(new PointerInput { Position = p, Right = true }, default, 0.016f, rig, view);
            var dragging = input.Update(new PointerInput { Position = p + new Vec2(25f, 0f), Right = true }, default, 0.016f, rig, view);
            Assert.True(dragging.StopFollowing);
            var dragEnd = input.Update(new PointerInput { Position = p + new Vec2(25f, 0f) }, default, 0.016f, rig, view);
            Assert.False(dragEnd.RightClicked);
        }

        [Fact]
        public void RightClickOnCrawlerAndUnchartedSectorOffersAndExecutesContextActions()
        {
            var ui = UiDriver.Start(new ClientOptions(), Width, Height);
            ui.Ticks(10);
            var game = ui.Game;
            var model = game.Session.DashboardModel;
            var crawler = game.Session.Simulation.Registry.ActiveEntities.First(e => e.Type == EntityType.Pawn);
            var crawlerScreen = game.World.View.WorldToScreen(crawler.Position);

            // Right-click crawler -> shows Inspect dossier + Follow + Recruit/Techniques
            ui.RightClick(crawlerScreen);
            var menu = game.Play.Dashboard.ContextMenu;
            Assert.True(menu.IsShown);
            Assert.Contains("Inspect dossier", Enumerable.Range(0, menu.ActionCountShown).Select(menu.ActionLabel));

            // Execute Inspect dossier -> closes menu, opens Ledger + Dossier on that crawler
            menu.TriggerAction(0);
            ui.Frame();
            Assert.False(menu.IsShown);
            Assert.True(model.PanelsVisible);
            Assert.Equal(crawler.Id, model.SelectedCrawler);

            // Close Ledger back to Map view
            game.Play.Dashboard.TogglePanels();
            ui.Frame();
            Assert.False(model.PanelsVisible);

            // Right-click an uncharted sector floor directly through ContextMenuModel -> offers Scout action and opens Bounties prefilled
            var uncharted = game.Session.Simulation.Sectors.All.First(s => !game.Session.Simulation.Sectors.IsExplored(s.Id));
            var unchartedScreen = game.World.View.WorldToScreen(uncharted.Bounds.Center);
            ui.RightClick(unchartedScreen);
            Assert.True(menu.IsShown);
            Assert.Equal(uncharted.Name, menu.TitleShown);
            Assert.Contains("Scout", menu.ActionLabel(0));

            menu.TriggerAction(0);
            ui.Frame();
            Assert.False(menu.IsShown);
            Assert.True(model.Bounties.IsOpen);
            Assert.Equal(BountyType.ScoutSector, model.Bounties.Type);

            // Esc closes window; clicking on map dismisses menu when open
            game.Play.Dashboard.CloseWindow();
            ui.Frame();
            Assert.False(model.Bounties.IsOpen);

            ui.RightClick(crawlerScreen);
            Assert.True(menu.IsShown);
            ui.Game.Play.Dashboard.CloseWindow();
            ui.Frame();
            Assert.False(menu.IsShown);
        }
    }
}
