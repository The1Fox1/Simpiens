using System;
using System.IO;
using System.Linq;
using Simpiens.Core.Session.Layouts;
using Simpiens.Intervention;
using Simpiens.Presentation;
using Simpiens.Simulation.Places;
using Xunit;

namespace Simpiens.Client.Tests
{
    /// <summary>
    /// The look at a decorated room at night (Epic PLACES plan 4, N.3), explicit: the tavern hall bare (its first pieces taken out) and
    /// decorated (its three empty slots filled: a trophy, a potted plant, a torch), at noon and at 22:00, close up in isometric, written
    /// to <c>render-output/look-tavern-*.png</c> for the producer. Nothing is compared.
    /// </summary>
    public class TavernLookCapture
    {
        private const int Width = 1280, Height = 720;

        [Theory(Explicit = true)]
        [InlineData(false, 25, "look-tavern-bare-noon")]
        [InlineData(true, 25, "look-tavern-decorated-noon")]
        [InlineData(false, 68, "look-tavern-bare-night")]
        [InlineData(true, 68, "look-tavern-decorated-night")]
        public void CaptureTheTavernHall(bool decorated, int frames, string name)
        {
            var game = Offscreen.Start(new ClientOptions { View = ViewMode.Isometric, TicksPerUpdate = 100 }, frames: 0, width: Width, height: Height);
            var sim = game.Session.Simulation;
            var map = sim.Host.Current.Map;
            int Slot(string key) => map.DecorSlots.ToList().FindIndex(s => s.Key == key);
            var commands = (IPlayerInterventionService)sim.Services.GetService(typeof(IPlayerInterventionService));
            if (decorated)
            {
                commands.QueueInfluence(InfluenceEvent.CreatePlaceDecor("Look", (byte)Slot("tavern.decor.west"), DecorKind.Trophy));
                commands.QueueInfluence(InfluenceEvent.CreatePlaceDecor("Look", (byte)Slot("tavern.decor.corner"), DecorKind.Plant));
                commands.QueueInfluence(InfluenceEvent.CreatePlaceDecor("Look", (byte)Slot("tavern.decor.east"), DecorKind.Torch));
            }
            else
            {
                foreach (var key in new[] { "tavern.decor.door", "tavern.decor.rug", "tavern.decor.north" })
                    commands.QueueInfluence(InfluenceEvent.CreateTakeOutDecor("Look", (byte)Slot(key)));
            }
            for (int i = 0; i < frames; i++) game.RunOneFrame();
            int tavern = map.DecorSlots[Slot("tavern.decor.west")].Building;
            var beauty = sim.Simulation.Decor.BeautyOf(tavern);
            var centre = Floor1Layout.TavernHallFootprint.Center;
            game.World.Rig.ZoomAt(centre, 0.45f);
            game.World.Rig.Pan(centre - game.World.Rig.Position);
            string output = Path.Combine(AppContext.BaseDirectory, "render-output");
            Directory.CreateDirectory(output);
            Png.Write(Path.Combine(output, name + ".png"), Width, Height, FrameCapture.CaptureMap(game, Width, Height));
            File.WriteAllText(Path.Combine(output, name + ".txt"), $"tick {game.Session.Frames.Current.Tick}, the tavern hall's beauty {beauty}\n");
        }
    }
}
