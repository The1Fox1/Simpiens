using System.Runtime.InteropServices;
using Simpiens.Simulation.Economy;

namespace Simpiens.Simulation.Places
{
    /// <summary>
    /// One business (Epic PLACES plan 3, B.1, D2): a building a resident owns and runs, its stations its own. Plain data, saved as raw
    /// memory in its own block (format 16), one per business building of the map, in the map's order.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct BusinessState
    {
        /// <summary>The business's building: an index into the map's buildings.</summary>
        public byte Building;

        /// <summary>Its till had its seed, at its first opening (B.3, D4): a business reopened under a new owner keeps its till.</summary>
        public bool Seeded;

        /// <summary>Who owns it (D3); none while nobody does.</summary>
        public EntityId Owner;

        /// <summary>
        /// Its own account (D2): the stall's record, never registered with the market. Its treasury is the till; its goods are the shelf,
        /// what it serves and what its stations make from.
        /// </summary>
        public TradeStallData Account;

        /// <summary>The routine day (since day 1) whose takings the owner last took (D4); 0 before the first.</summary>
        public ushort ProfitDay;

        public readonly bool IsOwned => Owner != default;
    }
}
