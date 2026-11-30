using MemoryPack;
using Simpiens.Simulation.Places;

namespace Simpiens.Simulation.Persistence
{
    /// <summary>
    /// The businesses in a save (Epic PLACES plan 3, B.1, D2; format 16), written and read by <see cref="BusinessService"/>: one record
    /// per business building, in the map's building order, each with its owner and its account (the till and the shelf).
    /// </summary>
    [MemoryPackable]
    public sealed partial class BusinessSave
    {
        public BusinessState[] Businesses { get; set; }
    }
}
