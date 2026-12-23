using Simpiens.Cognition.Contracts;
using Simpiens.Simulation.Economy;

namespace Simpiens.Cognition.Planning.Actions
{
    /// <summary>
    /// Action (Epic LIFE-2, L5.4): buys an affordable personal good at the stall matching the recipient's known taste
    /// (or own taste for a self-treat), strictly gated behind the spare-gold safety floor.
    /// Preconditions: AtTradeStall = true. Effects: HasGift = true.
    /// </summary>
    public class BuyGiftAction : GoapAction
    {
        public BuyGiftAction(float cost = 1.0f) : base("BuyGift", cost)
        {
            Preconditions = WorldState.Empty.With(StateFact.AtTradeStall, true);
            Effects = WorldState.Empty.With(StateFact.HasGift, true);
        }

        public override bool IsValid(AgentContext context) =>
            GiftTargeting.TryChoosePurchase(context, out _, out _, out _, out _, out _, out _);

        public override AgentIntent CreateIntent(AgentContext context)
        {
            if (!GiftTargeting.TryChoosePurchase(context, out var stall, out var good, out ushort maxPrice, out _, out _, out _))
                return new IdleIntent(context.AgentId, 0.2f);
            return new TradeIntent(context.AgentId, stall.StallEntityId, TradeActionType.BuyItem, good, quantity: 1, maxExpectedPricePerUnit: maxPrice);
        }
    }
}
