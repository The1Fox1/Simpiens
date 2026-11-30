namespace Simpiens.Simulation.Places
{
    /// <summary>
    /// The rule for the player's decorating (Epic PLACES plan 4, E.5, D6): a piece is bought for a free slot it fits, paid from the
    /// stall's treasury, and taken out of a slot that holds one, with no refund. Decides and explains; changes nothing
    /// (<see cref="DecorService"/> acts on its verdict).
    /// </summary>
    public static class DecorRules
    {
        public enum Check : byte
        {
            Ok = 0,
            /// <summary>The map has no such slot.</summary>
            NoSuchSlot = 1,
            /// <summary>No such kind, or one that can't be bought (priced 0).</summary>
            NoSuchKind = 2,
            /// <summary>The kind doesn't fit the slot's place (a rug on a wall).</summary>
            DoesNotFit = 3,
            /// <summary>The slot already holds a piece: take it out first.</summary>
            SlotTaken = 4,
            /// <summary>Nothing to take out.</summary>
            SlotEmpty = 5,
            /// <summary>No stall to pay from.</summary>
            NoStall = 6,
            /// <summary>The stall's treasury doesn't hold the price.</summary>
            CannotAfford = 7,
        }

        /// <summary>The verdict on buying <paramref name="kind"/> for slot <paramref name="slot"/> at <paramref name="price"/> with <paramref name="treasury"/> in the stall (none without one).</summary>
        public static Check CheckPlace(Simpiens.Simulation.World.MapDefinition map, System.ReadOnlySpan<DecorKind> pieces, int slot, DecorKind kind, ushort price, bool hasStall, uint treasury)
        {
            if (map == null || (uint)slot >= (uint)map.DecorSlots.Count) return Check.NoSuchSlot;
            if (DecorTable.Get(kind) == null || price == 0) return Check.NoSuchKind;
            if (!map.DecorSlots[slot].Takes(kind)) return Check.DoesNotFit;
            if (slot < pieces.Length && pieces[slot] != DecorKind.None) return Check.SlotTaken;
            if (!hasStall) return Check.NoStall;
            if (treasury < price) return Check.CannotAfford;
            return Check.Ok;
        }

        /// <summary>The verdict on taking the piece out of slot <paramref name="slot"/>.</summary>
        public static Check CheckTakeOut(Simpiens.Simulation.World.MapDefinition map, System.ReadOnlySpan<DecorKind> pieces, int slot)
        {
            if (map == null || (uint)slot >= (uint)map.DecorSlots.Count) return Check.NoSuchSlot;
            if (slot >= pieces.Length || pieces[slot] == DecorKind.None) return Check.SlotEmpty;
            return Check.Ok;
        }

        /// <summary>A refusal in the player's words; empty for <see cref="Check.Ok"/>.</summary>
        public static string Describe(Check check, DecorKind kind = DecorKind.None, ushort price = 0) => check switch
        {
            Check.Ok => string.Empty,
            Check.NoSuchSlot => "There is no such place for decor.",
            Check.NoSuchKind => "That decor can't be bought.",
            Check.DoesNotFit => $"A {DecorTable.Get(kind)?.Word ?? "piece"} doesn't fit there.",
            Check.SlotTaken => "Something already stands there: take it out first.",
            Check.SlotEmpty => "Nothing stands there.",
            Check.NoStall => "There is no stall to pay from.",
            Check.CannotAfford => $"The stall's treasury doesn't hold {price}g.",
            _ => check.ToString(),
        };
    }
}
