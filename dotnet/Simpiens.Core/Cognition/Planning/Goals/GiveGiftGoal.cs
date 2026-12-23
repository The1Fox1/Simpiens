using Simpiens.Cognition.Contracts;

namespace Simpiens.Cognition.Planning.Goals
{
    /// <summary>
    /// Goal (Epic LIFE-2, L5.4): buy a personal good at the stall with spare gold and give it to a warm peer
    /// (preferring their known taste) or enjoy it as a personal treat.
    /// DesiredState: GiftGiven = true. Never outranks hunger, rest, healing, or work directives.
    /// </summary>
    public class GiveGiftGoal : GoapGoal
    {
        public GiveGiftGoal() : base("GiveGift", WorldState.Empty.With(StateFact.GiftGiven, true), Motive.Want, ActivityFamily.Leisure)
        {
        }

        public override float BasePriority(AgentContext context) =>
            GiftTargeting.EvaluateGoal(context, out float priority) ? priority : 0f;

        public override bool IsValid(AgentContext context) =>
            GiftTargeting.EvaluateGoal(context, out _);
    }
}
