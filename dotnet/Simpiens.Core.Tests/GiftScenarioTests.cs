using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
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
    /// Epic LIFE-2 Plan 2 (L5.7) live Definition of Done and gate-seed measurements for personal goods,
    /// taste discovery, thoughtful gifting, keepsakes, and friendly tavern dice wagers.
    /// </summary>
    public sealed class GiftScenarioTests
    {
        /// <summary>
        /// Gate seed 2 (measured across all 23 gate seeds over 7 days, <see cref="MeasureGiftingOnTheGateSeeds"/>):
        /// thoughtful known-taste loved gifts with keepsakes emerge on 21/23 seeds, dice wagers on 23/23, and days hold on 23/23.
        /// </summary>
        private static readonly ulong Seed = ScenarioSeed.Or(2);

        /// <summary>
        /// L5.7 live Definition of Done: on the real outpost with nothing injected, residents learn peers' tastes via L4 talks,
        /// buy personal goods from the stall using spare gold above the safety floor, walk to warm peers and deliver matching
        /// loved gifts stored as keepsakes in <see cref="CrawlerLife"/>, stake friendly conserved 2g wagers at tavern dice,
        /// and preserve all taste and keepsake bytes identically across a mid-session save and load.
        /// </summary>
        [Fact]
        public void AGiftFromTheHeart()
        {
            const int days = 7;
            long horizon = days * (long)DayClock.TicksPerDay;

            var sim = LocalSimulation.Create(Seed);
            sim.Respawn(OutpostSession.SessionId);
            var watch = new OutpostWatch(sim);
            var events = new List<ChronicleEvent>(64);
            ulong lastEvent = 0;

            int peerGifts = 0, lovedGifts = 0, knownTasteLovedGifts = 0, selfTreats = 0;
            bool savedAndLoaded = false;

            try
            {
                while (sim.Clock.CurrentTick < horizon)
                {
                    watch.Run(1);

                    events.Clear();
                    sim.Chronicle.GetAllRecentEvents(events, 32);
                    for (int i = 0; i < events.Count; i++)
                    {
                        var e = events[i];
                        if (e.EventId <= lastEvent) continue;
                        if (e.EventType != ChronicleEventType.GiftGiven) continue;

                        if (e.ActorBId.IsEmpty)
                        {
                            selfTreats++;
                            continue;
                        }

                        peerGifts++;
                        if (GiftTargeting.TryUnpackGiftExtra(e.ExtraData, out _, out var reaction) && reaction == GiftReaction.Loved)
                        {
                            lovedGifts++;
                            var giver = sim.Host.CrawlerStates.FirstOrDefault(c => c.AgentId == e.ActorAId);
                            if (giver?.Memory != null && giver.Memory.GetAffinity(e.ActorBId, (uint)sim.Clock.CurrentTick).HasKnownFact(KnownFact.Taste))
                                knownTasteLovedGifts++;
                        }
                    }
                    for (int i = 0; i < events.Count; i++)
                        if (events[i].EventId > lastEvent) lastEvent = events[i].EventId;

                    // Save & load once a loved gift keepsake is on record (and continue playing at least one more day)
                    if (!savedAndLoaded && knownTasteLovedGifts > 0 && sim.Clock.CurrentTick < horizon - DayClock.TicksPerDay / 2)
                    {
                        var loaded = SaveAndVerifyTasteAndKeepsakesRoundTrip(sim, Seed);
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

                int keepsakesHeld = 0;
                int residentsWithTastes = 0;
                foreach (var c in sim.Host.CrawlerStates)
                {
                    if (c.IsDrifter) continue;
                    var life = c.Life;
                    if (life.TasteLike != TasteTag.None && life.TasteDislike != TasteTag.None) residentsWithTastes++;
                    for (int k = 0; k < CrawlerLife.KeepsakeCapacity; k++)
                        if (!life.KeepsakeAt(k).IsEmpty) keepsakesHeld++;
                }

                int lovedThoughts = watch.Thought(Thought.LovedGift);
                int diceWins = watch.Thought(Thought.WonAtDice);
                uint personalSink = sim.Simulation.EconomyLedger.GetSinkTotal(SupplyService.PersonalSinkName);

                TestContext.Current.TestOutputHelper?.WriteLine(
                    $"seed {Seed}: peerGifts={peerGifts} (loved={lovedGifts}, knownTasteLoved={knownTasteLovedGifts}), selfTreats={selfTreats}, " +
                    $"keepsakes={keepsakesHeld}, residentsWithTastes={residentsWithTastes}, lovedThoughts={lovedThoughts}, diceWins={diceWins}, personalSink={personalSink}g, saved={savedAndLoaded}");

                Assert.True(residentsWithTastes >= 12, $"All residents draw personal tastes at spawn (actual {residentsWithTastes}).");
                Assert.True(personalSink > 0, $"Caravan stocked personal goods through PersonalWholesale sink (actual {personalSink}g).");
                Assert.True(peerGifts > 0 && lovedGifts > 0 && knownTasteLovedGifts > 0,
                    $"Expected a resident to learn a peer's taste and deliver a matching loved gift (peerGifts={peerGifts}, loved={lovedGifts}, knownTasteLoved={knownTasteLovedGifts}).");
                Assert.True(keepsakesHeld > 0, $"Recipient kept at least one loved gift as a keepsake (actual {keepsakesHeld}).");
                Assert.True(diceWins > 0, $"Residents staked and resolved friendly 2g tavern dice wagers (actual {diceWins}).");
                Assert.True(savedAndLoaded, "Mid-session save and load ran with a keepsake on record.");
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

        private static LocalSimulation SaveAndVerifyTasteAndKeepsakesRoundTrip(LocalSimulation played, ulong seed)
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

            var loadedById = loaded.Host.CrawlerStates.ToDictionary(c => c.AgentId);
            int keepsakesVerified = 0;
            foreach (var before in played.Host.CrawlerStates)
            {
                if (before.IsDrifter) continue;
                var after = loadedById[before.AgentId];
                Assert.Equal(before.Life.TasteLike, after.Life.TasteLike);
                Assert.Equal(before.Life.TasteDislike, after.Life.TasteDislike);
                for (int k = 0; k < CrawlerLife.KeepsakeCapacity; k++)
                {
                    var kb = before.Life.KeepsakeAt(k);
                    var ka = after.Life.KeepsakeAt(k);
                    Assert.Equal(kb, ka);
                    if (!kb.IsEmpty) keepsakesVerified++;
                }
            }
            Assert.True(keepsakesVerified > 0, "At least one occupied keepsake slot survived save and load identically.");
            return loaded;
        }

        /// <summary>
        /// Measures personal goods shopping, thoughtful peer gifting, keepsakes, self-treats, and tavern dice wagers
        /// across all 23 gate seeds over 7 game days (explicit, 8 in parallel).
        /// </summary>
        [Fact(Explicit = true)]
        public void MeasureGiftingOnTheGateSeeds()
        {
            int days = int.TryParse(Environment.GetEnvironmentVariable("SIMPIENS_LIFE_DAYS"), out int d) ? d : 7;
            var seeds = OutpostWatch.GateSeeds;
            var lines = new string[seeds.Length];
            int seedsWithPeerGift = 0, seedsWithLovedGift = 0, seedsWithKnownLoved = 0, seedsWithWager = 0, seedsHold = 0, seedsAll = 0;
            long totalPeer = 0, totalLoved = 0, totalSelf = 0, totalKeepsakes = 0, totalWagers = 0;
            object gate = new object();

            Parallel.For(0, seeds.Length, new ParallelOptions { MaxDegreeOfParallelism = 8 }, i =>
            {
                ulong seed = seeds[i];
                using var sim = LocalSimulation.Create(seed);
                sim.Respawn(OutpostSession.SessionId);
                var watch = new OutpostWatch(sim);
                var events = new List<ChronicleEvent>(64);
                ulong lastEvent = 0;
                long horizon = days * (long)DayClock.TicksPerDay;
                int peer = 0, loved = 0, knownLoved = 0, self = 0;

                while (sim.Clock.CurrentTick < horizon)
                {
                    watch.Run(1);
                    events.Clear();
                    sim.Chronicle.GetAllRecentEvents(events, 32);
                    for (int eIdx = 0; eIdx < events.Count; eIdx++)
                    {
                        var e = events[eIdx];
                        if (e.EventId <= lastEvent) continue;
                        if (e.EventType != ChronicleEventType.GiftGiven) continue;
                        if (e.ActorBId.IsEmpty) { self++; continue; }
                        peer++;
                        if (GiftTargeting.TryUnpackGiftExtra(e.ExtraData, out _, out var r) && r == GiftReaction.Loved)
                        {
                            loved++;
                            var giver = sim.Host.CrawlerStates.FirstOrDefault(c => c.AgentId == e.ActorAId);
                            if (giver?.Memory != null && giver.Memory.GetAffinity(e.ActorBId, (uint)sim.Clock.CurrentTick).HasKnownFact(KnownFact.Taste))
                                knownLoved++;
                        }
                    }
                    for (int eIdx = 0; eIdx < events.Count; eIdx++)
                        if (events[eIdx].EventId > lastEvent) lastEvent = events[eIdx].EventId;
                }

                watch.Finish();
                int keepsakes = 0;
                foreach (var c in sim.Host.CrawlerStates)
                {
                    if (c.IsDrifter) continue;
                    for (int k = 0; k < CrawlerLife.KeepsakeCapacity; k++)
                        if (!c.Life.KeepsakeAt(k).IsEmpty) keepsakes++;
                }
                int wagers = watch.Thought(Thought.WonAtDice);
                var failures = watch.DayFailures();
                bool holds = failures.Count == 0 && watch.ConservationViolations == 0 && watch.IntentFaults == 0;
                uint personalSink = sim.Simulation.EconomyLedger.GetSinkTotal(SupplyService.PersonalSinkName);

                lines[i] = $"seed {seed}: peer={peer} (loved={loved}, knownLoved={knownLoved}), self={self}, keepsakes={keepsakes}, diceWins={wagers}, sink={personalSink}g; days {(holds ? "hold" : "FAIL: " + string.Join("; ", failures))}";

                lock (gate)
                {
                    totalPeer += peer;
                    totalLoved += loved;
                    totalSelf += self;
                    totalKeepsakes += keepsakes;
                    totalWagers += wagers;
                    if (peer > 0) seedsWithPeerGift++;
                    if (loved > 0) seedsWithLovedGift++;
                    if (knownLoved > 0) seedsWithKnownLoved++;
                    if (wagers > 0) seedsWithWager++;
                    if (holds) seedsHold++;
                    if (holds && knownLoved > 0 && keepsakes > 0) seedsAll++;
                }
            });

            var outHelper = TestContext.Current.TestOutputHelper;
            foreach (var line in lines) outHelper?.WriteLine(line);
            outHelper?.WriteLine(
                $"of {seeds.Length} seeds over {days}d: peerGift={seedsWithPeerGift}, loved={seedsWithLovedGift}, knownTasteLoved={seedsWithKnownLoved}, diceWager={seedsWithWager}, daysHold={seedsHold}, ALL={seedsAll} | " +
                $"totals: peer={totalPeer}, loved={totalLoved}, self={totalSelf}, keepsakes={totalKeepsakes}, diceWins={totalWagers}");
        }
    }
}
