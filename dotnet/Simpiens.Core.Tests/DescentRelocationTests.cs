using System;
using System.Collections.Generic;
using System.Linq;
using Simpiens.Cognition;
using Simpiens.Cognition.Social;
using Simpiens.Core.Session;
using Simpiens.Core.Session.Layouts;
using Simpiens.Hosting;
using Simpiens.Intervention;
using Simpiens.Narrative;
using Simpiens.Simulation;
using Simpiens.Simulation.Creatures;
using Simpiens.Simulation.Descent;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Items;
using Simpiens.Simulation.Life;
using Simpiens.Simulation.Persistence;
using Simpiens.Simulation.Places;
using Simpiens.Simulation.Skills;
using Simpiens.Simulation.Workshops;
using Simpiens.Simulation.World;
using Simpiens.Testing.Environment;
using Xunit;

namespace Simpiens.Core.Tests
{
    [CollectionDefinition("FloorCatalog", DisableParallelization = true)]
    public sealed class FloorCatalogCollection { }

    /// <summary>
    /// Epic 12 Plan 1 (D1.5): FloorCatalog, deterministic Story Director follower selection, 50% salvage refund,
    /// gate-gated relocation via typed DescendToNextFloor command, strict double-entry ledger conservation across
    /// Floor 1 -&gt; Floor 2 descent, and format-20 Floor 2 save/load determinism.
    /// </summary>
    [Collection("FloorCatalog")]
    public class DescentRelocationTests
    {
        private static FloorDefinition MakeTestFloor2(float storyFollowerShare = FloorCatalog.DefaultStoryFollowerShare)
        {
            var map = Floor1Layout.BuildWith(b =>
                b.Poi("test.floor2.spawn", PoiKind.SpawnPoint, new Vec2(-2f, 2f)));
            return new FloorDefinition(
                index: 2,
                id: FloorCatalog.Floor2Id,
                displayName: "Floor 2: Test Deep Floor",
                map: map,
                economy: EconomyTuning.Default,
                stallKey: Floor1Layout.Stall,
                frontierSectorId: Floor1Layout.DeepSeamSectorId,
                targetResidentCount: 16,
                minNewArrivals: 4,
                residentSkillBonus: 2,
                nextFloorId: null,
                isFinalFloor: true,
                storyFollowerShare: storyFollowerShare);
        }

        private static LocalSimulation Outpost(ulong seed = SimulationSettings.DefaultSeed)
        {
            var sim = LocalSimulation.Create(seed);
            sim.Respawn(OutpostSession.SessionId);
            sim.Step(20);
            return sim;
        }

        private static IPlayerInterventionService Commands(LocalSimulation sim)
            => (IPlayerInterventionService)sim.Services.GetService(typeof(IPlayerInterventionService));

        private static int FindStation(LocalSimulation sim, StationKind kind, bool nonBusiness = true)
        {
            var map = sim.Host.ActiveMap;
            var workshops = sim.Simulation.Workshops;
            for (int i = 0; i < map.Stations.Count; i++)
            {
                if (map.Stations[i].Kind != kind) continue;
                if (nonBusiness && workshops.IsBusinessStation(i)) continue;
                return i;
            }
            return -1;
        }

        private static int FindDecorSlot(MapDefinition map, string key)
        {
            for (int i = 0; i < map.DecorSlots.Count; i++)
            {
                if (map.DecorSlots[i].Key == key) return i;
            }
            return -1;
        }

        private static void BreachFloor1Gate(LocalSimulation sim)
        {
            var service = sim.Simulation.Creatures;
            var web = service.Lairs.First(l => l.Definition.Key == Floor1Layout.SpinnerWeb);
            for (int slot = 0; slot < web.Pack; slot++)
            {
                if (web.MemberIn(slot) != default)
                    Assert.True(service.Slay((ICreatureWorld)sim.Simulation, web.MemberIn(slot), (uint)sim.Clock.CurrentTick));
            }
            var gate = service.Lairs.First(l => l.Definition.GuardsGate);
            Assert.True(service.TryGet(gate.MemberIn(0), out var keeper) && keeper.Kind == CreatureKind.Gatekeeper);
            keeper.Health = 1f;
            var hero = sim.Host.CrawlerStates.First(c => !c.IsDrifter);
            var heroEntity = sim.Registry.GetEntity(hero.AgentId);
            for (int t = 0; t < 200 && (sim.Simulation.WorldFlags & WorldFlags.GateBreached) == 0; t++)
            {
                hero.Position = keeper.Position + new Vec2(1.3f, 0f);
                hero.NextSwingAt = 0;
                service.AskSwing(heroEntity, keeper.Id);
                sim.Step(1);
            }
            Assert.True((sim.Simulation.WorldFlags & WorldFlags.GateBreached) != 0, "Gate must be breached.");
        }

        private static void AssertLedgerConserved(LocalSimulation sim, string context)
        {
            uint stallGold = sim.Simulation.ActiveStalls.Count > 0 ? sim.Simulation.ActiveStalls[0].TreasuryGold : 0u;
            uint agentGold = 0u;
            for (int i = 0; i < sim.Host.CrawlerStates.Count; i++)
            {
                var st = sim.Host.CrawlerStates[i];
                if (st != null && st.Inventory != null && st.Inventory.Gold > 0)
                    agentGold += (uint)st.Inventory.Gold;
            }
            uint tillGold = sim.Simulation.Businesses?.TotalTill ?? 0u;
            bool ok = sim.Simulation.EconomyLedger.ValidateConservation(stallGold, agentGold, tillGold, out int discrepancy);
            Assert.True(ok, $"{context}: ledger conservation violated by {discrepancy}g (stall={stallGold}, agents={agentGold}, tills={tillGold}, escrow={sim.Simulation.EconomyLedger.TotalEscrowGold}, ground={sim.Simulation.EconomyLedger.TotalGroundGold}, faucets={sim.Simulation.EconomyLedger.TotalFaucetedGold}, sinks={sim.Simulation.EconomyLedger.TotalSinkedGold})");
        }

        private static void TrustPatron(AgentState state, uint tick)
        {
            state.Memory.RecordInteraction(WorldRegistry.PlayerEntityId, 100, 100, 0, 0, tick);
        }

        private static ushort GuildWage(LocalSimulation sim, AgentState state)
            => Simpiens.Simulation.Guild.GuildRules.AskingWage(state, sim.Simulation.Economy.Guild);

        private static ushort ArtisanWage(LocalSimulation sim, AgentState state)
            => WorkshopRules.AskingWage(state, sim.Simulation.Economy.Workshops, sim.Simulation.Economy.Guild);

        private static void EnsureStallTreasury(LocalSimulation sim, uint minGold)
        {
            var mgr = (SimulationManager)sim.Simulation;
            var stall = mgr.ActiveStalls[0];
            if (stall.TreasuryGold >= minGold) return;
            uint added = minGold - stall.TreasuryGold;
            mgr.EconomyLedger.RecordFaucet(added, "TestGrant");
            mgr.UpdateStall(stall.WithTreasury(minGold));
        }

        [Fact]
        public void FloorCatalogRegistersFloor1AndValidatesFloorDefinitions()
        {
            Assert.Equal(FloorCatalog.Floor1Id, FloorCatalog.First.Id);
            Assert.Equal(1, FloorCatalog.First.Index);
            Assert.True(FloorCatalog.TryGet(FloorCatalog.Floor1Id, out var f1));
            Assert.Same(Floor1Layout.Definition, f1.Map);
            Assert.True(FloorCatalog.TryGetByIndex(1, out var f1ByIdx));
            Assert.Same(f1, f1ByIdx);
            Assert.False(FloorCatalog.TryGetNext(FloorCatalog.Floor1Id, out _));

            var testFloor2 = MakeTestFloor2();
            Assert.NotEqual(SaveFingerprint.Of(f1.Map), SaveFingerprint.Of(testFloor2.Map));

            using (FloorCatalog.ExtendForTest(testFloor2))
            {
                Assert.True(FloorCatalog.TryGet(FloorCatalog.Floor2Id, out var found));
                Assert.Same(testFloor2, found);
                Assert.True(FloorCatalog.TryGetByIndex(2, out var foundByIdx));
                Assert.Same(testFloor2, foundByIdx);
                Assert.True(FloorCatalog.TryGetNext(FloorCatalog.Floor1Id, out var next));
                Assert.Same(testFloor2, next);
                Assert.False(FloorCatalog.TryGetNext(FloorCatalog.Floor2Id, out _));
            }

            Assert.False(FloorCatalog.TryGet(FloorCatalog.Floor2Id, out _));
            Assert.False(FloorCatalog.TryGetNext(FloorCatalog.Floor1Id, out _));
        }

        [Fact]
        public void DescentFollowerSelectorPicksGuildArtisansPartnersAndConfigurableStoryFollowersDeterministically()
        {
            var testFloor2 = MakeTestFloor2();
            using var _ = FloorCatalog.ExtendForTest(testFloor2);
            using var sim = Outpost();
            EnsureStallTreasury(sim, 2000u);

            var commands = Commands(sim);
            int forge = FindStation(sim, StationKind.Forge);
            Assert.True(forge >= 0, "Floor 1 must have a non-business forge.");

            var candidates = sim.Host.CrawlerStates
                .Where(c => !c.IsDrifter && !c.HasLeft && sim.Simulation.Businesses.IndexOfOwner(c.AgentId) < 0)
                .ToList();
            Assert.True(candidates.Count >= 6);

            var guildMember = candidates[0];
            var artisan = candidates.Skip(1).First(c => c.Personality.RiskTolerancePercent < sim.Simulation.Economy.Workshops.MaxRiskTolerancePercent);
            var partner = candidates.First(c => c != guildMember && c != artisan);
            var highStory = candidates.First(c => c != guildMember && c != artisan && c != partner);
            TrustPatron(guildMember, (uint)sim.Clock.CurrentTick);
            TrustPatron(artisan, (uint)sim.Clock.CurrentTick);

            commands.QueueInfluence(InfluenceEvent.CreateRecruit("Test", guildMember.AgentId, GuildWage(sim, guildMember)));
            commands.QueueInfluence(InfluenceEvent.CreateBuildStation("Test", (byte)forge));
            sim.Step(2);
            commands.QueueInfluence(InfluenceEvent.CreateHireArtisan("Test", artisan.AgentId, (byte)forge, ArtisanWage(sim, artisan)));
            sim.Step(2);

            Assert.True(sim.Simulation.Guild.IsMember(guildMember.AgentId));
            Assert.True(sim.Simulation.Workshops.TryGetContract(artisan.AgentId, out var contract) && contract.ForPatron);

            // Make partner linked via Life.SetPartner (and confirm Pass 2 picks them even without AffinityMap)
            var partnerLife = partner.Life;
            partnerLife.SetPartner(guildMember.AgentId, (uint)sim.Clock.CurrentTick);
            partner.Life = partnerLife;

            // Boost highStory's story score (epithet, scar, rival bond to guildMember)
            var traits = highStory.Traits;
            traits.SetEpithet(Epithet.KindSlayer, 1, default);
            highStory.Traits = traits;
            highStory.Memory.RecordInteraction(guildMember.AgentId, -80, -40, 0, 0, (uint)sim.Clock.CurrentTick);

            var plan1 = DescentFollowerSelector.BuildPlan(sim.Host, testFloor2, 0.15f);
            var plan2 = DescentFollowerSelector.BuildPlan(sim.Host, testFloor2, 0.15f);

            // Deterministic ordering and roles
            Assert.Equal(plan1.Descending.Select(c => (c.CrawlerId, c.Role, c.StoryScore, c.Reason)),
                         plan2.Descending.Select(c => (c.CrawlerId, c.Role, c.StoryScore, c.Reason)));
            Assert.Equal(plan1.Staying.Select(c => c.CrawlerId),
                         plan2.Staying.Select(c => c.CrawlerId));

            Assert.Contains(plan1.Descending, c => c.CrawlerId == guildMember.AgentId && c.Role == DescentRole.GuildMember);
            Assert.Contains(plan1.Descending, c => c.CrawlerId == artisan.AgentId && c.Role == DescentRole.HiredArtisan);
            Assert.Contains(plan1.Descending, c => c.CrawlerId == partner.AgentId && c.Role == DescentRole.Partner);
            Assert.All(plan1.Descending, c => Assert.False(string.IsNullOrWhiteSpace(c.Reason)));
            Assert.All(plan1.Descending, c => Assert.All(c.Reason, ch => Assert.True(ch < 128, $"Non-ASCII reason: {c.Reason}")));

            // Configurable story share (0%, 15%, 50%)
            var planZero = DescentFollowerSelector.BuildPlan(sim.Host, testFloor2, 0f);
            var planHalf = DescentFollowerSelector.BuildPlan(sim.Host, testFloor2, 0.5f);
            Assert.DoesNotContain(planZero.Descending, c => c.Role == DescentRole.StoryFollower);
            int remaining = planZero.Staying.Count;
            Assert.Equal(Math.Clamp((int)MathF.Round(remaining * 0.15f, MidpointRounding.AwayFromZero), 1, remaining),
                plan1.Descending.Count(c => c.Role == DescentRole.StoryFollower));
            Assert.Equal(Math.Clamp((int)MathF.Round(remaining * 0.5f, MidpointRounding.AwayFromZero), 1, remaining),
                planHalf.Descending.Count(c => c.Role == DescentRole.StoryFollower));
            Assert.Contains(plan1.Descending, c => c.CrawlerId == highStory.AgentId && c.Role == DescentRole.StoryFollower);
        }

        [Fact]
        public void DescentSalvageRefundCountsHalfOfPlayerBuiltStationsAndPlayerPlacedDecorOnly()
        {
            using var sim = Outpost();
            EnsureStallTreasury(sim, 2000u);

            var mgr = (SimulationManager)sim.Simulation;
            var map = sim.Host.ActiveMap;
            var commands = Commands(sim);

            // Before player builds or places anything, refund must be 0 (ignoring tavern business station & map-default decor)
            Assert.Equal(0u, DescentFollowerSelector.ComputeSalvageRefund(mgr, map));

            int forge = FindStation(sim, StationKind.Forge);
            int westSlot = FindDecorSlot(map, "tavern.decor.west");
            Assert.True(forge >= 0 && westSlot >= 0);

            commands.QueueInfluence(InfluenceEvent.CreateBuildStation("Test", (byte)forge));
            commands.QueueInfluence(InfluenceEvent.CreatePlaceDecor("Test", (byte)westSlot, DecorKind.Banner));
            sim.Step(3);

            var economy = sim.Simulation.Economy;
            uint expected = economy.Workshops.CostOf(StationKind.Forge) / 2u
                          + economy.Decor.PriceOf(DecorKind.Banner) / 2u;
            Assert.Equal(expected, DescentFollowerSelector.ComputeSalvageRefund(mgr, map));
        }

        [Fact]
        public void DescentRefusedBeforeGateBreachAndSucceedsAfterViaTypedCommand()
        {
            var testFloor2 = MakeTestFloor2();
            using var floorScope = FloorCatalog.ExtendForTest(testFloor2);
            using var sim = Outpost();
            var commands = Commands(sim);

            // Before gate breach: CanDescend false and typed command safely rejected
            Assert.False(sim.Host.CanDescend(out _, out string refusal));
            Assert.False(string.IsNullOrWhiteSpace(refusal));
            commands.QueueInfluence(InfluenceEvent.CreateDescend("Test"));
            sim.Step(2);
            Assert.Equal(1, sim.Host.CurrentFloorIndex);
            Assert.Equal(FloorCatalog.Floor1Id, sim.Host.CurrentFloorId);

            // After gate breach: CanDescend true and typed command relocates to Floor 2
            BreachFloor1Gate(sim);
            Assert.True(sim.Host.CanDescend(out var nextFloor, out string okRefusal), okRefusal);
            Assert.Same(testFloor2, nextFloor);

            commands.QueueInfluence(InfluenceEvent.CreateDescend("Test"));
            sim.Step(1);
            Assert.Equal(2, sim.Host.CurrentFloorIndex);
            Assert.Equal(FloorCatalog.Floor2Id, sim.Host.CurrentFloorId);
            Assert.Equal(WorldFlags.None, sim.Simulation.WorldFlags);
        }

        [Fact]
        public void LiveDescentToTestFloor2PreservesRosterStockBondsMasterpiecesDepartedAndLedgerConservation()
        {
            var testFloor2 = MakeTestFloor2();
            using var _ = FloorCatalog.ExtendForTest(testFloor2);
            using var sim = Outpost();
            EnsureStallTreasury(sim, 3000u);

            var commands = Commands(sim);
            var map = sim.Host.ActiveMap;
            int forge = FindStation(sim, StationKind.Forge);
            int westSlot = FindDecorSlot(map, "tavern.decor.west");
            Assert.True(forge >= 0 && westSlot >= 0);

            var candidates = sim.Host.CrawlerStates
                .Where(c => !c.IsDrifter && !c.HasLeft && sim.Simulation.Businesses.IndexOfOwner(c.AgentId) < 0)
                .ToList();
            var guildA = candidates[0];
            var guildB = candidates[1];
            var artisan = candidates.Skip(2).First(c => c.Personality.RiskTolerancePercent < sim.Simulation.Economy.Workshops.MaxRiskTolerancePercent);
            var partner = candidates.First(c => c != guildA && c != guildB && c != artisan);
            var departedVictim = candidates.First(c => c != guildA && c != guildB && c != artisan && c != partner);
            TrustPatron(guildA, (uint)sim.Clock.CurrentTick);
            TrustPatron(guildB, (uint)sim.Clock.CurrentTick);
            TrustPatron(artisan, (uint)sim.Clock.CurrentTick);

            // Recruit 2 guild members, form Party 1, hire an artisan, link partner, build station, place decor, post open bounty
            commands.QueueInfluence(InfluenceEvent.CreateRecruit("Test", guildA.AgentId, GuildWage(sim, guildA)));
            commands.QueueInfluence(InfluenceEvent.CreateRecruit("Test", guildB.AgentId, GuildWage(sim, guildB)));
            commands.QueueInfluence(InfluenceEvent.CreateBuildStation("Test", (byte)forge));
            commands.QueueInfluence(InfluenceEvent.CreatePlaceDecor("Test", (byte)westSlot, DecorKind.Trophy));
            sim.Step(2);

            Span<EntityId> partyMembers = stackalloc EntityId[] { guildA.AgentId, guildB.AgentId };
            commands.QueueInfluence(InfluenceEvent.CreateFormParty("Test", new FormPartyCommand(1, partyMembers)));
            commands.QueueInfluence(InfluenceEvent.CreateHireArtisan("Test", artisan.AgentId, (byte)forge, ArtisanWage(sim, artisan)));
            commands.QueueInfluence(InfluenceEvent.CreatePostBounty("Test",
                new PostBountyCommand(0, BountyType.ScoutSector, Floor1Layout.SumpSectorId, ItemType.None, 1, 75, 1000u)));
            sim.Step(2);

            // Partner bond + petition (petition must be cleared on descent)
            var partnerLife = partner.Life;
            partnerLife.SetPartner(guildA.AgentId, (uint)sim.Clock.CurrentTick);
            partnerLife.OpenPetition(PetitionKind.HireAtStation, (uint)(forge + 1), (uint)sim.Clock.CurrentTick);
            partner.Life = partnerLife;

            // Give guildA a non-empty affinity with guildB and record a masterpiece
            guildA.Memory.RecordInteraction(guildB.AgentId, 60, 40, 0, 0, (uint)sim.Clock.CurrentTick);
            ushort mpId = sim.Simulation.Workshops.Masterpieces.Add(new MasterpieceRecord
            {
                Item = ItemType.IronBlade,
                Station = StationKind.Forge,
                StationIndex = (byte)forge,
                Place = MasterpiecePlace.Shelf,
                Form = MasterpieceForm.Plain,
                Maker = artisan.AgentId,
                MadeAt = (uint)sim.Clock.CurrentTick,
            });
            Assert.True(mpId > 0);
            sim.Simulation.RunStats.RecordMasterpieceCrafted();

            // Record one departed crawler so we verify DepartedRoll carries across floors
            var departedName = departedVictim.GivenName;
            var departedId = departedVictim.AgentId;
            var victimEntity = sim.Registry.GetEntity(departedId);
            sim.Simulation.Die(victimEntity, DeathCause.Hazard);
            sim.Step(2);

            // Add a small known loan balance and remember stall stock
            var stallBefore = sim.Simulation.ActiveStalls[0];
            commands.QueueInfluence(InfluenceEvent.CreateRequestLoan("Test", stallBefore.StallEntityId));
            sim.Step(1);
            BreachFloor1Gate(sim);

            long tickBefore = sim.Clock.CurrentTick;
            var prePlan = DescentFollowerSelector.BuildPlan(sim.Host, testFloor2, 0.15f);
            uint preTreasury = sim.Simulation.ActiveStalls[0].TreasuryGold;
            uint preEscrow = sim.Simulation.EconomyLedger.TotalEscrowGold;
            uint preLoan = sim.Simulation.CaravanLoanBalance;
            int preStock = prePlan.CarriedStockUnits;
            int preDepartedCount = sim.Host.Departed.Count;
            long preEntityCounter = sim.Host.Capture().Header.EntityIdCounter;
            var descendingIds = prePlan.Descending.Select(c => c.CrawlerId).ToHashSet();

            Assert.Contains(guildA.AgentId, descendingIds);
            Assert.Contains(guildB.AgentId, descendingIds);
            Assert.Contains(artisan.AgentId, descendingIds);
            Assert.Contains(partner.AgentId, descendingIds);
            Assert.True(preEscrow > 0u, "Open bounty escrow should be refunded on descent.");
            Assert.True(prePlan.SalvageRefundGold > 0u, "Player-built station & decor should produce 50% salvage refund.");

            // Execute descent via typed command
            commands.QueueInfluence(InfluenceEvent.CreateDescend("Test", 0.15f));
            sim.Step(1);

            Assert.Equal(2, sim.Host.CurrentFloorIndex);
            Assert.Equal(FloorCatalog.Floor2Id, sim.Host.CurrentFloorId);
            Assert.Equal(WorldFlags.None, sim.Simulation.WorldFlags);
            Assert.Equal(tickBefore + 1, sim.Clock.CurrentTick);
            Assert.True(sim.Host.MapBaseEntityIdCounter >= preEntityCounter, "EntityId allocator must stay monotonic across floors.");

            // Treasury = preTreasury + refunded bounty escrows + 50% salvage refund
            var stallAfter = sim.Simulation.ActiveStalls[0];
            Assert.Equal(preTreasury + preEscrow + prePlan.SalvageRefundGold, stallAfter.TreasuryGold);
            Assert.Equal(0u, sim.Simulation.EconomyLedger.TotalEscrowGold);
            Assert.Equal(preLoan, sim.Simulation.CaravanLoanBalance);

            int postStock = 0;
            for (int g = 0; g < TradeStallData.GoodsCapacity; g++)
            {
                var good = stallAfter.GoodAt(g);
                if (good.Item != ItemType.None) postStock += good.Stock;
            }
            Assert.Equal(preStock, postStock);

            // Conservation holds immediately after descent
            AssertLedgerConserved(sim, "Immediately after descent");

            // Guild, party, masterpieces, departed roll, RunStats, and chronicle preserved
            Assert.True(sim.Simulation.Guild.IsMember(guildA.AgentId));
            Assert.True(sim.Simulation.Guild.IsMember(guildB.AgentId));
            Assert.Equal(1, sim.Simulation.Guild.Parties[0].Roster.Count > 0 ? 1 : 0);
            Assert.Equal(2, sim.Simulation.Guild.Parties[0].Roster.Count);
            Assert.True(sim.Simulation.Workshops.Masterpieces.TryGet(mpId, out var mpAfter));
            Assert.Equal(ItemType.IronBlade, mpAfter.Item);
            Assert.True(sim.Host.Departed.Count >= preDepartedCount && preDepartedCount > 0);
            Assert.Contains(sim.Host.Departed, d => d.Id == departedId && d.GivenName == departedName);
            Assert.Equal(1, sim.Simulation.RunStats.FloorsCleared);
            Assert.Equal(1, sim.Simulation.RunStats.MasterpiecesCrafted);
            Assert.Equal(prePlan.SalvageRefundGold, sim.Simulation.RunStats.TotalSalvageRefundGold);

            var events = new List<ChronicleEvent>();
            sim.Chronicle.GetAllRecentEvents(events, 512);
            Assert.Contains(events, e => e.EventType == ChronicleEventType.OutpostDescended && (int)e.ExtraData == 2);

            // Descending crawlers retain bonds & cleared Floor-1 spatial memory & cleared open petitions
            var guildAAfter = sim.Host.CrawlerStates.First(c => c.AgentId == guildA.AgentId);
            var partnerAfter = sim.Host.CrawlerStates.First(c => c.AgentId == partner.AgentId);
            Assert.True(guildAAfter.Memory.AffinityMap.ContainsKey(guildB.AgentId), "Social affinity must survive descent.");
            Assert.False(partnerAfter.Life.HasOpenPetition, "Floor-1 open petition must be cleared on descent.");
            Assert.True(partnerAfter.Life.HasPartner && partnerAfter.Life.PartnerId == guildA.AgentId);
            Assert.Equal(0u, guildAAfter.Memory.LastSectorVisit(Floor1Layout.SumpSectorId));

            // New Floor 2 arrivals spawned with monotonic ids
            int expectedTotal = prePlan.Descending.Count + prePlan.NewArrivalsCount;
            Assert.Equal(expectedTotal, sim.Host.CrawlerStates.Count);

            // Step 600 ticks on Floor 2 and verify conservation holds throughout
            for (int t = 0; t < 600; t += 100)
            {
                sim.Step(100);
                AssertLedgerConserved(sim, $"Floor 2 tick +{t + 100}");
            }
        }

        [Fact]
        public void Floor2SaveFormat20RoundTripsByteIdenticalAndRejectsFormat19()
        {
            var testFloor2 = MakeTestFloor2();
            using var _ = FloorCatalog.ExtendForTest(testFloor2);
            using var sim = Outpost();
            BreachFloor1Gate(sim);

            Commands(sim).QueueInfluence(InfluenceEvent.CreateDescend("Test", 0.15f));
            sim.Step(5);
            Assert.Equal(2, sim.Host.CurrentFloorIndex);

            long saveTick = sim.Clock.CurrentTick;
            var capture1 = sim.Host.Capture();
            Assert.Equal(20, capture1.Header.FormatVersion);
            Assert.Equal(2, capture1.Header.FloorIndex);
            Assert.Equal(FloorCatalog.Floor2Id, capture1.Header.FloorId);
            Assert.True(capture1.Header.MapBaseEntityIdCounter > 0);

            byte[] encoded = SaveFile.Encode(capture1);
            Assert.True(SaveFile.TryReadPreview(encoded, out var preview, out string previewErr), previewErr);
            Assert.Equal(20, preview.FormatVersion);
            Assert.Equal(2, preview.FloorIndex);
            Assert.Equal(FloorCatalog.Floor2Id, preview.FloorId);

            var savedHash = WorldStateHash.Capture(saveTick, sim.Host, sim.Simulation, sim.Sectors, includeWork: false);

            // Restore into two fresh LocalSimulations: byte-identical & hash-exact at saveTick, and deterministic across +300 ticks
            using var restoredA = LocalSimulation.Create(SimulationSettings.DefaultSeed);
            restoredA.Respawn(OutpostSession.SessionId);
            Assert.True(SaveFile.TryDecode(encoded, out var decodedA, out string decodeErr), decodeErr);
            Assert.True(restoredA.Host.TryRestore(decodedA, out string restoreErr), restoreErr);
            Assert.Equal(2, restoredA.Host.CurrentFloorIndex);
            Assert.Equal(FloorCatalog.Floor2Id, restoredA.Host.CurrentFloorId);
            Assert.Equal(capture1.Header.MapBaseEntityIdCounter, restoredA.Host.MapBaseEntityIdCounter);
            Assert.Equal(encoded, SaveFile.Encode(restoredA.Host.Capture()));
            var restoredHashAtSave = WorldStateHash.Capture(saveTick, restoredA.Host, restoredA.Simulation, restoredA.Sectors, includeWork: false);
            Assert.True(savedHash.Total == restoredHashAtSave.Total, savedHash.DescribeDifference(restoredHashAtSave));
            Assert.Equal(restoredA.Host.CrawlerNames.Count, restoredA.Host.CrawlerNames.Distinct().Count());

            using var restoredB = LocalSimulation.Create(SimulationSettings.DefaultSeed);
            restoredB.Respawn(OutpostSession.SessionId);
            Assert.True(SaveFile.TryDecode(encoded, out var decodedB, out string decodeErrB), decodeErrB);
            Assert.True(restoredB.Host.TryRestore(decodedB, out string restoreErrB), restoreErrB);

            restoredA.Step(300);
            restoredB.Step(300);
            var hashA = WorldStateHash.Capture(saveTick + 300, restoredA.Host, restoredA.Simulation, restoredA.Sectors, includeWork: false);
            var hashB = WorldStateHash.Capture(saveTick + 300, restoredB.Host, restoredB.Simulation, restoredB.Sectors, includeWork: false);
            Assert.True(hashA.Total == hashB.Total, hashA.DescribeDifference(hashB));

            // Format 19 save must be cleanly rejected (no legacy shims rule)
            var legacy = SaveSerializer.Deserialize<SessionSave>(SaveSerializer.Serialize(capture1));
            legacy.Header.FormatVersion = 19;
            Assert.False(restoredA.Host.TryRestore(legacy, out string legacyRefusal));
            Assert.Contains("format 19", legacyRefusal);
        }
    }
}
