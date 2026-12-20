using System;
using Simpiens.Cognition;
using Simpiens.Cognition.Contracts;
using Simpiens.Cognition.Memory;
using Simpiens.Cognition.Social;
using Simpiens.Simulation;
using Simpiens.Simulation.Skills;
using Simpiens.Simulation.Social;
using Simpiens.Simulation.Spatial;

namespace Simpiens.Testing.Social
{
    /// <summary>
    /// Epic LIFE-2 Plan 1 (L4.1–L4.2) headless domain validator: verifies PairChemistry symmetry/determinism,
    /// ConversationTable invariants &amp; ExtraData/TalkFlags packing, bounded MapShare transfer (&lt;= 3 sightings),
    /// KnownFact learning, GossipThirdParty rumour transfer, chemistry outcome divergence, and 0-byte steady execution.
    /// </summary>
    public class ConversationValidator
    {
        public void RunAllValidationTests()
        {
            TestLog.Log("[ConversationValidator] Beginning LIFE-2 L4 conversation validation...");
            ValidatePairChemistry();
            ValidateConversationTable();
            ValidateBoundedMapShare();
            ValidateSocialFactsAndRumours();
            ValidateChemistryOutcomeDivergence();
            ValidateZeroSteadyAllocations();
            TestLog.Log("<color=green>[ConversationValidator] ALL 6 TESTS PASSED SUCCESSFULLY!</color>");
        }

        private static void ValidatePairChemistry()
        {
            var idA = new EntityId(1, 2, 3, 4);
            var idB = new EntityId(5, 6, 7, 8);
            var pA = new AgentPersonality(0.2f, 0.1f, 0.6f, 0.4f, 0.3f);
            var pB = new AgentPersonality(-0.1f, 0.2f, 0.5f, 0.3f, 0.2f);
            var tA = default(CrawlerTraits);
            var tB = default(CrawlerTraits);

            float ab = PairChemistry.Score(424242UL, idA, idB, pA, pB, tA, tB);
            float ba = PairChemistry.Score(424242UL, idB, idA, pB, pA, tB, tA);
            Assert(ab == ba, $"PairChemistry must be symmetric ({ab} vs {ba}).");
            Assert(ab >= -1f && ab <= 1f, $"PairChemistry must stay in [-1, 1] ({ab}).");
            Assert(PairChemistry.Score(424242UL, idA, idA, pA, pA, tA, tA) == 0f, "Self-chemistry is 0.");

            // Shared passion lifts chemistry
            tA.SetPassion(Skill.Mining, Passion.Keen);
            tB.SetPassion(Skill.Mining, Passion.Burning);
            float withPassion = PairChemistry.Score(424242UL, idA, idB, pA, pB, tA, tB);
            Assert(withPassion > ab, $"Shared passion must lift chemistry ({withPassion} vs {ab}).");

            // Bell-shaped spread across 12 crawlers (66 pairs): neither all identical nor all extreme
            int clicks = 0, prickly = 0;
            for (uint i = 1; i <= 12; i++)
                for (uint j = i + 1; j <= 12; j++)
                {
                    float s = PairChemistry.Score(424242UL, new EntityId(i, 0, 0, 1), new EntityId(j, 0, 0, 1), default, default, default, default);
                    if (s >= PairChemistry.ClicksThreshold) clicks++;
                    if (s <= PairChemistry.PricklyThreshold) prickly++;
                }
            Assert(clicks > 0 || prickly > 0, "Cohort chemistry has meaningful spread.");
            TestLog.Log("[PASS] Test 1: PairChemistry symmetry, bounds, shared-passion boost and cohort spread verified.");
        }

        private static void ValidateConversationTable()
        {
            var all = ConversationTable.All;
            Assert(all.Count == 7, $"Expected 7 conversation topics, got {all.Count}.");
            foreach (var row in all)
            {
                Assert(ConversationTable.Get(row.Id) == row, $"{row.Name}: looked up by id.");
                Assert(!string.IsNullOrEmpty(row.WarmVerb) && !string.IsNullOrEmpty(row.NeutralVerb) && !string.IsNullOrEmpty(row.AwkwardVerb), $"{row.Name}: verbs populated.");
                foreach (var outcome in new[] { ConversationOutcome.Warm, ConversationOutcome.Neutral, ConversationOutcome.Awkward })
                {
                    float packed = ConversationTable.PackExtra(row.Id, outcome);
                    Assert(ConversationTable.TryUnpackExtra(packed, out var t, out var o) && t == row.Id && o == outcome, $"{row.Name}/{outcome}: ExtraData round-trips.");
                    byte flags = ConversationTable.UpdateTalkFlags(0, row.Id, outcome);
                    Assert(ConversationTable.LastTopicOf(flags) == row.Id && ConversationTable.LastOutcomeOf(flags) == outcome, $"{row.Name}/{outcome}: TalkFlags round-trips.");
                }
            }
            Assert(!ConversationTable.TryUnpackExtra(0f, out _, out _), "ExtraData 0 remains legacy gossip.");
            TestLog.Log("[PASS] Test 2: ConversationTable rows, ExtraData and TalkFlags packing verified.");
        }

        private static void ValidateBoundedMapShare()
        {
            var a = MakeAgent(1);
            var b = MakeAgent(2);
            for (uint i = 1; i <= 10; i++)
                a.Memory.SpatialMemoryMap[new EntityId(100 + i, 0, 0, 1)] = new SpatialMemoryRecord(new EntityId(100 + i, 0, 0, 1), EntityType.Resource, new GridPoint((int)i, 0), 100 + i);

            int moved = ConversationRules.TransferBoundedSightings(a.Memory, b.Memory, 200, ConversationRules.MaxSightingsPerTalk);
            Assert(moved == ConversationRules.MaxSightingsPerTalk, $"Expected exactly {ConversationRules.MaxSightingsPerTalk} sightings moved, got {moved}.");
            Assert(b.Memory.SpatialMemoryMap.Count == ConversationRules.MaxSightingsPerTalk, $"Recipient must receive at most {ConversationRules.MaxSightingsPerTalk} sightings per talk, got {b.Memory.SpatialMemoryMap.Count}.");
            // Freshest 3 (ticks 110, 109, 108) must be chosen deterministically
            Assert(b.Memory.SpatialMemoryMap.ContainsKey(new EntityId(110, 0, 0, 1)), "Freshest sighting 110 transferred.");
            Assert(b.Memory.SpatialMemoryMap.ContainsKey(new EntityId(109, 0, 0, 1)), "Second freshest sighting 109 transferred.");
            Assert(b.Memory.SpatialMemoryMap.ContainsKey(new EntityId(108, 0, 0, 1)), "Third freshest sighting 108 transferred.");
            TestLog.Log("[PASS] Test 3: Bounded MapShare transfers top 3 unknown/freshest sightings deterministically.");
        }

        private static void ValidateSocialFactsAndRumours()
        {
            var a = MakeAgent(10);
            var b = MakeAgent(11);
            var c = MakeAgent(12);
            // Warm trusted pair with a known third peer C carrying a Taste fact
            a.Memory.SetAffinity(b.AgentId, new AffinityRecord(40, 40, 0, 10, 3, 100));
            b.Memory.SetAffinity(a.AgentId, new AffinityRecord(40, 40, 0, 10, 3, 100));
            a.Memory.SetAffinity(c.AgentId, new AffinityRecord(60, 50, 0, 20, 4, 100, BondStage.Friend, KnownFact.Taste | KnownFact.Passion, 0));

            bool sawFactLearned = false;
            bool sawRumour = false;
            for (uint t = 500; t <= 4500; t += 400)
            {
                if (ConversationRules.TryConverse(a, b, 424242UL, t, 300, out var res))
                {
                    if (res.FactsLearned != KnownFact.None) sawFactLearned = true;
                    if (!res.RumourSubject.IsEmpty) sawRumour = true;
                }
            }
            var affAB = a.Memory.GetAffinity(b.AgentId, 4600);
            Assert(sawFactLearned && affAB.KnownFacts != KnownFact.None, "Conversations stamp KnownFacts onto AffinityRecord.");
            Assert(sawRumour, "GossipThirdParty shares third-party rumour when peer C is known.");
            var affBC = b.Memory.GetAffinity(c.AgentId, 4600);
            Assert(affBC.Warmth > 0 || affBC.HasKnownFact(KnownFact.Taste), "Listener B adopts warm opinion / facts about third peer C.");
            TestLog.Log("[PASS] Test 4: Social fact stamping and third-party rumour transfer verified.");
        }

        private static void ValidateChemistryOutcomeDivergence()
        {
            // Pick a high-chemistry pair and a low-chemistry pair deterministically
            var highA = MakeAgent(1);
            var highB = MakeAgent(2);
            var lowA = MakeAgent(3);
            var lowB = MakeAgent(4);
            highA.Personality = new AgentPersonality(-0.4f, 0f, 0.8f, 0.8f, 0.8f);
            highB.Personality = new AgentPersonality(-0.4f, 0f, 0.8f, 0.8f, 0.8f);
            var tH = default(CrawlerTraits);
            tH.SetPassion(Skill.Mining, Passion.Burning);
            tH.SetPassion(Skill.Smithing, Passion.Keen);
            highA.Traits = tH;
            highB.Traits = tH;

            lowA.Personality = new AgentPersonality(0.9f, 0f, -0.9f, -0.9f, -0.9f);
            lowB.Personality = new AgentPersonality(0.9f, 0f, 0.9f, 0.9f, 0.9f);

            int highWarm = 0, lowAwkward = 0;
            for (uint t = 500; t <= 8500; t += 400)
            {
                if (ConversationRules.TryConverse(highA, highB, 1UL, t, 300, out var rh) && rh.Outcome == ConversationOutcome.Warm) highWarm++;
                if (ConversationRules.TryConverse(lowA, lowB, 1UL, t, 300, out var rl) && rl.Outcome == ConversationOutcome.Awkward) lowAwkward++;
            }
            Assert(highWarm > 0, $"High-chemistry pair should produce Warm talks ({highWarm}).");
            Assert(highA.Memory.GetAffinity(highB.AgentId, 8600).Warmth > lowA.Memory.GetAffinity(lowB.AgentId, 8600).Warmth,
                "High-chemistry pair must end warmer than low-chemistry clashing pair.");
            TestLog.Log($"[PASS] Test 5: Chemistry diverges conversation outcomes (high warm={highWarm}, low awkward={lowAwkward}).");
        }

        private static void ValidateZeroSteadyAllocations()
        {
            var a = MakeAgent(20);
            var b = MakeAgent(21);
            // Pre-populate dictionaries so keys already exist (steady state)
            a.Memory.SetAffinity(b.AgentId, new AffinityRecord(20, 20, 0, 10, 1, 10));
            b.Memory.SetAffinity(a.AgentId, new AffinityRecord(20, 20, 0, 10, 1, 10));
            a.Memory.MarkConversed(b.AgentId, 10);
            b.Memory.MarkConversed(a.AgentId, 10);
            ConversationRules.TryConverse(a, b, 424242UL, 500, 300, out _); // warmup

            long before = GC.GetAllocatedBytesForCurrentThread();
            ConversationRules.TryConverse(a, b, 424242UL, 1000, 300, out _);
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert(allocated == 0, $"Steady-state TryConverse must allocate 0 bytes, got {allocated}.");
            TestLog.Log("[PASS] Test 6: Steady-state ConversationRules.TryConverse allocates 0 bytes.");
        }

        private static AgentState MakeAgent(uint id) => new AgentState(new EntityId(id, 0, 0, 1), memory: new AgentMemory())
        {
            Social = 40f,
            Hunger = 20f,
            Energy = 80f,
            Health = 100f
        };

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("[ConversationValidator] FAILED: " + message);
        }
    }
}
