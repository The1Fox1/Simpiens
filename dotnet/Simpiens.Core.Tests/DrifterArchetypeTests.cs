using System;
using System.Collections.Generic;
using System.Linq;
using Simpiens.Cognition;
using Simpiens.Cognition.Contracts;
using Simpiens.Cognition.Planning;
using Simpiens.Core.Session;
using Simpiens.Entities;
using Simpiens.Hosting;
using Simpiens.Narrative;
using Simpiens.Simulation;
using Simpiens.Simulation.Life;
using Simpiens.Simulation.Persistence;
using Simpiens.Simulation.Skills;
using Simpiens.Simulation.Spatial;
using Simpiens.Testing.Environment;
using Xunit;

namespace Simpiens.Core.Tests
{
    /// <summary>
    /// Epic LIFE-3 Plan 2 (L8.2, Q8, A3): Drifter archetypes (Traveller, ProspectingMiner, WanderingBard, RelicPeddler),
    /// evening Bard tavern sets granting <see cref="Thought.HeardABard"/>, Peddler browsing/tips, format-18 byte 400
    /// save/load, and EconomySoak-safe purses.
    /// </summary>
    public class DrifterArchetypeTests
    {
        [Fact]
        public void DrifterArchetypeMotiveAndVenueBiasesHold()
        {
            // Traveller stays strictly neutral
            Assert.Equal(1.0f, DrifterArchetypeRules.MotiveWeightOf(DrifterArchetype.Traveller, Motive.Income, ActivityFamily.Work, 12));
            Assert.Equal(1.0f, DrifterArchetypeRules.MotiveWeightOf(DrifterArchetype.Traveller, Motive.Fun, ActivityFamily.Leisure, 21));

            // Survival, duty, and unweighted goals are never distorted
            foreach (DrifterArchetype arch in Enum.GetValues(typeof(DrifterArchetype)))
            {
                Assert.Equal(1.0f, DrifterArchetypeRules.MotiveWeightOf(arch, Motive.Hunger, ActivityFamily.Unweighted, 21));
                Assert.Equal(1.0f, DrifterArchetypeRules.MotiveWeightOf(arch, Motive.Rest, ActivityFamily.Rest, 21));
                Assert.Equal(1.0f, DrifterArchetypeRules.MotiveWeightOf(arch, Motive.Duty, ActivityFamily.Work, 21));
            }

            // Distinct archetype biases
            Assert.True(DrifterArchetypeRules.MotiveWeightOf(DrifterArchetype.ProspectingMiner, Motive.Income, ActivityFamily.Work, 12) > 1.0f);
            Assert.True(DrifterArchetypeRules.MotiveWeightOf(DrifterArchetype.WanderingBard, Motive.Fun, ActivityFamily.Leisure, 21) > 1.0f);
            Assert.Equal(1.0f, DrifterArchetypeRules.MotiveWeightOf(DrifterArchetype.WanderingBard, Motive.Fun, ActivityFamily.Leisure, 12));
            Assert.True(DrifterArchetypeRules.MotiveWeightOf(DrifterArchetype.RelicPeddler, Motive.Want, ActivityFamily.Leisure, 14) > 1.0f);

            // Bard evening tavern pull
            Assert.True(DrifterArchetypeRules.VenueScoreFactor(DrifterArchetype.WanderingBard, isTavernVenue: true, hour: 21) > 1.5f);
            Assert.Equal(1.0f, DrifterArchetypeRules.VenueScoreFactor(DrifterArchetype.WanderingBard, isTavernVenue: true, hour: 12));
            Assert.Equal(1.0f, DrifterArchetypeRules.VenueScoreFactor(DrifterArchetype.WanderingBard, isTavernVenue: false, hour: 21));
        }

        [Fact]
        public void WanderingBardPerformanceLiftsNearbyAwakeListenersOnly()
        {
            var bardId = new EntityId(1u, 1u, 1u, 1u);
            var nearId = new EntityId(2u, 1u, 1u, 1u);
            var asleepId = new EntityId(3u, 1u, 1u, 1u);
            var farId = new EntityId(4u, 1u, 1u, 1u);

            var bardAgent = new AgentState(bardId) { DepartsAtTick = 5000u };
            var bardLife = bardAgent.Life;
            bardLife.SetDrifterArchetype(DrifterArchetype.WanderingBard);
            bardAgent.Life = bardLife;

            var nearAgent = new AgentState(nearId) { VisualState = AgentVisualState.Seated };
            var asleepAgent = new AgentState(asleepId) { VisualState = AgentVisualState.Sleeping };
            var farAgent = new AgentState(farId) { VisualState = AgentVisualState.Idle };

            var entities = new List<WorldEntity>
            {
                new WorldEntity(bardId, EntityType.Pawn, Vec2.Zero, 0.35f, 2f, name: "Bard", agent: bardAgent),
                new WorldEntity(nearId, EntityType.Pawn, new Vec2(3f, 0f), 0.35f, 2f, name: "Near", agent: nearAgent),
                new WorldEntity(asleepId, EntityType.Pawn, new Vec2(2f, 0f), 0.35f, 2f, name: "Asleep", agent: asleepAgent),
                new WorldEntity(farId, EntityType.Pawn, new Vec2(25f, 0f), 0.35f, 2f, name: "Far", agent: farAgent),
            };

            int lifted = DrifterArchetypeRules.ApplyBardPerformance(entities[0], entities, tick: 6000u);
            Assert.Equal(1, lifted);
            Assert.True(HasThought(nearAgent.Life, Thought.HeardABard), "Nearby awake listener receives Thought.HeardABard.");
            Assert.False(HasThought(asleepAgent.Life, Thought.HeardABard), "Sleeping crawler does not hear the bard.");
            Assert.False(HasThought(farAgent.Life, Thought.HeardABard), "Far crawler out of radius does not hear the bard.");
            Assert.False(HasThought(bardAgent.Life, Thought.HeardABard), "Bard does not stamp HeardABard on themselves.");
        }

        private static bool HasThought(in CrawlerLife life, Thought thought)
        {
            for (int i = 0; i < CrawlerLife.ThoughtCapacity; i++)
                if (life.ThoughtAt(i).Thought == (ushort)thought) return true;
            return false;
        }

        private static readonly ulong StrangersSeed = ScenarioSeed.Or(20261009UL);

        /// <summary>
        /// Live DoD (Epic LIFE-3, L8.2): across 7 outpost days with nothing injected, multiple drifter archetypes arrive
        /// with distinct attributes, a Wandering Bard plays an evening set that lifts residents with Thought.HeardABard,
        /// mid-visit format-18 save/load preserves byte 400 identically, and zero conservation/fog/day failures occur.
        /// </summary>
        [Fact]
        public void StrangersPassThrough()
        {
            using var sim = LocalSimulation.Create(StrangersSeed);
            sim.Respawn(OutpostSession.SessionId);
            var watch = new OutpostWatch(sim);

            var seenArchetypes = new HashSet<DrifterArchetype>();
            bool sawMinerSkill = false;
            bool sawSavedSpecialDrifter = false;
            int bardThoughts = 0;

            long horizon = 7L * DayClock.TicksPerDay;
            for (long t = 0; t < horizon; t++)
            {
                watch.Run(1);

                foreach (var c in sim.Host.CrawlerStates)
                {
                    if (!c.IsDrifter) continue;
                    var arch = c.Life.DrifterArchetype;
                    seenArchetypes.Add(arch);
                    if (arch == DrifterArchetype.ProspectingMiner && c.Skills.Level(Skill.Mining) >= 2)
                        sawMinerSkill = true;
                    if (!sawSavedSpecialDrifter && arch != DrifterArchetype.Traveller)
                    {
                        sawSavedSpecialDrifter = true;
                        VerifyDrifterSaveLoad(sim, StrangersSeed, c.AgentId, arch);
                    }
                }
            }

            watch.Finish();
            bardThoughts = watch.Thought(Thought.HeardABard);

            Assert.True(seenArchetypes.Count >= 3, $"At least 3 distinct drifter archetypes arrived over 7 days (saw: {string.Join(", ", seenArchetypes)}).");
            Assert.True(seenArchetypes.Contains(DrifterArchetype.WanderingBard), $"A WanderingBard arrived (saw: {string.Join(", ", seenArchetypes)}).");
            Assert.True(sawMinerSkill || !seenArchetypes.Contains(DrifterArchetype.ProspectingMiner), "ProspectingMiner spawned with Mining >= 2.");
            Assert.True(bardThoughts > 0, $"WanderingBard evening sets lifted residents with Thought.HeardABard ({bardThoughts}).");
            Assert.True(sawSavedSpecialDrifter, "At least one non-Traveller drifter survived a format-18 save/load.");
            Assert.Equal(0, watch.ConservationViolations);
            Assert.Equal(0, watch.FogLeaks);
            Assert.Equal(0, watch.IntentFaults);
            var failures = watch.DayFailures();
            Assert.True(failures.Count == 0, "The days failed:\n  " + string.Join("\n  ", failures));
        }

        private static void VerifyDrifterSaveLoad(LocalSimulation source, ulong seed, EntityId drifterId, DrifterArchetype expected)
        {
            long tick = source.Clock.CurrentTick;
            var captured = source.Host.Capture();
            Assert.True(captured.Header.FormatVersion >= 18);
            byte[] saved = SaveSerializer.Serialize(captured);
            var hash = WorldStateHash.Capture(tick, source.Host, source.Simulation, source.Sectors, includeWork: false);

            using var loaded = LocalSimulation.Create(seed);
            loaded.Respawn(OutpostSession.SessionId);
            Assert.True(loaded.Host.TryRestore(SaveSerializer.Deserialize<SessionSave>(saved), out string refusal), $"Save refused: {refusal}");
            Assert.Equal(saved, SaveSerializer.Serialize(loaded.Host.Capture()));
            Assert.Null(hash.DescribeDifference(WorldStateHash.Capture(tick, loaded.Host, loaded.Simulation, loaded.Sectors, includeWork: false)));

            var restored = loaded.Host.CrawlerStates.First(c => c.AgentId == drifterId);
            Assert.Equal(expected, restored.Life.DrifterArchetype);
        }

        [Fact(Explicit = true)]
        public void MeasureLivingWorldOnTheGateSeeds()
        {
            var seeds = OutpostWatch.GateSeeds;
            int days = 7;
            int withBardThought = 0, totalBardThoughts = 0, withDeaths = 0, daysHold = 0, withAll4Archetypes = 0;
            int nocNightActive = 0, nocNightTotal = 0, nocDayActive = 0, nocDayTotal = 0;
            int diuDayActive = 0, diuDayTotal = 0, diuNightActive = 0, diuNightTotal = 0;
            var lines = new string[seeds.Length];
            var gateLock = new object();

            System.Threading.Tasks.Parallel.For(0, seeds.Length, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = 6 }, i =>
            {
                ulong seed = seeds[i];
                using var sim = LocalSimulation.Create(seed);
                sim.Respawn(OutpostSession.SessionId);
                var watch = new OutpostWatch(sim);
                var seenArch = new HashSet<DrifterArchetype>();
                long horizon = days * (long)DayClock.TicksPerDay;
                int lNocDayA = 0, lNocDayT = 0, lNocNightA = 0, lNocNightT = 0;
                int lDiuDayA = 0, lDiuDayT = 0, lDiuNightA = 0, lDiuNightT = 0;

                for (long t = 1; t <= horizon; t++)
                {
                    watch.Run(1);
                    if (t % 30 == 0)
                    {
                        foreach (var c in sim.Host.CrawlerStates)
                            if (c.IsDrifter) seenArch.Add(c.Life.DrifterArchetype);

                        int hour = DayClock.HourOfDay(sim.Clock.CurrentTick);
                        bool deepDay = hour >= 9 && hour <= 17;
                        bool deepNight = hour >= 22 || hour <= 4;
                        foreach (var cr in sim.Simulation.Creatures.Creatures)
                        {
                            if (!cr.IsAlive || cr.Definition == null) continue;
                            bool active = cr.Mode == Simpiens.Simulation.Creatures.CreatureMode.Roam || cr.Mode == Simpiens.Simulation.Creatures.CreatureMode.Chase;
                            if (cr.Definition.Cycle == Simpiens.Simulation.Creatures.ActivityCycle.Nocturnal)
                            {
                                if (deepDay) { lNocDayT++; if (active) lNocDayA++; }
                                else if (deepNight) { lNocNightT++; if (active) lNocNightA++; }
                            }
                            else if (cr.Definition.Cycle == Simpiens.Simulation.Creatures.ActivityCycle.Diurnal)
                            {
                                if (deepDay) { lDiuDayT++; if (active) lDiuDayA++; }
                                else if (deepNight) { lDiuNightT++; if (active) lDiuNightA++; }
                            }
                        }
                    }
                }
                watch.Finish();
                int bard = watch.Thought(Thought.HeardABard);
                var fails = watch.DayFailures();
                int deaths = watch.Deaths;
                lines[i] = $"seed {seed}: arch={seenArch.Count}/4 bard={bard} deaths={deaths} days={(fails.Count == 0 ? "hold" : "FAIL: " + string.Join("; ", fails))}";

                lock (gateLock)
                {
                    if (bard > 0) withBardThought++;
                    totalBardThoughts += bard;
                    if (deaths > 0) withDeaths++;
                    if (fails.Count == 0) daysHold++;
                    if (seenArch.Count == 4) withAll4Archetypes++;
                    nocDayActive += lNocDayA; nocDayTotal += lNocDayT;
                    nocNightActive += lNocNightA; nocNightTotal += lNocNightT;
                    diuDayActive += lDiuDayA; diuDayTotal += lDiuDayT;
                    diuNightActive += lDiuNightA; diuNightTotal += lDiuNightT;
                }
            });

            var output = TestContext.Current.TestOutputHelper;
            output?.WriteLine($"LivingWorld 23-seed 7d: withBardThought={withBardThought}/{seeds.Length} (total={totalBardThoughts}), all4Arch={withAll4Archetypes}/{seeds.Length}, withDeaths={withDeaths}/{seeds.Length}, daysHold={daysHold}/{seeds.Length}");
            output?.WriteLine($"  Nocturnal active: night={(float)nocNightActive / Math.Max(1, nocNightTotal):P1} vs day={(float)nocDayActive / Math.Max(1, nocDayTotal):P1}");
            output?.WriteLine($"  Diurnal   active: day={(float)diuDayActive / Math.Max(1, diuDayTotal):P1} vs night={(float)diuNightActive / Math.Max(1, diuNightTotal):P1}");
            foreach (var line in lines) output?.WriteLine("  " + line);
        }
    }
}
