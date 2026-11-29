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
    /// up with its thought, its order withdrawn. Serving (V.2): the oldest order goes to a hand on shift at the bar, the server first and
    /// the innkeeper with no server on shift, its station order carrying it; at the bar the hand takes the item from the shelf into its
    /// hands and carries it to the seat. Delivery (V.3): handed over, the patron pays the till, its supper begins and the serving is told;
    /// a patron gone before delivery leaves the item to the shelf, as one who can't pay any more. The ledger balances with the till.
    /// Runs as a test (ValidatorTests).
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
            ValidateTheOrderIsAssigned();
            ValidateServedAndPaid();
            ValidateTheItemGoesBack();
            TestLog.Log("<color=green>[ServiceValidator] ALL 6 TESTS PASSED SUCCESSFULLY!</color>");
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

        private AgentState _server;
        private int _bar;
        private static readonly long Evening = 3L * Simpiens.Simulation.Workshops.ShiftBlocks.TicksEach + 7; // 18:00, the tavern's hours

        // The tavern with its innkeeper and a server on the evening's hours, both at the bar
        private void SetupStaff(ushort stew)
        {
            Setup(stew);
            _bar = _sim.Workshops.IndexOf(Simpiens.Simulation.Items.StationKind.Bar);
            var counter = Floor1Layout.Definition.Stations[_bar].Position;
            _server = HeadlessEntities.Crawler(_world, _sim, null, counter + new Vec2(0.4f, 0f)).Agent;
            _server.Inventory.Gold = 0;
            _server.Personality = new AgentPersonality(0f, 0.1f, 0.5f, 0.5f, 0.5f);
            _server.Memory.SetAffinity(_keeper.AgentId, new Simpiens.Cognition.Social.AffinityRecord(40, 60, 0, 0, 1, 0));
            Assert(_sim.Workshops.Hire(_sim, _server.AgentId, _bar, 6, 0, employer: _keeper.AgentId) == Simpiens.Simulation.Workshops.WorkshopRules.Check.Ok
                && _sim.Workshops.KeepHours(_server.AgentId, Simpiens.Simulation.Workshops.ShiftBlocks.EveningShift), "A server keeps the bar's evening beside the innkeeper.");
        }

        // The patron seated and its order placed, at the evening's tick
        private (TestCrawler Patron, ActiveIntentState State, ushort Order) Ordered(int seat)
        {
            var patron = Patron(seat, 25);
            var state = Supper(patron, _tavern, seat);
            for (long t = Evening; t < Evening + 20 && ((RecreateIntent)state.Intent).OrderId == 0; t++) Step(patron, state, t);
            ushort id = ((RecreateIntent)state.Intent).OrderId;
            Assert(id != 0, "The patron orders.");
            return (patron, state, id);
        }

        private void ValidateTheOrderIsAssigned()
        {
            SetupStaff(stew: 3);
            var (_, _, id) = Ordered(0);
            var businesses = _sim.Businesses;
            businesses.AssignOrders(_sim, _sim.Workshops, (uint)Evening + 20);
            Assert(businesses.TryGetOrder(id, out var order) && order.State == OrderState.Assigned && order.Server == _server.AgentId, "The order goes to the server first.");
            var serve = businesses.ServeFor(_server.AgentId);
            Assert(serve.OrderId == id && serve.Item == ItemType.Stew && !serve.Carried && businesses.ServeFor(_keeper.AgentId).OrderId == 0, "Its station order carries it; the innkeeper serves nothing.");
            Assert(_sim.Workshops.OrderFor(_server.AgentId, (uint)Evening + 20).WithServe(serve).Serve.OrderId == id, "Copied onto its station order for cognition.");
            businesses.AssignOrders(_sim, _sim.Workshops, (uint)Evening + 21);
            var (_, _, second) = Ordered(1);
            businesses.AssignOrders(_sim, _sim.Workshops, (uint)Evening + 40);
            Assert(businesses.TryGetOrder(second, out var next) && next.Server == _keeper.AgentId, "The server busy, the next order goes to the innkeeper.");

            Assert(_sim.Workshops.KeepHours(_server.AgentId, Simpiens.Simulation.Workshops.ShiftBlocks.DayShift), "The server's hours move to the day.");
            businesses.AssignOrders(_sim, _sim.Workshops, (uint)Evening + 41);
            Assert(businesses.TryGetOrder(id, out order) && order.Server != _server.AgentId, "Off shift, its order is taken back from it.");
            TestLog.Log("[PASS] Test 4: the oldest order goes to the server on shift, then the innkeeper; taken back from a hand off shift.");
        }

        private void ValidateServedAndPaid()
        {
            SetupStaff(stew: 2);
            int served = 0;
            uint takings = 0;
            _sim.Served += (who, item, price) => { served++; takings += price; };
            var (patron, patronState, id) = Ordered(0);
            var businesses = _sim.Businesses;
            uint till = businesses[0].Account.TreasuryGold;
            long t = Evening + 20;
            businesses.AssignOrders(_sim, _sim.Workshops, (uint)t);
            var serverNode = _world.GetEntity(_server.AgentId);
            _server.Station = _sim.Workshops.OrderFor(_server.AgentId, (uint)t).WithServe(businesses.ServeFor(_server.AgentId));
            var seat = Floor1Layout.Definition.Venues[_tavern].Seats[0];
            var path = new Simpiens.Cognition.Pathfinding.PathResponse();
            path.Initialize(4, null);
            path.Waypoints[0] = seat;
            path.Length = 1;
            path.IsValid = true;
            var serveState = new ActiveIntentState { Intent = new ServeIntent(_server.AgentId, id, path), CurrentWaypointIndex = 0, LastSampledPosition = serverNode.Position };
            _clock.ResumeAt(++t);
            var result = _sim.ExecuteIntent(serverNode, serveState);
            Assert(businesses.TryGetOrder(id, out var order) && order.State == OrderState.Carried && businesses.CarriedBy(_server.AgentId) == ItemType.Stew
                && businesses[0].Account.SellStockOf(ItemType.Stew) == 1, "At the bar, the server takes the stew from the shelf into its hands.");
            for (int i = 0; i < 600 && result == IntentResult.InProgress; i++)
            {
                _clock.ResumeAt(++t);
                result = _sim.ExecuteIntent(serverNode, serveState);
            }
            Assert(result == IntentResult.Success && (seat - serverNode.Position).Magnitude <= Simpiens.Cognition.Planning.Handlers.ServeIntentHandler.HandReach + 0.01f, $"It carries it to the seat ({result}).");
            Assert(businesses.TryGetOrder(id, out order) && order.State == OrderState.Served && patron.Agent.Inventory.Gold == 15 && businesses[0].Account.TreasuryGold == till + 10,
                "Handed over, the patron pays the till 10g.");
            Assert(served == 1 && takings == 10, $"The serving is told at its price ({served}, {takings}g).");
            patron.Agent.Hunger = 50f;
            Assert(Step(patron, patronState, ++t) == IntentResult.InProgress && ((RecreateIntent)patronState.Intent).Begun && System.Math.Abs(patron.Agent.Hunger - 10f) < 0.01f
                && businesses.Orders.Count == 0, "Its supper begins, eaten, the order done.");
            uint purses = (uint)(patron.Agent.Inventory.Gold + _server.Inventory.Gold + _keeper.Inventory.Gold);
            Assert(_ledger.ValidateConservation(_sim.ActiveStalls[0].TreasuryGold, purses, businesses.TotalTill, out int discrepancy), $"The ledger balances with the till ({discrepancy}g).");
            TestLog.Log("[PASS] Test 5: the server takes the stew at the bar, carries it to the seat and hands it over; the patron pays the till and its supper begins.");
        }

        private void ValidateTheItemGoesBack()
        {
            SetupStaff(stew: 2);
            var (patron, _, id) = Ordered(0);
            var businesses = _sim.Businesses;
            businesses.AssignOrders(_sim, _sim.Workshops, (uint)Evening + 20);
            Assert(businesses.Take(id, _server.AgentId) && businesses[0].Account.SellStockOf(ItemType.Stew) == 1, "The stew in the server's hands.");
            businesses.Withdraw(patron.Node.Id);
            Assert(businesses.Orders.Count == 0 && businesses[0].Account.SellStockOf(ItemType.Stew) == 2 && businesses.CarriedBy(_server.AgentId) == ItemType.None,
                "Its patron gone before delivery, the stew goes back to the shelf.");

            var (poor, poorState, second) = Ordered(1);
            businesses.AssignOrders(_sim, _sim.Workshops, (uint)Evening + 40);
            Assert(businesses.Take(second, _server.AgentId), "The next stew taken.");
            poor.Agent.Inventory.Gold = 0;
            _ledger.RecordSink(25, "TestPurse");
            Assert(!businesses.Deliver(second, _server.AgentId, _sim) && businesses.Orders.Count == 0 && businesses[0].Account.SellStockOf(ItemType.Stew) == 2,
                "A patron who can't pay any more: the stew back to the shelf, the order withdrawn.");
            Assert(Step(poor, poorState, Evening + 41) == IntentResult.Failed, "And its patron chooses again.");
            TestLog.Log("[PASS] Test 6: an item goes back to the shelf when its patron is gone or can't pay.");
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("[ServiceValidator] FAILED: " + message);
        }
    }
}
