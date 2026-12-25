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
            Assert.Equal(18, captured.Header.FormatVersion);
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
    }
}
