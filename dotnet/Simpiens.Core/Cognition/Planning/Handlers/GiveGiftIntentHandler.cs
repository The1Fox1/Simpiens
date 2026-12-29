using Simpiens.Cognition.Contracts;
using Simpiens.Cognition.Social;
using Simpiens.Diagnostics;
using Simpiens.Entities;
using Simpiens.Narrative;
using Simpiens.Simulation;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Items;
using Simpiens.Simulation.Life;
using Simpiens.Simulation.Spatial;
using ZLogger;

namespace Simpiens.Cognition.Planning.Handlers
{
    /// <summary>
    /// Executes a <see cref="GiveGiftIntent"/> (Epic LIFE-2, L5.4): walks to the recipient peer, transfers the carried
    /// personal good, grades reaction against the recipient's taste, updates affinity &amp; <see cref="KnownFact.Gifted"/>,
    /// stores loved/partner gifts in <see cref="CrawlerLife"/> keepsakes, applies thoughts, and records a chronicle beat.
    /// When <see cref="GiveGiftIntent.RecipientId"/> is empty, enjoys the personal good as a self-treat. Main thread.
    /// </summary>
    public class GiveGiftIntentHandler : IntentHandlerBase<GiveGiftIntent>
    {
        public const float GiftReach = 2.4f;

        protected override IntentResult Execute(WorldEntity node, GiveGiftIntent gift, ActiveIntentState state, IIntentExecutionContext context)
        {
            var giver = node.Agent;
            if (giver?.Inventory == null || gift.Item == ItemType.None) return IntentResult.TargetMissing;
            if (giver.Inventory.GetItemCount(gift.Item) <= 0) return IntentResult.TargetMissing;

            uint tick = context.CurrentTick;

            // Self-treat: enjoy personal good at the stall / wherever standing
            if (gift.RecipientId.IsEmpty)
            {
                if (!giver.Inventory.TryRemoveItem(gift.Item, 1)) return IntentResult.TargetMissing;
                giver.FulfilGoodWant(default, tick);
                giver.Think(Thought.TreatedMyself, tick);
                giver.Entertain(12f);
                giver.RelieveFrustration(10f);
                giver.VisualState = AgentVisualState.Idle;
                context.ChronicleService?.RecordEvent(new ChronicleEvent(
                    ChronicleEventType.GiftGiven,
                    node.Id,
                    default,
                    context.GetSectorForPosition(node.Position),
                    tick,
                    ChronicleIntensity.Trivial,
                    GiftTargeting.PackGiftExtra(gift.Item, GiftReaction.Loved)));
                SimLog.Social.ZLogInformation($"{SimLog.Agent(node.Id)} treated themselves to {ItemCatalog.NameOf(gift.Item)}");
                return IntentResult.Success;
            }

            var target = context.WorldRegistry?.GetEntity(gift.RecipientId);
            if (target == null || target.Type != EntityType.Pawn || target.Agent == null) return IntentResult.TargetMissing;
            var recipient = target.Agent;
            if (recipient.IsExhaustionCollapsed || recipient.IsDowned || recipient.VisualState == AgentVisualState.Sleeping)
                return IntentResult.TargetMissing;

            float distSqr = (target.Position - node.Position).SqrMagnitude;
            if (distSqr <= GiftReach * GiftReach)
                return DeliverGift(node, giver, target, recipient, gift.Item, tick, context);

            if (gift.Path == null) return IntentResult.PathBlocked;

            var walk = context.ExecutePathMovement(node, gift.Path, state);
            if (walk == IntentResult.InProgress)
            {
                giver.VisualState = AgentVisualState.Walking;
                return IntentResult.InProgress;
            }

            if (walk == IntentResult.Success)
            {
                if ((target.Position - node.Position).SqrMagnitude <= (GiftReach + 0.7f) * (GiftReach + 0.7f))
                    return DeliverGift(node, giver, target, recipient, gift.Item, tick, context);
                return IntentResult.PathBlocked;
            }

            return walk;
        }

        private static IntentResult DeliverGift(
            WorldEntity giverNode,
            AgentState giver,
            WorldEntity recipientNode,
            AgentState recipient,
            ItemType item,
            uint tick,
            IIntentExecutionContext context)
        {
            byte grade = FindGrade(giver.Inventory, item);
            if (!giver.Inventory.TryRemoveItem(item, 1)) return IntentResult.TargetMissing;

            ulong seed = context.Seed;
            var itemDef = ItemCatalog.Get(item);
            TasteTag itemTaste = itemDef != null ? itemDef.Taste : TasteTag.None;
            TasteTag recLike = TasteRules.EffectiveLike(recipient.Life, seed, recipient.AgentId, recipient.Personality);
            TasteTag recDislike = TasteRules.EffectiveDislike(recipient.Life, seed, recipient.AgentId, recipient.Personality);
            var reaction = TasteRules.Judge(itemTaste, recLike, recDislike);

            sbyte recW, recT, recR, givW, givT, givR;
            switch (reaction)
            {
                case GiftReaction.Loved:
                    recW = 12; recT = 8; recR = 4;
                    givW = 6; givT = 4; givR = 2;
                    break;
                case GiftReaction.Awkward:
                    recW = -2; recT = 0; recR = 0;
                    givW = -1; givT = 0; givR = 0;
                    break;
                default:
                    recW = 6; recT = 4; recR = 2;
                    givW = 4; givT = 2; givR = 1;
                    break;
            }

            if (recipient.Memory != null)
            {
                var affRec = recipient.Memory.GetAffinity(giver.AgentId, tick);
                affRec = affRec.WithInteraction(recW, recT, 0, recR, tick);
                affRec = affRec.WithKnownFact(KnownFact.Gifted);
                recipient.Memory.SetAffinity(giver.AgentId, affRec);
            }

            if (giver.Memory != null)
            {
                var affGiv = giver.Memory.GetAffinity(recipient.AgentId, tick);
                affGiv = affGiv.WithInteraction(givW, givT, 0, givR, tick);
                // Giving a gift reveals how the recipient feels about that taste too
                KnownFact learned = KnownFact.Gifted;
                if (reaction == GiftReaction.Loved || reaction == GiftReaction.Awkward) learned |= KnownFact.Taste;
                affGiv = affGiv.WithKnownFact(learned);
                giver.Memory.SetAffinity(recipient.AgentId, affGiv);
            }

            var bondTrigger = reaction == GiftReaction.Loved
                ? Simpiens.Simulation.Social.BondTrigger.LovedGift
                : reaction == GiftReaction.Awkward
                    ? Simpiens.Simulation.Social.BondTrigger.Contention
                    : Simpiens.Simulation.Social.BondTrigger.Gift;
            Simpiens.Simulation.Social.BondRules.EvaluatePair(
                giver, recipient, bondTrigger, reaction != GiftReaction.Awkward,
                seed, tick, context.ChronicleService, context.GetSectorForPosition(giverNode.Position));

            bool isPartner = false;
            if (recipient.Memory != null)
            {
                var updatedAff = recipient.Memory.GetAffinity(giver.AgentId, tick);
                isPartner = Simpiens.Simulation.Social.BondStageTable.IsPartnerOrCourting(updatedAff.Stage);
            }
            bool kept = recipient.RecordKeepsake(giver.AgentId, item, grade, tick, reaction == GiftReaction.Loved, isPartner);

            if (reaction == GiftReaction.Loved) recipient.Think(Thought.LovedGift, tick, giver.AgentId);
            else if (reaction == GiftReaction.Awkward) recipient.Think(Thought.AwkwardGift, tick, giver.AgentId);
            else recipient.Think(Thought.ThoughtfulGift, tick, giver.AgentId);

            giver.Think(Thought.GaveAGift, tick, recipient.AgentId);
            giver.FulfilGoodWant(recipient.AgentId, tick);
            giver.RecordGiftGiven();
            giver.Saw(recipient.AgentId, tick);
            recipient.Saw(giver.AgentId, tick);

            giver.Social = SimMath.Min(100f, giver.Social + 12f);
            recipient.Social = SimMath.Min(100f, recipient.Social + 14f);
            giver.RelieveFrustration(8f);
            if (reaction != GiftReaction.Awkward) recipient.RelieveFrustration(12f);

            giver.TriggerGossipVisual(tick);
            recipient.TriggerGossipVisual(tick);
            giver.VisualState = AgentVisualState.Idle;

            var intensity = reaction == GiftReaction.Loved ? ChronicleIntensity.Dramatic : ChronicleIntensity.Notable;
            context.ChronicleService?.RecordEvent(new ChronicleEvent(
                ChronicleEventType.GiftGiven,
                giverNode.Id,
                recipientNode.Id,
                context.GetSectorForPosition(giverNode.Position),
                tick,
                intensity,
                GiftTargeting.PackGiftExtra(item, reaction)));

            SimLog.Social.ZLogInformation($"{SimLog.Agent(giverNode.Id)} gave {ItemCatalog.NameOf(item)} to {SimLog.Agent(recipientNode.Id)} ({reaction}, keepsake={kept})");
            return IntentResult.Success;
        }

        private static byte FindGrade(Inventory.AgentInventory inv, ItemType item)
        {
            for (int i = 0; i < inv.Capacity; i++)
            {
                var slot = inv.GetSlot(i);
                if (!slot.IsEmpty && slot.Type == item) return slot.Quality;
            }
            return Grades.Standard;
        }
    }
}
