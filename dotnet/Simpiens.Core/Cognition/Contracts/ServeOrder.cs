namespace Simpiens.Cognition.Contracts
{
    /// <summary>
    /// A hand's part in serving a business's tables (Epic PLACES plan 3, V.2, D9), copied from the business every tick onto its station
    /// order, for cognition: the order it is to serve, what, to whom and where the patron sits, and whether it has the item in hand
    /// already. Default when it serves nothing.
    /// </summary>
    public readonly struct ServeOrder
    {
        public readonly ushort OrderId;
        public readonly EntityId Patron;
        public readonly Simpiens.Simulation.Economy.ItemType Item;

        /// <summary>Where the patron sits: the seat it is carried to.</summary>
        public readonly Vec2 To;

        /// <summary>Its item taken from the shelf, in the hand's hands.</summary>
        public readonly bool Carried;

        public ServeOrder(ushort orderId, EntityId patron, Simpiens.Simulation.Economy.ItemType item, Vec2 to, bool carried)
        {
            OrderId = orderId;
            Patron = patron;
            Item = item;
            To = to;
            Carried = carried;
        }

        public bool IsActive => OrderId != 0;
    }
}
