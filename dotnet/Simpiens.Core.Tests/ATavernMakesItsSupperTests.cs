using System.Linq;
using Simpiens.Core.Session;
using Simpiens.Hosting;
using Simpiens.Simulation;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Items;
using Xunit;

namespace Simpiens.Core.Tests
{
    /// <summary>
    /// Epic PLACES plan 3's D.2 (plan 2's D.2 with no player), live on the real outpost with nothing injected: over four game days the
    /// innkeeper builds the kitchen and the brew barrel from its till (into BusinessConstruction, the stall's treasury untouched), and hires a
    /// cook; the cook cooks stew and the barrel brews ale from the tavern's own shelf; suppers and ales are served in the evening; once
    /// the barrel stands and the cook is hired, the caravan's wholesale for the tavern stops; and the days hold, the ledger balancing with
    /// the till throughout.
    /// </summary>
    public class ATavernMakesItsSupperTests
    {
        private const long Horizon = 4 * DayClock.TicksPerDay;

        [Fact]
        public void ATavernMakesItsSupper()
        {
            ulong seed = ScenarioSeed.Or(424242); // 3 until re-picked at Epic LIFE-2 Plan 1 (L4 topical talks); 5 until Epic PLACES plan 4 (The Winding Delve)
            using var sim = LocalSimulation.Create(seed);
            sim.Respawn(OutpostSession.SessionId);
            var manager = (SimulationManager)sim.Simulation;
            var watch = new OutpostWatch(sim);
            var workshops = manager.Workshops;
            var owner = manager.Businesses[0].Owner;
            int kitchen = workshops.IndexOf(StationKind.Kitchen), barrel = workshops.IndexOf(StationKind.BrewBarrel);
            Assert.True(kitchen >= 0 && barrel >= 0, "Floor 1's tavern hall has its kitchen and its barrel.");
            int eveningSuppers = 0, eveningAles = 0;
            sim.Simulation.Served += (crawler, item, price) =>
            {
                int hour = DayClock.HourOfDay(sim.Clock.CurrentTick);
                if (hour < 18 && hour >= 2) return; // the evening, 18:00 to 02:00
                if (item == ItemType.Stew) eveningSuppers++;
                else if (item == ItemType.Ale) eveningAles++;
            };
            long kitchenBuilt = -1, barrelBuilt = -1, cookHired = -1, bothWork = -1;
            uint wholesaleThen = 0;
            while (sim.Clock.CurrentTick < Horizon)
            {
                watch.Run(1);
                long now = sim.Clock.CurrentTick;
                if (kitchenBuilt < 0 && workshops[kitchen].Built) kitchenBuilt = now;
                if (barrelBuilt < 0 && workshops[barrel].Built) barrelBuilt = now;
                if (cookHired < 0 && workshops.ArtisanAt(kitchen) != default) cookHired = now;
                if (bothWork < 0 && barrelBuilt >= 0 && cookHired >= 0)
                {
                    bothWork = now;
                    wholesaleThen = manager.EconomyLedger.GetSinkTotal(SupplyService.TavernSinkName);
                }
            }
            watch.Finish();
            var ledger = manager.EconomyLedger;
            uint wholesale = ledger.GetSinkTotal(SupplyService.TavernSinkName);
            uint construction = ledger.GetSinkTotal(Simpiens.Simulation.Places.BusinessService.ConstructionSinkName);
            uint fitOut = (uint)(manager.Economy.Workshops.CostOf(StationKind.Kitchen) + manager.Economy.Workshops.CostOf(StationKind.BrewBarrel));
            string summary = $"seed {seed}: kitchen t{kitchenBuilt}, barrel t{barrelBuilt}, cook t{cookHired}; kitchen made {workshops[kitchen].Made}, barrel made {workshops[barrel].Made}; "
                + $"{eveningAles} ales and {eveningSuppers} suppers in the evening; construction {construction}g; wholesale {wholesale}g ({wholesaleThen}g when both worked, t{bothWork})";
            TestContext.Current.TestOutputHelper?.WriteLine($"{summary}\n{watch.Report()}");

            Assert.True(kitchenBuilt >= 0 && barrelBuilt >= 0 && construction == fitOut, $"The innkeeper built the kitchen and the barrel from its till. {summary}");
            Assert.True(workshops.TryGetContract(workshops.ArtisanAt(kitchen), out var cook) && cook.Employer == owner, $"It hired its cook. {summary}");
            Assert.True(workshops[kitchen].Made >= 1, $"The cook cooked stew from the tavern's shelf. {summary}");
            Assert.True(workshops[barrel].Made >= 2, $"The barrel brewed ale from the tavern's shelf. {summary}");
            Assert.True(eveningSuppers >= 3 && eveningAles >= 3, $"Suppers and ales were served in the evening. {summary}");
            Assert.True(bothWork >= 0 && wholesale == wholesaleThen, $"Once both worked, the caravan brought the tavern nothing. {summary}");
            Assert.Equal(0, watch.ConservationViolations);
            Assert.Equal(0, watch.IntentFaults);
            var failures = watch.DayFailures();
            Assert.True(failures.Count == 0, "The days failed:\n  " + string.Join("\n  ", failures));
        }
    }
}
