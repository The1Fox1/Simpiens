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
    /// Set pieces (Epic PLACES plan 4, L.7; the living floor's fifth layer): Floor 1's landmarks stand off the clear mask, no scatter
    /// overlaps them, every kind has art in both view modes, fog hides landmarks in uncharted zones, and a glowing landmark lights the night.
    /// </summary>
    public class LandmarkTests
    {
        [Fact]
        public void EveryLandmarkOnFloorOneLiesOffTheClearMask()
        {
            var dressing = DressingLayer.Build(MapTileLayer.Build(Floor1Layout.Definition));
            Assert.NotEmpty(dressing.Map.Landmarks);
            foreach (var landmark in dressing.Map.Landmarks)
            {
                int cx = SimMath.RoundToInt(landmark.Position.X - dressing.Tiles.Origin.X);
                int cy = SimMath.RoundToInt(landmark.Position.Y - dressing.Tiles.Origin.Y);
                Assert.True(dressing.Clear.IsGround(cx, cy), $"Landmark '{landmark.Key}' at {landmark.Position} does not lie on zone ground.");
                Assert.False(dressing.Clear.IsClear(cx, cy), $"Landmark '{landmark.Key}' at {landmark.Position} lies on a clear cell {(cx, cy)}.");
            }
        }

        [Fact]
        public void NoScatterLiesOnALandmark()
        {
            var dressing = DressingLayer.Build(MapTileLayer.Build(Floor1Layout.Definition));
            foreach (var piece in dressing.Pieces)
                foreach (var landmark in dressing.Map.Landmarks)
                    if (piece.Sector == landmark.SectorId)
                        Assert.True(Vec2.Distance(piece.At, landmark.Position) >= ScatterField.LandmarkClearance,
                            $"Scatter {piece.Class} at {piece.At} lies within {ScatterField.LandmarkClearance} of '{landmark.Key}'.");
        }

        [Fact]
        public void EveryLandmarkKindHasArtInBothViewModes()
        {
            foreach (var catalog in new[] { TopDownArtTable.Catalog, IsometricArtTable.Catalog })
            {
                foreach (var row in LandmarkTable.All)
                {
                    var id = catalog.Id(ArtKeys.Landmark(row.ArtKey));
                    Assert.False(id.IsNone);
                    Assert.NotEqual(catalog.Missing, id);
                }
            }
        }

        [Fact]
        public void TheFogHidesLandmarksInUnchartedZones()
        {
            using var sim = LocalSimulation.Create(SimulationSettings.DefaultSeed);
            sim.Respawn(OutpostSession.SessionId);
            var map = sim.Host.Current.Map;
            var scene = new WorldScene { Mode = ViewMode.Isometric };
            scene.Build(map, TestFrames.Of(sim, 0), 0f);

            var hidden = map.Landmarks.Where(l => !sim.Sectors.IsExplored(l.SectorId)).ToList();
            Assert.NotEmpty(hidden); // Deep Seam, Overgrowth, Old Stair start uncharted
            foreach (var landmark in hidden)
            {
                Assert.Equal(0f, scene.Fog.Visibility(landmark.Position, 0f));
                int sprite = IsometricArtTable.Catalog.Piece(IsometricArtTable.Catalog.Id(ArtKeys.Landmark(landmark.Row.ArtKey)), 0f).Sprite;
                Assert.DoesNotContain(Enumerable.Range(0, scene.Items.Count).Select(i => scene.Items[i]),
                    item => item.Sheet == DrawSheet.World && item.SpriteIndex == sprite && SimMath.Abs(item.X - landmark.Position.X) < 0.01f && SimMath.Abs(item.Y - landmark.Position.Y) < 0.01f);
            }

            foreach (var landmark in hidden) sim.Sectors.SetExplored(landmark.SectorId, true);
            scene.Build(map, TestFrames.Of(sim, 0), 0f);
            foreach (var landmark in hidden)
            {
                Assert.Equal(1f, scene.Fog.Visibility(landmark.Position, 0f));
                int sprite = IsometricArtTable.Catalog.Piece(IsometricArtTable.Catalog.Id(ArtKeys.Landmark(landmark.Row.ArtKey)), 0f).Sprite;
                Assert.Contains(Enumerable.Range(0, scene.Items.Count).Select(i => scene.Items[i]),
                    item => item.Sheet == DrawSheet.World && item.SpriteIndex == sprite && SimMath.Abs(item.X - landmark.Position.X) < 0.01f && SimMath.Abs(item.Y - landmark.Position.Y) < 0.01f);
            }
        }

        [Fact]
        public void AGlowingLandmarkLightsTheNight()
        {
            using var sim = LocalSimulation.Create(SimulationSettings.DefaultSeed);
            sim.Respawn(OutpostSession.SessionId);
            var map = sim.Host.Current.Map;
            var spire = map.Landmarks.Single(l => l.Kind == LandmarkKind.CrystalSpire);

            var scene = new WorldScene { Mode = ViewMode.Isometric };
            scene.Build(map, TestFrames.Of(sim, DayClock.Hours(6)), 0f); // noon: no night glow
            Assert.DoesNotContain(Enumerable.Range(0, scene.Items.Count).Select(i => scene.Items[i]),
                item => DrawSortKey.Role(item.SortKey) == DrawRole.Light);

            scene.Build(map, TestFrames.Of(sim, DayClock.Hours(16)), 0f); // 22:00 night
            Assert.Contains(Enumerable.Range(0, scene.Items.Count).Select(i => scene.Items[i]),
                item => DrawSortKey.Role(item.SortKey) == DrawRole.Light && SimMath.Abs(item.X - spire.Position.X) < 0.01f && SimMath.Abs(item.Y - spire.Position.Y) < 0.01f);
        }
    }
}
