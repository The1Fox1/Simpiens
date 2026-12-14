using System;
using System.Collections.Generic;
using System.Globalization;
using Simpiens.Simulation.Places;
using Simpiens.Simulation.World;

namespace Simpiens.Presentation.Dashboard
{
    /// <summary>
    /// A crawler's or place's words for what the player reads (Epic PLACES plan 4, W.1, D9): "At the Tavern Hall" inside a
    /// building, "In the Outpost Square" in a zone, and why a building's beauty reads as it does ("Two lanterns, a rug: pleasant").
    /// Read from the map and the tables, never stored.
    /// </summary>
    public static class PlaceTexts
    {
        private static readonly string[] SmallNumbers =
        {
            "", "a", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "eleven", "twelve"
        };

        /// <summary>Where <paramref name="position"/> stands: inside a building first, else its zone; empty off any named zone.</summary>
        public static string Of(MapDefinition map, Vec2 position)
        {
            if (map == null) return string.Empty;
            int building = map.BuildingAt(position);
            if (building >= 0) return "At the " + BuildingTable.Get(map.Buildings[building].Kind).Title;
            var sector = map.FindSector(position);
            if (sector.Id == 0 || string.IsNullOrEmpty(sector.Name)) return string.Empty;
            string name = sector.Name.StartsWith("The ", StringComparison.OrdinalIgnoreCase) ? sector.Name.Substring(4) : sector.Name;
            return "In the " + name;
        }

        /// <summary>What a crawler is doing with where it is: "Working · At the Tavern Hall".</summary>
        public static string WithDoing(string doing, string place)
        {
            if (string.IsNullOrEmpty(place)) return doing ?? string.Empty;
            if (string.IsNullOrEmpty(doing)) return place;
            return doing + " · " + place;
        }

        /// <summary>A place's beauty band in a word: "pleasant", "dreary" or "plain".</summary>
        public static string BeautyBand(int beauty)
            => beauty >= PlaceRules.Pleasant ? "pleasant" : beauty <= PlaceRules.Dreary ? "dreary" : "plain";

        /// <summary>
        /// Why building <paramref name="building"/>'s beauty reads as <paramref name="beauty"/> with <paramref name="decor"/> in
        /// place: its decor kinds first, then its furniture with non-zero beauty, followed by the band ("Two lanterns, a rug: pleasant").
        /// </summary>
        public static string BeautyReason(MapDefinition map, int building, ReadOnlySpan<DecorKind> decor, int beauty)
        {
            string band = BeautyBand(beauty);
            if (map == null || (uint)building >= (uint)map.Buildings.Count) return "Nothing here: " + band;

            var parts = new List<string>(8);
            var slots = map.DecorSlots;
            foreach (var row in DecorTable.All)
            {
                int count = 0;
                for (int i = 0; i < slots.Count && i < decor.Length; i++)
                {
                    if (slots[i].Building == building && decor[i] == row.Kind) count++;
                }
                if (count > 0) parts.Add(Phrase(count, row.Word));
            }
            var furniture = map.Furniture;
            foreach (var row in FurnitureTable.All)
            {
                if (row.Beauty == 0) continue;
                int count = 0;
                for (int i = 0; i < furniture.Count; i++)
                {
                    if (furniture[i].Building == building && furniture[i].Kind == row.Kind) count++;
                }
                if (count > 0) parts.Add(Phrase(count, row.Word));
            }
            if (parts.Count == 0) return "Nothing here: " + band;
            string joined = string.Join(", ", parts);
            return char.ToUpperInvariant(joined[0]) + joined.Substring(1) + ": " + band;
        }

        private static string Phrase(int count, string word)
        {
            if (count == 1)
            {
                char first = string.IsNullOrEmpty(word) ? 'x' : char.ToLowerInvariant(word[0]);
                string article = first is 'a' or 'e' or 'i' or 'o' or 'u' ? "an " : "a ";
                return article + word;
            }
            string plural = Plural(word);
            string number = count < SmallNumbers.Length ? SmallNumbers[count] : count.ToString(CultureInfo.InvariantCulture);
            return number + " " + plural;
        }

        private static string Plural(string word)
        {
            if (string.IsNullOrEmpty(word)) return word;
            if (word.EndsWith("ch", StringComparison.Ordinal) || word.EndsWith("sh", StringComparison.Ordinal)
                || word.EndsWith("s", StringComparison.Ordinal) || word.EndsWith("x", StringComparison.Ordinal)
                || word.EndsWith("z", StringComparison.Ordinal))
                return word + "es";
            if (word.Length >= 2 && word[^1] == 'y')
            {
                char prev = char.ToLowerInvariant(word[^2]);
                if (prev is not ('a' or 'e' or 'i' or 'o' or 'u')) return word.Substring(0, word.Length - 1) + "ies";
            }
            return word + "s";
        }
    }
}
