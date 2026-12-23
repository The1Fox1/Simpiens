using System;
using System.Collections.Generic;
using Simpiens.Cognition;
using Simpiens.Cognition.Contracts;
using Simpiens.Cognition.Planning;
using Simpiens.Cognition.Planning.Actions;
using Simpiens.Cognition.Planning.Goals;
using Simpiens.Cognition.Planning.Handlers;
using Simpiens.Cognition.Social;
using Simpiens.Core.Session.Layouts;
using Simpiens.Entities;
using Simpiens.Narrative;
using Simpiens.Simulation;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Items;
using Simpiens.Simulation.Life;
using Simpiens.Simulation.Spatial;
using Simpiens.Simulation.World;

namespace Simpiens.Testing.Life
{
    /// <summary>
    /// Validates Epic LIFE-2 L5.3–L5.5: safety-floor personal shopping, taste-aware gift buying &amp; delivery,
    /// keepsake recording, self-treats, conserved 2g tavern dice wagers, and zero steady-state allocations.
    /// </summary>
    public sealed class GiftingValidator
    {
        public void RunAllValidationTests()
        {
            TestLog.Log("[GiftingValidator] Beginning gifting & dice wager validation...");

            ValidateSafetyFloorAndKnownTasteSelection();
            ValidateGiftDeliveryReactionsAndKeepsakes();
            ValidateSelfTreat();
            ValidateDiceWagerConservationAndDeterminism();
            ValidateZeroAllocTargeting();

            TestLog.Log("<color=green>[GiftingValidator] ALL 5 TESTS PASSED SUCCESSFULLY!</color>");
        }

        private void ValidateSafetyFloorAndKnownTasteSelection()
        {
            var economy = EconomyTuning.Default;
            var stallId = new EntityId(10u, 0, 0, 1u);
            var stall = new TradeStallData(stallId, Vec2.Zero, 250, 3f)
                .WithGood(new StallGood(ItemType.Ration, StallRole.Sells, 15, 20))
                .WithGood(new StallGood(ItemType.SpicedCake, StallRole.Sells, 10, 2))
                .WithGood(new StallGood(ItemType.CarvedCharm, StallRole.Sells, 16, 2))
                .WithGood(new StallGood(ItemType.WovenScarf, StallRole.Sells, 12, 2));

            // Safety floor = max(RationPrice 15, RationReferencePrice 20) * 3 = 60g (holds at 60g even if a generous stall sells rations at 5g).
            Assert(GiftTargeting.SafetyFloor(stall, economy) == 60, $"Safety floor expected 60, got {GiftTargeting.SafetyFloor(stall, economy)}.");
            var generousStall = stall.WithGood(new StallGood(ItemType.Ration, StallRole.Sells, 5, 20));
            Assert(GiftTargeting.SafetyFloor(generousStall, economy) == 60, "Generous ration discount never drops SafetyFloor below RationReferencePrice * 3.");

            var giverId = new EntityId(1u, 0, 0, 1u);
            var peerId = new EntityId(2u, 0, 0, 2u);
            var giver = new AgentState(giverId);
            var peer = new AgentState(peerId);
            var peerLife = peer.Life;
            peerLife.SetTastes(TasteTag.Crafted, TasteTag.Sweet);
            peer.Life = peerLife;

            var snapshot = BuildSnapshot(economy, stall,
                new EntitySnapshot(giverId, new Vec2(1f, 1f), Vec2.Zero, 0.5f, EntityType.Pawn),
                new EntitySnapshot(peerId, new Vec2(3f, 1f), Vec2.Zero, 0.5f, EntityType.Pawn, false, 0f, ItemType.None, (byte)TasteTag.Crafted));

            // Giver knows peer's taste (Crafted) and has warmth 40 (daytime tick 1500 = ~09:34, awake)
            const uint daytimeTick = 1500u;
            var aff = new AffinityRecord(40, 25, 0, 10, 3, 100, BondStage.None, KnownFact.Taste, 0);
            giver.Memory.SetAffinity(peerId, aff);
            giver.Want(Want.GiftForAFriend, daytimeTick, friend: peerId);

            // Below safety floor (65g < 60 + 10 = 70g for SpicedCake and < 60 + 16 = 76g for CarvedCharm)
            giver.Inventory.Gold = 65;
            var ctxPoor = MakeContext(giver, new Vec2(1f, 1f), snapshot, daytimeTick);
            Assert(!GiftTargeting.TryChoosePurchase(ctxPoor, out _, out _, out _, out _, out _, out _), "Below safety floor: refuses to buy any personal good.");

            // Above safety floor (85g): picks CarvedCharm matching peer's KNOWN Crafted taste!
            giver.Inventory.Gold = 85;
            var ctxRich = MakeContext(giver, new Vec2(1f, 1f), snapshot, daytimeTick);
            Assert(GiftTargeting.TryChoosePurchase(ctxRich, out _, out var chosen, out _, out bool forPeer, out bool exact, out bool fromWant),
                "Above safety floor: selects gift.");
            Assert(forPeer && exact && fromWant && chosen == ItemType.CarvedCharm,
                $"Expected exact Crafted match CarvedCharm, got {chosen} (forPeer={forPeer}, exact={exact}, fromWant={fromWant}).");

            var goal = new GiveGiftGoal();
            Assert(goal.IsValid(ctxRich) && goal.BasePriority(ctxRich) >= 34f, "GiveGiftGoal valid with strong priority.");
            Assert(new BuyGiftAction().IsValid(ctxRich), "BuyGiftAction valid.");
            Assert(new GiveGiftAction().IsValid(ctxRich), "GiveGiftAction valid when planning ahead from empty hands.");

            // End-to-end GOAP planner verification: plans BuyGift -> GiveGift from empty hands!
            var graph = Simpiens.Cognition.Planning.Domain.OutpostGoapDomain.BuildActionGraph(null);
            var planner = new GoapPlanner();
            var worldState = WorldStateBuilder.BuildWorldState(in ctxRich, giver.Inventory);
            var outPlan = new GoapPlan();
            bool planned = planner.Plan(in worldState, goal, graph, ctxRich, outPlan);
            Assert(planned && outPlan.Actions.Count >= 2, $"Expected multi-step GOAP plan (BuyGift -> GiveGift), got planned={planned}, steps={outPlan.Actions.Count}.");
            Assert(outPlan.Actions[outPlan.Actions.Count - 1] is GiveGiftAction && outPlan.Actions[outPlan.Actions.Count - 2] is BuyGiftAction,
                "Plan ends with BuyGiftAction -> GiveGiftAction.");
            TestLog.Log("[PASS] Test 1: Safety floor blocks poor shopping; known taste selects matching personal good; GOAP plans BuyGift -> GiveGift.");
        }

        private void ValidateGiftDeliveryReactionsAndKeepsakes()
        {
            var (sim, registry) = CreateOutpost(424242UL);
            var giverId = new EntityId(11u, 0, 0, 1u);
            var recId = new EntityId(12u, 0, 0, 2u);
            var giver = new AgentState(giverId);
            var recipient = new AgentState(recId);
            var recLife = recipient.Life;
            recLife.SetTastes(TasteTag.Crafted, TasteTag.Sweet);
            recipient.Life = recLife;

            var giverNode = new WorldEntity(giverId, EntityType.Pawn, new Vec2(1f, 1f), 0.5f, 3f, giver);
            var recNode = new WorldEntity(recId, EntityType.Pawn, new Vec2(2f, 1f), 0.5f, 3f, recipient);
            registry.Register(giverNode);
            registry.Register(recNode);
            sim.ChronicleService.Clear();

            var handler = new GiveGiftIntentHandler();

            // 1. Loved gift (CarvedCharm matches Crafted)
            giver.Inventory.TryAddItem(new ItemInstance(ItemType.CarvedCharm, 1, 16), out _);
            giver.Want(Want.GiftForAFriend, 100u, friend: recId);
            var state = new ActiveIntentState { Intent = new GiveGiftIntent(giverId, recId, ItemType.CarvedCharm, null) };
            var res = handler.Execute(giverNode, state, sim);
            Assert(res == IntentResult.Success, $"Loved gift delivery failed: {res}.");
            Assert(giver.Inventory.GetItemCount(ItemType.CarvedCharm) == 0, "Gift removed from giver's pack.");
            Assert(recipient.Life.KeepsakeCount == 1 && recipient.Life.KeepsakeAt(0).ItemType == ItemType.CarvedCharm && recipient.Life.KeepsakeAt(0).IsLoved,
                "Loved gift stored in recipient's keepsake slot.");
            Assert(ThoughtRules.Holds(recipient.Life, Thought.LovedGift, sim.CurrentTick), "Recipient holds LovedGift thought.");
            Assert(ThoughtRules.Holds(giver.Life, Thought.GaveAGift, sim.CurrentTick), "Giver holds GaveAGift thought.");
            Assert(!WantRules.Holds(giver.Life, Want.GiftForAFriend, sim.CurrentTick), "GiftForAFriend want fulfilled.");
            Assert(recipient.Memory.GetAffinity(giverId, sim.CurrentTick).Warmth == 12, "Loved gift grants +12 warmth.");
            Assert(giver.Memory.GetAffinity(recId, sim.CurrentTick).HasKnownFact(KnownFact.Gifted | KnownFact.Taste), "Giver stamps Gifted and Taste.");

            var events = new List<ChronicleEvent>(4);
            sim.ChronicleService.GetActorEvents(giverId, events, 4);
            Assert(events.Count == 1 && events[0].EventType == ChronicleEventType.GiftGiven && events[0].Intensity == ChronicleIntensity.Dramatic,
                "Loved gift recorded as Dramatic GiftGiven chronicle event.");
            string prose = new TemplateNarrativeFormatter().FormatEvent(events[0]);
            Assert(prose.Contains("carved charm") && prose.Contains("keepsake"), $"Unexpected loved gift prose: {prose}");

            // 2. Awkward gift (SpicedCake matches Dislike = Sweet)
            giver.Inventory.TryAddItem(new ItemInstance(ItemType.SpicedCake, 1, 10), out _);
            state = new ActiveIntentState { Intent = new GiveGiftIntent(giverId, recId, ItemType.SpicedCake, null) };
            res = handler.Execute(giverNode, state, sim);
            Assert(res == IntentResult.Success, "Awkward gift delivered.");
            Assert(recipient.Life.KeepsakeCount == 1, "Awkward gift is NOT stored as a keepsake.");
            Assert(ThoughtRules.Holds(recipient.Life, Thought.AwkwardGift, sim.CurrentTick), "Recipient holds AwkwardGift.");
            Assert(recipient.Memory.GetAffinity(giverId, sim.CurrentTick).Warmth == 10, "Awkward gift lowers warmth by 2 (12 -> 10).");

            // 3. Thoughtful gift (WovenScarf is neutral Warm)
            giver.Inventory.TryAddItem(new ItemInstance(ItemType.WovenScarf, 1, 12), out _);
            state = new ActiveIntentState { Intent = new GiveGiftIntent(giverId, recId, ItemType.WovenScarf, null) };
            res = handler.Execute(giverNode, state, sim);
            Assert(res == IntentResult.Success, "Thoughtful gift delivered.");
            Assert(recipient.Life.KeepsakeCount == 1, "Non-partner thoughtful gift is NOT stored as keepsake.");
            Assert(ThoughtRules.Holds(recipient.Life, Thought.ThoughtfulGift, sim.CurrentTick), "Recipient holds ThoughtfulGift.");
            TestLog.Log("[PASS] Test 2: Loved, Thoughtful and Awkward gifts update keepsakes, affinity, thoughts and chronicle.");
        }

        private void ValidateSelfTreat()
        {
            var (sim, registry) = CreateOutpost(424242UL);
            var id = new EntityId(21u, 0, 0, 1u);
            var agent = new AgentState(id);
            agent.Inventory.TryAddItem(new ItemInstance(ItemType.SpicedCake, 1, 10), out _);
            agent.Want(Want.TreatMyself, 50u);
            var node = new WorldEntity(id, EntityType.Pawn, Vec2.Zero, 0.5f, 3f, agent);
            registry.Register(node);

            var handler = new GiveGiftIntentHandler();
            var state = new ActiveIntentState { Intent = new GiveGiftIntent(id, default, ItemType.SpicedCake, null) };
            var res = handler.Execute(node, state, sim);
            Assert(res == IntentResult.Success, "Self-treat succeeds.");
            Assert(agent.Inventory.GetItemCount(ItemType.SpicedCake) == 0, "Personal good consumed.");
            Assert(ThoughtRules.Holds(agent.Life, Thought.TreatedMyself, sim.CurrentTick), "TreatedMyself thought applied.");
            Assert(!WantRules.Holds(agent.Life, Want.TreatMyself, sim.CurrentTick), "TreatMyself want cleared.");
            TestLog.Log("[PASS] Test 3: Self-treat consumes personal good, applies TreatedMyself thought, and clears want.");
        }

        private void ValidateDiceWagerConservationAndDeterminism()
        {
            var (goldA1, goldB1, wonA1, wonB1) = RunDiceWager(424242UL, startA: 25, startB: 25);
            var (goldA2, goldB2, wonA2, wonB2) = RunDiceWager(424242UL, startA: 25, startB: 25);

            Assert(goldA1 + goldB1 == 50, $"Gold conserved: {goldA1} + {goldB1} != 50.");
            Assert(Math.Abs(goldA1 - 25) == 2 && Math.Abs(goldB1 - 25) == 2, $"Expected ±2g wager transfer, got ({goldA1}, {goldB1}).");
            Assert(goldA1 == goldA2 && goldB1 == goldB2 && wonA1 == wonA2 && wonB1 == wonB2, "Dice wager outcome is deterministic.");
            Assert(wonA1 ^ wonB1, "Exactly one player gets WonAtDice thought.");

            // Poor player (< 10g) stakes nothing
            var (poorA, poorB, pwA, pwB) = RunDiceWager(424242UL, startA: 6, startB: 25);
            Assert(poorA == 6 && poorB == 25 && !pwA && !pwB, "Player under 10g does not wager.");
            TestLog.Log("[PASS] Test 4: Tavern 2g dice wager conserves gold, is deterministic, and gates on >= 10g purses.");
        }

        private static (int goldA, int goldB, bool wonA, bool wonB) RunDiceWager(ulong seed, int startA, int startB)
        {
            var (sim, registry) = CreateOutpost(seed);
            var map = Floor1Layout.Definition;

            int diceVenue = -1;
            for (int v = 0; v < map.Venues.Count; v++)
                if (map.Venues[v].Offers(Activity.Dice)) { diceVenue = v; break; }
            Assert(diceVenue >= 0 && map.Venues[diceVenue].Seats.Count >= 2, "Floor1 has a Dice venue with 2+ seats.");

            var idA = new EntityId(31u, 0, 0, 1u);
            var idB = new EntityId(32u, 0, 0, 2u);
            var a = new AgentState(idA);
            var b = new AgentState(idB);
            a.Inventory.Gold = startA;
            b.Inventory.Gold = startB;
            sim.EconomyLedger.RecordFaucet((uint)(startA + startB), "TestSeed");

            var seat0 = map.Venues[diceVenue].Seats[0];
            var seat1 = map.Venues[diceVenue].Seats[1];
            var nodeA = new WorldEntity(idA, EntityType.Pawn, seat0, 0.5f, 3f, a);
            var nodeB = new WorldEntity(idB, EntityType.Pawn, seat1, 0.5f, 3f, b);
            registry.Register(nodeA);
            registry.Register(nodeB);

            var recA = new RecreateIntent(idA, diceVenue, Activity.Dice, 0, null) { Begun = true };
            var recB = new RecreateIntent(idB, diceVenue, Activity.Dice, 1, null) { Begun = true };
            var stateA = new ActiveIntentState { Intent = recA, ElapsedTime = 9999f };
            var stateB = new ActiveIntentState { Intent = recB, ElapsedTime = 1f };

            sim.ActiveIntents[idA] = stateA;
            sim.ActiveIntents[idB] = stateB;

            var handler = new RecreateIntentHandler();
            var res = handler.Execute(nodeA, stateA, sim);
            Assert(res == IntentResult.Success, $"Dice spell completion failed: {res}.");

            uint totalAgents = (uint)(a.Inventory.Gold + b.Inventory.Gold);
            Assert(sim.EconomyLedger.ValidateConservation(0, totalAgents, 0, out int disc) && disc == 0, $"Ledger conservation violated by {disc}g.");

            return (a.Inventory.Gold, b.Inventory.Gold,
                ThoughtRules.Holds(a.Life, Thought.WonAtDice, sim.CurrentTick),
                ThoughtRules.Holds(b.Life, Thought.WonAtDice, sim.CurrentTick));
        }

        private void ValidateZeroAllocTargeting()
        {
            var economy = EconomyTuning.Default;
            var stall = new TradeStallData(new EntityId(10u, 0, 0, 1u), Vec2.Zero, 250, 3f)
                .WithGood(new StallGood(ItemType.Ration, StallRole.Sells, 15, 20))
                .WithGood(new StallGood(ItemType.CarvedCharm, StallRole.Sells, 16, 2));

            var giverId = new EntityId(1u, 0, 0, 1u);
            var peerId = new EntityId(2u, 0, 0, 2u);
            var giver = new AgentState(giverId);
            giver.Inventory.Gold = 90;
            giver.Memory.SetAffinity(peerId, new AffinityRecord(45, 25, 0, 10, 2, 100, BondStage.None, KnownFact.Taste, 0));
            giver.Want(Want.GiftForAFriend, 100u, friend: peerId);

            var snapshot = BuildSnapshot(economy, stall,
                new EntitySnapshot(giverId, new Vec2(1f, 1f), Vec2.Zero, 0.5f, EntityType.Pawn),
                new EntitySnapshot(peerId, new Vec2(3f, 1f), Vec2.Zero, 0.5f, EntityType.Pawn, false, 0f, ItemType.None, (byte)TasteTag.Crafted));

            var ctx = MakeContext(giver, new Vec2(1f, 1f), snapshot, 150u);
            GiftTargeting.EvaluateGoal(ctx, out _);

            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1000; i++)
            {
                GiftTargeting.EvaluateGoal(ctx, out _);
                GiftTargeting.TryChoosePurchase(ctx, out _, out _, out _, out _, out _, out _);
            }
            long alloc = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert(alloc == 0, $"Expected 0 allocated bytes in GiftTargeting, saw {alloc}.");
            TestLog.Log("[PASS] Test 5: GiftTargeting allocates 0 bytes over 1,000 evaluations.");
        }

        private static (SimulationManager, WorldRegistry) CreateOutpost(ulong seed)
        {
            var registry = new WorldRegistry();
            var sectors = new SectorRegistry();
            sectors.Load(Floor1Layout.Definition);
            var sim = new SimulationManager(registry, null, chronicleService: new NarrativeChronicleService(), sectors: sectors, economyLedger: new EconomyLedger()) { Seed = seed };
            sim.SetEconomy(EconomyTuning.Default);
            return (sim, registry);
        }

        private static SharedWorldSnapshot BuildSnapshot(EconomyTuning economy, TradeStallData stall, params EntitySnapshot[] entities)
        {
            var snapshot = new SharedWorldSnapshot(32, 32, 4f, 16, _ => { });
            snapshot.SetEconomy(economy);
            snapshot.SetStalls(new[] { stall });
            for (int i = 0; i < entities.Length; i++)
            {
                var e = entities[i];
                int cx = Math.Clamp((int)MathF.Floor(e.Position.X / 4f) + 16, 0, 31);
                int cy = Math.Clamp((int)MathF.Floor(e.Position.Y / 4f) + 16, 0, 31);
                snapshot.AddEntity(cx, cy, e);
            }
            return snapshot;
        }

        private static AgentContext MakeContext(AgentState agent, Vec2 pos, SharedWorldSnapshot snapshot, uint tick) =>
            new AgentContext(agent.AgentId, pos, agent.Needs, agent.Frustration, snapshot, agent.Memory, tick,
                inventory: agent.Inventory, personality: agent.Personality, life: agent.Life);

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new Exception($"[GiftingValidator ASSERTION FAILED] {message}");
        }
    }
}
