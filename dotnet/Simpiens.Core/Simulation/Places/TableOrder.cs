using Simpiens.Simulation.Economy;

namespace Simpiens.Simulation.Places
{
    /// <summary>Where an order at a business's table stands (Epic PLACES plan 3, V.1–V.3, D8, D9).</summary>
    public enum OrderState : byte
    {
        /// <summary>Placed; nobody serves it yet.</summary>
        Waiting = 0,
        /// <summary>A hand at the bar is to serve it.</summary>
        Assigned = 1,
        /// <summary>Its item taken from the shelf, in its server's hands on the way.</summary>
        Carried = 2,
        /// <summary>Handed over and paid for: the patron's spell begins.</summary>
        Served = 3,
    }

    /// <summary>
    /// An order at a business's table (Epic PLACES plan 3, V.1, D8): who ordered what, at which seat, when, and who serves it. Work in
    /// progress, held by <see cref="BusinessService"/> and never saved: after a load, patrons and servers decide afresh.
    /// </summary>
    public struct TableOrder
    {
        public ushort Id;
        public byte Business;
        public EntityId Patron;
        public int Venue;
        public int Seat;
        public Vec2 SeatPosition;
        public ItemType Item;
        public uint Tick;
        public EntityId Server;
        public OrderState State;
    }
}
