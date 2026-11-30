using System;
using System.Collections.Generic;
using Simpiens.Cognition;
using Simpiens.Cognition.Contracts;
using Simpiens.Cognition.Groups;
using Simpiens.Cognition.Social;
using Simpiens.Core.Session.Layouts;
using Simpiens.Simulation;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Items;
using Simpiens.Simulation.Places;
using Simpiens.Simulation.World;
using Simpiens.Simulation.Workshops;
using Simpiens.Testing.Environment;

namespace Simpiens.Testing.Economy
{
    /// <summary>
    /// The businesses (Epic PLACES plan 3, B.1, D2): the building table names which kinds are businesses (the tavern hall alone); the
    /// service lays one record out per business building of the loaded map, unowned, its account empty and never the market's; on Floor
    /// 1 the hall's bar, kitchen and barrel and the tavern's venue are its own, and the forge and the hearth's venue no business's; its
    /// owner is found by id; and the tills add up. Its block's round trip is SessionRestoreValidator's. The innkeeper (B.2, D3): the draw
    /// among residents who could take it, leaning to the sociable and the loyal; the opening (the bar raised, kept by its owner as its own
    /// hand on the business's hours, leading its crew); nobody hires an owner; the hand-over on leaving to the staff member it liked best,
    /// and the business closed with nobody, until a morning's draw. The till (B.3, D4): its seed at the first opening, a faucet; the ledger
    /// balancing with the tills among its holders; the owner taking what the till holds past the reserve at the end of its hours, once a
    /// day; no second seed for a business reopened. Runs as a test (ValidatorTests).
    /// </summary>
    public class BusinessValidator
    {
        public void RunAllValidationTests()
        {
            TestLog.Log("[BusinessValidator] Beginning business validation...");
            ValidateTheTable();
            ValidateFloorOne();
            ValidateTheDraw();
            ValidateTheLean();
            ValidateTheHandOver();
            ValidateTheTill();
            TestLog.Log("<color=green>[BusinessValidator] ALL 6 TESTS PASSED SUCCESSFULLY!</color>");
        }

        private void ValidateTheTable()
        {
            foreach (BuildingKind kind in Enum.GetValues(typeof(BuildingKind)))
            {
                var row = BuildingTable.Get(kind);
                Assert(row.IsBusiness == (kind == BuildingKind.TavernHall), $"{kind} is {(row.IsBusiness ? "" : "not ")}a business, as the table means.");
                if (row.IsBusiness) Assert(row.CanHost(StationKind.Bar), $"A business ({kind}) hosts the station that serves its venue.");
            }
            TestLog.Log("[PASS] Test 1: the tavern hall alone is a business, and it hosts its bar.");
        }

        private void ValidateFloorOne()
        {
            var map = Floor1Layout.Definition;
            var businesses = new BusinessService().Follow(map);
            Assert(businesses.Count == 1, $"Floor 1 has one business (found {businesses.Count}).");
            var hall = businesses[0];
            Assert(map.Buildings[hall.Building].Key == Floor1Layout.TavernHall, "Floor 1's business is the tavern hall.");
            Assert(!hall.IsOwned && hall.Account.TreasuryGold == 0, "A business starts unowned, its till empty.");
            Assert(hall.Account.StallEntityId == BusinessService.AccountId(hall.Building) && hall.Account.StallEntityId != default, "Its account has the building's fixed id.");
            for (int b = 0; b < map.Buildings.Count; b++)
                Assert((businesses.IndexOfBuilding(b) >= 0) == BuildingTable.Get(map.Buildings[b].Kind).IsBusiness, $"{map.Buildings[b].Key} is a business only if its kind is.");
            for (int s = 0; s < map.Stations.Count; s++)
            {
                string key = map.Stations[s].Key;
                bool hallStation = key == Floor1Layout.Bar || key == Floor1Layout.Kitchen || key == Floor1Layout.BrewBarrel;
                Assert((businesses.IndexOfStation(s) == 0) == hallStation && (hallStation || businesses.IndexOfStation(s) < 0), $"{key} is {(hallStation ? "" : "not ")}the hall's.");
            }
            for (int v = 0; v < map.Venues.Count; v++)
            {
                bool tavern = map.Venues[v].Key == Floor1Layout.TavernVenue;
                Assert((businesses.IndexOfVenue(v) == 0) == tavern && (tavern || businesses.IndexOfVenue(v) < 0), $"{map.Venues[v].Key} is {(tavern ? "" : "not ")}the hall's venue.");
            }
            Assert(businesses.IndexOfOwner(default) < 0 && businesses.IndexOfOwner(new EntityId(1u, 0u, 0u, 1u)) < 0, "Nobody owns an unowned business.");
            var owner = new EntityId(1u, 0u, 0u, 4u);
            businesses.At(0).Owner = owner;
            businesses.At(0).Account = businesses[0].Account.WithTreasury(75);
            Assert(businesses.IndexOfOwner(owner) == 0 && businesses[0].IsOwned && businesses.TotalTill == 75, "An owner is found by its id, and the tills add up.");
            var market = new Market();
            Assert(!market.TryGetStall(hall.Account.StallEntityId, out _), "A business's account is never the market's.");
            businesses.Reset();
            Assert(businesses.Count == 0 && businesses.Follow(map).Count == 1 && !businesses[0].IsOwned, "A reset forgets the businesses; following the map again lays them out afresh.");
            TestLog.Log("[PASS] Test 2: Floor 1's tavern hall is its one business, with its stations, its venue, its owner and its till.");
        }

        private static (SimulationManager Sim, WorldRegistry World, GroupRegistry Groups) Floor()
        {
            var map = Floor1Layout.Definition;
            var world = new WorldRegistry();
            var groups = new GroupRegistry();
            var sectors = new SectorRegistry();
            sectors.Load(map);
            var sim = new SimulationManager(world, null, groupRegistry: groups, sectors: sectors, economyLedger: new EconomyLedger(), supplyService: new SupplyService());
            sim.SetEconomy(EconomyTuning.Default);
            var goods = new List<StallGood>(TradeStallData.GoodsCapacity);
            EconomyTuning.Default.StallGoods(goods);
            var stall = new TradeStallData(EntityId.Generate(), Vec2.Zero, 2000, 2f);
            foreach (var good in goods) stall = stall.WithGood(good);
            sim.RegisterTradeStall(stall);
            sim.EconomyLedger.RecordFaucet(2000, "InitialSeed");
            return (sim, world, groups);
        }

        private static AgentState Resident(WorldRegistry world, SimulationManager sim, float sociability, float loyalty)
        {
            var crawler = HeadlessEntities.Crawler(world, sim, null, new Vec2(-4f, 13f)).Agent;
            crawler.Personality = new AgentPersonality(0f, 0.1f, sociability, loyalty, 0.5f);
            return crawler;
        }

        private void ValidateTheDraw()
        {
            var (sim, world, groups) = Floor();
            var drifter = Resident(world, sim, 1f, 1f);
            drifter.DepartsAtTick = 99999;
            var downed = Resident(world, sim, 1f, 1f);
            downed.IsDowned = true;
            var resident = Resident(world, sim, 0f, 0f);
            var businesses = sim.Businesses;
            int bar = sim.Workshops.IndexOf(StationKind.Bar);
            Assert(businesses.ServingStation(0) == bar && businesses.HoursOf(0) == ShiftBlocks.EveningShift, "The hall's bar serves it, on the evening's hours.");
            Assert(!sim.Workshops[bar].Built, "Before its owner, the bar doesn't stand.");
            sim.OpenBusinesses();
            Assert(businesses[0].Owner == resident.AgentId, "The one resident who could take it owns it: no drifter, nobody downed.");
            Assert(sim.Workshops[bar].Built, "The bar stands from the start.");
            Assert(sim.Workshops.TryGetContract(resident.AgentId, out var own) && own.OwnHand && own.StationIndex == bar && own.Wage == 0 && own.Shifts == ShiftBlocks.EveningShift,
                "Its owner keeps the bar as its own hand, at no wage, on the evening's hours.");
            Assert(groups.TryGetGroup(sim.Workshops[bar].CrewGroupId, out var crew) && crew.LeaderId == resident.AgentId && resident.Memberships.Has(GroupType.Workshop),
                "It leads the bar's crew.");
            Assert(sim.Workshops.CanHire(sim, resident.AgentId, sim.Workshops.IndexOf(StationKind.Forge), 10, 0) == WorkshopRules.Check.AlreadyAnArtisan
                || sim.Workshops.CanHire(sim, resident.AgentId, sim.Workshops.IndexOf(StationKind.Forge), 10, 0) == WorkshopRules.Check.NotBuilt, "The player can't hire an owner at a station.");
            resident.Memory.SetAffinity(WorldRegistry.PlayerEntityId, new AffinityRecord(80, 80, 0, 0, 1, 0));
            Assert(Simpiens.Simulation.Guild.GuildRules.CheckRecruit(sim.Guild, resident, 20, 0, EconomyTuning.Default.Guild, true, 2000) == Simpiens.Simulation.Guild.GuildRules.Check.WorksAStation,
                "Nor can the guild sign it on.");
            Assert(businesses.DrawOwners(sim, sim.Workshops, world.ActiveEntities, 1, 0) == 0 && businesses[0].Owner == resident.AgentId, "An owned business draws nobody.");
            TestLog.Log("[PASS] Test 3: the draw among residents who could take it; the bar raised and kept by its owner on the evening's hours; nobody hires an owner.");
        }

        private void ValidateTheLean()
        {
            var (sim, world, _) = Floor();
            var warm = new HashSet<EntityId>();
            for (int i = 0; i < 6; i++)
            {
                warm.Add(Resident(world, sim, 1f, 1f).AgentId); // weight 1 + 2 + 1 = 4
                Resident(world, sim, 0f, 0f); // weight 1
            }
            var businesses = sim.Businesses;
            int draws = 400, warmDrawn = 0;
            for (int d = 0; d < draws; d++)
            {
                uint tick = (uint)(d * DayClock.TicksPerDay);
                Assert(businesses.DrawOwners(sim, sim.Workshops, world.ActiveEntities, 77, tick) == 1, $"Day {d} draws an owner.");
                var owner = businesses[0].Owner;
                if (warm.Contains(owner)) warmDrawn++;
                businesses.OwnerLeaving(sim, sim.Workshops, owner, tick);
                sim.Workshops.Forget(owner);
                Assert(!businesses[0].IsOwned, "Left to nobody, the business closes.");
            }
            float share = warmDrawn / (float)draws; // 0.8 expected: 6 x 4 against 6 x 1
            Assert(share > 0.72f && share < 0.88f, $"The draw leans to the sociable and the loyal ({share:P0} of draws, 80% expected).");
            TestLog.Log($"[PASS] Test 4: the draw leans to the sociable and the loyal ({share:P0} of {draws} draws, 80% expected).");
        }

        private void ValidateTheHandOver()
        {
            var (sim, world, groups) = Floor();
            var owner = Resident(world, sim, 1f, 1f);
            sim.OpenBusinesses();
            var businesses = sim.Businesses;
            var workshops = sim.Workshops;
            int bar = workshops.IndexOf(StationKind.Bar), kitchen = workshops.IndexOf(StationKind.Kitchen);
            workshops.Raise(kitchen); // its owner's build (S.3)
            var server = Resident(world, sim, 0.5f, 0.5f);
            var cook = Resident(world, sim, 0.5f, 0.5f);
            foreach (var hand in new[] { server, cook }) hand.Memory.SetAffinity(owner.AgentId, new AffinityRecord(60, 60, 0, 0, 1, 0));
            Assert(workshops.Hire(sim, server.AgentId, bar, WorkshopService.AskingWage(sim, server), 0, employer: owner.AgentId) == WorkshopRules.Check.Ok
                && workshops.Hire(sim, cook.AgentId, kitchen, WorkshopService.AskingWage(sim, cook), 0, employer: owner.AgentId) == WorkshopRules.Check.Ok, "A server and a cook are hired.");
            owner.Memory.SetAffinity(server.AgentId, new AffinityRecord(10, 10, 0, 0, 1, 0));
            owner.Memory.SetAffinity(cook.AgentId, new AffinityRecord(50, 40, 0, 0, 1, 0));
            byte crew = workshops[bar].CrewGroupId;

            businesses.OwnerLeaving(sim, workshops, owner.AgentId, 10);
            groups.LeaveAllGroups(owner.AgentId);
            workshops.Forget(owner.AgentId);
            owner.HasLeft = true;
            Assert(businesses[0].Owner == cook.AgentId, "The business passes to the staff member its owner liked best: the cook.");
            Assert(workshops.TryGetContract(cook.AgentId, out var heirs) && heirs.OwnHand && heirs.Wage == 0 && heirs.StationIndex == kitchen, "The cook keeps its kitchen as its own hand, at no wage.");
            Assert(workshops.TryGetContract(server.AgentId, out var servers) && servers.Employer == cook.AgentId && !servers.OwnHand, "The server works for the cook now.");
            Assert(groups.TryGetGroup(crew, out var data) && data.LeaderId == cook.AgentId && workshops[bar].CrewGroupId == crew && workshops[kitchen].CrewGroupId == crew, "The cook leads the crew.");

            businesses.OwnerLeaving(sim, workshops, cook.AgentId, 20);
            groups.LeaveAllGroups(cook.AgentId);
            workshops.Forget(cook.AgentId);
            cook.HasLeft = true;
            Assert(businesses[0].Owner == server.AgentId && workshops.TryGetContract(server.AgentId, out servers) && servers.OwnHand && servers.StationIndex == bar,
                "Then to the server, who keeps the bar as its own hand.");

            businesses.OwnerLeaving(sim, workshops, server.AgentId, 30);
            groups.LeaveAllGroups(server.AgentId);
            workshops.Forget(server.AgentId);
            server.HasLeft = true;
            Assert(!businesses[0].IsOwned && workshops[bar].CrewGroupId == 0 && workshops[kitchen].CrewGroupId == 0 && !groups.TryGetGroup(crew, out _),
                "Left to nobody, the business closes, its crew disbanded.");
            var next = Resident(world, sim, 0.5f, 0.5f);
            Assert(businesses.DrawOwners(sim, workshops, world.ActiveEntities, 3, (uint)DayClock.TicksPerDay) == 1 && businesses[0].Owner == next.AgentId
                && workshops.TryGetContract(next.AgentId, out var reopened) && reopened.OwnHand && reopened.StationIndex == bar, "The morning's draw finds its next owner, who keeps the bar.");
            TestLog.Log("[PASS] Test 5: the hand-over to the staff member liked best, down the line; closed with nobody; reopened by a morning's draw.");
        }

        private static bool Balanced(SimulationManager sim, WorldRegistry world, out int discrepancy)
        {
            uint purses = 0;
            foreach (var entity in world.ActiveEntities) if (entity.Agent?.Inventory != null) purses += (uint)entity.Agent.Inventory.Gold;
            return sim.EconomyLedger.ValidateConservation(sim.ActiveStalls[0].TreasuryGold, purses, sim.Businesses.TotalTill, out discrepancy);
        }

        private void ValidateTheTill()
        {
            var (sim, world, _) = Floor();
            var owner = Resident(world, sim, 1f, 1f);
            owner.Inventory.Gold = 0;
            var patron = Resident(world, sim, 0f, 0f);
            patron.Inventory.Gold = 0;
            var tuning = EconomyTuning.Default.Business;
            var ledger = sim.EconomyLedger;
            sim.OpenBusinesses();
            var businesses = sim.Businesses;
            Assert(businesses[0].Account.TreasuryGold == tuning.TillSeed && businesses[0].Seeded && ledger.GetFaucetTotal(BusinessService.SeedFaucetName) == tuning.TillSeed,
                $"The till starts with its seed ({tuning.TillSeed}g), a faucet the ledger names.");
            Assert(Balanced(sim, world, out int discrepancy), $"The ledger balances with the till among its holders ({discrepancy}g).");
            Assert(!ledger.ValidateConservation(sim.ActiveStalls[0].TreasuryGold, 0, out _), "Without the till it wouldn't.");
            sim.Workshops.Raise(sim.Workshops.IndexOf(StationKind.Kitchen)); // its fit-out standing: nothing to save toward (S.3)
            sim.Workshops.Raise(sim.Workshops.IndexOf(StationKind.BrewBarrel));

            // The evening's takings: a patron pays the till 100g
            patron.Inventory.Gold = 100;
            ledger.RecordFaucet(100, "TestPurse");
            var account = businesses[0].Account;
            Assert(ledger.TryExecuteStallPurchase(account.StallEntityId, ref account, patron.Inventory, 100), "A patron pays the till.");
            businesses.At(0).Account = account;
            Assert(Balanced(sim, world, out discrepancy), $"The ledger balances after ({discrepancy}g).");

            uint profits = ledger.Flows.OwnerProfitGold, wages = ledger.Flows.WageGold;
            uint hoursEnd = (uint)(5 * Simpiens.Simulation.Workshops.ShiftBlocks.TicksEach); // 02:00, the evening's hours over
            businesses.Tick(sim, sim.Workshops, null, hoursEnd - (uint)Simpiens.Simulation.Workshops.ShiftBlocks.TicksEach); // 22:00, still within them
            Assert(owner.Inventory.Gold == 0, "Within its hours the owner takes nothing.");
            businesses.Tick(sim, sim.Workshops, null, hoursEnd);
            uint takings = tuning.TillSeed + 100u - tuning.Reserve;
            Assert(owner.Inventory.Gold == takings && businesses[0].Account.TreasuryGold == tuning.Reserve, $"At the end of its hours the owner takes what's past the reserve ({owner.Inventory.Gold}g of {takings}g).");
            Assert(ledger.Flows.OwnerProfitGold == profits + takings && ledger.Flows.OwnerProfits == 1 && ledger.Flows.WageGold == wages && Balanced(sim, world, out discrepancy),
                $"A transfer in its own tally; the ledger balances ({discrepancy}g).");
            businesses.At(0).Account = businesses[0].Account.WithTreasury(tuning.Reserve + 50u);
            ledger.RecordFaucet(50, "TestTakings");
            businesses.Tick(sim, sim.Workshops, null, hoursEnd + 1);
            businesses.Tick(sim, sim.Workshops, null, hoursEnd + (uint)Simpiens.Simulation.Workshops.ShiftBlocks.TicksEach);
            Assert(owner.Inventory.Gold == takings, "Once a day: nothing more until tomorrow's hours end.");
            businesses.Tick(sim, sim.Workshops, null, hoursEnd + (uint)DayClock.TicksPerDay);
            Assert(owner.Inventory.Gold == takings + 50, "Tomorrow, the next day's.");
            businesses.Tick(sim, sim.Workshops, null, hoursEnd + 2u * (uint)DayClock.TicksPerDay);
            Assert(owner.Inventory.Gold == takings + 50 && businesses[0].Account.TreasuryGold == tuning.Reserve, "A till at its reserve gives nothing.");

            businesses.OwnerLeaving(sim, sim.Workshops, owner.AgentId, 10);
            sim.Workshops.Forget(owner.AgentId);
            owner.HasLeft = true;
            Assert(businesses.Open(sim, sim.Workshops, 0, patron.AgentId, 20) && businesses[0].Account.TreasuryGold == tuning.Reserve
                && ledger.GetFaucetTotal(BusinessService.SeedFaucetName) == tuning.TillSeed, "Reopened under a new owner, it keeps its till: no second seed.");

            // The innkeeper builds from its till and saves toward what it hasn't built (S.3, D6)
            var (fresh, freshWorld, _) = Floor();
            var builder = Resident(freshWorld, fresh, 1f, 1f);
            builder.Inventory.Gold = 0;
            fresh.OpenBusinesses();
            var shop = fresh.Businesses;
            uint price = EconomyTuning.Default.Workshops.CostOf(StationKind.Kitchen), barrel = EconomyTuning.Default.Workshops.CostOf(StationKind.BrewBarrel);
            shop.At(0).Account = shop[0].Account.WithTreasury(tuning.Reserve + price + 30u);
            fresh.EconomyLedger.RecordSink(tuning.TillSeed - (tuning.Reserve + price + 30u), "TestTill");
            int freshKitchen = fresh.Workshops.IndexOf(StationKind.Kitchen), freshBarrel = fresh.Workshops.IndexOf(StationKind.BrewBarrel);
            shop.Tick(fresh, fresh.Workshops, null, hoursEnd);
            Assert(fresh.Workshops[freshKitchen].Built && !fresh.Workshops[freshBarrel].Built && fresh.EconomyLedger.GetSinkTotal(BusinessService.ConstructionSinkName) == price && fresh.EconomyLedger.GetSinkTotal(Simpiens.Simulation.Workshops.WorkshopService.ConstructionSinkName) == 0,
                $"With its price and the reserve in the till, the innkeeper builds its kitchen ({price}g into BusinessConstruction, none into the player's Construction).");
            Assert(fresh.Workshops[freshKitchen].Order == ItemType.Stew && fresh.Workshops[freshKitchen].Remaining == Simpiens.Simulation.Workshops.WorkshopRules.KeepStocked, "And orders it to keep its shelf in stew.");
            Assert(builder.Inventory.Gold == 0 && shop[0].Account.TreasuryGold == tuning.Reserve + 30u, $"Short of the barrel's {barrel}g past the reserve, it takes nothing: it saves toward it.");
            Assert(Balanced(fresh, freshWorld, out discrepancy), $"The ledger balances ({discrepancy}g).");
            TestLog.Log("[PASS] Test 6: the till's seed, a faucet; the ledger balancing with the tills; the takings past the reserve at the hours' end, once a day; no second seed; its kitchen built from the till, saving toward the barrel.");
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new Exception($"[BusinessValidator] FAILED: {message}");
        }
    }
}
