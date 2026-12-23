using Simpiens.Cognition.Contracts;
using Simpiens.Diagnostics;
using ZLogger;
using Simpiens.Cognition.Memory;
using Simpiens.Entities;
using Simpiens.Narrative;
using Simpiens.Simulation;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Items;
using Simpiens.Simulation.Spatial;

namespace Simpiens.Cognition.Planning.Handlers
{
    public class HarvestResourceIntentHandler : IntentHandlerBase<HarvestResourceIntent>
    {
        protected override IntentResult Execute(WorldEntity node, HarvestResourceIntent harvest, ActiveIntentState state, IIntentExecutionContext context)
        {
            var agent = node.Agent;
            uint currentTick = context.CurrentTick;
            if (harvest.WayBarred) return IntentResult.PathBlocked; // its way crosses a known lair (K10.6, D70): set aside a while

            // 1. Check if resource is already depleted
            bool isDepleted = !context.TryGetResource(harvest.TargetEntityId, out var resourceData) || resourceData.IsDormant || resourceData.RemainingYield <= 0;
            if (isDepleted && harvest.UnitsHarvested > 0)
            {
                // Multi-unit gather ran the node dry after at least one unit: keep what was gathered
                return IntentResult.Success;
            }
            if (isDepleted)
            {
                // An agent only suffers a contention defeat if:
                // 1. A head-to-head rivalry was already established (state.ContestedCompetitorId != default), OR
                // 2. The agent had already reached the bush and was actively harvesting when it depleted (state.ElapsedTime > 0f)
                if (state.ContestedCompetitorId == default && state.ElapsedTime > 0f && context.WorldRegistry != null)
                {
                    var activeNodes = context.WorldRegistry.ActiveEntities;
                    for (int i = 0; i < activeNodes.Count; i++)
                    {
                        var other = activeNodes[i];
                        if (other.Id != node.Id && other.Type == EntityType.Pawn && Vec2.Distance(other.Position, node.Position) <= 2.5f && !SameParty(agent, other.Agent))
                        {
                            state.ContestedCompetitorId = other.Id;
                            break;
                        }
                    }
                }

                // If resource was depleted while actively contesting:
                if (state.ContestedCompetitorId != default && agent != null)
                {
                    // Symmetrical Rivalry Defeat: Tantrum, frustration, and negative relational hit
                    agent.Frustration = SimMath.Min(100f, agent.Frustration + 25f);
                    agent.Think(Simpiens.Simulation.Life.Thought.BeatenToIt, currentTick); // a node lost to a rival (Epic LIFE-1, L1.2)
                    agent.VisualState = AgentVisualState.Panicking;
                    agent.TriggerTantrumVisual();
                    // The chronicle entry the crawler's view used to add (Epic CORE C5 moved the agent off the view)
                    context.ChronicleService?.RecordEvent(new ChronicleEvent(ChronicleEventType.TantrumStarted, agent.AgentId, default, 0, currentTick, ChronicleIntensity.Dramatic));
                    agent.Memory?.BlacklistEntity(harvest.TargetEntityId, currentTick + 150);

                    agent.Memory?.EventLedger?.AddEvent(new MemoryEvent(
                        MemoryEventType.ContentionFaced,
                        state.ContestedCompetitorId,
                        GridPoint.RoundToInt(node.Position),
                        currentTick));

                    agent.Memory?.RecordInteraction(state.ContestedCompetitorId, deltaWarmth: -15, deltaTrust: -10, deltaFear: 5, deltaRespect: -10, currentTick);
                    var competitor = context.WorldRegistry?.GetEntity(state.ContestedCompetitorId)?.Agent;
                    if (competitor != null)
                        Simpiens.Simulation.Social.BondRules.EvaluatePair(agent, competitor, Simpiens.Simulation.Social.BondTrigger.Contention, positiveOutcome: false,
                            context.Seed, currentTick, context.ChronicleService, context.GetSectorForPosition(node.Position));

                    SimLog.Social.ZLogInformation($"Contention defeat: {SimLog.Agent(node.Id)} lost {SimLog.Agent(harvest.TargetEntityId)} to {SimLog.Agent(state.ContestedCompetitorId)}; +25 frustration, tantrum");
                }
                return IntentResult.TargetMissing;
            }

            var targetResourceNode = context.WorldRegistry?.GetEntity(harvest.TargetEntityId);
            bool withinHarvestReach = state.ElapsedTime > 0f || harvest.UnitsHarvested > 0;
            if (!withinHarvestReach && targetResourceNode != null)
            {
                float distToResource = Vec2.Distance(node.Position, targetResourceNode.Position);
                if (distToResource <= 0.8f)
                {
                    withinHarvestReach = true;
                }
            }

            var reachResult = withinHarvestReach ? IntentResult.Success : context.ExecutePathMovement(node, harvest.Path, state);
            if (reachResult == IntentResult.Success)
            {
                // Ensure the agent is genuinely within physical harvest proximity of the target resource
                if (targetResourceNode != null && Vec2.Distance(node.Position, targetResourceNode.Position) > 1.2f)
                {
                    if (SimLog.Traces(SimLog.Navigation, Microsoft.Extensions.Logging.LogLevel.Debug, node.Id))
                    {
                        SimLog.Navigation.ZLogDebug($"{SimLog.Agent(node.Id)} path ended {Vec2.Distance(node.Position, targetResourceNode.Position):F2}m from {SimLog.Agent(harvest.TargetEntityId)} (needs <= 1.2m); harvest PathBlocked");
                    }
                    return IntentResult.PathBlocked;
                }

                // Social Yielding Protocol: Check if any other pawn is also targeting/harvesting this node
                WorldEntity competitorNode = null;
                if (context.WorldRegistry != null && context.ActiveIntents != null)
                {
                    foreach (var kvp in context.ActiveIntents)
                    {
                        if (kvp.Key != node.Id && kvp.Value.Intent is HarvestResourceIntent otherHarvest)
                        {
                            if (otherHarvest.TargetEntityId == harvest.TargetEntityId)
                            {
                                // Lowest id wins ties so the outcome never depends on Dictionary order
                                var otherNode = context.WorldRegistry.GetEntity(kvp.Key);
                                if (otherNode != null && Vec2.Distance(otherNode.Position, node.Position) <= 2.5f && !SameParty(agent, otherNode.Agent) &&
                                    (competitorNode == null || otherNode.Id.CompareTo(competitorNode.Id) < 0))
                                {
                                    competitorNode = otherNode;
                                }
                            }
                        }
                    }
                }

                if (competitorNode != null)
                {
                    float subA = agent != null && agent.Memory != null ? agent.Memory.CalculateSubmissionScore(competitorNode.Id, currentTick) : 0f;
                    float subB = competitorNode.Agent != null && competitorNode.Agent.Memory != null ? competitorNode.Agent.Memory.CalculateSubmissionScore(node.Id, currentTick) : 0f;

                    // Asymmetrical Dominance: If this pawn submits to competitor
                    if (subA >= 30f && (subA - subB) >= 15f)
                    {
                        // This pawn yields to dominant competitor
                        agent?.TriggerYieldVisual(currentTick);

                        // Step back 0.5 units away from competitor
                        Vec2 awayDir = ((Vec2)node.Position - (Vec2)competitorNode.Position).Normalized;
                        if (awayDir == Vec2.Zero) awayDir = Vec2.Down;
                        context.TryDisplacePawn(node, (Vec2)node.Position + awayDir * 0.5f);

                        // Blacklist node for 150 ticks
                        agent?.Memory?.BlacklistEntity(harvest.TargetEntityId, currentTick + 150);

                        // Log memory events
                        agent?.Memory?.EventLedger?.AddEvent(new MemoryEvent(
                            MemoryEventType.ResourceYielded,
                            competitorNode.Id,
                            GridPoint.RoundToInt(node.Position),
                            currentTick));
                        competitorNode.Agent?.Memory?.EventLedger?.AddEvent(new MemoryEvent(
                            MemoryEventType.ResourceClaimed,
                            node.Id,
                            GridPoint.RoundToInt(competitorNode.Position),
                            currentTick));

                        context.ChronicleService?.RecordEvent(new ChronicleEvent(
                            ChronicleEventType.ResourceYielded,
                            node.Id,
                            competitorNode.Id,
                            context.GetSectorForPosition(node.Position),
                            currentTick,
                            ChronicleIntensity.Notable));

                        SimLog.Social.ZLogInformation($"Social yielding: {SimLog.Agent(node.Id)} yielded {SimLog.Agent(harvest.TargetEntityId)} to dominant {SimLog.Agent(competitorNode.Id)} (submission {subA:F0} vs {subB:F0}); stepped back 0.5m");

                        return IntentResult.PathBlocked;
                    }

                    // Otherwise, Symmetrical Rivalry: mark contested competitor on both pawns
                    state.ContestedCompetitorId = competitorNode.Id;
                    if (context.ActiveIntents != null && context.ActiveIntents.TryGetValue(competitorNode.Id, out var compState))
                    {
                        compState.ContestedCompetitorId = node.Id;
                    }
                }

                if (agent != null) agent.VisualState = AgentVisualState.Harvesting;

                state.ElapsedTime += context.FixedTickDeltaTime;
                float gatherDuration = harvest.GatherDuration >= 0f ? harvest.GatherDuration : context.Economy.Day.Actions.HarvestSeconds(resourceData.YieldItem);
                gatherDuration /= MiningSpeed(agent, resourceData.YieldItem); // a pickaxe speeds mining (D36), and skill any harvest (K9.3b)
                if (state.ElapsedTime < gatherDuration)
                {
                    return IntentResult.InProgress;
                }

                // Typed yield: salvage goes into the inventory (single writer: main thread). A full inventory
                // fails the harvest without consuming yield. Food keeps its hunger-relief path in the consequence service.
                ItemType yieldItem = resourceData.YieldItem;
                if (yieldItem.IsSalvage())
                {
                    var inventory = agent != null ? agent.Inventory : null;
                    if (inventory == null || !inventory.TryAddItem(new ItemInstance(yieldItem, 1, (context.Economy ?? EconomyTuning.Default).BaseValue(yieldItem)), out _))
                    {
                        SimLog.Economy.ZLogDebug($"{SimLog.Agent(node.Id)} cannot store {yieldItem} from {SimLog.Agent(harvest.TargetEntityId)}: inventory full ({harvest.UnitsHarvested} units kept)");
                        return harvest.UnitsHarvested > 0 ? IntentResult.Success : IntentResult.Failed;
                    }
                }

                // State Mutation: Harvesting completed
                resourceData.RemainingYield--;
                harvest.YieldedItem = yieldItem == ItemType.None ? ItemType.Ration : yieldItem;
                harvest.UnitsHarvested++;
                context.RecordHarvest(harvest.YieldedItem);
                var harvester = node.Agent;
                if (harvester != null && yieldItem.IsSalvage()) harvester.Activity.RecordSalvageHarvest(context.CurrentTick);
                // A unit mined or foraged is practice (Epic 10 Part 3, K9.2)
                if (harvester != null) context.Practise(harvester, Simpiens.Simulation.Skills.SkillWork.Harvest(yieldItem), Simpiens.Simulation.Skills.SkillRules.UnitExperience,
                    Simpiens.Simulation.Skills.PracticeSource.WorkAt(ItemCatalog.Get(yieldItem)?.HarvestChallenge ?? Simpiens.Simulation.Skills.SkillRules.MaxLevel)); // by the item's challenge (Epic 11, S1.3)
                if (harvester != null && ItemCatalog.Is(yieldItem, ItemCategory.Mineral)) WearTool(harvester, node, context);
                if (SimLog.Traces(SimLog.Economy, Microsoft.Extensions.Logging.LogLevel.Debug, node.Id))
                {
                    SimLog.Economy.ZLogDebug($"{SimLog.Agent(node.Id)} harvested {harvest.YieldedItem} from {SimLog.Agent(harvest.TargetEntityId)} (unit {harvest.UnitsHarvested}/{harvest.TargetUnits}, {resourceData.RemainingYield} left)");
                }

                // If this was a contested victory, log ContentionFaced and dyadic hit
                if (state.ContestedCompetitorId != default)
                {
                    agent?.Memory?.EventLedger?.AddEvent(new MemoryEvent(
                        MemoryEventType.ContentionFaced,
                        state.ContestedCompetitorId,
                        GridPoint.RoundToInt(node.Position),
                        currentTick));
                    agent?.Memory?.RecordInteraction(state.ContestedCompetitorId, deltaWarmth: -15, deltaTrust: -10, deltaFear: 0, deltaRespect: -10, currentTick);

                    context.ChronicleService?.RecordEvent(new ChronicleEvent(
                        ChronicleEventType.ResourceClaimed,
                        node.Id,
                        state.ContestedCompetitorId,
                        context.GetSectorForPosition(node.Position),
                        currentTick,
                        ChronicleIntensity.Notable));

                    SimLog.Social.ZLogInformation($"Contention victory: {SimLog.Agent(node.Id)} won {SimLog.Agent(harvest.TargetEntityId)} against {SimLog.Agent(state.ContestedCompetitorId)}");

                    // Rivalry resolved; further units of a multi-unit gather are uncontested
                    state.ContestedCompetitorId = default;
                }

                // Depletion: the simulation decides dormancy (regrowable) vs. permanent removal and owns the view
                if (resourceData.RemainingYield <= 0)
                {
                    context.DepleteResource(harvest.TargetEntityId);
                    return IntentResult.Success;
                }

                // Multi-unit gather: keep harvesting in place until the requested units are collected
                if (harvest.UnitsHarvested < harvest.TargetUnits)
                {
                    state.ElapsedTime = 0f;
                    return IntentResult.InProgress;
                }
                return IntentResult.Success;
            }
            else if (reachResult == IntentResult.InProgress)
            {
                if (agent != null) agent.VisualState = AgentVisualState.Walking;
            }
            return reachResult;
        }

        /// <summary>
        /// The guild's party works a node side by side, without rivalry (Epic 10 G5): one expedition at a time, so two crawlers
        /// both with it are in the same party. Epic 8's other parties keep their rivalries.
        /// </summary>
        private static bool SameParty(Simpiens.Cognition.AgentState a, Simpiens.Cognition.AgentState b) =>
            a != null && b != null && a.Expedition.IsActive && b.Expedition.IsActive;
            /// <summary>How much faster <paramref name="harvester"/> mines <paramref name="item"/> with what it wears (<see cref="CrawlerStats.MiningSpeed"/>).</summary>
        public static float MiningSpeed(Simpiens.Cognition.AgentState harvester, ItemType item) =>
            harvester == null ? 1f : (float)(CrawlerStats.MiningSpeed(harvester.Inventory, item) * SkillSpeed(harvester.Skills, harvester.Inventory, harvester.Traits, item)); // nobody: the usual pace

        /// <summary>
        /// How much faster a crawler with <paramref name="skills"/>, wearing <paramref name="worn"/>, harvests <paramref name="item"/>
        /// (Epic 10 Part 3, K9.3b): its effective level at the harvest (K9.8a), centred on a Novice 2, times its techniques' pace
        /// at that harvest (Epic 11, S4.4, D14).
        /// </summary>
        public static float SkillSpeed(in Simpiens.Simulation.Skills.SkillSet skills, Simpiens.Cognition.Inventory.IAgentInventory worn, in Simpiens.Simulation.Skills.CrawlerTraits traits, ItemType item)
        {
            var work = Simpiens.Simulation.Skills.SkillWork.Harvest(item);
            float factor = Simpiens.Simulation.Skills.SkillRules.HarvestFactor(Simpiens.Simulation.Skills.CrawlerSkills.Level(skills, worn, work));
            int pace = Simpiens.Simulation.Skills.CrawlerTechniques.Get(traits, skills, work, Simpiens.Simulation.Skills.TechniqueStat.Pace);
            return pace == 0 ? factor : (float)(factor * Simpiens.Simulation.Skills.CrawlerTechniques.Factor(pace));
        }

        /// <summary>
        /// A mineral unit mined wears every piece worn that wears by the unit (D37; by its rule, whichever slot it is in, Epic
        /// 10 Part 3, K1.3): a pickaxe. A piece worn to its end breaks and is gone, told in the chronicle.
        /// </summary>
        private static void WearTool(Simpiens.Cognition.AgentState harvester, WorldEntity node, IIntentExecutionContext context)
        {
            var inventory = harvester.Inventory;
            if (inventory == null) return;
            System.Span<ItemType> broke = stackalloc ItemType[EquipmentSlots.Capacity];
            if (inventory.WearBy(WearRule.PerHarvest, broke, out int brokeCount) > 0) harvester.Activity.ToolMinedUnits++;
            for (int b = 0; b < brokeCount && b < broke.Length; b++)
            {
                harvester.Activity.ToolsWornOut++;
                SimLog.Economy.ZLogInformation($"{SimLog.Agent(harvester.AgentId)}'s {ItemCatalog.NameOf(broke[b])} broke at {node.Position}");
                context.ChronicleService?.RecordEvent(new ChronicleEvent(ChronicleEventType.ToolWornOut, harvester.AgentId, default,
                    context.GetSectorForPosition(node.Position), (uint)context.CurrentTick, ChronicleIntensity.Notable, (byte)broke[b]));
            }
        }
    }
}
