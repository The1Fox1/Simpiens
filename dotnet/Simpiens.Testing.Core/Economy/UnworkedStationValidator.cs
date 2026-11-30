using System;
using Simpiens.Simulation;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Items;
using Simpiens.Simulation.Workshops;
using Simpiens.Simulation.World;

namespace Simpiens.Testing.Economy
{
    /// <summary>
    /// A station that works by itself (Epic PLACES plan 2, T.4, D5, D6), on a test map with one brew barrel: nobody is hired at it;
    /// built and ordered, a batch takes its herbs as it starts, ferments its eight game hours with nobody, and stocks four ale; an
    /// unbuilt or unordered barrel does nothing; a keep-stocked order never runs out, starts no batch while the stall holds the keep
    /// level, and starts again once it sells. Runs as a test (ValidatorTests).
    /// </summary>
    public class UnworkedStationValidator
    {
        private const int Barrel = 0;

        public void RunAllValidationTests()
        {
            TestLog.Log("[UnworkedStationValidator] Beginning validation of stations that work by themselves...");
            ValidateTheRowAndTheRecipe();
            ValidateABatch();
            ValidateKeepStocked();
            TestLog.Log("<color=green>[UnworkedStationValidator] ALL 3 TESTS PASSED SUCCESSFULLY!</color>");
        }

        private static void ValidateTheRowAndTheRecipe()
        {
            var row = StationTable.Get(StationKind.BrewBarrel);
            Assert(row.Work == StationWork.Craft && row.Worker == StationWorker.None && row.Cost == StationCost.Barrel, "The brew barrel crafts, with nobody hired, at its own price.");
            var recipe = RecipeBook.For(ItemType.Ale);
            Assert(recipe != null && recipe.Station == StationKind.BrewBarrel && recipe.OutputCount == 4 && recipe.WorkTicks == DayClock.Hours(8)
                && recipe.InputCount == 1 && recipe.GetInput(0).Item == ItemType.MedicinalHerb && recipe.GetInput(0).Count == 2,
                "Its ale: four from two herbs, eight game hours' ferment.");
            var sim = NewYard(herbs: 10, out _);
            Assert(sim.Workshops.Build(sim, Barrel, 0) == WorkshopRules.Check.Ok, "It is built.");
            Assert(sim.Workshops.CanHire(sim, EntityId.Generate(), Barrel, 5, 0) == WorkshopRules.Check.NoArtisanHere, "Nobody is hired at it.");
            TestLog.Log("[PASS] Test 1: The brew barrel's row and its ale's recipe; nobody is hired at it.");
        }

        private static void ValidateABatch()
        {
            var sim = NewYard(herbs: 10, out _);
            for (uint t = 1; t <= 50; t++) sim.Workshops.TickUnworked(sim, t);
            Assert(Stock(sim, ItemType.MedicinalHerb) == 10, "Unbuilt, it takes nothing.");
            sim.Workshops.Build(sim, Barrel, 0);
            for (uint t = 51; t <= 100; t++) sim.Workshops.TickUnworked(sim, t);
            Assert(Stock(sim, ItemType.MedicinalHerb) == 10, "Built but not ordered, nothing.");
            Assert(sim.Workshops.Order(sim, Barrel, ItemType.Ale, 1) == WorkshopRules.Check.Ok, "It takes an order for one batch.");
            uint batch = DayClock.Hours(8);
            sim.Workshops.TickUnworked(sim, 101);
            Assert(Stock(sim, ItemType.MedicinalHerb) == 8 && sim.Workshops[Barrel].InputsTaken, "Its first tick takes two herbs.");
            for (uint t = 102; t < 100 + batch; t++) sim.Workshops.TickUnworked(sim, t);
            Assert(Stock(sim, ItemType.Ale) == 0, "Not a tick early.");
            sim.Workshops.TickUnworked(sim, 100 + batch);
            Assert(Stock(sim, ItemType.Ale) == 4 && !sim.Workshops[Barrel].HasOrder, "Eight game hours on, four ale on the shelf and the order done.");
            for (uint t = 101 + batch; t <= 200 + batch; t++) sim.Workshops.TickUnworked(sim, t);
            Assert(Stock(sim, ItemType.MedicinalHerb) == 8, "Its order done, it takes nothing more.");
            TestLog.Log("[PASS] Test 2: Built and ordered, a batch takes its herbs, ferments eight game hours with nobody, and stocks four ale.");
        }

        private static void ValidateKeepStocked()
        {
            var sim = NewYard(herbs: 40, out var economy);
            int level = WorkshopRules.KeepLevel(economy, ItemType.Ale);
            Assert(level == economy.Supply.Terms(ItemType.Ale).Limit && level == 12, "Ale is kept at the caravan's limit for it, 12.");
            sim.Workshops.Build(sim, Barrel, 0);
            Assert(sim.Workshops.Order(sim, Barrel, ItemType.Ale, WorkshopRules.KeepStocked) == WorkshopRules.Check.Ok, "It takes a keep-stocked order.");
            uint batch = DayClock.Hours(8), t = 1;
            for (; t <= 5 * batch; t++) sim.Workshops.TickUnworked(sim, t);
            Assert(Stock(sim, ItemType.Ale) == 12 && Stock(sim, ItemType.MedicinalHerb) == 34, "Three batches fill the shelf to 12, and no fourth starts.");
            Assert(sim.Workshops[Barrel].HasOrder && sim.Workshops[Barrel].Remaining == WorkshopRules.KeepStocked, "The order never runs out.");
            var stall = sim.ActiveStalls[0];
            sim.UpdateStall(stall.WithStock(ItemType.Ale, 9)); // three sold
            sim.Workshops.TickUnworked(sim, t++);
            Assert(Stock(sim, ItemType.MedicinalHerb) == 32, "Sold below the level, a batch starts.");
            for (uint end = t + batch; t < end; t++) sim.Workshops.TickUnworked(sim, t);
            Assert(Stock(sim, ItemType.Ale) == 13, "It finishes the batch it started, over the level by what the batch makes.");
            TestLog.Log("[PASS] Test 3: A keep-stocked order never runs out, starts no batch while the shelf holds the keep level, and starts again once it sells.");
        }

        private static SimulationManager NewYard(ushort herbs, out EconomyTuning economy)
        {
            var map = new MapDefinitionBuilder("BarrelYard", new RectF(-10f, -10f, 20f, 20f))
                .Sector(1, "Yard", "A yard with a brew barrel.", new RectF(-10f, -10f, 20f, 20f))
                .Station("barrel", StationKind.BrewBarrel, new Vec2(0f, 0f), 1.5f)
                .Build();
            var sectors = new SectorRegistry();
            sectors.Load(map);
            var ledger = new EconomyLedger();
            var sim = new SimulationManager(new WorldRegistry(), null, sectors: sectors, economyLedger: ledger);
            economy = sim.Economy;
            var stall = TestStalls.Stall(EntityId.Generate(), Vec2.Zero, herbStock: herbs, treasuryGold: 1000)
                .WithGood(new StallGood(ItemType.Ale, StallRole.Sells, 4, 0));
            sim.RegisterTradeStall(stall);
            ledger.RecordFaucet(1000, "InitialSeed");
            return sim;
        }

        private static int Stock(SimulationManager sim, ItemType item) => sim.ActiveStalls[0].StockOf(item);

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("[UnworkedStationValidator] FAILED: " + message);
        }
    }
}
