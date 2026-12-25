using System;
using System.Collections.Generic;
using Simpiens.Cognition.Contracts;
using Simpiens.Cognition.Inventory;
using Simpiens.Cognition.Social;
using Simpiens.Simulation;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Items;
using Simpiens.Simulation.Life;
using Simpiens.Simulation.Spatial;

namespace Simpiens.Cognition.Planning
{
    /// <summary>
    /// Pure, allocation-free off-thread targeting and safety-floor rules for personal shopping and gifting
    /// (Epic LIFE-2, L5.3–L5.4). Reads only <see cref="AgentContext"/>; safe for background cognition workers.
    /// </summary>
    public static class GiftTargeting
    {
        /// <summary>Minimum Warmth and Trust toward a peer to buy them a gift.</summary>
        public const int FriendWarmthFloor = 30;
        public const int FriendTrustFloor = 20;

        /// <summary>Minimum Warmth toward a peer to hand over an already-carried personal good.</summary>
        public const int DeliveryWarmthFloor = 20;

        /// <summary>Number of rations' worth of gold kept in reserve before buying any personal good (L5.3 safety floor).</summary>
        public const int RationReserveCount = 3;

        [ThreadStatic]
        private static List<EntitySnapshot> _nearby;

        /// <summary>
        /// Gold kept in reserve after any personal good purchase: <c>max(RationPrice, RationReferencePrice) * 3</c>
        /// (at least 45g even when a generous stall discounts rations), matching Epic LIFE-2 §5 so personal goods never
        /// starve rations or essential gear while remaining reachable below <see cref="EconomyTuning.ComfortablePurse"/> (80g).
        /// </summary>
        public static int SafetyFloor(in TradeStallData stall, EconomyTuning economy)
        {
            var econ = economy ?? EconomyTuning.Default;
            var food = ResourceTargeting.FoodForSale(stall);
            int refPrice = (int)MathF.Round(econ.RationReferencePrice);
            int rationPrice = food != ItemType.None ? stall.SellPriceOf(food) : 0;
            return Math.Max(rationPrice, refPrice) * RationReserveCount;
        }

        /// <summary>True when the crawler's purse holds <c>RationPrice * 3 + GoodPrice</c> and the price is within their calm valuation.</summary>
        public static bool CanAffordPersonalGood(in AgentContext context, in TradeStallData stall, ItemType item, out ushort maxPrice)
        {
            maxPrice = 0;
            if (context.Inventory == null || item == ItemType.None) return false;
            ushort price = stall.SellPriceOf(item);
            if (price == 0 || stall.SellStockOf(item) <= 0) return false;
            maxPrice = Considerations.GearReservationPrice(context, item);
            if (price > maxPrice) return false;
            int floor = context.IsDrifter && DrifterArchetypeRules.IsPeddler(context.Life.DrifterArchetype)
                ? PeddlerSafetyFloor(stall, Considerations.Economy(context))
                : SafetyFloor(stall, Considerations.Economy(context));
            return context.Inventory.Gold >= floor + price;
        }

        /// <summary>Two-ration reserve floor so well-heeled Relic Peddlers pick up at most one stocked curio without distorting stall cash flow.</summary>
        public static int PeddlerSafetyFloor(in TradeStallData stall, EconomyTuning economy)
        {
            var econ = economy ?? EconomyTuning.Default;
            var food = ResourceTargeting.FoodForSale(stall);
            int refPrice = (int)MathF.Round(econ.RationReferencePrice);
            int rationPrice = food != ItemType.None ? stall.SellPriceOf(food) : 0;
            return Math.Max(rationPrice, refPrice) * 2;
        }

        private static bool HasRecentSelfTreat(in CrawlerLife life, uint currentTick)
        {
            var wants = WantTable.All;
            for (int w = 0; w < wants.Count; w++)
            {
                var row = wants[w];
                if (row.Trigger != WantTrigger.TreatSelf || row.Fulfilled == Thought.None) continue;
                var thoughtDef = ThoughtTable.Get(row.Fulfilled);
                if (thoughtDef == null) continue;
                uint duration = DayClock.Hours(thoughtDef.Hours);
                ushort thoughtId = (ushort)row.Fulfilled;
                for (int i = 0; i < CrawlerLife.ThoughtCapacity; i++)
                {
                    var slot = life.ThoughtAt(i);
                    if (slot.Thought == thoughtId && currentTick >= slot.BegunAt && currentTick - slot.BegunAt < duration) return true;
                }
            }
            return false;
        }

        /// <summary>True when a crawler on the main thread (waking wants) holds spare gold past the safety floor for at least one stocked personal good.</summary>
        public static bool HasAffordablePersonalGoodInStock(AgentState state, SharedWorldSnapshot snapshot, EconomyTuning economy, TasteTag preferredTaste)
        {
            if (state?.Inventory == null || state.IsDrifter || snapshot == null || snapshot.ActiveStallCount <= 0) return false;
            var stall = snapshot.StallBuffer[0];
            int floor = SafetyFloor(stall, economy);
            var goods = ItemCatalog.InCategory(ItemCategory.Personal);
            for (int i = 0; i < goods.Count; i++)
            {
                var item = goods[i];
                ushort price = stall.SellPriceOf(item);
                if (price == 0 || stall.SellStockOf(item) <= 0) continue;
                int calm = (int)MathF.Round(Considerations.CalmGearValue(state.Personality, economy, item));
                if (price > calm) continue;
                if (state.Inventory.Gold < floor + price) continue;
                if (preferredTaste == TasteTag.None || ItemCatalog.Get(item)?.Taste == preferredTaste) return true;
            }
            if (preferredTaste != TasteTag.None)
                return HasAffordablePersonalGoodInStock(state, snapshot, economy, TasteTag.None);
            return false;
        }

        /// <summary>
        /// Chooses a personal good in stall stock that respects the spare-gold safety floor.
        /// Prefers an exact match for <paramref name="preferredTaste"/>; avoids <paramref name="avoidTaste"/> when falling back.
        /// </summary>
        public static bool TryChoosePersonalGood(
            in AgentContext context,
            in TradeStallData stall,
            TasteTag preferredTaste,
            TasteTag avoidTaste,
            out ItemType chosen,
            out ushort maxPrice)
        {
            chosen = ItemType.None;
            maxPrice = 0;
            var goods = ItemCatalog.InCategory(ItemCategory.Personal);

            // Pass 1: exact match for preferred taste
            if (preferredTaste != TasteTag.None)
            {
                for (int i = 0; i < goods.Count; i++)
                {
                    var item = goods[i];
                    if (ItemCatalog.Get(item)?.Taste != preferredTaste) continue;
                    if (CanAffordPersonalGood(context, stall, item, out maxPrice))
                    {
                        chosen = item;
                        return true;
                    }
                }
            }

            // Pass 2: affordable personal good avoiding known dislike
            for (int i = 0; i < goods.Count; i++)
            {
                var item = goods[i];
                var taste = ItemCatalog.Get(item)?.Taste ?? TasteTag.None;
                if (avoidTaste != TasteTag.None && taste == avoidTaste) continue;
                if (CanAffordPersonalGood(context, stall, item, out maxPrice))
                {
                    chosen = item;
                    return true;
                }
            }
            return false;
        }

        /// <summary>Finds the first personal good currently carried in the agent's inventory.</summary>
        public static bool TryFindCarriedPersonalGood(IAgentInventory inventory, out ItemType item)
        {
            item = ItemType.None;
            if (inventory == null) return false;
            var goods = ItemCatalog.InCategory(ItemCategory.Personal);
            for (int i = 0; i < goods.Count; i++)
            {
                if (inventory.GetItemCount(goods[i]) > 0)
                {
                    item = goods[i];
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Selects the best awake, safe recipient peer for a gift:
        /// first an active <see cref="WantTarget.Good"/> friend want; otherwise a warm reachable peer
        /// (prioritizing peers whose <see cref="KnownFact.Taste"/> is known and not yet gifted).
        /// </summary>
        public static bool TryChooseRecipient(
            in AgentContext context,
            bool allowSpontaneous,
            int warmthFloor,
            ItemType carriedItem,
            out EntityId peerId,
            out Vec2 peerPos,
            out TasteTag knownTaste,
            out bool fromWant)
        {
            peerId = default;
            peerPos = default;
            knownTaste = TasteTag.None;
            fromWant = false;

            var snapshot = context.Snapshot;
            if (snapshot == null || context.Memory == null) return false;

            // 1. Active GiftForAFriend want (WantTarget.Good with Friend != default)
            var life = context.Life;
            for (int w = 0; w < CrawlerLife.WantCapacity; w++)
            {
                var slot = life.WantAt(w);
                var row = WantTable.Get((Want)slot.Want);
                if (row == null || row.Target != WantTarget.Good || slot.Friend.IsEmpty || context.CurrentTick >= slot.ExpiresAt)
                    continue;
                if (TryFindSafePeerSnapshot(context, slot.Friend, out var snap))
                {
                    var aff = context.Memory.GetAffinity(slot.Friend, context.CurrentTick);
                    peerId = slot.Friend;
                    peerPos = snap.Position;
                    knownTaste = aff.HasKnownFact(KnownFact.Taste) ? (TasteTag)snap.TasteLike : TasteTag.None;
                    fromWant = true;
                    return true;
                }
            }

            if (!allowSpontaneous) return false;

            // 2. Reachable warm peer (preferring known taste and ungifted peers)
            var nearby = _nearby ??= new List<EntitySnapshot>(24);
            nearby.Clear();
            snapshot.GetEntitiesInRange(context.Position, SocialTargeting.SearchRadius, nearby);

            TasteTag carriedTaste = carriedItem != ItemType.None ? (ItemCatalog.Get(carriedItem)?.Taste ?? TasteTag.None) : TasteTag.None;
            float bestScore = float.MinValue;
            for (int i = 0; i < nearby.Count; i++)
            {
                var other = nearby[i];
                if (other.Id == context.AgentId || other.Type != EntityType.Pawn || other.IsCollapsed) continue;
                if (!IsSafeToVisit(context, other.Position)) continue;

                var aff = context.Memory.GetAffinity(other.Id, context.CurrentTick);
                if (aff.Warmth < warmthFloor || aff.Trust < (carriedItem == ItemType.None ? FriendTrustFloor : 0) || aff.Fear > 40) continue;
                // Don't spontaneously gift someone after an awkward talk, or re-gift someone already gifted
                if (carriedItem == ItemType.None)
                {
                    if (aff.HasKnownFact(KnownFact.Gifted)) continue;
                    if (Simulation.Social.ConversationTable.LastOutcomeOf(aff.TalkFlags) == Simulation.Social.ConversationOutcome.Awkward) continue;
                    if (!aff.HasKnownFact(KnownFact.Taste)) continue; // spontaneous gifts require knowing their taste first
                }

                TasteTag peerKnown = aff.HasKnownFact(KnownFact.Taste) ? (TasteTag)other.TasteLike : TasteTag.None;
                float score = aff.Warmth * 0.6f + aff.Trust * 0.25f - Vec2.Distance(context.Position, other.Position) * 0.25f;
                if (Simpiens.Simulation.Social.BondStageTable.IsCourting(aff.Stage)) score += 35f;
                else if (Simpiens.Simulation.Social.BondStageTable.IsPartner(aff.Stage)) score += 25f;
                if (peerKnown != TasteTag.None) score += 25f;
                if (carriedTaste != TasteTag.None && peerKnown == carriedTaste) score += 30f;

                if (score > bestScore || (score == bestScore && other.Id.CompareTo(peerId) < 0))
                {
                    bestScore = score;
                    peerId = other.Id;
                    peerPos = other.Position;
                    knownTaste = peerKnown;
                }
            }

            return !peerId.IsEmpty;
        }

        /// <summary>True when the crawler holds a live self-treat want (<see cref="WantTarget.Good"/> with empty Friend).</summary>
        public static bool HasSelfTreatWant(in AgentContext context, out byte strength)
        {
            strength = 0;
            var life = context.Life;
            for (int w = 0; w < CrawlerLife.WantCapacity; w++)
            {
                var slot = life.WantAt(w);
                var row = WantTable.Get((Want)slot.Want);
                if (row == null || row.Target != WantTarget.Good || !slot.Friend.IsEmpty || context.CurrentTick >= slot.ExpiresAt)
                    continue;
                strength = row.Strength;
                return true;
            }
            return false;
        }

        /// <summary>Decides what personal good to buy at the stall (for a peer or for oneself).</summary>
        public static bool TryChoosePurchase(in AgentContext context, out TradeStallData stall, out ItemType good, out ushort maxPrice, out bool forPeer, out bool exactKnownMatch, out bool fromWant)
        {
            stall = default;
            good = ItemType.None;
            maxPrice = 0;
            forPeer = false;
            exactKnownMatch = false;
            fromWant = false;

            bool isPeddler = context.IsDrifter && DrifterArchetypeRules.IsPeddler(context.Life.DrifterArchetype);
            if ((context.IsDrifter && !isPeddler) || context.Inventory == null || context.Inventory.OccupiedSlots >= context.Inventory.Capacity) return false;
            if (!ResourceTargeting.TryGetNearestStall(context, out stall)) return false;

            if (isPeddler)
            {
                // Relic Peddlers browse and buy at most one stocked personal good per visit when carrying spare gold
                if (!HasRecentSelfTreat(context.Life, context.CurrentTick)
                    && TryChoosePersonalGood(context, stall, context.Life.TasteLike, context.Life.TasteDislike, out good, out maxPrice))
                {
                    forPeer = false;
                    fromWant = false;
                    exactKnownMatch = context.Life.TasteLike != TasteTag.None && ItemCatalog.Get(good)?.Taste == context.Life.TasteLike;
                    return true;
                }
                return false;
            }

            // Spontaneous gifting runs on a Rest day off (so ordinary work evenings stay free for the tavern);
            // explicit GiftForAFriend / TreatMyself wants run whenever the crawler is free and above the safety floor.
            bool dayOff = context.Intention == DayIntention.Rest;

            // 1. Gift for a friend (want or day-off spontaneous)
            if (TryChooseRecipient(context, allowSpontaneous: dayOff, FriendWarmthFloor, ItemType.None, out _, out _, out var knownTaste, out bool wantGift))
            {
                if (TryChoosePersonalGood(context, stall, knownTaste, TasteTag.None, out good, out maxPrice))
                {
                    forPeer = true;
                    fromWant = wantGift;
                    exactKnownMatch = knownTaste != TasteTag.None && ItemCatalog.Get(good)?.Taste == knownTaste;
                    return true;
                }
            }

            // 2. Self-treat want
            if (HasSelfTreatWant(context, out _))
            {
                if (TryChoosePersonalGood(context, stall, context.Life.TasteLike, context.Life.TasteDislike, out good, out maxPrice))
                {
                    forPeer = false;
                    fromWant = true;
                    exactKnownMatch = context.Life.TasteLike != TasteTag.None && ItemCatalog.Get(good)?.Taste == context.Life.TasteLike;
                    return true;
                }
            }

            return false;
        }

        /// <summary>Decides how to deliver an already-carried personal good (to a peer or enjoy as a self-treat).</summary>
        public static bool TryChooseDelivery(in AgentContext context, out EntityId recipientId, out Vec2 recipientPos, out ItemType carriedGood, out bool isSelfTreat)
        {
            recipientId = default;
            recipientPos = default;
            isSelfTreat = false;

            if (!TryFindCarriedPersonalGood(context.Inventory, out carriedGood)) return false;

            // If holding a self-treat want and NO peer gift want, treat oneself immediately
            bool hasGiftWant = HasGiftWant(context);
            bool hasSelfWant = HasSelfTreatWant(context, out _);
            if (hasSelfWant && !hasGiftWant)
            {
                isSelfTreat = true;
                return true;
            }

            if (TryChooseRecipient(context, allowSpontaneous: true, DeliveryWarmthFloor, carriedGood, out recipientId, out recipientPos, out _, out _))
            {
                isSelfTreat = false;
                return true;
            }

            // Fallback: if carrying a personal good matching own taste and no warm peer is reachable (or a visiting Relic Peddler), enjoy it so pack doesn't stall
            if (hasSelfWant
                || (context.IsDrifter && DrifterArchetypeRules.IsPeddler(context.Life.DrifterArchetype))
                || (context.Life.TasteLike != TasteTag.None && ItemCatalog.Get(carriedGood)?.Taste == context.Life.TasteLike))
            {
                isSelfTreat = true;
                return true;
            }

            return false;
        }

        /// <summary>Evaluates whether <see cref="Goals.GiveGiftGoal"/> is valid and computes its base priority.</summary>
        public static bool EvaluateGoal(in AgentContext context, out float priority)
        {
            priority = 0f;
            bool isPeddler = context.IsDrifter && DrifterArchetypeRules.IsPeddler(context.Life.DrifterArchetype);
            if ((context.IsDrifter && !isPeddler) || context.Inventory == null || context.IsDowned || context.StruckRecently) return false;
            if (context.Hunger >= Goals.RecreateGoal.HungerLine || context.Energy < Considerations.TiredEnergy || context.Health < Vitality.TreatWoundsBelow)
                return false;
            if (context.Expedition.IsActive || context.Station.IsActive) return false;
            if (Routine.Of(context.Life.Chronotype, context.Personality.Diligence, context.AgentId, context.CurrentTick).BlockAt(context.CurrentTick) == RoutineBlock.Night)
                return false;

            // Already carrying a personal good: strong follow-through to deliver or enjoy it
            if (context.Inventory.HasAny(ItemCategory.Personal))
            {
                if (!TryChooseDelivery(context, out _, out _, out _, out _)) return false;
                priority = 42f;
                return true;
            }

            if (!TryChoosePurchase(context, out _, out _, out _, out bool forPeer, out bool exactKnownMatch, out bool fromWant))
                return false;

            if (forPeer)
            {
                if (fromWant) priority = exactKnownMatch ? 40f : 34f;
                else priority = exactKnownMatch ? 28f : 18f;
            }
            else
            {
                priority = HasSelfTreatWant(context, out byte s) ? s : 22f;
            }
            return true;
        }

        private static bool HasGiftWant(in AgentContext context)
        {
            var life = context.Life;
            for (int w = 0; w < CrawlerLife.WantCapacity; w++)
            {
                var slot = life.WantAt(w);
                var row = WantTable.Get((Want)slot.Want);
                if (row != null && row.Target == WantTarget.Good && !slot.Friend.IsEmpty && context.CurrentTick < slot.ExpiresAt)
                    return true;
            }
            return false;
        }

        private static bool TryFindSafePeerSnapshot(in AgentContext context, EntityId friendId, out EntitySnapshot found)
        {
            found = default;
            var snapshot = context.Snapshot;
            if (snapshot == null) return false;
            var nearby = _nearby ??= new List<EntitySnapshot>(24);
            nearby.Clear();
            snapshot.GetEntitiesInRange(context.Position, 120f, nearby);
            for (int i = 0; i < nearby.Count; i++)
            {
                var e = nearby[i];
                if (e.Id != friendId || e.Type != EntityType.Pawn || e.IsCollapsed) continue;
                if (!IsSafeToVisit(context, e.Position)) return false;
                found = e;
                return true;
            }
            return false;
        }

        private static bool IsSafeToVisit(in AgentContext context, Vec2 position)
        {
            var map = context.Snapshot?.Map;
            if (map == null) return true;
            var sector = map.FindSector(position);
            if (!context.Snapshot.IsSectorCharted(sector.Id)) return false;
            if (sector.Hazard.IsHazardous) return false;
            return Vitality.ClearOfLairs(map, position);
        }

        /// <summary>Packs (<paramref name="item"/>, <paramref name="reaction"/>) into <c>ChronicleEvent.ExtraData</c>.</summary>
        public static float PackGiftExtra(ItemType item, GiftReaction reaction) =>
            (byte)item + 256 * ((int)reaction + 1);

        /// <summary>Unpacks (<paramref name="item"/>, <paramref name="reaction"/>) from <c>ChronicleEvent.ExtraData</c>.</summary>
        public static bool TryUnpackGiftExtra(float extra, out ItemType item, out GiftReaction reaction)
        {
            int raw = (int)extra;
            item = (ItemType)(raw % 256);
            int r = raw / 256 - 1;
            reaction = r < -1 ? GiftReaction.Awkward : r > 1 ? GiftReaction.Loved : (GiftReaction)r;
            return item != ItemType.None;
        }
    }
}
