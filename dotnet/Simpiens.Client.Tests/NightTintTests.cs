using System.Linq;
using Simpiens.Core.Session;
using Simpiens.Hosting;
using Simpiens.Presentation;
using Simpiens.Simulation;
using Xunit;

namespace Simpiens.Client.Tests
{
    /// <summary>
    /// The night's tint (Epic PLACES plan 4, N.1, D7): none by day, deepening through dusk from 18:00 to 21:00, held through the night,
    /// lifting through dawn by 06:00; the scene's shade over the whole map at night, on its own layer under the map's text, and
    /// nothing at all by day, so every daytime picture is as before.
    /// </summary>
    public class NightTintTests
    {
        [Fact]
        public void TheTintFollowsTheHour()
        {
            Assert.Equal(360f, NightTint.MinuteOf(0));
            Assert.Equal(360f, NightTint.MinuteOf(DayClock.TicksPerDay));
            Assert.Equal(22 * 60f, NightTint.MinuteOf(DayClock.Hours(16)), 3);
            Assert.Equal(0f, NightTint.MinuteOf(DayClock.Hours(18)), 3); // midnight

            Assert.Equal(0f, NightTint.Darkness(12 * 60));
            Assert.Equal(0f, NightTint.Darkness(6 * 60));
            Assert.Equal(0f, NightTint.Darkness(18 * 60));
            Assert.Equal(0.5f, NightTint.Darkness(19 * 60 + 30), 3); // half through dusk
            Assert.Equal(1f, NightTint.Darkness(21 * 60));
            Assert.Equal(1f, NightTint.Darkness(0));
            Assert.Equal(1f, NightTint.Darkness(4 * 60 + 59));
            Assert.Equal(0.5f, NightTint.Darkness(5 * 60 + 30), 3); // half through dawn
            Assert.True(NightTint.Darkness(19 * 60) < NightTint.Darkness(20 * 60), "Dusk deepens.");
            Assert.True(NightTint.Darkness(5 * 60 + 10) > NightTint.Darkness(5 * 60 + 50), "Dawn lifts.");

            Assert.Equal(0, NightTint.ShadeAt(DayClock.Hours(6)).A); // noon
            Assert.Equal((byte)SimMath.RoundToInt(NightTint.MaxAlpha * 255f), NightTint.ShadeAt(DayClock.Hours(18)).A); // midnight
            Assert.True(NightTint.MaxAlpha <= 0.6f, "Light enough that crawlers and labels read.");
            Assert.True(RenderLayer.Night < RenderLayer.Labels && RenderLayer.Light < RenderLayer.Labels && RenderLayer.Night > RenderLayer.Selection, "Over the world, under the map's text.");
        }

        [Fact]
        public void TheSceneIsShadedOnlyAtNight()
        {
            using var sim = LocalSimulation.Create(SimulationSettings.DefaultSeed);
            sim.Respawn(OutpostSession.SessionId);
            var map = sim.Host.Current.Map;
            foreach (var view in new[] { ViewMode.TopDown, ViewMode.Isometric })
            {
                var scene = new WorldScene { Mode = view };
                scene.Build(map, TestFrames.Of(sim, DayClock.Hours(6)), 0f); // noon
                Assert.DoesNotContain(Enumerable.Range(0, scene.Items.Count), i => DrawSortKey.Role(scene.Items[i].SortKey) == DrawRole.Night);

                scene.Build(map, TestFrames.Of(sim, DayClock.Hours(16)), 0f); // 22:00
                var night = Enumerable.Range(0, scene.Items.Count).Select(i => scene.Items[i]).Where(i => DrawSortKey.Role(i.SortKey) == DrawRole.Night).ToList();
                var shade = Assert.Single(night);
                Assert.True(shade.OnFloor);
                Assert.Equal(RenderLayer.Night, DrawSortKey.Layer(shade.SortKey));
                Assert.Equal(map.PlayableBounds.Width + 2f * WorldScene.NightMargin, shade.Width);
                Assert.Equal(NightTint.ShadeAt(DayClock.Hours(16)), shade.Tint);
            }
        }

        [Fact]
        public void TheLightsGlowAtNight()
        {
            using var sim = LocalSimulation.Create(SimulationSettings.DefaultSeed);
            sim.Respawn(OutpostSession.SessionId);
            var map = sim.Host.Current.Map;
            var scene = new WorldScene { Mode = ViewMode.Isometric };
            scene.Build(map, TestFrames.Of(sim, DayClock.Hours(6)), 0f); // noon
            Assert.DoesNotContain(Enumerable.Range(0, scene.Items.Count), i => DrawSortKey.Role(scene.Items[i].SortKey) == DrawRole.Light);

            var frames = TestFrames.Of(sim, DayClock.Hours(16)); // 22:00
            scene.Build(map, frames, 0f);
            var glows = Enumerable.Range(0, scene.Items.Count).Select(i => scene.Items[i]).Where(i => DrawSortKey.Role(i.SortKey) == DrawRole.Light).ToList();
            Assert.All(glows, g => Assert.True(g.OnFloor && DrawSortKey.Layer(g.SortKey) == RenderLayer.Light && g.Sheet == DrawSheet.Night));

            // The decor that gives light (Floor 1's two lanterns), the hearth, and each built station with a lamp (the bar), where the fog shows them
            int expected = 0;
            foreach (var slot in map.DecorSlots)
            {
                var row = Simpiens.Simulation.Places.DecorTable.Get(slot.Piece);
                if (row != null && row.Lights && scene.Fog.Visibility(slot.Position, 0f) > 0f)
                {
                    expected++;
                    Assert.Contains(glows, g => g.X == slot.Position.X && g.Y == slot.Position.Y && g.Width == 2f * row.LightRadius);
                }
            }
            var frame = frames.Current;
            for (int i = 0; i < frame.Count; i++)
                if (frame[i].Type == Simpiens.Simulation.Spatial.EntityType.Anchor && scene.Fog.Visibility(frame[i].Position, 0f) > 0f) expected++;
            for (int i = 0; i < frame.StationCount; i++)
            {
                var station = frame.Station(i);
                if (station.Built && NightLights.TryOf(Simpiens.Presentation.Art.ArtKeys.Station(station.Kind, built: true), out float radius, out _) && scene.Fog.Visibility(station.Position, 0f) > 0f)
                {
                    expected++;
                    Assert.Contains(glows, g => g.X == station.Position.X && g.Y == station.Position.Y && g.Width == 2f * radius);
                }
            }
            foreach (var landmark in map.Landmarks)
            {
                if (landmark.Row is { Lights: true } row && scene.Fog.Visibility(landmark.Position, 0f) > 0f)
                {
                    expected++;
                    Assert.Contains(glows, g => g.X == landmark.Position.X && g.Y == landmark.Position.Y && g.Width == 2f * row.LightRadius);
                }
            }
            Assert.True(expected >= 4, $"Two lanterns, the hearth and the bar's lamp at least ({expected}).");
            Assert.Equal(expected, glows.Count);
            Assert.All(glows, g => Assert.Equal((byte)SimMath.RoundToInt(NightLights.GlowAlpha * 255f), g.Tint.A)); // as deep as the night
        }
    }
}
