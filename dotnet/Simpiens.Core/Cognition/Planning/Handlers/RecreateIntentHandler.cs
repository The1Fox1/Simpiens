using Simpiens.Cognition.Contracts;
using Simpiens.Entities;
using Simpiens.Simulation;
using Simpiens.Simulation.Life;

namespace Simpiens.Cognition.Planning.Handlers
{
    /// <summary>
    /// Executes a RecreateIntent (Epic LIFE-1 plan 2, L2.5, D14): the crawler walks to its seat at the venue on its path, then
    /// spends the activity's spell there, posed as its row says: fun (and company) filled on the day's pace, a supper's meal
    /// eaten as it begins, and the activity's thought thought as it ends. A walk strolls from spot to spot among the venue's
    /// seats. What it costs (an ale, a stew) is bought from the stall's stock as it begins (plan 2's T.5), or at a business's table ordered
    /// and served before it begins (Epic PLACES plan 3, V.1–V.3). Struck, starving or ordered away, the runtime cuts it short
    /// as any intent. Main thread.
    /// </summary>
    public class RecreateIntentHandler : IntentHandlerBase<RecreateIntent>
    {
        /// <summary>How near a seat counts as at it.</summary>
        public const float SeatReach = 0.5f;

        /// <summary>A crawler this near its seat sits on it (F.6); farther, it takes the last steps onto it first.</summary>
        public const float SettleDistance = 0.05f;

        /// <summary>Minimum gold each player holds to stake a friendly wager at the table (Epic LIFE-2, L5.5, Q6).</summary>
        public const int WagerMinPurse = 10;

        protected override IntentResult Execute(WorldEntity node, RecreateIntent recreate, ActiveIntentState state, IIntentExecutionContext context)
        {
            var agent = node.Agent;
            var venues = context.Map?.Venues;
            var row = ActivityTable.Get(recreate.Activity);
            if (agent == null || venues == null || (uint)recreate.VenueIndex >= (uint)venues.Count || row == null || !row.IsRecreation) return IntentResult.TargetMissing;
            var venue = venues[recreate.VenueIndex];
            if ((uint)recreate.Seat >= (uint)venue.Seats.Count) return IntentResult.TargetMissing;

            // The walk there first, nothing filled yet
            if (!recreate.Begun)
            {
                var seat = venue.Seats[recreate.Seat];
                if ((seat - node.Position).SqrMagnitude > SeatReach * SeatReach)
                {
                    if (recreate.Path == null) return IntentResult.PathBlocked;
                    var walked = context.ExecutePathMovement(node, recreate.Path, state);
                    if (walked != IntentResult.Success) return walked;
                    if ((seat - node.Position).SqrMagnitude > SeatReach * SeatReach * 4f) return IntentResult.PathBlocked;
                }
                if (venue.SeatedOn.Count > 0 && row.Pose != AgentVisualState.Walking)
                {
                    // A seat on furniture is one crawler's (Epic PLACES plan 1, F.6): taken by another, this crawler chooses again; its
                    // own, it sits down on the seat's very point, so others see it taken. A venue's standing spots (the stall's, the
                    // yard's) stay as they were
                    if (!context.TryClaimSeat(recreate.VenueIndex, recreate.Seat, node.Id)) return IntentResult.TargetMissing;
                    if ((seat - node.Position).SqrMagnitude > SettleDistance * SettleDistance)
                    {
                        var step = Vec2.MoveTowards(node.Position, seat, node.BaseSpeed * context.FixedTickDeltaTime);
                        if (context.TryDisplacePawn(node, step, respectPawns: false)) return IntentResult.InProgress;
                    }
                }
                if (row.Cost != Simpiens.Simulation.Economy.ItemType.None)
                {
                    // At a business's table it orders and waits, seated, to be served (Epic PLACES plan 3, V.1, D8); at the stall's, it buys
                    var businesses = context.Businesses;
                    if (businesses != null && businesses.IndexOfVenue(recreate.VenueIndex) >= 0)
                    {
                        var waited = Order(node, recreate, row, venue, businesses, context);
                        if (waited != IntentResult.Success) return waited;
                    }
                    else if (!Pay(node, row.Cost, recreate.VenueIndex, context)) return IntentResult.Failed; // out of it, or short of gold
                }
                recreate.Begun = true;
                state.ElapsedTime = 0f;
                if (row.Hunger < 0) agent.Hunger = SimMath.Max(0f, (float)(agent.Hunger + row.Hunger)); // a supper eaten
            }

            // The spell: its fills on the day's pace, a walk from spot to spot
            float dt = context.FixedTickDeltaTime;
            state.ElapsedTime += dt;
            agent.VisualState = row.Pose;
            agent.Entertain((float)(dt * DayClock.PerSecond(row.FunPerHour)));
            if (row.SocialPerHour > 0) agent.Social = SimMath.Min(100f, (float)(agent.Social + (float)(dt * DayClock.PerSecond(row.SocialPerHour))));
            if (row.Pose == AgentVisualState.Walking) Stroll(node, recreate, venue, context);

            if (state.ElapsedTime < row.Minutes * DayClock.TicksPerMinute * context.FixedTickDeltaTime) return IntentResult.InProgress;
            if (row.Thought != Thought.None) agent.Think(row.Thought, context.CurrentTick);
            if (row.WagerGold > 0) ResolveWager(node, recreate, row.WagerGold, context);
            ApplyBondCompanyEffects(node, recreate, context);
            // Where it spent it (Epic PLACES plan 4, E.4, D5): a pleasant room or a dreary one, by its place's beauty
            int beauty = context.Decor?.VenueBeauty(recreate.VenueIndex) ?? 0;
            if (beauty >= Simpiens.Simulation.Places.PlaceRules.Pleasant) agent.Think(Thought.APleasantRoom, context.CurrentTick);
            else if (beauty <= Simpiens.Simulation.Places.PlaceRules.Dreary) agent.Think(Thought.ADrearyRoom, context.CurrentTick);
            agent.Spent((int)row.Group, recreate.VenueIndex, Leisure.TirePerSpell); // its group tired, its venue tried (L2.7)
            agent.FulfilWants(row.Id, recreate.VenueIndex, context.CurrentTick); // the wants it answers come true (W.3)
            agent.VisualState = AgentVisualState.Idle;
            return IntentResult.Success;
        }

        /// <summary>
        /// A patron at a business's table (Epic PLACES plan 3, V.1, D8): seated, it orders the activity's item, if its purse holds the price
        /// and the shelf holds one (refused: it chooses again), and waits, seated; its order served and paid for (V.3), the spell begins
        /// (Success); after its patience it gives up, unserved, with the thought (<see cref="Thought.WaitedUnserved"/>), and chooses again.
        /// </summary>
        private static IntentResult Order(WorldEntity node, RecreateIntent recreate, ActivityDefinition row, in Simpiens.Simulation.World.VenueDefinition venue,
            Simpiens.Simulation.Places.BusinessService businesses, IIntentExecutionContext context)
        {
            var agent = node.Agent;
            uint tick = context.CurrentTick;
            if (recreate.OrderId == 0)
            {
                int business = businesses.IndexOfVenue(recreate.VenueIndex);
                uint price = businesses[business].Account.SellPriceOf(row.Cost);
                if (price == 0 || agent.Inventory == null || agent.Inventory.Gold < price) return IntentResult.Failed; // short of its price
                recreate.OrderId = businesses.PlaceOrder(recreate.VenueIndex, recreate.Seat, venue.Seats[recreate.Seat], node.Id, row.Cost, tick);
                if (recreate.OrderId == 0) return IntentResult.Failed; // none on the shelf: it chooses again
                recreate.OrderedAt = tick;
            }
            if (!businesses.TryGetOrder(recreate.OrderId, out var order) || order.Patron != node.Id) return IntentResult.Failed; // gone: unpaid at delivery, or stale
            if (order.State == Simpiens.Simulation.Places.OrderState.Served)
            {
                businesses.Consume(recreate.OrderId);
                return IntentResult.Success;
            }
            if (tick - recreate.OrderedAt >= Simpiens.Simulation.Places.BusinessService.PatienceTicks(context.Economy))
            {
                businesses.Withdraw(node.Id);
                agent.Think(Thought.WaitedUnserved, tick);
                agent.VisualState = AgentVisualState.Idle;
                return IntentResult.Failed;
            }
            agent.VisualState = row.Pose; // waiting, seated
            return IntentResult.InProgress;
        }

        /// <summary>
        /// Buys <paramref name="item"/> from the stall's stock at its price, as the activity begins (Epic LIFE-1 plan 2, T.5, D19):
        /// gold to the treasury through the ledger as any sale, one off the shelf, served and taken there and then (it never enters
        /// the pack). False, with nothing changed, when none is in stock or the purse can't pay.
        /// </summary>
        private static bool Pay(WorldEntity node, Simpiens.Simulation.Economy.ItemType item, int venueIndex, IIntentExecutionContext context)
        {
            var agent = node.Agent;
            if (agent?.Inventory == null) return false;
            var stalls = context.ActiveStalls;
            if (stalls == null || stalls.Count == 0) return false;
            var stall = stalls[0];
            uint price = stall.SellPriceOf(item);
            int stock = stall.SellStockOf(item);
            if (price == 0 || stock <= 0 || agent.Inventory.Gold < price) return false;
            if (context.EconomyLedger != null)
            {
                if (!context.EconomyLedger.TryExecuteStallPurchase(stall.StallEntityId, ref stall, agent.Inventory, price)) return false;
            }
            else
            {
                agent.Inventory.Gold -= (int)price;
                stall = stall.WithTreasury(stall.TreasuryGold + price);
            }
            context.UpdateStall(stall.WithStock(item, (ushort)(stock - 1)));
            context.RecordServed(node.Id, item, price);
            return true;
        }

        /// <summary>A step toward the walk's next spot; there, or blocked, the spot after it.</summary>
        private static void Stroll(WorldEntity node, RecreateIntent recreate, in Simpiens.Simulation.World.VenueDefinition venue, IIntentExecutionContext context)
        {
            var spot = venue.Seats[recreate.Stop];
            var toward = spot - node.Position;
            float distance = toward.Magnitude;
            float step = SimMath.Min((float)(node.BaseSpeed * 0.5f * context.FixedTickDeltaTime), distance); // an amble, half its pace
            if (distance <= SeatReach || step <= 0f || !context.TryDisplacePawn(node, node.Position + toward.Normalized * step, respectPawns: true))
            {
                recreate.Stop = (recreate.Stop + 1) % venue.Seats.Count;
            }
        }

        /// <summary>
        /// Friendly wager when a wager-enabled game finishes with another eligible player seated at the same table (Epic LIFE-2, L5.5, Q6).
        /// Strictly conserved peer-to-peer gold transfer on <see cref="SimRandomSalt.Wager"/>; zero heap allocations.
        /// </summary>
        private static void ResolveWager(WorldEntity node, RecreateIntent recreate, ushort wagerGold, IIntentExecutionContext context)
        {
            var agent = node.Agent;
            if (agent?.Inventory == null || agent.Inventory.Gold < WagerMinPurse || agent.Inventory.Gold < wagerGold) return;
            var entities = context.WorldRegistry?.ActiveEntities;
            var activeIntents = context.ActiveIntents;
            if (entities == null || activeIntents == null) return;

            AgentState opponent = null;
            EntityId opponentId = default;
            for (int i = 0; i < entities.Count; i++)
            {
                var other = entities[i];
                if (other == null || other.Id == node.Id || other.Agent?.Inventory == null) continue;
                var otherAgent = other.Agent;
                if (otherAgent.IsDowned || otherAgent.IsExhaustionCollapsed || otherAgent.Inventory.Gold < WagerMinPurse || otherAgent.Inventory.Gold < wagerGold) continue;
                if (!activeIntents.TryGetValue(other.Id, out var otherIntent) || otherIntent?.Intent is not RecreateIntent otherRec) continue;
                if (!otherRec.Begun || otherRec.VenueIndex != recreate.VenueIndex || otherRec.Activity != recreate.Activity) continue;
                if (opponent == null || other.Id.CompareTo(opponentId) < 0)
                {
                    opponent = otherAgent;
                    opponentId = other.Id;
                }
            }

            if (opponent == null) return;

            EntityId lo = node.Id.CompareTo(opponentId) <= 0 ? node.Id : opponentId;
            var rng = SimRandom.For(context.Seed, lo, context.CurrentTick, SimRandomSalt.Wager);
            bool finisherWins = rng.NextFloat() < 0.5f;
            var winner = finisherWins ? agent : opponent;
            var loser = finisherWins ? opponent : agent;

            bool moved = context.EconomyLedger != null
                ? context.EconomyLedger.TryTransferBetweenAgents(loser.Inventory, winner.Inventory, wagerGold)
                : TransferDirect(loser.Inventory, winner.Inventory, wagerGold);

            if (moved) winner.Think(Thought.WonAtDice, context.CurrentTick);
        }

        /// <summary>
        /// Grants <see cref="Thought.WithPartner"/> (+3) when sharing a leisure venue with a partner, and adds mild
        /// contention frustration when sharing a venue with a rival (Epic LIFE-2, L6.3, Q8). Zero heap allocations.
        /// </summary>
        private static void ApplyBondCompanyEffects(WorldEntity node, RecreateIntent recreate, IIntentExecutionContext context)
        {
            var agent = node.Agent;
            var entities = context.WorldRegistry?.ActiveEntities;
            var activeIntents = context.ActiveIntents;
            if (agent == null || entities == null || activeIntents == null) return;

            bool rivalPresent = false;
            bool partnerPresent = false;
            EntityId partnerId = default;
            uint tick = context.CurrentTick;

            for (int i = 0; i < entities.Count; i++)
            {
                var other = entities[i];
                if (other == null || other.Id == node.Id || other.Agent == null) continue;
                if (!activeIntents.TryGetValue(other.Id, out var otherIntent) || otherIntent?.Intent is not RecreateIntent otherRec) continue;
                if (!otherRec.Begun || otherRec.VenueIndex != recreate.VenueIndex) continue;

                if (!partnerPresent && agent.Life.HasPartner && other.Id == agent.Life.PartnerId)
                {
                    partnerPresent = true;
                    partnerId = other.Id;
                }
                else if (!rivalPresent && agent.Memory != null)
                {
                    var aff = agent.Memory.GetAffinity(other.Id, tick);
                    if (Simpiens.Simulation.Social.BondStageTable.IsHostile(aff.Stage))
                        rivalPresent = true;
                }
            }

            if (partnerPresent) agent.Think(Thought.WithPartner, tick, partnerId);
            if (rivalPresent) agent.Frustration = SimMath.Min(100f, agent.Frustration + 8f);
        }

        private static bool TransferDirect(Inventory.AgentInventory from, Inventory.AgentInventory to, uint amount)
        {
            if (from.Gold < amount) return false;
            from.Gold -= (int)amount;
            to.AddGold((int)amount);
            return true;
        }
    }
}
