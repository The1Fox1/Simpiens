using System;
using Simpiens.Core.Session.Layouts;
using Simpiens.Simulation.Places;
using Simpiens.Simulation.Spatial;
using Simpiens.Simulation.World;

namespace Simpiens.Testing.World
{
    /// <summary>
    /// A place's beauty (Epic PLACES plan 4, E.3, D4): a bare hall's 0; a furnished one's from its furniture over its floor; a
    /// decorated one's higher, rounded half away from zero; a small room crowded with decor held at 10; a venue's place, its
    /// building's or a zone's 0; Floor 1's buildings with their first pieces; and the decor service following a map, its beauties
    /// copied into the snapshot, where cognition reads a venue's. Runs as a test (ValidatorTests).
    /// </summary>
    public class PlaceBeautyValidator
    {
        private static readonly RectF Bounds = new RectF(-30f, -30f, 60f, 60f);

        public void RunAllValidationTests()
        {
            TestLog.Log("[PlaceBeautyValidator] Beginning place beauty validation...");
            ValidateAHall();
            ValidateBounds();
            ValidateAVenuesPlace();
            ValidateFloorOne();
            ValidateTheSnapshot();
            TestLog.Log("<color=green>[PlaceBeautyValidator] ALL 5 TESTS PASSED SUCCESSFULLY!</color>");
        }

        private void ValidateAHall()
        {
            // A bunkhouse 12 x 8 (96 units of floor)
            var bare = Hall().Build();
            Assert(PlaceRules.Beauty(bare, 0, Span<DecorKind>.Empty) == 0, "A bare hall's beauty is 0.");

            var furnished = Furnished(Hall()).Build();
            int pieces = PlaceRules.PiecesBeauty(furnished, 0, Span<DecorKind>.Empty);
            Assert(pieces == 4, $"Two tables and two chairs are worth 4 ({pieces}).");
            Assert(PlaceRules.Beauty(furnished, 0, Span<DecorKind>.Empty) == 1, $"Furnished: 4 x 30 / 96 = 1.25, so 1 ({PlaceRules.Beauty(furnished, 0, Span<DecorKind>.Empty)}).");

            var decorated = Furnished(Hall()).DecorSlot("north", "hall", DecorPlace.Wall, new Vec2(-2f, 3.1f), DecorKind.Banner)
                .DecorSlot("floor", "hall", DecorPlace.Floor, new Vec2(1.5f, 0.5f), DecorKind.Rug).Build();
            var first = new DecorKind[decorated.DecorSlots.Count];
            PlaceRules.FirstPieces(decorated, first);
            Assert(first[0] == DecorKind.Banner && first[1] == DecorKind.Rug, "A slot's first piece is the map's.");
            Assert(PlaceRules.Beauty(decorated, 0, first) == 3, $"Decorated with a banner and a rug: 10 x 30 / 96 = 3.1, so 3 ({PlaceRules.Beauty(decorated, 0, first)}).");
            Assert(PlaceRules.Beauty(decorated, 0, Span<DecorKind>.Empty) == 1, "With its decor taken out, it is the furnished hall's again.");
            var rounding = new[] { DecorKind.Lantern, DecorKind.None };
            Assert(PlaceRules.Beauty(decorated, 0, rounding) == 2, $"6 x 30 / 96 = 1.875 rounds to 2 ({PlaceRules.Beauty(decorated, 0, rounding)}).");
            Assert(PlaceRules.Beauty(decorated, 5, first) == 0 && PlaceRules.Beauty(null, 0, first) == 0, "A building the map hasn't, or no map, is 0.");
            TestLog.Log("[PASS] Test 1: A hall: bare 0, furnished 1, decorated 3; rounded half away from zero; a slot's first piece the map's.");
        }

        private void ValidateBounds()
        {
            // A barracks 6 x 4 (24 units), two trophies in its corners: 8 x 30 / 24 = 10
            var b = new MapDefinitionBuilder("Yard", Bounds);
            b.Sector(1, "Yard", "", new RectF(-20f, -20f, 40f, 40f));
            var map = b.Building("room", BuildingKind.Barracks, new RectF(-3f, -2f, 6f, 4f), new Vec2(0f, -2f))
                .DecorSlot("a", "room", DecorPlace.Corner, new Vec2(2f, 1f), DecorKind.Trophy)
                .DecorSlot("b", "room", DecorPlace.Corner, new Vec2(-2f, 1f), DecorKind.Trophy).Build();
            var pieces = new DecorKind[2];
            PlaceRules.FirstPieces(map, pieces);
            Assert(PlaceRules.PiecesBeauty(map, 0, pieces) == 8 && PlaceRules.Beauty(map, 0, pieces) == PlaceRules.MaxBeauty, $"A small room crowded with decor is at 10 ({PlaceRules.Beauty(map, 0, pieces)}).");
            Assert(PlaceRules.BeautyOver(1000, 24) == PlaceRules.MaxBeauty && PlaceRules.BeautyOver(-1000, 24) == PlaceRules.MinBeauty, "More is held at 10, less at -10.");
            Assert(PlaceRules.BeautyOver(-6, 96) == -2 && PlaceRules.BeautyOver(6, 96) == 2 && PlaceRules.BeautyOver(-4, 96) == -1 && PlaceRules.BeautyOver(5, 0) == PlaceRules.MaxBeauty,
                "Rounded half away from zero either side; no floor counts as a unit.");
            foreach (var row in DecorTable.All) Assert(row.Beauty >= PlaceRules.MinBeauty && row.Beauty <= PlaceRules.MaxBeauty, $"{row.Kind}'s beauty lies within a place's bounds.");
            Assert(PlaceRules.Dreary < 0 && PlaceRules.Pleasant > 0 && PlaceRules.Pleasant <= PlaceRules.MaxBeauty && PlaceRules.Dreary >= PlaceRules.MinBeauty, "Pleasant and dreary lie within the bounds, either side of 0.");
            TestLog.Log("[PASS] Test 2: Within bounds: a small room crowded with decor at 10, more held there, less at -10, rounded half away from zero.");
        }

        private void ValidateAVenuesPlace()
        {
            var map = Furnished(Hall()).DecorSlot("north", "hall", DecorPlace.Wall, new Vec2(-2f, 3.1f), DecorKind.Banner)
                .DecorSlot("floor", "hall", DecorPlace.Floor, new Vec2(1.5f, 0.5f), DecorKind.Rug)
                .Venue("inside", new Vec2(0f, -1.5f), 2f, null, new[] { Simpiens.Simulation.Life.Activity.Fireside })
                .Venue("outside", new Vec2(0f, 12f), 2f, null, new[] { Simpiens.Simulation.Life.Activity.Fireside }).Build();
            var pieces = new DecorKind[map.DecorSlots.Count];
            PlaceRules.FirstPieces(map, pieces);
            Span<sbyte> beauties = stackalloc sbyte[MapDefinition.MaxBuildings];
            PlaceRules.Beauties(map, pieces, beauties);
            Assert(beauties[0] == 3 && beauties[1] == 0, "Every building's beauty, the rest 0.");
            Assert(PlaceRules.PlaceOfVenue(map, 0) == 0 && PlaceRules.VenueBeauty(map, 0, beauties) == 3, "A venue inside a building is in its place: the building's beauty.");
            Assert(PlaceRules.PlaceOfVenue(map, 1) == -1 && PlaceRules.VenueBeauty(map, 1, beauties) == 0, "A venue in the open is in its zone: 0.");
            Assert(PlaceRules.VenueBeauty(map, 7, beauties) == 0, "A venue the map hasn't is 0.");
            TestLog.Log("[PASS] Test 3: A venue's place: its building's beauty inside, a zone's 0 in the open.");
        }

        private void ValidateFloorOne()
        {
            var map = Floor1Layout.Definition;
            var pieces = new DecorKind[map.DecorSlots.Count];
            PlaceRules.FirstPieces(map, pieces);
            int tavern = Index(map, Floor1Layout.TavernHall), bunkhouse = Index(map, Floor1Layout.BunkhouseBuilding), barracks = Index(map, Floor1Layout.Barracks), lot = Index(map, Floor1Layout.SquareLot);
            int t = PlaceRules.Beauty(map, tavern, pieces), bh = PlaceRules.Beauty(map, bunkhouse, pieces), br = PlaceRules.Beauty(map, barracks, pieces), l = PlaceRules.Beauty(map, lot, pieces);
            // The tavern hall: two tables (2) and a lantern, a rug and a banner (8) over 130 units; the bunkhouse a lantern over 66; the barracks a banner over 70
            Assert(t == 2 && bh == 1 && br == 1 && l == 0, $"Floor 1 from the start: the tavern hall 2, the bunkhouse 1, the barracks 1, the lot 0 ({t}, {bh}, {br}, {l}).");
            Assert(t < PlaceRules.Pleasant, "The tavern hall isn't pleasant until it is decorated more (E.4, D.1).");
            int venue = -1;
            for (int v = 0; v < map.Venues.Count; v++) if (map.Venues[v].Key == Floor1Layout.TavernVenue) venue = v;
            Assert(venue >= 0 && PlaceRules.PlaceOfVenue(map, venue) == tavern, "The tavern's venue is in the tavern hall.");
            TestLog.Log($"[PASS] Test 4: Floor 1 from the start: the tavern hall {t}, the bunkhouse {bh}, the barracks {br}, the lot {l}.");
        }

        private void ValidateTheSnapshot()
        {
            var map = Floor1Layout.Definition;
            var decor = new DecorService().Follow(map);
            int tavern = Index(map, Floor1Layout.TavernHall);
            Assert(decor.Count == map.DecorSlots.Count && decor.PieceIn(0) == map.DecorSlots[0].Piece && decor.PieceIn(99) == DecorKind.None, "The decor service takes the map's first pieces.");
            Assert(decor.BeautyOf(tavern) == 2 && decor.BeautyOf(99) == 0, "It holds each building's beauty.");
            Assert(ReferenceEquals(decor.Follow(map), decor) && new DecorService().Follow(null).Count == 0, "Following the same map keeps it; no map, no slots.");

            var partition = new SpatialHashGrid();
            partition.Initialize(100f, 100f, 10f);
            partition.SetMap(map);
            partition.SetBeauty(decor.Beauties);
            partition.UpdateFromRegistry(null);
            var snapshot = partition.GetActiveSnapshot();
            int venue = -1;
            for (int v = 0; v < map.Venues.Count; v++) if (map.Venues[v].Key == Floor1Layout.TavernVenue) venue = v;
            Assert(snapshot != null && snapshot.BeautyOf(tavern) == 2 && snapshot.VenueBeauty(venue) == 2 && snapshot.BeautyOf(-1) == 0, "The snapshot carries each building's beauty, and a venue's from its place.");
            partition.UpdateFromRegistry(null);
            Assert(partition.GetActiveSnapshot().BeautyOf(tavern) == 2, "The next snapshot carries it too.");
            TestLog.Log("[PASS] Test 5: The decor service follows the map; the snapshot carries its beauties for cognition.");
        }

        private static int Index(MapDefinition map, string key)
        {
            for (int i = 0; i < map.Buildings.Count; i++) if (map.Buildings[i].Key == key) return i;
            throw new InvalidOperationException($"[PlaceBeautyValidator] FAILED: no building '{key}'.");
        }

        /// <summary>A walled yard with a bunkhouse in it (x -6..6, y -4..4, its door on its south side at (0, -4)).</summary>
        private static MapDefinitionBuilder Hall()
        {
            var b = new MapDefinitionBuilder("Yard", Bounds);
            b.Sector(1, "Yard", "", new RectF(-20f, -20f, 40f, 40f));
            b.WallRun(new Vec2(-20f, -20f), new Vec2(20f, -20f)).WallRun(new Vec2(-20f, 20f), new Vec2(20f, 20f))
             .WallRun(new Vec2(-20f, -20f), new Vec2(-20f, 20f)).WallRun(new Vec2(20f, -20f), new Vec2(20f, 20f));
            return b.Building("hall", BuildingKind.Bunkhouse, new RectF(-6f, -4f, 12f, 8f), new Vec2(0f, -4f));
        }

        /// <summary>Two tables and two chairs in the hall's west half (beauty 1 each); a stool outside it, which doesn't count.</summary>
        private static MapDefinitionBuilder Furnished(MapDefinitionBuilder b)
            => b.Furniture("t1", FurnitureKind.Table, new Vec2(-3.5f, 1f)).Furniture("t2", FurnitureKind.Table, new Vec2(-3.5f, -1.5f))
                .Furniture("c1", FurnitureKind.Chair, new Vec2(-1.6f, 1f)).Furniture("c2", FurnitureKind.Chair, new Vec2(-1.6f, -1.5f))
                .Furniture("out", FurnitureKind.Stool, new Vec2(0f, 10f));

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("[PlaceBeautyValidator] FAILED: " + message);
        }
    }
}
