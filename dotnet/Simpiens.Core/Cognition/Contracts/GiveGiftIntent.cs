using Simpiens.Cognition.Pathfinding;
using Simpiens.Simulation.Economy;

namespace Simpiens.Cognition.Contracts
{
    /// <summary>
    /// Walks to <see cref="RecipientId"/> and hands over a personal good <see cref="Item"/>,
    /// or enjoys it as a personal treat when <see cref="RecipientId"/> is empty (Epic LIFE-2, L5.4).
    /// </summary>
    public class GiveGiftIntent : AgentIntent
    {
        public EntityId RecipientId { get; }
        public ItemType Item { get; }
        public PathResponse Path { get; }

        public GiveGiftIntent(EntityId agentId, EntityId recipientId, ItemType item, PathResponse path) : base(agentId)
        {
            RecipientId = recipientId;
            Item = item;
            Path = path;
        }
    }
}
