using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Simpiens.Cognition.Social;
using Simpiens.Core.Session;
using Simpiens.Hosting;
using Simpiens.Intervention;
using Simpiens.Narrative;
using Simpiens.Simulation;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Items;
using Simpiens.Simulation.Life;
using Simpiens.Simulation.Persistence;
using Simpiens.Simulation.Skills;
using Simpiens.Testing.Environment;
using Xunit;

namespace Simpiens.Core.Tests
{
    /// <summary>
    /// Gate-seed measurements and live emergence tests for Epic LIFE-3 Plan 1 (L7.3, L7.5):
    /// resident aspirations, gentle motive bias, and resident-to-patron petitions.
    /// </summary>
    public class AspirationScenarioTests
    {
        [Fact]
        public void StartingBusinessOwnersDoNotInstantlyFulfilAtSpawn()
        {
            using var sim = LocalSimulation.Create(20261009UL);
            sim.Respawn(OutpostSession.SessionId);
            var workshops = ((SimulationManager)sim.Simulation).Workshops;
            foreach (var c in sim.Host.CrawlerStates.Where(c => !c.IsDrifter))
            {
                if (workshops != null && workshops.IsArtisan(c.AgentId))
                    Assert.NotEqual(AspirationKind.BecomeAnArtisan, c.Life.AspirationKind);
            }
            var watch = new OutpostWatch(sim);
            watch.Run(300);
            var events = new List<ChronicleEvent>(64);
            sim.Chronicle.GetAllRecentEvents(events, 64);
            Assert.DoesNotContain(events, e => e.EventType == ChronicleEventType.AspirationFulfilled);
        }

        [Fact]
        public void AspirationLifecycleAndFollowOnWorkDeterministically()
        {
            using var sim = LocalSimulation.Create(20261009UL);
            sim.Respawn(OutpostSession.SessionId);
            var manager = (SimulationManager)sim.Simulation;
            var agent = sim.Host.CrawlerStates.First(c => !c.IsDrifter);

            // Set BuildAFortune with halfway progress first
            var life = agent.Life;
            life.SetAspiration(AspirationKind.BuildAFortune, 100u);
            agent.Life = life;
            agent.Inventory.AddGold(65); // target is 120; 65 * 2 >= 120 => halfway thought

            AspirationRules.EvaluateTick(manager, 240u);
            Assert.True((agent.Life.AspirationFlags & CrawlerLife.AspirationFlagHalfwayThought) != 0, "Halfway flag set.");
            Assert.Contains(Enumerable.Range(0, CrawlerLife.ThoughtCapacity).Select(i => agent.Life.ThoughtAt(i)),
                t => t.Thought == (ushort)Thought.AspirationProgress);

            // Reach target gold => fulfilment thought + chronicle event
            agent.Inventory.AddGold(60); // 125 >= 120
            AspirationRules.EvaluateTick(manager, 360u);
            Assert.True(agent.Life.IsAspirationFulfilled, "Aspiration marked fulfilled.");
            Assert.Equal(360u, agent.Life.AspirationSince);
            Assert.Contains(Enumerable.Range(0, CrawlerLife.ThoughtCapacity).Select(i => agent.Life.ThoughtAt(i)),
                t => t.Thought == (ushort)Thought.AspirationFulfilled);
            var events = new List<ChronicleEvent>(64);
            sim.Chronicle.GetActorEvents(agent.AgentId, events);
            Assert.Contains(events, e => e.EventType == ChronicleEventType.AspirationFulfilled);

            // Before follow-on cooldown nothing changes
            AspirationRules.EvaluateTick(manager, 360u + AspirationRules.FollowOnCooldownTicks - 1u);
            Assert.True(agent.Life.IsAspirationFulfilled && agent.Life.AspirationKind == AspirationKind.BuildAFortune);

            // After follow-on cooldown rolls a distinct active aspiration
            AspirationRules.EvaluateTick(manager, 360u + AspirationRules.FollowOnCooldownTicks);
            Assert.True(agent.Life.HasAspiration && !agent.Life.IsAspirationFulfilled, "Follow-on aspiration is active.");
            Assert.NotEqual(AspirationKind.BuildAFortune, agent.Life.AspirationKind);
            Assert.True((agent.Life.AspirationFlags & CrawlerLife.AspirationFlagFollowOn) != 0, "Follow-on flag set.");
        }

        [Fact]
        public void AnswerPetitionHandlesGrantDeclineRefusalExpiryAndSaveLoad()
        {
            const ulong seed = 20261009UL;
            using var sim = LocalSimulation.Create(seed);
            sim.Respawn(OutpostSession.SessionId);
            var manager = (SimulationManager)sim.Simulation;
            var watch = new OutpostWatch(sim);
            var residents = sim.Host.CrawlerStates.Where(c => !c.IsDrifter).Take(4).ToList();
            var a = residents[0];
            var b = residents[1];
            var c = residents[2];
            var d = residents[3];
            var commands = (IPlayerInterventionService)sim.Services.GetService(typeof(IPlayerInterventionService));
            uint tick = AspirationRules.MinPetitionTick + 120u;

            // 1. Grant RestockPersonalGood succeeds when stall can pay, deducts gold with ledger sink, boosts standing
            var stall = sim.Simulation.ActiveStalls[0];
            var good = ItemType.CarvedCharm;
            uint wholesale = sim.Simulation.Supply != null ? sim.Simulation.Supply.Tuning.Terms(good).Price : 0u;
            if (wholesale == 0u) wholesale = (uint)Math.Max(1, sim.Simulation.Economy.Terms(good).StallPrice / 2);
            int stockBefore = stall.StockOf(good);
            uint treasuryBefore = stall.TreasuryGold;
            var lifeA = a.Life;
            lifeA.OpenPetition(PetitionKind.RestockPersonalGood, (uint)(byte)good, tick);
            a.Life = lifeA;

            // Verify byte-for-byte format-18 save/load mid-petition
            byte[] saved = SaveSerializer.Serialize(sim.Host.Capture());
            using (var loaded = LocalSimulation.Create(seed))
            {
                loaded.Respawn(OutpostSession.SessionId);
                Assert.True(loaded.Host.TryRestore(SaveSerializer.Deserialize<SessionSave>(saved), out string refusal), refusal);
                Assert.Equal(saved, SaveSerializer.Serialize(loaded.Host.Capture()));
                var restoredA = loaded.Host.CrawlerStates.First(x => x.AgentId == a.AgentId);
                Assert.Equal(a.Life, restoredA.Life);
            }

            // Capture player standing before grant
            var relBefore = a.Memory.GetAffinity(SimulationManager.PlayerEntityId, tick);
            Assert.True(AspirationRules.AnswerPetition(manager, a.AgentId, grant: true, tick + 10u));
            Assert.False(a.Life.HasOpenPetition);
            Assert.Equal(PetitionState.Granted, a.Life.PetitionState);
            Assert.Equal(stockBefore + 1, sim.Simulation.ActiveStalls[0].StockOf(good));
            Assert.Equal(treasuryBefore - wholesale, sim.Simulation.ActiveStalls[0].TreasuryGold);
            var relAfterGrant = a.Memory.GetAffinity(SimulationManager.PlayerEntityId, tick + 10u);
            Assert.True(relAfterGrant.Warmth > relBefore.Warmth && relAfterGrant.Trust > relBefore.Trust, "Grant boosts warmth and trust.");
            Assert.Contains(Enumerable.Range(0, CrawlerLife.ThoughtCapacity).Select(i => a.Life.ThoughtAt(i)),
                t => t.Thought == (ushort)Thought.PetitionGranted);
            var evA = new List<ChronicleEvent>(16);
            sim.Chronicle.GetActorEvents(a.AgentId, evA);
            Assert.Contains(evA, e => e.EventType == ChronicleEventType.PetitionAnswered && e.ExtraData == 1f);

            // 2. Grant refusal when unaffordable keeps petition Open and mints zero gold
            var brokeStall = sim.Simulation.ActiveStalls[0].WithTreasury(0u);
            manager.UpdateStall(brokeStall);
            var lifeB = b.Life;
            lifeB.OpenPetition(PetitionKind.RestockPersonalGood, (uint)(byte)good, tick);
            b.Life = lifeB;
            Assert.False(AspirationRules.AnswerPetition(manager, b.AgentId, grant: true, tick + 20u));
            Assert.True(b.Life.HasOpenPetition, "Unaffordable grant keeps petition open.");
            Assert.Equal(0u, sim.Simulation.ActiveStalls[0].TreasuryGold);

            // 3. Decline via typed command queue marks Declined, lowers standing, enforces cooldown
            var relBBefore = b.Memory.GetAffinity(SimulationManager.PlayerEntityId, tick + 20u);
            commands.QueueInfluence(InfluenceEvent.CreateAnswerPetition("Test", b.AgentId, grant: false));
            watch.Run(1);
            Assert.False(b.Life.HasOpenPetition);
            Assert.Equal(PetitionState.Declined, b.Life.PetitionState);
            Assert.False(AspirationRules.CanOpenPetition(b.Life, (uint)sim.Clock.CurrentTick + 100u), "Decline enforces cooldown.");
            Assert.Contains(Enumerable.Range(0, CrawlerLife.ThoughtCapacity).Select(i => b.Life.ThoughtAt(i)),
                t => t.Thought == (ushort)Thought.PetitionDeclined);
            var relBAfter = b.Memory.GetAffinity(SimulationManager.PlayerEntityId, (uint)sim.Clock.CurrentTick);
            Assert.True(relBAfter.Warmth < relBBefore.Warmth && relBAfter.Trust < relBBefore.Trust, "Decline lowers warmth and trust.");

            // 4. Quiet expiry resolves Expired without chronicle flood; MaxOpenPetitions cap holds
            var lifeC = c.Life;
            lifeC.OpenPetition(PetitionKind.PostHunt, 1u, tick);
            c.Life = lifeC;
            var lifeD = d.Life;
            lifeD.OpenPetition(PetitionKind.PostHunt, 1u, tick);
            d.Life = lifeD;
            var evCBefore = new List<ChronicleEvent>(16);
            sim.Chronicle.GetActorEvents(c.AgentId, evCBefore);
            uint expireTick = tick + PetitionTable.DefaultExpiryTicks;
            AspirationRules.EvaluateTick(manager, expireTick);
            Assert.False(c.Life.HasOpenPetition);
            Assert.Equal(PetitionState.Expired, c.Life.PetitionState);
            Assert.False(AspirationRules.CanOpenPetition(c.Life, expireTick + 100u), "Expiry enforces cooldown.");
            var evCAfter = new List<ChronicleEvent>(16);
            sim.Chronicle.GetActorEvents(c.AgentId, evCAfter);
            Assert.Equal(evCBefore.Count, evCAfter.Count);
            Assert.True(AspirationRules.CountOpenPetitions(manager.WorldRegistry.ActiveEntities) <= AspirationRules.MaxOpenPetitions);
        }

        private static readonly ulong DreamSeed = ScenarioSeed.Or(20261009);

        /// <summary>
        /// Live DoD (Epic LIFE-3, L7.5): on the real outpost with nothing injected, every resident draws an aspiration at spawn,
        /// at least one raises a natural petition, survives a mid-petition byte-for-byte format-18 save/load, receives a Grant
        /// through PetitionPlayer's typed AnswerPetition command, fulfils an aspiration naturally, and survives a post-fulfilment
        /// save/load identically with zero violations, faults, or day failures.
        /// </summary>
        [Fact]
        public void ACrawlerFollowsADream()
        {
            using var sim = LocalSimulation.Create(DreamSeed);
            sim.Respawn(OutpostSession.SessionId);
            new WorkshopPlayer(sim, StationKind.Forge, ItemType.IronBlade, batch: 2);
            var petitions = new PetitionPlayer(sim, grant: true);
            var watch = new OutpostWatch(sim);

            Assert.All(sim.Host.CrawlerStates.Where(c => !c.IsDrifter), c => Assert.True(c.Life.HasAspiration, "Every resident draws an aspiration at spawn."));

            bool sawPetitionRaised = false;
            bool sawMidPetitionSave = false;
            bool sawPetitionGrantedEvent = false;
            bool sawFulfilledEvent = false;
            bool sawPostFulfilledSave = false;
            EntityId petitionedId = default;
            EntityId fulfilledId = default;
            ulong lastEvent = 0;
            var events = new List<ChronicleEvent>(64);
            long horizon = 8L * DayClock.TicksPerDay;
            long stopAt = horizon;

            while (sim.Clock.CurrentTick < stopAt)
            {
                watch.Run(1);

                events.Clear();
                sim.Chronicle.GetAllRecentEvents(events, 64);
                for (int i = 0; i < events.Count; i++)
                {
                    var e = events[i];
                    if (e.EventId <= lastEvent) continue;
                    if (e.EventType == ChronicleEventType.PetitionRaised && !sawPetitionRaised)
                    {
                        sawPetitionRaised = true;
                        petitionedId = e.ActorAId;
                    }
                    if (e.EventType == ChronicleEventType.PetitionAnswered && e.ExtraData == 1f)
                        sawPetitionGrantedEvent = true;
                    if (e.EventType == ChronicleEventType.AspirationFulfilled && !sawFulfilledEvent)
                    {
                        sawFulfilledEvent = true;
                        fulfilledId = e.ActorAId;
                    }
                }
                for (int i = 0; i < events.Count; i++)
                    if (events[i].EventId > lastEvent) lastEvent = events[i].EventId;

                if (!sawMidPetitionSave && sawPetitionRaised)
                {
                    var petitioner = sim.Host.CrawlerStates.FirstOrDefault(c => c.AgentId == petitionedId && c.Life.HasOpenPetition);
                    if (petitioner != null)
                    {
                        sawMidPetitionSave = true;
                        VerifyByteIdenticalSaveLoad(sim, DreamSeed, petitioner.AgentId);
                    }
                }

                if (!sawPostFulfilledSave && sawFulfilledEvent)
                {
                    sawPostFulfilledSave = true;
                    VerifyByteIdenticalSaveLoad(sim, DreamSeed, fulfilledId);
                }

                if (stopAt == horizon && sawMidPetitionSave && sawPetitionGrantedEvent && sawPostFulfilledSave && watch.Thought(Thought.PetitionGranted) > 0 && watch.Thought(Thought.AspirationFulfilled) > 0)
                    stopAt = Math.Min(horizon, sim.Clock.CurrentTick + DayClock.TicksPerDay);
            }

            watch.Finish();
            petitions.Stop();

            Assert.True(sawPetitionRaised && sawMidPetitionSave, "A resident raised a natural petition and survived a mid-petition byte-for-byte save/load.");
            Assert.True(petitions.Granted > 0 && sawPetitionGrantedEvent, "PetitionPlayer granted a petition via typed AnswerPetition command.");
            Assert.True(watch.Thought(Thought.PetitionGranted) > 0, "Grant stamped Thought.PetitionGranted.");
            Assert.True(sawFulfilledEvent && sawPostFulfilledSave, "A resident fulfilled an aspiration naturally and survived a post-fulfilment save/load.");
            Assert.True(watch.Thought(Thought.AspirationFulfilled) > 0, "Fulfilment stamped Thought.AspirationFulfilled.");
            Assert.Equal(0, watch.ConservationViolations);
            Assert.Equal(0, watch.IntentFaults);
            var failures = watch.DayFailures();
            Assert.True(failures.Count == 0, "The days failed:\n  " + string.Join("\n  ", failures));
        }

        private static void VerifyByteIdenticalSaveLoad(LocalSimulation source, ulong seed, EntityId checkAgentId)
        {
            long tick = source.Clock.CurrentTick;
            byte[] saved = SaveSerializer.Serialize(source.Host.Capture());
            var hash = WorldStateHash.Capture(tick, source.Host, source.Simulation, source.Sectors, includeWork: false);
            using var loaded = LocalSimulation.Create(seed);
            loaded.Respawn(OutpostSession.SessionId);
            Assert.True(loaded.Host.TryRestore(SaveSerializer.Deserialize<SessionSave>(saved), out string refusal), $"Save refused: {refusal}");
            Assert.Equal(saved, SaveSerializer.Serialize(loaded.Host.Capture()));
            Assert.Null(hash.DescribeDifference(WorldStateHash.Capture(tick, loaded.Host, loaded.Simulation, loaded.Sectors, includeWork: false)));
            var before = source.Host.CrawlerStates.First(c => c.AgentId == checkAgentId);
            var after = loaded.Host.CrawlerStates.First(c => c.AgentId == checkAgentId);
            Assert.Equal(before.Life, after.Life);
        }

        [Fact(Explicit = true)]
        public void MeasureAspirationsOnTheGateSeeds()
        {
            var seeds = OutpostWatch.GateSeeds;
            int days = 7;
            var results = new string[seeds.Length];
            var byKind = new int[AspirationTable.Capacity];
            int withFulfilled = 0, withPetition = 0, daysHold = 0, totalFulfilled = 0, totalPetitions = 0;
            var gateLock = new object();

            Parallel.For(0, seeds.Length, new ParallelOptions { MaxDegreeOfParallelism = 6 }, i =>
            {
                ulong seed = seeds[i];
                using var sim = LocalSimulation.Create(seed);
                sim.Respawn(OutpostSession.SessionId);
                var watch = new OutpostWatch(sim);
                long horizon = days * (long)DayClock.TicksPerDay;
                var localKinds = new int[AspirationTable.Capacity];
                var seenFulfilled = new HashSet<ulong>();
                var seenPetitions = new HashSet<ulong>();
                var events = new List<ChronicleEvent>(64);
                ulong lastId = 0;

                foreach (var c in sim.Host.CrawlerStates)
                    if (!c.IsDrifter) localKinds[(byte)c.Life.AspirationKind]++;

                while (sim.Clock.CurrentTick < horizon)
                {
                    watch.Run(1);
                    if (sim.Clock.CurrentTick % 240 != 0 && sim.Clock.CurrentTick != horizon) continue;
                    events.Clear();
                    sim.Chronicle.GetAllRecentEvents(events, 64);
                    for (int e = 0; e < events.Count; e++)
                    {
                        var evt = events[e];
                        if (evt.EventId <= lastId) continue;
                        if (evt.EventType == ChronicleEventType.AspirationFulfilled) seenFulfilled.Add(evt.EventId);
                        if (evt.EventType == ChronicleEventType.PetitionRaised) seenPetitions.Add(evt.EventId);
                    }
                    for (int e = 0; e < events.Count; e++)
                        if (events[e].EventId > lastId) lastId = events[e].EventId;
                }
                watch.Finish();
                var failures = watch.DayFailures();
                bool held = failures.Count == 0;
                results[i] = $"seed {seed}: fulfilled={seenFulfilled.Count} petitions={seenPetitions.Count} days={(held ? "hold" : "FAIL:" + string.Join(";", failures))}";

                lock (gateLock)
                {
                    for (int k = 0; k < byKind.Length; k++) byKind[k] += localKinds[k];
                    if (seenFulfilled.Count > 0) withFulfilled++;
                    if (seenPetitions.Count > 0) withPetition++;
                    if (held) daysHold++;
                    totalFulfilled += seenFulfilled.Count;
                    totalPetitions += seenPetitions.Count;
                }
            });

            var output = TestContext.Current.TestOutputHelper;
            for (int i = 0; i < results.Length; i++) output?.WriteLine(results[i]);
            string dist = string.Join(", ", AspirationTable.All.Select(r => $"{r.Name}={byKind[(byte)r.Id]}"));
            output?.WriteLine($"of {seeds.Length} seeds over {days}d: withFulfilled={withFulfilled} ({totalFulfilled} total), withPetition={withPetition} ({totalPetitions} total), daysHold={daysHold} | dist: {dist}");
        }
    }
}
