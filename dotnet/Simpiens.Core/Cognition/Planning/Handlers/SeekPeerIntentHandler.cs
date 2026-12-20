using Simpiens.Cognition.Contracts;
using Simpiens.Entities;
using Simpiens.Simulation;
using Simpiens.Simulation.Spatial;

namespace Simpiens.Cognition.Planning.Handlers
{
    /// <summary>
    /// Executes a <see cref="SeekPeerIntent"/> (Epic LIFE-2, L4.4): walks to the target peer and triggers a
    /// topical conversation on arrival. Falls back cleanly if the peer vanishes, falls asleep, or enters danger.
    /// </summary>
    public class SeekPeerIntentHandler : IntentHandlerBase<SeekPeerIntent>
    {
        public const float TalkReach = 2.4f;

        protected override IntentResult Execute(WorldEntity node, SeekPeerIntent seek, ActiveIntentState state, IIntentExecutionContext context)
        {
            var agent = node.Agent;
            var target = context.WorldRegistry?.GetEntity(seek.TargetPeerId);
            if (agent == null || target == null || target.Type != EntityType.Pawn || target.Agent == null)
                return IntentResult.TargetMissing;

            var peerAgent = target.Agent;
            if (peerAgent.IsExhaustionCollapsed || peerAgent.IsDowned || peerAgent.VisualState == AgentVisualState.Sleeping)
                return IntentResult.TargetMissing;

            float distSqr = (target.Position - node.Position).SqrMagnitude;
            if (distSqr <= TalkReach * TalkReach)
            {
                context.TryConverseWith(node, seek.TargetPeerId);
                agent.VisualState = AgentVisualState.Idle;
                return IntentResult.Success;
            }

            if (seek.Path == null) return IntentResult.PathBlocked;

            var walk = context.ExecutePathMovement(node, seek.Path, state);
            if (walk == IntentResult.InProgress)
            {
                agent.VisualState = AgentVisualState.Walking;
                return IntentResult.InProgress;
            }

            if (walk == IntentResult.Success)
            {
                if ((target.Position - node.Position).SqrMagnitude <= (TalkReach + 0.6f) * (TalkReach + 0.6f))
                {
                    context.TryConverseWith(node, seek.TargetPeerId);
                    agent.VisualState = AgentVisualState.Idle;
                    return IntentResult.Success;
                }
                return IntentResult.PathBlocked;
            }

            return walk;
        }
    }
}
