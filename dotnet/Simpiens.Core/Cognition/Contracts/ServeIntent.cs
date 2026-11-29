using Simpiens.Cognition.Pathfinding;

namespace Simpiens.Cognition.Contracts
{
    /// <summary>
    /// A hand at a business's bar serves an order (Epic PLACES plan 3, V.2, D9): it takes the item from the shelf at the bar into its
    /// hands, carries it on <see cref="Path"/> to the patron's seat and hands it over there (V.3).
    /// </summary>
    public class ServeIntent : AgentIntent
    {
        public readonly ushort OrderId;
        public readonly PathResponse Path;

        public ServeIntent(EntityId agentId, ushort orderId, PathResponse path) : base(agentId)
        {
            OrderId = orderId;
            Path = path;
        }
    }
}
