using System;
using Simpiens.Simulation.World;

namespace Simpiens.Simulation.Places
{
    /// <summary>
    /// The decor in place on the loaded map (Epic PLACES plan 4, E.3): the piece in each of its slots, starting with the map's first
    /// pieces (D3), and each building's beauty from them (<see cref="PlaceRules"/>), computed again whenever a piece changes. The
    /// main thread owns it; the snapshot copies the beauties for cognition. The player's decorating (E.5) changes the pieces here.
    /// </summary>
    public sealed class DecorService
    {
        private MapDefinition _map;
        private DecorKind[] _pieces = Array.Empty<DecorKind>();
        private readonly sbyte[] _beauty = new sbyte[MapDefinition.MaxBuildings];

        /// <summary>Follows <paramref name="map"/>: a new map's slots take its first pieces.</summary>
        public DecorService Follow(MapDefinition map)
        {
            if (ReferenceEquals(map, _map)) return this;
            _map = map;
            _pieces = map == null || map.DecorSlots.Count == 0 ? Array.Empty<DecorKind>() : new DecorKind[map.DecorSlots.Count];
            PlaceRules.FirstPieces(map, _pieces);
            PlaceRules.Beauties(map, _pieces, _beauty);
            return this;
        }

        /// <summary>How many slots the map has.</summary>
        public int Count => _pieces.Length;

        /// <summary>The piece in slot <paramref name="slot"/>; none for an empty slot or one the map hasn't.</summary>
        public DecorKind PieceIn(int slot) => (uint)slot < (uint)_pieces.Length ? _pieces[slot] : DecorKind.None;

        /// <summary>The piece in each slot, in slot order.</summary>
        public ReadOnlySpan<DecorKind> Pieces => _pieces;

        /// <summary>The beauty of building <paramref name="building"/>; 0 for one the map hasn't.</summary>
        public sbyte BeautyOf(int building) => (uint)building < (uint)_beauty.Length ? _beauty[building] : (sbyte)0;

        /// <summary>The beauty of venue <paramref name="venue"/>'s place: its building's, or 0 in a zone (D4).</summary>
        public int VenueBeauty(int venue) => PlaceRules.VenueBeauty(_map, venue, _beauty);

        /// <summary>Every building's beauty, a place per building (the rest 0): what the snapshot copies.</summary>
        public ReadOnlySpan<sbyte> Beauties => _beauty;
    }
}
