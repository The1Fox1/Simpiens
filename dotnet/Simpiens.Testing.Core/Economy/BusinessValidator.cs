using System;
using Simpiens.Core.Session.Layouts;
using Simpiens.Simulation;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Items;
using Simpiens.Simulation.Places;

namespace Simpiens.Testing.Economy
{
    /// <summary>
    /// The businesses (Epic PLACES plan 3, B.1, D2): the building table names which kinds are businesses (the tavern hall alone); the
    /// service lays one record out per business building of the loaded map, unowned, its account empty and never the market's; on Floor
    /// 1 the hall's bar, kitchen and barrel and the tavern's venue are its own, and the forge and the hearth's venue no business's; its
    /// owner is found by id; and the tills add up. Its block's round trip is SessionRestoreValidator's. Runs as a test (ValidatorTests).
    /// </summary>
    public class BusinessValidator
    {
        public void RunAllValidationTests()
        {
            TestLog.Log("[BusinessValidator] Beginning business validation...");
            ValidateTheTable();
            ValidateFloorOne();
            TestLog.Log("<color=green>[BusinessValidator] ALL 2 TESTS PASSED SUCCESSFULLY!</color>");
        }

        private void ValidateTheTable()
        {
            foreach (BuildingKind kind in Enum.GetValues(typeof(BuildingKind)))
            {
                var row = BuildingTable.Get(kind);
                Assert(row.IsBusiness == (kind == BuildingKind.TavernHall), $"{kind} is {(row.IsBusiness ? "" : "not ")}a business, as the table means.");
                if (row.IsBusiness) Assert(row.CanHost(StationKind.Bar), $"A business ({kind}) hosts the station that serves its venue.");
            }
            TestLog.Log("[PASS] Test 1: the tavern hall alone is a business, and it hosts its bar.");
        }

        private void ValidateFloorOne()
        {
            var map = Floor1Layout.Definition;
            var businesses = new BusinessService().Follow(map);
            Assert(businesses.Count == 1, $"Floor 1 has one business (found {businesses.Count}).");
            var hall = businesses[0];
            Assert(map.Buildings[hall.Building].Key == Floor1Layout.TavernHall, "Floor 1's business is the tavern hall.");
            Assert(!hall.IsOwned && hall.Account.TreasuryGold == 0, "A business starts unowned, its till empty.");
            Assert(hall.Account.StallEntityId == BusinessService.AccountId(hall.Building) && hall.Account.StallEntityId != default, "Its account has the building's fixed id.");
            for (int b = 0; b < map.Buildings.Count; b++)
                Assert((businesses.IndexOfBuilding(b) >= 0) == BuildingTable.Get(map.Buildings[b].Kind).IsBusiness, $"{map.Buildings[b].Key} is a business only if its kind is.");
            for (int s = 0; s < map.Stations.Count; s++)
            {
                string key = map.Stations[s].Key;
                bool hallStation = key == Floor1Layout.Bar || key == Floor1Layout.Kitchen || key == Floor1Layout.BrewBarrel;
                Assert((businesses.IndexOfStation(s) == 0) == hallStation && (hallStation || businesses.IndexOfStation(s) < 0), $"{key} is {(hallStation ? "" : "not ")}the hall's.");
            }
            for (int v = 0; v < map.Venues.Count; v++)
            {
                bool tavern = map.Venues[v].Key == Floor1Layout.TavernVenue;
                Assert((businesses.IndexOfVenue(v) == 0) == tavern && (tavern || businesses.IndexOfVenue(v) < 0), $"{map.Venues[v].Key} is {(tavern ? "" : "not ")}the hall's venue.");
            }
            Assert(businesses.IndexOfOwner(default) < 0 && businesses.IndexOfOwner(new EntityId(1u, 0u, 0u, 1u)) < 0, "Nobody owns an unowned business.");
            var owner = new EntityId(1u, 0u, 0u, 4u);
            businesses.At(0).Owner = owner;
            businesses.At(0).Account = businesses[0].Account.WithTreasury(75);
            Assert(businesses.IndexOfOwner(owner) == 0 && businesses[0].IsOwned && businesses.TotalTill == 75, "An owner is found by its id, and the tills add up.");
            var market = new Market();
            Assert(!market.TryGetStall(hall.Account.StallEntityId, out _), "A business's account is never the market's.");
            businesses.Reset();
            Assert(businesses.Count == 0 && businesses.Follow(map).Count == 1 && !businesses[0].IsOwned, "A reset forgets the businesses; following the map again lays them out afresh.");
            TestLog.Log("[PASS] Test 2: Floor 1's tavern hall is its one business, with its stations, its venue, its owner and its till.");
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new Exception($"[BusinessValidator] FAILED: {message}");
        }
    }
}
