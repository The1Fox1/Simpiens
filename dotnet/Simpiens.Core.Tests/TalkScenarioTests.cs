using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Simpiens.Cognition.Social;
using Simpiens.Core.Session;
using Simpiens.Hosting;
using Simpiens.Narrative;
using Simpiens.Simulation;
using Simpiens.Simulation.Life;
using Xunit;

namespace Simpiens.Core.Tests
{
    /// <summary>
    /// Epic LIFE-2 Plan 1 (L4) social baseline measurements and live conversation scenarios.
    /// </summary>
    public sealed class TalkScenarioTests
    {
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
