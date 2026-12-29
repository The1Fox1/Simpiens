using System;
using System.Collections.Generic;
using Simpiens.Cognition;
using Simpiens.Cognition.Contracts;
using Simpiens.Cognition.Social;
using Simpiens.Diagnostics;
using Simpiens.Intervention;
using Simpiens.Narrative;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Guild;
using Simpiens.Simulation.Items;
using Simpiens.Simulation.Skills;
using Simpiens.Simulation.Social;
using Simpiens.Simulation.Workshops;
using ZLogger;

namespace Simpiens.Simulation.Life
{
    /// <summary>
    /// Deterministic draw, progress tracking, fulfilment, and petition execution for resident aspirations
    /// (Epic LIFE-3, L7.0–L7.2, Q1–Q3). Pure eligibility/draw helpers allocate nothing; mutators run strictly on the main thread.
    /// </summary>
    public static class AspirationRules
    {
        public const int MaxOpenPetitions = 3;
        public const uint FollowOnCooldownTicks = DayClock.TicksPerDay * 3;
        public const uint EvaluationIntervalTicks = 120;
        public const uint MinPetitionTick = DayClock.TicksPerDay;
        public const uint OutpostPetitionGapTicks = DayClock.TicksPerDay * 3 / 2;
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
            AspirationKind exclude = AspirationKind.None,
            bool isArtisan = false,
            bool isGuildMember = false,
            uint gold = 0u,
            bool hasKeepsake = false,
            int bestBondStageScore = 0)
        {
            var all = AspirationTable.All;
            Span<float> weights = stackalloc float[AspirationTable.Capacity];
            float total = 0f;

            bool hasCraftPassion = false;
            bool hasCombatPassion = false;
            int bestSkill = 0;
            int bestCraft = 0;
            var allSkills = SkillTable.All;
            for (int i = 0; i < allSkills.Count; i++)
            {
                var s = allSkills[i];
                int lv = skills.Level(s.Id);
                if (lv > bestSkill) bestSkill = lv;
                bool isCraft = s.Use == SkillUse.Make || s.Use == SkillUse.Harvest;
                if (isCraft && lv > bestCraft) bestCraft = lv;
                if (traits.PassionFor(s.Id) >= Passion.Keen)
                {
                    if (isCraft) hasCraftPassion = true;
                    else if (s.Use == SkillUse.MeleeFight || s.Use == SkillUse.RangedFight || s.Use == SkillUse.Lead) hasCombatPassion = true;
                }
            }

            uint artisanTarget = AspirationTable.TargetOf(AspirationKind.BecomeAnArtisan);
            uint masterTarget = AspirationTable.TargetOf(AspirationKind.MasterACraft);
            uint nameTarget = AspirationTable.TargetOf(AspirationKind.EarnAName);
            uint fortuneTarget = AspirationTable.TargetOf(AspirationKind.BuildAFortune);

            for (int i = 0; i < all.Count; i++)
            {
                var kind = all[i].Id;
                bool alreadySatisfied = kind switch
                {
                    AspirationKind.BecomeAnArtisan => isArtisan || bestCraft >= (int)artisanTarget,
                    AspirationKind.MasterACraft => bestSkill >= (int)masterTarget,
                    AspirationKind.JoinTheGuild => isGuildMember,
                    AspirationKind.EarnAName => traits.Epithet != Epithet.None || traits.Count(Deed.CreatureSlain) >= (int)nameTarget,
                    AspirationKind.BuildAFortune => gold >= fortuneTarget || (gold >= 100u && hasKeepsake),
                    AspirationKind.FindACompanion => bestBondStageScore >= 2,
                    _ => false,
                };
                if (kind == exclude || alreadySatisfied)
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
                    var skills = agent.Skills;
                    int craft = BestSkillLevelFor(in skills, static use => use == SkillUse.Make || use == SkillUse.Harvest);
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
                    var allSkills = SkillTable.All;
                    for (int i = 0; i < allSkills.Count; i++)
                    {
                        int lv = agent.Skills.Level(allSkills[i].Id);
                        if (lv > best) best = lv;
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
                    var skills = agent.Skills;
                    int combat = BestSkillLevelFor(in skills, static use => use == SkillUse.MeleeFight || use == SkillUse.RangedFight || use == SkillUse.Lead);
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
            var def = PetitionTable.Get(life.PetitionKind);
            uint cooldown = def?.CooldownTicks ?? PetitionTable.DefaultCooldownTicks;
            return tick - life.PetitionAt >= cooldown;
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

        /// <summary>
        /// Re-draws a spawn aspiration if a resident began already satisfying it (e.g. a Tavern Hall owner starting as an artisan
        /// after <see cref="SimulationManager.OpenBusinesses"/> runs). Never emits thoughts or chronicle events.
        /// </summary>
        public static void ReconcileSpawnAspiration(SimulationManager sim, AgentState agent, ulong seed)
        {
            if (sim == null || agent == null || agent.IsDrifter) return;
            bool isArtisan = sim.Workshops != null && sim.Workshops.IsArtisan(agent.AgentId);
            bool isGuildMember = sim.Guild != null && sim.Guild.IsMember(agent.AgentId);
            if (isArtisan && agent.Life.AspirationKind == AspirationKind.BecomeAnArtisan
                || isGuildMember && agent.Life.AspirationKind == AspirationKind.JoinTheGuild)
            {
                var redrawn = Draw(seed, agent.AgentId, agent.Personality, agent.Traits, agent.Skills,
                    tick: 0, exclude: AspirationKind.None, isArtisan: isArtisan, isGuildMember: isGuildMember);
                var life = agent.Life;
                life.SetAspiration(redrawn, 0u);
                agent.Life = life;
            }
        }

        /// <summary>
        /// Periodic main-thread pass (zero allocations): expires stale petitions quietly, updates aspiration progress
        /// and fulfilments, rolls distinct follow-on aspirations after cooldown, and raises eligible petitions up to
        /// <see cref="MaxOpenPetitions"/>.
        /// </summary>
        public static void EvaluateTick(SimulationManager sim, uint tick)
        {
            if (sim == null) return;
            var entities = sim.WorldRegistry?.ActiveEntities;
            if (entities == null || entities.Count == 0) return;

            int openCount = 0;
            uint latestPetitionAt = 0u;
            // First pass: expire stale petitions quietly so new slots and outpost gap are accurate
            for (int i = 0; i < entities.Count; i++)
            {
                var agent = entities[i]?.Agent;
                if (agent == null || agent.HasLeft || agent.IsDrifter) continue;
                var life = agent.Life;
                if (life.HasOpenPetition)
                {
                    if (IsPetitionExpired(in life, tick))
                    {
                        agent.ResolvePetition(PetitionState.Expired, tick);
                    }
                    else
                    {
                        openCount++;
                    }
                }
                life = agent.Life;
                if (life.PetitionAt > latestPetitionAt && (life.HasOpenPetition || life.PetitionState == PetitionState.Granted || life.PetitionState == PetitionState.Declined || life.PetitionState == PetitionState.Expired))
                    latestPetitionAt = life.PetitionAt;
            }
            bool gapClear = latestPetitionAt == 0u || (tick >= latestPetitionAt && tick - latestPetitionAt >= OutpostPetitionGapTicks);

            // Second pass: progress, fulfilment, follow-on, and petition raising
            for (int i = 0; i < entities.Count; i++)
            {
                var entity = entities[i];
                var agent = entity?.Agent;
                if (agent == null || agent.HasLeft || agent.IsDrifter) continue;

                bool isArtisan = sim.Workshops != null && sim.Workshops.IsArtisan(agent.AgentId);
                bool isGuildMember = sim.Guild != null && sim.Guild.IsMember(agent.AgentId);
                int bestBond = BestCompanionScore(sim, agent);
                uint currentGold = agent.Inventory != null && agent.Inventory.Gold > 0 ? (uint)agent.Inventory.Gold : 0u;

                var life = agent.Life;
                if (!life.HasAspiration)
                {
                    var drawn = Draw(sim.Seed, agent.AgentId, agent.Personality, agent.Traits, agent.Skills, tick,
                        isArtisan: isArtisan, isGuildMember: isGuildMember, gold: currentGold, hasKeepsake: life.KeepsakeCount > 0, bestBondStageScore: bestBond);
                    agent.SetAspiration(drawn, tick);
                    life = agent.Life;
                }

                if (life.IsAspirationFulfilled)
                {
                    if ((life.AspirationFlags & CrawlerLife.AspirationFlagFollowOn) == 0
                        && tick >= life.AspirationSince && tick - life.AspirationSince >= FollowOnCooldownTicks)
                    {
                        var next = Draw(sim.Seed, agent.AgentId, agent.Personality, agent.Traits, agent.Skills, tick,
                            exclude: life.AspirationKind, isArtisan: isArtisan, isGuildMember: isGuildMember,
                            gold: currentGold, hasKeepsake: life.KeepsakeCount > 0, bestBondStageScore: bestBond);
                        agent.SetAspiration(next, tick, keepFollowOnFlag: true);
                    }
                    continue;
                }

                uint progress = ComputeProgress(life.AspirationKind, agent, isArtisan, isGuildMember, bestBond, out bool fulfilled);
                agent.SetAspirationProgress(progress);

                uint target = AspirationTable.TargetOf(life.AspirationKind);
                if (!fulfilled && target > 0u && progress * 2u >= target
                    && (life.AspirationFlags & CrawlerLife.AspirationFlagHalfwayThought) == 0)
                {
                    agent.SetAspirationFlag(CrawlerLife.AspirationFlagHalfwayThought);
                    agent.Think(Thought.AspirationProgress, tick);
                }

                if (fulfilled)
                {
                    agent.FulfilAspiration(tick, target);
                    agent.Think(Thought.AspirationFulfilled, tick);
                    int sectorId = sim.GetSectorForPosition(entity.Position);
                    sim.Chronicle?.RecordEvent(new ChronicleEvent(
                        ChronicleEventType.AspirationFulfilled,
                        agent.AgentId,
                        default,
                        sectorId,
                        tick,
                        ChronicleIntensity.Dramatic,
                        (byte)life.AspirationKind));
                    continue;
                }

                if (gapClear && openCount < MaxOpenPetitions && CanOpenPetition(in life, tick))
                {
                    if (TryPickPetition(sim, entity, agent, life.AspirationKind, isArtisan, isGuildMember, tick, out var petKind, out uint petTarget))
                    {
                        agent.OpenPetition(petKind, petTarget, tick);
                        openCount++;
                        gapClear = false;
                        int sectorId = sim.GetSectorForPosition(entity.Position);
                        sim.Chronicle?.RecordEvent(new ChronicleEvent(
                            ChronicleEventType.PetitionRaised,
                            agent.AgentId,
                            SimulationManager.PlayerEntityId,
                            sectorId,
                            tick,
                            ChronicleIntensity.Notable,
                            (byte)petKind));
                    }
                }
            }
        }

        /// <summary>
        /// Drains <see cref="InfluenceCommandType.AnswerPetition"/> on the main thread.
        /// Granting dispatches strictly through existing authoritative handlers and leaves the petition Open on refusal.
        /// </summary>
        public static bool AnswerPetition(SimulationManager sim, EntityId crawlerId, bool grant, uint tick)
        {
            if (sim == null || crawlerId.IsEmpty) return false;
            var entity = sim.WorldRegistry?.GetEntity(crawlerId);
            var agent = entity?.Agent;
            if (agent == null || agent.HasLeft || !agent.Life.HasOpenPetition) return false;

            var kind = agent.Life.PetitionKind;
            uint target = agent.Life.PetitionTarget;
            var def = PetitionTable.Get(kind);
            if (def == null) return false;

            int sectorId = sim.GetSectorForPosition(entity.Position);

            if (!grant)
            {
                agent.ResolvePetition(PetitionState.Declined, tick);
                agent.Think(Thought.PetitionDeclined, tick);
                AdjustPlayerStanding(agent, SimulationManager.PlayerEntityId, def.DeclineWarmth, def.DeclineTrust, tick);
                sim.Chronicle?.RecordEvent(new ChronicleEvent(
                    ChronicleEventType.PetitionAnswered,
                    agent.AgentId,
                    SimulationManager.PlayerEntityId,
                    sectorId,
                    tick,
                    ChronicleIntensity.Notable,
                    0f));
                return true;
            }

            if (!TryExecuteGrant(sim, agent, kind, target, tick))
            {
                SimLog.Intervention.ZLogInformation($"Petition {PetitionTable.NameOf(kind)} for {SimLog.Agent(crawlerId)} could not be granted yet; keeping open");
                return false;
            }

            agent.ResolvePetition(PetitionState.Granted, tick);
            agent.Think(Thought.PetitionGranted, tick);
            AdjustPlayerStanding(agent, SimulationManager.PlayerEntityId, def.GrantWarmth, def.GrantTrust, tick);
            sim.Chronicle?.RecordEvent(new ChronicleEvent(
                ChronicleEventType.PetitionAnswered,
                agent.AgentId,
                SimulationManager.PlayerEntityId,
                sectorId,
                tick,
                ChronicleIntensity.Notable,
                1f));
            return true;
        }

        private static int BestSkillLevelFor(in SkillSet skills, Func<SkillUse, bool> match)
        {
            int best = 0;
            var all = SkillTable.All;
            for (int i = 0; i < all.Count; i++)
            {
                if (!match(all[i].Use)) continue;
                int lv = skills.Level(all[i].Id);
                if (lv > best) best = lv;
            }
            return best;
        }

        private static int BestCompanionScore(SimulationManager sim, AgentState agent)
        {
            if (agent?.Memory == null) return 0;
            if (agent.Life.HasPartner)
            {
                var partner = sim?.WorldRegistry?.GetEntity(agent.Life.PartnerId)?.Agent;
                if (partner != null && !partner.HasLeft) return 4;
            }
            if (agent.Life.IsCourting)
            {
                var partner = sim?.WorldRegistry?.GetEntity(agent.Life.PartnerId)?.Agent;
                if (partner != null && !partner.HasLeft) return 3;
            }
            int best = 0;
            var playerId = SimulationManager.PlayerEntityId;
            foreach (var pair in agent.Memory.AffinityMap)
            {
                if (pair.Key == playerId || pair.Key == agent.AgentId) continue;
                var peer = sim?.WorldRegistry?.GetEntity(pair.Key)?.Agent;
                if (peer == null || peer.HasLeft) continue;
                int score = BondStageTable.CompanionScoreOf(pair.Value.Stage);
                if (score > best) best = score;
            }
            return best;
        }

        private static bool TryPickPetition(
            SimulationManager sim,
            WorldEntity entity,
            AgentState agent,
            AspirationKind aspiration,
            bool isArtisan,
            bool isGuildMember,
            uint tick,
            out PetitionKind kind,
            out uint target)
        {
            kind = PetitionKind.None;
            target = 0u;

            switch (aspiration)
            {
                case AspirationKind.BecomeAnArtisan:
                    if (!isArtisan && !isGuildMember)
                    {
                        int station = FindOpenArtisanStation(sim, agent, tick);
                        if (station >= 0)
                        {
                            kind = PetitionKind.HireAtStation;
                            target = (uint)(station + 1);
                            return true;
                        }
                    }
                    break;

                case AspirationKind.MasterACraft:
                    if ((isArtisan || isGuildMember) && TryFindSponsorableTechnique(sim, agent, tick, out var tech))
                    {
                        kind = PetitionKind.SponsorTechnique;
                        target = (uint)(ushort)tech;
                        return true;
                    }
                    if (!isArtisan && !isGuildMember)
                    {
                        int station = FindOpenArtisanStation(sim, agent, tick);
                        if (station >= 0)
                        {
                            kind = PetitionKind.HireAtStation;
                            target = (uint)(station + 1);
                            return true;
                        }
                    }
                    break;

                case AspirationKind.JoinTheGuild:
                    if (!isGuildMember && !isArtisan && sim.Guild != null
                        && sim.Guild.Members.Count < sim.Economy.Guild.MaxMembers)
                    {
                        ushort wage = GuildRules.AskingWage(agent, sim.Economy.Guild);
                        if (sim.Guild.CanRecruit(sim, agent.AgentId, wage, tick) == GuildRules.Check.Ok)
                        {
                            kind = PetitionKind.RecruitToGuild;
                            target = wage;
                            return true;
                        }
                    }
                    break;

                case AspirationKind.EarnAName:
                {
                    int lair = FindOpenHuntLair(sim);
                    if (lair >= 0)
                    {
                        kind = PetitionKind.PostHunt;
                        target = (uint)(lair + 1);
                        return true;
                    }
                    break;
                }

                case AspirationKind.BuildAFortune:
                {
                    uint gold = agent.Inventory != null && agent.Inventory.Gold > 0 ? (uint)agent.Inventory.Gold : 0u;
                    if (gold >= 60u)
                    {
                        var good = FindPersonalGoodForTaste(agent.Life.TasteLike);
                        if (good != ItemType.None && IsPersonalGoodOutOfStock(sim, good))
                        {
                            kind = PetitionKind.RestockPersonalGood;
                            target = (uint)(byte)good;
                            return true;
                        }
                    }
                    break;
                }

                case AspirationKind.FindACompanion:
                {
                    var desired = FindMissingTasteGoodForWarmPeer(sim, agent);
                    if (desired != ItemType.None)
                    {
                        kind = PetitionKind.RestockPersonalGood;
                        target = (uint)(byte)desired;
                        return true;
                    }
                    break;
                }
            }

            return false;
        }

        private static int FindOpenArtisanStation(SimulationManager sim, AgentState agent, uint tick)
        {
            var workshops = sim.Workshops;
            if (workshops == null) return -1;
            for (int i = 0; i < workshops.Count; i++)
            {
                var state = workshops[i];
                var def = workshops.DefinitionAt(i);
                var row = StationTable.Get(def.Kind);
                if (!state.Built || row == null || row.Worker != StationWorker.Artisan) continue;
                if (workshops.ArtisanAt(i) != default) continue;
                ushort wage = WorkshopRules.AskingWage(agent, sim.Economy.Workshops, sim.Economy.Guild);
                if (workshops.CanHire(sim, agent.AgentId, i, wage, tick) == WorkshopRules.Check.Ok) return i;
            }
            return -1;
        }

        private static bool TryFindSponsorableTechnique(SimulationManager sim, AgentState agent, uint tick, out Technique technique)
        {
            technique = Technique.None;
            var skills = SkillTable.All;
            for (int s = 0; s < skills.Count; s++)
            {
                var skillId = skills[s].Id;
                var held = agent.Skills.Band(skillId);
                for (int b = (int)SkillBand.Apprentice; b <= (int)SkillBand.Master; b++)
                {
                    var band = (SkillBand)b;
                    if (held < band) break;
                    var options = TechniqueTable.Options(skillId, band);
                    for (int i = 0; i < options.Count; i++)
                    {
                        var candidate = options[i].Id;
                        if (SponsorRules.CheckSponsor(sim.Guild, sim.Workshops, sim, agent.AgentId, candidate, tick, out _) == SponsorRules.Check.Ok)
                        {
                            technique = candidate;
                            return true;
                        }
                    }
                }
            }
            return false;
        }

        private static int FindOpenHuntLair(SimulationManager sim)
        {
            var creatures = sim.Creatures;
            if (creatures == null) return -1;
            var lairs = creatures.Lairs;
            for (int l = 0; l < lairs.Count; l++)
            {
                if (!creatures.IsCharted(l) || lairs[l].Alive == 0 || lairs[l].Definition.GuardsGate
                    || Simpiens.Simulation.Creatures.CreatureCatalog.Get(lairs[l].Definition.Kind)?.IsBoss == true) continue;
                bool hasHunt = false;
                var hunts = sim.Hunts;
                for (int h = 0; h < hunts.Count; h++)
                {
                    if (hunts[h].LairIndex == l) { hasHunt = true; break; }
                }
                if (!hasHunt) return l;
            }
            return -1;
        }

        private static bool IsPersonalGoodOutOfStock(SimulationManager sim, ItemType item)
        {
            var stalls = sim.ActiveStalls;
            for (int i = 0; i < stalls.Count; i++)
            {
                if (stalls[i].Trades(item) && stalls[i].StockOf(item) == 0) return true;
            }
            return false;
        }

        private static ItemType FindMissingTasteGoodForWarmPeer(SimulationManager sim, AgentState agent)
        {
            if (agent?.Memory == null) return ItemType.None;
            var playerId = SimulationManager.PlayerEntityId;
            int bestWarmth = int.MinValue;
            EntityId bestPeer = default;
            ItemType bestGood = ItemType.None;
            foreach (var pair in agent.Memory.AffinityMap)
            {
                if (pair.Key == playerId || pair.Key == agent.AgentId) continue;
                if (pair.Value.Warmth < 25 || !pair.Value.HasKnownFact(KnownFact.Taste)) continue;
                var peer = sim.WorldRegistry?.GetEntity(pair.Key)?.Agent;
                if (peer == null || peer.HasLeft || peer.IsDrifter) continue;
                var good = FindPersonalGoodForTaste(peer.Life.TasteLike);
                if (good == ItemType.None || !IsPersonalGoodOutOfStock(sim, good)) continue;
                if (pair.Value.Warmth > bestWarmth || (pair.Value.Warmth == bestWarmth && pair.Key.CompareTo(bestPeer) < 0))
                {
                    bestWarmth = pair.Value.Warmth;
                    bestPeer = pair.Key;
                    bestGood = good;
                }
            }
            return bestGood;
        }

        private static bool TryExecuteGrant(SimulationManager sim, AgentState agent, PetitionKind kind, uint target, uint tick)
        {
            switch (kind)
            {
                case PetitionKind.HireAtStation:
                {
                    var workshops = sim.Workshops;
                    if (workshops == null) return false;
                    int stationIndex = target > 0u ? (int)target - 1 : -1;
                    if (stationIndex < 0 || stationIndex >= workshops.Count || !workshops[stationIndex].Built || workshops.ArtisanAt(stationIndex) != default)
                        stationIndex = FindOpenArtisanStation(sim, agent, tick);
                    if (stationIndex < 0) return false;
                    ushort wage = WorkshopRules.AskingWage(agent, sim.Economy.Workshops, sim.Economy.Guild);
                    workshops.Hire(sim, agent.AgentId, stationIndex, wage, tick);
                    return workshops.IsArtisan(agent.AgentId);
                }

                case PetitionKind.RecruitToGuild:
                {
                    if (sim.Guild == null) return false;
                    ushort currentAsking = GuildRules.AskingWage(agent, sim.Economy.Guild);
                    ushort wage = target > 0u ? Math.Max((ushort)Math.Min(target, ushort.MaxValue), currentAsking) : currentAsking;
                    sim.Guild.Recruit(sim, agent.AgentId, wage, tick);
                    return sim.Guild.IsMember(agent.AgentId);
                }

                case PetitionKind.PostHunt:
                {
                    int lairIndex = target > 0u ? (int)target - 1 : -1;
                    var creatures = sim.Creatures;
                    if (creatures == null || lairIndex < 0 || lairIndex >= creatures.Lairs.Count || creatures.Lairs[lairIndex].Alive <= 0)
                        lairIndex = FindOpenHuntLair(sim);
                    if (lairIndex < 0 || sim.ActiveStalls.Count == 0) return false;
                    int beforeCount = sim.Hunts.Count;
                    var stallId = sim.ActiveStalls[0].StallEntityId;
                    sim.ExecutePostBountyCommand(new PostBountyCommand(
                        0, BountyType.Hunt, 0, ItemType.None, 1, (ushort)HuntPetitionReward, HuntPetitionDurationTicks,
                        default, stallId, (byte)lairIndex, default), tick);
                    return sim.Hunts.Count > beforeCount;
                }

                case PetitionKind.SponsorTechnique:
                {
                    var tech = (Technique)(ushort)target;
                    if (tech == Technique.None) return false;
                    return SponsorRules.Sponsor(sim.Guild, sim.Workshops, sim, agent.AgentId, tech, tick) == SponsorRules.Check.Ok;
                }

                case PetitionKind.RestockPersonalGood:
                {
                    var item = (ItemType)(byte)target;
                    var def = ItemCatalog.Get(item);
                    var stalls = sim.ActiveStalls;
                    if (def == null || !def.Is(ItemCategory.Personal) || stalls.Count == 0) return false;
                    int stallIndex = -1;
                    for (int i = 0; i < stalls.Count; i++)
                    {
                        if (stalls[i].Trades(item)) { stallIndex = i; break; }
                    }
                    if (stallIndex < 0) return false;
                    var stall = stalls[stallIndex];
                    uint wholesale = sim.Supply != null ? sim.Supply.Tuning.Terms(item).Price : 0u;
                    if (wholesale == 0u) wholesale = (uint)Math.Max(1, sim.Economy.Terms(item).StallPrice / 2);
                    if (stall.TreasuryGold < wholesale) return false;
                    int stock = stall.StockOf(item);
                    var updated = stall.WithTreasury(stall.TreasuryGold - wholesale).WithStock(item, (ushort)(stock + 1));
                    sim.UpdateStall(updated);
                    sim.EconomyLedger?.RecordSink(wholesale, SupplyService.PersonalSinkName);
                    return true;
                }

                default:
                    return false;
            }
        }
    }
}
