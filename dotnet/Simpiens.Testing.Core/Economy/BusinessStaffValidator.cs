using System;
using System.Collections.Generic;
using Simpiens.Cognition;
using Simpiens.Cognition.Contracts;
using Simpiens.Cognition.Groups;
using Simpiens.Cognition.Memory;
using Simpiens.Cognition.Social;
using Simpiens.Core.Session.Layouts;
using Simpiens.Simulation;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Items;
using Simpiens.Simulation.World;
using Simpiens.Simulation.Workshops;
using Simpiens.Testing.Environment;

namespace Simpiens.Testing.Economy
{
    /// <summary>
    /// A business's staff (Epic PLACES plan 3, S.1, D7): the workshops' artisans, their contracts naming their employer. On Floor 1's
    /// tavern hall, with its owner set by hand (the draw is B.2's): the owner keeps its bar as its own hand, at no wage, and leads the
    /// crew; the bar takes two, a server beside it, a third refused; the kitchen's cook joins the same crew, while the forge keeps the
    /// patron's one artisan; trust is judged toward the employer. Wages come from the till at the caravan's visit, never the stall's
    /// treasury, with trust toward the owner; unpaid, the staff quit and the owner keeps its crew. A crew with two hands on different
    /// shifts keeps its order while either works, binding only the hand on shift, and has none when neither does. A crew led by a
    /// crawler is obeyed on trust and its leader's order is its own. The innkeeper hires (S.2, D7, D10): once an hour, the resident who likes
    /// it best among those who'd take the work at their asking wage, a server at the bar on the business's hours, then a cook once the
    /// kitchen stands on the hours before and into the evening; nobody while the owner is down or its till holds less than a day's wages; and the bar kept by its server alone, the
    /// tavern open. Runs as a test (ValidatorTests).
    /// </summary>
    public class BusinessStaffValidator
    {
        private SimulationManager _sim;
        private WorldRegistry _world;
        private GroupRegistry _groups;
        private AgentState _owner;
        private int _bar, _kitchen, _forge;

        public void RunAllValidationTests()
        {
            TestLog.Log("[BusinessStaffValidator] Beginning business staff validation...");
            Setup();
            ValidateTheCrew();
            ValidateWagesFromTheTill();
            ValidateTwoHandsOneOrder();
            ValidateCompliance();
            ValidateTheInnkeeperHires();
            TestLog.Log("<color=green>[BusinessStaffValidator] ALL 5 TESTS PASSED SUCCESSFULLY!</color>");
        }

        private void Setup()
        {
            var map = Floor1Layout.Definition;
            _world = new WorldRegistry();
            _groups = new GroupRegistry();
            var sectors = new SectorRegistry();
            sectors.Load(map);
            _sim = new SimulationManager(_world, null, groupRegistry: _groups, sectors: sectors, economyLedger: new EconomyLedger(), supplyService: new SupplyService());
            _sim.SetEconomy(EconomyTuning.Default);
            var goods = new List<StallGood>(TradeStallData.GoodsCapacity);
            EconomyTuning.Default.StallGoods(goods);
            var stall = new TradeStallData(EntityId.Generate(), Vec2.Zero, 2000, 2f);
            foreach (var good in goods) stall = stall.WithGood(good);
            _sim.RegisterTradeStall(stall);
            var workshops = _sim.Workshops;
            _bar = workshops.IndexOf(StationKind.Bar);
            _kitchen = workshops.IndexOf(StationKind.Kitchen);
            _forge = workshops.IndexOf(StationKind.Forge);
            Assert(workshops.Build(_sim, _forge, 0) == WorkshopRules.Check.Ok, "The patron builds its forge.");
            Assert(workshops.Build(_sim, _bar, 0) == WorkshopRules.Check.Business, "The player can't build the hall's bar: a business's.");
            workshops.Raise(_bar); // the opening's (B.2), and its owner's kitchen (S.3)
            workshops.Raise(_kitchen);
            _owner = Crawler(trustsOwner: false, trustsPlayer: false);
            _sim.Businesses.At(0).Owner = _owner.AgentId;
        }

        private AgentState Crawler(bool trustsOwner, bool trustsPlayer)
        {
            var crawler = HeadlessEntities.Crawler(_world, _sim, null, new Vec2(1.5f, 10.5f)).Agent;
            crawler.Personality = new AgentPersonality(0f, 0.1f, 0.5f, 0.5f, 0.5f);
            if (trustsPlayer) crawler.Memory.SetAffinity(WorldRegistry.PlayerEntityId, new AffinityRecord(40, 60, 0, 0, 1, 0));
            if (trustsOwner && _owner != null) crawler.Memory.SetAffinity(_owner.AgentId, new AffinityRecord(40, 60, 0, 0, 1, 0));
            return crawler;
        }

        private ushort Asking(AgentState crawler) => WorkshopService.AskingWage(_sim, crawler);

        private void ValidateTheCrew()
        {
            var workshops = _sim.Workshops;
            Assert(StationTable.Get(StationKind.Bar).Crew == 2 && StationTable.Get(StationKind.Forge).Crew == 1 && StationTable.Get(StationKind.BrewBarrel).Crew == 0,
                "The bar takes two hands, the forge one, the barrel none.");
            var owner = _owner.AgentId;
            Assert(workshops.Hire(_sim, owner, _bar, 0, 0, employer: owner) == WorkshopRules.Check.Ok, "The owner keeps its own bar, at no wage.");
            Assert(workshops.TryGetContract(owner, out var own) && own.OwnHand && !own.ForPatron && own.EmployerId == owner, "Its contract is its own.");
            byte crew = workshops[_bar].CrewGroupId;
            Assert(crew != 0 && _groups.TryGetGroup(crew, out var crewData) && crewData.LeaderId == owner && crewData.Type == GroupType.Workshop, "The bar's crew is the owner's.");
            Assert(_groups.TryGetMembership(owner, GroupType.Workshop, out var lead) && lead.GroupId == crew && lead.Role == RoleRank.Leader, "The owner leads it, on its roster as its leader.");

            var wary = Crawler(trustsOwner: false, trustsPlayer: true);
            Assert(workshops.CanHire(_sim, wary.AgentId, _bar, Asking(wary), 0, employer: owner) == WorkshopRules.Check.NotYetTrusted, "Trusting the player is nothing to the owner.");
            var server = Crawler(trustsOwner: true, trustsPlayer: false);
            Assert(workshops.CanHire(_sim, server.AgentId, _forge, Asking(server), 0) == WorkshopRules.Check.NotYetTrusted, "Trusting the owner is nothing to the player.");
            Assert(workshops.Hire(_sim, server.AgentId, _bar, Asking(server), 0, employer: owner) == WorkshopRules.Check.Ok, "A server is hired at the bar beside the owner.");
            Assert(_groups.TryGetMembership(server.AgentId, GroupType.Workshop, out var follows) && follows.GroupId == crew && follows.Role == RoleRank.Follower, "The server follows in the owner's crew.");
            Assert(workshops.CrewAt(_bar) == 2 && workshops.ArtisanAt(_bar) == owner, "The bar has two hands, the owner first.");
            var third = Crawler(trustsOwner: true, trustsPlayer: true);
            Assert(workshops.CanHire(_sim, third.AgentId, _bar, Asking(third), 0, employer: owner) == WorkshopRules.Check.Staffed, "A third hand at the bar is refused: it is staffed.");

            var cook = Crawler(trustsOwner: true, trustsPlayer: false);
            Assert(workshops.Hire(_sim, cook.AgentId, _kitchen, Asking(cook), 0, employer: owner) == WorkshopRules.Check.Ok, "A cook is hired at the kitchen.");
            Assert(workshops[_kitchen].CrewGroupId == crew, "The kitchen's cook joins the same crew: a crawler leads one crew, so a business has one.");
            Assert(_groups.TryGetMembership(owner, GroupType.Workshop, out lead) && lead.GroupId == crew && lead.Role == RoleRank.Leader, "The owner still leads it.");

            var smith = Crawler(trustsOwner: false, trustsPlayer: true);
            Assert(workshops.Hire(_sim, smith.AgentId, _forge, Asking(smith), 0) == WorkshopRules.Check.Ok, "The patron hires its smith at the forge.");
            Assert(workshops.TryGetContract(smith.AgentId, out var patrons) && patrons.ForPatron && patrons.EmployerId == WorldRegistry.PlayerEntityId, "The smith's employer is the patron.");
            Assert(_groups.TryGetGroup(workshops[_forge].CrewGroupId, out var forgeCrew) && forgeCrew.IsPatronLed && workshops[_forge].CrewGroupId != crew, "The forge's crew is the patron's own.");
            Assert(workshops.CanHire(_sim, third.AgentId, _forge, Asking(third), 0) == WorkshopRules.Check.Staffed, "The forge takes one.");
            TestLog.Log("[PASS] Test 1: the owner keeps its bar and leads one crew; a server beside it, a third refused; the cook joins it; the forge stays the patron's; trust toward the employer.");
        }

        private void ValidateWagesFromTheTill()
        {
            var workshops = _sim.Workshops;
            var staff = new List<ArtisanContract>();
            foreach (var contract in workshops.Artisans) if (!contract.ForPatron && !contract.OwnHand) staff.Add(contract);
            Assert(staff.Count == 2, "The server and the cook are the owner's paid staff.");
            uint wages = 0;
            foreach (var contract in staff) wages += contract.Wage;
            workshops.TryGetContract(workshops.ArtisanAt(_forge), out var smithContract);
            _sim.Businesses.At(0).Account = _sim.Businesses[0].Account.WithTreasury(wages + 1);
            uint treasury = _sim.ActiveStalls[0].TreasuryGold;
            int ownerGold = _owner.Inventory.Gold;
            var gold = new int[staff.Count];
            var trust = new int[staff.Count];
            var playerTrust = new int[staff.Count];
            for (int s = 0; s < staff.Count; s++)
            {
                var entity = _world.GetEntity(staff[s].CrawlerId);
                gold[s] = entity.Agent.Inventory.Gold;
                trust[s] = entity.Agent.Memory.GetAffinity(_owner.AgentId, 1).Trust;
                playerTrust[s] = entity.Agent.Memory.GetAffinity(WorldRegistry.PlayerEntityId, 1).Trust;
            }
            var after = workshops.PayWages(_sim, _sim.ActiveStalls[0], 1);
            Assert(after.TreasuryGold == treasury - smithContract.Wage && _sim.ActiveStalls[0].TreasuryGold == after.TreasuryGold && _sim.Businesses[0].Account.TreasuryGold == wages + 1,
                $"The caravan's visit pays only the patron's smith from the stall's treasury ({treasury}g to {after.TreasuryGold}g, the smith's wage {smithContract.Wage}g), and nothing of the till.");
            Close(1);
            Assert(_sim.Businesses[0].Account.TreasuryGold == 1, $"At its closing the till pays the server and the cook ({wages}g; it holds {_sim.Businesses[0].Account.TreasuryGold}g after).");
            Assert(_owner.Inventory.Gold == ownerGold, "The owner draws no wage at its own bar.");
            for (int s = 0; s < staff.Count; s++)
            {
                var entity = _world.GetEntity(staff[s].CrawlerId);
                var agent = entity.Agent;
                Assert(agent.Inventory.Gold == gold[s] + staff[s].Wage, $"Its wage is in its purse ({agent.Inventory.Gold}g).");
                Assert(agent.Memory.GetAffinity(_owner.AgentId, 1).Trust > trust[s] && agent.Memory.GetAffinity(WorldRegistry.PlayerEntityId, 1).Trust == playerTrust[s],
                    "Paid, it trusts the owner more, and the player no differently.");
            }

            byte crew = workshops[_bar].CrewGroupId;
            int visits = EconomyTuning.Default.Workshops.MaxUnpaidVisits;
            for (int v = 1; v <= visits; v++)
            {
                Close((uint)(1 + v));
                if (v < visits)
                    foreach (var contract in staff)
                        Assert(workshops.TryGetContract(contract.CrawlerId, out var now) && now.UnpaidVisits == v, $"Unpaid, its unpaid visits count up ({v}).");
            }
            foreach (var contract in staff) Assert(!workshops.IsArtisan(contract.CrawlerId), "Unpaid visit after visit, the staff quit.");
            Assert(workshops.TryGetContract(_owner.AgentId, out var own) && own.OwnHand && own.UnpaidVisits == 0, "The owner never goes unpaid at its own bar, nor quits it.");
            Assert(_groups.TryGetGroup(crew, out var crewData) && crewData.LeaderId == _owner.AgentId && workshops[_bar].CrewGroupId == crew, "And it keeps its crew.");
            TestLog.Log("[PASS] Test 2: the till pays the owner's staff at its closing, the stall only the patron's at the visit; trust toward the owner; unpaid, they quit and the owner keeps its crew.");
        }

        // The business's closing (S.3, D7): its staff paid from the till
        private void Close(uint tick)
        {
            ref var business = ref _sim.Businesses.At(0);
            business.Account = _sim.Workshops.PayStaff(_sim, business.Owner, business.Account, tick);
        }

        private void ValidateTwoHandsOneOrder()
        {
            var workshops = _sim.Workshops;
            var server = Crawler(trustsOwner: true, trustsPlayer: false);
            Assert(workshops.Hire(_sim, server.AgentId, _bar, Asking(server), 10, employer: _owner.AgentId) == WorkshopRules.Check.Ok, "A new server is hired.");
            Assert(workshops.SetShifts(_sim, server.AgentId, ShiftBlocks.DayShift) == WorkshopRules.Check.Business, "The player can't set a business's hours.");
            Assert(workshops.KeepHours(_owner.AgentId, ShiftBlocks.EveningShift) && workshops.KeepHours(server.AgentId, ShiftBlocks.DayShift), "The owner works the evening, the server the day.");
            byte crew = workshops[_bar].CrewGroupId;
            uint evening = (uint)(3 * ShiftBlocks.TicksEach + 5);
            workshops.TickShifts(_sim, evening);
            Assert(_groups.TryGetGroup(crew, out var data) && data.ActiveDirective.Type == DirectiveType.WorkStation && data.ActiveDirective.IsActive(evening),
                "In the evening the crew's order stands, though its server is off shift.");
            Assert(data.ActiveDirective.LeaderId == _owner.AgentId, "Its leader issued it.");
            Assert(data.DirectiveBinds(evening, onShift: true) && !data.DirectiveBinds(evening, onShift: false), "It binds the hand on shift, not the one off.");
            Assert(workshops.OrderFor(_owner.AgentId, evening).IsActive && !workshops.OrderFor(server.AgentId, evening).IsActive, "The owner is on shift, the server isn't.");

            uint day = (uint)(DayClock.TicksPerDay + 1 * ShiftBlocks.TicksEach + 5);
            workshops.TickShifts(_sim, day);
            Assert(_groups.TryGetGroup(crew, out data) && data.ActiveDirective.IsActive(day) && workshops.OrderFor(server.AgentId, day).IsActive && !workshops.OrderFor(_owner.AgentId, day).IsActive,
                "In the day it stands for the server.");
            uint dawn = (uint)(2 * DayClock.TicksPerDay + 5);
            workshops.TickShifts(_sim, dawn);
            Assert(_groups.TryGetGroup(crew, out data) && !data.ActiveDirective.IsActive(dawn), "At dawn, with neither on shift, there is none.");
            TestLog.Log("[PASS] Test 3: a crew of two on different shifts keeps its order while either works, binding only the hand on shift.");
        }

        private void ValidateCompliance()
        {
            var owner = _owner.AgentId;
            byte crew = _sim.Workshops[_bar].CrewGroupId;
            Assert(_groups.TryGetGroup(crew, out var data) && data.IsEmployer && !data.IsPatronLed, "A crawler-led crew is an employer's: obeyed on trust, never succeeded.");
            var follower = new EntityId(9u, 0u, 0u, 77u);
            var memory = new AgentMemory();
            memory.SetAffinity(owner, new AffinityRecord(warmth: 20, trust: 60, fear: 90, respect: 40, 1, 100));
            var membership = new GroupMembership(crew, RoleRank.Follower, 80, 50);
            var context = new AgentContext(follower, Vec2.Zero, new AgentNeeds(hunger: 20, energy: 80, social: 50), frustration: 10f, null, memory, 100, membership, IdentityTag.Default);
            // U = (Trust * 0.35) + (Respect * 0.25) + (Allegiance * 0.25) + (Warmth * 0.15) - (Hunger * 0.30) - (Frustration * 0.20) = 21 + 10 + 20 + 3 - 6 - 2 = 46
            float u = ComplianceUtility.CalculateUtility(context, data);
            Assert(SimMath.Abs(u - 46f) < 0.001f, $"The owner's crew is obeyed on trust, fear counting nothing (expected 46, got {u}).");
            var own = new AgentContext(owner, Vec2.Zero, new AgentNeeds(hunger: 20, energy: 80, social: 50), frustration: 10f, null, new AgentMemory(), 100,
                new GroupMembership(crew, RoleRank.Leader, 100, 0), IdentityTag.Default);
            Assert(ComplianceUtility.CalculateUtility(own, data) == ComplianceUtility.OwnOrder && ComplianceUtility.Evaluate(own, data) == ComplianceDecision.Comply, "Its leader complies with its own order.");
            var settlement = new GroupData(5, GroupType.Settlement, owner, Vec2.Zero, GroupDirective.None, 2, 90);
            Assert(!settlement.IsEmployer, "A settlement is no employer: succeeded, and obeyed on fear and respect.");
            TestLog.Log("[PASS] Test 4: a crawler-led crew is obeyed on trust, and its leader complies with its own order.");
        }

        private void ValidateTheInnkeeperHires()
        {
            Setup(); // a fresh outpost, its one crawler the owner-to-be
            var businesses = _sim.Businesses;
            businesses.At(0).Owner = default; // Setup's hand-set owner gives way to the opening's
            var world = _world;
            Assert(businesses.Open(_sim, _sim.Workshops, 0, _owner.AgentId, 0), "The tavern opens under its owner.");
            var owner = _owner.AgentId;
            var keen = Crawler(trustsOwner: true, trustsPlayer: false);
            var keener = Crawler(trustsOwner: true, trustsPlayer: false);
            keener.Memory.SetAffinity(owner, new AffinityRecord(70, 80, 0, 0, 1, 0));
            var wary = Crawler(trustsOwner: false, trustsPlayer: true);
            var workshops = _sim.Workshops;
            uint hour = (uint)DayClock.TicksPerHour;

            _owner.IsDowned = true;
            businesses.HireStaff(_sim, workshops, world.ActiveEntities, hour);
            Assert(workshops.CrewAt(_bar) == 1, "While its owner is down, nobody is hired.");
            _owner.IsDowned = false;
            uint till = businesses[0].Account.TreasuryGold;
            businesses.At(0).Account = businesses[0].Account.WithTreasury(Simpiens.Simulation.Places.BusinessService.DaysWages(_sim, Asking(keener)) - 1);
            businesses.HireStaff(_sim, workshops, world.ActiveEntities, hour);
            Assert(workshops.CrewAt(_bar) == 1, "With less than a closing's wages in its till, nobody is hired.");
            businesses.At(0).Account = businesses[0].Account.WithTreasury(till);
            businesses.HireStaff(_sim, workshops, world.ActiveEntities, hour);
            Assert(workshops.TryGetContract(keener.AgentId, out var server) && server.StationIndex == _bar && server.Employer == owner
                && server.Wage == Asking(keener) && server.Shifts == ShiftBlocks.EveningShift, "The resident who likes the owner best serves at the bar, at its asking wage, on the evening's hours.");
            Assert(!workshops.IsArtisan(keen.AgentId) && !workshops.IsArtisan(wary.AgentId), "One hire an hour.");
            businesses.HireStaff(_sim, workshops, world.ActiveEntities, 2 * hour);
            Assert(workshops.TryGetContract(keen.AgentId, out var cook) && cook.StationIndex == _kitchen && cook.Shifts == ShiftBlocks.Earlier(ShiftBlocks.EveningShift)
                && cook.Shifts == 0b001100, "With the bar full and the kitchen standing, a cook, on the hours before and into the evening (14:00 to 22:00).");
            businesses.HireStaff(_sim, workshops, world.ActiveEntities, 3 * hour);
            Assert(!workshops.IsArtisan(wary.AgentId) && workshops.CrewAt(_forge) == 0, "Who doesn't trust the owner isn't hired, and the patron's forge is none of the owner's.");

            // D10: kept by its server alone, the tavern opens in its hours
            uint evening = (uint)(3 * ShiftBlocks.TicksEach + 5);
            var place = Floor1Layout.Definition.Stations[_bar].Position;
            keener.Position = place;
            _owner.Position = new Vec2(-20f, -20f);
            ulong kept = workshops.KeptMask(_sim, evening);
            Assert((kept & (1UL << _bar)) != 0, "With its owner away, its server at the bar on shift keeps it.");
            int tavern = -1;
            for (int v = 0; v < Floor1Layout.Definition.Venues.Count; v++) if (Floor1Layout.Definition.Venues[v].Key == Floor1Layout.TavernVenue) tavern = v;
            Assert((Simpiens.Simulation.World.VenueRules.OpenMask(Floor1Layout.Definition, evening, workshops.BuiltMask, kept) & (1u << tavern)) != 0, "And the tavern is open.");
            TestLog.Log("[PASS] Test 5: the innkeeper hires the resident who likes it best, a server on the evening, a cook once the kitchen stands; the server keeps the bar alone.");
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("[BusinessStaffValidator] FAILED: " + message);
        }
    }
}
