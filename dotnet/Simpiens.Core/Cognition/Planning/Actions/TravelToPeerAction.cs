using System.Threading;
using System.Threading.Tasks;
using Simpiens.Cognition.Contracts;
using Simpiens.Cognition.Pathfinding;

namespace Simpiens.Cognition.Planning.Actions
{
    /// <summary>
    /// Action (upgraded Epic LIFE-2, L4.4): navigates toward a chosen awake peer to hold a topical conversation
    /// (or fulfil a <see cref="Simulation.Life.WantTarget.Friend"/> want), falling back to wandering when no peer is reachable.
    /// Preconditions: None. Effects: IsNearPeer = true, HasExchangedGossip = true.
    /// </summary>
    public class TravelToPeerAction : GoapAction
    {
        private readonly IAsyncPathfinder _pathfinder;

        public TravelToPeerAction(IAsyncPathfinder pathfinder = null, float cost = 2.0f) : base("TravelToPeer", cost)
        {
            _pathfinder = pathfinder;
            Preconditions = WorldState.Empty;
            Effects = WorldState.Empty
                .With(StateFact.IsNearPeer, true)
                .With(StateFact.HasExchangedGossip, true);
        }

        public override AgentIntent CreateIntent(AgentContext context)
        {
            if (SocialTargeting.TryChoosePeer(context, out var peerId, out _, out _))
                return new SeekPeerIntent(context.AgentId, peerId, null);
            return new WanderIntent(context.AgentId, new PathResponse());
        }

        public override async ValueTask<AgentIntent> CreateIntentAsync(AgentContext context, CancellationToken ct = default)
        {
            if (!SocialTargeting.TryChoosePeer(context, out var peerId, out var peerPos, out _))
                return new WanderIntent(context.AgentId, new PathResponse());

            if (_pathfinder == null || (peerPos - context.Position).SqrMagnitude <= SocialTargeting.ConversationReach * SocialTargeting.ConversationReach)
                return new SeekPeerIntent(context.AgentId, peerId, null);

            var path = await _pathfinder.CalculatePathAsync(new PathRequest
            {
                StartPosition = context.Position,
                TargetPosition = peerPos,
                RequesterId = context.AgentId
            }, context.Snapshot);

            if (path != null && path.IsValid && path.Length > 0 &&
                Vec2.Distance(path.Waypoints[path.Length - 1], peerPos) <= Handlers.SeekPeerIntentHandler.TalkReach)
            {
                return new SeekPeerIntent(context.AgentId, peerId, path);
            }

            path?.ReturnToPool();
            return new WanderIntent(context.AgentId, new PathResponse());
        }
    }
}
