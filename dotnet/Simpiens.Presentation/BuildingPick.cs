using Simpiens.Simulation.World;

namespace Simpiens.Presentation
{
    /// <summary>
    /// The ids a click picks a building by (Epic PLACES plan 4, W.3, D11): each building's sign carries a pick id of its
    /// own in a pattern neither seeded simulation entities nor stations (<see cref="StationPick"/>) take.
    /// </summary>
    public static class BuildingPick
    {
        private const uint Tag0 = 0x424C4447; // "BLDG"
        private const uint Tag1 = 0x494E4721; // "ING!"

        /// <summary>The pick id of building <paramref name="index"/> on the map.</summary>
        public static EntityId Of(int index) => new EntityId(Tag0, Tag1, 0u, (uint)index + 1u);

        /// <summary>Which building in <paramref name="map"/> <paramref name="id"/> picks; false for anything else.</summary>
        public static bool TryIndex(EntityId id, MapDefinition map, out int index)
        {
            if (map != null)
            {
                for (int i = 0; i < map.Buildings.Count; i++)
                {
                    if (Of(i) != id) continue;
                    index = i;
                    return true;
                }
            }
            index = -1;
            return false;
        }
    }
}
