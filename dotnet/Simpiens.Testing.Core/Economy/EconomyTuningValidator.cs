using System;
using Simpiens.Cognition.Contracts;
using Simpiens.Cognition.Inventory;
using Simpiens.Cognition.Memory;
using Simpiens.Cognition.Planning;
using Simpiens.Core.Session;
using Simpiens.Simulation;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Spatial;

namespace Simpiens.Testing.Economy
{
    /// <summary>
    /// Review §3.3 step 1: one economy tuning per session. The defaults must equal the constants they replaced (the
    /// refactor changes no behaviour), and a session's tuning must reach every reader: the supply caravan, the trade
    /// rules (through the execution context) and cognition (through the world snapshot).
    /// </summary>
    public class EconomyTuningValidator
    {
        public void RunAllValidationTests()
        {
            TestLog.Log("[EconomyTuningValidator] Beginning economy tuning validation...");

            ValidateDefaultsMatchLegacyConstants();
            ValidateSessionsExposeTheirTuning();
            ValidateSupplyFollowsTheSessionTuning();
            ValidateCognitionReadsTheSnapshotTuning();
            ValidateCopiesLeaveTheDefaultUntouched();
            ValidateTheDaysSalvage();

            TestLog.Log("<color=green>[EconomyTuningValidator] ALL 6 TESTS PASSED SUCCESSFULLY!</color>");
        }

        private void ValidateDefaultsMatchLegacyConstants()
        {
            var e = EconomyTuning.Default;

            // Item base values (were ItemTypeExtensions.BaseValue); salvage at a quarter of Part 1's on the 24-hour day (D29)
            Assert(e.BaseValue(ItemType.Ration) == 5 && e.BaseValue(ItemType.IronOre) == 2 && e.BaseValue(ItemType.MedicinalHerb) == 3,
                "Base values: ration 5, ore 2, herb 3.");
            Assert(e.BaseValue(ItemType.ToolPickaxe) == 30 && e.BaseValue(ItemType.HazardGear) == 40 && e.BaseValue(ItemType.None) == 0,
                "Base values: pickaxe 30, weapon 40, none 0.");

            // Crawlers (were AgentState / AgentInventory literals and Considerations.RationReferencePrice)
            Assert(e.StartingGold == 15 && e.StartingGold >= e.StallRationPrice, "Starting gold 15: one ration at the default price (§3.3 D6).");
            Assert(new AgentInventory().Gold == EconomyTuning.InventoryDefaultGold && EconomyTuning.InventoryDefaultGold == 10, "AgentInventory's default gold is 10 (agents no session spawned).");
            Assert(SimMath.Approximately(e.RationReferencePrice, 20f), "Reference ration price 20.");

            // Stall and seeded bounties (were OutpostSession literals)
            Assert(e.StallRationPrice == 15 && e.StallRationStock == 50, "Stall rations: 15g, stock 50.");
            Assert(e.StallOreBuyPrice == 5 && e.StallOreStock == 10, "Stall ore: buys at 5g, stock 10.");
            Assert(e.StallHerbBuyPrice == 6 && e.StallHerbStock == 10, "Stall herbs: buys at 6g, stock 10.");
            Assert(e.StallTreasury == 250, "Stall treasury 250.");
            Assert(e.SeedGatherBountyReward == 25 && e.SeedScoutBountyReward == 15, "Seeded rewards: gather 25, scout 15.");

            // Supply caravan (was SupplyTuning.Default via DI): every 6 game hours on the 24-hour day (D24), bigger lots of
            // cheaper salvage (D29)
            var s = e.Supply;
            Assert(s.RestockIntervalTicks == DayClock.Hours(6) && s.RationStockCap == 50 && s.WholesaleRationCost == 2, "Caravan: every 6 game hours, cap 50, 2g wholesale.");
            Assert(s.OreQuota == 16 && s.HerbQuota == 12 && s.OreMarketPrice == 6 && s.HerbMarketPrice == 7, "Caravan market: 16 ore at 6g + 12 herbs at 7g a visit.");
            Assert(s.UpkeepPerVisit == 50 && s.WorkingCapital == 80, "Upkeep 50g a visit, leaving 80g of working capital (§3.3 tuning; 80g with none until Epic PLACES plan 3's F9).");
            Assert(e.ComfortablePurse == 80, "Crawlers earn toward 80g (D25).");
            Assert(e.StallSalvageCapacity == 20, "The stall holds at most 20 of each salvage type.");
            var full = TestStalls.Stall(new EntityId(1u, 1u, 1u, 1u), Vec2.Zero, oreStock: 20, herbStock: 19);
            Assert(!e.StallHasRoom(full, ItemType.IronOre) && e.StallHasRoom(full, ItemType.MedicinalHerb) && !e.StallHasRoom(full, ItemType.MedicinalHerb, 2),
                "StallHasRoom compares stock plus quantity with the capacity.");

            // Trade-to-trust (review §3.3 step 3 replaced the fixed 7.5g gouging line with the crawler's own valuation)
            var t = e.TradeTrust;
            Assert(SimMath.Approximately(t.GenerousBuyRatio, 0.6f) && SimMath.Approximately(t.FairBuyRatio, 1f), "Purchases: generous at <= 60% of the calm value, fair up to 100%.");
            Assert(SimMath.Approximately(t.GenerousSaleRatio, 3f) && SimMath.Approximately(t.FairSaleRatio, 1.5f), "Sales: generous at >= 3x the minimum, fair from 1.5x.");
            AssertDelta(t.GenerousPurchase, 5, 10, 5, "generous purchase");
            AssertDelta(t.FairPurchase, 2, 3, 2, "fair purchase");
            AssertDelta(t.GougedPurchase, -10, -15, 0, "gouged purchase");
            AssertDelta(t.GenerousSale, 5, 10, 5, "generous sale");
            AssertDelta(t.FairSale, 2, 3, 2, "fair sale");
            AssertDelta(t.StingySale, -3, -5, 0, "stingy sale");

            TestLog.Log("[PASS] Test 1: The default tuning equals every constant it replaced.");
        }

        private void ValidateSessionsExposeTheirTuning()
        {
            Assert(ReferenceEquals(new OutpostSession().Economy, EconomyTuning.Default), "The live outpost runs on the default tuning.");
            var custom = EconomyTuning.Default.WithStallTerms(rationPrice: 30, oreBuyPrice: 10, herbBuyPrice: 12, treasury: 100);
            Assert(ReferenceEquals(new OutpostSession(OutpostSession.DefaultCrawlerCount, custom).Economy, custom), "A measurement session keeps its tuning.");
            Assert(ReferenceEquals(new Simpiens.Testing.Sessions.CanaryPenSession().Economy, EconomyTuning.Default), "The Dev Map runs on the default tuning.");

            var sim = new SimulationManager(new WorldRegistry(), null);
            Assert(ReferenceEquals(sim.Economy, EconomyTuning.Default), "A fresh simulation reports the default tuning.");
            IIntentExecutionContext context = sim;
            sim.SetEconomy(custom);
            Assert(ReferenceEquals(sim.Economy, custom) && ReferenceEquals(context.Economy, custom), "SetEconomy reaches the intent handlers' context.");
            sim.SetEconomy(null);
            Assert(ReferenceEquals(sim.Economy, EconomyTuning.Default), "A null tuning falls back to the default.");

            TestLog.Log("[PASS] Test 2: Sessions expose their tuning and the simulation applies it.");
        }

        private void ValidateSupplyFollowsTheSessionTuning()
        {
            var ledger = new EconomyLedger();
            var supply = new SupplyService(); // default tuning: cap 50 every 600 ticks
            var sim = new SimulationManager(new WorldRegistry(), null, economyLedger: ledger, supplyService: supply);
            sim.SetEconomy(EconomyTuning.Default.WithSupply(TestSupply.Tuning(restockIntervalTicks: 20, rationStockCap: 30, wholesaleRationCost: 3)));
            Assert(supply.Tuning.RationStockCap == 30 && supply.Tuning.RestockIntervalTicks == 20, "SetEconomy reconfigures the supply service.");

            var stallId = new EntityId(5u, 5u, 5u, 5u);
            sim.RegisterTradeStall(TestStalls.Stall(stallId, Vec2.Zero, rationStock: 10, treasuryGold: 500));
            ledger.RecordFaucet(500, "InitialSeed");
            while (sim.CurrentTick < 20) sim.Tick();

            Assert(sim.TryGetTradeStall(stallId, out var stall), "Stall retrieved.");
            Assert(stall.RationStock == 30 && stall.TreasuryGold == 440, $"Caravan used the session's cap and price: stock {stall.RationStock} (30), treasury {stall.TreasuryGold} (440).");

            TestLog.Log("[PASS] Test 3: The supply caravan follows the session's tuning.");
        }

        private void ValidateCognitionReadsTheSnapshotTuning()
        {
            var without = CreateContext(hunger: 50f, snapshot: null);
            Assert(ReferenceEquals(Considerations.Economy(without), EconomyTuning.Default), "No snapshot: the default tuning.");
            Assert(Considerations.RationReservationPrice(without) == 20, "Default reservation price at hunger 50 is 20g.");
            Assert(Considerations.MinimumSalePrice(without, ItemType.IronOre) == 2, "Default minimum ore price is 2g.");

            var snapshot = new SharedWorldSnapshot(10, 10, 1f, 4, _ => { });
            snapshot.SetEconomy(EconomyTuning.Default.WithRationReferencePrice(40f).WithBaseValues(ration: 5, ore: 16, herb: 12));
            var with = CreateContext(hunger: 50f, snapshot: snapshot);
            Assert(Considerations.RationReservationPrice(with) == 40, $"Reservation follows the snapshot's reference price ({Considerations.RationReservationPrice(with)}, expected 40).");
            Assert(Considerations.MinimumSalePrice(with, ItemType.IronOre) == 16, "Minimum sale price follows the snapshot's base values.");

            var partition = new SpatialHashGrid();
            partition.Initialize(100f, 100f, 10f);
            var economy = EconomyTuning.Default.WithStartingGold(42);
            partition.SetEconomy(economy);
            partition.UpdateFromRegistry(null);
            var published = partition.GetActiveSnapshot();
            Assert(published != null && ReferenceEquals(published.Economy, economy), "The partition publishes the tuning in every snapshot.");
            partition.UpdateFromRegistry(null);
            Assert(ReferenceEquals(partition.GetActiveSnapshot()?.Economy, economy), "The next snapshot carries it too.");

            TestLog.Log("[PASS] Test 4: Cognition reads the session's tuning from the world snapshot.");
        }

        private void ValidateCopiesLeaveTheDefaultUntouched()
        {
            var copy = EconomyTuning.Default.WithStartingGold(99).WithStallTerms(1, 2, 3, 4).WithBaseValues(7, 7, 7)
                .WithTradeTrust(new TradeTrustTuning(0.1f, 0.2f, 3f, 2f, default, default, default, default, default, default))
                .WithSupply(TestSupply.Tuning(1, 1, 1));
            Assert(copy.StartingGold == 99 && copy.StallTreasury == 4 && copy.BaseValue(ItemType.IronOre) == 7 && copy.Supply.RationStockCap == 1,
                "The copy carries its changes.");
            Assert(copy.StallRationStock == 50 && SimMath.Approximately(copy.RationReferencePrice, 20f), "Fields not changed are kept.");
            var d = EconomyTuning.Default;
            Assert(d.StartingGold == 15 && d.StallTreasury == 250 && d.BaseValue(ItemType.IronOre) == 2 && d.Supply.RationStockCap == 50 && SimMath.Approximately(d.TradeTrust.GenerousBuyRatio, 0.6f),
                "The default is never mutated by a copy.");

            TestLog.Log("[PASS] Test 5: With… copies leave the default untouched.");
        }

        // Epic 10 Part 2, T4.2b (D29): on the 24-hour day salvage pays a quarter of Part 1's price, in bigger lots. The
        // fairness rule keeps the meaning it had: every seller sells at the stall's price, a neutral seller finds it fair
        // and a generous one generous; the caravan pays more than the stall; glowstone keeps Part 1's price.
        private void ValidateTheDaysSalvage()
        {
            var day = EconomyTuning.Default;

            var generous = new AgentPersonality(greed: -1f, riskTolerance: 0f, sociability: 0f, loyalty: 0f, diligence: 0f);
            var greedy = new AgentPersonality(greed: 1f, riskTolerance: 0f, sociability: 0f, loyalty: 0f, diligence: 0f);
            foreach (var item in new[] { ItemType.IronOre, ItemType.MedicinalHerb })
            {
                uint price = day.Terms(item).StallPrice;
                Assert(day.Supply.Terms(item).Price > price, $"The caravan pays more than the stall for {item}, so the stall gains on what it passes on.");
                Assert(Considerations.MinimumSalePrice(greedy, day, item) <= price, $"Even the greediest crawler sells {item} at the stall's price.");
                Assert(Sale(price, AgentPersonality.Neutral, day, item) == TradeVerdict.Fair, $"A neutral crawler's sale of {item} is fair.");
                Assert(Sale(price, generous, day, item) == TradeVerdict.Generous, $"A generous crawler's sale of {item} is generous.");
            }
            Assert(day.Terms(ItemType.Glowstone).StallPrice == 45 && day.Supply.Terms(ItemType.Glowstone).Price == 70 && day.Supply.Terms(ItemType.Glowstone).Limit == 2,
                "Glowstone, the reward for danger, keeps Part 1's price: the stall 45g, the caravan 70g for 2 a visit.");

            TestLog.Log("[PASS] Test 6: the day's salvage pays for hours of work, and the fairness rule keeps its meaning.");
        }

        private static TradeVerdict Sale(uint price, in AgentPersonality seller, EconomyTuning economy, ItemType item)
        {
            return TradeFairness.ClassifySale(price, Considerations.MinimumSalePrice(seller, economy, item), economy.TradeTrust);
        }

        private static AgentContext CreateContext(float hunger, SharedWorldSnapshot snapshot)
        {
            var inventory = new AgentInventory(AgentInventory.DefaultCapacity, startingGold: 100);
            return new AgentContext(new EntityId(77u, 1u, 1u, 1u), Vec2.Zero, new AgentNeeds(hunger, 90f, 80f), 0f, snapshot,
                new AgentMemory(), 1, inventory: inventory.GetSnapshot(), personality: AgentPersonality.Neutral);
        }

        private static void AssertDelta(in TrustDelta delta, int warmth, int trust, int respect, string what)
        {
            Assert(delta.Warmth == warmth && delta.Trust == trust && delta.Respect == respect,
                $"Trust delta for a {what}: W{delta.Warmth}/T{delta.Trust}/R{delta.Respect} (expected W{warmth}/T{trust}/R{respect}).");
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition)
            {
                throw new Exception($"[ASSERTION FAILED] {message}");
            }
        }
    }
}
