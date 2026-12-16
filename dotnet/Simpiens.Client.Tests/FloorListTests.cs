using System.Linq;
using Gum.Wireframe;
using Simpiens.Core.Session.Layouts;
using Simpiens.Presentation;
using Xunit;

namespace Simpiens.Client.Tests
{
    /// <summary>
    /// The floor list's buildings (Epic PLACES plan 4, W.2, D10): each explored zone's buildings sit indented under it,
    /// with a business's owner shown; clicking a building finds it on the map.
    /// </summary>
    public class FloorListTests
    {
        private const int Width = 1280, Height = 720;

        private static Vec2 Centre(GraphicalUiElement element)
            => new Vec2(element.AbsoluteLeft + element.AbsoluteWidth * 0.5f, element.AbsoluteTop + element.AbsoluteHeight * 0.5f);

        [Fact]
        public void FloorListShowsEachZonesBuildingsWithOwner()
        {
            var ui = UiDriver.Start(width: Width, height: Height);
            var game = ui.Game;
            game.Play.Dashboard.TogglePanels();
            ui.Frame();
            var model = game.Session.DashboardModel;
            var map = Floor1Layout.Definition;

            var buildings = model.Sectors.Buildings;
            Assert.Equal(map.Buildings.Count, buildings.Count);

            var hallRow = buildings.First(b => b.Name == "Tavern Hall");
            Assert.Equal(Floor1Layout.SquareSectorId, hallRow.SectorId);
            Assert.True(hallRow.IsBusiness);
            Assert.StartsWith("Innkeeper: ", hallRow.Owner);
            Assert.Contains(buildings, b => b.Name == "Bunkhouse" && b.SectorId == Floor1Layout.SquareSectorId && b.Owner.Length == 0);
            Assert.Contains(buildings, b => b.Name == "Empty Lot" && b.SectorId == Floor1Layout.SquareSectorId && b.IsLot);
            Assert.Contains(buildings, b => b.Name == "Barracks" && b.SectorId == Floor1Layout.GuildhallSectorId);

            // Rendered cards match the model's count and text
            var cards = game.Play.Dashboard.Panels.BuildingCards.Where(c => c.Root.Visible).ToList();
            Assert.Equal(buildings.Count, cards.Count);
            var hallCard = cards.First(c => c.BuildingIndex == hallRow.BuildingIndex);
            Assert.Equal("Tavern Hall", hallCard.Name.Text);
            Assert.Equal(hallRow.Owner, hallCard.Owner.Text);
        }

        [Fact]
        public void ClickingABuildingInFloorListFindsItOnTheMap()
        {
            var ui = UiDriver.Start(width: Width, height: Height);
            var game = ui.Game;
            game.Play.Dashboard.TogglePanels();
            ui.Frame();
            var panels = game.Play.Dashboard.Panels;
            var hall = Floor1Layout.Definition.Buildings.First(b => b.Key == Floor1Layout.TavernHall);
            var card = panels.BuildingCards.First(c => c.Root.Visible && c.Name.Text == "Tavern Hall");

            ui.Click(Centre(card.Root));

            Assert.False(game.Session.DashboardModel.PanelsVisible, "Finding a building closes the dashboard panels.");
            Assert.False(game.Session.Selection.Following, "Drops crawler follow so the camera stays on the building.");
            Assert.Equal(hall.SectorId, game.Session.Selection.SelectedSector);
            Assert.Equal(hall.Footprint.Center.X, game.World.Rig.Position.X, 2);
            Assert.Equal(hall.Footprint.Center.Y, game.World.Rig.Position.Y, 2);
        }
    }
}
