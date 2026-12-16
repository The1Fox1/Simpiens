using System;
using Simpiens.Core.Session.Layouts;
using Simpiens.Simulation;
using Simpiens.Simulation.Persistence;
using Simpiens.Simulation.World;
using Simpiens.Testing.Sessions;

namespace Simpiens.Testing.World
{
    /// <summary>
    /// The zones' grounds (Epic PLACES plan 4, L.1): a presentation hint as map data. Floor 1 gives every zone a ground and the Dev Map
    /// none (it draws as before the living floor); the builder refuses a ground for a zone the map hasn't, two for one zone, one with no
    /// kind and a density out of bounds; and a ground is a hint only: two maps that differ in nothing but their grounds have the same save
    /// fingerprint. Runs as a test (ValidatorTests).
    /// </summary>
    public class GroundValidator
    {
        public void RunAllValidationTests()
        {
            TestLog.Log("[GroundValidator] Beginning ground validation...");
            ValidateTheShippedMaps();
            ValidateTheBuilder();
            ValidateAHintOnly();
            TestLog.Log("<color=green>[GroundValidator] ALL 3 TESTS PASSED SUCCESSFULLY!</color>");
        }

        private void ValidateTheShippedMaps()
        {
            var floor = Floor1Layout.Definition;
            foreach (var sector in floor.Sectors)
            {
                var ground = floor.GroundOf(sector.Id);
                Assert(ground.Kind != GroundKind.None, $"Floor 1's {sector.Name} has a ground.");
                Assert(ground.Density > 0 && ground.Density <= GroundDefinition.MaxDensity, $"Floor 1's {sector.Name} scatters at {ground.Density}%.");
            }
            Assert(floor.Grounds.Count == floor.Sectors.Count, "Floor 1 has a ground a zone and no more.");
            Assert(DevMapLayout.Definition.Grounds.Count == 0, "The Dev Map has no grounds: it draws as before the living floor.");
            Assert(floor.GroundOf(200).Kind == GroundKind.None, "A zone with no ground line reads as None.");
            TestLog.Log("[PASS] Test 1: Floor 1 grounds every zone; the Dev Map none.");
        }

        private void ValidateTheBuilder()
        {
            Refused(b => b.Ground(9, GroundKind.Rubble), "a zone the map hasn't");
            Refused(b => b.Ground(1, GroundKind.Rubble).Ground(1, GroundKind.Damp), "two grounds for one zone");
            Refused(b => b.Ground(1, GroundKind.None), "a ground with no kind");
            Refused(b => b.Ground(1, (GroundKind)200), "a ground of no kind there is");
            Refused(b => b.Ground(1, GroundKind.Rubble, density: -1), "a density below 0");
            Refused(b => b.Ground(1, GroundKind.Rubble, density: GroundDefinition.MaxDensity + 1), "a density past the most");
            var map = Map(b => b.Ground(1, GroundKind.Garden, density: 120)).Build();
            Assert(map.GroundOf(1).Kind == GroundKind.Garden && map.GroundOf(1).Density == 120, "A ground line is read back by its zone.");
            TestLog.Log("[PASS] Test 2: The builder's refusals.");
        }

        private void ValidateAHintOnly()
        {
            ulong bare = SaveFingerprint.Of(Map(_ => { }).Build());
            ulong grounded = SaveFingerprint.Of(Map(b => b.Ground(1, GroundKind.Crystal, density: 200)).Build());
            Assert(bare == grounded, "A ground moves no save's fingerprint: it is a picture, not the map's geography.");
            TestLog.Log("[PASS] Test 3: A ground is a presentation hint: the save's fingerprint doesn't hold it.");
        }

        /// <summary>A small map of one zone, with what <paramref name="add"/> adds.</summary>
        private static MapDefinitionBuilder Map(Action<MapDefinitionBuilder> add)
        {
            var b = new MapDefinitionBuilder("Ground Test", new RectF(-10f, -10f, 20f, 20f));
            b.Sector(1, "Yard", "An open yard.", new RectF(-10f, -10f, 20f, 20f));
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
            throw new InvalidOperationException($"[GroundValidator] FAILED: the builder took {what}.");
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("[GroundValidator] FAILED: " + message);
        }
    }
}
