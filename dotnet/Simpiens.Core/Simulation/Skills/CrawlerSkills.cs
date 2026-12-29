using Simpiens.Cognition;
using Simpiens.Cognition.Inventory;

namespace Simpiens.Simulation.Skills
{
    /// <summary>
    /// How good a crawler is at a kind of work (Epic 10 Part 3, K9.8a): its effective level, the one number every effect and
    /// choice reads, as <see cref="Simpiens.Simulation.Items.CrawlerStats"/> is for what its equipment makes of it. A pure
    /// function of the crawler's skills and what it wears, both of which cognition's copy holds, so the main thread and
    /// cognition read the same number.
    /// <para>
    /// Today it is the learned level of the skill the table gives the work. Whatever later changes how good a crawler is at
    /// its work without being practice (a piece of gear, a talent, a family's share) enters here, and the learned level
    /// (<see cref="SkillSet.Level"/>) stays what practice raises, the save holds and the dossier lists.
    /// </para>
    /// </summary>
    public static class CrawlerSkills
    {
        /// <summary>
        /// The effective level of a crawler with <paramref name="skills"/>, wearing <paramref name="worn"/>, at
        /// <paramref name="work"/>, from 0 to <see cref="SkillRules.MaxLevel"/>; 0 for work no skill answers.
        /// </summary>
        public static int Level(in SkillSet skills, IAgentInventory worn, in SkillWork work) => skills.Level(SkillTable.SkillFor(work));

        /// <summary>As <see cref="Level(in SkillSet, IAgentInventory, in SkillWork)"/>, for a crawler's state on the main thread; 0 for none.</summary>
        public static int Level(AgentState crawler, in SkillWork work) => crawler == null ? 0 : Level(crawler.Skills, crawler.Inventory, work);

        /// <summary>
        /// The best band a crawler with <paramref name="skills"/>, wearing <paramref name="worn"/>, stands at in any of its
        /// work (Epic 11, S2.2, D8): what it asks to be paid for. Today the band of its best learned level.
        /// </summary>
        public static SkillBand BestBand(in SkillSet skills, IAgentInventory worn)
        {
            int best = 0;
            var all = SkillTable.All;
            for (int i = 0; i < all.Count; i++)
            {
                int level = skills.Level(all[i].Id);
                if (level > best) best = level;
            }
            return SkillRules.BandOf(best);
        }

        /// <inheritdoc cref="BestBand(in SkillSet, IAgentInventory)"/>
        public static SkillBand BestBand(AgentState crawler) => crawler == null ? SkillBand.Novice : BestBand(crawler.Skills, crawler.Inventory);

        /// <summary>True when <paramref name="crawler"/> is actively scouting (solo ScoutIntent or guild Scout expedition).</summary>
        public static bool IsActivelyScouting(AgentState crawler)
            => crawler != null && (crawler.CurrentIntent is Simpiens.Cognition.Contracts.ScoutIntent || crawler.Expedition.IsScouting);

        /// <summary>Multiplier on creature sight distance while scouting (Epic 12, D2.3, Q6).</summary>
        public static float ScoutSightScale(AgentState crawler)
        {
            if (!IsActivelyScouting(crawler)) return 1f;
            var work = SkillWork.Scout();
            int level = Level(crawler, work);
            int stealth = CrawlerTechniques.Get(crawler, work, TechniqueStat.Stealth);
            float reduction = System.Math.Clamp(0.03f * level + stealth * 0.01f, 0f, 0.45f);
            return 1f - reduction;
        }

        /// <summary>Multiplier on sector hazard damage while scouting (Epic 12, D2.3, Q6).</summary>
        public static float ScoutHazardScale(AgentState crawler)
        {
            if (!IsActivelyScouting(crawler)) return 1f;
            var work = SkillWork.Scout();
            int level = Level(crawler, work);
            int stealth = CrawlerTechniques.Get(crawler, work, TechniqueStat.Stealth);
            float reduction = System.Math.Clamp(0.02f * level + stealth * 0.005f, 0f, 0.30f);
            return 1f - reduction;
        }

        /// <summary>Survey duration multiplier from Scouting level and Pace technique (clamped &gt;= 0.35).</summary>
        public static float ScoutSurveyDurationScale(AgentState crawler)
        {
            var work = SkillWork.Scout();
            int level = Level(crawler, work);
            float pace = CrawlerTechniques.Factor(CrawlerTechniques.Get(crawler, work, TechniqueStat.Pace));
            if (pace < 0.5f) pace = 0.5f;
            float scale = 1f / ((1f + 0.08f * level) * pace);
            return scale < 0.35f ? 0.35f : scale;
        }
    }
}
