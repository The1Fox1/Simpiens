using System.Collections.Generic;
using Simpiens.Cognition.Contracts;
using Simpiens.Cognition.Groups;
using Simpiens.Diagnostics;
using Simpiens.Narrative;
using Simpiens.Simulation.Spatial;
using Simpiens.Simulation.World;
using ZLogger;

namespace Simpiens.Simulation.Social
{
    /// <summary>
    /// The outpost's social life on the main thread: gossip between crawlers who meet, the hearth's comfort and bonding,
    /// settlements emerging around it, and leadership succession (Epic 8). Main thread.
    /// </summary>
    internal sealed class SocialDynamics
    {
        private readonly Dictionary<EntityId, AnchorData> _anchors = new Dictionary<EntityId, AnchorData>();
        private readonly List<WorldEntity> _hearthPawnsBuffer = new List<WorldEntity>(32);
        private readonly List<ISocialAgent> _hearthAgentsBuffer = new List<ISocialAgent>(32);
        private readonly List<AnchorData> _activeAnchorsBuffer = new List<AnchorData>(16);
        private readonly SuccessionEngine _successionEngine = new SuccessionEngine();

        private const float GossipRadius = 2.5f;

        private readonly IWorldRegistry _worldRegistry;
        private readonly IGroupRegistry _groupRegistry;
        private readonly ISectorRegistry _sectors;
        private readonly INarrativeChronicleService _chronicleService;
        private readonly ISimulationClock _clock;

        public SocialDynamics(
            IWorldRegistry worldRegistry = null,
            IGroupRegistry groupRegistry = null,
            ISectorRegistry sectors = null,
            INarrativeChronicleService chronicleService = null,
            ISimulationClock clock = null)
        {
            _worldRegistry = worldRegistry;
            _groupRegistry = groupRegistry;
            _sectors = sectors;
            _chronicleService = chronicleService;
            _clock = clock;
        }

        public void RegisterAnchor(EntityId id, Vec2 position, float radius = 3.0f)
        {
            _anchors[id] = new AnchorData(id, position, radius);
        }

        public void CheckGossipOpportunity(WorldEntity node, ulong seed = 0)
        {
            var agentA = node.Agent;
            if (agentA == null || agentA.Memory == null || agentA.IsExhaustionCollapsed) return;
            if (_worldRegistry == null) return;

            uint currentTick = _clock != null ? (uint)_clock.CurrentTick : 0;

            var activeNodes = _worldRegistry.ActiveEntities;
            int count = activeNodes.Count;
            for (int i = 0; i < count; i++)
            {
                var otherNode = activeNodes[i];
                if (otherNode == node || otherNode.Type != EntityType.Pawn) continue;

                float distSqr = (otherNode.Position - node.Position).SqrMagnitude;
                if (distSqr <= GossipRadius * GossipRadius)
                {
                    var agentB = otherNode.Agent;
                    if (agentB != null && ConversationRules.TryConverse(agentA, agentB, seed, currentTick, cooldownTicks: 300, out var res))
                    {
                        RecordConversationChronicle(agentA.AgentId, agentB.AgentId, node.Position, currentTick, in res);
                        EvaluateConversationBond(agentA, agentB, in res, seed, currentTick, node.Position);
                        SimLog.Social.ZLogDebug($"Talk ({res.Topic}/{res.Outcome}): {SimLog.Agent(agentA.AgentId)} and {SimLog.Agent(agentB.AgentId)}");
                        break;
                    }
                }
            }
        }

        /// <summary>Executes an intentional arrival conversation between <paramref name="node"/> and <paramref name="peerId"/> (Epic LIFE-2, L4.4).</summary>
        public bool TryConverseWith(WorldEntity node, EntityId peerId, ulong seed = 0)
        {
            if (_worldRegistry == null || node?.Agent == null || peerId.IsEmpty) return false;
            var otherNode = _worldRegistry.GetEntity(peerId);
            if (otherNode == null || otherNode.Type != EntityType.Pawn || otherNode.Agent == null) return false;
            if ((otherNode.Position - node.Position).SqrMagnitude > (GossipRadius + 0.5f) * (GossipRadius + 0.5f)) return false;

            uint currentTick = _clock != null ? (uint)_clock.CurrentTick : 0;
            if (!ConversationRules.TryConverse(node.Agent, otherNode.Agent, seed, currentTick, cooldownTicks: 100, out var res))
                return false;

            RecordConversationChronicle(node.Agent.AgentId, otherNode.Agent.AgentId, node.Position, currentTick, in res);
            EvaluateConversationBond(node.Agent, otherNode.Agent, in res, seed, currentTick, node.Position);
            SimLog.Social.ZLogDebug($"Intentional talk ({res.Topic}/{res.Outcome}): {SimLog.Agent(node.Agent.AgentId)} and {SimLog.Agent(otherNode.Agent.AgentId)}");
            return true;
        }

        public void EvaluateHearthProximity(uint currentTick, ulong seed = 0)
        {
            if (_worldRegistry == null) return;

            // Collect all anchors (from registered anchors and active world nodes)
            _activeAnchorsBuffer.Clear();
            foreach (var kvp in _anchors)
            {
                _activeAnchorsBuffer.Add(kvp.Value);
            }
            StableSort.Sort(_activeAnchorsBuffer, (a, b) => a.EntityId.CompareTo(b.EntityId));

            var activeNodes = _worldRegistry.ActiveEntities;
            int totalNodes = activeNodes.Count;

            for (int i = 0; i < totalNodes; i++)
            {
                var n = activeNodes[i];
                if (n.Type == EntityType.Anchor && !_anchors.ContainsKey(n.Id))
                {
                    _activeAnchorsBuffer.Add(new AnchorData(n.Id, n.Position, 3.0f));
                }
            }

            int anchorCount = _activeAnchorsBuffer.Count;
            if (anchorCount == 0) return;

            for (int a = 0; a < anchorCount; a++)
            {
                var anchor = _activeAnchorsBuffer[a];
                _hearthPawnsBuffer.Clear();

                for (int n = 0; n < totalNodes; n++)
                {
                    var node = activeNodes[n];
                    if (node.Type == EntityType.Pawn && node.Agent != null)
                    {
                        if (Vec2.Distance(node.Position, anchor.Position) <= anchor.Radius)
                        {
                            _hearthPawnsBuffer.Add(node);
                        }
                    }
                }

                int pawnCount = _hearthPawnsBuffer.Count;
                if (pawnCount == 0) continue;

                // 1. Environmental Comfort: Quench frustration and satisfy social drive
                for (int p = 0; p < pawnCount; p++)
                {
                    var agent = _hearthPawnsBuffer[p].Agent;
                    // Double frustration decay while relaxing near the fire (relieve 1.0 extra per 50 ticks)
                    agent.RelieveFrustration(1.0f);

                    // When 2 or more pawns are gathered, replenish social drive (+1.0/sec => ~1.0 per 50 ticks)
                    if (pawnCount >= 2)
                    {
                        agent.Social = SimMath.Min(100f, agent.Social + 1.0f);
                        if (agent != null) agent.Activity.RecordHearthGathering(currentTick);
                    }
                }

                // 2. Accelerated Gossip & Passive Propinquity Bonding between pairs
                for (int i = 0; i < pawnCount; i++)
                {
                    var nodeA = _hearthPawnsBuffer[i];
                    var agentA = nodeA.Agent;
                    if (agentA.Memory == null || agentA.IsExhaustionCollapsed) continue;

                    for (int j = i + 1; j < pawnCount; j++)
                    {
                        var nodeB = _hearthPawnsBuffer[j];
                        var agentB = nodeB.Agent;
                        if (agentB.Memory == null || agentB.IsExhaustionCollapsed) continue;

                        // A. Topical conversation at the hearth: accelerated cooldown 100 ticks (Epic LIFE-2, L4.3, Q2)
                        if (ConversationRules.TryConverse(agentA, agentB, seed, currentTick, cooldownTicks: 100, out var res))
                        {
                            RecordConversationChronicle(agentA.AgentId, agentB.AgentId, nodeA.Position, currentTick, in res);
                            EvaluateConversationBond(agentA, agentB, in res, seed, currentTick, nodeA.Position);
                            SimLog.Social.ZLogDebug($"Hearth talk ({res.Topic}/{res.Outcome}): {SimLog.Agent(agentA.AgentId)} and {SimLog.Agent(agentB.AgentId)}");
                        }

                        // B. Passive Hearth Bonding: Every 100 ticks co-present around hearth (Epic LIFE-2, L6.3: rivals clash, partners share warmth)
                        if (currentTick % 100 == 0)
                        {
                            var affA = agentA.Memory.GetAffinity(agentB.AgentId, currentTick);
                            if (BondStageTable.IsHostile(affA.Stage))
                            {
                                agentA.Frustration = SimMath.Min(100f, agentA.Frustration + 3f);
                                agentB.Frustration = SimMath.Min(100f, agentB.Frustration + 3f);
                                continue;
                            }

                            agentA.Memory.RecordInteraction(agentB.AgentId, deltaWarmth: 2, deltaTrust: 1, deltaFear: -2, deltaRespect: 0, currentTick);
                            agentB.Memory.RecordInteraction(agentA.AgentId, deltaWarmth: 2, deltaTrust: 1, deltaFear: -2, deltaRespect: 0, currentTick);

                            if (BondStageTable.GrantsWithPartnerThought(affA.Stage) || (agentA.Life.HasPartner && agentA.Life.PartnerId == agentB.AgentId))
                            {
                                if (currentTick % 600 == 0 || !Simpiens.Simulation.Life.ThoughtRules.Holds(agentA.Life, Simpiens.Simulation.Life.Thought.WithPartner, currentTick))
                                    agentA.Think(Simpiens.Simulation.Life.Thought.WithPartner, currentTick, agentB.AgentId);
                                if (currentTick % 600 == 0 || !Simpiens.Simulation.Life.ThoughtRules.Holds(agentB.Life, Simpiens.Simulation.Life.Thought.WithPartner, currentTick))
                                    agentB.Think(Simpiens.Simulation.Life.Thought.WithPartner, currentTick, agentA.AgentId);
                            }

                            agentA.Memory.EventLedger?.AddEvent(new Simpiens.Cognition.Memory.MemoryEvent(
                                Simpiens.Cognition.Memory.MemoryEventType.CampfireCompanionship,
                                agentB.AgentId,
                                GridPoint.RoundToInt(nodeA.Position),
                                currentTick));

                            agentB.Memory.EventLedger?.AddEvent(new Simpiens.Cognition.Memory.MemoryEvent(
                                Simpiens.Cognition.Memory.MemoryEventType.CampfireCompanionship,
                                agentA.AgentId,
                                GridPoint.RoundToInt(nodeB.Position),
                                currentTick));

                            if (currentTick % 200 == 0)
                            {
                                _chronicleService?.RecordEvent(new ChronicleEvent(
                                    ChronicleEventType.CampfireCompanionship,
                                    agentA.AgentId,
                                    agentB.AgentId,
                                    GetSectorForPosition(nodeA.Position),
                                    currentTick,
                                    ChronicleIntensity.Trivial));
                            }
                        }
                    }
                }

                // 3. Emergent Group Formation: Check for unaligned clustering every 100 ticks
                if (_groupRegistry != null && pawnCount >= 3 && currentTick % 100 == 0)
                {
                    _hearthAgentsBuffer.Clear();
                    for (int p = 0; p < pawnCount; p++)
                    {
                        var pawn = _hearthPawnsBuffer[p];
                        ISocialAgent ag = pawn.Agent != null ? (ISocialAgent)pawn.Agent : (ISocialAgent)pawn.Agent;
                        if (ag != null && !ag.Memberships.Has(GroupType.Settlement)) // no settlement: unaligned (Epic 10 G4, D1)
                        {
                            _hearthAgentsBuffer.Add(ag);
                        }
                    }

                    if (_hearthAgentsBuffer.Count >= 3)
                    {
                        if (_successionEngine.TryFormEmergentGroup(anchor.Position, _hearthAgentsBuffer, _groupRegistry, currentTick, out byte newGroupId))
                        {
                            _chronicleService?.RecordEvent(new ChronicleEvent(
                                ChronicleEventType.GroupFormed,
                                _hearthAgentsBuffer[0].AgentId,
                                _hearthAgentsBuffer.Count > 1 ? _hearthAgentsBuffer[1].AgentId : default,
                                GetSectorForPosition(anchor.Position),
                                currentTick,
                                ChronicleIntensity.Dramatic));

                            SimLog.Groups.ZLogInformation($"Group {newGroupId} (settlement) formed around hearth at {anchor.Position} with {_hearthAgentsBuffer.Count} members");
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Pairs awake crawlers sharing non-hearth venues (e.g. Tavern Hall tables, Market, Garden) within conversation reach
        /// so evenings at the tavern naturally spark topical conversations (Epic LIFE-2, L4.3, F2). Zero allocations.
        /// </summary>
        public void EvaluateVenueConversations(uint currentTick, MapDefinition map, ulong seed = 0)
        {
            if (_worldRegistry == null || map == null || map.Venues.Count == 0) return;

            var activeNodes = _worldRegistry.ActiveEntities;
            int totalNodes = activeNodes.Count;
            const float tableReachSqr = 3.0f * 3.0f;

            for (int v = 0; v < map.Venues.Count; v++)
            {
                var venue = map.Venues[v];
                if (venue.Seats == null || venue.Seats.Count == 0) continue; // hearth (seatless) is handled by EvaluateHearthProximity

                _hearthPawnsBuffer.Clear();
                float radiusSqr = venue.Radius * venue.Radius;
                for (int n = 0; n < totalNodes; n++)
                {
                    var node = activeNodes[n];
                    if (node.Type != EntityType.Pawn || node.Agent == null) continue;
                    // Only crawlers actually spending leisure at this venue (e.g. seated at a Tavern table, browsing the
                    // stall, strolling the Garden) hold venue talks — never passers-by hauling ore or spawning at tick 0.
                    if (node.Agent.CurrentIntent is not RecreateIntent rec || !rec.Begun || rec.VenueIndex != v) continue;
                    if ((node.Position - venue.Position).SqrMagnitude <= radiusSqr)
                        _hearthPawnsBuffer.Add(node);
                }

                int pawnCount = _hearthPawnsBuffer.Count;
                if (pawnCount < 2) continue;

                for (int i = 0; i < pawnCount; i++)
                {
                    var nodeA = _hearthPawnsBuffer[i];
                    var agentA = nodeA.Agent;
                    for (int j = i + 1; j < pawnCount; j++)
                    {
                        var nodeB = _hearthPawnsBuffer[j];
                        if ((nodeA.Position - nodeB.Position).SqrMagnitude > tableReachSqr) continue;
                        if (ConversationRules.TryConverse(agentA, nodeB.Agent, seed, currentTick, cooldownTicks: 100, out var res))
                        {
                            RecordConversationChronicle(agentA.AgentId, nodeB.Agent.AgentId, nodeA.Position, currentTick, in res);
                            EvaluateConversationBond(agentA, nodeB.Agent, in res, seed, currentTick, nodeA.Position);
                            SimLog.Social.ZLogDebug($"Venue talk ({res.Topic}/{res.Outcome}): {SimLog.Agent(agentA.AgentId)} and {SimLog.Agent(nodeB.Agent.AgentId)}");
                        }
                    }
                }
            }
        }

        private void RecordConversationChronicle(EntityId a, EntityId b, Vec2 position, uint currentTick, in ConversationResult res)
        {
            _chronicleService?.RecordEvent(new ChronicleEvent(
                ChronicleEventType.CampfireGossip,
                a,
                b,
                GetSectorForPosition(position),
                currentTick,
                res.Intensity,
                ConversationTable.PackExtra(res.Topic, res.Outcome)));
        }

        private void EvaluateConversationBond(Simpiens.Cognition.AgentState a, Simpiens.Cognition.AgentState b, in ConversationResult res, ulong seed, uint currentTick, Vec2 position)
        {
            var trigger = res.Outcome == ConversationOutcome.Awkward
                ? BondTrigger.Contention
                : ConversationTable.IsHeartToHeart(res.Topic)
                    ? BondTrigger.HeartToHeart
                    : BondTrigger.Talk;
            bool positive = trigger == BondTrigger.HeartToHeart
                ? res.Outcome != ConversationOutcome.Awkward
                : res.Outcome == ConversationOutcome.Warm;
            BondRules.EvaluatePair(a, b, trigger, positive, seed, currentTick, _chronicleService, GetSectorForPosition(position));
        }

        public void EvaluateLeadershipSuccession(uint currentTick)
        {
            if (_groupRegistry == null || _worldRegistry == null) return;

            for (byte g = 1; g <= Simpiens.Simulation.GroupRegistry.MaxGroups; g++)
            {
                if (!_groupRegistry.TryGetGroup(g, out var groupData)) continue;
                if (groupData.IsEmployer) continue; // nothing succeeds a patron (Epic 10 G4), nor a business's owner at its crew (Epic PLACES plan 3, S.1)

                if (SuccessionEngine.IsLeaderIncapacitatedOrDiscredited(groupData.LeaderId, g, _worldRegistry, _groupRegistry, currentTick))
                {
                    var result = _successionEngine.ResolveSuccession(g, _groupRegistry, _worldRegistry, currentTick);
                    if (result.ChangesLeadership)
                    {
                        var eventType = result.Mode == SuccessionMode.FactionalSchism 
                            ? ChronicleEventType.GroupSchism 
                            : ChronicleEventType.LeadershipAssumed;

                        _chronicleService?.RecordEvent(new ChronicleEvent(
                            eventType,
                            result.NewLeaderId,
                            result.PreviousLeaderId,
                            GetSectorForPosition(groupData.AnchorPosition),
                            currentTick,
                            ChronicleIntensity.Crisis));

                        SimLog.Groups.ZLogInformation($"Group {g} succession via {result.Mode}: {SimLog.Agent(result.PreviousLeaderId)} -> {SimLog.Agent(result.NewLeaderId)}");
                    }
                    else if (result.Succeeded)
                    {
                        // Re-confirming the sitting leader is not news; chronicling it every 50 ticks flooded the buffer
                        SimLog.Groups.ZLogDebug($"Group {g} succession check via {result.Mode} re-confirmed leader {SimLog.Agent(result.NewLeaderId)}");
                    }
                }
            }
        }

        public void Reset()
        {
            _anchors.Clear();
            _hearthPawnsBuffer.Clear();
            _hearthAgentsBuffer.Clear();
            _activeAnchorsBuffer.Clear();
        }

        private int GetSectorForPosition(Vec2 position)
        {
            return _sectors != null ? _sectors.GetSectorAt(position).Id : 0;
        }
    }
}
