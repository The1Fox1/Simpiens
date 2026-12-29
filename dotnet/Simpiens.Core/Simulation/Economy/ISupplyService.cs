using System.Collections.Generic;
using Simpiens.Narrative;
namespace Simpiens.Simulation.Economy
{
    /// <summary>
    /// The authoritative simulation surface the supply service acts on. Implemented by SimulationManager
    /// so all mutation stays on the simulation thread (single writer).
    /// </summary>
    public interface ISupplyHost
    {
        bool TryGetResource(EntityId resourceId, out ResourceData resource);

        /// <summary>Re-registers a regrown node with the world so agents can perceive and harvest it again.</summary>
        void ReactivateResource(EntityId resourceId);

        IReadOnlyList<TradeStallData> ActiveStalls { get; }
        void UpdateStall(TradeStallData stall);
        IEconomyLedger EconomyLedger { get; }
        INarrativeChronicleService ChronicleService { get; }

        /// <summary>
        /// The caravan's visit collects an installment toward an active emergency loan from <paramref name="stall"/>,
        /// leaving working capital untouched (Epic SHELL, SHL-1, D2). Returns the stall as it is after.
        /// </summary>
        TradeStallData PayLoanInstallment(TradeStallData stall, uint currentTick) => stall;

        /// <summary>
        /// The caravan's visit pays wages from <paramref name="stall"/>: the guild's members (Epic 10 G4, D3), then the
        /// stations' artisans (Part 2, D9), after the rations and before the other goods: food, then people, then stock.
        /// Returns the stall as it is after.
        /// </summary>
        TradeStallData PayWages(TradeStallData stall, uint currentTick);

        /// <summary>Whether a station of <paramref name="kind"/> stands built (Epic LIFE-1 plan 2, T.3: the caravan brings the tavern's menu for a tavern).</summary>
        bool StationStands(Simpiens.Simulation.Items.StationKind kind) => false;

        /// <summary>
        /// Whether a station of <paramref name="kind"/> works (Epic PLACES plan 2, T.6, D7): it stands, and if an artisan works its
        /// kind, one is hired. The caravan brings no ale while a barrel works, and no stew while a kitchen has its cook.
        /// </summary>
        bool StationWorks(Simpiens.Simulation.Items.StationKind kind) => false;

        /// <summary>The businesses (Epic PLACES plan 3, B.4, D5): the caravan supplies a business's shelf from its till; none by default.</summary>
        Simpiens.Simulation.Places.BusinessService Businesses => null;
    }

    /// <summary>
    /// Minimal supply faucets for the Milestone 1 loop: dormant resource regrowth and the stall supply caravan.
    /// Plain C#, no Unity API; ticked once per logical tick after intent execution.
    /// </summary>
    public interface ISupplyService
    {
        SupplyTuning Tuning { get; }

        /// <summary>Replaces the tuning (the session's EconomyTuning, applied on every respawn).</summary>
        void Configure(in SupplyTuning tuning);

        int DormantCount { get; }

        /// <summary>Cumulative number of nodes regrown since the last Reset.</summary>
        int RegrowthCount { get; }

        /// <summary>Cumulative number of stall restocks since the last Reset.</summary>
        int RestockCount { get; }

        /// <summary>Caravan visits that bought salvage from a stall, since the last reset.</summary>
        int SalvageSaleVisits { get; }

        /// <summary>Visits where a stall paid its upkeep in full, since the last reset.</summary>
        int UpkeepPaidCount { get; }

        /// <summary>Visits where a stall couldn't pay its upkeep in full, since the last reset.</summary>
        int UpkeepShortCount { get; }

        /// <summary>Caravan restocks that delivered fewer rations than the cap (the stall couldn't pay for all), since the last reset.</summary>
        int PartialRestockCount { get; }

        /// <summary>Caravan restocks skipped because the stall couldn't pay, since the last Reset.</summary>
        int SkippedRestockCount { get; }

        /// <summary>Schedules a depleted node to regrow at readyTick.</summary>
        void RegisterDormant(EntityId resourceId, uint readyTick);

        void Tick(uint currentTick, ISupplyHost host);

        void Reset();

        /// <summary>Writes the regrowth queue, in its order, and the counters into a save (Milestone 1 save/load).</summary>
        void CaptureTo(Simpiens.Simulation.Persistence.SupplySave save);

        /// <summary>Replaces the regrowth queue and the counters with a save's (a load).</summary>
        void RestoreFrom(Simpiens.Simulation.Persistence.SupplySave save);
    }
}
