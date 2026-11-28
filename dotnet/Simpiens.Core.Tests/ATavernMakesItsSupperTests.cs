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
    /// Epic PLACES plan 2's Definition of Done for the tavern hall's stations (D.2), live on the real outpost with nothing injected (the
    /// tavern player acts only through commands): over four game days the bar is built and kept, the kitchen built and its cook hired,
    /// the brew barrel built; the cook cooks stew from the stall's rations and herbs and the barrel brews ale by itself; suppers and
    /// ales are served at the hall's tables in the evening; once the barrel stands and the cook is hired, the caravan's wholesale for
    /// the tavern stops; and the days hold, the ledger balancing throughout.
    /// </summary>
    public class ATavernMakesItsSupperTests
    {
        private const long Horizon = 4 * DayClock.TicksPerDay;

        [Fact]
        public void ATavernMakesItsSupper()
        {
            ulong seed = ScenarioSeed.Or(5); // the tavern's seed (AnEveningAtTheTavern's), its hall's stations built and staffed by day 2
            var sim = LocalSimulation.Create(seed);
            sim.Respawn(OutpostSession.SessionId);
            var player = new TavernPlayer(sim, reserve: EconomySoak.TavernReserve);
            var watch = new OutpostWatch(sim);
            var workshops = sim.Simulation.Workshops;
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
            long bothWork = -1;
            uint wholesaleThen = 0;
            while (sim.Clock.CurrentTick < Horizon)
            {
                watch.Run(1);
                if (bothWork < 0 && player.CookHireTick >= 0 && player.BarrelBuiltTick >= 0 && workshops.ArtisanAt(kitchen) != default)
                {
                    bothWork = sim.Clock.CurrentTick;
                    wholesaleThen = sim.Simulation.EconomyLedger.GetSinkTotal(SupplyService.TavernSinkName);
                }
            }
            watch.Finish();
            uint wholesale = sim.Simulation.EconomyLedger.GetSinkTotal(SupplyService.TavernSinkName);
            string summary = $"seed {seed}: bar t{player.BuiltTick}, keeper t{player.HireTick}, kitchen t{player.KitchenBuiltTick}, cook t{player.CookHireTick}, barrel t{player.BarrelBuiltTick}; "
                + $"kitchen made {workshops[kitchen].Made}, barrel made {workshops[barrel].Made}; served {player.Served} ({player.Ales} ales, {player.Suppers} suppers; {eveningAles} and {eveningSuppers} in the evening); "
                + $"wholesale {wholesale}g ({wholesaleThen}g when both worked, t{bothWork})";
            TestContext.Current.TestOutputHelper?.WriteLine($"{summary}\n{watch.Report()}");

            Assert.True(player.BuiltTick >= 0 && player.HireTick >= 0, $"The bar is built and kept. {summary}");
            Assert.True(player.KitchenBuiltTick >= 0 && player.CookHireTick >= 0 && player.BarrelBuiltTick >= 0, $"The kitchen is built and its cook hired; the barrel is built. {summary}");
            Assert.True(workshops[kitchen].Made >= 2, $"The cook cooks stew from the stall's rations and herbs. {summary}");
            Assert.True(workshops[barrel].Made >= 2, $"The barrel brews ale by itself. {summary}");
            Assert.True(eveningSuppers >= 3 && eveningAles >= 3, $"Suppers and ales are served at the hall in the evening. {summary}");
            Assert.True(bothWork >= 0 && wholesale == wholesaleThen, $"Once both work, the caravan brings the tavern nothing. {summary}");
            Assert.Equal(0, watch.ConservationViolations);
            Assert.Equal(0, watch.IntentFaults);
            var failures = watch.DayFailures();
            Assert.True(failures.Count == 0, "The days failed:\n  " + string.Join("\n  ", failures));
        }
    }
}
