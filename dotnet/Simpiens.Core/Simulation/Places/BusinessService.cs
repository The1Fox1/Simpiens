using System;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Persistence;
using Simpiens.Simulation.World;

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
