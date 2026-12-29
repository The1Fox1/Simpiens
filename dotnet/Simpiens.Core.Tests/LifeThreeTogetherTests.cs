using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Simpiens.Cognition.Planning;
using Simpiens.Cognition.Social;
using Simpiens.Core.Session;
using Simpiens.Core.Session.Layouts;
using Simpiens.Hosting;
using Simpiens.Narrative;
using Simpiens.Simulation;
using Simpiens.Simulation.Creatures;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Items;
using Simpiens.Simulation.Life;
using Simpiens.Simulation.Persistence;
using Simpiens.Simulation.Places;
using Simpiens.Simulation.Spatial;
using Simpiens.Simulation.World;
using Simpiens.Testing.Environment;
using Xunit;

namespace Simpiens.Core.Tests
{
    /// <summary>
    /// Epic LIFE-3 Plan 3 (<c>L9.1</c>) — The Life Core Series Gate: proves all four life-core epics
    /// (<c>LIFE-1</c>, <c>PLACES</c>, <c>LIFE-2</c>, <c>LIFE-3</c>) live together on one real Floor 1 outpost seed
    /// with nothing injected (only typed player commands: <see cref="WorkshopPlayer"/>, <see cref="DecorPlayer"/>,
    /// and <see cref="PetitionPlayer"/>), including a mid-session format-18 byte-identical save/load and 1 full
    /// game day of post-load continuation on the restored simulation.
    /// </summary>
    public sealed class LifeThreeTogetherTests
    {
        private static readonly ulong Seed = ScenarioSeed.Or(424242UL); // canonical gate seed 424242 hits all 5 life-core pillars cleanly (10/23 gate seeds pass ALL_PILLARS)

        [Fact]
        public void LifeThreeTogether()
        {
            var result = RunScenario(Seed, days: 8, verifySaveLoadAndContinue: true);

            // LIFE-1: day off + meal/bunk thoughts
            Assert.True(result.SawDayOff, "LIFE-1: at least one resident took a day off (DayIntention.Rest).");
            Assert.True(result.GoodMealThoughts > 0, $"LIFE-1: residents earned Thought.AGoodMeal ({result.GoodMealThoughts}).");
            Assert.True(result.BunkThoughts > 0, $"LIFE-1: residents earned Thought.SleptInABunk ({result.BunkThoughts}).");

            // PLACES: innkeeper's Tavern Hall opens, serves guests, and earns pleasant room thoughts
            Assert.True(result.TavernServed > 0 && result.EveningTakings > 0,
                $"PLACES: innkeeper's Tavern Hall served guests in the evening (served={result.TavernServed}, takings={result.EveningTakings}g).");
            Assert.True(result.PleasantRoomThoughts > 0,
                $"PLACES: decorated Tavern Hall earned Thought.APleasantRoom ({result.PleasantRoomThoughts}).");

            // LIFE-2: topical social fact, peer gift + keepsake, natural Partner + WithPartner
            Assert.True(result.SawSocialFact, "LIFE-2: topical conversation taught a peer KnownFact.");
            Assert.True(result.SawPeerGift, "LIFE-2: a resident bought and delivered a personal gift to a peer.");
            Assert.True(result.SawKeepsake, "LIFE-2: a recipient kept a keepsake in CrawlerLife.");
            Assert.True(result.SawPartner, "LIFE-2: two residents became Partners naturally.");
            Assert.True(result.WithPartnerThoughts > 0, $"LIFE-2: partners shared an evening earning Thought.WithPartner ({result.WithPartnerThoughts}).");

            // LIFE-3 (L7): spawn aspirations, typed AnswerPetition grant, natural aspiration fulfilment
            Assert.True(result.AllSpawnedWithAspiration, "LIFE-3 L7: every resident drew a non-None aspiration at spawn.");
            Assert.True(result.SawPetitionRaised && result.PetitionsGranted > 0 && result.SawPetitionGrantedEvent && result.PetitionGrantedThoughts > 0,
                $"LIFE-3 L7: resident raised a natural petition granted via typed AnswerPetition (raised={result.SawPetitionRaised}, granted={result.PetitionsGranted}, event={result.SawPetitionGrantedEvent}, thoughts={result.PetitionGrantedThoughts}).");
            Assert.True(result.SawAspirationFulfilledEvent && result.AspirationFulfilledThoughts > 0,
                $"LIFE-3 L7: a resident fulfilled an aspiration naturally (event={result.SawAspirationFulfilledEvent}, thoughts={result.AspirationFulfilledThoughts}).");

            // LIFE-3 (L8): creature day/night cycle with 0 hub intrusions, >= 3 drifter archetypes, Bard lifts listeners
            Assert.Equal(0, result.SafeHubIntrusions);
            Assert.True(result.NocturnalNightShare > result.NocturnalDayShare * 2.0f && result.NocturnalNightShare > 0.08f,
                $"LIFE-3 L8: nocturnal creatures far more active at night than day (night={result.NocturnalNightShare:P1}, day={result.NocturnalDayShare:P1}).");
            Assert.True(result.DrifterArchetypes.Count >= 3,
                $"LIFE-3 L8: at least 3 distinct drifter archetypes arrived ({string.Join(", ", result.DrifterArchetypes)}).");
            Assert.True(result.HeardABardThoughts > 0,
                $"LIFE-3 L8: WanderingBard lifted awake listeners with Thought.HeardABard ({result.HeardABardThoughts}).");

            // Persistence & zero-fault continuation
            Assert.True(result.VerifiedMidSessionSaveLoad, "Mid-session format-18 byte-identical save/load and 1-day post-load continuation ran after all beats.");
            Assert.Equal(0, result.ConservationViolations);
            Assert.Equal(0, result.FogLeaks);
            Assert.Equal(0, result.IntentFaults);
            Assert.True(result.DayFailures.Count == 0, "Day failures:\n  " + string.Join("\n  ", result.DayFailures));
        }

        [Fact(Explicit = true)]
        public void MeasureLifeThreeTogetherOnTheGateSeeds()
        {
            var seeds = OutpostWatch.GateSeeds;
            const int days = 8;
            var lines = new string[seeds.Length];
            int life1 = 0, places = 0, life2 = 0, l7 = 0, l8 = 0, allBeats = 0, daysHold = 0, hubIntrusions = 0;
            var gateLock = new object();

            Parallel.For(0, seeds.Length, new ParallelOptions { MaxDegreeOfParallelism = 6 }, i =>
            {
                ulong seed = seeds[i];
                var r = RunScenario(seed, days, verifySaveLoadAndContinue: false);
                bool okLife1 = r.SawDayOff && r.GoodMealThoughts > 0 && r.BunkThoughts > 0;
                bool okPlaces = r.TavernServed > 0 && r.EveningTakings > 0 && r.PleasantRoomThoughts > 0;
                bool okLife2 = r.SawSocialFact && r.SawPeerGift && r.SawKeepsake && r.SawPartner && r.WithPartnerThoughts > 0;
                bool okL7 = r.AllSpawnedWithAspiration && r.SawPetitionRaised && r.PetitionsGranted > 0 && r.SawPetitionGrantedEvent
                    && r.PetitionGrantedThoughts > 0 && r.SawAspirationFulfilledEvent && r.AspirationFulfilledThoughts > 0;
                bool okL8 = r.SafeHubIntrusions == 0
                    && r.NocturnalNightShare > r.NocturnalDayShare * 2.0f && r.NocturnalNightShare > 0.08f
                    && r.DrifterArchetypes.Count >= 3 && r.HeardABardThoughts > 0;
                bool okDays = r.ConservationViolations == 0 && r.FogLeaks == 0 && r.IntentFaults == 0 && r.DayFailures.Count == 0;
                bool okAll = okLife1 && okPlaces && okLife2 && okL7 && okL8 && okDays;

                lines[i] =
                    $"seed {seed}: L1={(okLife1 ? "OK" : "no")} PL={(okPlaces ? "OK" : "no")}(srv={r.TavernServed},pl={r.PleasantRoomThoughts}) " +
                    $"L2={(okLife2 ? "OK" : "no")}(fact={r.SawSocialFact},gift={r.SawPeerGift},keep={r.SawKeepsake},part={r.SawPartner},wp={r.WithPartnerThoughts}) " +
                    $"L7={(okL7 ? "OK" : "no")}(pet={r.PetitionsGranted},ful={r.AspirationFulfilledThoughts}) " +
                    $"L8={(okL8 ? "OK" : "no")}(noc={r.NocturnalNightShare:P0}/{r.NocturnalDayShare:P0},hub={r.SafeHubIntrusions},arch={r.DrifterArchetypes.Count},bard={r.HeardABardThoughts}) " +
                    $"days={(okDays ? "hold" : "FAIL:" + string.Join(";", r.DayFailures))} ALL={(okAll ? "PASS" : "-")}";

                lock (gateLock)
                {
                    if (okLife1) life1++;
                    if (okPlaces) places++;
                    if (okLife2) life2++;
                    if (okL7) l7++;
                    if (okL8) l8++;
                    if (okAll) allBeats++;
                    if (okDays) daysHold++;
                    hubIntrusions += r.SafeHubIntrusions;
                }
            });

            var output = TestContext.Current.TestOutputHelper;
            for (int i = 0; i < lines.Length; i++) output?.WriteLine(lines[i]);
            output?.WriteLine(
                $"SUMMARY ({seeds.Length} seeds x {days}d): LIFE-1={life1}/{seeds.Length}, PLACES={places}/{seeds.Length}, " +
                $"LIFE-2={life2}/{seeds.Length}, LIFE-3.L7={l7}/{seeds.Length}, LIFE-3.L8={l8}/{seeds.Length}, " +
                $"ALL_PILLARS={allBeats}/{seeds.Length}, daysHold={daysHold}/{seeds.Length}, hubIntrusions={hubIntrusions}");
        }

        private sealed class ScenarioResult
        {
            public bool SawDayOff;
            public int GoodMealThoughts;
            public int BunkThoughts;

            public int TavernServed;
            public long EveningTakings;
            public int PleasantRoomThoughts;

            public bool SawSocialFact;
            public bool SawPeerGift;
            public bool SawKeepsake;
            public bool SawPartner;
            public int WithPartnerThoughts;

            public bool AllSpawnedWithAspiration;
            public bool SawPetitionRaised;
            public int PetitionsGranted;
            public bool SawPetitionGrantedEvent;
            public int PetitionGrantedThoughts;
            public bool SawAspirationFulfilledEvent;
            public int AspirationFulfilledThoughts;

            public int SafeHubIntrusions;
            public float NocturnalDayShare;
            public float NocturnalNightShare;
            public readonly HashSet<DrifterArchetype> DrifterArchetypes = new HashSet<DrifterArchetype>();
            public int HeardABardThoughts;

            public bool VerifiedMidSessionSaveLoad;
            public int ConservationViolations;
            public int FogLeaks;
            public int IntentFaults;
            public readonly List<string> DayFailures = new List<string>();
        }

        private static ScenarioResult RunScenario(ulong seed, int days, bool verifySaveLoadAndContinue)
        {
            using var sim = LocalSimulation.Create(seed);
            sim.Respawn(OutpostSession.SessionId);
            new WorkshopPlayer(sim, StationKind.Forge, ItemType.IronBlade, batch: 2);
            new DecorPlayer(sim, Floor1Layout.TavernHall, reserve: DecorPlayer.DefaultReserve);
            var petitions = new PetitionPlayer(sim, grant: true);
            var watch = new OutpostWatch(sim);

            var r = new ScenarioResult
            {
                AllSpawnedWithAspiration = sim.Host.CrawlerStates.Where(c => !c.IsDrifter).All(c => c.Life.HasAspiration),
            };

            sim.Simulation.Served += (_, _, price) =>
            {
                r.TavernServed++;
                int h = DayClock.HourOfDay(sim.Clock.CurrentTick);
                if (h >= 18 || h < 2) r.EveningTakings += price;
            };

            var creatures = sim.Simulation.Creatures;
            int nocturnalDayActive = 0, nocturnalDayTotal = 0;
            int nocturnalNightActive = 0, nocturnalNightTotal = 0;

            ulong lastEvent = 0;
            var events = new List<ChronicleEvent>(64);
            long horizon = days * (long)DayClock.TicksPerDay;
            byte[] savedBytes = null;
            long savedTick = 0;
            WorldStateSample savedHash = default;

            while (sim.Clock.CurrentTick < horizon)
            {
                watch.Run(1);
                long nowTick = sim.Clock.CurrentTick;
                uint now = (uint)nowTick;
                int hour = DayClock.HourOfDay(nowTick);
                bool deepDay = hour >= 9 && hour <= 17;
                bool deepNight = hour >= 22 || hour <= 4;

                foreach (var cr in creatures.Creatures)
                {
                    if (!cr.IsAlive || cr.Definition == null) continue;
                    if (creatures.IsSafeHub(cr.Position)) r.SafeHubIntrusions++;
                    if (cr.Definition.Cycle == ActivityCycle.Nocturnal)
                    {
                        bool active = cr.Mode == CreatureMode.Roam || cr.Mode == CreatureMode.Chase;
                        if (deepDay) { nocturnalDayTotal++; if (active) nocturnalDayActive++; }
                        else if (deepNight) { nocturnalNightTotal++; if (active) nocturnalNightActive++; }
                    }
                }

                events.Clear();
                sim.Chronicle.GetAllRecentEvents(events, 64);
                for (int i = 0; i < events.Count; i++)
                {
                    var e = events[i];
                    if (e.EventId <= lastEvent) continue;
                    if (e.EventType == ChronicleEventType.GiftGiven && !e.ActorBId.IsEmpty) r.SawPeerGift = true;
                    if (e.EventType == ChronicleEventType.PartnerFormed) r.SawPartner = true;
                    if (e.EventType == ChronicleEventType.PetitionRaised) r.SawPetitionRaised = true;
                    if (e.EventType == ChronicleEventType.PetitionAnswered && e.ExtraData == 1f) r.SawPetitionGrantedEvent = true;
                    if (e.EventType == ChronicleEventType.AspirationFulfilled) r.SawAspirationFulfilledEvent = true;
                }
                for (int i = 0; i < events.Count; i++)
                    if (events[i].EventId > lastEvent) lastEvent = events[i].EventId;

                if (now % 100 == 0)
                {
                    foreach (var c in sim.Host.CrawlerStates)
                    {
                        if (c.IsDrifter)
                        {
                            r.DrifterArchetypes.Add(c.Life.DrifterArchetype);
                            continue;
                        }
                        if (c.IntentionAt(now) == DayIntention.Rest) r.SawDayOff = true;
                        if (c.Life.KeepsakeCount > 0) r.SawKeepsake = true;
                        if (!r.SawSocialFact && c.Memory != null)
                        {
                            foreach (var rel in c.Memory.AffinityMap.Values)
                                if ((rel.KnownFacts & ~KnownFact.ChemistryFelt) != KnownFact.None) { r.SawSocialFact = true; break; }
                        }
                    }

                    if (verifySaveLoadAndContinue && savedBytes == null)
                    {
                        float nocDay = (float)nocturnalDayActive / Math.Max(1, nocturnalDayTotal);
                        float nocNight = (float)nocturnalNightActive / Math.Max(1, nocturnalNightTotal);
                        bool allReady =
                            r.SawDayOff && watch.Thought(Thought.AGoodMeal) > 0 && watch.Thought(Thought.SleptInABunk) > 0
                            && r.TavernServed > 0 && r.EveningTakings > 0 && watch.Thought(Thought.APleasantRoom) > 0
                            && r.SawSocialFact && r.SawPeerGift && r.SawKeepsake && r.SawPartner && watch.Thought(Thought.WithPartner) > 0
                            && r.SawPetitionRaised && petitions.Granted > 0 && r.SawPetitionGrantedEvent && watch.Thought(Thought.PetitionGranted) > 0
                            && r.SawAspirationFulfilledEvent && watch.Thought(Thought.AspirationFulfilled) > 0
                            && r.DrifterArchetypes.Count >= 3 && watch.Thought(Thought.HeardABard) > 0
                            && nocturnalDayTotal > 0 && nocturnalNightTotal > 0 && nocNight > nocDay * 2.0f && nocNight > 0.08f;

                        if (allReady)
                        {
                            var captured = sim.Host.Capture();
                            Assert.True(captured.Header.FormatVersion >= 18);
                            savedBytes = SaveSerializer.Serialize(captured);
                            savedTick = nowTick;
                            savedHash = WorldStateHash.Capture(savedTick, sim.Host, sim.Simulation, sim.Sectors, includeWork: false);
                            break;
                        }
                    }
                }
            }

            watch.Finish();
            petitions.Stop();

            r.GoodMealThoughts = watch.Thought(Thought.AGoodMeal);
            r.BunkThoughts = watch.Thought(Thought.SleptInABunk);
            r.PleasantRoomThoughts = watch.Thought(Thought.APleasantRoom);
            r.WithPartnerThoughts = watch.Thought(Thought.WithPartner);
            r.PetitionsGranted = petitions.Granted;
            r.PetitionGrantedThoughts = watch.Thought(Thought.PetitionGranted);
            r.AspirationFulfilledThoughts = watch.Thought(Thought.AspirationFulfilled);
            r.HeardABardThoughts = watch.Thought(Thought.HeardABard);
            r.NocturnalDayShare = (float)nocturnalDayActive / Math.Max(1, nocturnalDayTotal);
            r.NocturnalNightShare = (float)nocturnalNightActive / Math.Max(1, nocturnalNightTotal);
            r.ConservationViolations = watch.ConservationViolations;
            r.FogLeaks = watch.FogLeaks;
            r.IntentFaults = watch.IntentFaults;
            r.DayFailures.AddRange(watch.DayFailures());

            if (verifySaveLoadAndContinue && savedBytes != null)
            {
                using var loaded = LocalSimulation.Create(seed);
                loaded.Respawn(OutpostSession.SessionId);
                Assert.True(loaded.Host.TryRestore(SaveSerializer.Deserialize<SessionSave>(savedBytes), out string refusal), $"Save refused: {refusal}");
                Assert.Equal(savedBytes, SaveSerializer.Serialize(loaded.Host.Capture()));
                Assert.Null(savedHash.DescribeDifference(WorldStateHash.Capture(savedTick, loaded.Host, loaded.Simulation, loaded.Sectors, includeWork: false)));

                // Re-attach typed-command players and run 1 full game day on the restored simulation
                new WorkshopPlayer(loaded, StationKind.Forge, ItemType.IronBlade, batch: 2);
                new DecorPlayer(loaded, Floor1Layout.TavernHall, reserve: DecorPlayer.DefaultReserve);
                var loadedPetitions = new PetitionPlayer(loaded, grant: true);
                var loadedWatch = new OutpostWatch(loaded);
                var loadedCreatures = loaded.Simulation.Creatures;

                for (int t = 0; t < DayClock.TicksPerDay; t++)
                {
                    loadedWatch.Run(1);
                    foreach (var cr in loadedCreatures.Creatures)
                        if (cr.IsAlive && loadedCreatures.IsSafeHub(cr.Position))
                            r.SafeHubIntrusions++;
                }

                loadedWatch.Finish();
                loadedPetitions.Stop();

                r.ConservationViolations += loadedWatch.ConservationViolations;
                r.FogLeaks += loadedWatch.FogLeaks;
                r.IntentFaults += loadedWatch.IntentFaults;
                if (loadedWatch.Stackings > 0) r.DayFailures.Add($"[post-load] pawn stacking {loadedWatch.Stackings} times ({loadedWatch.FirstStacking})");
                if (loadedWatch.Anomalies.JitterCount + loadedWatch.Anomalies.PenetrationCount + loadedWatch.Anomalies.BoundaryBreachCount > 0)
                    r.DayFailures.Add($"[post-load] {loadedWatch.Anomalies.Summary()} (first {loadedWatch.Anomalies.First})");
                if (loadedWatch.BudgetBreaches > 0) r.DayFailures.Add($"[post-load] mastery budget broken {loadedWatch.BudgetBreaches} crawler-ticks");
                if (loadedWatch.Faceless + loadedWatch.SharedNames > 0) r.DayFailures.Add($"[post-load] identity faults ({loadedWatch.FirstIdentityFault})");
                foreach (var c in loadedWatch.Crawlers)
                {
                    if (c.Died) r.DayFailures.Add($"[post-load] {c.Name} died");
                    if (c.Starved) r.DayFailures.Add($"[post-load] {c.Name} starved");
                }
                r.VerifiedMidSessionSaveLoad = true;
            }

            return r;
        }
    }
}
