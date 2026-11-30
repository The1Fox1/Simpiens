using MemoryPack;

namespace Simpiens.Simulation.Persistence
{
    /// <summary>
    /// The decor in place in a save (Epic PLACES plan 4, E.5, D6; format 17), written and read by
    /// <see cref="Simpiens.Simulation.Places.DecorService"/>: the piece in each of the map's decor slots, a byte a slot in slot order.
    /// </summary>
    [MemoryPackable]
    public sealed partial class DecorSave
    {
        public byte[] Pieces { get; set; }
    }
}
