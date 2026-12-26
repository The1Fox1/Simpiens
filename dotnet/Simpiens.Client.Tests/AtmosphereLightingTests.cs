using System;
using System.Linq;
using Simpiens.Core.Session;
using Simpiens.Hosting;
using Simpiens.Presentation;
using Simpiens.Simulation;
using Simpiens.Simulation.Items;
using Xunit;

namespace Simpiens.Client.Tests
{
    public class AtmosphereLightingTests
    {
        [Fact]
        public void AmbientCurveFollowsTimeOfDay()
        {
            Assert.Equal(NightTint.DayAmbient, NightTint.AmbientAt(DayClock.Hours(6)));   // 12:00 noon
            Assert.Equal(NightTint.DuskAmbient, NightTint.Ambient(19 * 60 + 30));         // 19:30 dusk peak
            Assert.Equal(NightTint.NightAmbient, NightTint.AmbientAt(DayClock.Hours(16))); // 22:00 night
            Assert.Equal(NightTint.NightAmbient, NightTint.AmbientAt(DayClock.Hours(18))); // 00:00 midnight
            Assert.Equal(NightTint.DawnAmbient, NightTint.Ambient(5 * 60 + 30));           // 05:30 dawn peak

            Assert.True(NightTint.NightAmbient.B > NightTint.NightAmbient.R, "Night ambient leans cool indigo.");
            Assert.True(NightTint.DuskAmbient.R > NightTint.DuskAmbient.B, "Dusk ambient leans warm golden-peach.");
        }

        [Fact]
        public void FirelightFlickerAndStationLightsHoldContracts()
        {
            var pos = new Vec2(3.5f, -2.0f);
            Assert.Equal(1f, NightLights.Flicker(pos, 0f));
            Assert.Equal(1f, NightLights.Flicker(pos, -1f));

            float min = float.MaxValue, max = float.MinValue;
            for (int i = 1; i <= 60; i++)
            {
                float f = NightLights.Flicker(pos, i * 0.1f);
                if (f < min) min = f;
                if (f > max) max = f;
            }
            Assert.True(min < 1f && max > 1f, "Firelight oscillates around 1.0 over time.");
            Assert.InRange(min, 0.90f, 1.0f);
            Assert.InRange(max, 1.0f, 1.10f);

            Assert.True(NightLights.TryOfStation(StationKind.Bar, built: true, lit: false, out _, out _, out bool barFlickers) && barFlickers);
            Assert.False(NightLights.TryOfStation(StationKind.Forge, built: true, lit: false, out _, out _, out _));
            Assert.True(NightLights.TryOfStation(StationKind.Forge, built: true, lit: true, out float forgeR, out var forgeCol, out bool forgeFlickers));
            Assert.True(forgeR > 3f && forgeFlickers && forgeCol.Equals(NightLights.Ember));
            Assert.False(NightLights.TryOfStation(StationKind.Still, built: true, lit: false, out _, out _, out _));
            Assert.True(NightLights.TryOfStation(StationKind.Still, built: true, lit: true, out float stillR, out var stillCol, out bool stillFlickers));
            Assert.True(stillR > 2f && stillFlickers && stillCol.Equals(NightLights.StillGlow));
        }

        [Fact]
        public void WorldSceneExposesNightLightingAndEmissivesAtNightOnly()
        {
            using var sim = LocalSimulation.Create(SimulationSettings.DefaultSeed);
            sim.Respawn(OutpostSession.SessionId);
            var map = sim.Host.Current.Map;
            var scene = new WorldScene { Mode = ViewMode.Isometric };

            scene.Build(map, TestFrames.Of(sim, DayClock.Hours(6)), 0f);
            Assert.False(scene.HasNightLighting);
            Assert.Equal(NightTint.DayAmbient, scene.NightAmbient);
            Assert.DoesNotContain(Enumerable.Range(0, scene.Items.Count), i => DrawSortKey.Role(scene.Items[i].SortKey) == DrawRole.Emissive);

            scene.Build(map, TestFrames.Of(sim, DayClock.Hours(16)), 0f);
            Assert.True(scene.HasNightLighting);
            Assert.Equal(NightTint.NightAmbient, scene.NightAmbient);
            Assert.Contains(Enumerable.Range(0, scene.Items.Count), i => DrawSortKey.Role(scene.Items[i].SortKey) == DrawRole.Emissive);
        }

        [Fact]
        public void MultiplicativeNightRenderIlluminatesHearthAndAllocatesNothing()
        {
            const int width = 1280, height = 720;
            var game = Offscreen.Start(new ClientOptions { View = ViewMode.Isometric, TicksPerUpdate = 100 }, frames: 68, width: width, height: height);
            Assert.Equal(1f, NightTint.DarknessAt(game.Session.Frames.Current.Tick));

            byte[] pixels = FrameCapture.CaptureMap(game, width, height);
            var view = game.World.View;
            var map = game.Session.Simulation.Host.Current.Map;
            var frame = game.Session.Frames.Current;
            Vec2 hearthPos = default;
            for (int i = 0; i < frame.Count; i++)
                if (frame[i].Type == Simpiens.Simulation.Spatial.EntityType.Anchor) { hearthPos = frame[i].Position; break; }
            var hearthAt = view.WorldToScreen(hearthPos + new Vec2(0.8f, 0f));
            // Unlit charted floor well away from the hearth and lantern pools, inside the 1:1 tactical viewport
            var darkCornerAt = view.WorldToScreen(map.Labels.First(l => l.Text == "The Sump").Position + new Vec2(-2f, -1f));

            (int r, int g, int b) SampleRegion(Vec2 pt)
            {
                int cx = Math.Clamp((int)pt.X, 6, width - 7);
                int cy = Math.Clamp((int)pt.Y, 6, height - 7);
                long rs = 0, gs = 0, bs = 0;
                int count = 0;
                for (int y = cy - 4; y <= cy + 4; y++)
                {
                    for (int x = cx - 4; x <= cx + 4; x++)
                    {
                        int idx = (y * width + x) * 4;
                        rs += pixels[idx];
                        gs += pixels[idx + 1];
                        bs += pixels[idx + 2];
                        count++;
                    }
                }
                return ((int)(rs / count), (int)(gs / count), (int)(bs / count));
            }

            var hearthRgb = SampleRegion(hearthAt);
            var darkRgb = SampleRegion(darkCornerAt);
            int hearthLuma = hearthRgb.r + hearthRgb.g + hearthRgb.b;
            int darkLuma = darkRgb.r + darkRgb.g + darkRgb.b;

            Assert.True(hearthRgb.r > hearthRgb.b, $"Lit square should lean warm red/gold ({hearthRgb.r},{hearthRgb.g},{hearthRgb.b}).");
            Assert.True(darkRgb.b >= darkRgb.r, $"Unlit night should lean cool indigo ({darkRgb.r},{darkRgb.g},{darkRgb.b}).");
            Assert.True(hearthLuma > darkLuma + 40, $"Lit hearth area ({hearthLuma}) should clearly pop above unlit ambient ({darkLuma}).");

            // Steady-state night draw path with lightmap must allocate zero bytes per frame
            for (int i = 0; i < 5; i++) game.World.Draw(width, height);
            AllocationCheck.AssertZero(() =>
            {
                for (int i = 0; i < 100; i++) game.World.Draw(width, height);
            }, warmup: 1, context: "AtmosphereLighting Night Draw");
        }
    }
}
