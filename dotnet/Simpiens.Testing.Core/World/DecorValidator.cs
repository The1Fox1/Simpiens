using System;
using Simpiens.Core.Session.Layouts;
using Simpiens.Simulation.Places;
using Simpiens.Simulation.World;

namespace Simpiens.Testing.World
{
    /// <summary>
    /// Decor as a table and map data (Epic PLACES plan 4, E.1–E.2, D2–D3): the table (a row a kind, its words in Latin-1, its art key
    /// kebab case and its own, never the sign's, a footprint of a few units, beauty within -10..10, a light with a radius exactly
    /// when it has a warm colour, at least one place it fits); the builder's refusals of a slot (in no building, past its
    /// building's count, of no one place, outside its building, at another place than it stands, in a door's way, on a table, on
    /// another slot, with no room for what fits it, starting with a piece that doesn't fit); a slot's placement (turned on a west
    /// or east wall); and on Floor 1, its slots within their buildings' counts, their first pieces in place. Runs as a test
    /// (ValidatorTests).
    /// </summary>
    public class DecorValidator
    {
        public void RunAllValidationTests()
        {
            TestLog.Log("[DecorValidator] Beginning decor validation...");
            ValidateTheTable();
            ValidateWhereItStands();
            ValidateTheBuilder();
            ValidateASlot();
            ValidateFloorOne();
            TestLog.Log("<color=green>[DecorValidator] ALL 5 TESTS PASSED SUCCESSFULLY!</color>");
        }

        private void ValidateTheTable()
        {
            var keys = new System.Collections.Generic.HashSet<string> { "sign" }; // decor/sign is a building's sign (plan 1, B.4)
            int rows = 0;
            foreach (DecorKind kind in Enum.GetValues(typeof(DecorKind)))
            {
                var row = DecorTable.Get(kind);
                if (kind == DecorKind.None)
                {
                    Assert(row == null, "None has no row.");
                    continue;
                }
                rows++;
                Assert(row != null && row.Kind == kind, $"{kind} has its row.");
                Assert(Latin1(row.Word) && Latin1(row.Title) && row.Word.Length > 0 && row.Title.Length > 0, $"{kind}'s words are there, in Latin-1.");
                Assert(keys.Add(row.ArtKey) && Kebab(row.ArtKey), $"{kind}'s art key '{row.ArtKey}' is kebab case and its own.");
                Assert(row.Width > 0f && row.Depth > 0f && row.Width <= 3f && row.Depth <= 3f, $"{kind}'s footprint is a few units at most ({row.Width} x {row.Depth}).");
                Assert(row.Beauty >= -10 && row.Beauty <= 10, $"{kind}'s beauty is within -10..10.");
                Assert(row.LightRadius >= 0f && row.LightRadius <= 8f, $"{kind}'s light reaches 0 to 8 units ({row.LightRadius}).");
                if (row.Lights)
                    Assert(row.LightColour.A > 0f && row.LightColour.R >= row.LightColour.G && row.LightColour.G >= row.LightColour.B, $"{kind}'s light is warm ({row.LightColour}).");
                else Assert(row.LightColour.Equals(default(Rgba)), $"{kind} gives no light and names no colour.");
            }
            Assert(rows == DecorTable.All.Count && DecorTable.Get((DecorKind)200) == null, "Every row is a kind's; a kind with no row has none.");
            Assert(DecorTable.Get(DecorKind.Lantern).Lights && DecorTable.Get(DecorKind.Torch).Lights && !DecorTable.Get(DecorKind.Rug).Lights,
                "A lantern and a torch give light; a rug doesn't.");
            foreach (var row in DecorTable.All) Assert(!row.LiesFlat || row.Fits == DecorPlace.Floor, $"{row.Kind}: what lies flat lies only on the floor.");
            Assert(DecorTable.Get(DecorKind.Rug).LiesFlat && !DecorTable.Get(DecorKind.Lantern).LiesFlat, "A rug lies flat; a lantern stands.");
            TestLog.Log("[PASS] Test 1: The decor table: a row a kind, words, art keys, footprints, beauty in bounds, light warm where it is given.");
        }

        private void ValidateWhereItStands()
        {
            var places = new[] { DecorPlace.Floor, DecorPlace.Wall, DecorPlace.Corner };
            foreach (var row in DecorTable.All)
            {
                Assert(row.Fits != DecorPlace.None && (row.Fits & ~(DecorPlace.Floor | DecorPlace.Wall | DecorPlace.Corner)) == 0, $"{row.Kind} fits somewhere, and only in known places.");
                foreach (var place in places) Assert(row.FitsIn(place) == ((row.Fits & place) != 0), $"{row.Kind} fits a {place} slot exactly when its row says.");
                Assert(!row.FitsIn(DecorPlace.None), $"{row.Kind} fits no slot of no place.");
            }
            Assert(DecorTable.Get(DecorKind.Rug).FitsIn(DecorPlace.Floor) && !DecorTable.Get(DecorKind.Rug).FitsIn(DecorPlace.Wall), "A rug lies on the floor, never a wall.");
            Assert(DecorTable.Get(DecorKind.Banner).FitsIn(DecorPlace.Wall) && !DecorTable.Get(DecorKind.Banner).FitsIn(DecorPlace.Floor), "A banner hangs on a wall.");
            foreach (var place in places)
            {
                bool any = false;
                foreach (var row in DecorTable.All) any |= row.FitsIn(place);
                Assert(any, $"Some decor fits a {place} slot.");
            }
            TestLog.Log("[PASS] Test 2: Where decor stands: every kind fits a known place, a slot of one place takes what its row names, every place has decor.");
        }

        private void ValidateTheBuilder()
        {
            Assert(BuildingTable.Get(BuildingKind.None).DecorSlots == 0 && BuildingTable.Get(BuildingKind.Bunkhouse).DecorSlots > 0, "A lot has no decor slots; a bunkhouse has some.");
            var map = Hall().DecorSlot("north", "hall", DecorPlace.Wall, new Vec2(-2f, 3.1f), DecorKind.Banner).DecorSlot("floor", "hall", DecorPlace.Floor, new Vec2(1f, 0f), DecorKind.Rug).Build();
            Assert(map.DecorSlots.Count == 2 && map.TryGetDecorSlot("floor", out var floor) && floor.Piece == DecorKind.Rug && !map.TryGetDecorSlot("west", out _), "Slots stand, found by their keys.");
            Refused(b => b.DecorSlot("s", "nowhere", DecorPlace.Wall, new Vec2(0f, 3.1f)), "in no building");
            Refused(b => b.DecorSlot("a", "hall", DecorPlace.Wall, new Vec2(-3f, 3.1f)).DecorSlot("b", "hall", DecorPlace.Wall, new Vec2(3f, 3.1f))
                .DecorSlot("c", "hall", DecorPlace.Floor, new Vec2(0f, 0f)).DecorSlot("d", "hall", DecorPlace.Corner, new Vec2(5f, 3f)), "past its building's count");
            Refused(b => b.Lot("lot", new RectF(10f, -4f, 6f, 6f), new Vec2(13f, -4f)).DecorSlot("s", "lot", DecorPlace.Floor, new Vec2(13f, -1f)), "in an empty lot");
            Refused(b => b.DecorSlot("s", "hall", DecorPlace.Floor | DecorPlace.Wall, new Vec2(0f, 0f)), "of no one place");
            Refused(b => b.DecorSlot("s", "hall", DecorPlace.Floor, new Vec2(10f, 0f)), "outside its building");
            Refused(b => b.DecorSlot("s", "hall", DecorPlace.Wall, new Vec2(0f, 0f)), "at a wall it doesn't stand by");
            Refused(b => b.DecorSlot("s", "hall", DecorPlace.Floor, new Vec2(5.1f, 0f)), "on the floor by a wall");
            Refused(b => b.DecorSlot("s", "hall", DecorPlace.Wall, new Vec2(1.5f, -3.1f)), "in its door's way");
            Refused(b => b.Furniture("table", FurnitureKind.Table, new Vec2(0f, 0f)).DecorSlot("s", "hall", DecorPlace.Floor, new Vec2(0.2f, 0.2f)), "on a table");
            Refused(b => b.DecorSlot("a", "hall", DecorPlace.Wall, new Vec2(2f, 3.1f)).DecorSlot("b", "hall", DecorPlace.Wall, new Vec2(2.5f, 3.1f)), "on another slot");
            Refused(b => b.DecorSlot("s", "hall", DecorPlace.Floor, new Vec2(-4.7f, 0f)), "with no room for a rug clear of the walls");
            Refused(b => b.DecorSlot("s", "hall", DecorPlace.Wall, new Vec2(0f, 3.1f), DecorKind.Rug), "starting with a rug on a wall");
            Refused(b => b.DecorSlot("hall", "hall", DecorPlace.Wall, new Vec2(0f, 3.1f)), "with a key taken");
            TestLog.Log("[PASS] Test 3: The builder refuses a slot in no building or a lot, past its count, of no one place, outside, at the wrong place, in a door's way, on a table or a slot, without room, or with a piece that doesn't fit.");
        }

        private void ValidateASlot()
        {
            var map = Hall().DecorSlot("north", "hall", DecorPlace.Wall, new Vec2(-2f, 3.1f), DecorKind.Banner)
                .DecorSlot("west", "hall", DecorPlace.Wall, new Vec2(-5.1f, 1f))
                .DecorSlot("corner", "hall", DecorPlace.Corner, new Vec2(5f, 3f), DecorKind.Plant).Build();
            map.TryGetDecorSlot("north", out var north);
            map.TryGetDecorSlot("west", out var west);
            map.TryGetDecorSlot("corner", out var corner);
            Assert(!north.Turned && west.Turned && !corner.Turned, "A slot on a west or east wall is turned; on a north wall or in a corner it isn't.");
            Assert(north.FootprintOf(DecorKind.Banner) == new RectF(-2.5f, 3f, 1f, 0.2f) && west.FootprintOf(DecorKind.Banner) == new RectF(-5.2f, 0.5f, 0.2f, 1f),
                $"A banner runs along its wall ({north.FootprintOf(DecorKind.Banner)}, {west.FootprintOf(DecorKind.Banner)}).");
            Assert(north.Takes(DecorKind.Torch) && !north.Takes(DecorKind.Rug) && corner.Takes(DecorKind.Plant) && !corner.Takes(DecorKind.Banner) && !west.Takes(DecorKind.None),
                "A slot takes what fits its place, and never nothing.");
            Assert(north.Building == 0 && west.Piece == DecorKind.None && corner.Piece == DecorKind.Plant, "Each knows its building and its first piece.");
            TestLog.Log("[PASS] Test 4: A slot: turned on a west or east wall, a piece's footprint along it, what it takes, its building and first piece.");
        }

        private void ValidateFloorOne()
        {
            var map = Floor1Layout.Definition;
            var counts = new int[map.Buildings.Count];
            int pieces = 0;
            for (int i = 0; i < map.DecorSlots.Count; i++)
            {
                var slot = map.DecorSlots[i];
                var building = map.Buildings[slot.Building];
                counts[slot.Building]++;
                Assert(building.Contains(slot.Position) && map.BuildingAt(slot.Position) == slot.Building, $"Floor 1's '{slot.Key}' stands inside '{building.Key}'.");
                Assert(slot.Piece == DecorKind.None || slot.Takes(slot.Piece), $"Floor 1's '{slot.Key}' starts with a piece that fits it.");
                foreach (var row in DecorTable.All)
                    if (slot.Takes(row.Kind)) Assert(!InAWall(map, slot.FootprintOf(row.Kind)), $"Floor 1's '{slot.Key}' has room for a {row.Word} clear of every wall.");
                if (slot.Piece != DecorKind.None) pieces++;
            }
            for (int b = 0; b < map.Buildings.Count; b++)
                Assert(counts[b] <= map.Buildings[b].Row.DecorSlots && (map.Buildings[b].IsLot || counts[b] > 0), $"Floor 1's '{map.Buildings[b].Key}' has slots within its row's count ({counts[b]}).");
            Assert(map.TryGetDecorSlot("tavern.decor.door", out var door) && door.Piece == DecorKind.Lantern && map.TryGetDecorSlot("tavern.decor.rug", out var rug) && rug.Piece == DecorKind.Rug,
                "The tavern hall starts with a lantern by its door and a rug between its tables.");
            Assert(pieces > 0 && pieces < map.DecorSlots.Count, $"Floor 1 starts with a few pieces and room for more ({pieces} of {map.DecorSlots.Count}).");
            TestLog.Log($"[PASS] Test 5: Floor 1's {map.DecorSlots.Count} decor slots stand inside their buildings within their counts, with room for what fits them; {pieces} first pieces in place.");
        }

        private static readonly RectF Bounds = new RectF(-30f, -30f, 60f, 60f);

        private static bool InAWall(MapDefinition map, RectF footprint)
        {
            for (int w = 0; w < map.Walls.Count; w++) if (map.Walls[w].Solid.Overlaps(footprint)) return true;
            return false;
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

        private static void Refused(Func<MapDefinitionBuilder, MapDefinitionBuilder> add, string what)
        {
            try
            {
                add(Hall()).Build();
            }
            catch (InvalidOperationException)
            {
                return;
            }
            throw new InvalidOperationException($"[DecorValidator] FAILED: the builder took a decor slot {what}.");
        }

        private static bool Latin1(string text)
        {
            foreach (char c in text) if (c > 0xFF) return false;
            return true;
        }

        private static bool Kebab(string key)
        {
            if (string.IsNullOrEmpty(key) || key[0] == '-' || key[^1] == '-') return false;
            foreach (char c in key) if (!(c >= 'a' && c <= 'z') && c != '-') return false;
            return true;
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("[DecorValidator] FAILED: " + message);
        }
    }
}
