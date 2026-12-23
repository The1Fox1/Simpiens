using System;
using System.Collections.Generic;
using Simpiens.Cognition;
using Simpiens.Cognition.Social;
using Simpiens.Narrative;
using Simpiens.Simulation.Life;

namespace Simpiens.Simulation.Social
{
    /// <summary>What main-thread event triggered a relationship stage evaluation (Epic LIFE-2, L6.0/L6.2).</summary>
    public enum BondTrigger : byte
    {
        Talk = 0,
        HeartToHeart = 1,
        Gift = 2,
        LovedGift = 3,
        Rescue = 4,
        Contention = 5,
        PeriodicCheck = 6,
    }

    /// <summary>
    /// Relationship stage eligibility, hysteresis, romance checks, and partner-loss transitions (Epic LIFE-2, L6.0–L6.2, Q7/Q9).
    /// Pure eligibility helpers allocate nothing; mutators run strictly on the main thread.
    /// </summary>
    public static class BondRules
    {
        public const int FriendWarmth = 30;
        public const int FriendTrust = 25;
        public const int FriendMinInteractions = 4;
        public const int FriendDropWarmth = 5;

        public const int CloseFriendWarmth = 85;
        public const int CloseFriendTrust = 75;
        public const int CloseFriendMinInteractions = 24;
        public const int CloseFriendDropWarmth = 50;

        public const int ExPartnerReconcileWarmth = 40;
        public const int ExPartnerReconcileTrust = 30;

        public const int RivalWarmth = -25;
        public const int RivalMutualWarmth = -20;
        public const int RivalSumWarmth = -35;
        public const int RivalRecoverWarmth = 5;

        public const int RomanceWarmth = 55;
        public const int RomanceTrust = 45;
        public const int TalkCourtshipWarmth = 70;
        public const int TalkCourtshipTrust = 55;
        public const float MinRomanceChemistry = 0.15f;
        public const int RomanceMinInteractions = 5;

        public const int PartnerWarmth = 65;
        public const int PartnerTrust = 50;

        public const int PartnerBreakupWarmth = 0;
        public const int CourtingDropWarmth = 15;

        public const uint MinCourtshipTick = DayClock.TicksPerDay;
        public const uint MinCourtshipDurationTicks = 900;
        public const uint RejectionCooldownTicks = DayClock.TicksPerDay;
        public const uint BereavementCooldownTicks = DayClock.TicksPerDay * 5;

        public static bool IsEmotionallyStable(AgentState agent, uint tick)
        {
            if (agent == null || agent.HasLeft) return false;
            int mood = MoodRules.Of(agent.Needs, agent.Health, agent.IsDowned, agent.Life, tick);
            if (MoodRules.BandOf(mood) <= MoodBand.Breaking) return false;
            if (ThoughtRules.Holds(agent.Life, Thought.FriendDied, tick)) return false;
            if (ThoughtRules.Holds(agent.Life, Thought.PartnerDied, tick)) return false;
            if (ThoughtRules.Holds(agent.Life, Thought.Heartbroken, tick)) return false;
            return true;
        }

        public static bool IsFreeToCourt(AgentState agent, uint tick)
        {
            if (agent == null || agent.HasLeft || agent.IsDrifter) return false;
            if (agent.Life.HasPartner || agent.Life.IsCourting) return false;
            if (agent.Life.IsBereavedAt(tick, BereavementCooldownTicks)) return false;
            return true;
        }

        public static bool IsOnRejectionCooldown(AgentState agent, uint tick)
        {
            if (agent == null || agent.Life.LastBondActionAt == 0 || tick < agent.Life.LastBondActionAt) return false;
            bool cooled = agent.Life.PartnerKind == PartnerKind.None
                || (agent.Life.PartnerKind == PartnerKind.Courting && agent.Life.LastBondActionAt > agent.Life.BondSince);
            return cooled && tick - agent.Life.LastBondActionAt < RejectionCooldownTicks;
        }

        public static bool CanCourt(AgentState a, AgentState b, in AffinityRecord affA, in AffinityRecord affB, float chemistry, uint tick, BondTrigger trigger = BondTrigger.LovedGift)
        {
            if (trigger == BondTrigger.Talk || trigger == BondTrigger.Contention || trigger == BondTrigger.PeriodicCheck) return false;
            if (a == null || b == null || a.AgentId == b.AgentId) return false;
            if (tick < MinCourtshipTick) return false;
            if (!IsFreeToCourt(a, tick) || !IsFreeToCourt(b, tick)) return false;
            if (!IsEmotionallyStable(a, tick) || !IsEmotionallyStable(b, tick)) return false;
            if (IsOnRejectionCooldown(a, tick) || IsOnRejectionCooldown(b, tick)) return false;
            int minW = trigger == BondTrigger.HeartToHeart ? TalkCourtshipWarmth : RomanceWarmth;
            int minT = trigger == BondTrigger.HeartToHeart ? TalkCourtshipTrust : RomanceTrust;
            if (affA.Warmth < minW || affB.Warmth < minW) return false;
            if (affA.Trust < minT || affB.Trust < minT) return false;
            if (chemistry < MinRomanceChemistry) return false;
            if (Math.Min(affA.InteractionCount, affB.InteractionCount) < RomanceMinInteractions) return false;
            return true;
        }

        public static bool CanBecomePartner(AgentState a, AgentState b, in AffinityRecord affA, in AffinityRecord affB, float chemistry, uint tick, BondTrigger trigger)
        {
            if (trigger == BondTrigger.Talk || trigger == BondTrigger.Contention || trigger == BondTrigger.PeriodicCheck) return false;
            if (a == null || b == null || a.AgentId == b.AgentId) return false;
            if (a.HasLeft || b.HasLeft || a.IsDrifter || b.IsDrifter) return false;
            if (!a.Life.IsCourting || !b.Life.IsCourting) return false;
            if (a.Life.PartnerId != b.AgentId || b.Life.PartnerId != a.AgentId) return false;
            if (affA.Stage != BondStage.Courting || affB.Stage != BondStage.Courting) return false;
            if (tick < a.Life.BondSince || tick - a.Life.BondSince < MinCourtshipDurationTicks) return false;
            if (tick < b.Life.BondSince || tick - b.Life.BondSince < MinCourtshipDurationTicks) return false;
            if (!IsEmotionallyStable(a, tick) || !IsEmotionallyStable(b, tick)) return false;
            if (chemistry < MinRomanceChemistry) return false;

            int minW = trigger == BondTrigger.LovedGift ? RomanceWarmth : PartnerWarmth;
            int minT = trigger == BondTrigger.LovedGift ? RomanceTrust : PartnerTrust;
            if (affA.Warmth < minW || affB.Warmth < minW) return false;
            if (affA.Trust < minT || affB.Trust < minT) return false;
            return true;
        }

        public static float CourtshipProbability(float chemistry, int minWarmth, BondTrigger trigger) => trigger switch
        {
            BondTrigger.LovedGift => Math.Clamp(0.55f + Math.Clamp((chemistry - MinRomanceChemistry) * 0.50f, 0f, 0.30f), 0.55f, 0.85f),
            BondTrigger.Rescue => Math.Clamp(0.35f + Math.Clamp((chemistry - MinRomanceChemistry) * 0.40f, 0f, 0.25f), 0.35f, 0.60f),
            BondTrigger.Gift => Math.Clamp(0.25f + Math.Clamp((chemistry - MinRomanceChemistry) * 0.35f, 0f, 0.20f), 0.25f, 0.45f),
            BondTrigger.HeartToHeart => chemistry < 0.35f ? 0.06f : Math.Clamp(0.14f + Math.Clamp((chemistry - 0.35f) * 0.45f, 0f, 0.20f), 0.14f, 0.34f),
            _ => 0f,
        };

        public static float PartnerProbability(float chemistry, int minWarmth, BondTrigger trigger) => trigger switch
        {
            BondTrigger.LovedGift => 0.90f,
            BondTrigger.Rescue => 0.65f,
            BondTrigger.Gift => 0.45f,
            BondTrigger.HeartToHeart => Math.Clamp(0.30f + Math.Clamp((chemistry - MinRomanceChemistry) * 0.35f, 0f, 0.25f), 0.30f, 0.55f),
            _ => 0f,
        };

        /// <summary>
        /// Evaluates and enforces symmetrical relationship stage transitions between <paramref name="a"/> and <paramref name="b"/>.
        /// Phase 0 establishes the transition rules without wiring live simulation callers or Phase 1 thoughts/chronicle events.
        /// </summary>
        public static BondStage EvaluatePair(
            AgentState a,
            AgentState b,
            BondTrigger trigger,
            bool positiveOutcome,
            ulong seed,
            uint tick,
            INarrativeChronicleService chronicle = null,
            int sectorId = 0)
        {
            if (a == null || b == null || a.AgentId == b.AgentId || a.Memory == null || b.Memory == null || a.HasLeft || b.HasLeft)
                return BondStage.None;

            var affA = a.Memory.GetAffinity(b.AgentId, tick);
            var affB = b.Memory.GetAffinity(a.AgentId, tick);

            if (affA.Stage == BondStage.Bereaved || affB.Stage == BondStage.Bereaved)
                return BondStage.Bereaved;

            BondStage cur;
            if ((a.Life.HasPartner && a.Life.PartnerId == b.AgentId) || (b.Life.HasPartner && b.Life.PartnerId == a.AgentId))
                cur = BondStage.Partner;
            else if ((a.Life.IsCourting && a.Life.PartnerId == b.AgentId) || (b.Life.IsCourting && b.Life.PartnerId == a.AgentId))
                cur = BondStage.Courting;
            else
                cur = affA.Stage >= affB.Stage ? affA.Stage : affB.Stage;

            int minW = Math.Min(affA.Warmth, affB.Warmth);
            int maxW = Math.Max(affA.Warmth, affB.Warmth);
            int minT = Math.Min(affA.Trust, affB.Trust);
            int minCount = Math.Min(affA.InteractionCount, affB.InteractionCount);
            float chemistry = PairChemistry.Score(seed, a.AgentId, b.AgentId, a.Personality, b.Personality, a.Traits, b.Traits);
            EntityId lo = a.AgentId.CompareTo(b.AgentId) <= 0 ? a.AgentId : b.AgentId;

            BondStage next = cur;
            KnownFact addFacts = KnownFact.None;

            if (cur == BondStage.Partner)
            {
                if (affA.Warmth < PartnerBreakupWarmth && affB.Warmth < PartnerBreakupWarmth)
                {
                    next = BondStage.ExPartner;
                    a.ClearPartner(tick, bereaved: false);
                    b.ClearPartner(tick, bereaved: false);
                    a.Think(Thought.Heartbroken, tick, b.AgentId);
                    b.Think(Thought.Heartbroken, tick, a.AgentId);
                    chronicle?.RecordEvent(new ChronicleEvent(ChronicleEventType.PartnerEnded, a.AgentId, b.AgentId, sectorId, tick, ChronicleIntensity.Dramatic, 0f));
                }
                else
                {
                    if (!a.Life.HasPartner || a.Life.PartnerId != b.AgentId) a.SetPartner(b.AgentId, tick);
                    if (!b.Life.HasPartner || b.Life.PartnerId != a.AgentId) b.SetPartner(a.AgentId, tick);
                    next = BondStage.Partner;
                }
            }
            else if (cur == BondStage.Courting)
            {
                bool mutualCourting = a.Life.IsCourting && b.Life.IsCourting && a.Life.PartnerId == b.AgentId && b.Life.PartnerId == a.AgentId;
                if (!mutualCourting)
                {
                    if (IsFreeToCourt(a, tick) && IsFreeToCourt(b, tick))
                    {
                        uint since = a.Life.IsCourting ? a.Life.BondSince : b.Life.BondSince;
                        a.SetCourting(b.AgentId, since == 0 ? tick : since);
                        b.SetCourting(a.AgentId, since == 0 ? tick : since);
                    }
                    else
                    {
                        if (a.Life.PartnerId == b.AgentId) a.ClearPartner(tick, bereaved: false);
                        if (b.Life.PartnerId == a.AgentId) b.ClearPartner(tick, bereaved: false);
                        next = BondStage.Acquaintance;
                        SyncStage(a, b, affA, affB, next, addFacts);
                        return next;
                    }
                }

                if (minW < CourtingDropWarmth)
                {
                    a.ClearPartner(tick, bereaved: false);
                    b.ClearPartner(tick, bereaved: false);
                    next = IsRivalryMet(minW, maxW, affA.Warmth + affB.Warmth, minCount) ? BondStage.Rival : BondStage.Acquaintance;
                    if (next == BondStage.Rival)
                    {
                        a.Think(Thought.BecameRivals, tick, b.AgentId);
                        b.Think(Thought.BecameRivals, tick, a.AgentId);
                        chronicle?.RecordEvent(new ChronicleEvent(ChronicleEventType.BondChanged, a.AgentId, b.AgentId, sectorId, tick, ChronicleIntensity.Dramatic, (byte)BondStage.Rival));
                    }
                }
                else if (positiveOutcome && trigger != BondTrigger.Contention
                    && !IsOnRejectionCooldown(a, tick) && !IsOnRejectionCooldown(b, tick)
                    && CanBecomePartner(a, b, affA.WithStage(BondStage.Courting), affB.WithStage(BondStage.Courting), chemistry, tick, trigger))
                {
                    float prob = PartnerProbability(chemistry, minW, trigger);
                    var rng = SimRandom.For(seed, lo, tick, SimRandomSalt.Romance);
                    if (rng.NextFloat() < prob)
                    {
                        next = BondStage.Partner;
                        addFacts |= KnownFact.PartnerStatus;
                        a.SetPartner(b.AgentId, tick);
                        b.SetPartner(a.AgentId, tick);
                        a.Think(Thought.BecamePartners, tick, b.AgentId);
                        b.Think(Thought.BecamePartners, tick, a.AgentId);
                        float reason = trigger is BondTrigger.Gift or BondTrigger.LovedGift ? 1f : trigger == BondTrigger.Rescue ? 2f : 0f;
                        chronicle?.RecordEvent(new ChronicleEvent(ChronicleEventType.PartnerFormed, a.AgentId, b.AgentId, sectorId, tick, ChronicleIntensity.Dramatic, reason));
                    }
                    else if (trigger is BondTrigger.HeartToHeart or BondTrigger.Gift or BondTrigger.LovedGift)
                    {
                        a.RecordBondAction(tick);
                        b.RecordBondAction(tick);
                    }
                }
            }
            else
            {
                if (IsRivalryMet(minW, maxW, affA.Warmth + affB.Warmth, minCount))
                {
                    next = BondStage.Rival;
                    if (cur != BondStage.Rival)
                    {
                        a.Think(Thought.BecameRivals, tick, b.AgentId);
                        b.Think(Thought.BecameRivals, tick, a.AgentId);
                        chronicle?.RecordEvent(new ChronicleEvent(ChronicleEventType.BondChanged, a.AgentId, b.AgentId, sectorId, tick, ChronicleIntensity.Dramatic, (byte)BondStage.Rival));
                    }
                }
                else if (cur == BondStage.Rival)
                {
                    next = minW >= RivalRecoverWarmth ? BondStage.Acquaintance : BondStage.Rival;
                }
                else
                {
                    if (positiveOutcome && trigger != BondTrigger.Contention && CanCourt(a, b, affA, affB, chemistry, tick, trigger))
                    {
                        float prob = CourtshipProbability(chemistry, minW, trigger);
                        var rng = SimRandom.For(seed, lo, tick, SimRandomSalt.Romance);
                        if (rng.NextFloat() < prob)
                        {
                            next = BondStage.Courting;
                            addFacts |= KnownFact.PartnerStatus;
                            a.SetCourting(b.AgentId, tick);
                            b.SetCourting(a.AgentId, tick);
                            a.Think(Thought.Courting, tick, b.AgentId);
                            b.Think(Thought.Courting, tick, a.AgentId);
                            chronicle?.RecordEvent(new ChronicleEvent(ChronicleEventType.BondChanged, a.AgentId, b.AgentId, sectorId, tick, ChronicleIntensity.Notable, (byte)BondStage.Courting));
                            SyncStage(a, b, affA, affB, next, addFacts);
                            return next;
                        }
                        else
                        {
                            a.RecordBondAction(tick);
                            b.RecordBondAction(tick);
                            if (trigger is BondTrigger.HeartToHeart or BondTrigger.Gift or BondTrigger.LovedGift)
                                a.Think(Thought.RejectedOffer, tick, b.AgentId);
                        }
                    }

                    BondStage candidate = EvaluateFriendshipStage(cur, minW, minT, minCount);
                    if (trigger == BondTrigger.Contention && candidate > cur)
                        candidate = cur;
                    next = candidate;
                    if (next == BondStage.Friend && cur != BondStage.Friend && cur != BondStage.CloseFriend)
                    {
                        a.Think(Thought.BecameFriends, tick, b.AgentId);
                        b.Think(Thought.BecameFriends, tick, a.AgentId);
                        chronicle?.RecordEvent(new ChronicleEvent(ChronicleEventType.BondChanged, a.AgentId, b.AgentId, sectorId, tick, ChronicleIntensity.Trivial, (byte)BondStage.Friend));
                    }
                    else if (next == BondStage.CloseFriend && cur != BondStage.CloseFriend)
                    {
                        chronicle?.RecordEvent(new ChronicleEvent(ChronicleEventType.BondChanged, a.AgentId, b.AgentId, sectorId, tick, ChronicleIntensity.Notable, (byte)BondStage.CloseFriend));
                    }
                }
            }

            if (next != affA.Stage || next != affB.Stage || addFacts != KnownFact.None)
                SyncStage(a, b, affA, affB, next, addFacts);

            return next;
        }

        /// <summary>
        /// Handles a partner or courting peer dying or departing the outpost. Returns the surviving partner's id
        /// if they were <see cref="PartnerKind.Partner"/> so grief handling avoids double-applying <c>FriendDied</c>.
        /// </summary>
        public static EntityId OnPartnerLost(
            AgentState departing,
            IReadOnlyList<WorldEntity> activeEntities,
            uint tick,
            bool died,
            INarrativeChronicleService chronicle = null,
            int sectorId = 0)
        {
            if (departing == null) return default;
            var kind = departing.Life.PartnerKind;
            var partnerId = departing.Life.PartnerId;
            if ((kind != PartnerKind.Partner && kind != PartnerKind.Courting) || partnerId.IsEmpty)
                return default;

            EntityId bereavedPartner = default;
            if (activeEntities != null)
            {
                for (int i = 0; i < activeEntities.Count; i++)
                {
                    var entity = activeEntities[i];
                    var survivor = entity?.Agent;
                    if (survivor == null || survivor.HasLeft || survivor.AgentId != partnerId) continue;

                    if (kind == PartnerKind.Partner)
                    {
                        if (survivor.Memory != null)
                        {
                            var aff = survivor.Memory.GetAffinity(departing.AgentId, tick);
                            survivor.Memory.SetAffinity(departing.AgentId, aff.WithStage(BondStage.Bereaved));
                        }
                        survivor.ClearPartner(tick, bereaved: true);
                        if (died) survivor.Think(Thought.PartnerDied, tick, departing.AgentId);
                        chronicle?.RecordEvent(new ChronicleEvent(ChronicleEventType.PartnerEnded, survivor.AgentId, departing.AgentId, sectorId, tick, ChronicleIntensity.Dramatic, died ? 1f : 2f));
                        bereavedPartner = survivor.AgentId;
                    }
                    else
                    {
                        if (survivor.Memory != null)
                        {
                            var aff = survivor.Memory.GetAffinity(departing.AgentId, tick);
                            survivor.Memory.SetAffinity(departing.AgentId, aff.WithStage(died ? BondStage.Bereaved : BondStage.Acquaintance));
                        }
                        survivor.ClearPartner(tick, bereaved: false);
                    }
                    break;
                }
            }

            departing.ClearPartner(tick, bereaved: false);
            return bereavedPartner;
        }

        private static bool IsRivalryMet(int minW, int maxW, int sumW, int minCount) =>
            (minW <= RivalWarmth && sumW <= RivalSumWarmth) || (maxW <= RivalMutualWarmth && minCount >= 2);

        private static BondStage EvaluateFriendshipStage(BondStage cur, int minW, int minT, int minCount) => cur switch
        {
            BondStage.ExPartner => (minW >= ExPartnerReconcileWarmth && minT >= ExPartnerReconcileTrust) ? BondStage.Friend : BondStage.ExPartner,
            BondStage.CloseFriend => minW < CloseFriendDropWarmth ? BondStage.Friend : BondStage.CloseFriend,
            BondStage.Friend => (minW >= CloseFriendWarmth && minT >= CloseFriendTrust && minCount >= CloseFriendMinInteractions)
                ? BondStage.CloseFriend
                : (minW < FriendDropWarmth ? BondStage.Acquaintance : BondStage.Friend),
            _ => (minW >= FriendWarmth && minT >= FriendTrust && minCount >= FriendMinInteractions)
                ? BondStage.Friend
                : (cur == BondStage.None && minCount >= 2 ? BondStage.Acquaintance : cur),
        };

        private static void SyncStage(AgentState a, AgentState b, in AffinityRecord affA, in AffinityRecord affB, BondStage stage, KnownFact addFacts)
        {
            a.Memory.SetAffinity(b.AgentId, affA.WithSocialState(stage, affA.KnownFacts | addFacts, affA.TalkFlags));
            b.Memory.SetAffinity(a.AgentId, affB.WithSocialState(stage, affB.KnownFacts | addFacts, affB.TalkFlags));
        }
    }
}
