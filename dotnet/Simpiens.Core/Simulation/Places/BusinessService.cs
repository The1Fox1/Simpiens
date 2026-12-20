using System;
using System.Collections.Generic;
using Simpiens.Cognition;
using Simpiens.Diagnostics;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Items;
using Simpiens.Simulation.Persistence;
using Simpiens.Simulation.Workshops;
using Simpiens.Simulation.World;
using ZLogger;

namespace Simpiens.Simulation.Places
{
    /// <summary>
    /// The outpost's businesses (Epic PLACES plan 3, B.1, D2): one <see cref="BusinessState"/> per building of the loaded map whose kind is
    /// a business (<see cref="BuildingKindDefinition.IsBusiness"/>), in the map's building order, owned here as the stations are by the
    /// workshops, and saved in their own block. It follows the map the simulation loads; a respawn starts every business afresh. Main
    /// thread only.
    /// </summary>
    public sealed class BusinessService
    {
        private MapDefinition _map;
        private BusinessState[] _businesses = Array.Empty<BusinessState>();

        // Orders at the businesses' tables (V.1, D8), oldest first: work in progress, never saved
        private readonly List<TableOrder> _orders = new List<TableOrder>(8);
        private ushort _nextOrder = 1;

        public int Count => _businesses.Length;

        /// <summary>The map whose businesses these are.</summary>
        public MapDefinition Map => _map;

        public BusinessState this[int index] => _businesses[index];

        /// <summary>The business's record to change in place (the service's own rules, and tests).</summary>
        internal ref BusinessState At(int index) => ref _businesses[index];

        /// <summary>Lays the loaded map's businesses out, once a map: none owned, each with an empty account.</summary>
        public BusinessService Follow(MapDefinition map)
        {
            if (ReferenceEquals(map, _map)) return this;
            _map = map;
            int count = 0;
            for (int b = 0; map != null && b < map.Buildings.Count; b++) if (BuildingTable.Get(map.Buildings[b].Kind).IsBusiness) count++;
            _businesses = count == 0 ? Array.Empty<BusinessState>() : new BusinessState[count];
            int i = 0;
            for (int b = 0; map != null && b < map.Buildings.Count; b++)
            {
                if (!BuildingTable.Get(map.Buildings[b].Kind).IsBusiness) continue;
                var footprint = map.Buildings[b].Footprint;
                _businesses[i++] = new BusinessState { Building = (byte)b, Account = new TradeStallData(AccountId(b), footprint.Center, treasuryGold: 0, interactionRadius: 0f) };
            }
            return this;
        }

        /// <summary>Forgets every business (a respawn or a load); the next <see cref="Follow"/> lays the map's out afresh.</summary>
        public void Reset()
        {
            _map = null;
            _businesses = Array.Empty<BusinessState>();
            _orders.Clear();
            _nextOrder = 1;
        }

        // --- Orders at the tables (V.1–V.3, D8, D9): work in progress, main thread ---

        /// <summary>The orders standing, oldest first.</summary>
        public IReadOnlyList<TableOrder> Orders => _orders;

        /// <summary>
        /// <paramref name="patron"/>, seated at <paramref name="venue"/>'s seat, orders <paramref name="item"/> (V.1, D8): an order in its
        /// business's queue. Refused (0) when the venue is no open business's, or its shelf holds none past what's ordered already.
        /// Its id otherwise; a patron's earlier order stands withdrawn.
        /// </summary>
        public ushort PlaceOrder(int venue, int seat, Vec2 seatPosition, EntityId patron, ItemType item, uint tick)
        {
            int b = IndexOfVenue(venue);
            if (b < 0 || !_businesses[b].IsOwned || patron == default) return 0;
            Withdraw(patron);
            int pending = 0;
            for (int i = 0; i < _orders.Count; i++)
                if (_orders[i].Business == b && _orders[i].Item == item && _orders[i].State < OrderState.Carried) pending++;
            if (_businesses[b].Account.SellStockOf(item) <= pending) return 0;
            ushort id = _nextOrder;
            _nextOrder = (ushort)(_nextOrder == ushort.MaxValue ? 1 : _nextOrder + 1);
            _orders.Add(new TableOrder { Id = id, Business = (byte)b, Patron = patron, Venue = venue, Seat = seat, SeatPosition = seatPosition, Item = item, Tick = tick });
            return id;
        }

        /// <summary>The order <paramref name="id"/>, if it stands.</summary>
        public bool TryGetOrder(ushort id, out TableOrder order)
        {
            int i = IndexOfOrder(id);
            order = i >= 0 ? _orders[i] : default;
            return i >= 0;
        }

        /// <summary>
        /// A patron gives up on its order, or leaves its seat (V.1): the order is gone, and an item already in its server's hands goes back
        /// to the shelf.
        /// </summary>
        public void Withdraw(EntityId patron)
        {
            for (int i = _orders.Count - 1; i >= 0; i--)
            {
                if (_orders[i].Patron != patron) continue;
                if (_orders[i].State == OrderState.Carried) Restock(_orders[i].Business, _orders[i].Item);
                _orders.RemoveAt(i);
            }
        }

        /// <summary>A served order's spell begins (V.3): the order is done.</summary>
        public void Consume(ushort id)
        {
            int i = IndexOfOrder(id);
            if (i >= 0 && _orders[i].State == OrderState.Served) _orders.RemoveAt(i);
        }

        /// <summary>
        /// Orders left standing past a patron's patience and a grace besides (its patron struck, gone, or moved on without withdrawing),
        /// withdrawn, an item in hand going back to the shelf. Once a tick.
        /// </summary>
        public void Expire(uint tick, uint patienceTicks)
        {
            uint stale = patienceTicks * 2;
            for (int i = _orders.Count - 1; i >= 0; i--)
            {
                if (tick - _orders[i].Tick < stale) continue;
                if (_orders[i].State == OrderState.Carried) Restock(_orders[i].Business, _orders[i].Item);
                _orders.RemoveAt(i);
            }
        }

        private void Restock(int business, ItemType item)
        {
            ref var shop = ref _businesses[business];
            shop.Account = shop.Account.WithStock(item, (ushort)Math.Min(ushort.MaxValue, shop.Account.StockOf(item) + 1));
        }

        private int IndexOfOrder(ushort id)
        {
            if (id == 0) return -1;
            for (int i = 0; i < _orders.Count; i++) if (_orders[i].Id == id) return i;
            return -1;
        }

        /// <summary>
        /// Once a tick (V.2, D9): each business's oldest waiting order goes to a hand on shift at its serving station who serves nothing
        /// yet, its server first and else its owner; an order whose hand is off shift or gone goes back to waiting, an item in its hands
        /// back to the shelf.
        /// </summary>
        public void AssignOrders(IWorkshopHost host, WorkshopService workshops, uint tick)
        {
            if (_orders.Count == 0 || workshops == null) return;
            for (int i = 0; i < _orders.Count; i++)
            {
                var order = _orders[i];
                if (order.State != OrderState.Assigned && order.State != OrderState.Carried) continue;
                if (CanServe(host, workshops, order.Business, order.Server, tick)) continue;
                if (order.State == OrderState.Carried) Restock(order.Business, order.Item);
                order.State = OrderState.Waiting;
                order.Server = default;
                _orders[i] = order;
            }
            for (int i = 0; i < _orders.Count; i++)
            {
                var order = _orders[i];
                if (order.State != OrderState.Waiting) continue;
                var hand = FreeHand(host, workshops, order.Business, tick);
                if (hand == default) continue;
                order.State = OrderState.Assigned;
                order.Server = hand;
                _orders[i] = order;
            }
        }

        // A hand of the business's serving station on shift who serves nothing yet: its server first, its owner else
        private EntityId FreeHand(IWorkshopHost host, WorkshopService workshops, int business, uint tick)
        {
            int bar = ServingStation(business);
            if (bar < 0) return default;
            EntityId owner = default;
            for (int i = 0; i < workshops.Artisans.Count; i++)
            {
                var contract = workshops.Artisans[i];
                if (contract.StationIndex != bar || Serving(contract.CrawlerId) || !CanServe(host, workshops, business, contract.CrawlerId, tick)) continue;
                if (!contract.OwnHand) return contract.CrawlerId;
                owner = contract.CrawlerId;
            }
            return owner;
        }

        private bool CanServe(IWorkshopHost host, WorkshopService workshops, int business, EntityId hand, uint tick)
        {
            if (hand == default || host == null || !host.TryGetCrawler(hand, out var crawler) || crawler == null || crawler.HasLeft || crawler.IsDowned) return false;
            var order = workshops.OrderFor(hand, tick);
            return order.IsActive && order.StationIndex == ServingStation(business);
        }

        private bool Serving(EntityId hand)
        {
            for (int i = 0; i < _orders.Count; i++)
                if (_orders[i].Server == hand && (_orders[i].State == OrderState.Assigned || _orders[i].State == OrderState.Carried)) return true;
            return false;
        }

        /// <summary>The order <paramref name="hand"/> is to serve, for its station order (V.2); default for none.</summary>
        public Simpiens.Cognition.Contracts.ServeOrder ServeFor(EntityId hand)
        {
            for (int i = 0; i < _orders.Count; i++)
            {
                var order = _orders[i];
                if (order.Server != hand || (order.State != OrderState.Assigned && order.State != OrderState.Carried)) continue;
                return new Simpiens.Cognition.Contracts.ServeOrder(order.Id, order.Patron, order.Item, order.SeatPosition, order.State == OrderState.Carried);
            }
            return default;
        }

        /// <summary>
        /// The hand takes its order's item from the shelf into its hands (V.2): one off the shelf, the order carried. With none on the
        /// shelf the order is withdrawn (false), and its patron chooses again.
        /// </summary>
        public bool Take(ushort id, EntityId hand)
        {
            int i = IndexOfOrder(id);
            if (i < 0 || _orders[i].Server != hand) return false;
            var order = _orders[i];
            if (order.State == OrderState.Carried) return true;
            ref var shop = ref _businesses[order.Business];
            int stock = shop.Account.StockOf(order.Item);
            if (stock <= 0)
            {
                _orders.RemoveAt(i);
                return false;
            }
            shop.Account = shop.Account.WithStock(order.Item, (ushort)(stock - 1));
            order.State = OrderState.Carried;
            _orders[i] = order;
            return true;
        }

        /// <summary>The item <paramref name="hand"/> carries to a table (V.2; the carried marker), or none.</summary>
        public ItemType CarriedBy(EntityId hand)
        {
            for (int i = 0; i < _orders.Count; i++)
                if (_orders[i].Server == hand && _orders[i].State == OrderState.Carried) return _orders[i].Item;
            return ItemType.None;
        }

        /// <summary>
        /// The hand hands its order over at the seat (V.3, D9): its patron pays the till at the shelf's price, through the ledger as any
        /// sale, the order is served (its patron's spell begins) and the serving is told (<c>RecordServed</c>). A patron who can't pay
        /// now: the item back to the shelf, the order withdrawn. False when nothing was served.
        /// </summary>
        public bool Deliver(ushort id, EntityId hand, Simpiens.Cognition.Contracts.IIntentExecutionContext context)
        {
            int i = IndexOfOrder(id);
            if (i < 0 || _orders[i].Server != hand || _orders[i].State != OrderState.Carried) return false;
            var order = _orders[i];
            ref var shop = ref _businesses[order.Business];
            var account = shop.Account;
            uint price = account.SellPriceOf(order.Item);
            var patron = context?.WorldRegistry?.GetEntity(order.Patron)?.Agent;
            bool paid = patron?.Inventory != null && !patron.HasLeft && price > 0 && patron.Inventory.Gold >= price;
            if (paid)
            {
                if (context.EconomyLedger != null) paid = context.EconomyLedger.TryExecuteStallPurchase(account.StallEntityId, ref account, patron.Inventory, price);
                else
                {
                    patron.Inventory.Gold -= (int)price;
                    account = account.WithTreasury(account.TreasuryGold + price);
                }
            }
            if (!paid)
            {
                shop.Account = shop.Account.WithStock(order.Item, (ushort)Math.Min(ushort.MaxValue, shop.Account.StockOf(order.Item) + 1));
                _orders.RemoveAt(i);
                return false;
            }
            shop.Account = account;
            order.State = OrderState.Served;
            _orders[i] = order;
            context.RecordServed(order.Patron, order.Item, price);
            return true;
        }

        /// <summary>A patron's patience in ticks (V.1, D8), from the session's numbers.</summary>
        public static uint PatienceTicks(EconomyTuning economy) => (uint)((economy?.Business ?? BusinessTuning.Default).PatienceMinutes * DayClock.TicksPerMinute);

        /// <summary>A business's account id: not an entity's, never registered; fixed by its building, so a save's records match.</summary>
        public static EntityId AccountId(int building) => new EntityId(0xB051E55u, 0u, 0u, (uint)building + 1u);

        /// <summary>True when <paramref name="id"/> is a private business till account (never the player's trade stall).</summary>
        public static bool IsBusinessAccount(EntityId id) => id.Part0 == 0xB051E55u;

        /// <summary>The business whose building is <paramref name="building"/>, or -1.</summary>
        public int IndexOfBuilding(int building)
        {
            for (int i = 0; i < _businesses.Length; i++) if (_businesses[i].Building == building) return i;
            return -1;
        }

        /// <summary>The business a station stands in (its stations are the business's own), or -1.</summary>
        public int IndexOfStation(int station) => OfStation(_map, station);

        /// <summary>The business a venue belongs to (its centre in the business's building), or -1.</summary>
        public int IndexOfVenue(int venue) => OfVenue(_map, venue);

        // Pure functions of the map (B.4), which cognition shares with the simulation: a business is numbered by its building among the
        // map's business buildings, in the map's order, as the service lays them out

        /// <summary>The business of <paramref name="map"/>'s building <paramref name="building"/>, or -1 for a building that is no business.</summary>
        public static int OfBuilding(MapDefinition map, int building)
        {
            if (map == null || (uint)building >= (uint)map.Buildings.Count || !BuildingTable.Get(map.Buildings[building].Kind).IsBusiness) return -1;
            int index = 0;
            for (int b = 0; b < building; b++) if (BuildingTable.Get(map.Buildings[b].Kind).IsBusiness) index++;
            return index;
        }

        /// <summary>The business <paramref name="map"/>'s station <paramref name="station"/> stands in, or -1.</summary>
        public static int OfStation(MapDefinition map, int station) =>
            map == null || (uint)station >= (uint)map.Stations.Count ? -1 : OfBuilding(map, map.BuildingAt(map.Stations[station].Position));

        /// <summary>The business <paramref name="map"/>'s venue <paramref name="venue"/> belongs to, or -1.</summary>
        public static int OfVenue(MapDefinition map, int venue) =>
            map == null || (uint)venue >= (uint)map.Venues.Count ? -1 : OfBuilding(map, map.BuildingAt(map.Venues[venue].Position));

        /// <summary>The business <paramref name="crawlerId"/> owns, or -1.</summary>
        public int IndexOfOwner(EntityId crawlerId)
        {
            if (crawlerId == default) return -1;
            for (int i = 0; i < _businesses.Length; i++) if (_businesses[i].Owner == crawlerId) return i;
            return -1;
        }

        /// <summary>The station that serves a business's venue (D6, D10: the tavern's bar), the first of its stations whose row serves; -1 for none.</summary>
        public int ServingStation(int business)
        {
            if (_map == null || (uint)business >= (uint)_businesses.Length) return -1;
            for (int s = 0; s < _map.Stations.Count; s++)
                if (IndexOfStation(s) == business && StationTable.Get(_map.Stations[s].Kind).Work == StationWork.Serve) return s;
            return -1;
        }

        /// <summary>A business's hours (D3), from its building's row.</summary>
        public byte HoursOf(int business) => _map == null || (uint)business >= (uint)_businesses.Length ? (byte)0
            : BuildingTable.Get(_map.Buildings[_businesses[business].Building].Kind).BusinessHours;

        /// <summary>How much more likely a resident is drawn to own a business for its sociability and its loyalty (D3), each from 0 to 1.</summary>
        public const float SociableLean = 2f, AgreeableLean = 1f;

        /// <summary>
        /// Draws an owner for every business nobody owns (Epic PLACES plan 3, B.2, D3), at the session's start and on a morning one stands
        /// unowned: one resident among those who could take it (not a drifter, not downed, in no guild, working no station, owning no
        /// business), weighted by 1 + its sociability and loyalty leaned (<see cref="SociableLean"/>, <see cref="AgreeableLean"/>), on its own
        /// salt (<see cref="SimRandomSalt.Owner"/>, keyed by the business and the day), in the entities' order. The business opens for it
        /// (<see cref="Open"/>). Returns how many opened.
        /// </summary>
        public int DrawOwners(IWorkshopHost host, WorkshopService workshops, IReadOnlyList<WorldEntity> entities, ulong seed, uint tick)
        {
            int opened = 0;
            for (int b = 0; b < _businesses.Length; b++)
            {
                if (_businesses[b].IsOwned || entities == null) continue;
                float total = 0f;
                for (int i = 0; i < entities.Count; i++) if (CouldOwn(host, workshops, entities[i]?.Agent)) total += Weight(entities[i].Agent);
                if (total <= 0f) continue;
                var rng = SimRandom.For(seed, AccountId(_businesses[b].Building), DayClock.Day(tick), SimRandomSalt.Owner);
                float pick = rng.NextFloat() * total;
                AgentState chosen = null;
                for (int i = 0; i < entities.Count; i++)
                {
                    var agent = entities[i]?.Agent;
                    if (!CouldOwn(host, workshops, agent)) continue;
                    chosen = agent;
                    pick -= Weight(agent);
                    if (pick < 0f) break;
                }
                if (chosen != null && Open(host, workshops, b, chosen.AgentId, tick)) opened++;
            }
            return opened;
        }

        private bool CouldOwn(IWorkshopHost host, WorkshopService workshops, AgentState agent) =>
            agent != null && !agent.HasLeft && !agent.IsDrifter && !agent.IsDowned
            && !(host?.Guild != null && host.Guild.IsMember(agent.AgentId)) && !agent.Memberships.Has(Simpiens.Cognition.Groups.GroupType.FactionGuild)
            && !(workshops != null && workshops.IsArtisan(agent.AgentId)) && IndexOfOwner(agent.AgentId) < 0;

        private static float Weight(AgentState agent) => 1f + SociableLean * agent.Personality.Sociability + AgreeableLean * agent.Personality.Loyalty;

        /// <summary>
        /// <paramref name="owner"/> takes the business (D3, D6): it is the owner; the station that serves stands (raised free with the
        /// business's first owner); and the owner keeps it as its own hand, at no wage, on the business's hours, leading its crew.
        /// Refused (the station has its crew, or the owner can't take work), nothing changes.
        /// </summary>
        public bool Open(IWorkshopHost host, WorkshopService workshops, int business, EntityId owner, uint tick)
        {
            if ((uint)business >= (uint)_businesses.Length || owner == default || _businesses[business].IsOwned) return false;
            int station = ServingStation(business);
            ref var opened = ref _businesses[business];
            opened.Owner = owner; // first: its station takes only its owner's hires
            if (station >= 0 && workshops != null)
            {
                workshops.Raise(station);
                if (workshops.Hire(host, owner, station, 0, tick, employer: owner) != WorkshopRules.Check.Ok)
                {
                    opened.Owner = default;
                    return false;
                }
                workshops.KeepHours(owner, HoursOf(business));
            }
            // Its till's seed at its first opening (B.3, D4): a faucet the ledger names; and its shelf's table (B.4, D5)
            if (!opened.Seeded)
            {
                ushort seed = (host?.Economy?.Business ?? BusinessTuning.Default).TillSeed;
                opened.Account = LayOutShelf(business, opened.Account, host?.Economy ?? EconomyTuning.Default).WithTreasury(opened.Account.TreasuryGold + seed);
                opened.Seeded = true;
                host?.EconomyLedger?.RecordFaucet(seed, SeedFaucetName);
            }
            SimLog.Economy.ZLogInformation($"{SimLog.Agent(owner)} owns the {BuildingTable.Get(_map.Buildings[opened.Building].Kind).Word} now, its till holding {opened.Account.TreasuryGold}g");
            return true;
        }

        /// <summary>
        /// A business's shelf (B.4, D5), laid out at its first opening: what its venue serves and its stations make, sold at the session's
        /// terms (<see cref="ItemTerms.StallPrice"/>: ale 4g, stew 10g, D11; the stall trades neither), and what its stations make from,
        /// held but neither bought nor sold (the owner buys it from the stall). Empty to start.
        /// </summary>
        private TradeStallData LayOutShelf(int business, TradeStallData account, EconomyTuning economy)
        {
            for (int v = 0; v < _map.Venues.Count; v++)
            {
                if (IndexOfVenue(v) != business) continue;
                for (int a = 1; a < Simpiens.Simulation.Life.ActivityTable.Capacity; a++)
                {
                    var row = Simpiens.Simulation.Life.ActivityTable.Get((Simpiens.Simulation.Life.Activity)a);
                    if (row == null || row.Cost == ItemType.None || !_map.Venues[v].Offers((Simpiens.Simulation.Life.Activity)a)) continue;
                    account = Sell(account, row.Cost, economy);
                }
            }
            for (int s = 0; s < _map.Stations.Count; s++)
            {
                if (IndexOfStation(s) != business) continue;
                var recipes = RecipeBook.At(_map.Stations[s].Kind);
                for (int r = 0; r < recipes.Count; r++)
                {
                    account = Sell(account, recipes[r].Output, economy);
                    for (int i = 0; i < recipes[r].InputCount; i++)
                    {
                        var input = recipes[r].GetInput(i).Item;
                        if (!account.Trades(input)) account = account.WithGood(new StallGood(input, StallRole.None, 0, 0));
                    }
                }
            }
            return account;
        }

        private static TradeStallData Sell(TradeStallData account, ItemType item, EconomyTuning economy) =>
            account.Trades(item) ? account : account.WithGood(new StallGood(item, StallRole.Sells, economy.Terms(item).StallPrice, 0));

        /// <summary>
        /// When its makers' hours begin, each day (B.4, D5; D.2), the owner buys from the stall what its stations make from: for each built station of the
        /// business with an order, the inputs for the makes that bring its shelf to the order's keep level, less what the shelf holds,
        /// as far as the stall holds them and the till pays. A good the stall sells is bought at its price; one it only buys (herbs)
        /// at its buy price and the business's margin (<see cref="BusinessTuning.InputMarginPercent"/>). Gold moves from the till to the
        /// stall's treasury, both among the ledger's holders. Returns the gold paid.
        /// </summary>
        public uint BuyInputs(IWorkshopHost host, WorkshopService workshops, int business)
        {
            if (host?.ActiveStalls == null || host.ActiveStalls.Count == 0 || workshops == null || (uint)business >= (uint)_businesses.Length) return 0;
            ref var shop = ref _businesses[business];
            var account = shop.Account;
            // What its stations need, input by input, over all of them first: no station counts another's purchase as its own
            System.Span<int> need = stackalloc int[256];
            need.Clear();
            for (int s = 0; s < workshops.Count; s++)
            {
                var station = workshops[s];
                if (IndexOfStation(s) != business || !station.Built || !station.HasOrder) continue;
                var recipe = RecipeBook.For(station.Order);
                if (recipe == null || recipe.OutputCount == 0) continue;
                int shortfall = WorkshopRules.KeepLevel(host.Economy, station.Order) - account.StockOf(station.Order);
                if (shortfall <= 0) continue;
                int makes = (shortfall + recipe.OutputCount - 1) / recipe.OutputCount;
                for (int i = 0; i < recipe.InputCount; i++) need[(byte)recipe.GetInput(i).Item] += makes * recipe.GetInput(i).Count;
            }
            var stall = host.ActiveStalls[0];
            int margin = (host.Economy?.Business ?? BusinessTuning.Default).InputMarginPercent;
            uint paid = 0;
            for (int item = 0; item < need.Length; item++)
            {
                var input = (ItemType)item;
                int want = need[item] - account.StockOf(input);
                if (want <= 0 || !account.Trades(input) || !stall.TryGetGood(input, out var good)) continue;
                uint price = good.Role == StallRole.Sells ? good.Price : (uint)((good.Price * (100 + margin) + 99) / 100);
                if (price == 0) continue;
                int units = System.Math.Min(want, System.Math.Min(good.Stock, (int)(account.TreasuryGold / price)));
                if (units <= 0) continue;
                uint cost = (uint)units * price;
                stall = stall.WithStock(input, (ushort)(good.Stock - units)).WithTreasury(stall.TreasuryGold + cost);
                account = account.WithStock(input, (ushort)(account.StockOf(input) + units)).WithTreasury(account.TreasuryGold - cost);
                paid += cost;
                SimLog.Economy.ZLogInformation($"{SimLog.Agent(shop.Owner)} bought {units} {ItemCatalog.NameOf(input)} from the stall for {cost}g");
            }
            if (paid == 0) return 0;
            host.UpdateStall(stall);
            shop.Account = account;
            return paid;
        }

        /// <summary>The sink a business's builds are paid into from its till (S.3, D6; M.1: apart from the player's Construction).</summary>
        public const string ConstructionSinkName = "BusinessConstruction";

        /// <summary>The faucet a business's till is seeded from at its first opening (B.3, D4).</summary>
        public const string SeedFaucetName = "BusinessSeed";

        /// <summary>
        /// Once a tick on the main thread (B.3, D4; B.4, D5; S.3, D6, D7): each game hour its owner hires and builds; at the start of a business's hours it buys its stations' inputs; at the end of its hours it pays its staff, and (the first tick of a block outside them after one
        /// inside), its owner takes what the till holds past the reserve into its purse, once a day (<see cref="BusinessState.ProfitDay"/>).
        /// A transfer: the ledger counts it with the wages (<see cref="StallPayment.OwnerProfit"/>).
        /// </summary>
        public void Tick(IWorkshopHost host, WorkshopService workshops, IReadOnlyList<WorldEntity> entities, uint tick)
        {
            if (_orders.Count > 0)
            {
                Expire(tick, PatienceTicks(host?.Economy));
                AssignOrders(host, workshops, tick);
            }
            if (tick % DayClock.TicksPerHour == 0)
            {
                Invest(host, workshops, tick);
                HireStaff(host, workshops, entities, tick);
            }
            if (tick == 0 || tick % ShiftBlocks.TicksEach != 0) return;
            for (int b = 0; b < _businesses.Length; b++)
            {
                ref var business = ref _businesses[b];
                byte hours = HoursOf(b);
                if (!business.IsOwned || hours == 0) continue;
                // When its makers' hours begin (its cook's, one block before its own: 14:00), the owner buys what its stations make from
                // (B.4, D5; D.2: at its own opening the caravan's visit, the same tick and first, had bought the stall's herbs away)
                byte makers = ShiftBlocks.Earlier(hours);
                if (ShiftBlocks.Covers(makers, tick) && !ShiftBlocks.Covers(makers, tick - 1)) BuyInputs(host, workshops, b);
                if (ShiftBlocks.Covers(hours, tick) || !ShiftBlocks.Covers(hours, tick - 1)) continue;
                ushort day = (ushort)System.Math.Min(ushort.MaxValue, DayClock.Day(tick));
                if (business.ProfitDay == day) continue;
                business.ProfitDay = day;
                // Its closing: its staff's wages from the till (S.3, D7), then the owner's takings
                if (workshops != null) business.Account = workshops.PayStaff(host, business.Owner, business.Account, tick);
                TakeProfit(host, workshops, b, tick);
            }
        }

        /// <summary>
        /// Once a game hour (Epic PLACES plan 3, S.2, D7), each open business's owner, there and on its feet, hires for one of its stations
        /// that takes a hand and has room in its crew (in the map's order: a server at the bar beside it, a cook once the kitchen stands):
        /// the resident who likes the owner best (trust and warmth; the first in the entities' order on a tie) among those who would take
        /// the work from it at their asking wage, with the hours its station keeps (<see cref="StaffHours"/>), while its till holds a day's
        /// wages for the hand (<see cref="DaysWages"/>). One hire a business an hour.
        /// </summary>
        public void HireStaff(IWorkshopHost host, WorkshopService workshops, IReadOnlyList<WorldEntity> entities, uint tick)
        {
            if (host == null || workshops == null || entities == null) return;
            for (int b = 0; b < _businesses.Length; b++)
            {
                var owner = _businesses[b].Owner;
                if (owner == default || !host.TryGetCrawler(owner, out var keeper) || keeper == null || keeper.HasLeft || keeper.IsDowned) continue;
                for (int s = 0; s < workshops.Count; s++)
                {
                    if (IndexOfStation(s) != b || !workshops[s].Built) continue;
                    var row = StationTable.Get(workshops[s].Kind);
                    if (row.Worker != StationWorker.Artisan || workshops.CrewAt(s) >= row.Crew) continue;
                    AgentState best = null;
                    int bestLiking = int.MinValue;
                    for (int i = 0; i < entities.Count; i++)
                    {
                        var crawler = entities[i]?.Agent;
                        if (crawler == null || crawler.AgentId == owner) continue;
                        if (workshops.CanHire(host, crawler.AgentId, s, WorkshopService.AskingWage(host, crawler), tick, employer: owner) != WorkshopRules.Check.Ok) continue;
                        var affinity = crawler.Memory != null ? crawler.Memory.GetAffinity(owner, tick) : default;
                        int liking = affinity.Trust + affinity.Warmth;
                        if (liking <= bestLiking) continue;
                        bestLiking = liking;
                        best = crawler;
                    }
                    if (best == null) continue;
                    if (_businesses[b].Account.TreasuryGold < DaysWages(host, WorkshopService.AskingWage(host, best))) break; // it can't pay a hand yet
                    if (workshops.Hire(host, best.AgentId, s, WorkshopService.AskingWage(host, best), tick, employer: owner) == WorkshopRules.Check.Ok)
                        workshops.KeepHours(best.AgentId, StaffHours(b, s));
                    break; // one hire a business an hour
                }
            }
        }

        /// <summary>A day's wages at <paramref name="wage"/> (S.2): what a till holds before its owner hires at it. A business pays once a day, at its closing (S.3, D7).</summary>
        public static uint DaysWages(IWorkshopHost host, ushort wage) => wage;

        /// <summary>
        /// The hours a business's hand keeps at the station at <paramref name="station"/> (S.2, D7): the business's own at the station that
        /// serves (the server beside the owner); one block earlier at one that makes (a cook, the hours before and into the evening).
        /// </summary>
        public byte StaffHours(int business, int station)
        {
            byte hours = HoursOf(business);
            return _map != null && (uint)station < (uint)_map.Stations.Count && StationTable.Get(_map.Stations[station].Kind).Work == StationWork.Serve
                ? hours : ShiftBlocks.Earlier(hours);
        }

        /// <summary>
        /// Once a game hour (S.3, D6), each open business's owner, there and on its feet, builds the first of its stations that doesn't stand
        /// (in the map's order: the kitchen, then the barrel) when the till holds its price and the reserve, paid into the
        /// <see cref="ConstructionSinkName"/> sink (apart from the player's <see cref="WorkshopService.ConstructionSinkName"/>, so the ledger tells
        /// the two apart); one build a business an hour. And every station
        /// of its that makes and has no order is ordered to keep its shelf stocked (its first recipe, <see cref="WorkshopRules.KeepStocked"/>).
        /// </summary>
        public void Invest(IWorkshopHost host, WorkshopService workshops, uint tick)
        {
            if (host == null || workshops == null) return;
            var tuning = host.Economy?.Workshops ?? WorkshopTuning.Default;
            uint reserve = (host.Economy?.Business ?? BusinessTuning.Default).Reserve;
            for (int b = 0; b < _businesses.Length; b++)
            {
                ref var business = ref _businesses[b];
                if (!business.IsOwned || !host.TryGetCrawler(business.Owner, out var owner) || owner == null || owner.HasLeft || owner.IsDowned) continue;
                int next = NextBuild(workshops, b);
                if (next >= 0)
                {
                    uint cost = tuning.CostOf(workshops[next].Kind);
                    if (business.Account.TreasuryGold >= cost + reserve)
                    {
                        business.Account = business.Account.WithTreasury(business.Account.TreasuryGold - cost);
                        host.EconomyLedger?.RecordSink(cost, ConstructionSinkName);
                        workshops.Raise(next);
                        SimLog.Economy.ZLogInformation($"{SimLog.Agent(business.Owner)} built the {StationTable.Get(workshops[next].Kind).Word} for {cost}g from its till ({business.Account.TreasuryGold}g left)");
                        host.ChronicleService?.RecordEvent(new Simpiens.Narrative.ChronicleEvent(Simpiens.Narrative.ChronicleEventType.StationBuilt, default, business.Owner,
                            host.GetSectorForPosition(_map.Stations[next].Position), tick, Simpiens.Narrative.ChronicleIntensity.Notable, (byte)workshops[next].Kind));
                    }
                }
                for (int s = 0; s < workshops.Count; s++)
                {
                    if (IndexOfStation(s) != b || !workshops[s].Built || workshops[s].HasOrder) continue;
                    var recipes = RecipeBook.At(workshops[s].Kind);
                    if (recipes.Count > 0) workshops.SetOrder(host, s, recipes[0].Output, WorkshopRules.KeepStocked);
                }
            }
        }

        /// <summary>The first of a business's stations that doesn't stand and costs something to build, in the map's order; -1 for none.</summary>
        private int NextBuild(WorkshopService workshops, int business)
        {
            for (int s = 0; s < workshops.Count; s++)
                if (IndexOfStation(s) == business && !workshops[s].Built) return s;
            return -1;
        }

        /// <summary>
        /// The owner of the business at <paramref name="index"/> takes what its till holds past the reserve; the gold taken. While one of its
        /// stations waits to be built it saves toward it (S.3, D6): the reserve and its price stay in the till.
        /// </summary>
        public uint TakeProfit(IWorkshopHost host, WorkshopService workshops, int index, uint tick)
        {
            ref var business = ref _businesses[index];
            uint reserve = (host?.Economy?.Business ?? BusinessTuning.Default).Reserve;
            int next = workshops != null ? NextBuild(workshops, index) : -1;
            if (next >= 0) reserve += (host.Economy?.Workshops ?? WorkshopTuning.Default).CostOf(workshops[next].Kind);
            if (!business.IsOwned || business.Account.TreasuryGold <= reserve || host == null || !host.TryGetCrawler(business.Owner, out var owner) || owner?.Inventory == null) return 0;
            uint takings = business.Account.TreasuryGold - reserve;
            var account = business.Account;
            if (host.EconomyLedger != null) host.EconomyLedger.TryPayFromStall(account.StallEntityId, ref account, owner.Inventory, takings, StallPayment.OwnerProfit);
            else
            {
                account = account.WithTreasury(account.TreasuryGold - takings);
                owner.Inventory.AddGold((int)takings);
            }
            business.Account = account;
            SimLog.Economy.ZLogInformation($"{SimLog.Agent(business.Owner)} took {takings}g of the day's takings, leaving {account.TreasuryGold}g in the till");
            return takings;
        }

        /// <summary>
        /// <paramref name="owner"/> leaves the outpost, by the Road Gate or by dying (D3): its business passes to the staff member it liked
        /// best (warmth and trust; the first hired on a tie), who keeps its own station as its own hand, every other contract and the crew
        /// following; with no staff the business closes, its crew disbanded, until the next morning's draw. Called before the owner lets
        /// go of its groups and contracts.
        /// </summary>
        public void OwnerLeaving(IWorkshopHost host, WorkshopService workshops, EntityId owner, uint tick)
        {
            int b = IndexOfOwner(owner);
            if (b < 0) return;
            AgentState departing = null;
            host?.TryGetCrawler(owner, out departing);
            EntityId heir = default;
            int best = int.MinValue;
            if (workshops != null)
            {
                for (int i = 0; i < workshops.Artisans.Count; i++)
                {
                    var contract = workshops.Artisans[i];
                    if (contract.ForPatron || contract.Employer != owner || contract.OwnHand) continue;
                    var affinity = departing?.Memory != null ? departing.Memory.GetAffinity(contract.CrawlerId, tick) : default;
                    int score = affinity.Warmth + affinity.Trust;
                    if (score > best)
                    {
                        best = score;
                        heir = contract.CrawlerId;
                    }
                }
                workshops.HandOver(host, owner, heir);
            }
            _businesses[b].Owner = heir;
            string word = BuildingTable.Get(_map.Buildings[_businesses[b].Building].Kind).Word;
            if (heir != default) SimLog.Economy.ZLogInformation($"The {word} passed from {SimLog.Agent(owner)} to {SimLog.Agent(heir)}");
            else SimLog.Economy.ZLogInformation($"The {word} closed: {SimLog.Agent(owner)} left it to nobody");
        }

        /// <summary>Gold in every business's till: the ledger's conservation counts it beside the stalls' treasuries (D4).</summary>
        public uint TotalTill
        {
            get
            {
                uint total = 0;
                for (int i = 0; i < _businesses.Length; i++) total += _businesses[i].Account.TreasuryGold;
                return total;
            }
        }

        public void CaptureTo(BusinessSave save)
        {
            if (save == null) throw new ArgumentNullException(nameof(save));
            save.Businesses = (BusinessState[])_businesses.Clone();
        }

        /// <summary>Puts a save's businesses back, matched to the map's by building; a save without the block leaves them afresh.</summary>
        public void RestoreFrom(BusinessSave save)
        {
            var map = _map;
            Reset();
            Follow(map);
            if (save?.Businesses == null) return;
            for (int s = 0; s < save.Businesses.Length; s++)
            {
                int i = IndexOfBuilding(save.Businesses[s].Building);
                if (i >= 0) _businesses[i] = save.Businesses[s];
            }
        }
    }
}
