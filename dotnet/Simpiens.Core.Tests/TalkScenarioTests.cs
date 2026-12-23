using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Simpiens.Cognition.Contracts;
using Simpiens.Cognition.Social;
using Simpiens.Core.Session;
using Simpiens.Core.Session.Layouts;
using Simpiens.Hosting;
using Simpiens.Narrative;
using Simpiens.Simulation;
using Simpiens.Simulation.Life;
using Simpiens.Simulation.Persistence;
using Simpiens.Simulation.Social;
using Simpiens.Testing.Environment;
using Xunit;

namespace Simpiens.Core.Tests
{
    /// <summary>
    /// Epic LIFE-2 Plan 1 (L4) social baseline measurements and live conversation scenarios.
    /// </summary>
    public sealed class TalkScenarioTests
    {
        private static readonly ulong Seed = ScenarioSeed.Or(1); // default until re-picked at Epic LIFE-2 Plan 2 (L5 personal goods & gifts: seeds 1..8 all pass; seed 1 topicalTalks=1534, all 7 bits, chemWarmth high=61.0 vs low=45.6)

        /// <summary>
        /// Epic LIFE-2 Plan 1 (L4.7) live Definition of Done: on the real outpost with nothing injected over three game days,
        /// residents seek peers and hold topical conversations across both the hearth and the Tavern Hall, exchange bounded
        /// spatial sightings via MapShare, learn persistent per-peer <see cref="KnownFact"/> flags, diverge in warmth by
        /// pair chemistry, and preserve all social bytes identically across a mid-session save and load.
        /// </summary>
        [Fact]
        public void ATalkTeachesSomething()
        {
            const int days = 3;
            long horizon = days * (long)DayClock.TicksPerDay;
            long saveTick = 2L * DayClock.TicksPerDay;

            var sim = LocalSimulation.Create(Seed);
            sim.Respawn(OutpostSession.SessionId);
            var watch = new OutpostWatch(sim);
            var events = new List<ChronicleEvent>(64);
            var topicsSeen = new HashSet<ConversationTopic>();
            var outcomesSeen = new HashSet<ConversationOutcome>();
            ulong lastEvent = 0;
            int totalTopicalTalks = 0, tavernTalks = 0, hearthTalks = 0, seekPeerTicks = 0;
            bool savedAndLoaded = false;

            try
            {
                while (sim.Clock.CurrentTick < horizon)
                {
                    watch.Run(1);
                    foreach (var crawler in sim.Host.CrawlerStates)
                    {
                        if (!crawler.IsDrifter && crawler.CurrentIntent is SeekPeerIntent)
                            seekPeerTicks++;
                    }

                    events.Clear();
                    sim.Chronicle.GetAllRecentEvents(events, 32);
                    for (int i = 0; i < events.Count; i++)
                    {
                        var e = events[i];
                        if (e.EventId <= lastEvent) continue;
                        if (e.EventType == ChronicleEventType.CampfireGossip
                            && ConversationTable.TryUnpackExtra(e.ExtraData, out var topic, out var outcome))
                        {
                            totalTopicalTalks++;
                            topicsSeen.Add(topic);
                            outcomesSeen.Add(outcome);

                            var nodeA = sim.Registry.GetEntity(e.ActorAId);
                            if (nodeA != null)
                            {
                                if (Floor1Layout.TavernHallFootprint.Contains(nodeA.Position))
                                    tavernTalks++;
                                else
                                    hearthTalks++;
                            }
                        }
                    }
                    for (int i = 0; i < events.Count; i++)
                        if (events[i].EventId > lastEvent) lastEvent = events[i].EventId;

                    if (!savedAndLoaded && sim.Clock.CurrentTick == saveTick)
                    {
                        var loaded = SaveAndVerifySocialRoundTrip(sim, Seed);
                        watch.Finish();
                        Assert.Equal(0, watch.ConservationViolations);
                        Assert.Equal(0, watch.IntentFaults);
                        var preFailures = watch.DayFailures();
                        Assert.True(preFailures.Count == 0, "Pre-save days failed:\n  " + string.Join("\n  ", preFailures));

                        sim.Dispose();
                        sim = loaded;
                        watch = new OutpostWatch(sim);
                        lastEvent = 0;
                        events.Clear();
                        sim.Chronicle.GetAllRecentEvents(events, 32);
                        for (int i = 0; i < events.Count; i++)
                            if (events[i].EventId > lastEvent) lastEvent = events[i].EventId;
                        savedAndLoaded = true;
                    }
                }

                watch.Finish();
                uint endTick = (uint)sim.Clock.CurrentTick;
                var residents = sim.Host.CrawlerStates.Where(c => !c.IsDrifter && c.Memory != null).ToList();
                var byId = residents.ToDictionary(c => c.AgentId);

                int pairsWithFacts = 0;
                KnownFact unionFacts = KnownFact.None;
                long highChemWarmthSum = 0, highChemCount = 0;
                long lowChemWarmthSum = 0, lowChemCount = 0;
                int totalSightings = 0;

                foreach (var a in residents)
                {
                    totalSightings += a.Memory.SpatialMemoryMap.Count;
                    foreach (var kvp in a.Memory.AffinityMap)
                    {
                        if (!byId.TryGetValue(kvp.Key, out var b)) continue;
                        var rec = a.Memory.GetAffinity(kvp.Key, endTick);
                        if (rec.KnownFacts != KnownFact.None)
                        {
                            pairsWithFacts++;
                            unionFacts |= rec.KnownFacts;
                        }
                        if (rec.HasKnownFact(KnownFact.ChemistryFelt))
                        {
                            float chem = PairChemistry.Score(Seed, a.AgentId, b.AgentId, a.Personality, b.Personality, a.Traits, b.Traits);
                            if (chem >= PairChemistry.EasyThreshold)
                            {
                                highChemWarmthSum += rec.Warmth;
                                highChemCount++;
                            }
                            else if (chem < 0f)
                            {
                                lowChemWarmthSum += rec.Warmth;
                                lowChemCount++;
                            }
                        }
                    }
                }

                double avgSightings = residents.Count > 0 ? (double)totalSightings / residents.Count : 0.0;
                double highChemMean = highChemCount > 0 ? (double)highChemWarmthSum / highChemCount : 0.0;
                double lowChemMean = lowChemCount > 0 ? (double)lowChemWarmthSum / lowChemCount : 0.0;

                int distinctFactBits = 0;
                byte rawFacts = (byte)unionFacts;
                while (rawFacts != 0) { distinctFactBits += rawFacts & 1; rawFacts >>= 1; }

                TestContext.Current.TestOutputHelper?.WriteLine(
                    $"seed {Seed}: topicalTalks={totalTopicalTalks} (hearth/other={hearthTalks}, tavern={tavernTalks}), " +
                    $"topics={topicsSeen.Count} [{string.Join(",", topicsSeen)}], outcomes={outcomesSeen.Count}, " +
                    $"seekPeerTicks={seekPeerTicks}, avgSightings={avgSightings:F1}, pairsWithFacts={pairsWithFacts} (bits={distinctFactBits}: {unionFacts}), " +
                    $"chemWarmth high={highChemMean:F1} (n={highChemCount}) vs low={lowChemMean:F1} (n={lowChemCount})");

                Assert.True(savedAndLoaded, "Mid-session save and load ran at day 2.");
                Assert.True(totalTopicalTalks >= 50, $"Expected rich topical talks across 3 days (actual {totalTopicalTalks}).");
                Assert.True(topicsSeen.Count >= 4, $"Expected at least 4 distinct conversation topics (actual {topicsSeen.Count}: {string.Join(", ", topicsSeen)}).");
                Assert.Contains(ConversationTopic.MapShare, topicsSeen);
                Assert.True(hearthTalks > 0 && tavernTalks > 0, $"Expected talks at both hearth/outpost ({hearthTalks}) and Tavern Hall ({tavernTalks}).");
                Assert.True(seekPeerTicks > 0, $"Expected crawlers to actively walk to peers via SeekPeerIntent (actual {seekPeerTicks}).");
                Assert.True(avgSightings >= 10.0, $"Expected bounded MapShare to spread map sightings (avg {avgSightings:F1}).");
                Assert.True(pairsWithFacts >= 20 && distinctFactBits >= 3, $"Expected residents to learn multiple social facts (pairs={pairsWithFacts}, bits={distinctFactBits}: {unionFacts}).");
                Assert.True(highChemCount > 0 && lowChemCount > 0 && highChemMean > lowChemMean,
                    $"Expected positive-chemistry pairs ({highChemMean:F1}, n={highChemCount}) to end warmer than negative-chemistry pairs ({lowChemMean:F1}, n={lowChemCount}).");
                Assert.Equal(0, watch.ConservationViolations);
                Assert.Equal(0, watch.IntentFaults);
                var postFailures = watch.DayFailures();
                Assert.True(postFailures.Count == 0, "Post-load days failed:\n  " + string.Join("\n  ", postFailures));
            }
            finally
            {
                sim.Dispose();
            }
        }

        private static LocalSimulation SaveAndVerifySocialRoundTrip(LocalSimulation played, ulong seed)
        {
            long tick = played.Clock.CurrentTick;
            var captured = played.Host.Capture();
            Assert.Equal(SessionSaveHeader.CurrentFormatVersion, captured.Header.FormatVersion);
            byte[] saved = SaveSerializer.Serialize(captured);
            var hashBefore = WorldStateHash.Capture(tick, played.Host, played.Simulation, played.Sectors, includeWork: false);

            var loaded = LocalSimulation.Create(seed);
            loaded.Respawn(OutpostSession.SessionId);
            Assert.True(loaded.Host.TryRestore(SaveSerializer.Deserialize<SessionSave>(saved), out string refusal), $"Save refused: {refusal}");
            Assert.Equal(saved, SaveSerializer.Serialize(loaded.Host.Capture()));
            Assert.Null(hashBefore.DescribeDifference(WorldStateHash.Capture(tick, loaded.Host, loaded.Simulation, loaded.Sectors, includeWork: false)));

            // Verify every crawler's per-peer KnownFacts, TalkFlags, and Stage round-tripped identically.
            var loadedById = loaded.Host.CrawlerStates.ToDictionary(c => c.AgentId);
            int verifiedWithSocialState = 0;
            foreach (var beforeCrawler in played.Host.CrawlerStates)
            {
                if (beforeCrawler.Memory == null) continue;
                var afterCrawler = loadedById[beforeCrawler.AgentId];
                Assert.Equal(beforeCrawler.Memory.AffinityMap.Count, afterCrawler.Memory.AffinityMap.Count);
                foreach (var kvp in beforeCrawler.Memory.AffinityMap)
                {
                    var recBefore = kvp.Value;
                    Assert.True(afterCrawler.Memory.AffinityMap.TryGetValue(kvp.Key, out var recAfter));
                    Assert.Equal(recBefore, recAfter);
                    if (recBefore.KnownFacts != KnownFact.None || recBefore.TalkFlags != 0)
                        verifiedWithSocialState++;
                }
            }
            Assert.True(verifiedWithSocialState >= 20, $"Expected persisted social bytes across at least 20 pairs (actual {verifiedWithSocialState}).");
            return loaded;
        }

        /// <summary>
        /// Phase 0 (L4.0) baseline &amp; post-L4 comparison across the 23 gate seeds over 3 game days:
        /// gossip/talk counts, companionship counts, spatial sightings per resident, affinity warmth/trust spread,
        /// known social facts, social hours/resident-day, SeeAFriend fulfilments, and chronicle lines/day.
        /// </summary>
        [Fact(Explicit = true)]
        public void MeasureSocialBaseline()
        {
            int days = int.TryParse(Environment.GetEnvironmentVariable("SIMPIENS_LIFE_DAYS"), out int d) ? d : 3;
            var seeds = OutpostWatch.GateSeeds;
            var tallies = new SocialTally[seeds.Length];
            Parallel.For(0, seeds.Length, new ParallelOptions { MaxDegreeOfParallelism = 8 },
                i => tallies[i] = MeasureSeed(seeds[i], days));

            long totalTalks = 0, totalComp = 0, totalChronicle = 0, totalSocialTicks = 0, totalResidentTicks = 0;
            long totalSightings = 0, totalResidents = 0, totalPairs = 0, totalKnownFacts = 0, totalSeeFriend = 0;
            long sumWarmth = 0, sumTrust = 0;
            int minWarmth = int.MaxValue, maxWarmth = int.MinValue;
            int minTrust = int.MaxValue, maxTrust = int.MinValue;

            foreach (var t in tallies)
            {
                totalTalks += t.Talks;
                totalComp += t.Companionship;
                totalChronicle += t.ChronicleLines;
                totalSocialTicks += t.SocialTicks;
                totalResidentTicks += t.ResidentTicks;
                totalSightings += t.EndSightings;
                totalResidents += t.EndResidents;
                totalPairs += t.EndPairs;
                totalKnownFacts += t.EndKnownFacts;
                totalSeeFriend += t.SeeFriendFulfilled;
                sumWarmth += t.SumWarmth;
                sumTrust += t.SumTrust;
                if (t.EndPairs > 0)
                {
                    if (t.MinWarmth < minWarmth) minWarmth = t.MinWarmth;
                    if (t.MaxWarmth > maxWarmth) maxWarmth = t.MaxWarmth;
                    if (t.MinTrust < minTrust) minTrust = t.MinTrust;
                    if (t.MaxTrust > maxTrust) maxTrust = t.MaxTrust;
                }
            }

            double seedDays = seeds.Length * (double)days;
            double socialHoursPerResidentDay = totalResidentTicks > 0 ? 24.0 * totalSocialTicks / totalResidentTicks : 0.0;
            double avgSightings = totalResidents > 0 ? (double)totalSightings / totalResidents : 0.0;
            double avgWarmth = totalPairs > 0 ? (double)sumWarmth / totalPairs : 0.0;
            double avgTrust = totalPairs > 0 ? (double)sumTrust / totalPairs : 0.0;

            var outHelper = TestContext.Current.TestOutputHelper;
            outHelper?.WriteLine($"=== Social baseline ({seeds.Length} gate seeds x {days} days) ===");
            outHelper?.WriteLine($"Talks/seed-day: {totalTalks / seedDays:F1} | Companionship/seed-day: {totalComp / seedDays:F1} | Chronicle/seed-day: {totalChronicle / seedDays:F1}");
            outHelper?.WriteLine($"Social hours/resident-day: {socialHoursPerResidentDay:F2}h | Avg sightings/resident (end): {avgSightings:F1} | SeeAFriend thoughts: {totalSeeFriend}");
            outHelper?.WriteLine($"Affinity (end, {totalPairs} directed pairs): Warmth mean {avgWarmth:F1} [{minWarmth}..{maxWarmth}] | Trust mean {avgTrust:F1} [{minTrust}..{maxTrust}] | KnownFact bits set: {totalKnownFacts}");
        }

        private sealed class SocialTally
        {
            public long Talks, Companionship, ChronicleLines, SocialTicks, ResidentTicks;
            public long EndSightings, EndResidents, EndPairs, EndKnownFacts, SeeFriendFulfilled;
            public long SumWarmth, SumTrust;
            public int MinWarmth = int.MaxValue, MaxWarmth = int.MinValue;
            public int MinTrust = int.MaxValue, MaxTrust = int.MinValue;
        }

        private static SocialTally MeasureSeed(ulong seed, int days)
        {
            using var sim = LocalSimulation.Create(seed);
            sim.Respawn(OutpostSession.SessionId);
            var watch = new OutpostWatch(sim);
            var tally = new SocialTally();
            var events = new List<ChronicleEvent>(64);
            ulong lastEvent = 0;
            long horizon = days * (long)DayClock.TicksPerDay;
            var seenSawFriend = new HashSet<(EntityId, uint)>();

            while (sim.Clock.CurrentTick < horizon)
            {
                watch.Run(1);
                foreach (var crawler in sim.Host.CrawlerStates)
                {
                    if (crawler.IsDrifter || crawler.IsDowned) continue;
                    tally.ResidentTicks++;
                    if (crawler.HasActivePlan && crawler.ActiveGoal != null && crawler.ActiveGoal.Family == Simpiens.Cognition.Planning.ActivityFamily.Social)
                        tally.SocialTicks++;
                    var life = crawler.Life;
                    for (int s = 0; s < CrawlerLife.ThoughtCapacity; s++)
                    {
                        var slot = life.ThoughtAt(s);
                        if ((Thought)slot.Thought == Thought.SawAFriend && seenSawFriend.Add((crawler.AgentId, slot.BegunAt)))
                            tally.SeeFriendFulfilled++;
                    }
                }

                events.Clear();
                sim.Chronicle.GetAllRecentEvents(events, 32);
                for (int i = 0; i < events.Count; i++)
                {
                    var e = events[i];
                    if (e.EventId <= lastEvent) continue;
                    tally.ChronicleLines++;
                    if (e.EventType == ChronicleEventType.CampfireGossip) tally.Talks++;
                    else if (e.EventType == ChronicleEventType.CampfireCompanionship) tally.Companionship++;
                }
                for (int i = 0; i < events.Count; i++)
                    if (events[i].EventId > lastEvent) lastEvent = events[i].EventId;
            }

            uint endTick = (uint)sim.Clock.CurrentTick;
            foreach (var crawler in sim.Host.CrawlerStates)
            {
                if (crawler.IsDrifter || crawler.Memory == null) continue;
                tally.EndResidents++;
                tally.EndSightings += crawler.Memory.SpatialMemoryMap.Count;
                foreach (var kvp in crawler.Memory.AffinityMap)
                {
                    if (kvp.Key == WorldRegistry.PlayerEntityId) continue;
                    var rec = crawler.Memory.GetAffinity(kvp.Key, endTick);
                    tally.EndPairs++;
                    tally.SumWarmth += rec.Warmth;
                    tally.SumTrust += rec.Trust;
                    if (rec.Warmth < tally.MinWarmth) tally.MinWarmth = rec.Warmth;
                    if (rec.Warmth > tally.MaxWarmth) tally.MaxWarmth = rec.Warmth;
                    if (rec.Trust < tally.MinTrust) tally.MinTrust = rec.Trust;
                    if (rec.Trust > tally.MaxTrust) tally.MaxTrust = rec.Trust;
                    byte facts = (byte)rec.KnownFacts;
                    while (facts != 0) { tally.EndKnownFacts += facts & 1; facts >>= 1; }
                }
            }
            return tally;
        }
    }
}
