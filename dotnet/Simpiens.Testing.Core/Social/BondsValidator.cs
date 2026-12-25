using System;
using System.Runtime.CompilerServices;
using Simpiens.Cognition;
using Simpiens.Cognition.Contracts;
using Simpiens.Cognition.Social;
using Simpiens.Simulation;
using Simpiens.Simulation.Life;
using Simpiens.Simulation.Persistence;
using Simpiens.Simulation.Social;
using Simpiens.Simulation.Spatial;

namespace Simpiens.Testing.Social
{
    /// <summary>
    /// Validates Epic LIFE-2 L6 relationship stage table, <see cref="CrawlerLife"/> Partner block layout,
    /// romance eligibility, symmetry, hysteresis, breakup, and bereavement rules.
    /// </summary>
    public sealed class BondsValidator
    {
        public void RunAllValidationTests()
        {
            TestLog.Log("[BondsValidator] Beginning relationship bonds validation...");
            ValidateTableAndLayout();
            ValidateEligibility();
            ValidateSymmetryAndHysteresis();
            ValidateBreakupAndBereavement();
            TestLog.Log("<color=green>[BondsValidator] ALL 4 TESTS PASSED SUCCESSFULLY!</color>");
        }

        private static void ValidateTableAndLayout()
        {
            Assert(Unsafe.SizeOf<CrawlerLife>() == CrawlerLife.Size && CrawlerLife.Size == 512, "CrawlerLife stays 512 bytes.");
            Assert(CrawlerLife.SpareBytes == 111, $"CrawlerLife.SpareBytes is 111 after Aspiration/Petition and DrifterArchetype bytes ({CrawlerLife.SpareBytes}).");
            Assert(Unsafe.SizeOf<AffinityRecord>() == 12, "AffinityRecord stays 12 bytes.");
            Assert(SessionSaveHeader.CurrentFormatVersion == 18, $"Save format stays 18 ({SessionSaveHeader.CurrentFormatVersion}).");

            var partner = new EntityId(101u, 102u, 103u, 104u);
            var life = default(CrawlerLife);
            life.SetCourting(partner, 4000u);
            Assert(life.IsCourting && !life.HasPartner && life.PartnerId == partner && life.BondSince == 4000u, "SetCourting writes Partner block.");
            life.SetPartner(partner, 5000u);
            Assert(life.HasPartner && !life.IsCourting && life.PartnerId == partner && life.BondSince == 5000u, "SetPartner promotes Partner block.");
            life.RecordGiftGiven();
            Assert(life.GiftsGiven == 1, "RecordGiftGiven increments counter.");
            life.ClearPartner(6000u, bereaved: true);
            Assert(!life.HasPartner && life.PartnerId.IsEmpty && life.IsBereavedAt(6000u, BondRules.BereavementCooldownTicks), "Bereaved cooldown activates.");
            Assert(!life.IsBereavedAt(6000u + BondRules.BereavementCooldownTicks, BondRules.BereavementCooldownTicks), "Bereaved cooldown expires cleanly.");

            Assert(BondStageTable.LeisureMultiplierOf(BondStage.Partner) > BondStageTable.LeisureMultiplierOf(BondStage.CloseFriend), "Partner leisure pull > CloseFriend.");
            Assert(BondStageTable.LeisureMultiplierOf(BondStage.Rival) < 1f, "Rival penalizes leisure score.");
            Assert(BondStageTable.RescuePriorityBonusOf(BondStage.Partner) > BondStageTable.RescuePriorityBonusOf(BondStage.CloseFriend), "Partner rescue priority > CloseFriend.");
            Assert(BondStageTable.GrantsWithPartnerThought(BondStage.Partner) && !BondStageTable.GrantsWithPartnerThought(BondStage.Friend), "Only Partner grants WithPartner.");
        }

        private static void ValidateEligibility()
        {
            ulong seed = 777UL;
            var a = MakeAgent(1u, seed);
            var b = MakeAgent(2u, seed);
            var c = MakeAgent(3u, seed);
            uint tick = BondRules.MinCourtshipTick + 100u;

            // Find a high-chemistry pair by adjusting seed if needed
            for (ulong s = 1; s < 500; s++)
            {
                if (PairChemistry.Score(s, a.AgentId, b.AgentId, a.Personality, b.Personality, a.Traits, b.Traits) >= BondRules.MinRomanceChemistry)
                {
                    seed = s;
                    break;
                }
            }
            float chem = PairChemistry.Score(seed, a.AgentId, b.AgentId, a.Personality, b.Personality, a.Traits, b.Traits);
            Assert(chem >= BondRules.MinRomanceChemistry, "Test seed produces positive chemistry >= 0.15.");

            var warm = new AffinityRecord(60, 50, 0, 20, 6, tick);
            Assert(!BondRules.CanCourt(a, b, warm, warm, chem, tick: 100u), "Day-1 guard blocks courtship before MinCourtshipTick.");
            Assert(BondRules.CanCourt(a, b, warm, warm, chem, tick), "Eligible resident pair can court after Day 1.");
            Assert(!BondRules.CanCourt(a, b, warm, warm, 0.05f, tick), "Low chemistry blocks courtship.");

            b.DepartsAtTick = tick + 1000u;
            Assert(!BondRules.CanCourt(a, b, warm, warm, chem, tick), "Drifters cannot court.");
            b.DepartsAtTick = 0;

            a.SetPartner(c.AgentId, tick);
            Assert(!BondRules.CanCourt(a, b, warm, warm, chem, tick), "Monogamy blocks courting while already partnered.");
            a.ClearPartner(tick, bereaved: true);
            Assert(!BondRules.CanCourt(a, b, warm, warm, chem, tick + 100u), "Bereavement cooldown blocks immediate re-courtship.");
            Assert(BondRules.CanCourt(a, b, warm, warm, chem, tick + BondRules.BereavementCooldownTicks + 1u), "Re-eligible after bereavement cooldown.");
            a.ClearPartner(tick, bereaved: false);

            // Routine Talk cannot court or partner
            Assert(BondRules.CourtshipProbability(0.5f, 80, BondTrigger.Talk) == 0f, "Talk courtship probability is 0.");
            Assert(BondRules.PartnerProbability(0.5f, 80, BondTrigger.Talk) == 0f, "Talk partner probability is 0.");
            Assert(!BondRules.CanCourt(a, b, warm, warm, chem, tick, BondTrigger.Talk), "Routine Talk cannot enter courtship.");

            // Rejection cooldown applies during None and Courting
            a.RecordBondAction(tick);
            Assert(BondRules.IsOnRejectionCooldown(a, tick + 100u), "Rejection cooldown blocks retry when unpartnered.");
            Assert(!BondRules.IsOnRejectionCooldown(a, tick + BondRules.RejectionCooldownTicks), "Rejection cooldown expires after 1 day.");
            a.SetCourting(b.AgentId, tick);
            Assert(!BondRules.IsOnRejectionCooldown(a, tick + 10u), "Entering courtship does not self-block.");
            a.RecordBondAction(tick + 10u);
            Assert(BondRules.IsOnRejectionCooldown(a, tick + 100u), "Declined proposal during Courting triggers cooldown.");
            a.ClearPartner(tick, bereaved: false);

            a.Health = 10f;
            a.Hunger = 95f;
            a.Energy = 5f;
            Assert(!BondRules.CanCourt(a, b, warm, warm, chem, tick), "Breaking mood blocks courtship.");
        }

        private static void ValidateSymmetryAndHysteresis()
        {
            ulong seed = FindHighChemistrySeed(10u, 11u);
            var a = MakeAgent(10u, seed);
            var b = MakeAgent(11u, seed);
            var c = MakeAgent(12u, seed);
            uint tick = 1000u;

            // None -> Acquaintance -> Friend -> CloseFriend
            SetMutual(a, b, 30, 25, 4, tick);
            var stage = BondRules.EvaluatePair(a, b, BondTrigger.Talk, positiveOutcome: true, seed, tick);
            Assert(stage == BondStage.Friend && a.Memory.GetAffinity(b.AgentId, tick).Stage == BondStage.Friend && b.Memory.GetAffinity(a.AgentId, tick).Stage == BondStage.Friend,
                "Mutual warmth/trust promotes both to Friend symmetrically.");

            SetMutual(a, b, 85, 75, 24, tick);
            stage = BondRules.EvaluatePair(a, b, BondTrigger.Talk, positiveOutcome: false, seed, tick);
            Assert(stage == BondStage.CloseFriend, "24+ interactions with mutual 85/75 promotes to CloseFriend.");

            // Hysteresis: ordinary decay above drop line keeps CloseFriend
            SetMutual(a, b, 60, 50, 24, tick + 5000u);
            var decayed = a.Memory.GetAffinity(b.AgentId, tick + 5000u).RegressTowardNeutral(tick + 6000u);
            a.Memory.SetAffinity(b.AgentId, decayed);
            b.Memory.SetAffinity(a.AgentId, decayed);
            Assert(a.Memory.GetAffinity(b.AgentId, tick + 6000u).Stage == BondStage.CloseFriend, "Affinity regression preserves CloseFriend stage.");

            // Rivalry & recovery hysteresis
            SetMutual(a, c, -26, -10, 3, tick);
            Assert(BondRules.EvaluatePair(a, c, BondTrigger.Contention, positiveOutcome: false, seed, tick) == BondStage.Rival, "Mutual hostility forms Rival.");
            SetMutual(a, c, -5, 0, 4, tick + 500u);
            a.Memory.SetAffinity(c.AgentId, a.Memory.GetAffinity(c.AgentId, tick + 500u).WithStage(BondStage.Rival));
            c.Memory.SetAffinity(a.AgentId, c.Memory.GetAffinity(a.AgentId, tick + 500u).WithStage(BondStage.Rival));
            Assert(BondRules.EvaluatePair(a, c, BondTrigger.Talk, positiveOutcome: true, seed, tick + 500u) == BondStage.Rival, "Rival stays Rival until warmth >= 5.");
            SetMutual(a, c, 8, 5, 5, tick + 900u);
            a.Memory.SetAffinity(c.AgentId, a.Memory.GetAffinity(c.AgentId, tick + 900u).WithStage(BondStage.Rival));
            c.Memory.SetAffinity(a.AgentId, c.Memory.GetAffinity(a.AgentId, tick + 900u).WithStage(BondStage.Rival));
            Assert(BondRules.EvaluatePair(a, c, BondTrigger.Talk, positiveOutcome: true, seed, tick + 900u) == BondStage.Acquaintance, "Rival recovers to Acquaintance at warmth >= 5.");

            // Courtship -> Partner acceptance & monogamy
            uint courtTick = BondRules.MinCourtshipTick + 200u;
            bool courted = false;
            for (uint t = courtTick; t < courtTick + 10u * BondRules.RejectionCooldownTicks && !courted; t += BondRules.RejectionCooldownTicks + 1u)
            {
                SetMutual(a, b, 78, 65, 12, t);
                courted = BondRules.EvaluatePair(a, b, BondTrigger.LovedGift, positiveOutcome: true, seed, t) == BondStage.Courting;
            }
            Assert(courted && a.Life.IsCourting && b.Life.IsCourting && a.Life.PartnerId == b.AgentId && b.Life.PartnerId == a.AgentId,
                "Compatible pair enters Courting symmetrically.");

            // Monogamy: neither can court a third crawler while courting
            SetMutual(a, c, 75, 65, 8, a.Life.BondSince + 10u);
            Assert(!BondRules.CanCourt(a, c, a.Memory.GetAffinity(c.AgentId, a.Life.BondSince + 10u), c.Memory.GetAffinity(a.AgentId, a.Life.BondSince + 10u), 0.5f, a.Life.BondSince + 10u),
                "Courting crawler cannot court a third peer.");

            // Mid-courtship binary round-trip at format 18
            var courtLifeBack = SaveSerializer.Deserialize<CrawlerLife>(SaveSerializer.Serialize(a.Life));
            Assert(courtLifeBack.Equals(a.Life), "Mid-courtship CrawlerLife round-trips byte-for-byte.");

            uint partnerTick = a.Life.BondSince + BondRules.MinCourtshipDurationTicks + 10u;
            bool partnered = false;
            for (uint t = partnerTick; t < partnerTick + 10u * BondRules.RejectionCooldownTicks && !partnered; t += BondRules.RejectionCooldownTicks + 1u)
            {
                SetMutual(a, b, 78, 65, 12, t);
                partnered = BondRules.EvaluatePair(a, b, BondTrigger.LovedGift, positiveOutcome: true, seed, t) == BondStage.Partner;
            }
            Assert(partnered && a.Life.HasPartner && b.Life.HasPartner && a.Life.PartnerId == b.AgentId && b.Life.PartnerId == a.AgentId,
                "Courting pair becomes Partner symmetrically.");
            Assert(ThoughtRules.Holds(a.Life, Thought.BecamePartners, a.Life.BondSince) && ThoughtRules.Holds(b.Life, Thought.BecamePartners, b.Life.BondSince),
                "New partners hold BecamePartners thought.");

            // Post-partner binary round-trip
            var partnerLifeBack = SaveSerializer.Deserialize<CrawlerLife>(SaveSerializer.Serialize(a.Life));
            Assert(partnerLifeBack.Equals(a.Life), "Post-partner CrawlerLife round-trips byte-for-byte.");

            // Partner survives moderate dip (hysteresis)
            SetMutual(a, b, 20, 15, 10, partnerTick + 5000u);
            Assert(BondRules.EvaluatePair(a, b, BondTrigger.Talk, positiveOutcome: false, seed, partnerTick + 5000u) == BondStage.Partner,
                "Partner survives moderate warmth dip via hysteresis.");
        }

        private static void ValidateBreakupAndBereavement()
        {
            ulong seed = FindHighChemistrySeed(20u, 21u);
            var a = MakeAgent(20u, seed);
            var b = MakeAgent(21u, seed);
            uint tick = BondRules.MinCourtshipTick + 1000u;

            a.SetPartner(b.AgentId, tick);
            b.SetPartner(a.AgentId, tick);
            SetMutual(a, b, -5, -10, 8, tick + 500u);
            var stage = BondRules.EvaluatePair(a, b, BondTrigger.Contention, positiveOutcome: false, seed, tick + 500u);
            Assert(stage == BondStage.ExPartner && !a.Life.HasPartner && !b.Life.HasPartner, "Mutual warmth < 0 breaks up Partner to ExPartner.");
            Assert(ThoughtRules.Holds(a.Life, Thought.Heartbroken, tick + 500u) && ThoughtRules.Holds(b.Life, Thought.Heartbroken, tick + 500u),
                "Breakup stamps Heartbroken thought on both ex-partners.");
            Assert(ThoughtRules.Holds(a.Life, Thought.Heartbroken, tick + 500u + DayClock.TicksPerDay * 4), "Heartbroken lasts 5 days.");
            Assert(!ThoughtRules.Holds(a.Life, Thought.Heartbroken, tick + 500u + DayClock.TicksPerDay * 5 + 1), "Heartbroken expires after 5 days.");

            // Bereavement on death
            var c = MakeAgent(22u, seed);
            var d = MakeAgent(23u, seed);
            c.SetPartner(d.AgentId, tick);
            d.SetPartner(c.AgentId, tick);
            SetMutual(c, d, 75, 65, 9, tick);
            c.Memory.SetAffinity(d.AgentId, c.Memory.GetAffinity(d.AgentId, tick).WithStage(BondStage.Partner));
            d.Memory.SetAffinity(c.AgentId, d.Memory.GetAffinity(c.AgentId, tick).WithStage(BondStage.Partner));
            var entities = new[] { new WorldEntity(c.AgentId, EntityType.Pawn, Vec2.Zero, 0.4f, agent: c), new WorldEntity(d.AgentId, EntityType.Pawn, Vec2.Zero, 0.4f, agent: d) };
            var bereavedId = BondRules.OnPartnerLost(d, entities, tick + 1000u, died: true);
            Assert(bereavedId == c.AgentId && !c.Life.HasPartner && c.Life.IsBereavedAt(tick + 1000u, BondRules.BereavementCooldownTicks),
                "OnPartnerLost transitions surviving partner to Bereaved.");
            Assert(c.Memory.GetAffinity(d.AgentId, tick + 1000u).Stage == BondStage.Bereaved, "Surviving affinity stage marked Bereaved.");
            Assert(ThoughtRules.Holds(c.Life, Thought.PartnerDied, tick + 1000u), "Partner death stamps PartnerDied thought.");
            Assert(ThoughtRules.Holds(c.Life, Thought.PartnerDied, tick + 1000u + DayClock.TicksPerDay * 9), "PartnerDied lasts 10 days.");
            Assert(!ThoughtRules.Holds(c.Life, Thought.PartnerDied, tick + 1000u + DayClock.TicksPerDay * 10 + 1), "PartnerDied expires after 10 days.");
            Assert(d.Life.PartnerId.IsEmpty, "Departing partner record cleared.");
        }

        private static ulong FindHighChemistrySeed(uint idA, uint idB)
        {
            var a = new EntityId(idA, 1u, 0u, idA);
            var b = new EntityId(idB, 1u, 0u, idB);
            for (ulong s = 1; s < 1000; s++)
            {
                if (PairChemistry.Score(s, a, b, default, default, default, default) >= 0.25f) return s;
            }
            return 1UL;
        }

        private static AgentState MakeAgent(uint id, ulong seed)
        {
            var entityId = new EntityId(id, 1u, 0u, id);
            var agent = new AgentState(entityId) { Health = 100f, Hunger = 10f, Energy = 90f, Social = 70f };
            return agent;
        }

        private static void SetMutual(AgentState a, AgentState b, sbyte warmth, sbyte trust, byte interactions, uint tick)
        {
            var prevA = a.Memory.GetAffinity(b.AgentId, tick);
            var prevB = b.Memory.GetAffinity(a.AgentId, tick);
            a.Memory.SetAffinity(b.AgentId, new AffinityRecord(warmth, trust, 0, 15, interactions, tick, prevA.Stage, prevA.KnownFacts, prevA.TalkFlags));
            b.Memory.SetAffinity(a.AgentId, new AffinityRecord(warmth, trust, 0, 15, interactions, tick, prevB.Stage, prevB.KnownFacts, prevB.TalkFlags));
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException($"[BondsValidator] FAILED: {message}");
        }
    }
}
