using System;
using Simpiens.Simulation.Places;

namespace Simpiens.Testing.World
{
    /// <summary>
    /// Decor as a table (Epic PLACES plan 4, E.1, D2): a row a kind, its words in Latin-1, its art key kebab case and its own (never
    /// the sign's), a footprint of a few units, beauty within -10..10, a light with a radius exactly when it has a warm colour, and
    /// at least one place it fits, a slot of one place fitting what the row names. Runs as a test (ValidatorTests).
    /// </summary>
    public class DecorValidator
    {
        public void RunAllValidationTests()
        {
            TestLog.Log("[DecorValidator] Beginning decor validation...");
            ValidateTheTable();
            ValidateWhereItStands();
            TestLog.Log("<color=green>[DecorValidator] ALL 2 TESTS PASSED SUCCESSFULLY!</color>");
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
