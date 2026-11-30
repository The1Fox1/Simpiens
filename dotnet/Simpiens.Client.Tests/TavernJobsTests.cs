using System.Linq;
using Simpiens.Core.Session;
using Simpiens.Hosting;
using Simpiens.Presentation;
using Simpiens.Presentation.Dashboard;
using Simpiens.Simulation;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Items;
using Xunit;

namespace Simpiens.Client.Tests
{
    /// <summary>
    /// The tavern's people in the player's words (Epic PLACES plan 3, L.1, D12), on the real outpost with nothing injected: its innkeeper
    /// reads "Innkeeper of the Tavern Hall" in the dossier, and its server "Server at the Tavern Hall" with its wage a closing on the
    /// groups line; and a server carrying an order to a table is captured carrying it, for the carried marker.
    /// </summary>
    public class TavernJobsTests
    {
        [Fact]
        public void TheTavernsPeopleSayWhatTheyDo()
        {
            using var sim = LocalSimulation.Create(SimulationSettings.DefaultSeed);
            sim.Respawn(OutpostSession.SessionId);
            var manager = (SimulationManager)sim.Simulation;
            var model = new DashboardModel(DashboardContext.From(sim.Services));
            var owner = manager.Businesses[0].Owner;
            Assert.True(owner != default, "The tavern has its innkeeper from the start.");
            model.SelectCrawler(owner);
            model.Refresh();
            Assert.EndsWith("Innkeeper of the Tavern Hall.", model.Dossier.Description);
            Assert.Equal("Innkeeper of the Tavern Hall", JobTexts.Of(manager, owner));

            // Its server, hired by the evening of the first day
            EntityId server = default;
            int bar = manager.Workshops.IndexOf(StationKind.Bar);
            for (long t = 0; t < DayClock.TicksPerDay && server == default; t += DayClock.TicksPerHour)
            {
                sim.Step(DayClock.TicksPerHour);
                server = manager.Workshops.Artisans.FirstOrDefault(c => c.StationIndex == bar && !c.OwnHand).CrawlerId;
            }
            Assert.True(server != default, "The innkeeper hires a server on the first day.");
            model.SelectCrawler(server);
            model.Refresh();
            Assert.EndsWith("Server at the Tavern Hall.", model.Dossier.Description);
            Assert.Contains("Server at the Tavern Hall, ", model.Dossier.Groups);
            Assert.Contains("g a closing", model.Dossier.Groups);

            // Within two evenings, a hand is seen carrying an order to a table
            ItemType carried = ItemType.None;
            for (long t = 0; t < 2 * DayClock.TicksPerDay && carried == ItemType.None; t++)
            {
                sim.Step(1);
                foreach (var contract in manager.Workshops.Artisans)
                {
                    var item = manager.Businesses.CarriedBy(contract.CrawlerId);
                    if (item == ItemType.None) continue;
                    var agent = sim.Host.CrawlerStates.First(s => s.AgentId == contract.CrawlerId);
                    Assert.Equal(item, WorldViewFrame.CarriedOf(agent, manager.Businesses));
                    carried = item;
                    break;
                }
            }
            Assert.True(carried == ItemType.Ale || carried == ItemType.Stew, $"A hand carries an ale or a stew to a table, and the frame shows it ({carried}).");
        }
    }
}
