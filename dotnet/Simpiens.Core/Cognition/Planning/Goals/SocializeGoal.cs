using Simpiens.Cognition.Contracts;

namespace Simpiens.Cognition.Planning.Goals
{
    /// <summary>
    /// Goal: Seek out companions to converse and fulfill social needs.
    /// DesiredState: HasExchangedGossip = true.
    /// Priority: Scales inversely with current agent Social drive (100 - Social).
    /// </summary>
    public class SocializeGoal : GoapGoal
    {
        public SocializeGoal() : base("Socialize", WorldState.Empty.With(StateFact.HasExchangedGossip, true), Motive.Company, ActivityFamily.Social)
        {
        }

        public override float BasePriority(AgentContext context)
        {
            // The more isolated (lower social score), the higher the priority
            float priority = 100f - context.Social;

            // Active friend-seeing want lifts the pull so crawlers actually seek out the friend they miss (Epic LIFE-2, L4.4)
            if (SocialTargeting.TryChooseWantedFriend(context, out _, out _, out float wantPull))
            {
                if (wantPull > priority) priority = wantPull;
                else priority += 12f;
            }

            // Relational modifier: If agent knows warm or trusted companions, socializing is more appealing
            if (context.Memory != null && context.Memory.AffinityMap != null)
            {
                foreach (var kvp in context.Memory.AffinityMap)
                {
                    var record = context.Memory.GetAffinity(kvp.Key, context.CurrentTick);
                    if (record.Warmth >= 20 || record.Trust >= 20)
                    {
                        priority += 10f;
                        break;
                    }
                }
            }

            return priority * Considerations.TraitFactor(context.Personality.Sociability, Considerations.SociabilityOnSocial);
        }

        /// <summary>
        /// Crawlers arrive at neutral Social (50); seeking a peer out of loneliness activates once Social dips below 45
        /// (preventing a tick-2 Road Gate pileup before crawlers enter the outpost), or immediately when holding a friend-seeing want.
        /// </summary>
        public const float LonelyThreshold = 45f;

        public override bool IsValid(AgentContext context)
        {
            if (context.Social < LonelyThreshold) return true;
            if (context.Hunger >= RecreateGoal.HungerLine || context.Energy < Considerations.TiredEnergy || context.Health < Vitality.TreatWoundsBelow) return false;
            return SocialTargeting.TryChooseWantedFriend(context, out _, out _, out _);
        }
    }
}
