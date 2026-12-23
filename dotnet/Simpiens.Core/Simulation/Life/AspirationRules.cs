using System;
using System.Collections.Generic;
using Simpiens.Cognition;
using Simpiens.Cognition.Contracts;
using Simpiens.Cognition.Social;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Items;
using Simpiens.Simulation.Skills;

namespace Simpiens.Simulation.Life
{
    /// <summary>
    /// Deterministic draw, progress tracking, fulfilment, and petition helpers for resident aspirations
    /// (Epic LIFE-3, L7.0–L7.2, Q1–Q3). Pure eligibility/draw helpers allocate nothing; Phase 0 keeps live
    /// simulation callers unwired so golden hashes remain unchanged.
    /// </summary>
    public static class AspirationRules
    {
        public const int MaxOpenPetitions = 3;
        public const uint FollowOnCooldownTicks = DayClock.TicksPerDay * 3;
        public const uint EvaluationIntervalTicks = 120;
        public const uint MinPetitionTick = DayClock.TicksPerDay / 2;
        public const uint HuntPetitionReward = 40;
        public const uint HuntPetitionDurationTicks = DayClock.TicksPerHour * 48;

        /// <summary>
        /// Deterministically draws an aspiration aligned with passions, skills, and personality on
        /// <see cref="SimRandomSalt.Aspiration"/>. Pass <paramref name="exclude"/> to pick a distinct follow-on.
        /// </summary>
        public static AspirationKind Draw(
            ulong seed,
            EntityId agentId,
            in AgentPersonality personality,
            in CrawlerTraits traits,
            in SkillSet skills,
            long tick = 0,
            AspirationKind exclude = AspirationKind.None)
        {
            var all = AspirationTable.All;
            Span<float> weights = stackalloc float[AspirationTable.Capacity];
            float total = 0f;

            bool hasCraftPassion = traits.PassionFor(Skill.Smithing) >= Passion.Keen
                || traits.PassionFor(Skill.Alchemy) >= Passion.Keen
                || traits.PassionFor(Skill.Foraging) >= Passion.Keen
                || traits.PassionFor(Skill.Mining) >= Passion.Keen;
            bool hasCombatPassion = traits.PassionFor(Skill.Melee) >= Passion.Keen
                || traits.PassionFor(Skill.Ranged) >= Passion.Keen
                || traits.PassionFor(Skill.Leadership) >= Passion.Keen;
            int bestSkill = 0;
            foreach (var s in SkillTable.All)
            {
                int lv = skills.Level(s.Id);
                if (lv > bestSkill) bestSkill = lv;
            }

            for (int i = 0; i < all.Count; i++)
            {
                var kind = all[i].Id;
                if (kind == exclude)
                {
                    weights[(byte)kind] = 0f;
                    continue;
                }

                float w = kind switch
                {
                    AspirationKind.BecomeAnArtisan => 1.0f + (hasCraftPassion ? 2.0f : 0f) + Math.Max(0f, -personality.RiskTolerance) * 0.8f,
                    AspirationKind.MasterACraft => 1.0f + (hasCraftPassion ? 1.8f : 0f) + (bestSkill >= 3 ? 1.0f : 0f),
                    AspirationKind.JoinTheGuild => 1.0f + (hasCombatPassion ? 2.0f : 0f) + Math.Max(0f, personality.RiskTolerance) * 1.4f,
                    AspirationKind.EarnAName => 0.8f + (hasCombatPassion ? 1.6f : 0f) + Math.Max(0f, personality.RiskTolerance) * 1.8f,
                    AspirationKind.BuildAFortune => 1.0f + Math.Max(0f, personality.Greed) * 2.0f,
                    AspirationKind.FindACompanion => 1.0f + Math.Max(0f, personality.Sociability) * 2.0f,
                    _ => 0f,
                };
                weights[(byte)kind] = w;
                total += w;
            }

            if (total <= 0f) return AspirationKind.BuildAFortune;
            var rng = SimRandom.For(seed, agentId, tick, SimRandomSalt.Aspiration);
            float pick = rng.NextFloat() * total;
            for (int i = 0; i < all.Count; i++)
            {
                var kind = all[i].Id;
                pick -= weights[(byte)kind];
                if (pick <= 0f) return kind;
            }
            return all[all.Count - 1].Id;
        }

        /// <summary>Returns the current progress value and whether the aspiration's fulfilment condition is satisfied.</summary>
        public static uint ComputeProgress(
            AspirationKind kind,
            AgentState agent,
            bool isArtisan,
            bool isGuildMember,
            int bestBondStageScore,
            out bool fulfilled)
        {
            fulfilled = false;
            if (agent == null || kind == AspirationKind.None) return 0u;
            var target = AspirationTable.TargetOf(kind);

            switch (kind)
            {
                case AspirationKind.BecomeAnArtisan:
                {
                    int craft = Math.Max(agent.Skills.Level(Skill.Smithing), Math.Max(agent.Skills.Level(Skill.Alchemy), agent.Skills.Level(Skill.Foraging)));
                    if (isArtisan || craft >= (int)target)
                    {
                        fulfilled = true;
                        return target;
                    }
                    return (uint)Math.Max(0, craft);
                }
                case AspirationKind.MasterACraft:
                {
                    int best = 0;
                    foreach (var s in SkillTable.All)
                    {
                        int lv = agent.Skills.Level(s.Id);
                        if (agent.Traits.PassionFor(s.Id) >= Passion.Keen && lv > best) best = lv;
                    }
                    if (best == 0)
                    {
                        foreach (var s in SkillTable.All)
                        {
                            int lv = agent.Skills.Level(s.Id);
                            if (lv > best) best = lv;
                        }
                    }
                    if (best >= (int)target)
                    {
                        fulfilled = true;
                        return target;
                    }
                    return (uint)Math.Max(0, best);
                }
                case AspirationKind.JoinTheGuild:
                {
                    int combat = Math.Max(agent.Skills.Level(Skill.Melee), Math.Max(agent.Skills.Level(Skill.Ranged), agent.Skills.Level(Skill.Leadership)));
                    if (isGuildMember)
                    {
                        fulfilled = true;
                        return target;
                    }
                    return (uint)Math.Clamp(combat, 0, (int)target - 1);
                }
                case AspirationKind.EarnAName:
                {
                    bool hasEpithet = agent.Traits.Epithet != Epithet.None;
                    int kills = agent.Traits.Count(Deed.CreatureSlain);
                    if (hasEpithet || kills >= (int)target)
                    {
                        fulfilled = true;
                        return target;
                    }
                    return (uint)Math.Clamp(kills, 0, (int)target);
                }
                case AspirationKind.BuildAFortune:
                {
                    uint gold = agent.Inventory != null && agent.Inventory.Gold > 0 ? (uint)agent.Inventory.Gold : 0u;
                    bool hasTreat = agent.Life.KeepsakeCount > 0;
                    if (gold >= target || (gold >= 100u && hasTreat))
                    {
                        fulfilled = true;
                        return Math.Max(gold, target);
                    }
                    return gold;
                }
                case AspirationKind.FindACompanion:
                {
                    if (bestBondStageScore >= 2)
                    {
                        fulfilled = true;
                        return target;
                    }
                    return (uint)Math.Clamp(bestBondStageScore, 0, (int)target);
                }
                default:
                    return 0u;
            }
        }

        /// <summary>True when a crawler is past their petition cooldown and has no open petition.</summary>
        public static bool CanOpenPetition(in CrawlerLife life, uint tick)
        {
            if (tick < MinPetitionTick || life.HasOpenPetition) return false;
            if (life.PetitionState == PetitionState.None || life.PetitionAt == 0u) return true;
            if (tick < life.PetitionAt) return false;
            return tick - life.PetitionAt >= PetitionTable.DefaultCooldownTicks;
        }

        /// <summary>True when an open petition has exceeded its expiry duration.</summary>
        public static bool IsPetitionExpired(in CrawlerLife life, uint tick)
        {
            if (!life.HasOpenPetition || life.PetitionAt == 0u || tick < life.PetitionAt) return false;
            var def = PetitionTable.Get(life.PetitionKind);
            uint expiry = def?.ExpiryTicks ?? PetitionTable.DefaultExpiryTicks;
            return tick - life.PetitionAt >= expiry;
        }

        /// <summary>Counts how many living non-drifters currently hold an open petition.</summary>
        public static int CountOpenPetitions(IReadOnlyList<WorldEntity> entities)
        {
            if (entities == null) return 0;
            int count = 0;
            for (int i = 0; i < entities.Count; i++)
            {
                var agent = entities[i]?.Agent;
                if (agent != null && !agent.HasLeft && !agent.IsDrifter && agent.Life.HasOpenPetition) count++;
            }
            return count;
        }

        /// <summary>Selects a personal good matching <paramref name="taste"/>, or <see cref="ItemType.None"/> if none exists.</summary>
        public static ItemType FindPersonalGoodForTaste(TasteTag taste)
        {
            if (taste == TasteTag.None) return ItemType.None;
            var all = ItemCatalog.All;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i].Is(ItemCategory.Personal) && all[i].Taste == taste) return all[i].Id;
            }
            return ItemType.None;
        }

        /// <summary>Applies a non-invasive warmth/trust shift toward the player id.</summary>
        public static void AdjustPlayerStanding(AgentState agent, EntityId playerId, int warmthDelta, int trustDelta, uint tick)
        {
            if (agent?.Memory == null || playerId.IsEmpty) return;
            var rel = agent.Memory.GetAffinity(playerId, tick);
            int w = Math.Clamp(rel.Warmth + warmthDelta, -100, 100);
            int t = Math.Clamp(rel.Trust + trustDelta, -100, 100);
            agent.Memory.SetAffinity(playerId, new AffinityRecord(
                (sbyte)w, (sbyte)t, rel.Fear, rel.Respect, rel.InteractionCount, tick, rel.Stage, rel.KnownFacts, rel.TalkFlags));
        }
    }
}
