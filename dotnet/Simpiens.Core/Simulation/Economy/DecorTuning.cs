using System.Runtime.CompilerServices;
using Simpiens.Simulation.Places;

namespace Simpiens.Simulation.Economy
{
    /// <summary>A decor kind's price, by kind (Epic PLACES plan 4, E.5): a place per <see cref="DecorKind"/> value below 16.</summary>
    [InlineArray(DecorTuning.Capacity)]
    public struct DecorPrices
    {
        private ushort _first;
    }

    /// <summary>
    /// Decor's numbers (Epic PLACES plan 4, E.5, D6), in the session's economy: what the player pays the stall's treasury for a piece,
    /// which leaves the economy as the <see cref="DecorService.SinkName"/> sink. A kind priced 0 can't be bought. Taken out, a piece
    /// is gone: no refund.
    /// </summary>
    public readonly struct DecorTuning
    {
        /// <summary>Decor kinds below this have a price (the kind is a byte; kinds are never reused).</summary>
        public const int Capacity = 16;

        private readonly DecorPrices _prices;

        private DecorTuning(in DecorPrices prices) => _prices = prices;

        /// <summary>What a piece of <paramref name="kind"/> costs; 0 for a kind that can't be bought.</summary>
        public ushort PriceOf(DecorKind kind) => (int)kind > 0 && (int)kind < Capacity ? _prices[(int)kind] : (ushort)0;

        /// <summary>A copy in which a piece of <paramref name="kind"/> costs <paramref name="price"/>.</summary>
        public DecorTuning WithPrice(DecorKind kind, ushort price)
        {
            if ((int)kind <= 0 || (int)kind >= Capacity) return this;
            var prices = _prices;
            prices[(int)kind] = price;
            return new DecorTuning(prices);
        }

        /// <summary>
        /// The live game's prices: a torch 15g, a potted plant 20g, a lantern 25g, a banner 35g, a rug 45g, a trophy 60g, about the
        /// price of a station's fit-out for a room made pleasant (the tavern hall's three empty slots filled: 95g to 110g).
        /// </summary>
        public static DecorTuning Default => default(DecorTuning)
            .WithPrice(DecorKind.Lantern, 25).WithPrice(DecorKind.Torch, 15).WithPrice(DecorKind.Banner, 35)
            .WithPrice(DecorKind.Rug, 45).WithPrice(DecorKind.Plant, 20).WithPrice(DecorKind.Trophy, 60);
    }
}
