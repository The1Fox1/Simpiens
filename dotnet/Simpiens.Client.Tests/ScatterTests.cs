using System.Linq;
using Simpiens.Core.Session;
using Simpiens.Core.Session.Layouts;
using Simpiens.Hosting;
using Simpiens.Presentation;
using Simpiens.Presentation.Art;
using Simpiens.Presentation.Dressing;
using Simpiens.Simulation.World;
using Xunit;

namespace Simpiens.Client.Tests
{
    /// <summary>
    /// The scatter (Epic PLACES plan 4, L.4; the living floor's third layer):
    /// <list type="bullet">
    /// <item>nothing on the clear mask;</item>
    /// <item>every class at its target, at its spacing from its own kind and its clearance from what was placed before;</item>
    /// <item>only the live grounds on a shipped map, the quarry's at its density;</item>
    /// <item>the same map scatters the same;</item>
    /// <item>the fog hides what lies in an uncharted zone;</item>
    /// <item>every piece within the contrast band, so crawlers stay the brightest things on the floor.</item>
    /// </list>
    /// </summary>
    public class ScatterTests
    {
        private static DressingLayer Floor1(bool everyKind = false) => DressingLayer.Build(MapTileLayer.Build(Floor1Layout.Definition), everyKind);

        [Fact]
        public void NothingLiesOnTheClearMask()
        {
            var dressing = Floor1(everyKind: true);
            Assert.NotEmpty(dressing.Pieces);
            foreach (var piece in dressing.Pieces)
            {
                Assert.False(dressing.Clear.IsClear(piece.CellX, piece.CellY), $"A {piece.Class} lies on a clear cell at {(piece.CellX, piece.CellY)}.");
                Assert.True(dressing.Clear.IsGround(piece.CellX, piece.CellY), $"A {piece.Class} lies off its zone's ground.");
                var centre = dressing.Tiles.CellCentre(piece.CellX, piece.CellY);
                Assert.True(SimMath.Abs(piece.At.X - centre.X) < 0.5f && SimMath.Abs(piece.At.Y - centre.Y) < 0.5f, "A piece lies within its cell.");
                Assert.Equal(dressing.Map.GroundOf(piece.Sector).Kind, piece.Kind);
            }
        }

        [Fact]
        public void EachClassKeepsItsSpacingAndItsClearance()
        {
            var dressing = Floor1(everyKind: true);
            foreach (var sector in dressing.Map.Sectors)
            {
                var row = DressingTable.Get(dressing.Map.GroundOf(sector.Id).Kind);
                var mine = dressing.Pieces.Where(p => p.Sector == sector.Id).ToList();
                for (int r = 0; r < row.Scatter.Count; r++)
                {
                    var rule = row.Scatter[r];
                    var own = mine.Where(p => p.Class == rule.Class).ToList();
                    var before = mine.Where(p => row.Scatter.Take(r).Any(e => e.Class == p.Class)).ToList();
                    for (int a = 0; a < own.Count; a++)
                    {
                        for (int b = a + 1; b < own.Count; b++)
                            Assert.True(Vec2.Distance(own[a].At, own[b].At) >= rule.Spacing, $"{sector.Name}: two {rule.Class} closer than {rule.Spacing}.");
                        foreach (var earlier in before)
                            Assert.True(Vec2.Distance(own[a].At, earlier.At) >= rule.Clearance, $"{sector.Name}: a {rule.Class} within {rule.Clearance} of a {earlier.Class} placed before it.");
                    }
                }
            }
        }

        [Fact]
        public void OnlyTheLiveGroundsAreScatteredAndTheQuarryAtItsDensity()
        {
            var dressing = Floor1();
            var map = dressing.Map;
            Assert.All(dressing.Pieces, p => Assert.True(DressingTable.Get(p.Kind).Live, $"{p.Kind} is under review, yet scattered."));
            Assert.All(map.Grounds, g => Assert.True(DressingTable.Get(g.Kind).Live, $"{g.Kind} is still under review."));
            foreach (var kind in GroundSprites.Kinds)
                Assert.Contains(dressing.Pieces, p => p.Kind == kind);
            foreach (var sector in map.Sectors)
                Assert.Contains(dressing.Pieces, p => p.Sector == sector.Id);
            var quarry = map.Sectors.First(s => s.Id == Floor1Layout.OreQuarrySectorId);
            var floor = dressing.Tiles.Tiles.Count(t => t.Kind == TileKind.Floor && dressing.Clear.SectorOf(t.X, t.Y) == quarry.Id && dressing.Clear.IsGround(t.X, t.Y));
            int pieces = dressing.Pieces.Count(p => p.Sector == quarry.Id);
            // LF4 as the producer tuned it at L.0 ("slightly more full"): about a piece per two cells of floor; the quarry is one of the thicker grounds
            Assert.InRange(pieces * 100 / floor, 40, 80);
            foreach (var look in ScatterSprites.LooksOf(GroundKind.Rubble))
                Assert.Contains(dressing.Pieces, p => p.Sector == quarry.Id && p.Class == look.Class); // every class of the quarry's is there
        }

        [Fact]
        public void TheSameMapScattersTheSame()
        {
            var a = Floor1(everyKind: true).Pieces;
            var b = Floor1(everyKind: true).Pieces;
            Assert.Equal(a.Count, b.Count);
            for (int i = 0; i < a.Count; i++)
            {
                Assert.Equal(a[i].At, b[i].At);
                Assert.Equal((a[i].Class, a[i].Variant, a[i].Flip), (b[i].Class, b[i].Variant, b[i].Flip));
            }
        }

        [Fact]
        public void TheFogHidesWhatLiesInAnUnchartedZone()
        {
            using var sim = LocalSimulation.Create(Simpiens.Simulation.SimulationSettings.DefaultSeed);
            sim.Respawn(OutpostSession.SessionId);
            var scene = new WorldScene();
            scene.Build(sim.Host.Current.Map, TestFrames.Of(sim), 0f);
            var dressing = scene.Dressing;
            int shown = dressing.Pieces.Count(p => scene.Fog.Visibility(p.At, 0f) > 0f);
            int landmarks = dressing.Map.Landmarks.Count(l => scene.Fog.Visibility(l.Position, 0f) > 0f);
            Assert.True(shown < dressing.Pieces.Count, "Some of the scatter lies in an uncharted zone at the start (the Deep Seam's).");
            Assert.Equal(dressing.Fringes.Count + dressing.Shadows.Count + shown + landmarks + dressing.Ambient.LastDrawn, dressing.LastDrawn); // and the landmarks (L.7) and ambient life (L.6)
        }

        [Fact]
        public void EveryPieceStaysWithinTheContrastBand()
        {
            foreach (var kind in GroundSprites.Kinds)
            {
                SpriteKit.ToHsv(GroundSprites.LookOf(kind).Base, out _, out _, out int groundValue);
                foreach (var look in ScatterSprites.LooksOf(kind))
                {
                    if (look.Glows) continue; // a crystal's light is the one loud thing a ground has
                    for (int v = 0; v < look.Variants; v++)
                    {
                        var sprite = ScatterSprites.Get(kind, look.Class, v);
                        foreach (var p in sprite.Pixels.Where(p => p.A > 100))
                        {
                            SpriteKit.ToHsv(p, out _, out int saturation, out int value);
                            Assert.True(value <= MaxValue, $"{sprite.Name}: a pixel at value {value} outshines what walks over it.");
                            Assert.True(saturation <= MaxSaturation, $"{sprite.Name}: a pixel at saturation {saturation} is too loud.");
                            Assert.True(value * 100 >= groundValue * MinShare, $"{sprite.Name}: a pixel at value {value} sinks below its ground's {groundValue}.");
                        }
                    }
                }
            }
        }

        /// <summary>
        /// The band: a dressing pixel's value at most this (a crawler's lights reach 255), its saturation at most this, its value at least
        /// this share of its ground's. Raised at the producer's look (L.0: "louder") from 196.
        /// </summary>
        private const int MaxValue = 210, MaxSaturation = 170, MinShare = 40;
    }
}
