using System;
using System.Collections.Generic;
using System.Linq;
using Simpiens.Core.Session;
using Simpiens.Core.Session.Layouts;
using Simpiens.Hosting;
using Simpiens.Presentation;
using Simpiens.Presentation.Art;
using Simpiens.Presentation.Dressing;
using Simpiens.Simulation;
using Simpiens.Simulation.World;
using Xunit;

namespace Simpiens.Client.Tests
{
    /// <summary>
    /// Epic LIFE-3 Plan 2 (L8.4, Q6, A4): restrained 3-species presentation-only <see cref="AmbientFauna"/>
    /// (Garden fireflies, Tavern/Bunkhouse lamp moths, outskirt darting mice) — deterministic, day/night-gated,
    /// fog-gated, non-pickable, and zero steady-frame allocations.
    /// </summary>
    public class AmbientFaunaTests
    {
        [Fact]
        public void AmbientFaunaPopulatesThreeSpeciesDeterministically()
        {
            var map = Floor1Layout.Definition;
            var tiles = MapTileLayer.Build(map);
            var mask = ClearMask.Build(tiles);
            uint salt = DressingKit.HashOf(map.Name);

            var a = AmbientFauna.Build(tiles, mask, salt);
            var b = AmbientFauna.Build(tiles, mask, salt);

            Assert.InRange(a.Fireflies.Count, 3, AmbientFauna.MaxFireflies);
            Assert.True(a.Moths.Count >= 2, $"Expected lamp moths around lit decor lamps ({a.Moths.Count}).");
            Assert.InRange(a.Mice.Count, 1, AmbientFauna.MaxMice);

            Assert.Equal(a.Fireflies.Count, b.Fireflies.Count);
            Assert.Equal(a.Moths.Count, b.Moths.Count);
            Assert.Equal(a.Mice.Count, b.Mice.Count);
            for (int i = 0; i < a.Fireflies.Count; i++) Assert.Equal(a.Fireflies[i].Anchor, b.Fireflies[i].Anchor);
            for (int i = 0; i < a.Moths.Count; i++) Assert.Equal(a.Moths[i].Lamp, b.Moths[i].Lamp);
            for (int i = 0; i < a.Mice.Count; i++) Assert.Equal(a.Mice[i].Start, b.Mice[i].Start);
        }

        [Fact]
        public void FirefliesAndMothsRespectDayNightAndFogAndNeverAllocate()
        {
            using var sim = LocalSimulation.Create(424242UL);
            sim.Respawn(OutpostSession.SessionId);
            var map = sim.Host.Current.Map;
            var tiles = MapTileLayer.Build(map);
            var dressing = DressingLayer.Build(tiles);
            dressing.Resolve(IsometricArtTable.Catalog);

            var fauna = dressing.Fauna;
            var fog = new FogOfWar();
            var frame = TestFrames.Of(sim).Current;
            fog.Load(map, frame);

            var items = new DrawList();
            var pen = new ScenePen(items);

            var fireflySprites = AmbientFaunaSprites.FireflyFrames.Select(n => SpriteSheets.World.IndexOf(n)).ToHashSet();
            var mothSprites = AmbientFaunaSprites.MothFrames.Select(n => SpriteSheets.World.IndexOf(n)).ToHashSet();
            var mouseSprites = AmbientFaunaSprites.MouseFrames.Select(n => SpriteSheets.World.IndexOf(n)).ToHashSet();

            int CountOf(HashSet<int> set)
            {
                int count = 0;
                for (int i = 0; i < items.Count; i++)
                    if (set.Contains(items[i].SpriteIndex)) count++;
                return count;
            }

            // Noon (12:00 = 06:00 + 6h): 0 fireflies, 0 moths
            long noonTick = DayClock.Hours(6);
            Assert.Equal(12, DayClock.HourOfDay(noonTick));
            items.Clear();
            pen.Begin(ViewMode.Isometric.Projection);
            fauna.Draw(pen, fog, viewSeconds: 2.5f, tick: noonTick);
            Assert.Equal(0, CountOf(fireflySprites));
            Assert.Equal(0, CountOf(mothSprites));

            // Dusk (18:00 = 06:00 + 12h): fireflies awake, moths still waiting for 20:00 night
            long duskTick = DayClock.Hours(12);
            Assert.Equal(18, DayClock.HourOfDay(duskTick));
            items.Clear();
            pen.Begin(ViewMode.Isometric.Projection);
            fauna.Draw(pen, fog, viewSeconds: 2.5f, tick: duskTick);
            Assert.True(CountOf(fireflySprites) > 0, "Garden fireflies appear at dusk.");
            Assert.Equal(0, CountOf(mothSprites));

            // Night (23:00 = 06:00 + 17h): both fireflies and lamp moths active, and none pickable
            long nightTick = DayClock.Hours(17);
            Assert.Equal(23, DayClock.HourOfDay(nightTick));
            items.Clear();
            pen.Begin(ViewMode.Isometric.Projection);
            fauna.Draw(pen, fog, viewSeconds: 2.5f, tick: nightTick);
            Assert.True(CountOf(fireflySprites) > 0, "Garden fireflies appear at night.");
            Assert.True(CountOf(mothSprites) > 0, "Lamp moths orbit lit lamps at night.");
            for (int i = 0; i < items.Count; i++) Assert.True(items[i].Pick < 0, "Ambient fauna is never pickable.");

            // Outskirt mice appear briefly across a full cycle (0..18s)
            bool sawMouse = false;
            for (int step = 0; step < 36 && !sawMouse; step++)
            {
                items.Clear();
                pen.Begin(ViewMode.Isometric.Projection);
                fauna.Draw(pen, fog, viewSeconds: step * 0.5f, tick: noonTick);
                if (CountOf(mouseSprites) > 0) sawMouse = true;
            }
            Assert.True(sawMouse, "Outskirt mice dart briefly along rocky/dirt wall edges over a cycle.");

            // Steady-frame zero allocation check
            items.Clear();
            pen.Begin(ViewMode.Isometric.Projection);
            fauna.Draw(pen, fog, viewSeconds: 3.0f, tick: nightTick); // warm
            items.Clear();
            pen.Begin(ViewMode.Isometric.Projection);
            long before = GC.GetAllocatedBytesForCurrentThread();
            fauna.Draw(pen, fog, viewSeconds: 3.1f, tick: nightTick);
            long alloc = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.Equal(0, alloc);

            // Fog gating: when the entire floor is shrouded in an uncharted sector, zero fauna draws
            var unchartedBuilder = new MapDefinitionBuilder("DarkTest", map.PlayableBounds);
            unchartedBuilder.Sector(1, "AllDark", "All dark", map.PlayableBounds, startsExplored: false);
            var darkMap = unchartedBuilder.Build();
            var blankFrame = new WorldViewFrame();
            blankFrame.Capture(Array.Empty<WorldEntity>(), null, nightTick, 99u);
            var darkFog = new FogOfWar();
            darkFog.Load(darkMap, blankFrame);
            items.Clear();
            pen.Begin(ViewMode.Isometric.Projection);
            fauna.Draw(pen, darkFog, viewSeconds: 2.5f, tick: nightTick);
            Assert.Equal(0, items.Count);
        }
    }
}
