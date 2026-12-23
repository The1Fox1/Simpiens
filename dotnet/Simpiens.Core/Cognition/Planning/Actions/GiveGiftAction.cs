using System.Threading;
using System.Threading.Tasks;
using Simpiens.Cognition.Contracts;
using Simpiens.Cognition.Pathfinding;

namespace Simpiens.Cognition.Planning.Actions
{
    /// <summary>
    /// Action (Epic LIFE-2, L5.4): walks to a recipient peer and hands over a carried personal good,
    /// or enjoys it as a self-treat when holding a TreatMyself want.
    /// Preconditions: HasGift = true. Effects: GiftGiven = true.
    /// </summary>
    public class GiveGiftAction : GoapAction
    {
        private readonly IAsyncPathfinder _pathfinder;

        public GiveGiftAction(IAsyncPathfinder pathfinder = null, float cost = 1.0f) : base("GiveGift", cost)
        {
            _pathfinder = pathfinder;
            Preconditions = WorldState.Empty.With(StateFact.HasGift, true);
            Effects = WorldState.Empty.With(StateFact.GiftGiven, true);
        }

        public override bool IsValid(AgentContext context) =>
            GiftTargeting.TryFindCarriedPersonalGood(context.Inventory, out _)
                ? GiftTargeting.TryChooseDelivery(context, out _, out _, out _, out _)
                : GiftTargeting.TryChoosePurchase(context, out _, out _, out _, out _, out _, out _);

        public override AgentIntent CreateIntent(AgentContext context)
        {
            if (!GiftTargeting.TryChooseDelivery(context, out var recipientId, out _, out var item, out bool selfTreat))
                return new IdleIntent(context.AgentId, 0.2f);
            return new GiveGiftIntent(context.AgentId, selfTreat ? default : recipientId, item, null);
        }

        public override async ValueTask<AgentIntent> CreateIntentAsync(AgentContext context, CancellationToken ct = default)
        {
            if (!GiftTargeting.TryChooseDelivery(context, out var recipientId, out var recipientPos, out var item, out bool selfTreat))
                return new IdleIntent(context.AgentId, 0.2f);
            if (selfTreat || recipientId.IsEmpty)
                return new GiveGiftIntent(context.AgentId, default, item, null);

            float reach = Handlers.GiveGiftIntentHandler.GiftReach;
            if (_pathfinder == null || (recipientPos - context.Position).SqrMagnitude <= reach * reach)
                return new GiveGiftIntent(context.AgentId, recipientId, item, null);

            var path = await _pathfinder.CalculatePathAsync(
                new PathRequest { StartPosition = context.Position, TargetPosition = recipientPos, RequesterId = context.AgentId },
                context.Snapshot);
            if (ResourceTargeting.IsReachable(path, recipientPos))
                return new GiveGiftIntent(context.AgentId, recipientId, item, path);

            path?.ReturnToPool();
            return new GiveGiftIntent(context.AgentId, recipientId, item, null);
        }
    }
}
