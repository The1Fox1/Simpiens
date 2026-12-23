using System;

namespace Simpiens.Simulation.Life
{
    /// <summary>
    /// What a crawler means to do with its day (Epic LIFE-1 plan 3, R.7, D34): drawn once a routine day, saved in its life record
    /// (byte 276). A work day is 0, so a record written before plan 3 reads one. Never reused: the value is what the record holds.
    /// </summary>
    public enum DayIntention : byte
    {
        Work = 0,
        Rest = 1,
        Training = 2,
        Want = 3,
    }

    /// <summary>
    /// The day's intention (D34): its odds from weariness, a recent windfall, the purse against its target, passions and wants;
    /// the draw on its own salt (<see cref="SimRandomSalt.Intention"/>), once a routine day; and what a day off does to weariness
    /// (D33: the first halves it, a second in a row clears it). Pure; the main thread draws and records it.
    /// </summary>
    public static class IntentionRules
    {
        /// <summary>The odds of a rest day, a training day and a want's day, each 0 to 1, their sum at most 1; the rest is a work day.</summary>
        public readonly struct Odds
        {
            public readonly float Rest, Training, Want;

            public Odds(float rest, float training, float want)
            {
                Rest = rest;
                Training = training;
                Want = want;
            }
        }

        /// <summary>Mild bias toward sharing a day off when a crawler's partner already holds a rest day (Epic LIFE-2, L6.3, Q8).</summary>
        public const float PartnerRestBonus = 0.25f;

        /// <summary>
        /// The odds for a crawler (D34): a rest day's base, plus weariness's share, plus a windfall within the last game day, plus
        /// a purse above its target, plus a mild bias if its partner is resting (L6.3); a training day's with a passion; a want's
        /// day's with a want held. Each within 0 and 1, and the three held to 1 together (rest first, then training, then the want).
        /// </summary>
        public static Odds For(in RhythmTuning tuning, float weariness, bool windfallYesterday, bool purseAboveTarget, bool hasPassion, bool holdsWant, bool partnerResting = false)
        {
            float rest = tuning.RestBase + tuning.RestByWeariness * Math.Clamp(weariness, 0f, CrawlerLife.MaxWeariness) / CrawlerLife.MaxWeariness
                + (windfallYesterday ? tuning.RestAfterWindfall : 0f) + (purseAboveTarget ? tuning.RestAbovePurse : 0f)
                + (partnerResting ? PartnerRestBonus : 0f);
            rest = Math.Clamp(rest, 0f, 1f);
            float training = Math.Clamp(hasPassion ? tuning.TrainingWithPassion : 0f, 0f, 1f - rest);
            float want = Math.Clamp(holdsWant ? tuning.WantDayWithWant : 0f, 0f, 1f - rest - training);
            return new Odds(rest, training, want);
        }

        /// <summary>Whether a windfall at <paramref name="windfall"/> (0 for none) fell within the game day before <paramref name="tick"/>.</summary>
        public static bool WindfallWithinADay(uint windfall, uint tick) => windfall != 0 && tick >= windfall && tick - windfall <= DayClock.TicksPerDay;

        /// <summary>Whether routine day <paramref name="day"/> (0 for day 1) is the outpost's rest day under Q11's switch (D37): every seventh.</summary>
        public static bool IsOutpostRestDay(in RhythmTuning tuning, long day) => tuning.OutpostRestDay && day >= 0 && (day + 1) % 7 == 0;

        /// <summary>The intention drawn for <paramref name="crawler"/> on routine day <paramref name="day"/>, by <paramref name="odds"/>.</summary>
        public static DayIntention Draw(in Odds odds, ulong seed, EntityId crawler, long day)
        {
            var rng = SimRandom.For(seed, crawler, day, SimRandomSalt.Intention);
            float roll = rng.NextFloat();
            if (roll < odds.Rest) return DayIntention.Rest;
            if (roll < odds.Rest + odds.Training) return DayIntention.Training;
            if (roll < odds.Rest + odds.Training + odds.Want) return DayIntention.Want;
            return DayIntention.Work;
        }

        /// <summary>
        /// Records <paramref name="intention"/> for <paramref name="day"/> in <paramref name="life"/>, and a day off's effect on
        /// weariness (D33): a rest day halves it, and a rest day after a rest day clears it.
        /// </summary>
        /// <param name="wokeAt">The tick it was drawn, when the crawler got up (Epic PLACES plan 1, G.3); 0 when unknown.</param>
        public static void Begin(ref CrawlerLife life, DayIntention intention, long day, uint wokeAt = 0u)
        {
            if (intention == DayIntention.Rest)
            {
                bool secondInARow = life.IntentionFor(day - 1) == DayIntention.Rest;
                life.Weary(secondInARow ? -CrawlerLife.MaxWeariness : -life.Weariness / 2f);
            }
            life.SetIntention(intention, day);
            life.Woke(wokeAt);
        }

        /// <summary>
        /// A member called in from its day off (D36): it kept to its orders, so its day is a work day; weariness stays as the day off
        /// left it.
        /// </summary>
        public static void CallIn(ref CrawlerLife life, long day)
        {
            if (life.IntentionFor(day) == DayIntention.Rest) life.SetIntention(DayIntention.Work, day); // when it woke stays
        }
    }
}
