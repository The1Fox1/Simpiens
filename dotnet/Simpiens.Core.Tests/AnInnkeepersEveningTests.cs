using System.Linq;
using Simpiens.Core.Session;
using Simpiens.Core.Session.Layouts;
using Simpiens.Hosting;
using Simpiens.Simulation;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Items;
using Simpiens.Simulation.Persistence;
using Simpiens.Simulation.Places;
using Simpiens.Simulation.World;
using Xunit;

namespace Simpiens.Core.Tests
{
    /// <summary>
    /// Epic PLACES plan 3's Definition of Done (D.1), live on the real outpost with no player at all: over three game days the tavern opens
    /// on night one, kept at its bar by its innkeeper; a server is hired and carries orders to the tables; patrons are served and pay the
    /// till; the staff's wages are paid from the till; the innkeeper takes its takings; the ledger balances with the till throughout and
    /// the days hold; and a save made while an order is carried loads byte for byte and plays on, the tavern still owned and kept.
    /// </summary>
    public class AnInnkeepersEveningTests
    {
        private const long Horizon = 3 * DayClock.TicksPerDay;

        /// <summary>The seed (plan 3's M.1 measures it): its innkeeper takes its takings within three days.</summary>
        private static readonly ulong Seed = ScenarioSeed.Or(3); // 5 until re-picked at Epic LIFE-2 Plan 2 (L5 live gifting moved server hire timing; seeds 3, 4, 7, 9, 424242 pass)

        [Fact]
        public void AnInnkeepersEvening()
        {
            var sim = LocalSimulation.Create(Seed);
            sim.Respawn(OutpostSession.SessionId);
            var manager = (SimulationManager)sim.Simulation;
            var watch = new OutpostWatch(sim);
            var businesses = manager.Businesses;
            var workshops = manager.Workshops;
            var map = sim.Host.Current.Map;
            int bar = workshops.IndexOf(StationKind.Bar);
            int venue = map.Venues.ToList().FindIndex(v => v.Key == Floor1Layout.TavernVenue);
            var owner = businesses[0].Owner;
            Assert.True(owner != default, "The tavern has its innkeeper from the start.");

            long openOnNightOne = -1, keptByOwner = -1, carried = -1, hired = -1;
            int served = 0;
            uint takings = 0;
            EntityId server = default;
            byte[] saved = null;
            sim.Simulation.Served += (crawler, item, price) => { served++; takings += price; };
            while (sim.Clock.CurrentTick < Horizon)
            {
                watch.Run(1);
                uint now = (uint)sim.Clock.CurrentTick;
                int hour = DayClock.HourOfDay(now);
                bool evening = hour >= 18 || hour < 2;
                if (openOnNightOne < 0 && evening && now < DayClock.TicksPerDay)
                {
                    ulong kept = workshops.KeptMask(manager, now);
                    if ((VenueRules.OpenMask(map, now, workshops.BuiltMask, kept) & (1u << venue)) != 0) openOnNightOne = now;
                }
                if (keptByOwner < 0 && evening && workshops.OrderFor(owner, now).AtStation(sim.Registry.GetEntity(owner).Position)) keptByOwner = now;
                if (server == default)
                {
                    server = workshops.Artisans.FirstOrDefault(c => c.StationIndex == bar && !c.OwnHand && c.Employer == owner).CrawlerId;
                    if (server != default) hired = now;
                }
                foreach (var order in businesses.Orders)
                {
                    if (order.State != OrderState.Carried) continue;
                    if (order.Server == server && server != default) { if (carried < 0) carried = now; }
                    if (saved == null && now > DayClock.TicksPerHour) saved = SaveSerializer.Serialize(sim.Host.Capture()); // a save mid-service
                }
            }
            watch.Finish();
            var flows = manager.EconomyLedger.Flows;
            string summary = $"seed {Seed}: open on night one t{openOnNightOne}, kept by its innkeeper t{keptByOwner}; server hired t{hired}, first carried t{carried}; "
                + $"served {served} for {takings}g; wages {flows.ArtisanWageGold}g; takings taken {flows.OwnerProfits}x {flows.OwnerProfitGold}g; till {businesses[0].Account.TreasuryGold}g";
            TestContext.Current.TestOutputHelper?.WriteLine($"{summary}\n{watch.Report()}");

            Assert.True(openOnNightOne >= 0, $"The tavern opened on night one. {summary}");
            Assert.True(keptByOwner >= 0, $"Its innkeeper kept its bar. {summary}");
            Assert.True(server != default && carried >= 0, $"A server was hired and carried orders to the tables. {summary}");
            Assert.True(served >= 5 && takings > 0, $"Patrons were served and paid the till. {summary}");
            Assert.True(flows.ArtisanWageGold > 0, $"Its staff's wages came from the till. {summary}");
            Assert.True(flows.OwnerProfitGold > 0, $"Its innkeeper took its takings. {summary}");
            Assert.Equal(0, watch.ConservationViolations);
            Assert.Equal(0, watch.IntentFaults);
            var failures = watch.DayFailures();
            Assert.True(failures.Count == 0, "The days failed:\n  " + string.Join("\n  ", failures));

            // The save made while an order was carried loads byte for byte and plays on, the tavern owned and kept
            Assert.True(saved != null, "A save was made mid-service.");
            using var loaded = LocalSimulation.Create(Seed);
            loaded.Respawn(OutpostSession.SessionId);
            Assert.True(loaded.Host.TryRestore(SaveSerializer.Deserialize<SessionSave>(saved), out string refusal), $"The save was refused: {refusal}");
            Assert.Equal(saved, SaveSerializer.Serialize(loaded.Host.Capture()));
            var reloaded = (SimulationManager)loaded.Simulation;
            Assert.Equal(owner, reloaded.Businesses[0].Owner);
            var afterWatch = new OutpostWatch(loaded);
            int servedAfter = 0;
            loaded.Simulation.Served += (crawler, item, price) => servedAfter++;
            long until = loaded.Clock.CurrentTick + 6 * DayClock.TicksPerHour;
            while (loaded.Clock.CurrentTick < until) afterWatch.Run(1);
            Assert.Equal(0, afterWatch.IntentFaults);
            Assert.Equal(0, afterWatch.ConservationViolations);
            Assert.True(reloaded.Businesses[0].Owner == owner && reloaded.Workshops.IsArtisan(owner), "Loaded, the tavern is still its innkeeper's.");
            Assert.True(servedAfter > 0 || reloaded.Businesses.Orders.Count > 0, $"And it plays on: orders placed and served after the load ({servedAfter} served).");
            sim.Dispose();
        }
    }
}
