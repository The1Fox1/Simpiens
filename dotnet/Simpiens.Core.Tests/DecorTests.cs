using System.Linq;
using Simpiens.Core.Session;
using Simpiens.Hosting;
using Simpiens.Intervention;
using Simpiens.Simulation;
using Simpiens.Simulation.Persistence;
using Simpiens.Simulation.Places;
using Simpiens.Simulation.Spatial;
using Xunit;

namespace Simpiens.Core.Tests
{
    /// <summary>
    /// The player decorates the live outpost (Epic PLACES plan 4, E.5, D6): commands applied on the tick, the stall paying into the
    /// Decor sink, the beauty reaching the snapshot; a refusal changing nothing; and a save mid-session keeping the decor bought and
    /// the decor taken out, the world hash and the bytes the same across the load.
    /// </summary>
    public class DecorTests
    {
        [Fact]
        public void ThePlayerDecoratesTheTavernHall()
        {
            using var sim = Outpost();
            var map = sim.Host.Current.Map;
            int west = Slot(map, "tavern.decor.west"), corner = Slot(map, "tavern.decor.corner"), east = Slot(map, "tavern.decor.east");
            int tavern = map.DecorSlots[west].Building;
            var commands = (IPlayerInterventionService)sim.Services.GetService(typeof(IPlayerInterventionService));
            uint sinkBefore = sim.Simulation.EconomyLedger.GetSinkTotal(DecorService.SinkName);

            commands.QueueInfluence(InfluenceEvent.CreatePlaceDecor("Test", (byte)west, DecorKind.Trophy));
            commands.QueueInfluence(InfluenceEvent.CreatePlaceDecor("Test", (byte)corner, DecorKind.Plant));
            commands.QueueInfluence(InfluenceEvent.CreatePlaceDecor("Test", (byte)east, DecorKind.Torch));
            commands.QueueInfluence(InfluenceEvent.CreatePlaceDecor("Test", (byte)east, DecorKind.Lantern)); // taken: refused
            var watch = new OutpostWatch(sim);
            for (int t = 0; t < 3; t++)
            {
                sim.Step(1);
                watch.Observe();
            }
            Assert.Equal(0, watch.ConservationViolations); // the ledger balances: the stall's gold left as the Decor sink

            var decor = sim.Simulation.Decor;
            Assert.Equal(DecorKind.Trophy, decor.PieceIn(west));
            Assert.Equal(DecorKind.Plant, decor.PieceIn(corner));
            Assert.Equal(DecorKind.Torch, decor.PieceIn(east));
            var prices = sim.Simulation.Economy.Decor;
            uint spent = (uint)(prices.PriceOf(DecorKind.Trophy) + prices.PriceOf(DecorKind.Plant) + prices.PriceOf(DecorKind.Torch));
            Assert.Equal(spent, sim.Simulation.EconomyLedger.GetSinkTotal(DecorService.SinkName) - sinkBefore);
            Assert.True(decor.BeautyOf(tavern) >= PlaceRules.Pleasant, $"The tavern hall is pleasant ({decor.BeautyOf(tavern)}).");
            var snapshot = ((ISpatialPartition)sim.Services.GetService(typeof(ISpatialPartition))).GetActiveSnapshot();
            Assert.Equal(decor.BeautyOf(tavern), snapshot.BeautyOf(tavern));
        }

        [Fact]
        public void ALoadKeepsTheDecor()
        {
            using var sim = Outpost();
            var map = sim.Host.Current.Map;
            int west = Slot(map, "tavern.decor.west"), rug = Slot(map, "tavern.decor.rug");
            var commands = (IPlayerInterventionService)sim.Services.GetService(typeof(IPlayerInterventionService));
            commands.QueueInfluence(InfluenceEvent.CreatePlaceDecor("Test", (byte)west, DecorKind.Banner));
            commands.QueueInfluence(InfluenceEvent.CreateTakeOutDecor("Test", (byte)rug));
            sim.Step(3);
            long at = sim.Clock.CurrentTick;
            byte[] saved = SaveSerializer.Serialize(sim.Host.Capture());
            var savedHash = Simpiens.Testing.Environment.WorldStateHash.Capture(at, sim.Host, sim.Simulation, sim.Sectors, includeWork: false);

            commands.QueueInfluence(InfluenceEvent.CreateTakeOutDecor("Test", (byte)west)); // changed after the save
            sim.Step(1);
            Assert.Equal(DecorKind.None, sim.Simulation.Decor.PieceIn(west));

            Assert.True(sim.Host.TryRestore(SaveSerializer.Deserialize<SessionSave>(saved), out string refusal), refusal);
            Assert.Equal(DecorKind.Banner, sim.Simulation.Decor.PieceIn(west));
            Assert.Equal(DecorKind.None, sim.Simulation.Decor.PieceIn(rug));
            Assert.Equal(saved, SaveSerializer.Serialize(sim.Host.Capture()));
            var loadedHash = Simpiens.Testing.Environment.WorldStateHash.Capture(at, sim.Host, sim.Simulation, sim.Sectors, includeWork: false);
            Assert.True(savedHash.Total == loadedHash.Total, savedHash.DescribeDifference(loadedHash));

            // A save whose decor doesn't fit the map is refused before anything changes
            var odd = SaveSerializer.Deserialize<SessionSave>(saved);
            odd.Decor.Pieces[west] = (byte)DecorKind.Rug;
            Assert.False(sim.Host.TryRestore(odd, out string why));
            Assert.Contains("decor", why);
            Assert.Equal(DecorKind.Banner, sim.Simulation.Decor.PieceIn(west));
        }

        private static LocalSimulation Outpost()
        {
            var sim = LocalSimulation.Create(SimulationSettings.DefaultSeed);
            sim.Respawn(OutpostSession.SessionId);
            sim.Step(1);
            return sim;
        }

        private static int Slot(Simpiens.Simulation.World.MapDefinition map, string key) => map.DecorSlots.ToList().FindIndex(s => s.Key == key);
    }
}
