using System;
using Simpiens.Cognition;
using Simpiens.Cognition.Memory;
using Simpiens.Cognition.Social;
using Simpiens.Entities;
using Simpiens.Narrative;
using Simpiens.Simulation.Life;
using Simpiens.Simulation.Skills;
using Simpiens.Simulation.Spatial;

namespace Simpiens.Simulation.Social
{
    /// <summary>Outcome record of a completed conversation on the main thread (Epic LIFE-2, L4.2).</summary>
    public readonly struct ConversationResult
    {
        public readonly ConversationTopic Topic;
        public readonly ConversationOutcome Outcome;
        public readonly float Chemistry;
        public readonly int SightingsShared;
        public readonly KnownFact FactsLearned;
        public readonly EntityId RumourSubject;
        public readonly ChronicleIntensity Intensity;

        public ConversationResult(
            ConversationTopic topic,
            ConversationOutcome outcome,
            float chemistry,
            int sightingsShared,
            KnownFact factsLearned,
            EntityId rumourSubject,
            ChronicleIntensity intensity)
        {
            Topic = topic;
            Outcome = outcome;
            Chemistry = chemistry;
            SightingsShared = sightingsShared;
            FactsLearned = factsLearned;
            RumourSubject = rumourSubject;
            Intensity = intensity;
        }
    }

    /// <summary>
    /// Topical conversation engine replacing whole-map gossip dumps (Epic LIFE-2, L4.2, Q2/Q3).
    /// Pure main-thread execution, zero steady-state heap allocations, deterministic on <see cref="SimRandomSalt.Conversation"/>.
    /// </summary>
    public static class ConversationRules
    {
        /// <summary>Maximum spatial sightings transferred in each direction on a <see cref="ConversationTopic.MapShare"/> talk (Q2).</summary>
        public const int MaxSightingsPerTalk = 3;

        /// <summary>Safety-net transfer on non-MapShare topics when the listener knows very few resources, keeping early supply loops brisk.</summary>
        public const int SafetyNetResourceFloor = 4;

        /// <summary>Maximum absolute warmth/trust nudge on a third-party rumour (GossipThirdParty).</summary>
        public const int MaxRumourDelta = 5;

        public static bool CanConverse(AgentState a, AgentState b, uint currentTick, uint cooldownTicks = 300)
        {
            if (a == null || b == null || a.AgentId == b.AgentId) return false;
            if (a.Memory == null || b.Memory == null) return false;
            if (a.IsExhaustionCollapsed || b.IsExhaustionCollapsed || a.IsDowned || b.IsDowned) return false;
            if (a.VisualState == AgentVisualState.Sleeping || b.VisualState == AgentVisualState.Sleeping) return false;
            if (!a.Memory.CanGossipWith(b.AgentId, currentTick, cooldownTicks)) return false;
            if (!b.Memory.CanGossipWith(a.AgentId, currentTick, cooldownTicks)) return false;

            var affA = a.Memory.GetAffinity(b.AgentId, currentTick);
            var affB = b.Memory.GetAffinity(a.AgentId, currentTick);
            if (affA.Trust < -20 || affA.Fear > 60 || affB.Trust < -20 || affB.Fear > 60) return false;
            return true;
        }

        /// <summary>
        /// Runs one topical conversation between <paramref name="a"/> and <paramref name="b"/> on the main thread.
        /// Returns false (with zero mutations) if ineligible or on cooldown.
        /// </summary>
        public static bool TryConverse(
            AgentState a,
            AgentState b,
            ulong seed,
            uint currentTick,
            uint cooldownTicks,
            out ConversationResult result)
        {
            result = default;
            if (!CanConverse(a, b, currentTick, cooldownTicks)) return false;

            var affA = a.Memory.GetAffinity(b.AgentId, currentTick);
            var affB = b.Memory.GetAffinity(a.AgentId, currentTick);
            float chemistry = PairChemistry.Score(seed, a.AgentId, b.AgentId, a.Personality, b.Personality, a.Traits, b.Traits);

            EntityId lo = a.AgentId.CompareTo(b.AgentId) <= 0 ? a.AgentId : b.AgentId;
            var rng = SimRandom.For(seed, lo, currentTick, SimRandomSalt.Conversation);

            int moodA = MoodRules.Of(a.Needs, a.Health, a.IsDowned, a.Life, currentTick);
            int moodB = MoodRules.Of(b.Needs, b.Health, b.IsDowned, b.Life, currentTick);
            bool distressedA = IsDistressed(a, moodA);
            bool distressedB = IsDistressed(b, moodB);

            var topic = PickTopic(a, b, affA, affB, chemistry, distressedA || distressedB, currentTick, ref rng);
            var row = ConversationTable.Get(topic) ?? ConversationTable.Get(ConversationTopic.WorkAndCraft);

            var outcome = RollOutcome(chemistry, moodA, moodB, ref rng);

            // 1. Knowledge exchange: bounded sightings transfer (up to MaxSightingsPerTalk each way on MapShare, or when a Relic Peddler shares road tips)
            bool peddlerTalk = outcome != ConversationOutcome.Awkward
                && ((a.IsDrifter && DrifterArchetypeRules.IsPeddler(a.Life.DrifterArchetype))
                    || (b.IsDrifter && DrifterArchetypeRules.IsPeddler(b.Life.DrifterArchetype)));
            int sightingsShared = 0;
            if (row.Id == ConversationTopic.MapShare || peddlerTalk)
            {
                sightingsShared += TransferBoundedSightings(a.Memory, b.Memory, currentTick, MaxSightingsPerTalk);
                sightingsShared += TransferBoundedSightings(b.Memory, a.Memory, currentTick, MaxSightingsPerTalk);
            }
            else
            {
                // Keep early Day-1 resource discovery resilient even if crawlers talk shop first.
                if (CountKnownResources(b.Memory) < SafetyNetResourceFloor)
                    sightingsShared += TransferBoundedSightings(a.Memory, b.Memory, currentTick, 1);
                if (CountKnownResources(a.Memory) < SafetyNetResourceFloor)
                    sightingsShared += TransferBoundedSightings(b.Memory, a.Memory, currentTick, 1);
            }

            // 2. Social facts & third-party rumours
            KnownFact learned = row.LearnsFacts;
            if (peddlerTalk) learned |= KnownFact.Taste;
            if (MathF.Abs(chemistry) >= 0.35f || outcome != ConversationOutcome.Neutral)
                learned |= KnownFact.ChemistryFelt;

            EntityId rumourSubject = default;
            if (row.Id == ConversationTopic.GossipThirdParty && outcome != ConversationOutcome.Awkward)
            {
                rumourSubject = ShareThirdPartyRumour(a, b, affB.Trust, currentTick);
                if (rumourSubject.IsEmpty)
                    rumourSubject = ShareThirdPartyRumour(b, a, affA.Trust, currentTick);
            }

            // 3. Affinity deltas modulated by pair chemistry
            row.DeltasFor(outcome, out sbyte dW, out sbyte dT, out sbyte dF, out sbyte dR);
            int chemNudge = chemistry >= 0.45f ? 1 : chemistry <= -0.35f ? -1 : 0;
            sbyte adjW = (sbyte)Math.Clamp(dW + chemNudge, -15, 15);

            var nextA = affA.WithInteraction(adjW, dT, dF, dR, currentTick);
            nextA = nextA.WithSocialState(nextA.Stage, nextA.KnownFacts | learned, ConversationTable.UpdateTalkFlags(nextA.TalkFlags, row.Id, outcome));
            a.Memory.SetAffinity(b.AgentId, nextA);

            var nextB = affB.WithInteraction(adjW, dT, dF, dR, currentTick);
            nextB = nextB.WithSocialState(nextB.Stage, nextB.KnownFacts | learned, ConversationTable.UpdateTalkFlags(nextB.TalkFlags, row.Id, outcome));
            b.Memory.SetAffinity(a.AgentId, nextB);

            // 4. Needs, frustration, thoughts & SeeAFriend fulfilment
            float fillFactor = outcome == ConversationOutcome.Warm ? 1.15f : outcome == ConversationOutcome.Awkward ? 0.55f : 1f;
            float socialFill = row.SocialFill * fillFactor;
            a.Social = SimMath.Min(100f, a.Social + socialFill);
            b.Social = SimMath.Min(100f, b.Social + socialFill);

            float relief = outcome == ConversationOutcome.Awkward ? 4f : outcome == ConversationOutcome.Warm ? 18f : 12f;
            a.RelieveFrustration(relief);
            b.RelieveFrustration(relief);

            if (outcome == ConversationOutcome.Awkward)
            {
                a.Think(Thought.AwkwardTalk, currentTick, b.AgentId);
                b.Think(Thought.AwkwardTalk, currentTick, a.AgentId);
            }
            else
            {
                a.Think(Thought.AGoodTalk, currentTick);
                b.Think(Thought.AGoodTalk, currentTick);
                if (row.Id == ConversationTopic.VentAndComfort)
                {
                    if (distressedA) a.Think(Thought.ComfortedBy, currentTick, b.AgentId);
                    if (distressedB) b.Think(Thought.ComfortedBy, currentTick, a.AgentId);
                }
                else if (outcome == ConversationOutcome.Warm && (row.Id == ConversationTopic.BoastAndDeeds || row.Id == ConversationTopic.GossipThirdParty || peddlerTalk))
                {
                    a.Think(Thought.HeardGoodNews, currentTick);
                    b.Think(Thought.HeardGoodNews, currentTick);
                }
            }

            a.Saw(b.AgentId, currentTick);
            b.Saw(a.AgentId, currentTick);

            // 5. Event ledgers, cooldowns & visuals
            a.Memory.EventLedger?.AddEvent(new MemoryEvent(MemoryEventType.GossipShared, b.AgentId, GridPoint.Zero, currentTick));
            b.Memory.EventLedger?.AddEvent(new MemoryEvent(MemoryEventType.GossipReceived, a.AgentId, GridPoint.Zero, currentTick));
            a.Memory.MarkConversed(b.AgentId, currentTick);
            b.Memory.MarkConversed(a.AgentId, currentTick);
            a.TriggerGossipVisual(currentTick);
            b.TriggerGossipVisual(currentTick);

            // Only elevate chronicle intensity when something truly notable happened (keeps 2,048 ring crisp)
            var intensity = row.Intensity;
            if (outcome == ConversationOutcome.Awkward && intensity == ChronicleIntensity.Trivial)
                intensity = ChronicleIntensity.Trivial;

            result = new ConversationResult(row.Id, outcome, chemistry, sightingsShared, learned, rumourSubject, intensity);
            return true;
        }

        private static bool IsDistressed(AgentState agent, int mood) =>
            MoodRules.BandOf(mood) <= MoodBand.Low || agent.Health < 85f || agent.Frustration >= 25f;

        private static bool HasDeedsOrLegend(AgentState agent)
        {
            var t = agent.Traits;
            if (t.Epithet != Epithet.None || t.Calling != Calling.None || t.ScarCount > 0) return true;
            var deeds = DeedTable.All;
            for (int i = 0; i < deeds.Count; i++)
                if (t.Count(deeds[i].Id) > 0) return true;
            return false;
        }

        private static ConversationTopic PickTopic(
            AgentState a, AgentState b,
            in AffinityRecord affA, in AffinityRecord affB,
            float chemistry, bool eitherDistressed, uint currentTick,
            ref SimRandom rng)
        {
            sbyte minW = Math.Min(affA.Warmth, affB.Warmth);
            sbyte minT = Math.Min(affA.Trust, affB.Trust);
            var all = ConversationTable.All;

            Span<int> weights = stackalloc int[ConversationTable.Capacity];
            int totalWeight = 0;

            bool hasNewSighting = HasTransferableSighting(a.Memory, b.Memory, currentTick) || HasTransferableSighting(b.Memory, a.Memory, currentTick);
            bool needResources = CountKnownResources(a.Memory) < 8 || CountKnownResources(b.Memory) < 8;
            bool eitherHasDeeds = HasDeedsOrLegend(a) || HasDeedsOrLegend(b);
            bool hasThirdPeer = HasThirdPeerForRumour(a.Memory, b.AgentId) || HasThirdPeerForRumour(b.Memory, a.AgentId);
            bool needsTasteFact = !affA.HasKnownFact(KnownFact.Taste) || !affB.HasKnownFact(KnownFact.Taste);

            for (int i = 0; i < all.Count; i++)
            {
                var row = all[i];
                if (minW < row.MinWarmth || minT < row.MinTrust) continue;

                int w = row.BaseWeight;
                switch (row.Id)
                {
                    case ConversationTopic.MapShare:
                        if (!hasNewSighting) continue;
                        if (needResources) w = (w * 3) / 2;
                        break;
                    case ConversationTopic.WorkAndCraft:
                        break; // always eligible fallback
                    case ConversationTopic.TasteAndWants:
                        if (!needsTasteFact) w /= 2;
                        break;
                    case ConversationTopic.VentAndComfort:
                        if (!eitherDistressed) continue;
                        break;
                    case ConversationTopic.BoastAndDeeds:
                        if (!eitherHasDeeds) continue;
                        break;
                    case ConversationTopic.GossipThirdParty:
                        if (!hasThirdPeer) continue;
                        break;
                    case ConversationTopic.HeartToHeart:
                        if (chemistry < 0.10f) continue;
                        if (chemistry >= PairChemistry.ClicksThreshold) w = (w * 3) / 2;
                        break;
                }

                // Avoid repeating the exact same topic back-to-back if alternatives exist.
                if (ConversationTable.LastTopicOf(affA.TalkFlags) == row.Id && w > 4) w /= 2;

                weights[(byte)row.Id] = w;
                totalWeight += w;
            }

            if (totalWeight <= 0) return ConversationTopic.WorkAndCraft;

            int roll = (int)(rng.NextFloat() * totalWeight);
            int acc = 0;
            for (int i = 0; i < all.Count; i++)
            {
                int w = weights[(byte)all[i].Id];
                if (w <= 0) continue;
                acc += w;
                if (roll < acc) return all[i].Id;
            }
            return ConversationTopic.WorkAndCraft;
        }

        private static ConversationOutcome RollOutcome(float chemistry, int moodA, int moodB, ref SimRandom rng)
        {
            float moodTerm = ((moodA + moodB) * 0.5f) / 100f * 0.25f;
            float noise = (rng.NextFloat() - 0.5f) * 0.45f;
            float score = chemistry * 0.65f + moodTerm + noise;
            if (score >= 0.12f) return ConversationOutcome.Warm;
            if (score <= -0.28f) return ConversationOutcome.Awkward;
            return ConversationOutcome.Neutral;
        }

        private static bool HasTransferableSighting(AgentMemory from, AgentMemory to, uint currentTick)
        {
            foreach (var kvp in from.SpatialMemoryMap)
            {
                var rec = kvp.Value;
                if (to.IsBlacklisted(rec.EntityId, currentTick)) continue;
                if (!to.SpatialMemoryMap.TryGetValue(rec.EntityId, out var existing) || rec.LastSeenTick > existing.LastSeenTick)
                    return true;
            }
            return false;
        }

        private static int CountKnownResources(AgentMemory mem)
        {
            int count = 0;
            foreach (var kvp in mem.SpatialMemoryMap)
                if (kvp.Value.Type == EntityType.Resource) count++;
            return count;
        }

        /// <summary>
        /// Transfers up to <paramref name="limit"/> highest-priority unknown or fresher spatial sightings from
        /// <paramref name="from"/> to <paramref name="to"/> in deterministic order (unknown resources first, then freshest tick, tie-broken by EntityId).
        /// Zero heap allocations.
        /// </summary>
        internal static int TransferBoundedSightings(AgentMemory from, AgentMemory to, uint currentTick, int limit)
        {
            if (limit <= 0) return 0;
            int cap = Math.Min(limit, MaxSightingsPerTalk);
            Span<SpatialMemoryRecord> best = stackalloc SpatialMemoryRecord[cap];
            Span<int> bestPriority = stackalloc int[cap];
            int count = 0;

            foreach (var kvp in from.SpatialMemoryMap)
            {
                var candidate = kvp.Value;
                if (to.IsBlacklisted(candidate.EntityId, currentTick)) continue;

                bool unknown = !to.SpatialMemoryMap.TryGetValue(candidate.EntityId, out var existing);
                if (!unknown && candidate.LastSeenTick <= existing.LastSeenTick) continue;

                // Priority: unknown resource/anchor > unknown other > fresher resource > fresher other
                int prio = (unknown ? 4 : 0) + (candidate.Type == EntityType.Resource ? 2 : candidate.Type == EntityType.Anchor ? 1 : 0);

                // Insertion-sort into fixed top-K stack buffer
                int pos = count;
                while (pos > 0 && IsBetterSighting(candidate, prio, best[pos - 1], bestPriority[pos - 1]))
                {
                    if (pos < cap)
                    {
                        best[pos] = best[pos - 1];
                        bestPriority[pos] = bestPriority[pos - 1];
                    }
                    pos--;
                }
                if (pos < cap)
                {
                    best[pos] = candidate;
                    bestPriority[pos] = prio;
                    if (count < cap) count++;
                }
            }

            for (int i = 0; i < count; i++)
                to.SpatialMemoryMap[best[i].EntityId] = best[i];
            return count;
        }

        private static bool IsBetterSighting(in SpatialMemoryRecord a, int prioA, in SpatialMemoryRecord b, int prioB)
        {
            if (prioA != prioB) return prioA > prioB;
            if (a.LastSeenTick != b.LastSeenTick) return a.LastSeenTick > b.LastSeenTick;
            return a.EntityId.CompareTo(b.EntityId) < 0;
        }

        private static bool HasThirdPeerForRumour(AgentMemory mem, EntityId otherId)
        {
            foreach (var kvp in mem.AffinityMap)
            {
                if (kvp.Key == otherId || kvp.Key == WorldRegistry.PlayerEntityId) continue;
                if (kvp.Value.InteractionCount > 0 || kvp.Value.KnownFacts != KnownFact.None) return true;
            }
            return false;
        }

        private static EntityId ShareThirdPartyRumour(AgentState speaker, AgentState listener, sbyte listenerTrustInSpeaker, uint currentTick)
        {
            EntityId chosen = default;
            AffinityRecord chosenRec = default;
            int bestSalience = -1;

            foreach (var kvp in speaker.Memory.AffinityMap)
            {
                var subject = kvp.Key;
                if (subject == listener.AgentId || subject == speaker.AgentId || subject == WorldRegistry.PlayerEntityId) continue;
                var rec = speaker.Memory.GetAffinity(subject, currentTick);
                int salience = Math.Abs(rec.Warmth) + (rec.KnownFacts != KnownFact.None ? 25 : 0);
                if (salience > bestSalience || (salience == bestSalience && subject.CompareTo(chosen) < 0))
                {
                    bestSalience = salience;
                    chosen = subject;
                    chosenRec = rec;
                }
            }

            if (chosen.IsEmpty) return default;

            var listenerToSubject = listener.Memory.GetAffinity(chosen, currentTick);
            KnownFact sharedFacts = chosenRec.KnownFacts & (KnownFact.Taste | KnownFact.Passion | KnownFact.Deed | KnownFact.PartnerStatus);

            if (listenerTrustInSpeaker > 0 && Math.Abs(chosenRec.Warmth) >= 15)
            {
                float trustScale = Math.Clamp(listenerTrustInSpeaker / 50f, 0.2f, 1f);
                int delta = (int)MathF.Round((chosenRec.Warmth / 25f) * trustScale * 2f);
                delta = Math.Clamp(delta, -MaxRumourDelta, MaxRumourDelta);
                if (delta != 0)
                    listenerToSubject = listenerToSubject.WithInteraction((sbyte)delta, 0, 0, 0, currentTick);
            }

            if (sharedFacts != KnownFact.None)
                listenerToSubject = listenerToSubject.WithKnownFact(sharedFacts);

            listener.Memory.SetAffinity(chosen, listenerToSubject);
            return chosen;
        }
    }
}
