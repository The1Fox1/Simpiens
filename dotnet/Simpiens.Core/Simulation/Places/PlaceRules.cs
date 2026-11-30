using System;
using Simpiens.Simulation.World;

namespace Simpiens.Simulation.Places
{
    /// <summary>
    /// A place's beauty (Epic PLACES plan 4, E.3, D4; RimWorld's impressiveness, smaller): computed, never saved, from the map and the
    /// decor in place. A building's is the beauty of the furniture and decor inside it, times <see cref="BeautyPerUnit"/>, over
    /// its floor area, rounded and held within -10 and 10, so a small room is made pleasant by less than a large one. A venue's
    /// place is the building its centre stands in; a zone's beauty is 0 until decor reaches zones. Pure: the main thread computes
    /// it for the snapshot, which carries each building's, so cognition reads the same number.
    /// </summary>
    public static class PlaceRules
    {
        /// <summary>How much a point of a piece's beauty is worth over a unit of floor: 30, so the tavern hall's 130 units take 13 points for a beauty of 3.</summary>
        public const int BeautyPerUnit = 30;

        public const int MinBeauty = -10, MaxBeauty = 10;

        /// <summary>The beauty from which a place is pleasant (D5): "A pleasant room".</summary>
        public const int Pleasant = 3;

        /// <summary>The beauty at which a place is dreary (D5): "A dreary room".</summary>
        public const int Dreary = -3;

        /// <summary>
        /// The pieces' beauty inside building <paramref name="building"/>: its furniture's and the decor in its slots
        /// (<paramref name="decor"/>, the piece in each of the map's slots, in slot order).
        /// </summary>
        public static int PiecesBeauty(MapDefinition map, int building, ReadOnlySpan<DecorKind> decor)
        {
            if (map == null || (uint)building >= (uint)map.Buildings.Count) return 0;
            int sum = 0;
            var furniture = map.Furniture;
            for (int i = 0; i < furniture.Count; i++) if (furniture[i].Building == building) sum += furniture[i].Row.Beauty;
            var slots = map.DecorSlots;
            for (int i = 0; i < slots.Count && i < decor.Length; i++)
            {
                if (slots[i].Building != building) continue;
                var row = DecorTable.Get(decor[i]);
                if (row != null) sum += row.Beauty;
            }
            return sum;
        }

        /// <summary>The beauty of building <paramref name="building"/> with <paramref name="decor"/> in place: its pieces' over its floor area, within -10..10.</summary>
        public static sbyte Beauty(MapDefinition map, int building, ReadOnlySpan<DecorKind> decor)
        {
            if (map == null || (uint)building >= (uint)map.Buildings.Count) return 0;
            var footprint = map.Buildings[building].Footprint;
            int area = Math.Max(1, (int)(footprint.Width * footprint.Height)); // footprints lie on the wall grid: whole units
            return BeautyOver(PiecesBeauty(map, building, decor), area);
        }

        /// <summary>Every building's beauty, into <paramref name="into"/> (a place per building; the rest 0).</summary>
        public static void Beauties(MapDefinition map, ReadOnlySpan<DecorKind> decor, Span<sbyte> into)
        {
            into.Clear();
            if (map == null) return;
            for (int b = 0; b < map.Buildings.Count && b < into.Length; b++) into[b] = Beauty(map, b, decor);
        }

        /// <summary>The pieces each of the map's slots starts with (D3), into <paramref name="into"/>, in slot order.</summary>
        public static void FirstPieces(MapDefinition map, Span<DecorKind> into)
        {
            into.Clear();
            if (map == null) return;
            for (int i = 0; i < map.DecorSlots.Count && i < into.Length; i++) into[i] = map.DecorSlots[i].Piece;
        }

        /// <summary>The building venue <paramref name="venue"/>'s centre stands in, or -1 for one in the open (a zone's).</summary>
        public static int PlaceOfVenue(MapDefinition map, int venue)
            => map == null || (uint)venue >= (uint)map.Venues.Count ? -1 : map.BuildingAt(map.Venues[venue].Position);

        /// <summary>The beauty of venue <paramref name="venue"/>'s place from the buildings' <paramref name="beauties"/>: its building's, or 0 in a zone.</summary>
        public static int VenueBeauty(MapDefinition map, int venue, ReadOnlySpan<sbyte> beauties)
        {
            int building = PlaceOfVenue(map, venue);
            return building >= 0 && building < beauties.Length ? beauties[building] : 0;
        }

        /// <summary>
        /// The rule's arithmetic: pieces worth <paramref name="piecesBeauty"/> on <paramref name="area"/> units of floor make a beauty
        /// of their worth times <see cref="BeautyPerUnit"/> over the area, rounded half away from zero, within -10..10.
        /// </summary>
        public static sbyte BeautyOver(int piecesBeauty, int area)
        {
            area = Math.Max(1, area);
            int scaled = piecesBeauty * BeautyPerUnit;
            int value = scaled >= 0 ? (scaled + area / 2) / area : -((-scaled + area / 2) / area);
            return (sbyte)Math.Clamp(value, MinBeauty, MaxBeauty);
        }
    }
}
