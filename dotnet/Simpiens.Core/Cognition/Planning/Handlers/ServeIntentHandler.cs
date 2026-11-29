using Simpiens.Cognition.Contracts;
using Simpiens.Entities;
using Simpiens.Simulation;
using Simpiens.Simulation.Places;

namespace Simpiens.Cognition.Planning.Handlers
{
    /// <summary>
    /// Executes a ServeIntent (Epic PLACES plan 3, V.2, V.3, D9): at the bar, the hand takes the order's item from the business's shelf
    /// into its hands; it carries it on its path to the patron's seat, and within reach hands it over: the patron pays the till, its
    /// spell begins and the tavern's serving is told (<see cref="BusinessService.Deliver"/>). An order no longer its own (the patron gave
    /// up, the order expired) ends it, an item in hand gone back to the shelf; none on the shelf, the order is withdrawn. Main thread.
    /// </summary>
    public class ServeIntentHandler : IntentHandlerBase<ServeIntent>
    {
        /// <summary>Within this of the patron's seat the hand hands the item over.</summary>
        public const float HandReach = 1.5f;

        protected override IntentResult Execute(WorldEntity node, ServeIntent serve, ActiveIntentState state, IIntentExecutionContext context)
        {
            var agent = node.Agent;
            var businesses = context.Businesses;
            if (agent == null || businesses == null || !businesses.TryGetOrder(serve.OrderId, out var order) || order.Server != node.Id)
            {
                if (agent != null) agent.VisualState = AgentVisualState.Idle;
                return IntentResult.Success; // no longer its to serve
            }

            if (order.State == OrderState.Assigned)
            {
                // At the bar: the item from the shelf into its hands
                if (!agent.Station.AtStation(node.Position)) return IntentResult.PathBlocked; // the bar first, as its work
                if (!businesses.Take(serve.OrderId, node.Id)) return IntentResult.Failed; // none on the shelf: the order withdrawn
            }

            // The carry to the seat, and the hand-over within reach
            if ((order.SeatPosition - node.Position).SqrMagnitude > HandReach * HandReach)
            {
                if (serve.Path == null) return IntentResult.PathBlocked;
                agent.VisualState = AgentVisualState.Walking;
                var walked = context.ExecutePathMovement(node, serve.Path, state);
                if (walked == IntentResult.InProgress) return IntentResult.InProgress;
                if ((order.SeatPosition - node.Position).SqrMagnitude > HandReach * HandReach) return walked == IntentResult.Success ? IntentResult.PathBlocked : walked;
            }
            agent.VisualState = AgentVisualState.Idle;
            businesses.Deliver(serve.OrderId, node.Id, context);
            return IntentResult.Success;
        }
    }
}
