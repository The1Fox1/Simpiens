using System.Linq;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Simpiens.Core.Session;
using Simpiens.Core.Session.Layouts;
using Simpiens.Hosting;
using Simpiens.Presentation.Dashboard;
using Simpiens.Simulation;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Places;
using Xunit;

namespace Simpiens.Client.Tests
{
    /// <summary>
    /// The building window as data (Epic PLACES plan 4, W.3, D11): a building's words, owner and staff, hosted stations,
    /// computed beauty and its reason, and the player's buy and take-out leaving as typed commands applied on the tick.
    /// </summary>
    public class BuildingModelTests
    {
        private static LocalSimulation Outpost(uint treasury = 1000)
        {
            var sim = LocalSimulation.Create(SimulationSettings.DefaultSeed, services =>
            {
                services.RemoveAll<ISessionDefinition>();
                services.AddSingleton<ISessionDefinition>(new OutpostSession(OutpostSession.DefaultCrawlerCount, EconomyTuning.Default.WithStallTreasury(treasury)));
            });
            sim.Respawn(OutpostSession.SessionId);
            return sim;
        }

        private static int IndexOfBuilding(Simpiens.Simulation.World.MapDefinition map, string key)
        {
            for (int i = 0; i < map.Buildings.Count; i++) if (map.Buildings[i].Key == key) return i;
            throw new System.InvalidOperationException($"No building '{key}'.");
        }

        [Fact]
        public void OneWindowAtATimeAndTabsFollowBuildings()
        {
            using var sim = Outpost();
            var model = new DashboardModel(DashboardContext.From(sim.Services));
            int tavern = IndexOfBuilding(Floor1Layout.Definition, Floor1Layout.TavernHall);
            int bunk = IndexOfBuilding(Floor1Layout.Definition, Floor1Layout.BunkhouseBuilding);

            model.OpenStation();
            Assert.True(model.Stations.IsOpen);
            model.OpenBuilding(tavern);
            Assert.True(model.Buildings.IsOpen && !model.Stations.IsOpen, "Opening the building window closes the station window.");
            Assert.Equal(tavern, model.Buildings.Index);
            Assert.Equal("Tavern Hall", model.Buildings.TabName(tavern));
            Assert.Equal("Bunkhouse", model.Buildings.TabName(bunk));

            model.OpenGuild();
            Assert.True(model.Guild.IsOpen && !model.Buildings.IsOpen);
        }

        [Fact]
        public void TavernHallShowsOwnerStaffStationsBeautyReasonAndSlots()
        {
            using var sim = Outpost();
            var model = new DashboardModel(DashboardContext.From(sim.Services));
            var manager = (SimulationManager)sim.Simulation;
            int tavern = IndexOfBuilding(Floor1Layout.Definition, Floor1Layout.TavernHall);

            // Advance into service so the innkeeper hires server & cook
            sim.Step(DayClock.TicksPerHour * 12);
            model.OpenBuilding(tavern);
            model.Refresh();

            var w = model.Buildings;
            Assert.Equal("The Tavern Hall", w.Title);
            Assert.Equal("Outpost Square", w.ZoneName);
            Assert.True(w.IsBusiness && !w.IsLot);
            Assert.StartsWith("Innkeeper: ", w.OwnerLine);
            Assert.NotEmpty(w.Staff);
            Assert.Equal(3, w.Stations.Count);
            Assert.Equal(2, w.Beauty);
            Assert.Equal("plain", w.BeautyBand);
            Assert.Equal("A lantern, a banner, a rug, two tables: plain", w.BeautyReason);
            Assert.Equal(6, w.Slots.Count);
            Assert.Equal(3, w.Slots.Count(s => s.Piece != DecorKind.None));
            Assert.Equal(3, w.Slots.Count(s => s.Piece == DecorKind.None && s.Options.Count > 0));
            Assert.Equal(manager.Businesses[0].Owner, w.Staff[0].CrawlerId);
        }

        [Fact]
        public void PlaceDecorAndTakeOutDecorGoThroughCommandsAndUpdateBeauty()
        {
            using var sim = Outpost(treasury: 500);
            var model = new DashboardModel(DashboardContext.From(sim.Services));
            var manager = (SimulationManager)sim.Simulation;
            int tavern = IndexOfBuilding(Floor1Layout.Definition, Floor1Layout.TavernHall);

            model.OpenBuilding(tavern);
            model.Refresh();
            var emptySlot = model.Buildings.Slots.First(s => s.Piece == DecorKind.None);
            var option = emptySlot.Options.First(o => o.Kind == DecorKind.Trophy);
            Assert.True(option.CanBuy);
            uint goldBefore = manager.ActiveStalls[0].TreasuryGold;

            model.Buildings.PlaceDecor(emptySlot.SlotIndex, DecorKind.Trophy);
            Assert.Equal(DecorKind.None, manager.Decor.PieceIn(emptySlot.SlotIndex)); // not until the tick
            sim.Step(1);
            model.Refresh();

            Assert.Equal(DecorKind.Trophy, manager.Decor.PieceIn(emptySlot.SlotIndex));
            Assert.Equal(goldBefore - option.Price, manager.ActiveStalls[0].TreasuryGold);
            Assert.Equal(option.Price, (ushort)manager.EconomyLedger.GetSinkTotal(DecorService.SinkName));
            Assert.True(model.Buildings.Beauty >= PlaceRules.Pleasant);
            Assert.Equal("pleasant", model.Buildings.BeautyBand);
            Assert.Contains("pleasant", model.Buildings.BeautyReason);

            uint goldAfterBuy = manager.ActiveStalls[0].TreasuryGold;
            model.Buildings.TakeOutDecor(emptySlot.SlotIndex);
            sim.Step(1);
            model.Refresh();

            Assert.Equal(DecorKind.None, manager.Decor.PieceIn(emptySlot.SlotIndex));
            Assert.Equal(goldAfterBuy, manager.ActiveStalls[0].TreasuryGold); // no refund
            Assert.Equal(2, model.Buildings.Beauty);
            Assert.Contains("plain", model.Buildings.BeautyReason);
        }

        [Fact]
        public void PoorTreasuryRefusesAndEmptyLotHasNoStationsOrSlots()
        {
            using var poor = Outpost(treasury: 5);
            var model = new DashboardModel(DashboardContext.From(poor.Services));
            int tavern = IndexOfBuilding(Floor1Layout.Definition, Floor1Layout.TavernHall);
            int lot = IndexOfBuilding(Floor1Layout.Definition, Floor1Layout.SquareLot);

            model.OpenBuilding(tavern);
            var emptySlot = model.Buildings.Slots.First(s => s.Piece == DecorKind.None);
            var option = emptySlot.Options[0];
            Assert.False(option.CanBuy);
            Assert.NotEmpty(option.RefuseReason);
            model.Buildings.PlaceDecor(emptySlot.SlotIndex, option.Kind);
            Assert.Equal(FeedbackTone.Error, model.Buildings.Feedback.Tone);
            poor.Step(1);
            Assert.Equal(5u, poor.Simulation.ActiveStalls[0].TreasuryGold);
            Assert.Equal(DecorKind.None, poor.Simulation.Decor.PieceIn(emptySlot.SlotIndex));

            model.Buildings.Show(lot);
            Assert.True(model.Buildings.IsLot);
            Assert.False(model.Buildings.IsBusiness);
            Assert.Empty(model.Buildings.Stations);
            Assert.Empty(model.Buildings.Slots);
        }
    }
}
