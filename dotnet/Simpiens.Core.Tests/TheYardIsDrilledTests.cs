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
using Simpiens.Simulation.Skills;
using Xunit;

namespace Simpiens.Core.Tests
{
    /// <summary>
    /// Epic PLACES plan 4's Definition of Done (D.2, D8): live on the real outpost with nothing injected. The guild's
    /// scripted player builds the training dummies and yard through player commands; guild members drill at the dummies,
    /// strictly one crawler to a dummy at a time, gaining skill levels and reaching their practice as before.
    /// </summary>
    public class TheYardIsDrilledTests
    {
        private const long Horizon = 14 * DayClock.TicksPerDay;

        private sealed class Run
        {
            public OutpostWatch Watch;
            public int DummiesBuilt;
            public long AllDummiesBuiltTick = -1, FirstDrillTick = -1;
            public int YardLots, YardXp;
            public int DrillTicks, SharedDummyTicks, NonDummyDrills, MaxConcurrentDrillers;
            public int LevelsGainedFromYard, ReachedApprentice;
            public readonly HashSet<int> DummiesUsed = new HashSet<int>();
            public readonly HashSet<EntityId> Drillers = new HashSet<EntityId>();

            public override string ToString()
                => $"dummies built {DummiesBuilt} (all t{AllDummiesBuiltTick}), used {DummiesUsed.Count}, first drill t{FirstDrillTick}, "
                + $"drillers {Drillers.Count} (max concurrent {MaxConcurrentDrillers}, shared ticks {SharedDummyTicks}, non-dummy {NonDummyDrills}), "
                + $"lots {YardLots} (+{YardXp} xp, {LevelsGainedFromYard} levels gained, {ReachedApprentice} to Apprentice)";
        }

        private static Run Play(ulong seed, long horizon)
        {
            using var sim = LocalSimulation.Create(seed);
            sim.Respawn(OutpostSession.SessionId);
            var guildPlayer = new GuildPlayer(sim, targetSize: EconomySoak.GuildProfileSize).BuildYard(reserve: EconomySoak.HuntingReserve);
            guildPlayer.SendExpeditions(Floor1Layout.DrownedGallerySectorId, Floor1Layout.GallerySeamYield);
            var watch = new OutpostWatch(sim);
            var map = sim.Host.Current.Map;
            var run = new Run { Watch = watch };

            var startLevel = new Dictionary<(AgentState, Skill), int>();
            var startBand = new Dictionary<(AgentState, Skill), SkillBand>();
            foreach (var crawler in sim.Host.CrawlerStates)
            {
                foreach (var row in SkillTable.All)
                {
                    startLevel[(crawler, row.Id)] = crawler.Skills.Level(row.Id);
                    startBand[(crawler, row.Id)] = crawler.Skills.Band(row.Id);
                }
            }

            var drilledSkills = new HashSet<(AgentState, Skill)>();
            sim.Simulation.Practised += (who, skill, experience, source) =>
            {
                if (source.Kind != PracticeKind.Yard) return;
                run.YardLots++;
                run.YardXp += experience;
                drilledSkills.Add((who, skill));
                run.Drillers.Add(who.AgentId);
                if (run.FirstDrillTick < 0) run.FirstDrillTick = sim.Clock.CurrentTick;
            };

            var totalDummies = map.Stations.Count(s => s.Kind == StationKind.TrainingDummy);
            var perDummyActive = new Dictionary<int, int>();

            while (sim.Clock.CurrentTick < horizon)
            {
                watch.Run(1);
                var workshops = sim.Simulation.Workshops;
                int built = 0;
                for (int i = 0; i < workshops.Count; i++)
                {
                    if (workshops[i].Kind == StationKind.TrainingDummy && workshops[i].Built) built++;
                }
                if (built > run.DummiesBuilt) run.DummiesBuilt = built;
                if (run.AllDummiesBuiltTick < 0 && built == totalDummies && totalDummies > 0) run.AllDummiesBuiltTick = sim.Clock.CurrentTick;

                perDummyActive.Clear();
                int activeCount = 0;
                foreach (var crawler in sim.Host.CrawlerStates)
                {
                    if (crawler.CurrentIntent is not DrillIntent drill || crawler.VisualState != AgentVisualState.Harvesting) continue;
                    run.DrillTicks++;
                    activeCount++;
                    if (drill.StationIndex < 0 || drill.StationIndex >= map.Stations.Count || map.Stations[drill.StationIndex].Kind != StationKind.TrainingDummy)
                    {
                        run.NonDummyDrills++;
                        continue;
                    }
                    run.DummiesUsed.Add(drill.StationIndex);
                    perDummyActive[drill.StationIndex] = perDummyActive.TryGetValue(drill.StationIndex, out int n) ? n + 1 : 1;
                }
                if (activeCount > run.MaxConcurrentDrillers) run.MaxConcurrentDrillers = activeCount;
                foreach (var kv in perDummyActive)
                {
                    if (kv.Value > 1) run.SharedDummyTicks++;
                }
            }
            watch.Finish();

            foreach (var (who, skill) in drilledSkills)
            {
                int beforeLevel = startLevel.TryGetValue((who, skill), out int l) ? l : 0;
                int afterLevel = who.Skills.Level(skill);
                if (afterLevel > beforeLevel) run.LevelsGainedFromYard++;

                var beforeBand = startBand.TryGetValue((who, skill), out var b) ? b : SkillBand.Novice;
                if (beforeBand < SkillBand.Apprentice && who.Skills.Band(skill) >= SkillBand.Apprentice) run.ReachedApprentice++;
            }

            return run;
        }

        /// <summary>
        /// Gate seed 13 (measured across all 23 gate seeds over 14 days, <see cref="MeasureTheYardOnTheGateSeeds"/>):
        /// all 3 dummies built on 23/23, &gt;=2 used on 23/23 (3 on 22/23), concurrent drilling on 23/23 (3 on 22/23),
        /// 0 shared-dummy or non-dummy ticks on 23/23, levels gained and Apprentice reached on 23/23, days hold on 21/23.
        /// On seed 13: all 3 dummies built t13885, 3 used, first drill t14220, 4 drillers (max concurrent 3), 800 lots (+4000 xp, 4 levels gained, 2 to Apprentice).
        /// </summary>
        private static readonly ulong Seed = ScenarioSeed.Or(13);

        [Fact]
        public void TheYardIsDrilled()
        {
            var run = Play(Seed, Horizon);
            var watch = run.Watch;
            TestContext.Current.TestOutputHelper?.WriteLine($"seed {Seed}: {run}\n{watch.Report()}");

            Assert.Equal(3, run.DummiesBuilt);
            Assert.True(run.DummiesUsed.Count >= 2, $"Multiple training dummies were used ({run}).");
            Assert.True(run.MaxConcurrentDrillers >= 2, $"Members drilled concurrently at separate dummies ({run}).");
            Assert.Equal(0, run.SharedDummyTicks);
            Assert.Equal(0, run.NonDummyDrills);
            Assert.True(run.YardLots > 0 && run.Drillers.Count >= 2, $"Multiple members practised at the dummies ({run}).");
            Assert.True(run.LevelsGainedFromYard > 0 && run.ReachedApprentice > 0, $"Members gained skill levels and reached Apprentice from yard practice ({run}).");
            Assert.Equal(0, watch.ConservationViolations);
            Assert.Equal(0, watch.IntentFaults);
            var failures = watch.DayFailures();
            Assert.True(failures.Count == 0, "The days failed:\n  " + string.Join("\n  ", failures));
        }

        /// <summary>Measures training dummy usage and yard practice across all 23 gate seeds (explicit, 8 in parallel).</summary>
        [Fact(Explicit = true)]
        public void MeasureTheYardOnTheGateSeeds()
        {
            var seeds = Environment.GetEnvironmentVariable("SIMPIENS_SEEDS") is string list && list.Length > 0
                ? list.Split(',').Select(ulong.Parse).ToArray() : OutpostWatch.GateSeeds;
            var lines = new string[seeds.Length];
            int allBuilt = 0, usedMulti = 0, concurrent = 0, clean = 0, gainedLevel = 0, apprentice = 0, allPass = 0;
            object gate = new object();

            Parallel.For(0, seeds.Length, new ParallelOptions { MaxDegreeOfParallelism = 8 }, i =>
            {
                ulong seed = seeds[i];
                var run = Play(seed, Horizon);
                var failures = run.Watch.DayFailures();
                bool daysHold = failures.Count == 0 && run.Watch.ConservationViolations == 0 && run.Watch.IntentFaults == 0;
                bool isClean = run.SharedDummyTicks == 0 && run.NonDummyDrills == 0;
                bool pass = daysHold && isClean && run.DummiesBuilt == 3 && run.DummiesUsed.Count >= 2 && run.MaxConcurrentDrillers >= 2 && run.Drillers.Count >= 2 && run.LevelsGainedFromYard > 0;

                lock (gate)
                {
                    if (run.DummiesBuilt == 3) allBuilt++;
                    if (run.DummiesUsed.Count >= 2) usedMulti++;
                    if (run.MaxConcurrentDrillers >= 2) concurrent++;
                    if (isClean) clean++;
                    if (run.LevelsGainedFromYard > 0) gainedLevel++;
                    if (run.ReachedApprentice > 0) apprentice++;
                    if (pass) allPass++;
                }

                lines[i] = $"seed {seed}: {run}; days {(daysHold ? "hold" : "FAIL: " + string.Join("; ", failures))}; pass={pass}";
            });

            foreach (var line in lines) TestContext.Current.TestOutputHelper?.WriteLine(line);
            TestContext.Current.TestOutputHelper?.WriteLine(
                $"of {seeds.Length} seeds in {Horizon / DayClock.TicksPerDay} days: all 3 dummies built {allBuilt}, used >=2 {usedMulti}, concurrent >=2 {concurrent}, "
                + $"no sharing/non-dummy {clean}, gained level {gainedLevel}, reached Apprentice {apprentice}, ALL PASS {allPass}");
        }
    }
}
