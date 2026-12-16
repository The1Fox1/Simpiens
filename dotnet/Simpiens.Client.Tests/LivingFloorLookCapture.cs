using System;
using System.IO;
using Simpiens.Core.Session.Layouts;
using Simpiens.Presentation;
using Xunit;

namespace Simpiens.Client.Tests
{
    /// <summary>
    /// The look at the living floor's first zone (Epic PLACES plan 4, L.0), explicit: Floor 1 whole, the Ore Quarry close up and the
    /// square's worn paths and smoke, at noon and at night, in isometric from the running client; and the whole floor with every ground
    /// dressed (the review switch), a preview of pass 2 before its tuning. Written to <c>render-output/look-floor-*.png</c> for the
    /// producer. Nothing is compared.
    /// </summary>
    public class LivingFloorLookCapture
    {
        private const int Width = 1280, Height = 720;

        [Theory(Explicit = true)]
        [InlineData("look-floor-noon", 25, false, 0f, 0f, 0f)]
        [InlineData("look-floor-every-ground-noon", 25, true, 0f, 0f, 0f)]
        [InlineData("look-quarry-noon", 25, false, -18f, 0f, 0.42f)]
        [InlineData("look-quarry-night", 68, false, -18f, 0f, 0.42f)]
        [InlineData("look-square-noon", 25, false, -1f, -1f, 0.42f)]
        [InlineData("look-grove-every-ground-noon", 25, true, 16f, 2f, 0.42f)]
        [InlineData("look-garden-every-ground-noon", 25, true, 6f, 23f, 0.42f)]
        [InlineData("look-caves-every-ground-night", 68, true, 16f, -12f, 0.42f)]
        public void CaptureTheLivingFloor(string name, int frames, bool everyGround, float x, float y, float zoom)
        {
            var game = Offscreen.Start(new ClientOptions { View = ViewMode.Isometric, TicksPerUpdate = 100 }, frames: 0, width: Width, height: Height);
            game.World.Scene.DressEveryGround = everyGround;
            for (int i = 0; i < frames; i++) game.RunOneFrame();
            if (zoom > 0f)
            {
                var centre = new Vec2(x, y);
                game.World.Rig.ZoomAt(centre, zoom);
                game.World.Rig.Pan(centre - game.World.Rig.Position);
            }
            string output = Path.Combine(AppContext.BaseDirectory, "render-output");
            Directory.CreateDirectory(output);
            Png.Write(Path.Combine(output, name + ".png"), Width, Height, FrameCapture.CaptureMap(game, Width, Height));
            File.WriteAllText(Path.Combine(output, name + ".txt"), $"tick {game.Session.Frames.Current.Tick}, every ground dressed: {everyGround}\n");
        }

        /// <summary>
        /// Floor 1 zone by zone at noon and at night (Epic PLACES plan 4, L.8), explicit: the whole floor and close-ups of every zone
        /// at noon (25 frames) and at night (68 frames), with all zones revealed when inspecting the uncharted frontier.
        /// </summary>
        [Theory(Explicit = true)]
        [InlineData("floor-noon", 25, false, 0f, 0f, 0f)]
        [InlineData("floor-revealed-noon", 25, true, 0f, 0f, 0f)]
        [InlineData("floor-night", 68, false, 0f, 0f, 0f)]
        [InlineData("square-noon", 25, false, 0f, 1f, 0.42f)]
        [InlineData("square-night", 68, false, 0f, 1f, 0.42f)]
        [InlineData("garden-noon", 25, false, 6f, 23f, 0.42f)]
        [InlineData("garden-night", 68, false, 6f, 23f, 0.42f)]
        [InlineData("quarry-seam-noon", 25, true, -18f, 6f, 0.42f)]
        [InlineData("quarry-seam-night", 68, true, -18f, 6f, 0.42f)]
        [InlineData("grove-overgrowth-noon", 25, true, 16f, 6f, 0.42f)]
        [InlineData("grove-overgrowth-night", 68, true, 16f, 6f, 0.42f)]
        [InlineData("sump-gallery-noon", 25, false, -16f, -15f, 0.42f)]
        [InlineData("sump-gallery-night", 68, false, -16f, -15f, 0.42f)]
        [InlineData("caves-noon", 25, false, 16f, -12f, 0.42f)]
        [InlineData("caves-night", 68, false, 16f, -12f, 0.42f)]
        [InlineData("gate-workshops-guild-noon", 25, false, 4f, -21f, 0.42f)]
        [InlineData("gate-workshops-guild-night", 68, false, 4f, -21f, 0.42f)]
        [InlineData("old-stair-noon", 25, true, -32f, 12f, 0.42f)]
        [InlineData("old-stair-night", 68, true, -32f, 12f, 0.42f)]
        public void CaptureFloorOneZoneByZone(string name, int frames, bool revealAll, float x, float y, float zoom)
        {
            var game = Offscreen.Start(new ClientOptions { View = ViewMode.Isometric, TicksPerUpdate = 100 }, frames: 0, width: Width, height: Height);
            if (revealAll)
                foreach (var sector in game.Session.Simulation.Host.Current.Map.Sectors)
                    game.Session.Simulation.Sectors.SetExplored(sector.Id, true);
            for (int i = 0; i < frames; i++) game.RunOneFrame();
            if (zoom > 0f)
            {
                var centre = new Vec2(x, y);
                game.World.Rig.ZoomAt(centre, zoom);
                game.World.Rig.Pan(centre - game.World.Rig.Position);
            }
            string output = Path.Combine(AppContext.BaseDirectory, "render-output");
            Directory.CreateDirectory(output);
            Png.Write(Path.Combine(output, "look-l8-" + name + ".png"), Width, Height, FrameCapture.CaptureMap(game, Width, Height));
            File.WriteAllText(Path.Combine(output, "look-l8-" + name + ".txt"), $"tick {game.Session.Frames.Current.Tick}, revealAll: {revealAll}\n");
        }
    }
}
