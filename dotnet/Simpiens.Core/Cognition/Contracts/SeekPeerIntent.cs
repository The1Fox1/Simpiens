using Simpiens.Cognition.Pathfinding;

namespace Simpiens.Cognition.Contracts
{
    /// <summary>
    /// Walks toward a chosen peer to hold a topical conversation (Epic LIFE-2, L4.4, F1).
    /// Replaces the WanderIntent placeholder previously emitted by <see cref="Planning.Actions.TravelToPeerAction"/>.
    /// </summary>
    public class SeekPeerIntent : AgentIntent
    {
        public readonly EntityId TargetPeerId;
        public readonly PathResponse Path;

        public SeekPeerIntent(EntityId agentId, EntityId targetPeerId, PathResponse path) : base(agentId)
        {
            TargetPeerId = targetPeerId;
            Path = path;
        }
    }
}
