using Simpiens.Testing.Environment;
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Simpiens.Cognition;
using Simpiens.Cognition.Contracts;
using Simpiens.Cognition.Inventory;
using Simpiens.Cognition.Planning;
using Simpiens.Cognition.Planning.Actions;
using Simpiens.Cognition.Planning.Goals;
using Simpiens.Entities;
using Simpiens.Simulation;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Spatial;

namespace Simpiens.Testing.Economy
{
    /// <summary>
    /// Automated domain validation suite for Epic 9 Slice 2:
    /// The Trade Stall & Commercial Exchange.
    /// Runs as a test (ValidatorTests), never at boot.
    /// </summary>
    public class TradeTransactionValidator
    {
        public void Start()
        {
            TestLog.Log("[TradeTransactionValidator] Beginning automated validation of Epic 9 Slice 2...");

            ValidateTradeStallLayoutAndZeroAlloc();
            ValidateBuyProvisionsAtomicTransfer();
            ValidateBuyProvisionsInsufficientFunds();
            ValidateBuyProvisionsInventoryFull();
            ValidateSellSalvageAtomicTransfer();
            ValidateTradeToAffinityFairPrice();
            ValidateTradeToAffinityPriceGouging();
            ValidateFairnessJudgedByTheCrawler();
            ValidateSaleTrustFollowsTheSellersMinimum();
            ValidateFullStallRefusesSalvage();
            ValidateStallInArrearsBuysNoSalvageButSellsRations();
            ValidateGOAPCommercialPlanResolution();
            ValidateBountyItemsAreNotSold();
            ValidateStallRationsAreKnownFood();
            ValidateBuyHazardGearIsWorn();
            ValidateHazardGearPurchaseRefusals();
            ValidateTheStallsGoodsTable();

            TestLog.Log("<color=green>[TradeTransactionValidator] ALL 17 DOMAIN TESTS PASSED SUCCESSFULLY!</color>");
        }

        private void ValidateTradeStallLayoutAndZeroAlloc()
        {
            int stallSize = Marshal.SizeOf<TradeStallData>();
            // 96 since item system I5 (was 64): the stall's goods are a table of 8, so items can be added without changing its
            // layout; it is 84 bytes, and the outpost has one stall
            // 136 since Epic 10 Part 2 (W3's ten goods, W4's grades and worn pieces on each); 196 since Epic 10 Part 3's K1.2 (a
            // table of 16); 276 since K4.4 (a table of 24, D25): still a small copy for cognition
            // 516 since Epic LIFE-2 plan 2 (L5.1, format 18: a table of 48 for personal goods plus headroom)
            Assert(stallSize <= 516, $"TradeStallData size ({stallSize} bytes) exceeds 516-byte threshold.");

            // Verify default empty state
            Assert(!TradeStallData.Empty.IsActive, "TradeStallData.Empty has IsActive == false.");
            Assert(TradeStallData.Empty.StallEntityId == default, "TradeStallData.Empty has default EntityId.");

            // Verify constructor and immutable modifiers
            var stallId = EntityId.Generate();
            var stall = TestStalls.Stall(stallId, new Vec2(5f, 10f), rationSellPrice: 5, rationStock: 40, oreBuyPrice: 8, oreStock: 0, herbBuyPrice: 12, herbStock: 0, treasuryGold: 600, interactionRadius: 3.0f);

            Assert(stall.IsActive, "Stall is active.");
            Assert(stall.StallEntityId == stallId, "Stall entity ID preserved.");
            Assert(stall.Position == new Vec2(5f, 10f), "Stall position preserved.");
            Assert(stall.RationSellPrice == 5, "Ration sell price is 5.");
            Assert(stall.RationStock == 40, "Ration stock is 40.");
            Assert(stall.TreasuryGold == 600, "Treasury gold is 600.");
            Assert(stall.InteractionRadius == 3.0f, "Interaction radius is 3.0f.");

            var updatedStock = stall.WithStock(rationStock: 35, oreStock: 10, herbStock: 5);
            Assert(updatedStock.RationStock == 35 && updatedStock.OreStock == 10 && updatedStock.HerbStock == 5, "WithStock updated stocks properly.");
            Assert(updatedStock.TreasuryGold == 600, "Treasury preserved across WithStock.");

            var updatedTreasury = stall.WithTreasury(750);
            Assert(updatedTreasury.TreasuryGold == 750, "WithTreasury updated treasury gold.");

            var updatedPrices = stall.WithPrices(rationSellPrice: 7, oreBuyPrice: 10, herbBuyPrice: 15);
            Assert(updatedPrices.RationSellPrice == 7 && updatedPrices.OreBuyPrice == 10 && updatedPrices.HerbBuyPrice == 15, "WithPrices updated prices.");

            // Test SharedWorldSnapshot buffer integration
            var snapshot = new SharedWorldSnapshot(10, 10, 2.0f, 8, _ => { });
            Assert(snapshot.ActiveStallCount == 0, "Snapshot starts with 0 active stalls.");

            TradeStallData[] testStalls = new TradeStallData[] { stall };
            snapshot.SetStalls(testStalls, 1);
            Assert(snapshot.ActiveStallCount == 1, "Snapshot ActiveStallCount is 1 after SetStalls.");

            bool found = snapshot.TryGetStall(stallId, out var foundStall);
            Assert(found && foundStall.StallEntityId == stallId, "TryGetStall successfully retrieved stall from snapshot.");

            snapshot.Clear();
            Assert(snapshot.ActiveStallCount == 0, "Snapshot ActiveStallCount cleared to 0.");

            TestLog.Log("[TradeTransactionValidator] Test 1 Passed: TradeStallData unmanaged layout and snapshot buffering verified.");
        }

        private void ValidateBuyProvisionsAtomicTransfer()
        {
            var registry = new WorldRegistry();
            var clock = new SimulationClock();
            var simManager = new SimulationManager(registry, null, clock);

            var stallId = EntityId.Generate();
            var stall = TestStalls.Stall(stallId, Vec2.Zero, rationSellPrice: 5, rationStock: 50, treasuryGold: 500);
            simManager.RegisterTradeStall(stall);

            var goCrawler = HeadlessEntities.Crawler(null, simManager, clock, new Vec2(0f, 0.5f), id: EntityId.Generate(), name: "[Test_Buyer]", register: false);
            var node = goCrawler.Node;
            var agent = goCrawler.Agent;
            agent.Inventory.Gold = 10;
            registry.Register(node);

            var intentState = new ActiveIntentState
            {
                Intent = new TradeIntent(node.Id, stallId, TradeActionType.BuyItem, ItemType.Ration, quantity: 1),
                CurrentWaypointIndex = 0,
                LastSampledPosition = node.Position
            };

            var result = simManager.RunToCompletion(node, intentState);
            Assert(result == IntentResult.Success, $"ExecuteIntent returned {result} instead of Success.");

            // Verify agent wallet and inventory
            Assert(agent.Inventory.Gold == 5, $"Agent gold is {agent.Inventory.Gold} instead of 5.");
            Assert(agent.Inventory.HasItem(ItemType.Ration, 1), "Agent inventory contains 1 Ration.");

            // Verify stall state
            Assert(simManager.TryGetTradeStall(stallId, out var updatedStall), "Stall found in manager.");
            Assert(updatedStall.RationStock == 49, $"Stall stock is {updatedStall.RationStock} instead of 49.");
            Assert(updatedStall.TreasuryGold == 505, $"Stall treasury is {updatedStall.TreasuryGold} instead of 505.");

            HeadlessEntities.Remove(registry, goCrawler);
            TestLog.Log("[TradeTransactionValidator] Test 2 Passed: BuyProvisions atomic item and currency transfer verified.");
        }

        private void ValidateBuyProvisionsInsufficientFunds()
        {
            var registry = new WorldRegistry();
            var clock = new SimulationClock();
            var simManager = new SimulationManager(registry, null, clock);

            var stallId = EntityId.Generate();
            var stall = TestStalls.Stall(stallId, Vec2.Zero, rationSellPrice: 5, rationStock: 50, treasuryGold: 500);
            simManager.RegisterTradeStall(stall);

            var goCrawler = HeadlessEntities.Crawler(null, simManager, clock, new Vec2(0f, 0.5f), id: EntityId.Generate(), name: "[Test_Poor_Buyer]", register: false);
            var node = goCrawler.Node;
            var agent = goCrawler.Agent;
            agent.Inventory.Gold = 2; // Not enough for 5 gold ration
            registry.Register(node);

            var intentState = new ActiveIntentState
            {
                Intent = new TradeIntent(node.Id, stallId, TradeActionType.BuyItem, ItemType.Ration, quantity: 1),
                CurrentWaypointIndex = 0,
                LastSampledPosition = node.Position
            };

            var result = simManager.RunToCompletion(node, intentState);
            Assert(result == IntentResult.Failed, $"ExecuteIntent returned {result} instead of Failed for insufficient funds.");

            // Verify agent state untouched
            Assert(agent.Inventory.Gold == 2, "Agent gold remains 2.");
            Assert(!agent.Inventory.HasItem(ItemType.Ration), "Agent does not have ration.");

            // Verify stall state untouched
            simManager.TryGetTradeStall(stallId, out var untouchedStall);
            Assert(untouchedStall.RationStock == 50, "Stall stock remains 50.");
            Assert(untouchedStall.TreasuryGold == 500, "Stall treasury remains 500.");

            HeadlessEntities.Remove(registry, goCrawler);
            TestLog.Log("[TradeTransactionValidator] Test 3 Passed: Insufficient funds buy attempt rejected without side-effects.");
        }

        private void ValidateBuyProvisionsInventoryFull()
        {
            var registry = new WorldRegistry();
            var clock = new SimulationClock();
            var simManager = new SimulationManager(registry, null, clock);

            var stallId = EntityId.Generate();
            var stall = TestStalls.Stall(stallId, Vec2.Zero, rationSellPrice: 5, rationStock: 50, treasuryGold: 500);
            simManager.RegisterTradeStall(stall);

            var goCrawler = HeadlessEntities.Crawler(null, simManager, clock, new Vec2(0f, 0.5f), id: EntityId.Generate(), name: "[Test_Full_Buyer]", register: false);
            var node = goCrawler.Node;
            var agent = goCrawler.Agent;
            agent.Inventory.Gold = 25;

            // Fill all 4 slots with distinct items
            agent.Inventory.TryAddItem(new ItemInstance(ItemType.IronOre, 1, 8), out _);
            agent.Inventory.TryAddItem(new ItemInstance(ItemType.MedicinalHerb, 1, 12), out _);
            agent.Inventory.TryAddItem(new ItemInstance(ItemType.ToolPickaxe, 1, 15), out _);
            agent.Inventory.TryAddItem(new ItemInstance(ItemType.HazardGear, 1, 20), out _);
            registry.Register(node);

            var intentState = new ActiveIntentState
            {
                Intent = new TradeIntent(node.Id, stallId, TradeActionType.BuyItem, ItemType.Ration, quantity: 1),
                CurrentWaypointIndex = 0,
                LastSampledPosition = node.Position
            };

            var result = simManager.RunToCompletion(node, intentState);
            Assert(result == IntentResult.Failed, $"ExecuteIntent returned {result} instead of Failed for full inventory.");

            // Verify gold not deducted
            Assert(agent.Inventory.Gold == 25, "Agent gold remains 25.");
            Assert(!agent.Inventory.HasItem(ItemType.Ration), "Agent did not receive ration.");

            HeadlessEntities.Remove(registry, goCrawler);
            TestLog.Log("[TradeTransactionValidator] Test 4 Passed: Full inventory purchase rejected safely.");
        }

        private void ValidateSellSalvageAtomicTransfer()
        {
            var registry = new WorldRegistry();
            var clock = new SimulationClock();
            var simManager = new SimulationManager(registry, null, clock);

            var stallId = EntityId.Generate();
            var stall = TestStalls.Stall(stallId, Vec2.Zero, oreBuyPrice: 8, oreStock: 0, treasuryGold: 500);
            simManager.RegisterTradeStall(stall);

            var goCrawler = HeadlessEntities.Crawler(null, simManager, clock, new Vec2(0f, 0.5f), id: EntityId.Generate(), name: "[Test_Seller]", register: false);
            var node = goCrawler.Node;
            var agent = goCrawler.Agent;
            agent.Inventory.Gold = 0;
            agent.Inventory.TryAddItem(new ItemInstance(ItemType.IronOre, 2, 8), out _);
            registry.Register(node);

            var intentState = new ActiveIntentState
            {
                Intent = new TradeIntent(node.Id, stallId, TradeActionType.SellItem, ItemType.IronOre, quantity: 2),
                CurrentWaypointIndex = 0,
                LastSampledPosition = node.Position
            };

            var result = simManager.RunToCompletion(node, intentState);
            Assert(result == IntentResult.Success, $"ExecuteIntent returned {result} instead of Success.");

            // Verify agent gained 16 gold and lost ore
            Assert(agent.Inventory.Gold == 16, $"Agent gold is {agent.Inventory.Gold} instead of 16.");
            Assert(!agent.Inventory.HasItem(ItemType.IronOre), "Agent inventory no longer contains IronOre.");

            // Verify stall state
            simManager.TryGetTradeStall(stallId, out var updatedStall);
            Assert(updatedStall.OreStock == 2, $"Stall ore stock is {updatedStall.OreStock} instead of 2.");
            Assert(updatedStall.TreasuryGold == 484, $"Stall treasury is {updatedStall.TreasuryGold} instead of 484.");

            HeadlessEntities.Remove(registry, goCrawler);
            TestLog.Log("[TradeTransactionValidator] Test 5 Passed: SellSalvage atomic item and currency transfer verified.");
        }

        private static (SimulationManager sim, WorldRegistry registry, EntityId stallId) GearStall(ushort price, ushort stock)
        {
            var registry = new WorldRegistry();
            var simManager = new SimulationManager(registry, null, new SimulationClock());
            var stallId = EntityId.Generate();
            simManager.RegisterTradeStall(TestStalls.Stall(stallId, Vec2.Zero, treasuryGold: 500, hazardGearSellPrice: price, hazardGearStock: stock));
            return (simManager, registry, stallId);
        }

        private static IntentResult BuyGear(SimulationManager simManager, WorldEntity node, EntityId stallId, ushort maxPrice = ushort.MaxValue)
        {
            return simManager.RunToCompletion(node, new ActiveIntentState
            {
                Intent = new TradeIntent(node.Id, stallId, TradeActionType.BuyItem, ItemType.HazardGear, quantity: 1, maxExpectedPricePerUnit: maxPrice),
                LastSampledPosition = node.Position
            });
        }

        /// <summary>
        /// Epic 10 G3: hazard gear bought at the stall is worn, not packed, with the tuning's life as its durability; gold
        /// moves through the ledger; a neutral crawler judges 40g fair against its calm gear value (40g), 20g generous.
        /// </summary>
        private void ValidateBuyHazardGearIsWorn()
        {
            var (simManager, registry, stallId) = GearStall(price: 40, stock: 2);
            var crawler = HeadlessEntities.Crawler(null, simManager, null, new Vec2(0f, 0.5f), id: EntityId.Generate(), name: "[Test_GearBuyer]", register: false);
            var node = crawler.Node;
            var agent = crawler.Agent;
            agent.Inventory.Gold = 50;
            registry.Register(node);

            Assert(BuyGear(simManager, node, stallId) == IntentResult.Success, "The gear purchase succeeds.");
            Assert(agent.Inventory.Gold == 10, $"The crawler paid 40g (gold {agent.Inventory.Gold}).");
            var worn = agent.Inventory.GetEquipped(Simpiens.Simulation.Items.EquipmentSlot.Body);
            ushort life = Simpiens.Simulation.Items.ItemCatalog.Get(ItemType.HazardGear).Equipment.Durability;
            Assert(worn.Type == ItemType.HazardGear && worn.Durability == life, $"The gear is worn with {life} ticks of life (got {worn}, durability {worn.Durability}).");
            Assert(agent.Inventory.OccupiedSlots == 0, "Worn gear takes no pack slot.");
            Assert(agent.Activity.GearPurchases == 1 && agent.Activity.RationPurchases == 0, "The tally counts a gear purchase, not a ration.");
            simManager.TryGetTradeStall(stallId, out var after);
            Assert(after.HazardGearStock == 1 && after.TreasuryGold == 540, $"The stall sold one (stock {after.HazardGearStock}, treasury {after.TreasuryGold}g).");
            Assert(simManager.EconomyLedger.Flows.Purchases == 1, "The ledger records the purchase.");
            var trust = agent.Memory.GetAffinity(SimulationManager.PlayerEntityId, 0).Trust;
            Assert(trust == 3, $"40g is fair to a neutral crawler: trust +3 (got {trust}).");

            var (cheapSim, cheapRegistry, cheapStall) = GearStall(price: 20, stock: 1);
            var bargain = HeadlessEntities.Crawler(null, cheapSim, null, new Vec2(0f, 0.5f), id: EntityId.Generate(), name: "[Test_GearBargain]", register: false);
            bargain.Agent.Inventory.Gold = 50;
            cheapRegistry.Register(bargain.Node);
            Assert(BuyGear(cheapSim, bargain.Node, cheapStall) == IntentResult.Success, "The cheap purchase succeeds.");
            var bargainTrust = bargain.Agent.Memory.GetAffinity(SimulationManager.PlayerEntityId, 0).Trust;
            Assert(bargainTrust == 10, $"20g is generous (at most 0.6 of 40g): trust +10 (got {bargainTrust}).");

            HeadlessEntities.Remove(registry, crawler);
            HeadlessEntities.Remove(cheapRegistry, bargain);
            TestLog.Log("[TradeTransactionValidator] Test 15 Passed: Hazard gear is bought, worn with its life, and judged by the buyer's calm value.");
        }

        /// <summary>Epic 10 G3: a gear purchase is refused, changing nothing, while gear is worn, above the crawler's price, when the stall has none, or when it can't pay.</summary>
        private void ValidateHazardGearPurchaseRefusals()
        {
            var (simManager, registry, stallId) = GearStall(price: 40, stock: 3);
            var crawler = HeadlessEntities.Crawler(null, simManager, null, new Vec2(0f, 0.5f), id: EntityId.Generate(), name: "[Test_GearRefused]", register: false);
            var node = crawler.Node;
            var agent = crawler.Agent;
            registry.Register(node);

            agent.Inventory.Gold = 30;
            Assert(BuyGear(simManager, node, stallId) != IntentResult.Success, "Refused: the crawler can't pay 40g.");
            agent.Inventory.Gold = 100;
            Assert(BuyGear(simManager, node, stallId, maxPrice: 35) != IntentResult.Success, "Refused: 40g is above what the crawler will pay.");
            Assert(BuyGear(simManager, node, stallId) == IntentResult.Success, "Bought.");
            Assert(BuyGear(simManager, node, stallId) != IntentResult.Success, "Refused: one piece of gear is worn at a time.");
            simManager.TryGetTradeStall(stallId, out var stall);
            Assert(agent.Inventory.Gold == 60 && stall.HazardGearStock == 2, $"Refusals change nothing (gold {agent.Inventory.Gold}, stock {stall.HazardGearStock}).");

            var (emptySim, emptyRegistry, emptyStall) = GearStall(price: 40, stock: 0);
            var other = HeadlessEntities.Crawler(null, emptySim, null, new Vec2(0f, 0.5f), id: EntityId.Generate(), name: "[Test_GearNone]", register: false);
            other.Agent.Inventory.Gold = 100;
            emptyRegistry.Register(other.Node);
            Assert(BuyGear(emptySim, other.Node, emptyStall) != IntentResult.Success && other.Agent.Inventory.GetEquipped(Simpiens.Simulation.Items.EquipmentSlot.Body).IsEmpty, "Refused: the stall has no gear.");

            HeadlessEntities.Remove(registry, crawler);
            HeadlessEntities.Remove(emptyRegistry, other);
            TestLog.Log("[TradeTransactionValidator] Test 16 Passed: Gear purchases are refused while worn, above the price, out of stock or unaffordable.");
        }

        /// <summary>
        /// Item system I5: a stall's goods are a table. A good is added or replaced in place; prices answer by role (the
        /// stall buys or sells it); stock and price changes leave an untraded item alone; the table holds 8 goods. A price
        /// command carries (item, price) pairs, 0 keeping a price, and the default caravan's exports pay at most 320g a visit.
        /// </summary>
        private void ValidateTheStallsGoodsTable()
        {
            var stall = new TradeStallData(new EntityId(9, 0, 0, 0), Vec2.Zero, treasuryGold: 100)
                .WithGood(new StallGood(ItemType.Ration, StallRole.Sells, 15, 50))
                .WithGood(new StallGood(ItemType.IronOre, StallRole.Buys, 20, 4));
            Assert(stall.SellPriceOf(ItemType.Ration) == 15 && stall.BuyPriceOf(ItemType.Ration) == 0, "A ration is sold, not bought.");
            Assert(stall.BuyPriceOf(ItemType.IronOre) == 20 && stall.SellPriceOf(ItemType.IronOre) == 0, "Ore is bought, not sold.");
            Assert(stall.StockOf(ItemType.IronOre) == 4 && stall.SellStockOf(ItemType.IronOre) == 0 && stall.SellStockOf(ItemType.Ration) == 50, "Stock by good; sale stock only for what it sells.");
            Assert(!stall.Trades(ItemType.Glowstone) && stall.StockOf(ItemType.Glowstone) == 0, "An item it doesn't trade has no stock.");
            Assert(stall.WithStock(ItemType.Glowstone, 5).StockOf(ItemType.Glowstone) == 0 && stall.WithPrice(ItemType.Glowstone, 9).BuyPriceOf(ItemType.Glowstone) == 0,
                "Stock and price changes leave an untraded item alone.");
            var restocked = stall.WithStock(ItemType.IronOre, 7).WithPrice(ItemType.Ration, 12);
            Assert(restocked.StockOf(ItemType.IronOre) == 7 && restocked.SellPriceOf(ItemType.Ration) == 12 && restocked.StockOf(ItemType.Ration) == 50, "A change touches one good only.");
            Assert(restocked.GoodAt(0).Item == ItemType.Ration && restocked.GoodAt(1).Item == ItemType.IronOre, "Goods keep their places.");

            var full = new TradeStallData(new EntityId(10, 0, 0, 0), Vec2.Zero);
            for (int i = 1; i <= TradeStallData.GoodsCapacity; i++) full = full.WithGood(new StallGood((ItemType)(100 + i), StallRole.Buys, 1, 0));
            bool refused = false;
            try { full.WithGood(new StallGood((ItemType)(101 + TradeStallData.GoodsCapacity), StallRole.Buys, 1, 0)); }
            catch (InvalidOperationException) { refused = true; }
            Assert(refused, $"A stall trades at most {TradeStallData.GoodsCapacity} goods.");

            var prices = new Simpiens.Intervention.UpdateStallPricesCommand(default).With(ItemType.Ration, 18).With(ItemType.IronOre, 0).With(ItemType.Ration, 19);
            Assert(prices.Count == 2 && prices[0].Item == ItemType.Ration && prices[0].Price == 19 && prices[1].Price == 0, "A price command keeps one price per item, in order.");

            Assert(SupplyTuning.Default.MaxSalvagePaymentPerVisit == 706, $"The default caravan's exports: 16 ore x 6 + 12 herbs x 7 + 2 glowstone x 70 + 8 hides x 6 + 8 chitin x 10 + 2 Matriarch's pelts x 44 + 1 Keeper's stone x 170 = 706g (got {SupplyTuning.Default.MaxSalvagePaymentPerVisit}).");
            var keep = SupplyTuning.Default.Terms(ItemType.Hide);
            Assert(keep.Keep == 6 && SupplyTuning.Default.Terms(ItemType.IronOre).Keep == 0, "The caravan leaves six hides for the forge (Epic 10 Part 3, K4.4, D25), and takes all the ore it may.");
            TestLog.Log("[TradeTransactionValidator] Test 17 Passed: A stall's goods are a table; prices answer by role; price commands carry pairs.");
        }

        private void ValidateTradeToAffinityFairPrice()
        {
            var registry = new WorldRegistry();
            var clock = new SimulationClock();
            var simManager = new SimulationManager(registry, null, clock);

            var stallId = EntityId.Generate();
            var stall = TestStalls.Stall(stallId, Vec2.Zero, rationSellPrice: 5, rationStock: 50, treasuryGold: 500);
            simManager.RegisterTradeStall(stall);

            var goCrawler = HeadlessEntities.Crawler(null, simManager, clock, new Vec2(0f, 0.5f), id: EntityId.Generate(), name: "[Test_Affinity_Fair]", register: false);
            var node = goCrawler.Node;
            var agent = goCrawler.Agent;
            agent.Inventory.Gold = 10;
            registry.Register(node);

            // Initial affinity toward player is neutral
            var initialAffinity = agent.Memory.GetAffinity(SimulationManager.PlayerEntityId, 0);
            Assert(initialAffinity.Trust == 0 && initialAffinity.Warmth == 0, "Initial affinity is neutral.");

            var intentState = new ActiveIntentState
            {
                Intent = new TradeIntent(node.Id, stallId, TradeActionType.BuyItem, ItemType.Ration, quantity: 1),
                CurrentWaypointIndex = 0,
                LastSampledPosition = node.Position
            };

            simManager.RunToCompletion(node, intentState);

            var postAffinity = agent.Memory.GetAffinity(SimulationManager.PlayerEntityId, 0);
            Assert(postAffinity.Trust == 10, $"Post-trade Trust is {postAffinity.Trust} instead of 10.");
            Assert(postAffinity.Warmth == 5, $"Post-trade Warmth is {postAffinity.Warmth} instead of 5.");
            Assert(postAffinity.Respect == 5, $"Post-trade Respect is {postAffinity.Respect} instead of 5.");

            HeadlessEntities.Remove(registry, goCrawler);
            TestLog.Log("[TradeTransactionValidator] Test 6 Passed: Fair trade increases dyadic Trust, Warmth, and Respect.");
        }

        private void ValidateTradeToAffinityPriceGouging()
        {
            var registry = new WorldRegistry();
            var clock = new SimulationClock();
            var simManager = new SimulationManager(registry, null, clock);

            var stallId = EntityId.Generate();
            // Price gouging: 25 gold for a ration a neutral crawler values at 20g when calm (review §3.3 D3)
            var stall = TestStalls.Stall(stallId, Vec2.Zero, rationSellPrice: 25, rationStock: 50, treasuryGold: 500);
            simManager.RegisterTradeStall(stall);

            var goCrawler = HeadlessEntities.Crawler(null, simManager, clock, new Vec2(0f, 0.5f), id: EntityId.Generate(), name: "[Test_Affinity_Gouged]", register: false);
            var node = goCrawler.Node;
            var agent = goCrawler.Agent;
            agent.Inventory.Gold = 30;
            registry.Register(node);

            var intentState = new ActiveIntentState
            {
                Intent = new TradeIntent(node.Id, stallId, TradeActionType.BuyItem, ItemType.Ration, quantity: 1),
                CurrentWaypointIndex = 0,
                LastSampledPosition = node.Position
            };

            simManager.RunToCompletion(node, intentState);

            var postAffinity = agent.Memory.GetAffinity(SimulationManager.PlayerEntityId, 0);
            Assert(postAffinity.Trust == -15, $"Post-gouging Trust is {postAffinity.Trust} instead of -15.");
            Assert(postAffinity.Warmth == -10, $"Post-gouging Warmth is {postAffinity.Warmth} instead of -10.");

            HeadlessEntities.Remove(registry, goCrawler);
            TestLog.Log("[TradeTransactionValidator] Test 7 Passed: Price gouging imposes negative Trust and Warmth penalties.");
        }

        /// <summary>
        /// Review §3.3 D3: a crawler judges a completed trade by its own valuation. A 10g ration is generous to a neutral
        /// crawler (calm value 20g); 15g is fair to a neutral or half-greedy one (15g) and gouges a very greedy one (10g),
        /// who only buys at that price when hunger forces it.
        /// </summary>
        private void ValidateFairnessJudgedByTheCrawler()
        {
            var e = EconomyTuning.Default;
            var t = e.TradeTrust;
            var neutral = AgentPersonality.Neutral;
            var greedy = new AgentPersonality(1f, 0f, 0f, 0f, 0f);
            var halfGreedy = new AgentPersonality(0.5f, 0f, 0f, 0f, 0f);
            var generous = new AgentPersonality(-1f, 0f, 0f, 0f, 0f);

            Assert(SimMath.Approximately(Considerations.CalmRationValue(neutral, e), 20f), "Neutral calm ration value is 20g.");
            Assert(SimMath.Approximately(Considerations.CalmRationValue(greedy, e), 10f), "Greedy calm ration value is 10g.");
            Assert(SimMath.Approximately(Considerations.CalmRationValue(generous, e), 30f), "Generous calm ration value is 30g.");

            Assert(TradeFairness.ClassifyPurchase(10, Considerations.CalmRationValue(neutral, e), t) == TradeVerdict.Generous, "10g is generous to a neutral crawler.");
            Assert(TradeFairness.ClassifyPurchase(15, Considerations.CalmRationValue(neutral, e), t) == TradeVerdict.Fair, "15g (the default) is fair to a neutral crawler.");
            Assert(TradeFairness.ClassifyPurchase(15, Considerations.CalmRationValue(halfGreedy, e), t) == TradeVerdict.Fair, "15g is fair to a half-greedy crawler.");
            Assert(TradeFairness.ClassifyPurchase(15, Considerations.CalmRationValue(greedy, e), t) == TradeVerdict.Gouged, "15g gouges a greedy crawler.");
            Assert(TradeFairness.ClassifyPurchase(30, Considerations.CalmRationValue(neutral, e), t) == TradeVerdict.Gouged, "30g gouges a neutral crawler.");
            Assert(TradeFairness.ClassifyPurchase(30, Considerations.CalmRationValue(generous, e), t) == TradeVerdict.Fair, "30g is fair to a generous crawler.");

            // Sales against each seller's own minimum, as multiples of it (on the day: neutral ore 2g, greedy 3g)
            ushort neutralOre = Considerations.MinimumSalePrice(neutral, e, ItemType.IronOre), greedyOre = Considerations.MinimumSalePrice(greedy, e, ItemType.IronOre);
            uint stallOre = e.Terms(ItemType.IronOre).StallPrice;
            Assert(TradeFairness.ClassifySale((uint)(neutralOre * 4), neutralOre, t) == TradeVerdict.Generous, "Four times its minimum for ore is generous to a neutral seller.");
            Assert(TradeFairness.ClassifySale(stallOre, neutralOre, t) == TradeVerdict.Fair, $"The stall's ore price ({stallOre}g) is fair to a neutral seller.");
            Assert(TradeFairness.ClassifySale(stallOre, greedyOre, t) == TradeVerdict.Fair, $"The stall's ore price ({stallOre}g) is fair to a greedy seller.");
            Assert(TradeFairness.ClassifySale((uint)(neutralOre * 5 / 4), neutralOre, t) == TradeVerdict.Stingy, "A quarter over its minimum for ore is stingy to a neutral seller.");

            AssertDeltaEquals(TradeFairness.PurchaseDelta(TradeVerdict.Gouged, t), t.GougedPurchase, "gouged purchase");
            AssertDeltaEquals(TradeFairness.SaleDelta(TradeVerdict.Stingy, t), t.StingySale, "stingy sale");

            TestLog.Log("[TradeTransactionValidator] Test 11 Passed: Fairness is judged by each crawler's own valuation.");
        }

        /// <summary>The live handler applies the sale verdict: a quarter over its minimum for ore is stingy to a neutral seller (-5 trust).</summary>
        private void ValidateSaleTrustFollowsTheSellersMinimum()
        {
            var registry = new WorldRegistry();
            var clock = new SimulationClock();
            var simManager = new SimulationManager(registry, null, clock);

            var stallId = EntityId.Generate();
            ushort price = (ushort)(Considerations.MinimumSalePrice(AgentPersonality.Neutral, EconomyTuning.Default, ItemType.IronOre) * 5 / 4);
            simManager.RegisterTradeStall(TestStalls.Stall(stallId, Vec2.Zero, oreBuyPrice: price, treasuryGold: 500));

            var goCrawler = HeadlessEntities.Crawler(null, simManager, clock, new Vec2(0f, 0.5f), id: EntityId.Generate(), name: "[Test_Affinity_StingySale]", register: false);
            var node = goCrawler.Node;
            var agent = goCrawler.Agent;
            agent.Inventory.TryAddItem(new ItemInstance(ItemType.IronOre, 1, EconomyTuning.Default.BaseValue(ItemType.IronOre)), out _);
            registry.Register(node);

            var intentState = new ActiveIntentState
            {
                Intent = new TradeIntent(node.Id, stallId, TradeActionType.SellItem, ItemType.IronOre, quantity: 1),
                CurrentWaypointIndex = 0,
                LastSampledPosition = node.Position
            };
            simManager.RunToCompletion(node, intentState);

            var stingy = EconomyTuning.Default.TradeTrust.StingySale;
            var affinity = agent.Memory.GetAffinity(SimulationManager.PlayerEntityId, 0);
            Assert(agent.Inventory.Gold == EconomyTuning.InventoryDefaultGold + price, $"The sale completed (gold {agent.Inventory.Gold}).");
            Assert(affinity.Trust == stingy.Trust && affinity.Warmth == stingy.Warmth, $"Stingy sale: trust {affinity.Trust} (expected {stingy.Trust}), warmth {affinity.Warmth} (expected {stingy.Warmth}).");

            HeadlessEntities.Remove(registry, goCrawler);
            TestLog.Log("[TradeTransactionValidator] Test 12 Passed: The live handler applies the seller's verdict.");
        }

        /// <summary>A stall at its salvage capacity refuses a sale: no gold, item or trust changes (review §3.3 step 4).</summary>
        private void ValidateFullStallRefusesSalvage()
        {
            var registry = new WorldRegistry();
            var clock = new SimulationClock();
            var simManager = new SimulationManager(registry, null, clock);

            var stallId = EntityId.Generate();
            ushort capacity = EconomyTuning.Default.StallSalvageCapacity;
            simManager.RegisterTradeStall(TestStalls.Stall(stallId, Vec2.Zero, oreBuyPrice: 20, oreStock: capacity, treasuryGold: 500));

            var goCrawler = HeadlessEntities.Crawler(null, simManager, clock, new Vec2(0f, 0.5f), id: EntityId.Generate(), name: "[Test_FullStall]", register: false);
            var node = goCrawler.Node;
            var agent = goCrawler.Agent;
            agent.Inventory.TryAddItem(new ItemInstance(ItemType.IronOre, 1, EconomyTuning.Default.BaseValue(ItemType.IronOre)), out _);
            registry.Register(node);
            int goldBefore = agent.Inventory.Gold;

            var intentState = new ActiveIntentState
            {
                Intent = new TradeIntent(node.Id, stallId, TradeActionType.SellItem, ItemType.IronOre, quantity: 1),
                CurrentWaypointIndex = 0,
                LastSampledPosition = node.Position
            };
            simManager.RunToCompletion(node, intentState);

            simManager.TryGetTradeStall(stallId, out var stall);
            Assert(agent.Inventory.Gold == goldBefore && agent.Inventory.HasItem(ItemType.IronOre, 1), "A full stall paid nothing and took nothing.");
            Assert(stall.OreStock == capacity && stall.TreasuryGold == 500, $"Stall unchanged (ore {stall.OreStock}, treasury {stall.TreasuryGold}).");
            Assert(agent.Memory.GetAffinity(SimulationManager.PlayerEntityId, 0).Trust == 0, "A refused sale changes no trust.");

            HeadlessEntities.Remove(registry, goCrawler);
            TestLog.Log("[TradeTransactionValidator] Test 13 Passed: A stall at its salvage capacity refuses a sale.");
        }

        /// <summary>
        /// A stall in arrears (review §3.3 D2; softened at Epic PLACES plan 3, F9) still sells rations, and buys salvage only up to what the
        /// next caravan will export of it (the kind's keep and quota: 16 ore), so the exports pay its upkeep back.
        /// </summary>
        private void ValidateStallInArrearsBuysNoSalvageButSellsRations()
        {
            var registry = new WorldRegistry();
            var clock = new SimulationClock();
            var simManager = new SimulationManager(registry, null, clock);

            var stallId = EntityId.Generate();
            simManager.RegisterTradeStall(TestStalls.Stall(stallId, Vec2.Zero, rationSellPrice: 15, rationStock: 10, oreBuyPrice: 20, treasuryGold: 100, inArrears: true));

            var goCrawler = HeadlessEntities.Crawler(null, simManager, clock, new Vec2(0f, 0.5f), id: EntityId.Generate(), name: "[Test_Arrears]", register: false);
            var node = goCrawler.Node;
            var agent = goCrawler.Agent;
            agent.Inventory.Gold = 30;
            agent.Inventory.TryAddItem(new ItemInstance(ItemType.IronOre, 2, EconomyTuning.Default.BaseValue(ItemType.IronOre)), out _);
            registry.Register(node);

            ActiveIntentState Sell() => new ActiveIntentState { Intent = new TradeIntent(node.Id, stallId, TradeActionType.SellItem, ItemType.IronOre, quantity: 1), LastSampledPosition = node.Position };
            simManager.RunToCompletion(node, Sell());
            simManager.TryGetTradeStall(stallId, out var stall);
            Assert(agent.Inventory.HasItem(ItemType.IronOre, 1) && agent.Inventory.Gold == 50 && stall.StockOf(ItemType.IronOre) == 1, "A stall in arrears still buys the salvage the caravan will export.");

            int upTo = EconomyTuning.Default.Supply.Terms(ItemType.IronOre).Keep + EconomyTuning.Default.Supply.Terms(ItemType.IronOre).Limit;
            simManager.UpdateStall(stall.WithStock(ItemType.IronOre, (ushort)upTo));
            simManager.RunToCompletion(node, Sell());
            Assert(agent.Inventory.HasItem(ItemType.IronOre, 1) && agent.Inventory.Gold == 50, $"Holding what the next caravan will export ({upTo} ore), it buys no more in arrears.");

            simManager.RunToCompletion(node, new ActiveIntentState
            {
                Intent = new TradeIntent(node.Id, stallId, TradeActionType.BuyItem, ItemType.Ration, quantity: 1),
                LastSampledPosition = node.Position
            });
            simManager.TryGetTradeStall(stallId, out stall);
            Assert(agent.Inventory.HasItem(ItemType.Ration, 1) && agent.Inventory.Gold == 35, $"A stall in arrears still sold a ration (treasury {stall.TreasuryGold}).");
            Assert(stall.InArrears, "Selling rations doesn't clear arrears; only a full upkeep payment does.");

            HeadlessEntities.Remove(registry, goCrawler);
            TestLog.Log("[TradeTransactionValidator] Test 14 Passed: A stall in arrears buys only what the caravan will export, and sells rations.");
        }

        private void AssertDeltaEquals(in TrustDelta actual, in TrustDelta expected, string what)
        {
            Assert(actual.Warmth == expected.Warmth && actual.Trust == expected.Trust && actual.Respect == expected.Respect, $"Delta for a {what} matches the tuning.");
        }

        /// <summary>
        /// Units owed to a claimed Gather bounty are not for sale (Epic MAP Phase 3: on Floor 1 the claimant kept
        /// selling the ore it had gathered for the bounty, delaying the contract by about 3,000 ticks).
        /// </summary>
        private void ValidateBountyItemsAreNotSold()
        {
            var agentId = new EntityId(41u, 1u, 1u, 1u);
            var stall = TestStalls.Stall(new EntityId(42u, 2u, 2u, 2u), Vec2.Zero, oreBuyPrice: 20, herbBuyPrice: 25, treasuryGold: 500);
            var claimed = new BountyContract(7, BountyType.GatherResource, 0, ItemType.IronOre, 1, 25, 0, 6000,
                claimantId: agentId, creatorStallId: stall.StallEntityId, status: BountyStatus.Claimed);

            AgentContext Context(int ore, int herb, bool withClaim)
            {
                var snapshot = new SharedWorldSnapshot(16, 16, 1f, 8, null);
                snapshot.SetStalls(new[] { stall }, 1);
                if (withClaim) snapshot.SetBounties(new[] { claimed }, 1);
                var inventory = new AgentInventory(AgentInventory.DefaultCapacity, startingGold: 10);
                for (int i = 0; i < ore; i++) inventory.TryAddItem(new ItemInstance(ItemType.IronOre, 1, 8), out _);
                for (int i = 0; i < herb; i++) inventory.TryAddItem(new ItemInstance(ItemType.MedicinalHerb, 1, 12), out _);
                return new AgentContext(agentId, new Vec2(1f, 0f), new AgentNeeds(20f, 80f, 60f), 0f, snapshot,
                    new Simpiens.Cognition.Memory.AgentMemory(), 10, inventory: inventory.GetSnapshot());
            }

            var goal = new LiquidateSalvageGoal();
            var sell = new SellSalvageAction();

            var owed = Context(1, 0, withClaim: true);
            Assert(!ResourceTargeting.HoldsSellable(owed, ItemType.IronOre), "The one ore owed to the bounty is not sellable.");
            Assert(!goal.IsValid(owed), "LiquidateSalvage is not valid when every unit held is owed to a bounty.");
            Assert(ResourceTargeting.AffordableHeldSalvage(owed, stall) == ItemType.None, "No held salvage is offered for sale.");
            Assert(sell.CreateIntent(owed) is IdleIntent, "SellSalvage sells nothing when everything held is owed.");

            var spare = Context(2, 0, withClaim: true);
            Assert(goal.IsValid(spare) && ResourceTargeting.AffordableHeldSalvage(spare, stall) == ItemType.IronOre, "A second ore beyond the bounty may be sold.");

            var herbToo = Context(1, 1, withClaim: true);
            Assert(sell.CreateIntent(herbToo) is TradeIntent trade && trade.ItemType == ItemType.MedicinalHerb, "With owed ore and a herb, the herb is sold.");

            var noClaim = Context(1, 0, withClaim: false);
            Assert(goal.IsValid(noClaim) && ResourceTargeting.HoldsSellable(noClaim, ItemType.IronOre), "Without a claim the ore is for sale as before.");

            TestLog.Log("[TradeTransactionValidator] Test 9 Passed: units owed to a claimed Gather bounty are never sold.");
        }

        /// <summary>
        /// A stall selling a ration the agent can afford is known food: a starving crawler standing at the stall with
        /// 20 gold panicked instead of buying (Epic MAP Phase 3, BunkRestScenario).
        /// </summary>
        private void ValidateStallRationsAreKnownFood()
        {
            var stall = TestStalls.Stall(new EntityId(43u, 3u, 3u, 3u), Vec2.Zero, rationSellPrice: 15, rationStock: 10, treasuryGold: 100);
            AgentContext Starving(int gold, bool withStall, ushort stock = 10)
            {
                var snapshot = new SharedWorldSnapshot(16, 16, 1f, 8, null);
                if (withStall) snapshot.SetStalls(new[] { TestStalls.Stall(stall.StallEntityId, Vec2.Zero, rationSellPrice: 15, rationStock: stock, treasuryGold: 100) }, 1);
                var inventory = new AgentInventory(AgentInventory.DefaultCapacity, startingGold: gold);
                return new AgentContext(new EntityId(44u, 4u, 4u, 4u), new Vec2(1f, 0f), new AgentNeeds(95f, 60f, 60f), 0f, snapshot,
                    new Simpiens.Cognition.Memory.AgentMemory(), 10, inventory: inventory.GetSnapshot());
            }

            Assert(Simpiens.Cognition.Evaluators.MentalBreakEvaluator.HasKnownFood(Starving(20, withStall: true)),
                "Starving with 20 gold at a stall selling 15g rations: food is known, no panic.");
            Assert(!Simpiens.Cognition.Evaluators.MentalBreakEvaluator.HasKnownFood(Starving(5, withStall: true)),
                "With 5 gold the stall is no food: panic-search as before.");
            Assert(!Simpiens.Cognition.Evaluators.MentalBreakEvaluator.HasKnownFood(Starving(20, withStall: true, stock: 0)),
                "A sold-out stall is no food.");
            Assert(!Simpiens.Cognition.Evaluators.MentalBreakEvaluator.HasKnownFood(Starving(20, withStall: false)),
                "No stall at all is no food (headless contexts keep the old behaviour).");

            TestLog.Log("[TradeTransactionValidator] Test 10 Passed: an affordable stall ration counts as known food for the starvation reflex.");
        }

        private void ValidateGOAPCommercialPlanResolution()
        {
            var graph = new ActionGraph();
            var travelStall = new TravelToStallAction();
            var buyProvisions = new BuyProvisionsAction();
            var eatFood = new EatCarriedFoodAction();
            var sellSalvage = new SellSalvageAction();

            graph.RegisterAction(travelStall);
            graph.RegisterAction(buyProvisions);
            graph.RegisterAction(eatFood);
            graph.RegisterAction(sellSalvage);

            var planner = new GoapPlanner();
            var context = default(AgentContext);

            // Scenario 1: PurchaseProvisionsGoal
            // Initial: AtTradeStall = false, HasProvisions = false
            var goal1 = new PurchaseProvisionsGoal();
            var initial1 = WorldState.Empty
                .With(StateFact.AtTradeStall, false)
                .With(StateFact.HasProvisions, false);

            var plan1 = new GoapPlan();
            bool success1 = planner.Plan(initial1, goal1, graph, context, plan1);
            Assert(success1, "Plan1 for PurchaseProvisionsGoal was successfully resolved.");
            Assert(plan1.Actions.Count == 2, $"Plan1 contains {plan1.Actions.Count} actions instead of 2.");
            Assert(plan1.Actions[0] == travelStall, "Plan1 Step 1 is TravelToStallAction.");
            Assert(plan1.Actions[1] == buyProvisions, "Plan1 Step 2 is BuyProvisionsAction.");

            // Scenario 2: SatiateHungerGoal resolving via buying food at stall
            // Initial: IsHungry = true, HasFoodInInventory = false, AtTradeStall = false
            var goal2 = new SatiateHungerGoal();
            var initial2 = WorldState.Empty
                .With(StateFact.IsHungry, true)
                .With(StateFact.HasFoodInInventory, false)
                .With(StateFact.AtTradeStall, false);

            var plan2 = new GoapPlan();
            bool success2 = planner.Plan(initial2, goal2, graph, context, plan2);
            Assert(success2, "Plan2 for SatiateHungerGoal via trade stall was successfully resolved.");
            Assert(plan2.Actions.Count == 3, $"Plan2 contains {plan2.Actions.Count} actions instead of 3.");
            Assert(plan2.Actions[0] == travelStall, "Plan2 Step 1 is TravelToStallAction.");
            Assert(plan2.Actions[1] == buyProvisions, "Plan2 Step 2 is BuyProvisionsAction.");
            Assert(plan2.Actions[2] == eatFood, "Plan2 Step 3 is EatCarriedFoodAction.");

            // Scenario 3: LiquidateSalvageGoal
            // Initial: HasSalvageInInventory = true, AtTradeStall = false
            var goal3 = new LiquidateSalvageGoal();
            var initial3 = WorldState.Empty
                .With(StateFact.HasSalvageInInventory, true)
                .With(StateFact.AtTradeStall, false);

            var plan3 = new GoapPlan();
            bool success3 = planner.Plan(initial3, goal3, graph, context, plan3);
            Assert(success3, "Plan3 for LiquidateSalvageGoal was successfully resolved.");
            Assert(plan3.Actions.Count == 2, $"Plan3 contains {plan3.Actions.Count} actions instead of 2.");
            Assert(plan3.Actions[0] == travelStall, "Plan3 Step 1 is TravelToStallAction.");
            Assert(plan3.Actions[1] == sellSalvage, "Plan3 Step 2 is SellSalvageAction.");

            TestLog.Log("[TradeTransactionValidator] Test 8 Passed: GOAP commercial plan chaining (Purchase, Hunger via Stall, Liquidate) verified.");
        }

        private void Assert(bool condition, string message)
        {
            if (!condition)
            {
                throw new Exception($"[ASSERTION FAILED] {message}");
            }
        }
    }
}
