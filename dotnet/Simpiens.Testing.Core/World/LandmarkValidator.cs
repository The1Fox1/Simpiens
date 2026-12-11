using System;
using System.Collections.Generic;
using System.Linq;
using Simpiens.Core.Session.Layouts;
using Simpiens.Simulation.Persistence;
using Simpiens.Simulation.Places;
using Simpiens.Simulation.Spatial;
using Simpiens.Simulation.World;
using Simpiens.Testing.Sessions;

namespace Simpiens.Testing.World
{
    /// <summary>
    /// The set pieces (Epic PLACES plan 4, L.7): <see cref="LandmarkTable"/>, <see cref="MapDefinitionBuilder.Landmark"/>, Floor 1's
    /// landmarks, and that they are presentation-only (moving neither the save's fingerprint nor the static nav grid). Runs as a test
    /// (ValidatorTests).
    /// </summary>
    public class LandmarkValidator
    {
        public void RunAllValidationTests()
        {
            TestLog.Log("[LandmarkValidator] Beginning landmark validation...");
            ValidateTheTable();
            ValidateTheShippedMaps();
            ValidateTheBuilder();
            ValidateAHintOnly();
            TestLog.Log("<color=green>[LandmarkValidator] ALL 4 TESTS PASSED SUCCESSFULLY!</color>");
        }

        private void ValidateTheTable()
        {
            Assert(LandmarkTable.Get(LandmarkKind.None) == null, "None has no row.");
            Assert(LandmarkTable.Get((LandmarkKind)250) == null, "An unknown kind has no row.");
            var keys = new HashSet<string>(StringComparer.Ordinal);
            foreach (LandmarkKind kind in Enum.GetValues(typeof(LandmarkKind)))
            {
                if (kind == LandmarkKind.None) continue;
                var row = LandmarkTable.Get(kind);
                Assert(row != null, $"{kind} has a row.");
                Assert(row.Kind == kind, $"{kind}'s row matches its kind.");
                Assert(!string.IsNullOrWhiteSpace(row.Word), $"{kind} has a word.");
                Assert(!string.IsNullOrWhiteSpace(row.Title), $"{kind} has a title.");
                Assert(row.Width > 0f && row.Depth > 0f, $"{kind} has a positive footprint.");
                Assert(!string.IsNullOrWhiteSpace(row.ArtKey) && row.ArtKey == row.ArtKey.ToLowerInvariant() && !row.ArtKey.Contains(' '),
                    $"{kind}'s art key '{row.ArtKey}' is kebab-case.");
                Assert(keys.Add(row.ArtKey), $"Duplicate landmark art key '{row.ArtKey}'.");
            }
            Assert(LandmarkTable.All.Count == Enum.GetValues(typeof(LandmarkKind)).Length - 1, "All rows present.");
            TestLog.Log("[PASS] Test 1: LandmarkTable rows and art keys.");
        }

        private void ValidateTheShippedMaps()
        {
            var floor = Floor1Layout.Definition;
            Assert(floor.Landmarks.Count >= 12, $"Floor 1 has {floor.Landmarks.Count} landmarks (expected at least 12).");
            var kinds = new HashSet<LandmarkKind>();
            foreach (var landmark in floor.Landmarks)
            {
                Assert(landmark.Row != null, $"Landmark '{landmark.Key}' has a table row.");
                kinds.Add(landmark.Kind);
                Assert(floor.TryGetSector(landmark.SectorId, out var sector) && sector.InParts(landmark.Position),
                    $"Landmark '{landmark.Key}' lies inside its zone {landmark.SectorId}.");
                Assert(floor.BuildingAt(landmark.Position) < 0, $"Landmark '{landmark.Key}' is outside every building.");
                for (int w = 0; w < floor.Walls.Count; w++)
                    Assert(!floor.Walls[w].Solid.Contains(landmark.Position), $"Landmark '{landmark.Key}' stands clear of walls.");
                Assert(floor.TryGetLandmark(landmark.Key, out var found) && found.Kind == landmark.Kind,
                    $"TryGetLandmark finds '{landmark.Key}'.");
            }
            foreach (var row in LandmarkTable.All)
                Assert(kinds.Contains(row.Kind), $"Floor 1 has a {row.Kind}.");
            Assert(DevMapLayout.Definition.Landmarks.Count == 0, "The Dev Map has no landmarks.");
            TestLog.Log("[PASS] Test 2: Floor 1 has every landmark kind, cleanly placed; the Dev Map none.");
        }

        private void ValidateTheBuilder()
        {
            Refused(b => b.Landmark("dup", LandmarkKind.Well, new Vec2(0f, 0f)).Landmark("dup", LandmarkKind.Waystone, new Vec2(2f, 2f)), "a duplicate key");
            Refused(b => b.Landmark("out", LandmarkKind.Well, new Vec2(50f, 0f)), "a landmark outside playable bounds");
            Refused(b => b.Landmark("none", LandmarkKind.None, new Vec2(0f, 0f)), "a landmark of kind None");
            Refused(b => b.Landmark("bad", (LandmarkKind)250, new Vec2(0f, 0f)), "an unknown landmark kind");
            Refused(b => b.Landmark("nowhere", LandmarkKind.Well, new Vec2(8f, 8f)), "a landmark in no zone");
            Refused(b => b.Building("hall", BuildingKind.Bunkhouse, new RectF(-4f, -4f, 6f, 6f), new Vec2(-1f, 2f))
                          .Landmark("inside", LandmarkKind.Well, new Vec2(-1f, -1f)), "a landmark inside a building");
            Refused(b => b.WallRun(new Vec2(-5f, 0f), new Vec2(5f, 0f))
                          .Landmark("inwall", LandmarkKind.Well, new Vec2(0f, 0f)), "a landmark in a wall");
            Refused(b =>
            {
                for (int i = 0; i <= MapDefinition.MaxLandmarks; i++)
                    b.Landmark($"l.{i}", LandmarkKind.Waystone, new Vec2(-4f + (i % 8), -4f + (i / 8) * 0.5f));
            }, "more than MaxLandmarks");

            var map = Map(b => b.Landmark("ok", LandmarkKind.CrystalSpire, new Vec2(1f, 2f), flip: true)).Build();
            Assert(map.Landmarks.Count == 1 && map.Landmarks[0].Kind == LandmarkKind.CrystalSpire && map.Landmarks[0].Flip && map.Landmarks[0].SectorId == 1,
                "A valid landmark is built with its sector and flip.");
            TestLog.Log("[PASS] Test 3: The builder's refusals.");
        }

        private void ValidateAHintOnly()
        {
            var bare = Map(_ => { }).Build();
            var dressed = Map(b => b.Landmark("well", LandmarkKind.Well, new Vec2(0f, 0f)).Landmark("grate", LandmarkKind.DrainGrate, new Vec2(2f, 2f))).Build();
            Assert(SaveFingerprint.Of(bare) == SaveFingerprint.Of(dressed), "Landmarks move no save's fingerprint.");

            var a = new StaticNavGrid(32, 32, 1f);
            var b = new StaticNavGrid(32, 32, 1f);
            WallRasterizer.Rasterize(bare, a);
            WallRasterizer.Rasterize(dressed, b);
            for (int y = 0; y < a.Height; y++)
                for (int x = 0; x < a.Width; x++)
                    Assert(a.IsCellWalkable(x, y) == b.IsCellWalkable(x, y), $"Landmarks don't change walkability at ({x}, {y}).");
            TestLog.Log("[PASS] Test 4: Landmarks are presentation-only (fingerprint and nav grid unchanged).");
        }

        private static MapDefinitionBuilder Map(Action<MapDefinitionBuilder> add)
        {
            var b = new MapDefinitionBuilder("Landmark Test", new RectF(-10f, -10f, 20f, 20f));
            b.Sector(1, "Yard", "An open yard.", new RectF(-6f, -6f, 12f, 12f));
            add(b);
            return b;
        }

        private static void Refused(Action<MapDefinitionBuilder> add, string what)
        {
            try
            {
                Map(add).Build();
            }
            catch (InvalidOperationException)
            {
                return;
            }
            throw new InvalidOperationException($"[LandmarkValidator] FAILED: the builder took {what}.");
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("[LandmarkValidator] FAILED: " + message);
        }
    }
}
