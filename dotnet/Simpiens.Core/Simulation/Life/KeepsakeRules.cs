using System;
using Simpiens.Cognition.Contracts;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Skills;

namespace Simpiens.Simulation.Life
{
    /// <summary>How a recipient judged a gift against their tastes (Epic LIFE-2, L5.0).</summary>
    public enum GiftReaction : sbyte
    {
        Awkward = -1,
        Thoughtful = 0,
        Loved = 1,
    }

    /// <summary>
    /// Deterministic taste draw and gift-matching rules (Epic LIFE-2, L5.0).
    /// Reads <see cref="TasteTable"/>; never switches on individual taste tags.
    /// </summary>
    public static class TasteRules
    {
        /// <summary>Weight multiplier from personality lean and curiosity when drawing a crawler's favourite taste.</summary>
        public const float LeanWeight = 1.25f;
        public const float CuriosityWeight = 1.0f;

        /// <summary>
        /// Draws deterministic (<paramref name="like"/>, <paramref name="dislike"/>) tastes for a crawler on
        /// <see cref="SimRandomSalt.Taste"/>. Like leans toward the crawler's personality &amp; curiosity; dislike leans away
        /// and is always distinct from <paramref name="like"/>.
        /// </summary>
        public static void Draw(ulong seed, EntityId entityId, in AgentPersonality personality, float curiosity, out TasteTag like, out TasteTag dislike)
        {
            var all = TasteTable.All;
            if (all.Count < 2)
            {
                like = all.Count > 0 ? all[0].Id : TasteTag.None;
                dislike = TasteTag.None;
                return;
            }

            var rng = SimRandom.For(seed, entityId, 0, SimRandomSalt.Taste);
            Span<float> likeWeights = stackalloc float[TasteTable.Capacity];
            Span<float> dislikeWeights = stackalloc float[TasteTable.Capacity];

            for (int i = 0; i < all.Count; i++)
            {
                var row = all[i];
                float lean = SkillSet.Lean(row.Lean, personality);
                float curBonus = row.FavoursCuriosity ? Math.Max(0f, curiosity) * CuriosityWeight : 0f;
                float curPenalty = row.FavoursCuriosity ? Math.Max(0f, -curiosity) * CuriosityWeight : 0f;
                likeWeights[i] = 1f + Math.Max(0f, lean) * LeanWeight + curBonus;
                dislikeWeights[i] = 1f + Math.Max(0f, -lean) * LeanWeight + curPenalty;
            }

            int likeIndex = PickIndex(ref rng, likeWeights, all.Count);
            like = all[likeIndex].Id;
            dislikeWeights[likeIndex] = 0f;
            int dislikeIndex = PickIndex(ref rng, dislikeWeights, all.Count);
            dislike = all[dislikeIndex].Id;
        }

        /// <summary>
        /// Returns the crawler's stored favourite taste, or falls back deterministically to <see cref="Draw"/> if the record
        /// predates L5 (0 = unset).
        /// </summary>
        public static TasteTag EffectiveLike(in CrawlerLife life, ulong seed, EntityId entityId, in AgentPersonality personality)
        {
            if (life.TasteLike != TasteTag.None) return life.TasteLike;
            Draw(seed, entityId, personality, life.Curiosity, out var like, out _);
            return like;
        }

        /// <summary>
        /// Returns the crawler's stored disliked taste, or falls back deterministically to <see cref="Draw"/> if unset.
        /// </summary>
        public static TasteTag EffectiveDislike(in CrawlerLife life, ulong seed, EntityId entityId, in AgentPersonality personality)
        {
            if (life.TasteDislike != TasteTag.None) return life.TasteDislike;
            Draw(seed, entityId, personality, life.Curiosity, out _, out var dislike);
            return dislike;
        }

        /// <summary>Grades how a recipient reacts to a personal good carrying <paramref name="itemTaste"/>.</summary>
        public static GiftReaction Judge(TasteTag itemTaste, TasteTag recipientLike, TasteTag recipientDislike)
        {
            if (itemTaste == TasteTag.None) return GiftReaction.Thoughtful;
            if (itemTaste == recipientLike) return GiftReaction.Loved;
            if (itemTaste == recipientDislike) return GiftReaction.Awkward;
            return GiftReaction.Thoughtful;
        }

        private static int PickIndex(ref SimRandom rng, Span<float> weights, int count)
        {
            float total = 0f;
            for (int i = 0; i < count; i++) total += weights[i];
            if (total <= 0f) return 0;
            float roll = rng.NextFloat() * total;
            int chosen = 0;
            for (int i = 0; i < count; i++)
            {
                if (weights[i] <= 0f) continue;
                chosen = i;
                if (roll < weights[i]) break;
                roll -= weights[i];
            }
            return chosen;
        }
    }

    /// <summary>
    /// Pure rules for recording and replacing keepsakes in <see cref="CrawlerLife"/> (Epic LIFE-2, L5.0, Q5).
    /// Loved gifts and partner gifts are stored; a 3rd keepsake replaces the oldest non-partner keepsake.
    /// </summary>
    public static class KeepsakeRules
    {
        /// <summary>
        /// Records a keepsake if it qualifies (<paramref name="isLoved"/> or <paramref name="isPartner"/>).
        /// Returns true if stored or refreshed in <paramref name="life"/>.
        /// </summary>
        public static bool Record(ref CrawlerLife life, EntityId from, ItemType item, byte grade, uint tick, bool isLoved, bool isPartner)
        {
            if ((!isLoved && !isPartner) || from.IsEmpty || item == ItemType.None) return false;

            var flags = KeepsakeFlags.None;
            if (isPartner) flags |= KeepsakeFlags.Partner;
            if (isLoved) flags |= KeepsakeFlags.Loved;

            // Update in-place if the same giver already gave this exact item
            for (int i = 0; i < CrawlerLife.KeepsakeCapacity; i++)
            {
                var existing = life.KeepsakeAt(i);
                if (!existing.IsEmpty && existing.From == from && existing.ItemType == item)
                {
                    existing.GivenAt = tick;
                    if (grade > existing.Grade) existing.Grade = grade;
                    existing.Flags = (byte)(existing.FlagSet | flags);
                    life.SetKeepsake(i, existing);
                    return true;
                }
            }

            // Use the first free slot
            for (int i = 0; i < CrawlerLife.KeepsakeCapacity; i++)
            {
                if (life.KeepsakeAt(i).IsEmpty)
                {
                    life.SetKeepsake(i, MakeSlot(from, item, grade, tick, flags));
                    return true;
                }
            }

            // Full: replace the oldest non-partner keepsake first
            int victim = -1;
            uint oldestNonPartner = uint.MaxValue;
            for (int i = 0; i < CrawlerLife.KeepsakeCapacity; i++)
            {
                var slot = life.KeepsakeAt(i);
                if (slot.IsPartner) continue;
                if (victim < 0 || slot.GivenAt < oldestNonPartner)
                {
                    victim = i;
                    oldestNonPartner = slot.GivenAt;
                }
            }

            // If all slots hold partner keepsakes, only another partner gift may replace the oldest one
            if (victim < 0)
            {
                if (!isPartner) return false;
                uint oldest = uint.MaxValue;
                for (int i = 0; i < CrawlerLife.KeepsakeCapacity; i++)
                {
                    var slot = life.KeepsakeAt(i);
                    if (victim < 0 || slot.GivenAt < oldest)
                    {
                        victim = i;
                        oldest = slot.GivenAt;
                    }
                }
            }

            life.SetKeepsake(victim, MakeSlot(from, item, grade, tick, flags));
            return true;
        }

        /// <summary>True if <paramref name="life"/> currently holds any keepsake given by <paramref name="from"/>.</summary>
        public static bool HasKeepsakeFrom(in CrawlerLife life, EntityId from)
        {
            if (from.IsEmpty) return false;
            for (int i = 0; i < CrawlerLife.KeepsakeCapacity; i++)
            {
                var slot = life.KeepsakeAt(i);
                if (!slot.IsEmpty && slot.From == from) return true;
            }
            return false;
        }

        private static KeepsakeSlot MakeSlot(EntityId from, ItemType item, byte grade, uint tick, KeepsakeFlags flags) => new KeepsakeSlot
        {
            From = from,
            GivenAt = tick,
            Item = (byte)item,
            Grade = grade,
            Flags = (byte)flags,
            _pad = 0,
        };
    }
}
