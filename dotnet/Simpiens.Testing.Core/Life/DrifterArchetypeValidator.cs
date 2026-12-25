using System;
using System.Runtime.CompilerServices;
using Simpiens.Cognition;
using Simpiens.Simulation;
using Simpiens.Simulation.Creatures;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Life;
using Simpiens.Simulation.Persistence;
using Simpiens.Simulation.Skills;

namespace Simpiens.Testing.Life
{
    /// <summary>
    /// Validates Epic LIFE-3 L8.0 foundations: <see cref="DrifterArchetypeTable"/>, <see cref="DrifterArchetypeRules"/>,
    /// <see cref="CrawlerLife"/> byte 400 (<c>SpareBytes == 111</c>), <see cref="CreatureCycleRules"/>, and
    /// <see cref="CaravanPersona"/> determinism and Latin-1 compliance.
    /// </summary>
    public sealed class DrifterArchetypeValidator
    {
        public void RunAllValidationTests()
        {
            TestLog.Log("[DrifterArchetypeValidator] Beginning L8 living world foundation validation...");
            ValidateLayoutAndArchetypes();
            ValidateCreatureCycleRules();
            ValidateCaravanPersona();
            TestLog.Log("<color=green>[DrifterArchetypeValidator] ALL 3 TESTS PASSED SUCCESSFULLY!</color>");
        }

        private static void ValidateLayoutAndArchetypes()
        {
            Assert(Unsafe.SizeOf<CrawlerLife>() == CrawlerLife.Size && CrawlerLife.Size == 512, "CrawlerLife stays 512 bytes.");
            Assert(CrawlerLife.DrifterArchetypeBytes == 1, "DrifterArchetypeBytes is 1.");
            Assert(CrawlerLife.SpareBytes == 111, $"CrawlerLife.SpareBytes is 111 ({CrawlerLife.SpareBytes}).");
            Assert(SessionSaveHeader.CurrentFormatVersion == 18, $"Save format stays 18 ({SessionSaveHeader.CurrentFormatVersion}).");
            Assert(DrifterArchetypeTable.All.Count == 4, $"Four drifter archetypes defined ({DrifterArchetypeTable.All.Count}).");

            var life = default(CrawlerLife);
            Assert(life.DrifterArchetype == DrifterArchetype.Traveller, "Zero-initialized record reads Traveller.");
            life.SetDrifterArchetype(DrifterArchetype.WanderingBard);
            Assert(life.DrifterArchetype == DrifterArchetype.WanderingBard && CrawlerLife.BytesOf(life)[400] == (byte)DrifterArchetype.WanderingBard,
                "DrifterArchetype sits at byte 400.");
            var back = SaveSerializer.Deserialize<CrawlerLife>(SaveSerializer.Serialize(life));
            Assert(back.Equals(life) && back.DrifterArchetype == DrifterArchetype.WanderingBard, "Byte 400 round-trips byte-for-byte.");

            // Deterministic draw covers all 4 archetypes over a reasonable sample
            int[] counts = new int[DrifterArchetypeTable.Capacity];
            for (uint i = 1; i <= 400; i++)
            {
                var id = new EntityId(i, i * 3u, 7u, 11u);
                var a = DrifterArchetypeRules.Draw(424242UL, id, i * 100L);
                var b = DrifterArchetypeRules.Draw(424242UL, id, i * 100L);
                Assert(a == b, "DrifterArchetypeRules.Draw is deterministic.");
                counts[(byte)a]++;
            }
            for (int i = 0; i < 4; i++)
                Assert(counts[i] > 20, $"Archetype {(DrifterArchetype)i} appears reliably ({counts[i]}/400).");

            // Purse clamping respects DrifterTuning bounds strictly
            var tuning = DrifterTuning.Default;
            var rng = SimRandom.For(99UL, new EntityId(1u, 2u, 3u, 4u), 0, SimRandomSalt.DrifterArchetype);
            for (int i = 0; i < 4; i++)
            {
                uint p = DrifterArchetypeRules.ClampPurse(tuning.PurseMin, (DrifterArchetype)i, tuning, ref rng);
                Assert(p >= tuning.PurseMin && p <= tuning.PurseMax, $"Clamped min purse in [{tuning.PurseMin}, {tuning.PurseMax}] ({p}).");
                uint pMax = DrifterArchetypeRules.ClampPurse(tuning.PurseMax, (DrifterArchetype)i, tuning, ref rng);
                Assert(pMax >= tuning.PurseMin && pMax <= tuning.PurseMax, $"Clamped max purse in [{tuning.PurseMin}, {tuning.PurseMax}] ({pMax}).");
            }
            Assert(DrifterArchetypeRules.MiningSkillId() == Skill.Mining, "MiningSkillId resolves to Mining via SkillTable.");
        }

        private static void ValidateCreatureCycleRules()
        {
            Assert(CreatureCycleRules.IsNightHour(20) && CreatureCycleRules.IsNightHour(0) && CreatureCycleRules.IsNightHour(5), "20:00..05:59 is night.");
            Assert(!CreatureCycleRules.IsNightHour(6) && !CreatureCycleRules.IsNightHour(12) && !CreatureCycleRules.IsNightHour(19), "06:00..19:59 is day.");

            var rat = CreatureCatalog.Get(CreatureKind.BurrowRat);
            var beetle = CreatureCatalog.Get(CreatureKind.StoneBeetle);
            var spinner = CreatureCatalog.Get(CreatureKind.CaveSpinner);
            var matriarch = CreatureCatalog.Get(CreatureKind.Matriarch);

            Assert(rat.Cycle == ActivityCycle.Nocturnal && !rat.NightHunter, "BurrowRat is Nocturnal.");
            Assert(beetle.Cycle == ActivityCycle.Diurnal && !beetle.NightHunter, "StoneBeetle is Diurnal.");
            Assert(spinner.Cycle == ActivityCycle.Nocturnal && spinner.NightHunter, "CaveSpinner is a Nocturnal NightHunter.");
            Assert(matriarch.Cycle == ActivityCycle.Any && matriarch.NightHunter, "Matriarch hunts at night too.");

            Assert(CreatureCycleRules.IsOffCycle(rat.Cycle, 12) && !CreatureCycleRules.IsOffCycle(rat.Cycle, 23), "Rat off-cycle at noon, active at night.");
            Assert(!CreatureCycleRules.IsOffCycle(beetle.Cycle, 12) && CreatureCycleRules.IsOffCycle(beetle.Cycle, 23), "Beetle active at noon, off-cycle at night.");
            Assert(CreatureCycleRules.SightFactor(spinner.Cycle, 12) < 1f && CreatureCycleRules.SightFactor(spinner.Cycle, 23) > 1f, "Spinner sight shrinks by day and expands at night.");
            Assert(CreatureCycleRules.RestFactor(spinner.Cycle, 12) > 1f && CreatureCycleRules.RestFactor(spinner.Cycle, 23) < 1f, "Spinner rests longer by day and shorter at night.");
            Assert(CreatureCycleRules.LeashFactor(spinner, false, 23) > 1f && CreatureCycleRules.LeashFactor(beetle, false, 12) == 1f, "Nocturnal creatures widen leash at night.");
            Assert(CreatureCycleRules.IsNightHunting(spinner, false, 23) && !CreatureCycleRules.IsNightHunting(spinner, false, 12), "Spinner hunts at night only.");
            Assert(CreatureCycleRules.IsNightHunting(rat, isNamed: true, 23) && !CreatureCycleRules.IsNightHunting(rat, isNamed: false, 23), "Named nocturnal rat hunts at night.");
        }

        private static void ValidateCaravanPersona()
        {
            var a = CaravanPersona.For(424242UL);
            var b = CaravanPersona.For(424242UL);
            Assert(a.Name == b.Name && a.ShortName == b.ShortName && a.LookSeed == b.LookSeed, "CaravanPersona.For is deterministic.");
            Assert(Simpiens.Simulation.People.CrawlerLook.Generate(a.LookSeed, CaravanPersona.SyntheticId).IsComplete, "Caravan merchant look is complete.");
            AssertLatin1(a.Name, "Merchant Name");
            AssertLatin1(a.Title, "Merchant Title");
            for (uint v = 0; v < 8; v++)
            {
                AssertLatin1(a.Banter(CaravanStage.Arriving, v), "Arriving banter");
                AssertLatin1(a.Banter(CaravanStage.Trading, v), "Trading banter");
                AssertLatin1(a.Banter(CaravanStage.Leaving, v), "Leaving banter");
            }
            CaravanPersona.SummarizeTrade(SupplyTuning.Default, out string brings, out string buys);
            Assert(!string.IsNullOrWhiteSpace(brings) && !string.IsNullOrWhiteSpace(buys), "SummarizeTrade produces brings and buys.");
            AssertLatin1(brings, "Brings summary");
            AssertLatin1(buys, "Buys summary");
        }

        private static void AssertLatin1(string text, string label)
        {
            Assert(!string.IsNullOrWhiteSpace(text), $"{label} is non-empty.");
            foreach (char c in text) Assert(c <= 'ÿ', $"{label} uses Latin-1 only ('{c}').");
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("[DrifterArchetypeValidator] FAILED: " + message);
        }
    }
}
