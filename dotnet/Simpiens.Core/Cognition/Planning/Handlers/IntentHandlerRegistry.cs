using System;
using System.Collections.Generic;
using Simpiens.Entities;
using Simpiens.Simulation;
using Simpiens.Simulation.Economy;

namespace Simpiens.Cognition.Contracts
{
    /// <summary>
    /// Pure C# registry for mapping and executing AgentIntent types without heap allocations during simulation ticks.
    /// </summary>
    public class IntentHandlerRegistry : IIntentHandlerRegistry
    {
        private readonly Dictionary<Type, IIntentHandler> _handlers = new Dictionary<Type, IIntentHandler>(16);

        public void RegisterHandler(IIntentHandler handler)
        {
            if (handler == null) throw new ArgumentNullException(nameof(handler));
            _handlers[handler.SupportedIntentType] = handler;
        }

        public bool TryGetHandler(Type intentType, out IIntentHandler handler)
        {
            return _handlers.TryGetValue(intentType, out handler);
        }

        public IntentResult ExecuteIntent(WorldEntity node, ActiveIntentState state, IIntentExecutionContext context)
        {
            if (state == null || state.Intent == null)
            {
                return IntentResult.Aborted;
            }

            if (_handlers.TryGetValue(state.Intent.GetType(), out var handler))
            {
                return handler.Execute(node, state, context);
            }

            // Fallback for intents without registered handlers
            return IntentResult.Success;
        }

        /// <summary>
        /// Creates a registry pre-populated with default handlers for all core game intents.
        /// </summary>
        public static IntentHandlerRegistry CreateDefault()
        {
            var registry = new IntentHandlerRegistry();
            registry.RegisterHandler(new Simpiens.Cognition.Planning.Handlers.WanderIntentHandler());
            registry.RegisterHandler(new Simpiens.Cognition.Planning.Handlers.PanicIntentHandler());
            registry.RegisterHandler(new Simpiens.Cognition.Planning.Handlers.HarvestResourceIntentHandler());
            registry.RegisterHandler(new Simpiens.Cognition.Planning.Handlers.ShareResourceIntentHandler());
            registry.RegisterHandler(new Simpiens.Cognition.Planning.Handlers.IdleIntentHandler());
            registry.RegisterHandler(new Simpiens.Cognition.Planning.Handlers.EatCarriedFoodIntentHandler());
            registry.RegisterHandler(new Simpiens.Cognition.Planning.Handlers.TradeIntentHandler());
            registry.RegisterHandler(new Simpiens.Cognition.Planning.Handlers.ClaimBountyIntentHandler());
            registry.RegisterHandler(new Simpiens.Cognition.Planning.Handlers.DeliverBountyIntentHandler());
            registry.RegisterHandler(new Simpiens.Cognition.Planning.Handlers.ScoutIntentHandler());
            registry.RegisterHandler(new Simpiens.Cognition.Planning.Handlers.SleepAtBunkIntentHandler());
            registry.RegisterHandler(new Simpiens.Cognition.Planning.Handlers.LeaveOutpostIntentHandler());
            registry.RegisterHandler(new Simpiens.Cognition.Planning.Handlers.RetreatIntentHandler());
            registry.RegisterHandler(new Simpiens.Cognition.Planning.Handlers.FleeIntentHandler());
            registry.RegisterHandler(new Simpiens.Cognition.Planning.Handlers.FightIntentHandler());
            registry.RegisterHandler(new Simpiens.Cognition.Planning.Handlers.TreatWoundsIntentHandler());
            registry.RegisterHandler(new Simpiens.Cognition.Planning.Handlers.ReadManualIntentHandler()); // Epic 11, S3.3
            registry.RegisterHandler(new Simpiens.Cognition.Planning.Handlers.DrillIntentHandler()); // Epic 11, S3.4
            registry.RegisterHandler(new Simpiens.Cognition.Planning.Handlers.RecreateIntentHandler()); // Epic LIFE-1 plan 2, L2.5
            registry.RegisterHandler(new Simpiens.Cognition.Planning.Handlers.WorkStationIntentHandler());
            registry.RegisterHandler(new Simpiens.Cognition.Planning.Handlers.ServeIntentHandler()); // Epic PLACES plan 3, V.2
            registry.RegisterHandler(new Simpiens.Cognition.Planning.Handlers.PickUpIntentHandler()); // Epic 10 Part 3, K4.3
            registry.RegisterHandler(new Simpiens.Cognition.Planning.Handlers.CarryIntentHandler()); // K5.2
            registry.RegisterHandler(new Simpiens.Cognition.Planning.Handlers.GiveMedicineIntentHandler()); // K5.3
            registry.RegisterHandler(new Simpiens.Cognition.Planning.Handlers.HuntIntentHandler()); // K6.2
            registry.RegisterHandler(new Simpiens.Cognition.Planning.Handlers.SeekPeerIntentHandler()); // Epic LIFE-2, L4.4
            registry.RegisterHandler(new Simpiens.Cognition.Planning.Handlers.GiveGiftIntentHandler()); // Epic LIFE-2, L5.4
            return registry;
        }
    }
}
