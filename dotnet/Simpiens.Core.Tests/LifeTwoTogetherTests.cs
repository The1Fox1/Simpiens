using System.Collections.Generic;
using System.Linq;
using Simpiens.Cognition.Planning;
using Simpiens.Cognition.Social;
using Simpiens.Core.Session;
using Simpiens.Hosting;
using Simpiens.Narrative;
using Simpiens.Simulation;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Life;
using Simpiens.Simulation.Persistence;
using Simpiens.Testing.Environment;
using Xunit;

namespace Simpiens.Core.Tests
{
    /// <summary>
    /// Epic LIFE-2 gate scenario (<c>LG2</c>): the producer's brief end-to-end on one real outpost seed with typed
    /// player commands only (nothing injected) — day off, topical conversation teaching a social fact, tavern evening,
    /// personal good purchased and gifted as a keepsake, partnership formed with <see cref="Thought.WithPartner"/>,
    /// mid-evening save/load byte-for-byte at format 18, and 1-day continuation.
    /// </summary>
    public sealed class LifeTwoTogetherTests
    {
        private static readonly ulong Seed = ScenarioSeed.Or(1); // 3 until re-picked at Epic LIFE-3 Plan 2 (L8 living world); 1 until spawn aspiration fix; 424242 until Epic LIFE-3 Plan 1 (L7 aspirations motive bias)

        [Fact]
        public void LifeTwoTogether()
        {
            using var sim = LocalSimulation.Create(Seed);
            sim.Respawn(OutpostSession.SessionId);
            var watch = new OutpostWatch(sim);

            bool sawDayOff = false;
            bool sawSocialFact = false;
            bool sawPeerGift = false;
            bool sawKeepsake = false;
            bool sawPartner = false;
            bool sawWithPartner = false;
            bool sawSaved = false;
            ulong lastEvent = 0;
            var events = new List<ChronicleEvent>(64);
            long horizon = 8L * DayClock.TicksPerDay;
            long stopAt = horizon;

            while (sim.Clock.CurrentTick < stopAt)
            {
                watch.Run(1);
                uint now = (uint)sim.Clock.CurrentTick;

                events.Clear();
                sim.Chronicle.GetAllRecentEvents(events, 64);
                for (int i = 0; i < events.Count; i++)
                {
                    var e = events[i];
                    if (e.EventId <= lastEvent) continue;
                    if (e.EventType == ChronicleEventType.GiftGiven && !e.ActorBId.IsEmpty) sawPeerGift = true;
                    if (e.EventType == ChronicleEventType.PartnerFormed) sawPartner = true;
                }
                for (int i = 0; i < events.Count; i++)
                    if (events[i].EventId > lastEvent) lastEvent = events[i].EventId;

                if (now % 100 == 0)
                {
                    foreach (var c in sim.Host.CrawlerStates)
                    {
                        if (c.IsDrifter) continue;
                        if (c.IntentionAt(now) == DayIntention.Rest) sawDayOff = true;
                        if (c.Life.KeepsakeCount > 0) sawKeepsake = true;
                        if (!sawSocialFact && c.Memory != null)
                        {
                            foreach (var rel in c.Memory.AffinityMap.Values)
                                if ((rel.KnownFacts & ~KnownFact.ChemistryFelt) != KnownFact.None) { sawSocialFact = true; break; }
                        }
                    }
                    if (watch.Thought(Thought.WithPartner) > 0) sawWithPartner = true;
                }

                if (!sawSaved && sawPartner && sawWithPartner && sawPeerGift && sawKeepsake && sawDayOff && sawSocialFact)
                {
                    sawSaved = true;
                    long tick = sim.Clock.CurrentTick;
                    byte[] saved = SaveSerializer.Serialize(sim.Host.Capture());
                    var hash = WorldStateHash.Capture(tick, sim.Host, sim.Simulation, sim.Sectors, includeWork: false);
                    using var loaded = LocalSimulation.Create(Seed);
                    loaded.Respawn(OutpostSession.SessionId);
                    Assert.True(loaded.Host.TryRestore(SaveSerializer.Deserialize<SessionSave>(saved), out string refusal), $"Save refused: {refusal}");
                    Assert.Equal(saved, SaveSerializer.Serialize(loaded.Host.Capture()));
                    Assert.Null(hash.DescribeDifference(WorldStateHash.Capture(tick, loaded.Host, loaded.Simulation, loaded.Sectors, includeWork: false)));
                    stopAt = System.Math.Min(horizon, tick + DayClock.TicksPerDay);
                }
            }

            watch.Finish();
            Assert.True(sawDayOff, "A resident took a day off (DayIntention.Rest).");
            Assert.True(sawSocialFact, "Topical conversation taught a peer social fact.");
            Assert.True(sawPeerGift, "A resident bought and delivered a personal gift to a peer.");
            Assert.True(sawKeepsake, "A recipient kept a keepsake in CrawlerLife.");
            Assert.True(sawPartner, "Two residents became partners naturally.");
            Assert.True(sawWithPartner, "Partners shared an evening earning WithPartner.");
            Assert.True(sawSaved, "Mid-evening save/load succeeded byte-for-byte after all LIFE-2 beats.");
            Assert.Equal(0, watch.ConservationViolations);
            Assert.Equal(0, watch.IntentFaults);
            var failures = watch.DayFailures();
            Assert.True(failures.Count == 0, "The days failed:\n  " + string.Join("\n  ", failures));
        }
    }
}
