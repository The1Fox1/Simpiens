using System;
using Simpiens.Cognition;
using Simpiens.Cognition.Contracts;
using Simpiens.Cognition.Groups;
using Simpiens.Cognition.Memory;
using Simpiens.Cognition.Planning;
using Simpiens.Cognition.Social;
using Simpiens.Intervention;
using Simpiens.Narrative;
using Simpiens.Simulation;
using Simpiens.Testing.Sociopolitical;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Persistence;
using Simpiens.Simulation.Spatial;
using Simpiens.Simulation.World;

namespace Simpiens.Testing.Persistence
{
    /// <summary>
    /// Milestone 1 completion plan, step 3: every owner restores what it captured. For each part: capture, serialize,
    /// deserialize, restore into a fresh owner that held something else, capture again: the bytes must match. A restored
    /// crawler starts without work in progress; the clock and the id sequence resume where the save left them.
    /// The live round trip of a whole session is SessionRestoreScenario.
    /// </summary>
    public class SessionRestoreValidator
    {
        private static readonly EntityId A = new EntityId(1u, 0u, 0u, 7u);
        private static readonly EntityId B = new EntityId(2u, 0u, 0u, 3u);
        private static readonly EntityId C = new EntityId(3u, 0u, 0u, 9u);

        public void RunAllValidationTests()
        {
            TestLog.Log("[SessionRestoreValidator] Beginning session restore validation...");

            ValidateMemoryRoundTrips();
            ValidateLedgerRoundTrips();
            ValidateGroupsRoundTrip();
            ValidateGuildRoundTrips();
            ValidateWorkshopsRoundTrip();
            ValidateBusinessesRoundTrip();
            ValidateDecorRoundTrip();
            ValidateCreaturesRoundTrip();
            ValidatePilesRoundTrip();
            ValidateChronicleRoundTrips();
            ValidateSupplyAndFogRoundTrip();
            ValidateCrawlerRecordRoundTripsWithoutWork();
            ValidateClockAndIdsResume();
            ValidateBountyIdsResume();

            TestLog.Log("<color=green>[SessionRestoreValidator] ALL 12 TESTS PASSED SUCCESSFULLY!</color>");
        }

        private void ValidateMemoryRoundTrips()
        {
            var memory = new AgentMemory();
            memory.SpatialMemoryMap[A] = new SpatialMemoryRecord(A, EntityType.Resource, new GridPoint(4, -2), 120u, ItemType.MedicinalHerb);
            memory.SpatialMemoryMap[C] = new SpatialMemoryRecord(C, EntityType.Stall, new GridPoint(0, 1), 130u);
            memory.BlacklistEntity(B, 700u);
            memory.SetAffinity(C, new AffinityRecord(-20, 35, 10, 5, 9, 222u));
            var peer = new AgentMemory();
            memory.TryGossip(peer, B, A, 300u); // a gossip cooldown, events on both sides
            for (uint t = 0; t < 60; t++) memory.RecordEvent(MemoryEventType.AgentSpotted, B, new GridPoint((int)t, 0), 400u + t); // wraps the 50-event ledger
            memory.NoteSectorVisit(7, 499u);

            var fresh = new AgentMemory();
            fresh.SpatialMemoryMap[B] = new SpatialMemoryRecord(B, EntityType.Pawn, GridPoint.Zero, 1u);
            fresh.RecordEvent(MemoryEventType.Attacked, C, GridPoint.Zero, 2u);

            var save = new MemorySave();
            memory.CaptureTo(save);
            var bytes = SaveSerializer.Serialize(save);
            fresh.RestoreFrom(SaveSerializer.Deserialize<MemorySave>(bytes));
            var again = new MemorySave();
            fresh.CaptureTo(again);

            AssertSameBytes(bytes, SaveSerializer.Serialize(again), "A memory restored from its save");
            Assert(!fresh.SpatialMemoryMap.ContainsKey(B), "What the fresh memory held before the load is gone.");
            Assert(fresh.EventLedger.Count == 50 && fresh.EventLedger.GetEvent(49).SimulationTick == 459u, "The event ledger holds the newest 50 events in order.");
            Assert(!fresh.CanGossipWith(B, 400u) && fresh.CanGossipWith(B, 600u), "The gossip cooldown came back.");
            Assert(fresh.IsBlacklisted(B, 650u) && fresh.LastSectorVisit(7) == 500u, "The blacklist and sector visits came back.");

            TestLog.Log("[PASS] Test 1: a memory restores sightings, blacklist, gossip cooldowns, affinities, a wrapped event ledger and sector visits.");
        }

        private void ValidateLedgerRoundTrips()
        {
            var ledger = new EconomyLedger();
            var stall = TestStalls.Stall(A, Vec2.Zero, treasuryGold: 900);
            ledger.RecordFaucet(800, "InitialSeed");
            ledger.RecordSink(30, SupplyService.UpkeepSinkName);
            ledger.TryLockEscrow(A, 4, 25, ref stall);
            ledger.TryLockEscrow(A, 2, 15, ref stall);
            var buyer = new Simpiens.Cognition.Inventory.AgentInventory(4, startingGold: 50);
            ledger.TryExecuteStallPurchase(A, ref stall, buyer, 12);

            var fresh = new EconomyLedger();
            fresh.RecordFaucet(5, "Elsewhere");

            var save = new LedgerSave();
            ledger.CaptureTo(save);
            var bytes = SaveSerializer.Serialize(save);
            fresh.RestoreFrom(SaveSerializer.Deserialize<LedgerSave>(bytes));
            var again = new LedgerSave();
            fresh.CaptureTo(again);

            AssertSameBytes(bytes, SaveSerializer.Serialize(again), "A ledger restored from its save");
            Assert(fresh.GetFaucetTotal("Elsewhere") == 0 && fresh.GetFaucetTotal("InitialSeed") == 800, "The restored ledger holds the saved faucets only.");
            Assert(fresh.HasEscrow(4) && fresh.GetEscrowAmount(2) == 15 && fresh.TotalEscrowGold == 40, "Escrows came back.");
            Assert(fresh.Flows.Purchases == 1 && fresh.Flows.PurchaseGold == 12, "Flow counters came back.");

            TestLog.Log("[PASS] Test 2: a ledger restores totals, escrows, flows and named faucets and sinks, and drops what it held.");
        }

        private void ValidateGroupsRoundTrip()
        {
            var groups = new GroupRegistry();
            var d = new EntityId(4u, 0u, 0u, 1u);
            byte first = groups.CreateGroup(GroupType.Settlement, A, new Vec2(2f, 3f), 90);
            groups.AddMember(first, d);
            byte third = groups.CreateGroup(GroupType.FactionGuild, B, new Vec2(5f, 5f), 70);
            byte second = groups.CreateGroup(GroupType.TemporaryParty, C, new Vec2(-1f, 0f), 40, parentGroupId: third); // a party inside the guild (Epic 10 G5)
            groups.SetDirective(second, new GroupDirective(DirectiveType.DefendAnchor, second, C, new Vec2(-1f, 0f), default, 5u, 900u));
            groups.DisbandGroup(first); // slot 1 is free; groups 2 and 3 are active
            groups.AddMember(second, d, RoleRank.Officer, 55); // d in a party and a guild at once (Epic 10 G4, D1)
            groups.AddMember(third, d, RoleRank.Follower, 65);

            var fresh = new GroupRegistry();
            fresh.CreateGroup(GroupType.Settlement, new EntityId(9u, 9u, 9u, 9u), Vec2.Zero);

            var save = new GroupSave();
            groups.CaptureTo(save);
            var bytes = SaveSerializer.Serialize(save);
            fresh.RestoreFrom(SaveSerializer.Deserialize<GroupSave>(bytes));
            var again = new GroupSave();
            fresh.CaptureTo(again);

            AssertSameBytes(bytes, SaveSerializer.Serialize(again), "A group registry restored from its save");
            Assert(fresh.ActiveGroupCount == 2, $"Two groups are active after the load ({fresh.ActiveGroupCount}).");
            Assert(fresh.TryGetGroup(second, out var g2) && g2.LeaderId == C && g2.ActiveDirective.Type == DirectiveType.DefendAnchor, "Group ids, leaders and directives came back.");
            Assert(g2.ParentGroupId == third && fresh.TryGetGroup(third, out var g3) && g3.ParentGroupId == 0, "A party's guild came back (Epic 10 G5).");
            Assert(fresh.TryGetOnlyMembership(B, out var m) && m.GroupId == third && m.Role == RoleRank.Leader, "Memberships came back.");
            var several = fresh.GetMemberships(d);
            Assert(several.Count == 2 && fresh.TryGetMembership(d, second, out var inParty) && inParty.Role == RoleRank.Officer && inParty.Allegiance == 55
                && fresh.TryGetMembership(d, third, out var inGuild) && inGuild.Allegiance == 65, "A crawler's several memberships came back, each with its own role and allegiance.");
            Assert(several.KindAt(0) == GroupType.TemporaryParty && several.KindAt(1) == GroupType.FactionGuild, "They come back in kind order.");
            Assert(fresh.CreateGroup(GroupType.TemporaryParty, A, Vec2.Zero) == first, "The free slot is still the lowest one.");

            TestLog.Log("[PASS] Test 3: a group registry restores group ids, leaders, rosters, directives and memberships.");
        }

        // Epic PLACES plan 3, B.1: a business's owner, profit day, till and shelf come back; a save without the block, or a building not the map's, loads them afresh
        private void ValidateBusinessesRoundTrip()
        {
            var map = Simpiens.Core.Session.Layouts.Floor1Layout.Definition;
            var businesses = new Simpiens.Simulation.Places.BusinessService().Follow(map);
            ref var hall = ref businesses.At(0);
            hall.Owner = new EntityId(3u, 0u, 0u, 9u);
            hall.ProfitDay = 4;
            hall.Account = hall.Account.WithTreasury(212).WithGood(new StallGood(ItemType.Ale, StallRole.Sells, 12, 6));
            var save = new BusinessSave();
            businesses.CaptureTo(save);
            var bytes = SaveSerializer.Serialize(save);
            var back = new Simpiens.Simulation.Places.BusinessService().Follow(map);
            back.RestoreFrom(SaveSerializer.Deserialize<BusinessSave>(bytes));
            var again = new BusinessSave();
            back.CaptureTo(again);
            AssertSameBytes(bytes, SaveSerializer.Serialize(again), "The businesses restored from their save");
            Assert(back[0].Owner == hall.Owner && back[0].ProfitDay == 4 && back[0].Account.TreasuryGold == 212 && back[0].Account.StockOf(ItemType.Ale) == 6,
                "Its owner, its profit day, its till and its shelf come back.");
            back.RestoreFrom(null);
            Assert(back.Count == 1 && !back[0].IsOwned && back[0].Account.TreasuryGold == 0, "A save without the block loads every business afresh.");
            var stray = new BusinessSave { Businesses = new[] { new Simpiens.Simulation.Places.BusinessState { Building = 200, Owner = hall.Owner } } };
            back.RestoreFrom(stray);
            Assert(!back[0].IsOwned, "A saved business whose building isn't one of the map's is dropped.");
            TestLog.Log("[PASS] Businesses (Epic PLACES plan 3, B.1) restore their owners, profit days, tills and shelves, matched by building.");
        }

        // Epic 10 G4.6: the guild's group, its members' contracts in join order and the cooldowns come back exactly
        private void ValidateDecorRoundTrip()
        {
            var map = Simpiens.Core.Session.Layouts.Floor1Layout.Definition;
            var decor = new Simpiens.Simulation.Places.DecorService().Follow(map);
            decor.TakeOut(0, 1u); // the tavern hall's lantern by its door
            var save = new DecorSave();
            decor.CaptureTo(save);
            var bytes = SaveSerializer.Serialize(save);
            var back = new Simpiens.Simulation.Places.DecorService().Follow(map);
            back.RestoreFrom(SaveSerializer.Deserialize<DecorSave>(bytes));
            var again = new DecorSave();
            back.CaptureTo(again);
            AssertSameBytes(bytes, SaveSerializer.Serialize(again), "The decor restored from its save");
            Assert(back.PieceIn(0) == Simpiens.Simulation.Places.DecorKind.None && back.BeautyOf(map.DecorSlots[0].Building) == decor.BeautyOf(map.DecorSlots[0].Building),
                "A piece taken out stays out, and the beauty is computed again.");
            TestLog.Log("[PASS] Decor (Epic PLACES plan 4, E.5) restores the piece in each slot, its beauty computed again.");
        }

        private void ValidateWorkshopsRoundTrip()
        {
            var map = Simpiens.Core.Session.Layouts.Floor1Layout.Definition;
            var save = new WorkshopSave
            {
                Stations = new[]
                {
                    // A forge mid-make (Epic 10 Part 2, W0.5): its order, its progress, its inputs taken, its crew
                    new Simpiens.Simulation.Workshops.StationState
                    {
                        Kind = Simpiens.Simulation.Items.StationKind.Forge, Built = true, Order = ItemType.ToolPickaxe, Remaining = 3,
                        Progress = 240, InputsTaken = true, CrewGroupId = 5, Made = 7
                    },
                    // A still holding a make the stall had no room for
                    new Simpiens.Simulation.Workshops.StationState
                    {
                        Kind = Simpiens.Simulation.Items.StationKind.Still, Built = true, Order = (ItemType)9, HeldOutput = 1, HeldGrade = 1, Made = 2
                    },
                    // The guildhall's drill yard, built (Epic 11, S3.4): no order, no artisan
                    new Simpiens.Simulation.Workshops.StationState { Kind = Simpiens.Simulation.Items.StationKind.DrillYard, Built = true },
                    // The tavern, built (Epic LIFE-1 plan 2, T.4): no recipes, kept by a keeper on its shifts
                    new Simpiens.Simulation.Workshops.StationState { Kind = Simpiens.Simulation.Items.StationKind.Bar, Built = true },
                    // The tavern hall's kitchen, unbuilt, and its brew barrel mid-batch on a keep-stocked order (Epic PLACES plan 2, T.4, T.5)
                    Simpiens.Simulation.Workshops.StationState.Unbuilt(Simpiens.Simulation.Items.StationKind.Kitchen),
                    new Simpiens.Simulation.Workshops.StationState
                    {
                        Kind = Simpiens.Simulation.Items.StationKind.BrewBarrel, Built = true, Order = ItemType.Ale, Remaining = Simpiens.Simulation.Workshops.WorkshopRules.KeepStocked,
                        Progress = 1500, InputsTaken = true, Made = 3
                    },
                    // The guildhall yard's training dummies (Epic PLACES plan 4, Y.1): one standing, two plots
                    new Simpiens.Simulation.Workshops.StationState { Kind = Simpiens.Simulation.Items.StationKind.TrainingDummy, Built = true },
                    Simpiens.Simulation.Workshops.StationState.Unbuilt(Simpiens.Simulation.Items.StationKind.TrainingDummy),
                    Simpiens.Simulation.Workshops.StationState.Unbuilt(Simpiens.Simulation.Items.StationKind.TrainingDummy),
                },
                // The forge's artisan, unpaid once, on the day shift and off on a break (W1.2, W1.3), and a crawler who can't
                // be hired again yet
                Artisans = new[] { new Simpiens.Simulation.Workshops.ArtisanContract(C, 0, 6, 120u, 1, Simpiens.Simulation.Workshops.ShiftBlocks.DayShift, onBreak: true, shiftRunTicks: 1234),
                    // A business's server (Epic PLACES plan 3, S.1): its employer the tavern's owner
                    new Simpiens.Simulation.Workshops.ArtisanContract(B, 3, 5, 300u, shifts: Simpiens.Simulation.Workshops.ShiftBlocks.EveningShift, employer: A) },
                Cooldowns = new[] { new IdTickRecord { Id = A, Tick = 4000u } },
                // Two masterpieces (Epic 11, S8.1): one on the stall's shelf, one out in the world with its owners and a kill
                Masterpieces = new[] { Masterpiece(1, ItemType.IronBlade, Simpiens.Simulation.Workshops.MasterpiecePlace.Shelf, owners: new EntityId[0]),
                    Masterpiece(2, ItemType.RingCoat, Simpiens.Simulation.Workshops.MasterpiecePlace.World, owners: new[] { A, B, C, A, B }) }
            };
            var workshops = new Simpiens.Simulation.Workshops.WorkshopService().Follow(map);
            workshops.RestoreFrom(save);
            var again = new WorkshopSave();
            workshops.CaptureTo(again);
            AssertSameBytes(SaveSerializer.Serialize(save), SaveSerializer.Serialize(again), "The stations restored from their save");
            Assert(workshops[0].Built && workshops[0].Progress == 240 && workshops[0].InputsTaken && workshops[0].CrewGroupId == 5 && workshops[1].HeldOutput == 1 && workshops[1].HeldGrade == 1 && workshops[6].Built && !workshops[7].Built,
                "A make in progress, a held make with its grade (Epic 10 Part 2, W4) and the yard's dummies (Epic PLACES plan 4, Y.1) come back.");
            Assert(workshops.Masterpieces.Count == 2 && workshops.Masterpieces.TryGet(1, out var shelved) && shelved.Place == Simpiens.Simulation.Workshops.MasterpiecePlace.Shelf && shelved.OwnerCount == 0
                && workshops.Masterpieces.TryGet(2, out var worn) && worn.Item == ItemType.RingCoat && worn.Maker == C && worn.OwnerCount == 5 && worn.FirstOwner == A && worn.LastOwner == B
                && worn.RecentAt(0) == C && worn.Kills == 4 && worn.NamedSlain == 1 && worn.SlainVictim == B && worn.SlainRank == 2 && worn.MadeAt == 9000u,
                "The masterpieces come back: one on the shelf, one with its maker, its owners, its kills and the named creature it slew (Epic 11, S8.1).");
            Assert(workshops.TryGetContract(C, out var contract) && contract.Wage == 6 && contract.StationIndex == 0 && contract.UnpaidVisits == 1 && contract.JoinTick == 120u
                && contract.Shifts == Simpiens.Simulation.Workshops.ShiftBlocks.DayShift && contract.OnBreak && contract.ShiftRunTicks == 1234
                && workshops.ArtisanAt(0) == C && workshops.CooldownUntil(A) == 4000u, "The artisan's contract, its shifts and its break, and the cooldown come back.");
            Assert(workshops.TryGetContract(B, out var server) && server.Employer == A && !server.ForPatron && workshops.TryGetContract(C, out var smith) && smith.ForPatron,
                "A business's server comes back with its employer, the patron's artisan with none (Epic PLACES plan 3, S.1).");

            workshops.RestoreFrom(null);
            Assert(workshops.Count == map.Stations.Count && !workshops[0].Built && !workshops[1].Built && workshops.Artisans.Count == 0 && workshops.Masterpieces.Count == 0,
                "A save without the block loads every station unbuilt, nobody hired, no masterpiece.");
            var swapped = new WorkshopSave { Stations = new[] { save.Stations[1], save.Stations[0] } };
            workshops.RestoreFrom(swapped);
            Assert(!workshops[0].Built && !workshops[1].Built, "A saved station whose kind isn't the map's is left unbuilt.");

            // A station's crew (W0.6): a patron-led Workshop group, anchored at its station, whose artisan also lives in a
            // settlement; its memberships come back in precedence order
            var groups = new GroupRegistry();
            var artisan = new EntityId(5u, 0u, 0u, 2u);
            byte home = groups.CreateGroup(GroupType.Settlement, A, Vec2.Zero, 80);
            byte crew = groups.CreateGroup(GroupType.Workshop, Simpiens.Simulation.WorldRegistry.PlayerEntityId, new Vec2(-5f, -21f), 90);
            groups.AddMember(home, artisan);
            groups.AddMember(crew, artisan, RoleRank.Follower, 75);
            var groupSave = new GroupSave();
            groups.CaptureTo(groupSave);
            var restored = new GroupRegistry();
            restored.RestoreFrom(SaveSerializer.Deserialize<GroupSave>(SaveSerializer.Serialize(groupSave)));
            Assert(restored.TryGetGroup(crew, out var crewGroup) && crewGroup.Type == GroupType.Workshop && crewGroup.IsPatronLed && crewGroup.AnchorPosition == new Vec2(-5f, -21f),
                "The crew comes back: a Workshop group, led by the patron, anchored at its station.");
            var memberships = restored.GetMemberships(artisan);
            Assert(memberships.Count == 2 && memberships.KindAt(0) == GroupType.Workshop && memberships.KindAt(1) == GroupType.Settlement
                && restored.TryGetMembership(artisan, crew, out var inCrew) && inCrew.Allegiance == 75, "The artisan's memberships come back, the workshop's before the settlement's (D6).");

            TestLog.Log("[PASS] The stations round-trip: a make in progress, a held make, an artisan's contract, a cooldown, a crew (Epic 10 Part 2, W0.5, W0.6, W1.2).");
        }

        private void ValidateGuildRoundTrips()
        {
            var guild = new Simpiens.Simulation.Guild.GuildService();
            var save = new GuildSave
            {
                GroupId = 3,
                Members = new[] { new Simpiens.Simulation.Guild.GuildContract(C, 7, 40u, 1, bunk: 3), new Simpiens.Simulation.Guild.GuildContract(A, 5, 20u) }, // C keeps the third bunk in the barracks (Epic 10 Part 2, W5.2)
                Cooldowns = new[] { new IdTickRecord { Id = A, Tick = 900u }, new IdTickRecord { Id = B, Tick = 3100u } },
                // An expedition at work (Epic 10 G5): its order, its stage and when it began, each member's node and part; held by
                // the guild's second party, its slot kept (Epic 10 Part 2, W5, D60)
                Parties = new[]
                {
                    new GuildPartySave
                    {
                        Slot = 2,
                        GroupId = 4,
                        Expedition = new Simpiens.Simulation.Guild.ExpeditionRecord
                        {
                            DispatchTick = 100u, StageTick = 160u, PartyGroupId = 4, TargetSectorId = 11, HaulItem = (ItemType)7, Goal = 4,
                            Rule = Simpiens.Simulation.Guild.RetreatRule.Bold, Stage = Simpiens.Simulation.Guild.ExpeditionStage.Work,
                            Draughts = 2 // each member's draughts (Epic 10 Part 2, W2)
                        },
                        Members = new[]
                        {
                            new Simpiens.Simulation.Guild.ExpeditionMember(C, 2) { NodeId = B },
                            new Simpiens.Simulation.Guild.ExpeditionMember(A, 0) { NodeId = B, Status = Simpiens.Simulation.Guild.ExpeditionMemberStatus.Downed }
                        }
                    }
                }
            };
            guild.RestoreFrom(save);
            var again = new GuildSave();
            guild.CaptureTo(again);
            AssertSameBytes(SaveSerializer.Serialize(save), SaveSerializer.Serialize(again), "The guild restored from its save");
            Assert(guild.GroupId == 3 && guild.Members[0].CrawlerId == C && guild.Members[1].Wage == 5 && guild.Members[0].UnpaidVisits == 1 && guild.Members[0].Bunk == 3 && !guild.Members[1].HasBunk, "Members come back in join order, with their wages, unpaid visits and bunks.");
            Assert(guild.CooldownUntil(B) == 3100u && guild.CooldownUntil(C) == 0u, "Cooldowns come back.");
            var party = guild.Parties[1];
            Assert(guild.HasExpedition && !guild.Parties[0].IsOut && party.GroupId == 4 && guild.PartyOf(C) == party && guild.PartyByGroup(4) == party,
                "The party comes back in its slot, with its group (Epic 10 Part 2, W5).");
            Assert(party.Expedition.Stage == Simpiens.Simulation.Guild.ExpeditionStage.Work && party.Expedition.StageTick == 160u && party.Expedition.Draughts == 2
                && party.Members.Count == 2 && party.Members[0].CarriedAtDispatch == 2 && party.Members[1].Status == Simpiens.Simulation.Guild.ExpeditionMemberStatus.Downed,
                "The expedition comes back mid-stage, its party in the order sent (Epic 10 G5).");
            guild.RestoreFrom(null);
            Assert(guild.GroupId == 0 && guild.Members.Count == 0 && !guild.HasExpedition && guild.Parties[1].Members.Count == 0 && guild.Parties[1].GroupId == 0, "A save made before the guild existed loads with none.");

            TestLog.Log("[PASS] The guild round-trips: its group, contracts in join order, cooldowns, a party in its slot with its expedition mid-stage (Epic 10 G4.6, G5.3; W5).");
        }

        // The lairs and their creatures (Epic 10 Part 3, K2.4): a save restored and captured again is the same bytes; every
        // field comes back; a save that doesn't fit the map is refused; a save without the block fills the lairs afresh
        private void ValidateCreaturesRoundTrip()
        {
            Assert(System.Runtime.CompilerServices.Unsafe.SizeOf<CreatureRecord>() == 112, "A creature's record is 112 bytes (its name and foe since Epic 11's S7.1, format 13), saved as raw memory.");
            Assert(System.Runtime.CompilerServices.Unsafe.SizeOf<LairSlotRecord>() == 24, "A lair's place is 24 bytes, saved as raw memory.");
            var map = Simpiens.Core.Session.Layouts.Floor1Layout.Definition;
            int warren = -1, hollow = -1;
            for (int i = 0; i < map.Lairs.Count; i++)
            {
                if (map.Lairs[i].Key == Simpiens.Core.Session.Layouts.Floor1Layout.RatWarren) warren = i;
                if (map.Lairs[i].Key == Simpiens.Core.Session.Layouts.Floor1Layout.BeetleHollow) hollow = i;
            }
            Assert(warren >= 0 && hollow >= 0, "Floor 1 has the warren and the hollow.");
            var rat = Simpiens.Simulation.Creatures.CreatureKind.BurrowRat;
            var beetle = Simpiens.Simulation.Creatures.CreatureKind.StoneBeetle;
            // A rat chasing mid-fight with its swing's timer, a hurt one resting, the slain Matriarch's place waiting for her return;
            // a beetle roaming toward its goal, named for the crawler it downed first, its rank risen and its foe kept (Epic 11,
            // S7.1, S7.3); the hollow charted
            var packs = new byte[map.Lairs.Count];
            packs[warren] = 3;
            packs[hollow] = 1;
            var save = new CreatureSave
            {
                IdCounter = 9,
                ChartedLairs = 1UL << hollow,
                Packs = packs,
                Slots = new[]
                {
                    new LairSlotRecord((byte)warren, 0, default, 2400u), // the Matriarch's place (K10.2a), waiting for her return
                    new LairSlotRecord((byte)warren, 1, A, 0u),
                    new LairSlotRecord((byte)warren, 2, B, 0u),
                    new LairSlotRecord((byte)hollow, 0, C, 0u),
                },
                Creatures = new[]
                {
                    Record(A, rat, warren, 1, new Vec2(19.5f, 14.25f), 20f, Simpiens.Simulation.Creatures.CreatureMode.Chase, target: new EntityId(9u, 9u, 9u, 9u), nextSwingAt: 1337, restUntil: 0, goal: new Vec2(19f, 14f)),
                    Record(B, rat, warren, 2, new Vec2(20.2f, 16.4f), 7.5f, Simpiens.Simulation.Creatures.CreatureMode.Rest, target: default, nextSwingAt: 900, restUntil: 1500, goal: new Vec2(20.2f, 16.4f)),
                    Named(Record(C, beetle, hollow, 0, new Vec2(-19f, 15f), 60f, Simpiens.Simulation.Creatures.CreatureMode.Roam, target: default, nextSwingAt: 0, restUntil: 400, goal: new Vec2(-18.5f, 14.5f)),
                        rank: 2, downed: 3, victim: new EntityId(7u, 7u, 7u, 7u), foe: new EntityId(8u, 8u, 8u, 8u)),
                },
            };
            Assert(Simpiens.Simulation.Creatures.CreatureService.Check(save, map) == null, "The save fits Floor 1.");
            var creatures = new Simpiens.Simulation.Creatures.CreatureService().Follow(map);
            creatures.Restore(null, save, 424242UL);
            AssertSameBytes(SaveSerializer.Serialize(save), SaveSerializer.Serialize(creatures.Capture()), "The creatures restored from their save");
            Assert(creatures.Creatures.Count == 3 && creatures.IdCounter == 9 && creatures.IsCharted(hollow) && !creatures.IsCharted(warren), "The creatures, the id counter and the charted lair come back.");
            Assert(creatures.TryGet(A, out var chaser) && chaser.Mode == Simpiens.Simulation.Creatures.CreatureMode.Chase && chaser.NextSwingAt == 1337 && chaser.Target == new EntityId(9u, 9u, 9u, 9u)
                && chaser.Position == new Vec2(19.5f, 14.25f) && chaser.Home == Simpiens.Simulation.Creatures.CreatureService.PlaceOf(map.Lairs[warren].Position, 1), "A chase mid-fight comes back with its swing's timer.");
            Assert(creatures.TryGet(B, out var resting) && resting.Health == 7.5f && resting.RestUntil == 1500, "A hurt rat's health and rest come back.");
            Assert(creatures.Lairs[warren].MemberIn(0) == default && creatures.Lairs[warren].ReturnAt(0) == 2400u && creatures.Lairs[warren].Alive == 2, "The slain Matriarch's place waits for her return.");
            Assert(creatures.TryGet(C, out var named) && named.IsNamed && named.Rank == 2 && named.Downed == 3 && named.Victim == new EntityId(7u, 7u, 7u, 7u) && named.Foe == new EntityId(8u, 8u, 8u, 8u)
                && !resting.IsNamed && resting.Victim == default, "A named beetle comes back with its victim, rank, downings and foe; an unnamed rat with none (Epic 11, S7.1).");

            // Refused, before anything changes: another map's lairs, a kind out of its lair, a place past a pack, ids out of order
            var shortPacks = new CreatureSave { Packs = new byte[] { 3 }, Slots = save.Slots, Creatures = save.Creatures };
            Assert(Simpiens.Simulation.Creatures.CreatureService.Check(shortPacks, map) != null, "A save with another number of lairs is refused.");
            var misplaced = new CreatureSave { Packs = packs, Slots = save.Slots, Creatures = new[] { Record(A, beetle, warren, 0, Vec2.Zero, 1f, default, default, 0, 0, Vec2.Zero) } };
            Assert(Simpiens.Simulation.Creatures.CreatureService.Check(misplaced, map) != null, "A beetle in the warren is refused.");
            var pastPack = new CreatureSave { Packs = packs, Slots = new[] { new LairSlotRecord((byte)hollow, 1, C, 0u) }, Creatures = System.Array.Empty<CreatureRecord>() };
            Assert(Simpiens.Simulation.Creatures.CreatureService.Check(pastPack, map) != null, "A place past a lair's pack is refused.");
            var unordered = new CreatureSave { Packs = packs, Slots = save.Slots, Creatures = new[] { save.Creatures[1], save.Creatures[0] } };
            Assert(Simpiens.Simulation.Creatures.CreatureService.Check(unordered, map) != null, "Creatures out of id order are refused.");
            var pastRank = new CreatureSave { Packs = packs, Slots = save.Slots, Creatures = new[] { Named(Record(C, beetle, hollow, 0, Vec2.Zero, 1f, default, default, 0, 0, Vec2.Zero), 4, 4, A, default) } };
            Assert(Simpiens.Simulation.Creatures.CreatureService.Check(pastRank, map) != null, "A rank past the titles' table is refused.");
            var nameless = new CreatureSave { Packs = packs, Slots = save.Slots, Creatures = new[] { Named(Record(C, beetle, hollow, 0, Vec2.Zero, 1f, default, default, 0, 0, Vec2.Zero), 1, 1, default, default) } };
            Assert(Simpiens.Simulation.Creatures.CreatureService.Check(nameless, map) != null, "A rank with nobody it was named for is refused.");
            var namedBoss = new CreatureSave { Packs = packs, Slots = save.Slots, Creatures = new[] { Named(Record(C, Simpiens.Simulation.Creatures.CreatureKind.Matriarch, warren, 0, Vec2.Zero, 1f, default, default, 0, 0, Vec2.Zero), 1, 1, A, default) } };
            Assert(Simpiens.Simulation.Creatures.CreatureService.Check(namedBoss, map) != null, "A named boss is refused: a boss has a name.");

            creatures.Restore(null, null, 424242UL);
            Assert(creatures.IdCounter > 0 && creatures.Creatures.Count >= 4 && creatures.ChartedMask == 0UL, "A save without the block fills the lairs afresh, nothing charted.");
        }

        // The items on the ground (Epic 10 Part 3, K4.1): a save restored and captured again is the same bytes; claims, fades,
        // gold and stacks come back; a save that doesn't add up is refused; a save without the block starts with none
        private static Simpiens.Simulation.Workshops.MasterpieceRecord Masterpiece(ushort id, ItemType item, Simpiens.Simulation.Workshops.MasterpiecePlace place, EntityId[] owners)
        {
            var record = new Simpiens.Simulation.Workshops.MasterpieceRecord
            {
                Id = id, Item = item, Station = Simpiens.Simulation.Items.StationKind.Forge, StationIndex = 0, Place = place, Adjective = 3, Noun = 1,
                MadeAt = 9000u, Maker = C, Kills = 4, NamedSlain = 1, SlainVictim = B, SlainRank = 2
            };
            for (int i = 0; i < owners.Length; i++) record.AddOwner(owners[i]);
            return record;
        }

        private void ValidatePilesRoundTrip()
        {
            Assert(System.Runtime.CompilerServices.Unsafe.SizeOf<PileRecord>() == 72, "A pile's record is 72 bytes (whose body since K5.4a), saved as raw memory.");
            var save = new PileSave
            {
                IdCounter = 3,
                Piles = new[]
                {
                    new PileRecord { Id = A, ClaimedFor = C, Position = new Vec2(-20f, 14f), FadesAt = 12000u, ClaimUntil = 2420u, Gold = 0, StackCount = 2 },
                    new PileRecord { Id = B, BodyOf = C, Position = new Vec2(3f, -4f), FadesAt = 9000u, Gold = 17, StackCount = 1 }, // a body (K5.4a)
                },
                Stacks = new[]
                {
                    new ItemInstance(ItemType.IronOre, 2, 0),
                    new ItemInstance(ItemType.MedicinalHerb, 1, 0),
                    new ItemInstance(ItemType.Cudgel, 1, 0, durability: 33).WithMasterpiece(1), // a masterpiece on the ground (Epic 11, S8.1)
                },
            };
            Assert(Simpiens.Simulation.Loot.PileService.Check(save) == null, "The save adds up.");
            var piles = new Simpiens.Simulation.Loot.PileService();
            piles.Restore(null, save, 424242UL);
            AssertSameBytes(SaveSerializer.Serialize(save), SaveSerializer.Serialize(piles.Capture()), "The piles restored from their save");
            Assert(piles.TryGet(A, out var claimed) && claimed.ClaimedFor == C && claimed.ClaimUntil == 2420u && claimed.Count == 2 && !claimed.MayTake(B, 2000u) && claimed.MayTake(B, 2420u),
                "A claimed pile comes back with its claim and its stacks.");
            Assert(piles.TryGet(B, out var purse) && purse.Gold == 17 && purse.StackAt(0).Durability == 33 && purse.StackAt(0).Masterpiece == 1 && purse.FadesAt == 9000u,
                "A pile's gold, its worn piece with its masterpiece's mark, and its fading come back.");
            Assert(purse.IsBody && purse.BodyOf == C && piles.TotalGold == 17u, "A body comes back as whose it was, its purse gold on the ground (K5.4).");
            Assert(Simpiens.Simulation.Loot.PileService.Check(new PileSave { Piles = save.Piles, Stacks = new ItemInstance[1] }) != null, "Stacks that don't add up are refused.");
            Assert(Simpiens.Simulation.Loot.PileService.Check(new PileSave { Piles = new[] { save.Piles[1], save.Piles[0] }, Stacks = save.Stacks }) != null, "Piles out of id order are refused.");
            piles.Restore(null, null, 424242UL);
            Assert(piles.Piles.Count == 0 && piles.IdCounter == 0, "A save without the block starts with no piles.");
        }

        private static CreatureRecord Record(EntityId id, Simpiens.Simulation.Creatures.CreatureKind kind, int lair, byte slot, Vec2 position, float health,
            Simpiens.Simulation.Creatures.CreatureMode mode, EntityId target, long nextSwingAt, long restUntil, Vec2 goal)
            => new CreatureRecord
            {
                Id = id, Kind = kind, Lair = (byte)lair, Slot = slot, Position = position, Health = health, Mode = mode, Target = target,
                NextSwingAt = nextSwingAt, RestUntil = restUntil, Goal = goal
            };

        private static CreatureRecord Named(CreatureRecord record, byte rank, byte downed, EntityId victim, EntityId foe)
        {
            record.Rank = rank;
            record.Downed = downed;
            record.Victim = victim;
            record.Foe = foe;
            return record;
        }

        private void ValidateChronicleRoundTrips()
        {
            var chronicle = new NarrativeChronicleService(globalCapacity: 8, sectorCapacity: 3);
            for (uint t = 1; t <= 13; t++)
            {
                chronicle.RecordEvent(new ChronicleEvent(ChronicleEventType.CampfireGossip, A, B, (int)(t % 3), t, ChronicleIntensity.Notable));
            }
            var fresh = new NarrativeChronicleService(globalCapacity: 8, sectorCapacity: 3);
            fresh.RecordEvent(new ChronicleEvent(ChronicleEventType.TantrumStarted, C, default, 7, 1u, ChronicleIntensity.Dramatic));

            var save = new ChronicleSave();
            chronicle.CaptureTo(save);
            var bytes = SaveSerializer.Serialize(save);
            fresh.RestoreFrom(SaveSerializer.Deserialize<ChronicleSave>(bytes));
            var again = new ChronicleSave();
            fresh.CaptureTo(again);

            AssertSameBytes(bytes, SaveSerializer.Serialize(again), "A chronicle restored from its save");
            var recent = new System.Collections.Generic.List<ChronicleEvent>();
            fresh.GetSectorEvents(7, recent);
            Assert(recent.Count == 0, "Sector 7's history from before the load is gone.");
            fresh.RecordEvent(new ChronicleEvent(ChronicleEventType.TradeTransaction, A, B, 1, 14u, ChronicleIntensity.Notable));
            fresh.GetAllRecentEvents(recent, 1);
            Assert(recent.Count == 1 && recent[0].EventId == 14UL, $"The event sequence continues after the load (id {(recent.Count > 0 ? recent[0].EventId : 0UL)}).");

            TestLog.Log("[PASS] Test 4: a chronicle restores its wrapped history, each sector's history and its sequence.");
        }

        private void ValidateSupplyAndFogRoundTrip()
        {
            var supply = new SupplyService();
            supply.RegisterDormant(C, 450u);
            supply.RegisterDormant(A, 120u);
            var fresh = new SupplyService();
            fresh.RegisterDormant(B, 10u);

            var save = new SupplySave();
            supply.CaptureTo(save);
            var bytes = SaveSerializer.Serialize(save);
            fresh.RestoreFrom(SaveSerializer.Deserialize<SupplySave>(bytes));
            var again = new SupplySave();
            fresh.CaptureTo(again);
            AssertSameBytes(bytes, SaveSerializer.Serialize(again), "A supply service restored from its save");
            Assert(fresh.DormantCount == 2, "The restored queue holds the saved nodes only.");

            var sectors = new SectorRegistry();
            sectors.SetExplored(3, true);
            sectors.SetExplored(200, true);
            var explored = SaveSerializer.Deserialize<bool[]>(SaveSerializer.Serialize(sectors.CaptureExplored()));
            var restored = new SectorRegistry();
            restored.SetExplored(9, true);
            restored.RestoreExplored(explored);
            Assert(restored.IsExplored(3) && restored.IsExplored(200) && !restored.IsExplored(9), "The fog came back, and what the fresh registry charted is gone.");

            TestLog.Log("[PASS] Test 5: the regrowth queue, the supply counters and the fog restore.");
        }

        private void ValidateCrawlerRecordRoundTripsWithoutWork()
        {
            var state = new AgentState(A)
            {
                Position = new Vec2(-6.5f, 11.25f),
                Needs = new AgentNeeds(77f, 21f, 64f),
                Frustration = 44f,
                Personality = new AgentPersonality(-0.3f, 0.6f, 0.2f, -0.9f, 0.1f),
                ScoutReportBountyId = 2,
                ScoutReportTick = 312u,
                IsExhaustionCollapsed = true,
                DepartsAtTick = 2750u,
                Look = Simpiens.Simulation.People.CrawlerLook.Generate(11, A),
                Skills = Simpiens.Simulation.Skills.SkillSet.Generate(11, A, new AgentPersonality(-0.3f, 0.6f, 0.2f, -0.9f, 0.1f))
            };
            state.Practise(Simpiens.Simulation.Skills.Skill.Mining, 137, out _); // mid-level experience comes back too
            var traits = default(Simpiens.Simulation.Skills.CrawlerTraits); // Epic 11, S0.4: who it has become comes back whole
            traits.SetPassion(Simpiens.Simulation.Skills.Skill.Smithing, Simpiens.Simulation.Skills.Passion.Burning);
            traits.RecordTeacher(Simpiens.Simulation.Skills.Skill.Mining, B);
            state.Traits = traits;
            var life = default(Simpiens.Simulation.Life.CrawlerLife); // Epic LIFE-1, L0.8: who it is living as comes back whole
            life.SetThought(0, new Simpiens.Simulation.Life.ThoughtSlot { Thought = 5, Stacks = 1, Subject = 2, BegunAt = 90u });
            life.SetThought(15, new Simpiens.Simulation.Life.ThoughtSlot { Thought = 9, Stacks = 3, BegunAt = 410u });
            life.SetSubject(2, B);
            life.SetChronotype(Simpiens.Simulation.Life.Chronotype.Lark); // plan 3's R.1, D28
            life.Weary(12.25f); // plan 3's R.5, D33
            life.RecordWindfall(77u);
            state.Life = life;
            state.Activity.RecordSalvageHarvest(80u);
            state.Activity.RecordSalvageSale(95u);
            var record = state.CaptureRecord();
            var back = SaveSerializer.Deserialize<CrawlerRecord>(SaveSerializer.Serialize(record));

            var fresh = new AgentState(A);
            fresh.ActivePlan.Clear();
            fresh.ActiveGoal = new Simpiens.Cognition.Planning.Goals.RestGoal();
            fresh.CurrentIntent = new IdleIntent(A);
            fresh.HasActiveIntent = true;
            fresh.IsEvaluating = true;
            fresh.VisualState = Simpiens.Entities.AgentVisualState.Walking;
            fresh.RestoreRecord(back);

            AssertSameBytes(SaveSerializer.Serialize(record), SaveSerializer.Serialize(fresh.CaptureRecord()), "A crawler record restored and captured again");
            Assert(fresh.ActiveGoal == null && fresh.CurrentIntent == null && !fresh.HasActiveIntent && !fresh.IsEvaluating, "A loaded crawler has no work in progress.");
            Assert(fresh.VisualState == Simpiens.Entities.AgentVisualState.Resting, "A collapsed crawler still looks collapsed; otherwise its look starts idle.");
            Assert(fresh.Activity.Cycles == 1 && fresh.Activity.FirstCycleTick == 95, "The activity tally came back.");
            Assert(fresh.IsDrifter && fresh.DepartsAtTick == 2750u, "A drifter is still a drifter, leaving at the same tick.");
            Assert(fresh.Look == state.Look && fresh.Look.IsComplete, "The look came back (Epic UI-Beta B1).");
            Assert(fresh.Skills == state.Skills && fresh.Skills.Experience(Simpiens.Simulation.Skills.Skill.Mining) == state.Skills.Experience(Simpiens.Simulation.Skills.Skill.Mining)
                && fresh.Skills != default, "The skills came back, experience and all (Epic 10 Part 3, K9.1).");
            Assert(fresh.Traits == state.Traits && fresh.Traits.PassionFor(Simpiens.Simulation.Skills.Skill.Smithing) == Simpiens.Simulation.Skills.Passion.Burning
                && fresh.Traits.TeacherOf(Simpiens.Simulation.Skills.Skill.Mining) == B, "The traits record came back whole: a passion and a teacher (Epic 11, S0.4).");
            Assert(fresh.Life == state.Life && fresh.Life.ThoughtAt(15).Stacks == 3 && fresh.Life.SubjectAt(2) == B && fresh.Life.ThoughtAt(0).Subject == 2,
                "The life record came back whole: its thoughts and the crawlers they name (Epic LIFE-1, L0.8).");

            bool refused = false;
            try
            {
                new AgentState(B).RestoreRecord(back);
            }
            catch (ArgumentException)
            {
                refused = true;
            }
            Assert(refused, "A record is refused by a crawler with another id.");

            TestLog.Log("[PASS] Test 6: a crawler record restores every saved field and starts without work in progress.");
        }

        private void ValidateClockAndIdsResume()
        {
            var clock = new SimulationClock();
            clock.AdvanceTicks(5);
            clock.ResumeAt(3000);
            Assert(clock.CurrentTick == 3000, "The clock resumes at the saved tick.");
            clock.AdvanceTicks(1);
            Assert(clock.CurrentTick == 3001, "The clock keeps counting from there.");

            var settings = new SimulationSettings(424242UL);
            var original = new EntityIdAllocator(settings);
            for (int i = 0; i < 17; i++) original.Next();
            long counter = original.Counter;
            var resumed = new EntityIdAllocator(settings);
            resumed.Next();
            resumed.ResumeAt(counter);
            Assert(counter == 17, $"The counter counts the ids handed out ({counter}).");
            Assert(resumed.Next() == original.Next() && resumed.Next() == original.Next(), "A resumed id sequence continues the saved one.");

            TestLog.Log("[PASS] Test 7: the clock and the id sequence resume where the save left them.");
        }

        /// <summary>
        /// ROADMAP §1A.2 #19: the next generated bounty id isn't saved; a load derives it from the saved bounties, finished
        /// ones included. A bounty posted after the load gets the id the uninterrupted session gives its next one.
        /// </summary>
        private void ValidateBountyIdsResume()
        {
            var stallId = new EntityId(1, 2, 3, 4);
            SimulationManager Board(PlayerInterventionService intervention)
            {
                var sim = new SimulationManager(new WorldRegistry(), new SpatialHashGrid(), interventionService: intervention);
                sim.RegisterTradeStall(TestStalls.Stall(stallId, Vec2.Zero, treasuryGold: 1000));
                return sim;
            }
            void Post(PlayerInterventionService intervention, SimulationManager sim)
            {
                intervention.QueueInfluence(InfluenceEvent.CreatePostBounty("Player",
                    new PostBountyCommand(0, BountyType.GatherResource, 0, ItemType.IronOre, 1, 10, 100, default, stallId)));
                sim.Tick();
            }

            // The uninterrupted session: explicit ids 1 and 3, a generated 4 that is then cancelled (finished bounties stay)
            var playing = new PlayerInterventionService();
            var original = Board(playing);
            Assert(original.TryRegisterBounty(new BountyContract(1, BountyType.GatherResource, 0, ItemType.IronOre, 1, 10, 0, 100, creatorStallId: stallId)), "Bounty 1 registered.");
            Assert(original.TryRegisterBounty(new BountyContract(3, BountyType.GatherResource, 0, ItemType.IronOre, 1, 10, 0, 100, creatorStallId: stallId)), "Bounty 3 registered.");
            Post(playing, original);
            playing.QueueInfluence(InfluenceEvent.CreateCancelBounty("Player", 4));
            original.Tick();
            Assert(original.TryGetBounty(4, out var cancelled) && cancelled.Status == BountyStatus.Cancelled, "Bounty 4 posted, then cancelled.");

            var save = new SessionSave();
            original.CaptureTo(save);
            byte[] bytes = SaveSerializer.Serialize(save);

            var loading = new PlayerInterventionService();
            var loaded = Board(loading);
            loaded.RestoreFrom(SaveSerializer.Deserialize<SessionSave>(bytes));

            Post(playing, original);
            Post(loading, loaded);
            Assert(original.TryGetBounty(5, out _), "The uninterrupted session's next bounty is 5.");
            Assert(loaded.TryGetBounty(5, out var resumed) && resumed.Status == BountyStatus.Open, "The loaded session's next bounty is 5 as well.");

            TestLog.Log("[PASS] Test 8: bounty ids resume after a load where the save left them.");
        }

        private static void AssertSameBytes(byte[] a, byte[] b, string what)
        {
            Assert(a.Length == b.Length, $"{what}: {a.Length} vs {b.Length} bytes.");
            for (int i = 0; i < a.Length; i++)
            {
                Assert(a[i] == b[i], $"{what}: the bytes differ at offset {i}.");
            }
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
