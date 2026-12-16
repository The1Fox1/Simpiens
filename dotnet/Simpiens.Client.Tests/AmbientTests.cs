using System.Collections.Generic;
using System.Linq;
using Simpiens.Core.Session.Layouts;
using Simpiens.Presentation;
using Simpiens.Presentation.Art;
using Simpiens.Presentation.Dressing;
using Simpiens.Simulation.World;
using Xunit;

namespace Simpiens.Client.Tests
{
    /// <summary>
    /// The floor's ambient life (Epic PLACES plan 4, L.6):
    /// <list type="bullet">
    /// <item>the same time draws the same picture, another time moves it;</item>
    /// <item>motes lie only over the live grounds, a few a hundred cells;</item>
    /// <item>smoke rises over each hearth, within its column;</item>
    /// <item>a plant sways through its frames, and plants ripple with the wind's wave;</item>
    /// <item>what is in the air stays a handful of items.</item>
    /// </list>
    /// </summary>
    public class AmbientTests
    {
        private static DressingLayer Floor1(bool everyKind = false)
        {
            var dressing = DressingLayer.Build(MapTileLayer.Build(Floor1Layout.Definition), everyKind);
            dressing.Resolve(IsometricArtTable.Catalog);
            return dressing;
        }

        private static List<(float X, float Y, float Z, int Sprite, Rgba32 Tint)> Draw(DressingLayer dressing, float seconds)
        {
            var items = new DrawList();
            var pen = new ScenePen(items);
            pen.Begin(ViewMode.Isometric.Projection);
            var fog = new FogOfWar();
            dressing.Ambient.Draw(pen, fog, seconds);
            return Enumerable.Range(0, items.Count).Select(i => (items[i].X, items[i].Y, items[i].Z, items[i].SpriteIndex, items[i].Tint)).ToList();
        }

        [Fact]
        public void TheSameTimeDrawsTheSamePictureAndAnotherMovesIt()
        {
            var a = Floor1();
            var b = Floor1();
            foreach (float t in new[] { 0f, 1.7f, 12.25f })
                Assert.Equal(Draw(a, t), Draw(b, t));
            Assert.NotEqual(Draw(a, 0f), Draw(a, 1.5f));
        }

        [Fact]
        public void MotesLieOnlyOverTheLiveGrounds()
        {
            var dressing = Floor1();
            var motes = dressing.Ambient.Motes;
            Assert.NotEmpty(motes);
            foreach (var mote in motes)
            {
                Assert.True(DressingTable.Get(mote.Kind).Live, $"A {mote.Kind} mote over a ground under review.");
                int cx = SimMath.RoundToInt(mote.Anchor.X - dressing.Tiles.Origin.X), cy = SimMath.RoundToInt(mote.Anchor.Y - dressing.Tiles.Origin.Y);
                Assert.True(dressing.Clear.IsGround(cx, cy), "A mote starts over its zone's ground.");
                Assert.Equal(mote.Kind, dressing.Map.GroundOf(dressing.Clear.SectorOf(cx, cy)).Kind);
                Assert.InRange(mote.Period, AmbientLife.MoteSeconds, AmbientLife.MoteSeconds + AmbientLife.MoteSecondsSpread); // a calm loop
            }
            Assert.Equal(GroundSprites.Kinds.Count, motes.Select(m => m.Kind).Distinct().Count()); // every ground is live on Floor 1
            var every = Floor1(everyKind: true).Ambient.Motes;
            Assert.Equal(GroundSprites.Kinds.Count, every.Select(m => m.Kind).Distinct().Count()); // every ground has its motes on the review sheet
            int ground = dressing.Tiles.Tiles.Count(t => t.Kind == TileKind.Floor && dressing.Clear.IsGround(t.X, t.Y) && DressingTable.Get(dressing.Map.GroundOf(dressing.Clear.SectorOf(t.X, t.Y)).Kind)?.Live == true);
            Assert.InRange(motes.Count * 100, ground * (AmbientLife.MotesPerHundred - 2), ground * (AmbientLife.MotesPerHundred + 2));
        }

        [Fact]
        public void SmokeRisesOverEachHearthWithinItsColumn()
        {
            var dressing = Floor1();
            var hearths = dressing.Map.Pois.Where(p => p.Kind == PoiKind.Hearth).ToList();
            Assert.Equal(hearths.Count, dressing.Ambient.Chimneys.Count);
            var smoke = Enumerable.Range(0, AmbientSprites.SmokeSizes).Select(s => SpriteSheets.World.IndexOf(AmbientSprites.SmokeName(s))).ToHashSet();
            for (float t = 0f; t < AmbientLife.SmokeSeconds; t += 0.4f)
            {
                var puffs = Draw(dressing, t).Where(i => smoke.Contains(i.Sprite)).ToList();
                Assert.NotEmpty(puffs);
                foreach (var puff in puffs)
                {
                    var hearth = hearths.OrderBy(h => SimMath.Abs(h.Position.X - puff.X) + SimMath.Abs(h.Position.Y - puff.Y)).First();
                    Assert.InRange(puff.Z, AmbientLife.SmokeFrom, AmbientLife.SmokeFrom + AmbientLife.SmokeRise);
                    Assert.InRange(puff.X - hearth.Position.X, 0f, AmbientLife.SmokeLean + 1e-4f);
                    Assert.Equal(hearth.Position.Y, puff.Y);
                }
            }
        }

        [Fact]
        public void APlantSwaysAndPlantsRippleWithTheWind()
        {
            var catalog = IsometricArtTable.Catalog;
            var dressing = Floor1(everyKind: true);
            var swaying = dressing.Pieces.Where(p => ScatterSprites.LookOf(p.Kind, p.Class).Value.Sways).ToList();
            Assert.NotEmpty(swaying);
            var piece = swaying[0];
            var art = catalog.Id(ArtKeys.Scatter(piece.Kind, piece.Class, piece.Variant));
            var frames = Enumerable.Range(0, 16).Select(k => catalog.Piece(art, k * AmbientLife.SwayLoopSeconds / 16f + AmbientLife.SwayOffset(piece.At)).Sprite).Distinct().Count();
            Assert.Equal(3, frames); // straight, right and left over a loop
            var still = dressing.Pieces.First(p => !ScatterSprites.LookOf(p.Kind, p.Class).Value.Sways);
            var stillArt = catalog.Id(ArtKeys.Scatter(still.Kind, still.Class, still.Variant));
            Assert.Single(Enumerable.Range(0, 16).Select(k => catalog.Piece(stillArt, k * 0.3f).Sprite).Distinct()); // what doesn't sway holds still
            Assert.NotEqual(AmbientLife.SwayOffset(new Vec2(0f, 3f)), AmbientLife.SwayOffset(new Vec2(2f, 3f))); // the wave reaches the east later
            Assert.Equal(AmbientLife.SwayOffset(new Vec2(2f, 3f)), AmbientLife.SwayOffset(new Vec2(2f, -5f))); // a wave front runs north to south
            Assert.All(swaying, p => Assert.InRange(AmbientLife.SwayOffset(p.At), 0f, AmbientLife.SwayLoopSeconds));
        }

        [Fact]
        public void WhatIsInTheAirStaysAHandful()
        {
            var shipped = Floor1();
            for (float t = 0f; t < 10f; t += 0.9f)
                Assert.InRange(Draw(shipped, t).Count, 1, 200);
            var every = Floor1(everyKind: true);
            for (float t = 0f; t < 10f; t += 0.9f)
                Assert.InRange(Draw(every, t).Count, 1, 200); // the whole floor, every ground: the doc's 50 to 150 a view
        }
    }
}
