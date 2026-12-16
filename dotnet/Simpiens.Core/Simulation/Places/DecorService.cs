using System;
using Simpiens.Diagnostics;
using Simpiens.Simulation.World;
using ZLogger;

namespace Simpiens.Simulation.Places
{
    /// <summary>
    /// The decor in place on the loaded map (Epic PLACES plan 4, E.3): the piece in each of its slots, starting with the map's first
    /// pieces (D3), and each building's beauty from them (<see cref="PlaceRules"/>), computed again whenever a piece changes. The
    /// main thread owns it; the snapshot copies the beauties for cognition. The player's decorating (E.5, D6) changes the pieces
    /// here, paid from the stall's treasury into the <see cref="SinkName"/> sink; the pieces are saved in their own block.
    /// </summary>
    public sealed class DecorService
    {
        /// <summary>The ledger's name for gold the player spends on decor.</summary>
        public const string SinkName = "Decor";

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

        private static Simpiens.Simulation.Economy.DecorTuning Tuning(Simpiens.Simulation.Workshops.IWorkshopHost host) => host?.Economy?.Decor ?? Simpiens.Simulation.Economy.DecorTuning.Default;

        /// <summary>The rule's verdict on buying <paramref name="kind"/> for slot <paramref name="slot"/> now, without acting.</summary>
        public DecorRules.Check CanPlace(Simpiens.Simulation.Workshops.IWorkshopHost host, int slot, DecorKind kind)
        {
            bool hasStall = host?.ActiveStalls != null && host.ActiveStalls.Count > 0;
            return DecorRules.CheckPlace(_map, _pieces, slot, kind, Tuning(host).PriceOf(kind), hasStall, hasStall ? host.ActiveStalls[0].TreasuryGold : 0u);
        }

        /// <summary>
        /// The player buys <paramref name="kind"/> for slot <paramref name="slot"/> (D6): the stall pays its price, which leaves the economy
        /// as the <see cref="SinkName"/> sink; the piece stands and its building's beauty is computed again. Refused, it changes nothing.
        /// </summary>
        public DecorRules.Check Place(Simpiens.Simulation.Workshops.IWorkshopHost host, int slot, DecorKind kind, uint tick)
        {
            var check = CanPlace(host, slot, kind);
            ushort price = Tuning(host).PriceOf(kind);
            if (check != DecorRules.Check.Ok)
            {
                SimLog.Economy.ZLogWarning($"Decor refused for slot {slot}: {check} ({DecorRules.Describe(check, kind, price)})");
                return check;
            }
            var stall = host.ActiveStalls[0];
            host.UpdateStall(stall.WithTreasury(stall.TreasuryGold - price));
            host.EconomyLedger?.RecordSink(price, SinkName);
            _pieces[slot] = kind;
            PlaceRules.Beauties(_map, _pieces, _beauty);
            SimLog.Economy.ZLogInformation($"A {kind} was put up at {_map.DecorSlots[slot].Key} for {price}g at tick {tick} (treasury now {stall.TreasuryGold - price}g)");
            return DecorRules.Check.Ok;
        }

        /// <summary>The player takes the piece out of slot <paramref name="slot"/> (D6): it is gone, with no refund; the building's beauty is computed again.</summary>
        public DecorRules.Check TakeOut(int slot, uint tick)
        {
            var check = DecorRules.CheckTakeOut(_map, _pieces, slot);
            if (check != DecorRules.Check.Ok)
            {
                SimLog.Economy.ZLogWarning($"Decor take-out refused for slot {slot}: {check} ({DecorRules.Describe(check)})");
                return check;
            }
            var was = _pieces[slot];
            _pieces[slot] = DecorKind.None;
            PlaceRules.Beauties(_map, _pieces, _beauty);
            SimLog.Economy.ZLogInformation($"The {was} at {_map.DecorSlots[slot].Key} was taken out at tick {tick}");
            return DecorRules.Check.Ok;
        }

        /// <summary>Writes the piece in each slot into <paramref name="save"/>.</summary>
        public void CaptureTo(Simpiens.Simulation.Persistence.DecorSave save)
        {
            if (save == null) return;
            var pieces = new byte[_pieces.Length];
            for (int i = 0; i < pieces.Length; i++) pieces[i] = (byte)_pieces[i];
            save.Pieces = pieces;
        }

        /// <summary>
        /// Puts a save's pieces back (a load; <see cref="Check"/> has passed it), and computes the beauties again. A save with no decor
        /// block keeps the map's first pieces.
        /// </summary>
        public void RestoreFrom(Simpiens.Simulation.Persistence.DecorSave save)
        {
            PlaceRules.FirstPieces(_map, _pieces);
            if (save?.Pieces != null)
            {
                for (int i = 0; i < _pieces.Length && i < save.Pieces.Length; i++) _pieces[i] = (DecorKind)save.Pieces[i];
            }
            PlaceRules.Beauties(_map, _pieces, _beauty);
        }

        /// <summary>Why a save's decor doesn't fit <paramref name="map"/> (a slot count other than the map's, a kind it hasn't, a piece in a slot it doesn't fit), or null.</summary>
        public static string Check(Simpiens.Simulation.Persistence.DecorSave save, MapDefinition map)
        {
            if (save?.Pieces == null) return null;
            int slots = map?.DecorSlots.Count ?? 0;
            if (save.Pieces.Length != slots) return $"{save.Pieces.Length} decor slots, where the map has {slots}";
            for (int i = 0; i < slots; i++)
            {
                var kind = (DecorKind)save.Pieces[i];
                if (kind == DecorKind.None) continue;
                if (DecorTable.Get(kind) == null) return $"decor of kind {save.Pieces[i]} in '{map.DecorSlots[i].Key}'";
                if (!map.DecorSlots[i].Takes(kind)) return $"a {kind} in '{map.DecorSlots[i].Key}', which it doesn't fit";
            }
            return null;
        }
    }
}
