using System;
using System.Linq;
using Simpiens.Core.Session.Layouts;
using Simpiens.Intervention;
using Simpiens.Presentation;
using Simpiens.Presentation.Dashboard;
using Simpiens.Simulation;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Spatial;
using Xunit;

namespace Simpiens.Client.Tests
{
    /// <summary>
    /// Daily P&amp;L cashflow ledger, caravan countdown &amp; wage forecast, live stall price acceptance verdicts, and
    /// unclaimed bounty diagnostic hints (Epic UI-6, UI6-3).
    /// </summary>
    public class EconomyDiagnosticsTests
    {
        private const int Width = 1280, Height = 720;

        [Fact]
        public void DailyPnLTracksTransfersAndResetsOnNewDayOrSessionChange()
        {
            var ui = UiDriver.Start(new ClientOptions(), Width, Height);
            var game = ui.Game;
            var model = game.Session.DashboardModel;
            var ledger = game.Session.Simulation.Simulation.EconomyLedger;
            var stall = game.Session.Simulation.Simulation.ActiveStalls[0];
            var crawler = game.Session.Simulation.Registry.ActiveEntities.First(e => e.Type == EntityType.Pawn);

            // Initial Day 1 clean state
            model.Cashflow.Refresh();
            Assert.Equal(0, model.Cashflow.TotalIncome);
            Assert.Equal(0, model.Cashflow.TotalExpense);
            Assert.Contains("Today: 0g", model.Cashflow.DailySummary);

            // Simulate a stall sale (income) and salvage purchase (expense) on Day 1
            var sim = (SimulationManager)game.Session.Simulation.Simulation;
            crawler.Agent.Inventory.AddGold(100);
            Assert.True(ledger.TryExecuteStallPurchase(stall.StallEntityId, ref stall, crawler.Id, sim.Agents, 20u));
            Assert.True(ledger.TryExecuteStallSale(stall.StallEntityId, ref stall, crawler.Id, sim.Agents, 12u));
            sim.UpdateStall(stall);
            model.Cashflow.Refresh();

            Assert.Equal(20, model.Cashflow.StallSalesGold);
            Assert.Equal(12, model.Cashflow.SalvageBoughtGold);
            Assert.Equal(8, model.Cashflow.NetGold);
            Assert.Contains("Today: +8g", model.Cashflow.DailySummary);

            // Advance across midnight into Day 2 -> daily baseline resets cleanly
            ui.Ticks(DayClock.TicksPerDay);
            model.Cashflow.Refresh();
            Assert.Equal(0, model.Cashflow.NetGold);

            // Respawn / SessionChanged resets
            model.Cashflow.Reset();
            Assert.Equal(0, model.Cashflow.TotalIncome);
        }

        [Fact]
        public void CaravanForecastCountsUpkeepAndExcludesBusinessEmployees()
        {
            var ui = UiDriver.Start(new ClientOptions(), Width, Height);
            ui.Ticks(400);
            var game = ui.Game;
            var model = game.Session.DashboardModel;
            model.OpenMerchant();
            game.Play.Dashboard.Refresh();

            var window = game.Play.Dashboard.Merchant;
            Assert.True(window.Window.IsShown);
            Assert.Contains("Next caravan in", window.CaravanText);

            var sim = (SimulationManager)game.Session.Simulation.Simulation;
            int upkeep = sim.Economy.Supply.UpkeepPerVisit;
            // Any tavern business server already hired must not count toward NextVisitArtisanWages
            int playerArtisanWages = 0;
            for (int i = 0; i < sim.Workshops.Artisans.Count; i++)
            {
                var a = sim.Workshops.Artisans[i];
                if (!sim.Workshops.IsBusinessStation(a.StationIndex)) playerArtisanWages += a.Wage;
            }
            Assert.Equal(upkeep + playerArtisanWages, model.Cashflow.NextVisitDue);
            Assert.NotEmpty(model.Header.ClockTip);
        }

        [Fact]
        public void MerchantSlidersUpdateAcceptanceVerdictsInRealTime()
        {
            var ui = UiDriver.Start(new ClientOptions(), Width, Height);
            ui.Ticks(20);
            var game = ui.Game;
            game.Session.DashboardModel.OpenMerchant();
            game.Play.Dashboard.Merchant.LoadPrices();
            game.Play.Dashboard.Refresh();

            var window = game.Play.Dashboard.Merchant;
            // Rations: setting to 1g -> all buy; setting to max -> gouging / nobody buys
            window.RationSlider.Value = 1;
            Assert.Contains("all buy", window.VerdictText(ItemType.Ration));

            window.RationSlider.Value = window.RationSlider.Maximum;
            string highVerdict = window.VerdictText(ItemType.Ration);
            Assert.True(highVerdict.Contains("Too high") || highVerdict.Contains("Gouging"), $"Unexpected high ration verdict: {highVerdict}");

            // Ore buy price: 1g leaves only a few generous sellers ("Low · ..."); max price makes everyone willing
            window.OreSlider.Value = 1;
            Assert.StartsWith("Low ·", window.VerdictText(ItemType.IronOre));
            window.OreSlider.Value = window.OreSlider.Maximum;
            Assert.Equal("Fair · all sell", window.VerdictText(ItemType.IronOre));
        }

        [Fact]
        public void BountyDiagnosticsExplainLowRewardUnchartedSectorAndNoArmedHunters()
        {
            var ui = UiDriver.Start(new ClientOptions(), Width, Height);
            ui.Ticks(20);
            var game = ui.Game;
            var bounties = game.Session.DashboardModel.Bounties;
            bounties.Open();

            // 1. Uncharted sector on Gather -> form hint warns about uncharted sector
            var uncharted = game.Session.Simulation.Sectors.All.First(s => !game.Session.Simulation.Sectors.IsExplored(s.Id));
            bounties.SetType(BountyType.GatherResource);
            bounties.SelectSector(uncharted.Id);
            bounties.RefreshFormHint();
            Assert.Contains("uncharted", bounties.FormHint, StringComparison.OrdinalIgnoreCase);

            // 2. Posted Gather bounty on an explored sector with tiny 10g reward for 10 herbs -> Unclaimed: reward too low
            var dearItem = BountyBoardModel.GatherItems[1];
            var contract = new BountyContract(900, BountyType.GatherResource, (byte)Floor1Layout.HerbGroveSectorId, dearItem, 10, 10, 0, 5000);
            string lowRewardDiag = bounties.DiagnoseBounty(in contract, 0, -1);
            Assert.Contains("reward too low", lowRewardDiag);

            // 3. Hunt form/card before any resident holds a weapon -> explains no resident holds a weapon
            var huntContract = new BountyContract(901, BountyType.Hunt, (byte)Floor1Layout.OvergrowthSectorId, ItemType.None, 1, 50, 0, 5000);
            string huntDiag = bounties.DiagnoseBounty(in huntContract, 0, 0);
            Assert.Contains("weapon", huntDiag, StringComparison.OrdinalIgnoreCase);

            // 4. BountyWindow binds FormHintText cleanly
            game.Play.Dashboard.Bounties.LoadForm();
            game.Play.Dashboard.Refresh();
            Assert.NotEmpty(game.Play.Dashboard.Bounties.FormHintText);
        }
    }
}
