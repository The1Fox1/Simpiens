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

        public int Count => _businesses.Length;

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
        }

        /// <summary>A business's account id: not an entity's, never registered; fixed by its building, so a save's records match.</summary>
        public static EntityId AccountId(int building) => new EntityId(0xB051E55u, 0u, 0u, (uint)building + 1u);

        /// <summary>The business whose building is <paramref name="building"/>, or -1.</summary>
        public int IndexOfBuilding(int building)
        {
            for (int i = 0; i < _businesses.Length; i++) if (_businesses[i].Building == building) return i;
            return -1;
        }

        /// <summary>The business a station stands in (its stations are the business's own), or -1.</summary>
        public int IndexOfStation(int station)
        {
            if (_map == null || (uint)station >= (uint)_map.Stations.Count) return -1;
            int building = _map.BuildingAt(_map.Stations[station].Position);
            return building < 0 ? -1 : IndexOfBuilding(building);
        }

        /// <summary>The business a venue belongs to (its centre in the business's building), or -1.</summary>
        public int IndexOfVenue(int venue)
        {
            if (_map == null || (uint)venue >= (uint)_map.Venues.Count) return -1;
            int building = _map.BuildingAt(_map.Venues[venue].Position);
            return building < 0 ? -1 : IndexOfBuilding(building);
        }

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
            if (station >= 0 && workshops != null)
            {
                workshops.Raise(station);
                if (workshops.Hire(host, owner, station, 0, tick, employer: owner) != WorkshopRules.Check.Ok) return false;
                workshops.SetShifts(host, owner, HoursOf(business));
            }
            ref var opened = ref _businesses[business];
            opened.Owner = owner;
            // Its till's seed at its first opening (B.3, D4): a faucet the ledger names
            if (!opened.Seeded)
            {
                ushort seed = (host?.Economy?.Business ?? BusinessTuning.Default).TillSeed;
                opened.Account = opened.Account.WithTreasury(opened.Account.TreasuryGold + seed);
                opened.Seeded = true;
                host?.EconomyLedger?.RecordFaucet(seed, SeedFaucetName);
            }
            SimLog.Economy.ZLogInformation($"{SimLog.Agent(owner)} owns the {BuildingTable.Get(_map.Buildings[opened.Building].Kind).Word} now, its till holding {opened.Account.TreasuryGold}g");
            return true;
        }

        /// <summary>The faucet a business's till is seeded from at its first opening (B.3, D4).</summary>
        public const string SeedFaucetName = "BusinessSeed";

        /// <summary>
        /// Once a tick on the main thread (B.3, D4): at the end of a business's hours (the first tick of a block outside them after one
        /// inside), its owner takes what the till holds past the reserve into its purse, once a day (<see cref="BusinessState.ProfitDay"/>).
        /// A transfer: the ledger counts it with the wages (<see cref="StallPayment.OwnerProfit"/>).
        /// </summary>
        public void Tick(IWorkshopHost host, uint tick)
        {
            if (tick == 0 || tick % ShiftBlocks.TicksEach != 0) return;
            for (int b = 0; b < _businesses.Length; b++)
            {
                ref var business = ref _businesses[b];
                byte hours = HoursOf(b);
                if (!business.IsOwned || hours == 0 || ShiftBlocks.Covers(hours, tick) || !ShiftBlocks.Covers(hours, tick - 1)) continue;
                ushort day = (ushort)System.Math.Min(ushort.MaxValue, DayClock.Day(tick));
                if (business.ProfitDay == day) continue;
                business.ProfitDay = day;
                TakeProfit(host, b, tick);
            }
        }

        /// <summary>The owner of the business at <paramref name="index"/> takes what its till holds past the reserve; the gold taken.</summary>
        public uint TakeProfit(IWorkshopHost host, int index, uint tick)
        {
            ref var business = ref _businesses[index];
            uint reserve = (host?.Economy?.Business ?? BusinessTuning.Default).Reserve;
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
