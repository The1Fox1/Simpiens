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
    }
}
