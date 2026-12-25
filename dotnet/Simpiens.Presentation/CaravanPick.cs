using Simpiens.Simulation.Economy;

namespace Simpiens.Presentation
{
    /// <summary>
    /// Synthetic pick identifier for the trade caravan on the map (Epic LIFE-3, L8.3, A2),
    /// following <see cref="StationPick"/> and <see cref="BuildingPick"/>.
    /// </summary>
    public static class CaravanPick
    {
        public static EntityId Id => CaravanPersona.SyntheticId;

        public static bool IsCaravan(EntityId id) => id == Id;
    }
}
