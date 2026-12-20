using System;
using Simpiens.Cognition.Contracts;
using Simpiens.Simulation.Skills;

namespace Simpiens.Simulation.Social
{
    /// <summary>
    /// Pure deterministic symmetric pair chemistry in [-1, +1] (Epic LIFE-2, L4.1, Q3): zero saved bytes,
    /// zero allocations. Combines a seeded bell-shaped spark keyed on canonical (min(a,b), max(a,b)) with
    /// personality harmony and shared skill passions.
    /// </summary>
    public static class PairChemistry
    {
        public const float ClicksThreshold = 0.55f;
        public const float EasyThreshold = 0.15f;
        public const float PricklyThreshold = -0.35f;

        /// <summary>
        /// Computes symmetric chemistry in [-1, +1] between crawlers <paramref name="a"/> and <paramref name="b"/>.
        /// Order-independent: <c>Score(seed, a, b, ...)</c> equals <c>Score(seed, b, a, ...)</c> bit-for-bit.
        /// </summary>
        public static float Score(
            ulong seed,
            EntityId a,
            EntityId b,
            in AgentPersonality pa,
            in AgentPersonality pb,
            in CrawlerTraits ta,
            in CrawlerTraits tb)
        {
            if (a == b) return 0f;

            bool swap = a.CompareTo(b) > 0;
            EntityId lo = swap ? b : a;
            EntityId hi = swap ? a : b;

            // Triangular seeded spark in [-0.5, +0.5] so most pairs sit moderate while ~15% click strongly and ~10% rub wrong.
            ulong pairSeed = seed ^ ((ulong)(uint)hi.GetHashCode() * 0x9E3779B97F4A7C15UL);
            var rng = SimRandom.For(pairSeed, lo, 0, SimRandomSalt.Chemistry);
            float spark = (rng.NextFloat() - rng.NextFloat()) * 0.65f;

            // Symmetric personality harmony (each axis is in [-1, +1], so |diff| is in [0, 2]).
            float socHarmony = (1f - MathF.Abs(pa.Sociability - pb.Sociability)) * 0.14f;
            float loyHarmony = (1f - MathF.Abs(pa.Loyalty - pb.Loyalty)) * 0.12f;
            float dilHarmony = (1f - MathF.Abs(pa.Diligence - pb.Diligence)) * 0.08f;
            float greedClash = (pa.Greed > 0.35f && pb.Greed > 0.35f) ? -0.14f : 0f;

            // Shared passions (Epic 11) give pairs a natural common ground (+0.15 per shared passion, max +0.25).
            float passionBonus = 0f;
            var skills = SkillTable.All;
            for (int i = 0; i < skills.Count; i++)
            {
                var skill = skills[i].Id;
                if (ta.PassionFor(skill) != Passion.None && tb.PassionFor(skill) != Passion.None)
                {
                    passionBonus += 0.15f;
                    if (passionBonus >= 0.25f)
                    {
                        passionBonus = 0.25f;
                        break;
                    }
                }
            }

            return Math.Clamp(spark + socHarmony + loyHarmony + dilHarmony + greedClash + passionBonus, -1f, 1f);
        }

        /// <summary>Player-facing chemistry word for dossier hints and tooltips.</summary>
        public static string Label(float score) =>
            score >= ClicksThreshold ? "clicks"
            : score >= EasyThreshold ? "easy"
            : score <= PricklyThreshold ? "prickly"
            : string.Empty;
    }
}
