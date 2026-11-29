using System;
using System.Collections.Generic;
using Simpiens.Cognition;
using Simpiens.Cognition.Contracts;
using Simpiens.Core.Session.Layouts;
using Simpiens.Entities;
using Simpiens.Simulation;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Life;
using Simpiens.Simulation.Places;
using Simpiens.Simulation.World;
using Simpiens.Testing.Environment;

namespace Simpiens.Testing.Life
{
    /// <summary>
    /// Service at a business's tables (Epic PLACES plan 3, V.1–V.3, D8, D9), on Floor 1's tavern with its innkeeper. Ordering (V.1): a
    /// patron seated for a supper orders a stew and waits, seated, its spell not begun and nothing paid; with none on the shelf (or every
    /// one ordered already) or a purse short of the price it is refused and chooses again; past its patience (20 game minutes) it gives
    /// up with its thought, its order withdrawn. Runs as a test (ValidatorTests).
    /// </summary>
    public class ServiceValidator
    {
        private SimulationClock _clock;
        private SimulationManager _sim;
        private WorldRegistry _world;
        private EconomyLedger _ledger;
        private AgentState _keeper;
        private int _tavern;

        public void RunAllValidationTests()
        {
            TestLog.Log("[ServiceValidator] Beginning service validation...");
            ValidateAnOrderWaits();
            ValidateRefusals();
            ValidatePatienceRunsOut();
            TestLog.Log("<color=green>[ServiceValidator] ALL 3 TESTS PASSED SUCCESSFULLY!</color>");
        }

        private void Setup(ushort stew)
        {
            _clock = new SimulationClock();
            _world = new WorldRegistry();
            _ledger = new EconomyLedger();
            var sectors = new SectorRegistry();
            sectors.Load(Floor1Layout.Definition);
            _sim = new SimulationManager(_world, null, clock: _clock, groupRegistry: new GroupRegistry(), sectors: sectors, economyLedger: _ledger);
            _sim.SetEconomy(EconomyTuning.Default);
            var goods = new List<StallGood>(TradeStallData.GoodsCapacity);
            EconomyTuning.Default.StallGoods(goods);
            var stall = new TradeStallData(EntityId.Generate(), Vec2.Zero, 100, 3f);
            foreach (var good in goods) stall = stall.WithGood(good);
            _sim.RegisterTradeStall(stall);
            _ledger.RecordFaucet(100, "InitialSeed");
            _keeper = HeadlessEntities.Crawler(_world, _sim, null, Floor1Layout.Definition.Stations[_sim.Workshops.IndexOf(Simpiens.Simulation.Items.StationKind.Bar)].Position).Agent;
            _keeper.Inventory.Gold = 0;
            _sim.OpenBusinesses();
            _sim.Businesses.At(0).Account = _sim.Businesses[0].Account.WithStock(ItemType.Stew, stew);
            _tavern = -1;
            for (int v = 0; v < Floor1Layout.Definition.Venues.Count; v++) if (Floor1Layout.Definition.Venues[v].Key == Floor1Layout.TavernVenue) _tavern = v;
        }

        private TestCrawler Patron(int seat, int gold)
        {
            var at = Floor1Layout.Definition.Venues[_tavern].Seats[seat];
            var patron = HeadlessEntities.Crawler(_world, _sim, null, at);
            patron.Agent.Inventory.Gold = gold;
            _ledger.RecordFaucet((uint)gold, "TestPurse");
            return patron;
        }

        private static ActiveIntentState Supper(TestCrawler patron, int venue, int seat) =>
            new ActiveIntentState { Intent = new RecreateIntent(patron.Node.Id, venue, Activity.Supper, seat, null), CurrentWaypointIndex = 0, LastSampledPosition = patron.Node.Position };

        // One tick of the patron's spell at tick t
        private IntentResult Step(TestCrawler patron, ActiveIntentState state, long t)
        {
            _clock.ResumeAt(t);
            return _sim.ExecuteIntent(patron.Node, state);
        }

        private void ValidateAnOrderWaits()
        {
            Setup(stew: 2);
            var patron = Patron(0, 25);
            var state = Supper(patron, _tavern, 0);
            var result = IntentResult.InProgress;
            for (long t = 1; t <= 20 && result == IntentResult.InProgress; t++) result = Step(patron, state, t);
            var recreate = (RecreateIntent)state.Intent;
            var orders = _sim.Businesses.Orders;
            Assert(result == IntentResult.InProgress && recreate.OrderId != 0 && !recreate.Begun, $"Seated, it orders and waits ({result}).");
            Assert(orders.Count == 1 && orders[0].Patron == patron.Node.Id && orders[0].Item == ItemType.Stew && orders[0].State == OrderState.Waiting && orders[0].Venue == _tavern,
                "Its order stands in the tavern's queue: a stew, waiting.");
            Assert(patron.Agent.VisualState == AgentVisualState.Seated && patron.Agent.Inventory.Gold == 25 && _sim.Businesses[0].Account.SellStockOf(ItemType.Stew) == 2,
                "It waits seated, nothing paid, the shelf untouched until it's served.");
            TestLog.Log("[PASS] Test 1: a patron seated for a supper orders a stew and waits, seated, its spell not begun.");
        }

        private void ValidateRefusals()
        {
            Setup(stew: 0);
            var patron = Patron(0, 25);
            Assert(_sim.RunToCompletion(patron.Node, Supper(patron, _tavern, 0), 30) == IntentResult.Failed && _sim.Businesses.Orders.Count == 0, "With no stew on the shelf it is refused and chooses again.");

            Setup(stew: 1);
            var first = Patron(0, 25);
            var second = Patron(1, 25);
            var firstState = Supper(first, _tavern, 0);
            for (long t = 1; t <= 20; t++) Step(first, firstState, t);
            Assert(_sim.Businesses.Orders.Count == 1, "The one stew is ordered.");
            Assert(_sim.RunToCompletion(second.Node, Supper(second, _tavern, 1), 30) == IntentResult.Failed && _sim.Businesses.Orders.Count == 1, "Ordered already, it's refused to the next.");

            Setup(stew: 3);
            var poor = Patron(0, 5);
            Assert(_sim.RunToCompletion(poor.Node, Supper(poor, _tavern, 0), 30) == IntentResult.Failed && _sim.Businesses.Orders.Count == 0, "Short of its price, it orders nothing.");
            TestLog.Log("[PASS] Test 2: refused with none on the shelf, or every one ordered already, or a purse short of the price.");
        }

        private void ValidatePatienceRunsOut()
        {
            Setup(stew: 2);
            var patron = Patron(0, 25);
            var state = Supper(patron, _tavern, 0);
            uint patience = BusinessService.PatienceTicks(EconomyTuning.Default);
            Assert(patience == 20 * DayClock.TicksPerMinute, $"Its patience is 20 game minutes ({patience} ticks).");
            var result = IntentResult.InProgress;
            long t = 1;
            for (; t <= 20 && result == IntentResult.InProgress; t++) result = Step(patron, state, t);
            uint ordered = ((RecreateIntent)state.Intent).OrderedAt;
            for (; t < ordered + patience && result == IntentResult.InProgress; t++) result = Step(patron, state, t);
            Assert(result == IntentResult.InProgress, "Within its patience it waits on.");
            result = Step(patron, state, ordered + patience);
            Assert(result == IntentResult.Failed && _sim.Businesses.Orders.Count == 0, $"Its patience run out, it gives up unserved, its order withdrawn ({result}).");
            Assert(ThoughtRules.Holds(patron.Agent.Life, Thought.WaitedUnserved, (uint)(ordered + patience)) && patron.Agent.Inventory.Gold == 25, "It thinks it waited and nobody served it, and paid nothing.");
            TestLog.Log("[PASS] Test 3: past its patience it gives up with its thought, its order withdrawn.");
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("[ServiceValidator] FAILED: " + message);
        }
    }
}
