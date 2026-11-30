using System.Linq;
using Simpiens.Core.Session;
using Simpiens.Hosting;
using Simpiens.Intervention;
using Simpiens.Presentation;
using Simpiens.Presentation.Art;
using Simpiens.Simulation;
using Simpiens.Simulation.Places;
using Xunit;

namespace Simpiens.Client.Tests
{
    /// <summary>
    /// The decor the player buys or takes out is what the scene draws (Epic PLACES plan 4, E.5): the frames carry the decor in place
    /// and each building's beauty, read from the simulation each tick; the scene draws a slot's piece from the frame, never the map's
    /// first piece once the decor was captured.
    /// </summary>
    public class DecorSceneTests
    {
        [Fact]
        public void TheSceneDrawsTheDecorInPlace()
        {
            using var sim = LocalSimulation.Create(SimulationSettings.DefaultSeed);
            sim.Respawn(OutpostSession.SessionId);
            var frames = new WorldViewFrames();
            frames.Follow(sim.Host, sim.Registry, sim.Sectors, sim.Clock, null, sim.Simulation);
            var map = sim.Host.Current.Map;
            int west = map.DecorSlots.ToList().FindIndex(s => s.Key == "tavern.decor.west");
            int door = map.DecorSlots.ToList().FindIndex(s => s.Key == "tavern.decor.door");
            var commands = (IPlayerInterventionService)sim.Services.GetService(typeof(IPlayerInterventionService));
            commands.QueueInfluence(InfluenceEvent.CreatePlaceDecor("Test", (byte)west, DecorKind.Trophy));
            commands.QueueInfluence(InfluenceEvent.CreateTakeOutDecor("Test", (byte)door));
            sim.Step(2);

            var frame = frames.Current;
            Assert.True(frame.KnowsDecor);
            Assert.Equal(DecorKind.Trophy, frame.DecorIn(west));
            Assert.Equal(DecorKind.None, frame.DecorIn(door));
            int tavern = map.DecorSlots[west].Building;
            Assert.Equal(sim.Simulation.Decor.BeautyOf(tavern), frame.BeautyOf(tavern));

            var scene = new WorldScene();
            scene.Build(map, frames, 0f);
            int trophy = SpriteSheets.World.IndexOf(DecorSprites.Trophy), lantern = SpriteSheets.World.IndexOf(DecorSprites.Lantern);
            var items = Enumerable.Range(0, scene.Items.Count).Select(i => scene.Items[i]).ToList();
            Assert.Contains(items, i => i.SpriteIndex == trophy && i.X == map.DecorSlots[west].Position.X && i.Y == map.DecorSlots[west].Position.Y);
            Assert.DoesNotContain(items, i => i.SpriteIndex == lantern && i.X == map.DecorSlots[door].Position.X && i.Y == map.DecorSlots[door].Position.Y);
            frames.Dispose();
        }
    }
}
