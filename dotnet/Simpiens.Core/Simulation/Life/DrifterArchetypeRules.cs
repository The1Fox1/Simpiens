using System;
using System.Collections.Generic;
using Simpiens.Cognition;
using Simpiens.Cognition.Contracts;
using Simpiens.Cognition.Planning;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Items;
using Simpiens.Simulation.Skills;
using Simpiens.Simulation.Spatial;
using Simpiens.Simulation.World;

namespace Simpiens.Simulation.Life
{
    /// <summary>
    /// Deterministic archetype draw and visit behaviour rules for passing drifters (Epic LIFE-3, L8.0 &amp; L8.2, Q8, A3).
    /// Pure helpers allocate nothing; mutators run strictly on the main thread.
    /// </summary>
    public static class DrifterArchetypeRules
    {
        /// <summary>Minimum interval between Bard tavern mood-lift pulses (600 ticks = ~1.43 game hours).</summary>
        public const uint BardPulseIntervalTicks = 600;

        /// <summary>Radius around a performing Bard in the Tavern Hall within which awake listeners hear the set.</summary>
        public const float BardListenRadius = 10f;

        /// <summary>Hours during which a Wandering Bard plays evening sets at the Tavern Hall (18:00–01:59).</summary>
        public static bool IsBardEveningHour(int hour) => hour >= 18 || hour < 2;

        /// <summary>Deterministically draws a drifter archetype on <see cref="SimRandomSalt.DrifterArchetype"/>.</summary>
        public static DrifterArchetype Draw(ulong seed, EntityId agentId, long tick)
        {
            var all = DrifterArchetypeTable.All;
            float total = 0f;
            for (int i = 0; i < all.Count; i++) total += all[i].DrawWeight;
            if (total <= 0f) return DrifterArchetype.Traveller;

            var rng = SimRandom.For(seed, agentId, tick, SimRandomSalt.DrifterArchetype);
            float pick = rng.NextFloat() * total;
            for (int i = 0; i < all.Count; i++)
            {
                pick -= all[i].DrawWeight;
                if (pick <= 0f) return all[i].Id;
            }
            return all[all.Count - 1].Id;
        }

        /// <summary>
        /// Clamps an archetype-adjusted drifter purse strictly within <paramref name="tuning"/>'s bounds so
        /// <c>EconomySoak</c> bands never drift.
        /// </summary>
        public static uint ClampPurse(uint basePurse, DrifterArchetype archetype, in DrifterTuning tuning, ref SimRandom rng)
        {
            var row = DrifterArchetypeTable.Get(archetype);
            int delta = row.PurseDeltaMin == row.PurseDeltaMax
                ? row.PurseDeltaMin
                : (int)MathF.Round(rng.Range(row.PurseDeltaMin, row.PurseDeltaMax));
            int adjusted = Math.Clamp((int)basePurse + delta, (int)tuning.PurseMin, (int)tuning.PurseMax);
            return (uint)Math.Max(0, adjusted);
        }

        /// <summary>Returns the mineral-harvesting skill id via the skill table (no hardcoded Skill.* or ItemType.* literal).</summary>
        public static Skill MiningSkillId()
        {
            var all = SkillTable.All;
            for (int i = 0; i < all.Count; i++)
            {
                var row = all[i];
                if (row.Use == SkillUse.Harvest && (row.Harvests & ItemCategory.Mineral) != 0)
                    return row.Id;
            }
            return Skill.None;
        }

        /// <summary>True when <paramref name="archetype"/> is a Wandering Bard.</summary>
        public static bool IsBard(DrifterArchetype archetype) => archetype == DrifterArchetype.WanderingBard;

        /// <summary>True when <paramref name="archetype"/> is a Prospecting Miner.</summary>
        public static bool IsMiner(DrifterArchetype archetype) => archetype == DrifterArchetype.ProspectingMiner;

        /// <summary>True when <paramref name="archetype"/> is a Relic Peddler.</summary>
        public static bool IsPeddler(DrifterArchetype archetype) => archetype == DrifterArchetype.RelicPeddler;

        /// <summary>
        /// Gentle motive bias for passing drifters (Epic LIFE-3, L8.2, A3): never distorts survival, duty, or unweighted goals,
        /// and returns exact 1.0f for classic Travellers.
        /// </summary>
        public static float MotiveWeightOf(DrifterArchetype archetype, Motive motive, ActivityFamily family, int hour)
        {
            if (family == ActivityFamily.Unweighted || motive == Motive.Hunger || motive == Motive.Rest || motive == Motive.Duty)
                return 1.0f;
            switch (archetype)
            {
                case DrifterArchetype.ProspectingMiner:
                    return motive == Motive.Income || family == ActivityFamily.Work ? 1.15f : 1.0f;
                case DrifterArchetype.WanderingBard:
                    return IsBardEveningHour(hour) && (motive == Motive.Fun || motive == Motive.Company) ? 1.35f : 1.0f;
                case DrifterArchetype.RelicPeddler:
                    return motive == Motive.Want || motive == Motive.Fun ? 1.20f : 1.0f;
                default:
                    return 1.0f;
            }
        }

        /// <summary>Venue pull factor for drifter archetypes (Wandering Bards strongly favour evening tavern venues).</summary>
        public static float VenueScoreFactor(DrifterArchetype archetype, bool isTavernVenue, int hour)
        {
            if (archetype == DrifterArchetype.WanderingBard && isTavernVenue && IsBardEveningHour(hour))
                return 1.8f;
            return 1.0f;
        }

        /// <summary>True when <paramref name="venue"/> on <paramref name="map"/> is served by a bar/tavern station.</summary>
        public static bool IsTavernVenue(MapDefinition map, in VenueDefinition venue)
        {
            if (map == null || string.IsNullOrEmpty(venue.Station)) return false;
            var stations = map.Stations;
            for (int i = 0; i < stations.Count; i++)
            {
                if (stations[i].Key == venue.Station)
                    return StationTable.Get(stations[i].Kind).Work == StationWork.Serve;
            }
            return false;
        }

        /// <summary>
        /// Periodic main-thread hook (every <see cref="BardPulseIntervalTicks"/>): any awake Wandering Bard enjoying an evening
        /// at a tavern venue (or around the hearth when no tavern is open) plays a set that lifts nearby awake listeners with
        /// <see cref="Thought.HeardABard"/>. Zero allocations.
        /// </summary>
        public static void EvaluateBardSets(SimulationManager sim, uint tick)
        {
            if (sim?.WorldRegistry == null || sim.Map == null) return;
            int hour = DayClock.HourOfDay(tick);
            if (!IsBardEveningHour(hour)) return;

            var entities = sim.WorldRegistry.ActiveEntities;
            var map = sim.Map;
            var venues = map.Venues;
            for (int i = 0; i < entities.Count; i++)
            {
                var entity = entities[i];
                var agent = entity.Agent;
                if (agent == null || !agent.IsDrifter || agent.HasLeft || agent.IsDowned || agent.IsExhaustionCollapsed) continue;
                if (!IsBard(agent.Life.DrifterArchetype)) continue;
                if (agent.VisualState == Simpiens.Entities.AgentVisualState.Sleeping || agent.VisualState == Simpiens.Entities.AgentVisualState.Resting) continue;

                // Must be standing inside a tavern venue (or near a hearth/social venue if tavern is closed)
                bool atPerformanceSpot = false;
                for (int v = 0; v < venues.Count; v++)
                {
                    var venue = venues[v];
                    float reach = venue.Radius + 2f;
                    if ((entity.Position - venue.Position).SqrMagnitude > reach * reach) continue;
                    if (IsTavernVenue(map, venue) || venue.Station == null)
                    {
                        atPerformanceSpot = true;
                        break;
                    }
                }
                if (!atPerformanceSpot) continue;

                int lifted = ApplyBardPerformance(entity, entities, tick);
                if (lifted > 0)
                {
                    agent.Social = SimMath.Min(100f, agent.Social + 5f);
                }
            }
        }

        /// <summary>
        /// Stamps <see cref="Thought.HeardABard"/> on awake crawlers within <see cref="BardListenRadius"/> of
        /// <paramref name="bard"/> on the main thread. Returns how many listeners were lifted.
        /// </summary>
        public static int ApplyBardPerformance(WorldEntity bard, IReadOnlyList<WorldEntity> entities, uint tick)
        {
            if (bard?.Agent == null || !bard.Agent.IsDrifter || !IsBard(bard.Agent.Life.DrifterArchetype) || entities == null)
                return 0;

            float radiusSq = BardListenRadius * BardListenRadius;
            int lifted = 0;
            for (int i = 0; i < entities.Count; i++)
            {
                var other = entities[i];
                var agent = other?.Agent;
                if (agent == null || other == bard || agent.HasLeft || agent.IsDowned) continue;
                if (agent.VisualState == Simpiens.Entities.AgentVisualState.Resting || agent.VisualState == Simpiens.Entities.AgentVisualState.Sleeping) continue;
                if ((other.Position - bard.Position).SqrMagnitude > radiusSq) continue;
                if (agent.Think(Thought.HeardABard, tick)) lifted++;
            }
            return lifted;
        }
    }
}
