using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Simpiens.Cognition;
using Simpiens.Cognition.Contracts;
using Simpiens.Core.Session;
using Simpiens.Core.Session.Layouts;
using Simpiens.Entities;
using Simpiens.Hosting;
using Simpiens.Simulation;
using Simpiens.Simulation.Items;
using Simpiens.Simulation.Life;
using Simpiens.Simulation.Persistence;
using Simpiens.Simulation.Places;
using Simpiens.Simulation.Skills;
using Simpiens.Testing.Environment;
using Xunit;

namespace Simpiens.Core.Tests
{
    /// <summary>
    /// Epic PLACES plan 4's gate scenario (G.1, D12): every beat of the epic together on one seed, live on the real outpost
    /// with nothing injected (only <see cref="DecorPlayer"/> and <see cref="GuildPlayer"/> acting through commands):
    /// <list type="bullet">
    /// <item>the innkeeper's tavern staffed (owner, server at the bar, cook at the kitchen), kitchen and barrel built, cooking
    /// stew, brewing ale and serving both in the evening;</item>
    /// <item>decorated by the player into a pleasant room whose guests think "A pleasant room";</item>
    /// <item>the yard's training dummies built and drilled concurrently, strictly one crawler to a dummy.</item>
    /// </list>
    /// Saved mid-evening with every beat on record, loaded byte for byte to the same world hash, and played on for a game day.
    /// </summary>
    public sealed class PlacesTogetherTests
    {
        private const long Horizon = 10 * DayClock.TicksPerDay;

        /// <summary>
        /// Gate seed 424242 (measured across all 23 gate seeds over 10 days, <see cref="MeasurePlacesTogetherOnTheGateSeeds"/>):
        /// staffed 23/23, decorated 23/23, cooked+served 23/23, pleasant thoughts 23/23, dummies drilled 23/23, exclusive
        /// dummies 23/23; all beats with days held on 22/23. On 424242: server &amp; cook hired, 10 kitchen makes, 3 barrel
        /// batches, 32 served (248g), 3 decor buys (180g, beauty 5), 40 pleasant thoughts, 3 dummies built/used by 4 drillers (860 lots).
        /// </summary>
        private static readonly ulong Seed = ScenarioSeed.Or(OutpostWatch.GateSeeds[0]);

        [Fact]
        public void PlacesTogether()
        {
            using var sim = LocalSimulation.Create(Seed);
            sim.Respawn(OutpostSession.SessionId);
            var players = Players(sim);
            var run = Play(sim, players, Horizon, untilAll: true);
            var watch = run.Watch;
            TestContext.Current.TestOutputHelper?.WriteLine($"seed {Seed} at t{sim.Clock.CurrentTick}: {run}\n{watch.Report()}");

            Assert.True(run.Owner != default, $"The tavern had its innkeeper ({run}).");
            Assert.True(run.ServerHired && run.CookHired && run.KitchenBuilt && run.BarrelBuilt, $"Tavern staffed and fitted out ({run}).");
            Assert.True(run.DecorBought >= 1 && run.DecorSink > 0 && run.FinalBeauty >= PlaceRules.Pleasant, $"Tavern decorated to pleasant ({run}).");
            Assert.True(run.KitchenMade >= 1 && run.BarrelMade >= 1 && run.Served >= 3 && run.EveningTakings > 0, $"Tavern cooked, brewed, and served in the evening ({run}).");
            Assert.True(run.PleasantThoughts > 0, $"Guests thought 'A pleasant room' ({run}).");
            Assert.Equal(3, run.DummiesBuilt);
            Assert.True(run.DummiesUsed.Count >= 2 && run.YardLots > 0 && run.Drillers.Count >= 1, $"Yard dummies built and drilled ({run}).");
            Assert.Equal(0, run.SharedDummyTicks);
            Assert.Equal(0, run.NonDummyDrills);
            Assert.Equal(0, watch.ConservationViolations);
            Assert.Equal(0, watch.IntentFaults);
            var failures = watch.DayFailures();
            Assert.True(failures.Count == 0, "The days failed:\n  " + string.Join("\n  ", failures));

            // Save mid-evening with every beat on record, restore byte-for-byte to the same world hash, and play on for a day
            int hourAtSave = DayClock.HourOfDay(sim.Clock.CurrentTick);
            Assert.True(hourAtSave >= 18 || hourAtSave < 2, $"Saved mid-evening (hour {hourAtSave}).");

            long tick = sim.Clock.CurrentTick;
            byte[] saved = SaveSerializer.Serialize(sim.Host.Capture());
            var hash = WorldStateHash.Capture(tick, sim.Host, sim.Simulation, sim.Sectors, includeWork: false);

            using var loaded = LocalSimulation.Create(Seed);
            loaded.Respawn(OutpostSession.SessionId);
            Assert.True(loaded.Host.TryRestore(SaveSerializer.Deserialize<SessionSave>(saved), out string refusal), $"The save was refused: {refusal}");
            Assert.Equal(saved, SaveSerializer.Serialize(loaded.Host.Capture()));
            Assert.Null(hash.DescribeDifference(WorldStateHash.Capture(tick, loaded.Host, loaded.Simulation, loaded.Sectors, includeWork: false)));
            Assert.Equal(run.Owner, loaded.Simulation.Businesses[0].Owner);
            Assert.True(loaded.Simulation.Decor.BeautyOf(run.TavernBuilding) >= PlaceRules.Pleasant, "Loaded tavern kept its pleasant beauty.");
            Assert.Equal(run.DummiesBuilt, CountBuiltDummies(loaded));

            Players(loaded);
            int servedAfter = 0, drilledAfter = 0;
            loaded.Simulation.Served += (_, _, _) => servedAfter++;
            loaded.Simulation.Practised += (_, _, _, source) => { if (source.Kind == PracticeKind.Yard) drilledAfter++; };
            var after = new OutpostWatch(loaded);
            after.Run(DayClock.TicksPerDay);
            after.Finish();
            Assert.Equal(0, after.ConservationViolations);
            Assert.Equal(0, after.IntentFaults);
            Assert.True(servedAfter > 0 || drilledAfter > 0, $"Outpost played on after load (served {servedAfter}, yard lots {drilledAfter}).");
        }

        /// <summary>Measures every gate beat over 10 days across all 23 gate seeds (explicit, 8 in parallel).</summary>
        [Fact(Explicit = true)]
        public void MeasurePlacesTogetherOnTheGateSeeds()
        {
            var seeds = Environment.GetEnvironmentVariable("SIMPIENS_SEEDS") is string list && list.Length > 0
                ? list.Split(',').Select(ulong.Parse).ToArray() : OutpostWatch.GateSeeds;
            var lines = new string[seeds.Length];
            int staffed = 0, decorated = 0, cookedServed = 0, thoughts = 0, yard = 0, cleanDummies = 0, allHold = 0;
            object gate = new object();

            Parallel.For(0, seeds.Length, new ParallelOptions { MaxDegreeOfParallelism = 8 }, i =>
            {
                ulong seed = seeds[i];
                using var sim = LocalSimulation.Create(seed);
                sim.Respawn(OutpostSession.SessionId);
                var players = Players(sim);
                var run = Play(sim, players, Horizon, untilAll: false);
                var failures = run.Watch.DayFailures();
                bool daysHold = failures.Count == 0 && run.Watch.ConservationViolations == 0 && run.Watch.IntentFaults == 0;
                bool pass = run.AllBeats && daysHold;

                lock (gate)
                {
                    if (run.Owner != default && run.ServerHired && run.CookHired && run.KitchenBuilt && run.BarrelBuilt) staffed++;
                    if (run.DecorBought >= 1 && run.DecorSink > 0 && run.FinalBeauty >= PlaceRules.Pleasant) decorated++;
                    if (run.KitchenMade >= 1 && run.BarrelMade >= 1 && run.Served >= 3 && run.EveningTakings > 0) cookedServed++;
                    if (run.PleasantThoughts > 0) thoughts++;
                    if (run.DummiesBuilt == 3 && run.DummiesUsed.Count >= 2 && run.YardLots > 0 && run.Drillers.Count >= 1) yard++;
                    if (run.SharedDummyTicks == 0 && run.NonDummyDrills == 0) cleanDummies++;
                    if (pass) allHold++;
                }

                lines[i] = $"seed {seed}: {run}; days {(daysHold ? "hold" : "FAIL: " + string.Join("; ", failures))}; all={pass}";
            });

            foreach (var line in lines) TestContext.Current.TestOutputHelper?.WriteLine(line);
            TestContext.Current.TestOutputHelper?.WriteLine(
                $"of {seeds.Length} seeds in {Horizon / DayClock.TicksPerDay} days: staffed {staffed}, decorated {decorated}, cooked+served {cookedServed}, "
                + $"pleasant thoughts {thoughts}, dummies drilled {yard}, exclusive dummies {cleanDummies}; ALL BEATS WITH DAYS HELD {allHold}");
        }

        private static (DecorPlayer Decor, GuildPlayer Guild) Players(LocalSimulation sim)
        {
            var decor = new DecorPlayer(sim, Floor1Layout.TavernHall, reserve: DecorPlayer.DefaultReserve);
            var guild = new GuildPlayer(sim, targetSize: EconomySoak.GuildProfileSize).BuildYard(reserve: EconomySoak.HuntingReserve);
            guild.SendExpeditions(Floor1Layout.DrownedGallerySectorId, Floor1Layout.GallerySeamYield);
            return (decor, guild);
        }

        private static int CountBuiltDummies(LocalSimulation sim)
        {
            int count = 0;
            var workshops = sim.Simulation.Workshops;
            for (int i = 0; i < workshops.Count; i++)
                if (workshops[i].Kind == StationKind.TrainingDummy && workshops[i].Built) count++;
            return count;
        }

        private sealed class Run
        {
            public OutpostWatch Watch;
            public EntityId Owner;
            public int TavernBuilding;
            public bool ServerHired, CookHired, KitchenBuilt, BarrelBuilt;
            public uint KitchenMade, BarrelMade, DecorSink, EveningTakings;
            public int DecorBought, Served, PleasantThoughts;
            public sbyte FinalBeauty;
            public int DummiesBuilt, YardLots, SharedDummyTicks, NonDummyDrills;
            public readonly HashSet<int> DummiesUsed = new HashSet<int>();
            public readonly HashSet<EntityId> Drillers = new HashSet<EntityId>();

            public bool AllBeats => Owner != default
                && ServerHired && CookHired && KitchenBuilt && BarrelBuilt
                && DecorBought >= 1 && DecorSink > 0 && FinalBeauty >= PlaceRules.Pleasant
                && KitchenMade >= 1 && BarrelMade >= 1 && Served >= 3 && EveningTakings > 0
                && PleasantThoughts > 0
                && DummiesBuilt == 3 && DummiesUsed.Count >= 2 && YardLots > 0 && Drillers.Count >= 1
                && SharedDummyTicks == 0 && NonDummyDrills == 0;

            public override string ToString()
                => $"tavern (server {ServerHired}, cook {CookHired}, kitchen {KitchenMade}, barrel {BarrelMade}, served {Served}/{EveningTakings}g), "
                + $"decor (bought {DecorBought}, sink {DecorSink}g, beauty {FinalBeauty}, pleasant {PleasantThoughts}), "
                + $"yard (dummies {DummiesBuilt}, used {DummiesUsed.Count}, lots {YardLots}, drillers {Drillers.Count}, shared {SharedDummyTicks}, nonDummy {NonDummyDrills})";
        }

        private static Run Play(LocalSimulation sim, (DecorPlayer Decor, GuildPlayer Guild) players, long horizon, bool untilAll)
        {
            var watch = new OutpostWatch(sim);
            var map = sim.Host.Current.Map;
            var workshops = sim.Simulation.Workshops;
            var businesses = sim.Simulation.Businesses;
            int bar = workshops.IndexOf(StationKind.Bar);
            int kitchen = workshops.IndexOf(StationKind.Kitchen);
            int barrel = workshops.IndexOf(StationKind.BrewBarrel);
            int tavernBuilding = map.Buildings.ToList().FindIndex(b => b.Key == Floor1Layout.TavernHall);
            int totalDummies = map.Stations.Count(s => s.Kind == StationKind.TrainingDummy);
            var run = new Run { Watch = watch, Owner = businesses[0].Owner, TavernBuilding = tavernBuilding };

            sim.Simulation.Served += (_, _, price) =>
            {
                run.Served++;
                int h = DayClock.HourOfDay(sim.Clock.CurrentTick);
                if (h >= 18 || h < 2) run.EveningTakings += price;
            };
            sim.Simulation.Practised += (who, _, _, source) =>
            {
                if (source.Kind != PracticeKind.Yard) return;
                run.YardLots++;
                run.Drillers.Add(who.AgentId);
            };

            var perDummyActive = new Dictionary<int, int>();
            while (sim.Clock.CurrentTick < horizon)
            {
                watch.Run(1);
                long now = sim.Clock.CurrentTick;
                int hour = DayClock.HourOfDay(now);
                bool evening = hour >= 18 || hour < 2;

                if (run.Owner == default) run.Owner = businesses[0].Owner;
                if (!run.KitchenBuilt && kitchen >= 0 && workshops[kitchen].Built) run.KitchenBuilt = true;
                if (!run.BarrelBuilt && barrel >= 0 && workshops[barrel].Built) run.BarrelBuilt = true;
                if (!run.ServerHired && bar >= 0 && run.Owner != default)
                    run.ServerHired = workshops.Artisans.Any(c => c.StationIndex == bar && !c.OwnHand && c.Employer == run.Owner);
                if (!run.CookHired && kitchen >= 0) run.CookHired = workshops.ArtisanAt(kitchen) != default;
                if (kitchen >= 0) run.KitchenMade = workshops[kitchen].Made;
                if (barrel >= 0) run.BarrelMade = workshops[barrel].Made;

                run.DecorBought = players.Decor.Bought;
                run.DecorSink = sim.Simulation.EconomyLedger.GetSinkTotal(DecorService.SinkName);
                run.FinalBeauty = sim.Simulation.Decor.BeautyOf(tavernBuilding);
                run.PleasantThoughts = watch.Thought(Thought.APleasantRoom);

                int builtDummies = CountBuiltDummies(sim);
                if (builtDummies > run.DummiesBuilt) run.DummiesBuilt = builtDummies;

                perDummyActive.Clear();
                foreach (var crawler in sim.Host.CrawlerStates)
                {
                    if (crawler.CurrentIntent is not DrillIntent drill || crawler.VisualState != AgentVisualState.Harvesting) continue;
                    if (drill.StationIndex < 0 || drill.StationIndex >= map.Stations.Count || map.Stations[drill.StationIndex].Kind != StationKind.TrainingDummy)
                    {
                        run.NonDummyDrills++;
                        continue;
                    }
                    run.DummiesUsed.Add(drill.StationIndex);
                    perDummyActive[drill.StationIndex] = perDummyActive.TryGetValue(drill.StationIndex, out int n) ? n + 1 : 1;
                }
                foreach (var kv in perDummyActive) if (kv.Value > 1) run.SharedDummyTicks++;

                if (untilAll && totalDummies > 0 && run.AllBeats && evening) break;
            }
            watch.Finish();
            return run;
        }
    }
}
