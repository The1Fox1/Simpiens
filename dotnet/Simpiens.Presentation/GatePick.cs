using Simpiens.Simulation.World;

namespace Simpiens.Presentation
{
    /// <summary>
    /// Synthetic pick ids for each floor's descent gate (Epic 12, D3.1), following
    /// <see cref="StationPick"/>, <see cref="BuildingPick"/>, and <see cref="CaravanPick"/>.
    /// </summary>
    public static class GatePick
    {
        private const uint Tag0 = 0x47415445; // "GATE"
        private const uint Tag1 = 0x444F4F52; // "DOOR"

        /// <summary>The pick id of POI <paramref name="poiIndex"/> when it is a descent gate.</summary>
        public static EntityId Of(int poiIndex) => new EntityId(Tag0, Tag1, 0u, (uint)poiIndex + 1u);

        /// <summary>Which POI index in <paramref name="map"/> <paramref name="id"/> picks; false for anything else.</summary>
        public static bool TryIndex(EntityId id, MapDefinition map, out int poiIndex)
        {
            if (map != null)
            {
                var pois = map.Pois;
                for (int i = 0; i < pois.Count; i++)
                {
                    if (pois[i].Kind != PoiKind.DescentGate) continue;
                    if (Of(i) != id) continue;
                    poiIndex = i;
                    return true;
                }
            }
            poiIndex = -1;
            return false;
        }
    }
}
