using System.Globalization;
using Simpiens.Simulation;
using Simpiens.Simulation.Items;
using Simpiens.Simulation.Places;

namespace Simpiens.Presentation.Dashboard
{
    /// <summary>
    /// A crawler's job at a business in the player's words (Epic PLACES plan 3, L.1, D12), from the rows: "Innkeeper of the Tavern Hall",
    /// "Server at the Tavern Hall", "Cook at the Tavern Hall"; empty for a crawler with no business job. Read, never kept.
    /// </summary>
    public static class JobTexts
    {
        /// <summary>Its job at a business, or empty.</summary>
        public static string Of(ISimulationManager sim, EntityId crawler)
        {
            var businesses = sim?.Businesses;
            var map = businesses?.Map;
            if (businesses == null || map == null || crawler == default) return string.Empty;
            int owned = businesses.IndexOfOwner(crawler);
            if (owned >= 0) return Capital(BuildingTable.Get(map.Buildings[businesses[owned].Building].Kind).OwnerWord) + " of the " + TitleOf(map, businesses, owned);
            if (sim.Workshops == null || !sim.Workshops.TryGetContract(crawler, out var contract) || contract.ForPatron) return string.Empty;
            int business = businesses.IndexOfStation(contract.StationIndex);
            if (business < 0 || (uint)contract.StationIndex >= (uint)map.Stations.Count) return string.Empty;
            return Capital(StationTable.Get(map.Stations[contract.StationIndex].Kind).HandWord) + " at the " + TitleOf(map, businesses, business);
        }

        /// <summary>Its job with its wage, for the dossier's line: "Server at the Tavern Hall, 6g a closing"; the owner's without a wage.</summary>
        public static string Line(ISimulationManager sim, EntityId crawler)
        {
            string job = Of(sim, crawler);
            if (job.Length == 0 || sim.Businesses.IndexOfOwner(crawler) >= 0) return job;
            return sim.Workshops.TryGetContract(crawler, out var contract) ? job + string.Format(CultureInfo.InvariantCulture, ", {0}g a closing", contract.Wage) : job;
        }

        private static string TitleOf(Simpiens.Simulation.World.MapDefinition map, BusinessService businesses, int business) =>
            BuildingTable.Get(map.Buildings[businesses[business].Building].Kind).Title;

        private static string Capital(string word) => string.IsNullOrEmpty(word) ? "Hand" : char.ToUpperInvariant(word[0]) + word.Substring(1);
    }
}
