using System;
using System.Collections.Generic;
using Simpiens.Cognition;
using Simpiens.Simulation;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Items;
using Simpiens.Simulation.Life;
using Simpiens.Simulation.World;
using Simpiens.Testing.Environment;

namespace Simpiens.Testing.Economy
{
    /// <summary>
    /// The tavern's menu (Epic LIFE-1 plan 2, T.3, D18, D19; Epic PLACES plan 3, B.4, D5): ale and stew are served goods, in no group
    /// anyone buys or eats by; the ale and the supper cost them; the stall trades neither, and the session's terms price them at 4g and
    /// 10g for a business's shelf; the bar is a station kind with a keeper and no recipes, built for 200g. On Floor 1 with its tavern
    /// open: the caravan brings the tavern's shelf a visit's worth (12 ale at 2g, 8 stew at 4g, into <c>TavernWholesale</c>) from its
    /// till, and the stall none; what the hall makes replaces it (ale once the barrel stands, stew once the kitchen has its cook). At
    /// its makers' hours begin (14:00) the innkeeper buys from the stall what its ordered stations make from, for its keep levels, rations at the stall's
    /// price and herbs at its buy price; the barrel brews from the shelf into it. The ledger balances with the till throughout. Runs as
    /// a test (ValidatorTests).
    /// </summary>
    public class TavernMenuValidator
    {
        public void RunAllValidationTests()
        {
            TestLog.Log("[TavernMenuValidator] Beginning tavern menu validation...");
            ValidateTheMenu();
            ValidateTheCaravanSuppliesTheTavern();
            ValidateTheInnkeeperBuysItsInputs();
            TestLog.Log("<color=green>[TavernMenuValidator] ALL 3 TESTS PASSED SUCCESSFULLY!</color>");
        }

        private void ValidateTheMenu()
        {
            foreach (var item in new[] { ItemType.Ale, ItemType.Stew })
            {
                Assert(ItemCatalog.Is(item, ItemCategory.Served), $"{item}: served.");
                foreach (var group in new[] { ItemCategory.Food, ItemCategory.Consumable, ItemCategory.Equipment, ItemCategory.Manual, ItemCategory.Medicine, ItemCategory.Resource })
                    Assert(!ItemCatalog.Is(item, group), $"{item}: not {group}, so nobody buys it to carry or eats it from a pack.");
            }
            Assert(ActivityTable.Get(Activity.Ale).Cost == ItemType.Ale && ActivityTable.Get(Activity.Supper).Cost == ItemType.Stew, "An ale costs an ale; a supper a stew.");
            var economy = EconomyTuning.Default;
            Assert(economy.Terms(ItemType.Ale).StallRole == StallRole.None && economy.Terms(ItemType.Ale).StallPrice == 4, "The stall trades no ale; a business serves it at 4g.");
            Assert(economy.Terms(ItemType.Stew).StallRole == StallRole.None && economy.Terms(ItemType.Stew).StallPrice == 10, "Nor stew; a business serves it at 10g.");
            var goods = new List<StallGood>();
            economy.StallGoods(goods);
            Assert(!goods.Exists(g => g.Item == ItemType.Ale || g.Item == ItemType.Stew), "Neither is on the stall's table.");
            var ale = economy.Supply.Terms(ItemType.Ale);
            Assert(ale.Role == CaravanRole.Supplies && ale.Limit == 12 && ale.Price == 2 && ale.FlowName == SupplyService.TavernSinkName && ale.ForStation == StationKind.Bar, "The caravan brings 12 ale at 2g, for a tavern.");
            var row = StationTable.Get(StationKind.Bar);
            Assert(row.Worker == StationWorker.Artisan && row.Work == StationWork.Serve && row.Cost == StationCost.Bar && economy.Workshops.CostOf(StationKind.Bar) == 200, "The tavern: a keeper, no recipes, 200g.");
        }

        private static (SimulationManager Sim, WorldRegistry World, EconomyLedger Ledger, AgentState Keeper) OpenTavern()
        {
            var world = new WorldRegistry();
            var ledger = new EconomyLedger();
            var sectors = new SectorRegistry();
            sectors.Load(Simpiens.Core.Session.Layouts.Floor1Layout.Definition);
            var sim = new SimulationManager(world, null, groupRegistry: new GroupRegistry(), sectors: sectors, economyLedger: ledger, supplyService: new SupplyService());
            sim.SetEconomy(EconomyTuning.Default);
            var goods = new List<StallGood>(TradeStallData.GoodsCapacity);
            EconomyTuning.Default.StallGoods(goods);
            var stall = new TradeStallData(EntityId.Generate(), Vec2.Zero, 1000, 2f);
            foreach (var good in goods) stall = stall.WithGood(good);
            sim.RegisterTradeStall(stall);
            ledger.RecordFaucet(1000, "InitialSeed");
            var keeper = HeadlessEntities.Crawler(world, sim, null, new Vec2(1.5f, 10.5f), id: EntityId.Generate()).Agent;
            keeper.Inventory.Gold = 0;
            sim.OpenBusinesses();
            return (sim, world, ledger, keeper);
        }

        private static bool Balanced(SimulationManager sim, WorldRegistry world, EconomyLedger ledger, out int discrepancy)
        {
            uint purses = 0;
            foreach (var entity in world.ActiveEntities) if (entity.Agent?.Inventory != null) purses += (uint)entity.Agent.Inventory.Gold;
            return ledger.ValidateConservation(sim.ActiveStalls[0].TreasuryGold, purses, sim.Businesses.TotalTill, out discrepancy);
        }

        private void ValidateTheCaravanSuppliesTheTavern()
        {
            var (sim, world, ledger, keeper) = OpenTavern();
            var businesses = sim.Businesses;
            var workshops = sim.Workshops;
            uint interval = EconomyTuning.Default.Supply.RestockIntervalTicks;
            businesses.At(0).Account = businesses[0].Account.WithTreasury(200); // short of its kitchen's price and the reserve: the owner builds nothing here (S.3)
            ledger.RecordSink(EconomyTuning.Default.Business.TillSeed - 200u, "TestTill");
            uint till = businesses[0].Account.TreasuryGold;
            Assert(businesses[0].IsOwned && workshops[workshops.IndexOf(StationKind.Bar)].Built, "The tavern is open, its bar standing.");

            sim.Tick(interval);
            var shelf = businesses[0].Account;
            Assert(shelf.SellStockOf(ItemType.Ale) == 12 && shelf.SellStockOf(ItemType.Stew) == 8, $"The caravan brings the tavern's shelf a visit's 12 ale and 8 stew ({shelf.SellStockOf(ItemType.Ale)}, {shelf.SellStockOf(ItemType.Stew)}).");
            Assert(shelf.TreasuryGold == till - (12u * 2 + 8u * 4) && ledger.GetSinkTotal(SupplyService.TavernSinkName) == 12u * 2 + 8u * 4, $"Paid from its till into {SupplyService.TavernSinkName} ({shelf.TreasuryGold}g).");
            Assert(!sim.ActiveStalls[0].Trades(ItemType.Ale) && !sim.ActiveStalls[0].Trades(ItemType.Stew), "The stall gets none.");
            Assert(Balanced(sim, world, ledger, out int discrepancy), $"The ledger balances with the till ({discrepancy}g).");

            // What the hall makes replaces the caravan's (Epic PLACES plan 2, T.6, D7): ale once the barrel stands; stew once the kitchen has its cook
            businesses.At(0).Account = businesses[0].Account.WithStock(ItemType.Ale, 0).WithStock(ItemType.Stew, 0);
            workshops.Raise(workshops.IndexOf(StationKind.Kitchen));
            workshops.Raise(workshops.IndexOf(StationKind.BrewBarrel));
            sim.Tick(interval);
            shelf = businesses[0].Account;
            Assert(shelf.SellStockOf(ItemType.Ale) == 0 && shelf.SellStockOf(ItemType.Stew) == 8,
                $"With the barrel standing no ale comes; with the kitchen standing but nobody cooking, stew still does ({shelf.SellStockOf(ItemType.Ale)}, {shelf.SellStockOf(ItemType.Stew)}).");
            var cook = HeadlessEntities.Crawler(world, sim, null, Vec2.Zero, id: EntityId.Generate()).Agent;
            cook.Inventory.Gold = 0;
            cook.Personality = new Simpiens.Cognition.Contracts.AgentPersonality(0f, 0.1f, 0f, 0f, 0f);
            cook.Memory.SetAffinity(keeper.AgentId, new Simpiens.Cognition.Social.AffinityRecord(40, 60, 0, 0, 1, 0));
            Assert(workshops.Hire(sim, cook.AgentId, workshops.IndexOf(StationKind.Kitchen), 6, (uint)sim.CurrentTick, employer: keeper.AgentId) == Simpiens.Simulation.Workshops.WorkshopRules.Check.Ok, "The innkeeper hires a cook.");
            businesses.At(0).Account = businesses[0].Account.WithStock(ItemType.Stew, 0);
            sim.Tick(interval);
            Assert(businesses[0].Account.SellStockOf(ItemType.Stew) == 0, $"With its cook, the caravan brings no stew ({businesses[0].Account.SellStockOf(ItemType.Stew)}).");
            Assert(Balanced(sim, world, ledger, out discrepancy), $"The ledger balances, the cook's wage from the till ({discrepancy}g).");
        }

        private void ValidateTheInnkeeperBuysItsInputs()
        {
            var (sim, world, ledger, keeper) = OpenTavern();
            var businesses = sim.Businesses;
            var workshops = sim.Workshops;
            int kitchen = workshops.IndexOf(StationKind.Kitchen), barrel = workshops.IndexOf(StationKind.BrewBarrel);
            workshops.Raise(kitchen);
            workshops.Raise(barrel);
            Assert(workshops.SetOrder(sim, kitchen, ItemType.Stew, Simpiens.Simulation.Workshops.WorkshopRules.KeepStocked)
                && workshops.SetOrder(sim, barrel, ItemType.Ale, Simpiens.Simulation.Workshops.WorkshopRules.KeepStocked), "The kitchen and the barrel keep the shelf stocked.");
            var shelf = businesses[0].Account;
            Assert(shelf.Trades(ItemType.Ration) && shelf.Trades(ItemType.MedicinalHerb) && shelf.SellPriceOf(ItemType.Ration) == 0, "The shelf holds what the hall makes from, neither bought nor sold there.");
            sim.UpdateStall(sim.ActiveStalls[0].WithStock(ItemType.MedicinalHerb, 20));
            var stall = sim.ActiveStalls[0];
            uint till = shelf.TreasuryGold, treasury = stall.TreasuryGold;
            int rations = stall.StockOf(ItemType.Ration);

            // When its makers' hours begin, 14:00 (D.2): stew's keep level 8 (four makes: 4 rations, 4 herbs), ale's 12 (three batches: 6 herbs)
            uint opening = (uint)(2 * Simpiens.Simulation.Workshops.ShiftBlocks.TicksEach);
            businesses.Tick(sim, workshops, null, opening);
            shelf = businesses[0].Account;
            stall = sim.ActiveStalls[0];
            uint rationPrice = stall.SellPriceOf(ItemType.Ration), herbPrice = stall.BuyPriceOf(ItemType.MedicinalHerb);
            uint cost = 4 * rationPrice + 10 * herbPrice;
            Assert(shelf.StockOf(ItemType.Ration) == 4 && shelf.StockOf(ItemType.MedicinalHerb) == 10, $"The innkeeper buys 4 rations and 10 herbs, for both stations together ({shelf.StockOf(ItemType.Ration)}, {shelf.StockOf(ItemType.MedicinalHerb)}).");
            Assert(stall.StockOf(ItemType.Ration) == rations - 4 && stall.StockOf(ItemType.MedicinalHerb) == 10, "Off the stall's shelf.");
            Assert(shelf.TreasuryGold == till - cost && stall.TreasuryGold == treasury + cost, $"Rations at the stall's price, herbs at its buy price: {cost}g from the till to the treasury.");
            Assert(Balanced(sim, world, ledger, out int discrepancy), $"The ledger balances ({discrepancy}g).");
            businesses.Tick(sim, workshops, null, opening + 1);
            Assert(businesses[0].Account.StockOf(ItemType.Ration) == 4, "Once, as its makers' hours begin.");

            // The barrel brews from the shelf into it
            for (long t = 0; t <= DayClock.Hours(8); t++) workshops.TickUnworked(sim, opening + (uint)t);
            shelf = businesses[0].Account;
            Assert(shelf.SellStockOf(ItemType.Ale) == 4 && shelf.StockOf(ItemType.MedicinalHerb) <= 8, $"The barrel brews four ales onto the tavern's shelf from its herbs ({shelf.SellStockOf(ItemType.Ale)} ale, {shelf.StockOf(ItemType.MedicinalHerb)} herbs).");
            Assert(!sim.ActiveStalls[0].Trades(ItemType.Ale), "Nothing of it on the stall.");
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("[TavernMenuValidator] FAILED: " + message);
        }
    }
}
