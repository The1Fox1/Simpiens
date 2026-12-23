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
    /// Gate-seed measurements for Epic LIFE-2 Plan 3 (L6.3): natural emergence of Friend, CloseFriend, Rival,
    /// Courting, Partner, ExPartner, Bereaved, and WithPartner thoughts across the 23 gate seeds over 7 game days.
    /// </summary>
    public class BondScenarioTests
    {
        /// <summary>
        /// Live DoD (Epic LIFE-2, L6.7): on the real outpost with nothing injected, two compatible residents talk,
        /// enter courtship, survive a mid-courtship byte-for-byte save/load at format 18, become Partners, share an
        /// evening earning <see cref="Thought.WithPartner"/>, and survive a post-partner save/load identically.
        /// </summary>
        [Fact]
        public void TwoCrawlersBecomePartners()
        {
            ulong seed = ScenarioSeed.Or(424242);
            using var sim = LocalSimulation.Create(seed);
            sim.Respawn(OutpostSession.SessionId);
            var watch = new OutpostWatch(sim);

            bool sawCourtSave = false;
            bool sawPartnerEvent = false;
            bool sawPartnerSave = false;
            EntityId pairA = default, pairB = default;
            ulong lastEvent = 0;
            var events = new List<ChronicleEvent>(64);
            long horizon = 7L * DayClock.TicksPerDay;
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
                    if (e.EventType == ChronicleEventType.PartnerFormed)
                    {
                        sawPartnerEvent = true;
                        pairA = e.ActorAId;
                        pairB = e.ActorBId;
                    }
                }
                for (int i = 0; i < events.Count; i++)
                    if (events[i].EventId > lastEvent) lastEvent = events[i].EventId;

                if (!sawCourtSave)
                {
                    var courting = sim.Host.CrawlerStates.FirstOrDefault(c => !c.IsDrifter && c.Life.IsCourting);
                    if (courting != null)
                    {
                        sawCourtSave = true;
                        VerifyByteIdenticalSaveLoad(sim, seed, courting.AgentId);
                    }
                }

                if (sawPartnerEvent && !sawPartnerSave)
                {
                    sawPartnerSave = true;
                    VerifyByteIdenticalSaveLoad(sim, seed, pairA);
                }

                if (stopAt == horizon && sawPartnerEvent && sawPartnerSave && watch.Thought(Thought.WithPartner) > 0)
                    stopAt = System.Math.Min(horizon, sim.Clock.CurrentTick + DayClock.TicksPerDay);
            }

            watch.Finish();
            Assert.True(sawCourtSave, "A resident pair entered Courting and survived a byte-for-byte save/load.");
            Assert.True(sawPartnerEvent, "A PartnerFormed chronicle event fired naturally on the outpost.");
            Assert.True(watch.Thought(Thought.WithPartner) > 0, "Partners shared an evening earning WithPartner.");
            Assert.Equal(0, watch.ConservationViolations);
            Assert.Equal(0, watch.IntentFaults);
            var failures = watch.DayFailures();
            Assert.True(failures.Count == 0, "The days failed:\n  " + string.Join("\n  ", failures));

            var pa = sim.Host.CrawlerStates.First(c => c.AgentId == pairA);
            var pb = sim.Host.CrawlerStates.First(c => c.AgentId == pairB);
            Assert.True(pa.Life.HasPartner && pb.Life.HasPartner && pa.Life.PartnerId == pairB && pb.Life.PartnerId == pairA,
                "Partner link is strictly symmetrical on both crawlers.");
        }

        private static void VerifyByteIdenticalSaveLoad(LocalSimulation source, ulong seed, EntityId checkAgentId)
        {
            long tick = source.Clock.CurrentTick;
            byte[] saved = Simpiens.Simulation.Persistence.SaveSerializer.Serialize(source.Host.Capture());
            var hash = Simpiens.Testing.Environment.WorldStateHash.Capture(tick, source.Host, source.Simulation, source.Sectors, includeWork: false);
            using var loaded = LocalSimulation.Create(seed);
            loaded.Respawn(OutpostSession.SessionId);
            Assert.True(loaded.Host.TryRestore(Simpiens.Simulation.Persistence.SaveSerializer.Deserialize<Simpiens.Simulation.Persistence.SessionSave>(saved), out string refusal),
                $"Save refused: {refusal}");
            Assert.Equal(saved, Simpiens.Simulation.Persistence.SaveSerializer.Serialize(loaded.Host.Capture()));
            Assert.Null(hash.DescribeDifference(Simpiens.Testing.Environment.WorldStateHash.Capture(tick, loaded.Host, loaded.Simulation, loaded.Sectors, includeWork: false)));
            var before = source.Host.CrawlerStates.First(c => c.AgentId == checkAgentId);
            var after = loaded.Host.CrawlerStates.First(c => c.AgentId == checkAgentId);
            Assert.Equal(before.Life, after.Life);
        }

        [Fact(Explicit = true)]
        public void MeasureBondsOnTheGateSeeds()
        {
            int days = int.TryParse(Environment.GetEnvironmentVariable("SIMPIENS_LIFE_DAYS"), out int d) ? d : 7;
            ulong[] seeds = ParseSeeds(Environment.GetEnvironmentVariable("SIMPIENS_SEEDS")) ?? OutpostWatch.GateSeeds;
            var lines = new string[seeds.Length];

            int seedsWithFriend = 0, seedsWithClose = 0, seedsWithRival = 0, seedsWithCourting = 0, seedsWithPartner = 0, seedsHold = 0;
            int totalDay1Partners = 0;
            long totalFriend = 0, totalClose = 0, totalRival = 0, totalCourting = 0, totalPartner = 0, totalEx = 0, totalBereaved = 0;
            long totalPartnerFormed = 0, totalBondChanged = 0, totalBondChangedNotable = 0, totalPartnerEnded = 0, totalWithPartner = 0;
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
                int day1Partners = 0;
                bool checkedDay1 = false;
                int partnerFormed = 0, bondChanged = 0, bondChangedNotable = 0, partnerEnded = 0;

                while (sim.Clock.CurrentTick < horizon)
                {
                    watch.Run(1);
                    if (!checkedDay1 && sim.Clock.CurrentTick >= DayClock.TicksPerDay)
                    {
                        checkedDay1 = true;
                        int p = 0;
                        foreach (var c in sim.Host.CrawlerStates)
                            if (!c.IsDrifter && c.Life.HasPartner) p++;
                        day1Partners = p / 2;
                    }

                    events.Clear();
                    sim.Chronicle.GetAllRecentEvents(events, 64);
                    for (int eIdx = 0; eIdx < events.Count; eIdx++)
                    {
                        var e = events[eIdx];
                        if (e.EventId <= lastEvent) continue;
                        if (e.EventType == ChronicleEventType.PartnerFormed) partnerFormed++;
                        else if (e.EventType == ChronicleEventType.BondChanged)
                        {
                            bondChanged++;
                            if (e.Intensity >= ChronicleIntensity.Notable) bondChangedNotable++;
                        }
                        else if (e.EventType == ChronicleEventType.PartnerEnded) partnerEnded++;
                    }
                    for (int eIdx = 0; eIdx < events.Count; eIdx++)
                        if (events[eIdx].EventId > lastEvent) lastEvent = events[eIdx].EventId;
                }

                watch.Finish();
                uint endTick = (uint)sim.Clock.CurrentTick;
                var residents = sim.Host.CrawlerStates.Where(c => !c.IsDrifter && !c.HasLeft).ToList();
                int friend = 0, close = 0, rival = 0, courting = 0, partner = 0, ex = 0, bereaved = 0;

                for (int a = 0; a < residents.Count; a++)
                {
                    var ca = residents[a];
                    if (ca.Memory == null) continue;
                    for (int b = a + 1; b < residents.Count; b++)
                    {
                        var cb = residents[b];
                        var stage = ca.Memory.GetAffinity(cb.AgentId, endTick).Stage;
                        switch (stage)
                        {
                            case BondStage.Friend: friend++; break;
                            case BondStage.CloseFriend: close++; break;
                            case BondStage.Rival: rival++; break;
                            case BondStage.Courting: courting++; break;
                            case BondStage.Partner: partner++; break;
                            case BondStage.ExPartner: ex++; break;
                            case BondStage.Bereaved: bereaved++; break;
                        }
                    }
                }

                int withPartner = watch.Thought(Thought.WithPartner);
                var failures = watch.DayFailures();
                bool holds = failures.Count == 0 && watch.ConservationViolations == 0 && watch.IntentFaults == 0;

                lines[i] = $"seed {seed}: d1P={day1Partners} | F={friend} CF={close} R={rival} C={courting} P={partner} Ex={ex} B={bereaved} | ev(formed={partnerFormed},chg={bondChanged}/{bondChangedNotable}n,end={partnerEnded}) withP={withPartner}; days {(holds ? "hold" : "FAIL: " + string.Join("; ", failures))}";

                lock (gate)
                {
                    totalDay1Partners += day1Partners;
                    totalFriend += friend;
                    totalClose += close;
                    totalRival += rival;
                    totalCourting += courting;
                    totalPartner += partner;
                    totalEx += ex;
                    totalBereaved += bereaved;
                    totalPartnerFormed += partnerFormed;
                    totalBondChanged += bondChanged;
                    totalBondChangedNotable += bondChangedNotable;
                    totalPartnerEnded += partnerEnded;
                    totalWithPartner += withPartner;
                    if (friend > 0 || close > 0) seedsWithFriend++;
                    if (close > 0) seedsWithClose++;
                    if (rival > 0) seedsWithRival++;
                    if (courting > 0 || partner > 0) seedsWithCourting++;
                    if (partner > 0) seedsWithPartner++;
                    if (holds) seedsHold++;
                }
            });

            var outHelper = TestContext.Current.TestOutputHelper;
            foreach (var line in lines)
            {
                outHelper?.WriteLine(line);
                Console.WriteLine(line);
            }
            string summary =
                $"of {seeds.Length} seeds over {days}d: d1Partners={totalDay1Partners}, withFriend={seedsWithFriend}, withClose={seedsWithClose}, withRival={seedsWithRival}, withCourtOrPartner={seedsWithCourting}, withPartner={seedsWithPartner}, daysHold={seedsHold} | " +
                $"totals: F={totalFriend} CF={totalClose} R={totalRival} C={totalCourting} P={totalPartner} Ex={totalEx} B={totalBereaved} | formed={totalPartnerFormed} chg={totalBondChanged}/{totalBondChangedNotable}n end={totalPartnerEnded} withPartnerThoughts={totalWithPartner}";
            outHelper?.WriteLine(summary);
            Console.WriteLine(summary);
        }

        private static ulong[] ParseSeeds(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            return raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(ulong.Parse)
                .ToArray();
        }
    }
}
