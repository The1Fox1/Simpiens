using System;
using System.Collections.Generic;
using Simpiens.Cognition.Contracts;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Life;

namespace Simpiens.Testing.Life
{
    /// <summary>
    /// Validates <see cref="TasteTable"/>, <see cref="TasteRules"/> and <see cref="KeepsakeRules"/> (Epic LIFE-2, L5.0).
    /// </summary>
    public sealed class TasteValidator
    {
        public void RunAllValidationTests()
        {
            TestLog.Log("[TasteValidator] Beginning taste & keepsake validation...");

            ValidateTableIntegrity();
            ValidateDeterministicDrawAndLean();
            ValidateGiftJudgement();
            ValidateKeepsakeStorageAndEviction();
            ValidateZeroAlloc();

            TestLog.Log("<color=green>[TasteValidator] ALL 5 TESTS PASSED SUCCESSFULLY!</color>");
        }

        private void ValidateTableIntegrity()
        {
            Assert(TasteTable.All.Count == 6, $"Expected 6 taste tags, got {TasteTable.All.Count}.");
            Assert(TasteTable.Get(TasteTag.None) == null, "None has no row.");
            Assert(TasteTable.DisplayNameOf(TasteTag.None) == string.Empty, "None has empty display word.");

            var names = new HashSet<string>(StringComparer.Ordinal);
            var words = new HashSet<string>(StringComparer.Ordinal);
            TasteTag prev = TasteTag.None;
            for (int i = 0; i < TasteTable.All.Count; i++)
            {
                var row = TasteTable.All[i];
                Assert(row.Id > prev, $"Taste rows in ascending id order ({row.Id}).");
                prev = row.Id;
                Assert(ReferenceEquals(TasteTable.Get(row.Id), row), $"{row.Name} looked up by id.");
                Assert(!string.IsNullOrEmpty(row.Name) && names.Add(row.Name), $"Unique code name {row.Name}.");
                Assert(!string.IsNullOrEmpty(row.DisplayName) && words.Add(row.DisplayName), $"Unique display word {row.DisplayName}.");
            }
            TestLog.Log("[PASS] Test 1: TasteTable defines 6 distinct tags in id order.");
        }

        private void ValidateDeterministicDrawAndLean()
        {
            var id = new EntityId(101u, 202u, 303u, 404u);
            var diligent = new AgentPersonality(greed: 0f, riskTolerance: 0f, sociability: 0f, loyalty: 0f, diligence: 0.9f);
            TasteRules.Draw(424242UL, id, diligent, 0.2f, out var like1, out var dislike1);
            TasteRules.Draw(424242UL, id, diligent, 0.2f, out var like2, out var dislike2);
            Assert(like1 == like2 && dislike1 == dislike2, "TasteRules.Draw is deterministic.");
            Assert(like1 != TasteTag.None && dislike1 != TasteTag.None && like1 != dislike1, $"Like ({like1}) and Dislike ({dislike1}) are distinct non-None tags.");

            // Unset CrawlerLife falls back deterministically
            var emptyLife = default(CrawlerLife);
            emptyLife.SetCuriosity(0.2f);
            Assert(TasteRules.EffectiveLike(emptyLife, 424242UL, id, diligent) == like1, "EffectiveLike falls back to Draw when unset.");
            Assert(TasteRules.EffectiveDislike(emptyLife, 424242UL, id, diligent) == dislike1, "EffectiveDislike falls back to Draw when unset.");

            emptyLife.SetTastes(TasteTag.Wild, TasteTag.Finer);
            Assert(TasteRules.EffectiveLike(emptyLife, 424242UL, id, diligent) == TasteTag.Wild, "EffectiveLike prefers stored TasteLike.");
            Assert(TasteRules.EffectiveDislike(emptyLife, 424242UL, id, diligent) == TasteTag.Finer, "EffectiveDislike prefers stored TasteDislike.");

            // Personality lean shifts distribution statistically
            int craftedForDiligent = 0, craftedForLazy = 0;
            var lazy = new AgentPersonality(0f, 0f, 0f, 0f, -0.9f);
            for (uint i = 1; i <= 400; i++)
            {
                var e = new EntityId(i, 7u, 11u, 13u);
                TasteRules.Draw(999UL, e, diligent, 0f, out var ld, out _);
                TasteRules.Draw(999UL, e, lazy, 0f, out var ll, out _);
                if (ld == TasteTag.Crafted) craftedForDiligent++;
                if (ll == TasteTag.Crafted) craftedForLazy++;
            }
            Assert(craftedForDiligent > craftedForLazy, $"Diligent crawlers lean Crafted ({craftedForDiligent} vs {craftedForLazy}).");
            TestLog.Log("[PASS] Test 2: TasteRules.Draw is deterministic, distinct, falls back cleanly, and responds to personality lean.");
        }

        private void ValidateGiftJudgement()
        {
            Assert(TasteRules.Judge(TasteTag.Crafted, TasteTag.Crafted, TasteTag.Sweet) == GiftReaction.Loved, "Matching Like is Loved.");
            Assert(TasteRules.Judge(TasteTag.Sweet, TasteTag.Crafted, TasteTag.Sweet) == GiftReaction.Awkward, "Matching Dislike is Awkward.");
            Assert(TasteRules.Judge(TasteTag.Warm, TasteTag.Crafted, TasteTag.Sweet) == GiftReaction.Thoughtful, "Other tag is Thoughtful.");
            Assert(TasteRules.Judge(TasteTag.None, TasteTag.Crafted, TasteTag.Sweet) == GiftReaction.Thoughtful, "Untagged item is Thoughtful.");
            TestLog.Log("[PASS] Test 3: TasteRules.Judge distinguishes Loved, Thoughtful and Awkward.");
        }

        private void ValidateKeepsakeStorageAndEviction()
        {
            var life = default(CrawlerLife);
            var a = new EntityId(1u, 0, 0, 0);
            var b = new EntityId(2u, 0, 0, 0);
            var c = new EntityId(3u, 0, 0, 0);
            var d = new EntityId(4u, 0, 0, 0);

            // Regular thoughtful non-partner gift is NOT kept as a keepsake
            Assert(!KeepsakeRules.Record(ref life, a, ItemType.Ration, 0, 100u, isLoved: false, isPartner: false), "Ordinary gift not kept.");
            Assert(life.KeepsakeCount == 0, "Still 0 keepsakes.");

            // Record 2 keepsakes: partner gift from A at t=100, loved gift from B at t=200
            Assert(KeepsakeRules.Record(ref life, a, ItemType.IronOre, 1, 100u, isLoved: false, isPartner: true), "Partner keepsake stored.");
            Assert(KeepsakeRules.Record(ref life, b, ItemType.MedicinalHerb, 0, 200u, isLoved: true, isPartner: false), "Loved keepsake stored.");
            Assert(life.KeepsakeCount == 2 && KeepsakeRules.HasKeepsakeFrom(life, a) && KeepsakeRules.HasKeepsakeFrom(life, b), "Both keepsakes stored.");

            // Duplicate (B, MedicinalHerb) updates in place and keeps higher grade
            Assert(KeepsakeRules.Record(ref life, b, ItemType.MedicinalHerb, 2, 250u, isLoved: true, isPartner: false), "Duplicate refreshes in place.");
            Assert(life.KeepsakeCount == 2 && life.KeepsakeAt(1).Grade == 2 && life.KeepsakeAt(1).GivenAt == 250u, "Grade and timestamp updated.");

            // 3rd keepsake (loved non-partner from C at t=300) MUST evict B (non-partner), NOT A (older partner keepsake)!
            Assert(KeepsakeRules.Record(ref life, c, ItemType.Glowstone, 0, 300u, isLoved: true, isPartner: false), "3rd keepsake stored.");
            Assert(KeepsakeRules.HasKeepsakeFrom(life, a), "Partner keepsake from A protected despite being older.");
            Assert(!KeepsakeRules.HasKeepsakeFrom(life, b) && KeepsakeRules.HasKeepsakeFrom(life, c), "Non-partner B evicted for C.");

            // If both slots are partner keepsakes, a non-partner loved gift cannot evict either
            life = default;
            KeepsakeRules.Record(ref life, a, ItemType.IronOre, 0, 100u, isLoved: true, isPartner: true);
            KeepsakeRules.Record(ref life, b, ItemType.MedicinalHerb, 0, 200u, isLoved: true, isPartner: true);
            Assert(!KeepsakeRules.Record(ref life, c, ItemType.Glowstone, 0, 300u, isLoved: true, isPartner: false), "Non-partner gift cannot evict two partner keepsakes.");
            Assert(KeepsakeRules.HasKeepsakeFrom(life, a) && KeepsakeRules.HasKeepsakeFrom(life, b), "Both partner keepsakes preserved.");

            // Another partner keepsake replaces oldest partner keepsake (A at t=100)
            Assert(KeepsakeRules.Record(ref life, d, ItemType.Ration, 2, 400u, isLoved: false, isPartner: true), "New partner gift replaces oldest partner keepsake.");
            Assert(!KeepsakeRules.HasKeepsakeFrom(life, a) && KeepsakeRules.HasKeepsakeFrom(life, b) && KeepsakeRules.HasKeepsakeFrom(life, d), "Oldest partner keepsake replaced.");

            TestLog.Log("[PASS] Test 4: KeepsakeRules enforces storage, deduplication, and partner-protected eviction.");
        }

        private void ValidateZeroAlloc()
        {
            var id = new EntityId(10u, 20u, 30u, 40u);
            var p = new AgentPersonality(0.2f, -0.1f, 0.3f, 0.1f, 0.4f);
            var life = default(CrawlerLife);

            // Warm up
            TasteRules.Draw(123UL, id, p, 0.1f, out var l, out var d);
            KeepsakeRules.Record(ref life, id, ItemType.IronOre, 1, 50u, true, false);

            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1000; i++)
            {
                TasteRules.Draw(123UL, id, p, 0.1f, out l, out d);
                _ = TasteRules.Judge(l, l, d);
                KeepsakeRules.Record(ref life, id, ItemType.IronOre, 1, (uint)(50 + i), true, false);
                _ = KeepsakeRules.HasKeepsakeFrom(life, id);
            }
            long alloc = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert(alloc == 0, $"Expected 0 allocated bytes, saw {alloc}.");
            TestLog.Log("[PASS] Test 5: TasteRules and KeepsakeRules allocate 0 bytes in steady state.");
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new Exception($"[TasteValidator ASSERTION FAILED] {message}");
        }
    }
}
