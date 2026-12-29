using System;
using System.Collections.Generic;
using Simpiens.Cognition;
using Simpiens.Cognition.Social;
using Simpiens.Core.Session;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Items;
using Simpiens.Simulation.Life;
using Simpiens.Simulation.Places;
using Simpiens.Simulation.Skills;
using Simpiens.Simulation.Social;
using Simpiens.Simulation.Workshops;
using Simpiens.Simulation.World;

namespace Simpiens.Simulation.Descent
{
    /// <summary>
    /// Deterministic Story Director selector that plans who descends to the next floor and what gold/stock transfers
    /// (Epic 12, D1.3, Q2–Q3). Order:
    ///   1. Guild members and patron-hired Artisans.
    ///   2. Non-guild partners (<see cref="BondStageTable.IsPartner"/>) of any crawler in Pass 1.
    ///   3. Configurable share (default 15%) of remaining unaffiliated residents ranked by story potential
    ///      <c>(StoryScore desc, CrawlerId asc)</c>.
    /// </summary>
    public static class DescentFollowerSelector
    {
        public static DescentPlan BuildPlan(SessionHost host, FloorDefinition nextFloor, float? storyShareOverride = null)
        {
            if (host == null) throw new ArgumentNullException(nameof(host));
            if (nextFloor == null) throw new ArgumentNullException(nameof(nextFloor));

            var sim = host.Simulation as SimulationManager;
            var map = host.ActiveMap;
            var states = host.CrawlerStates;
            var descending = new List<DescentCandidate>(states.Count);
            var staying = new List<DescentCandidate>(states.Count);
            var picked = new HashSet<EntityId>();
            var pass1Names = new Dictionary<EntityId, string>();
            var coreNames = new Dictionary<EntityId, string>();
            var remaining = new List<AgentState>(states.Count);

            // Pass 1: Guild members & patron-hired artisans
            for (int i = 0; i < states.Count; i++)
            {
                var st = states[i];
                if (st == null || st.HasLeft || st.IsDrifter) continue;
                string name = string.IsNullOrEmpty(st.GivenName) ? $"Crawler {i + 1}" : st.GivenName;
                if (sim != null && sim.Guild.IsMember(st.AgentId))
                {
                    descending.Add(new DescentCandidate(st.AgentId, name, DescentRole.GuildMember, 1000, "Guild member"));
                    picked.Add(st.AgentId);
                    pass1Names[st.AgentId] = name;
                    coreNames[st.AgentId] = name;
                }
                else if (sim != null && sim.Workshops.TryGetContract(st.AgentId, out var contract) && contract.ForPatron)
                {
                    descending.Add(new DescentCandidate(st.AgentId, name, DescentRole.HiredArtisan, 950, "Hired artisan"));
                    picked.Add(st.AgentId);
                    pass1Names[st.AgentId] = name;
                    coreNames[st.AgentId] = name;
                }
                else
                {
                    remaining.Add(st);
                }
            }

            // Pass 2: Non-guild Partners of any Pass 1 crawler
            var afterPartners = new List<AgentState>(remaining.Count);
            for (int i = 0; i < remaining.Count; i++)
            {
                var st = remaining[i];
                string partnerName = FindPartnerIn(st, states, pass1Names);
                if (partnerName != null)
                {
                    string name = string.IsNullOrEmpty(st.GivenName) ? st.AgentId.ToString() : st.GivenName;
                    descending.Add(new DescentCandidate(st.AgentId, name, DescentRole.Partner, 900, $"Partner of {partnerName}"));
                    picked.Add(st.AgentId);
                    coreNames[st.AgentId] = name;
                }
                else
                {
                    afterPartners.Add(st);
                }
            }

            // Pass 3: Story Director picks configurable % (default 15%) of remaining unaffiliated residents
            float share = storyShareOverride ?? nextFloor.StoryFollowerShare;
            share = share < 0f ? 0f : share > 1f ? 1f : share;
            var scored = new List<DescentCandidate>(afterPartners.Count);
            for (int i = 0; i < afterPartners.Count; i++)
            {
                var st = afterPartners[i];
                int score = ScoreCandidate(st, sim, coreNames, picked, out string reason);
                string name = string.IsNullOrEmpty(st.GivenName) ? st.AgentId.ToString() : st.GivenName;
                scored.Add(new DescentCandidate(st.AgentId, name, DescentRole.StoryFollower, score, reason));
            }
            scored.Sort((a, b) =>
            {
                int cmp = b.StoryScore.CompareTo(a.StoryScore);
                return cmp != 0 ? cmp : a.CrawlerId.CompareTo(b.CrawlerId);
            });

            int take = scored.Count > 0 && share > 0f
                ? Math.Clamp((int)MathF.Round(scored.Count * share, MidpointRounding.AwayFromZero), 1, scored.Count)
                : 0;
            for (int i = 0; i < scored.Count; i++)
            {
                var cand = scored[i];
                if (i < take)
                {
                    descending.Add(cand);
                    picked.Add(cand.CrawlerId);
                }
                else
                {
                    staying.Add(new DescentCandidate(cand.CrawlerId, cand.GivenName, DescentRole.StaysBehind, cand.StoryScore, "Stays on upper floor"));
                }
            }

            uint carriedTreasury = 0;
            uint bountyRefund = 0;
            uint carriedLoan = 0;
            int carriedStock = 0;
            int carriedMasterpieces = sim != null ? sim.Workshops.Masterpieces.Count : 0;
            if (sim != null)
            {
                if (sim.ActiveStalls.Count > 0)
                {
                    var stall = sim.ActiveStalls[0];
                    carriedTreasury = stall.TreasuryGold;
                    for (int g = 0; g < TradeStallData.GoodsCapacity; g++)
                    {
                        var good = stall.GoodAt(g);
                        if (good.Item != ItemType.None) carriedStock += good.Stock;
                    }
                }
                carriedLoan = sim.EconomyLedger != null ? sim.CaravanLoanBalance : 0u;
                var bounties = sim.ActiveBounties;
                for (int b = 0; b < bounties.Count; b++)
                {
                    bountyRefund += sim.EconomyLedger != null ? sim.EconomyLedger.GetEscrowAmount(bounties[b].BountyId) : 0u;
                }
            }

            uint salvageRefund = ComputeSalvageRefund(sim, map);
            int newArrivals = Math.Max(nextFloor.MinNewArrivals, nextFloor.TargetResidentCount - descending.Count);

            return new DescentPlan(
                fromFloorIndex: host.CurrentFloorIndex,
                toFloorIndex: nextFloor.Index,
                toFloorId: nextFloor.Id,
                toFloorName: nextFloor.DisplayName,
                descending: descending,
                staying: staying,
                carriedTreasuryGold: carriedTreasury,
                openBountyRefundGold: bountyRefund,
                salvageRefundGold: salvageRefund,
                carriedLoanBalance: carriedLoan,
                carriedStockUnits: carriedStock,
                carriedMasterpieces: carriedMasterpieces,
                newArrivalsCount: newArrivals);
        }

        /// <summary>50% gold salvage refund for player-built non-business stations and player-placed decor (Epic 12, Q2).</summary>
        public static uint ComputeSalvageRefund(SimulationManager sim, MapDefinition map)
        {
            if (sim == null || map == null) return 0u;
            var economy = sim.Economy ?? EconomyTuning.Default;
            uint refund = 0u;

            var workshops = sim.Workshops;
            for (int i = 0; i < workshops.Count; i++)
            {
                if (!workshops[i].Built || workshops.IsBusinessStation(i)) continue;
                refund += economy.Workshops.CostOf(workshops[i].Kind) / 2u;
            }

            var decor = sim.Decor;
            int slotCount = Math.Min(decor.Count, map.DecorSlots.Count);
            for (int s = 0; s < slotCount; s++)
            {
                var current = decor.PieceIn(s);
                if (current == DecorKind.None || current == map.DecorSlots[s].Piece) continue;
                refund += economy.Decor.PriceOf(current) / 2u;
            }
            return refund;
        }

        private static string FindPartnerIn(AgentState candidate, IReadOnlyList<AgentState> allStates, Dictionary<EntityId, string> pass1Names)
        {
            string bestName = null;
            EntityId bestId = default;

            // Check direct Life partner link first (Epic LIFE-2)
            if (candidate.Life.HasPartner && pass1Names.TryGetValue(candidate.Life.PartnerId, out var lifePartnerName))
            {
                bestId = candidate.Life.PartnerId;
                bestName = lifePartnerName;
            }

            if (candidate.Memory != null)
            {
                foreach (var pair in candidate.Memory.AffinityMap)
                {
                    if (!BondStageTable.IsPartner(pair.Value.Stage)) continue;
                    if (!pass1Names.TryGetValue(pair.Key, out var name)) continue;
                    if (bestName == null || pair.Key.CompareTo(bestId) < 0)
                    {
                        bestId = pair.Key;
                        bestName = name;
                    }
                }
            }

            // Symmetric check in case only the Pass 1 peer recorded Life.PartnerId or a partner bond
            for (int i = 0; i < allStates.Count; i++)
            {
                var other = allStates[i];
                if (other == null || other.HasLeft || !pass1Names.TryGetValue(other.AgentId, out var name)) continue;
                bool isLifePartner = other.Life.HasPartner && other.Life.PartnerId == candidate.AgentId;
                bool isAffinityPartner = other.Memory != null && other.Memory.AffinityMap.TryGetValue(candidate.AgentId, out var aff) && BondStageTable.IsPartner(aff.Stage);
                if (isLifePartner || isAffinityPartner)
                {
                    if (bestName == null || other.AgentId.CompareTo(bestId) < 0)
                    {
                        bestId = other.AgentId;
                        bestName = name;
                    }
                }
            }
            return bestName;
        }

        private static int ScoreCandidate(AgentState st, SimulationManager sim, Dictionary<EntityId, string> coreNames, HashSet<EntityId> picked, out string reason)
        {
            int score = 0;
            int topReasonWeight = -1;
            string topReason = "Seasoned delver";

            void Consider(int weight, string text)
            {
                if (weight > topReasonWeight)
                {
                    topReasonWeight = weight;
                    topReason = text;
                }
            }

            // Bonds/rivalries with descending Pass 1-2 crawlers
            int bestBondBonus = 0;
            string bestBondReason = null;
            if (st.Memory != null)
            {
                foreach (var pair in st.Memory.AffinityMap)
                {
                    if (!picked.Contains(pair.Key) || !coreNames.TryGetValue(pair.Key, out var peerName)) continue;
                    int bonus = BondStageTable.DescentStoryBonusOf(pair.Value.Stage);
                    if (bonus > bestBondBonus)
                    {
                        bestBondBonus = bonus;
                        bestBondReason = BondStageTable.DescentStoryReasonOf(pair.Value.Stage, peerName);
                    }
                }
            }
            if (bestBondBonus > 0)
            {
                score += bestBondBonus;
                Consider(bestBondBonus, bestBondReason);
            }

            // Active aspiration & progress
            var life = st.Life;
            if (life.HasAspiration && !life.IsAspirationFulfilled)
            {
                uint target = AspirationTable.TargetOf(life.AspirationKind);
                float pct = target > 0 ? Math.Clamp(life.AspirationProgress / (float)target, 0f, 1f) : 0f;
                int aspBonus = 10 + (int)(20f * pct);
                score += aspBonus;
                Consider(aspBonus, $"Pursuing {AspirationTable.DisplayNameOf(life.AspirationKind)}");
            }
            else if (life.IsAspirationFulfilled)
            {
                score += 15;
                Consider(15, "Proven aspirant");
            }

            // Epithet, scars, earned traits
            var traits = st.Traits;
            if (traits.Epithet != Epithet.None)
            {
                score += 15;
                Consider(15, "Named hero");
            }
            if (traits.ScarCount > 0)
            {
                score += 10;
                Consider(10, "Scarred veteran");
            }
            if (traits.TraitCount > 0)
            {
                score += 8;
                Consider(8, "Earned distinction");
            }

            // Skill band depth
            int bestLevel = SkillRules.BestLearnedLevel(st.Skills, out var bestSkill);
            int skillBonus = 4 * Math.Max(0, bestLevel - 2);
            if (skillBonus > 0)
            {
                score += skillBonus;
                var def = SkillTable.Get(bestSkill);
                Consider(skillBonus, def != null ? $"Skilled in {def.DisplayName}" : "Seasoned delver");
            }

            // Active business ownership
            if (sim != null)
            {
                var businesses = sim.Businesses;
                for (int b = 0; b < businesses.Count; b++)
                {
                    if (businesses[b].Owner == st.AgentId)
                    {
                        score += 10;
                        Consider(10, "Tavern keeper");
                        break;
                    }
                }
            }

            // Carrying or wearing a masterpiece
            if (st.Inventory != null)
            {
                bool hasMasterpiece = false;
                for (int s = 0; s < EquipmentSlots.Capacity; s++)
                {
                    if (st.Inventory.GetEquipped((EquipmentSlot)s).IsMasterpiece) { hasMasterpiece = true; break; }
                }
                if (!hasMasterpiece)
                {
                    for (int s = 0; s < st.Inventory.Capacity; s++)
                    {
                        if (st.Inventory.GetSlot(s).IsMasterpiece) { hasMasterpiece = true; break; }
                    }
                }
                if (hasMasterpiece)
                {
                    score += 6;
                    Consider(6, "Masterpiece bearer");
                }
            }

            reason = topReason;
            return score;
        }
    }
}
