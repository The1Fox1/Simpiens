using System;
using System.Collections.Generic;
using Simpiens.Cognition;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Items;
using Simpiens.Simulation.Skills;
using Simpiens.Simulation.Spatial;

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
                if (agent.VisualState == Simpiens.Entities.AgentVisualState.Resting) continue;
                if ((other.Position - bard.Position).SqrMagnitude > radiusSq) continue;
                if (agent.Think(Thought.HeardABard, tick)) lifted++;
            }
            return lifted;
        }
    }
}
