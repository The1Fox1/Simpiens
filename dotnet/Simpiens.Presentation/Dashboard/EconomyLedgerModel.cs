using System.Collections.Generic;
using Simpiens.Simulation;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Workshops;
using static System.FormattableString;

namespace Simpiens.Presentation.Dashboard
{
    /// <summary>
    /// Daily profit-and-loss ledger, caravan countdown, and next-visit wage/upkeep forecast (Epic UI-6, UI6-3).
    /// Reads <see cref="IEconomyLedger"/>, <see cref="SupplyTuning"/>, <see cref="GuildService"/>, and <see cref="WorkshopService"/>;
    /// writes nothing to simulation state.
    /// </summary>
    public sealed class EconomyLedgerModel
    {
        private readonly DashboardContext _context;
        private readonly List<string> _breakdownParts = new List<string>(6);

        private LedgerSnapshot _baseline;
        private LedgerSnapshot _lastRendered;
        private long _baselineDay = -1;
        private long _lastTick = -1;
        private long _lastRenderedTick = -1;
        private long _lastRenderedTreasury = -1;
        private int _lastRenderedDue = -1;
        private bool _lastRenderedShortfall;
        private bool _initialized;

        internal EconomyLedgerModel(DashboardContext context) => _context = context;

        public long StallSalesGold { get; private set; }
        public long CaravanExportsGold { get; private set; }
        public long BountyRefundsGold { get; private set; }
        public long TotalIncome { get; private set; }

        public long SalvageBoughtGold { get; private set; }
        public long WagesAndSharesGold { get; private set; }
        public long CaravanAndUpkeepGold { get; private set; }
        public long BountyEscrowGold { get; private set; }
        public long TotalExpense { get; private set; }
        public long NetGold { get; private set; }

        public string DailySummary { get; private set; } = "Today: 0g (no stall transactions yet)";

        public uint NextCaravanTicks { get; private set; }
        public bool CaravanAtStall { get; private set; }
        public int NextVisitUpkeep { get; private set; }
        public int NextVisitGuildWages { get; private set; }
        public int NextVisitArtisanWages { get; private set; }
        public int NextVisitDue => NextVisitUpkeep + NextVisitGuildWages + NextVisitArtisanWages;
        public bool ShortfallWarning { get; private set; }

        public string CaravanForecast { get; private set; } = string.Empty;
        public string HeaderTip { get; private set; } = string.Empty;

        public void Reset()
        {
            _baseline = default;
            _lastRendered = default;
            _baselineDay = -1;
            _lastTick = -1;
            _lastRenderedTick = -1;
            _lastRenderedTreasury = -1;
            _lastRenderedDue = -1;
            _lastRenderedShortfall = false;
            _initialized = false;
            StallSalesGold = CaravanExportsGold = BountyRefundsGold = TotalIncome = 0;
            SalvageBoughtGold = WagesAndSharesGold = CaravanAndUpkeepGold = BountyEscrowGold = TotalExpense = NetGold = 0;
            DailySummary = "Today: 0g (no stall transactions yet)";
            NextCaravanTicks = 0;
            CaravanAtStall = false;
            NextVisitUpkeep = NextVisitGuildWages = NextVisitArtisanWages = 0;
            ShortfallWarning = false;
            CaravanForecast = string.Empty;
            HeaderTip = string.Empty;
        }

        public void Refresh()
        {
            var sim = _context.Simulation;
            long tick = _context.Clock?.CurrentTick ?? 0L;
            long day = OutpostClock.Day(tick);
            var snap = Capture(sim?.EconomyLedger);

            bool first = !_initialized || tick < _lastTick;
            if (first)
            {
                _initialized = true;
                _baseline = tick == 0 || day > 1 ? snap : default;
                _baselineDay = day;
            }
            else if (day != _baselineDay || AnyCounterDecreased(in snap, in _baseline))
            {
                _baseline = snap;
                _baselineDay = day;
            }
            _lastTick = tick;

            StallSalesGold = snap.PurchaseGold - _baseline.PurchaseGold;
            CaravanExportsGold = snap.CaravanExports - _baseline.CaravanExports;
            BountyRefundsGold = snap.EscrowRefunded - _baseline.EscrowRefunded;
            TotalIncome = StallSalesGold + CaravanExportsGold + BountyRefundsGold;

            SalvageBoughtGold = snap.SaleGold - _baseline.SaleGold;
            WagesAndSharesGold = snap.WagesAndFees - _baseline.WagesAndFees;
            CaravanAndUpkeepGold = snap.SupplySinks - _baseline.SupplySinks;
            BountyEscrowGold = snap.EscrowLocked - _baseline.EscrowLocked;
            TotalExpense = SalvageBoughtGold + WagesAndSharesGold + CaravanAndUpkeepGold + BountyEscrowGold;
            NetGold = TotalIncome - TotalExpense;

            // Caravan countdown & wage/upkeep forecast
            var economy = sim?.Economy ?? EconomyTuning.Default;
            var supply = economy.Supply;
            uint interval = supply.RestockIntervalTicks;
            var route = _context.Sectors?.Map?.CaravanRoute;
            var caravan = Caravan.At(tick, interval, route);
            CaravanAtStall = caravan.Stage == CaravanStage.Trading;
            NextCaravanTicks = interval > 0 ? (uint)(interval - (tick % interval)) : 0u;

            NextVisitUpkeep = supply.UpkeepPerVisit;
            NextVisitGuildWages = 0;
            var guild = sim?.Guild;
            if (guild != null)
            {
                var guildTuning = economy.Guild;
                for (int i = 0; i < guild.Members.Count; i++)
                    NextVisitGuildWages += (int)Simpiens.Simulation.Guild.GuildService.WagePaid(guild.Members[i], guildTuning);
            }
            NextVisitArtisanWages = 0;
            var workshops = sim?.Workshops;
            if (workshops != null)
            {
                for (int i = 0; i < workshops.Artisans.Count; i++)
                {
                    var artisan = workshops.Artisans[i];
                    // Business employees (e.g. tavern server) are paid from the business till, not player treasury
                    if (workshops.IsBusinessStation(artisan.StationIndex)) continue;
                    NextVisitArtisanWages += artisan.Wage;
                }
            }

            bool hasStall = _context.TryGetStall(out var stall);
            long treasury = hasStall ? stall.TreasuryGold : 0L;
            // SupplyService.PayUpkeep reserves WorkingCapital (80g) before paying upkeep, so arrears triggers below NextVisitDue + WorkingCapital.
            int reserve = NextVisitUpkeep > 0 ? (int)supply.WorkingCapital : 0;
            int requiredForNoArrears = NextVisitDue + reserve;
            ShortfallWarning = hasStall && treasury < requiredForNoArrears;

            if (!first && tick == _lastRenderedTick && SameSnapshot(in snap, in _lastRendered)
                && treasury == _lastRenderedTreasury && NextVisitDue == _lastRenderedDue && ShortfallWarning == _lastRenderedShortfall)
                return;

            _lastRenderedTick = tick;
            _lastRendered = snap;
            _lastRenderedTreasury = treasury;
            _lastRenderedDue = NextVisitDue;
            _lastRenderedShortfall = ShortfallWarning;

            DailySummary = BuildDailySummary();

            string when = CaravanAtStall
                ? "Caravan at stall now"
                : interval > 0 ? Invariant($"Next caravan in {OutpostClock.Span(NextCaravanTicks)}") : "Caravan schedule paused";
            int totalWages = NextVisitGuildWages + NextVisitArtisanWages;
            string dueText = totalWages > 0
                ? Invariant($"Due: {NextVisitDue}g (upkeep {NextVisitUpkeep}g, wages {totalWages}g)")
                : Invariant($"Upkeep due: {NextVisitUpkeep}g");
            CaravanForecast = ShortfallWarning
                ? (reserve > 0
                    ? Invariant($"{when} · {dueText} · Short ({treasury}g, need {requiredForNoArrears}g incl. {reserve}g reserve)!")
                    : Invariant($"{when} · {dueText} · Treasury short ({treasury}g)!"))
                : Invariant($"{when} · {dueText}");
            HeaderTip = Invariant($"{CaravanForecast}\n{DailySummary}");
        }

        private string BuildDailySummary()
        {
            if (TotalIncome == 0 && TotalExpense == 0) return "Today: 0g (no stall transactions yet)";
            _breakdownParts.Clear();
            if (StallSalesGold > 0) _breakdownParts.Add(Invariant($"Sales +{StallSalesGold}g"));
            if (CaravanExportsGold > 0) _breakdownParts.Add(Invariant($"Exports +{CaravanExportsGold}g"));
            if (BountyRefundsGold > 0) _breakdownParts.Add(Invariant($"Refunds +{BountyRefundsGold}g"));
            if (SalvageBoughtGold > 0) _breakdownParts.Add(Invariant($"Buy -{SalvageBoughtGold}g"));
            if (WagesAndSharesGold > 0) _breakdownParts.Add(Invariant($"Wages -{WagesAndSharesGold}g"));
            if (CaravanAndUpkeepGold > 0) _breakdownParts.Add(Invariant($"Supply/Upkeep -{CaravanAndUpkeepGold}g"));
            if (BountyEscrowGold > 0) _breakdownParts.Add(Invariant($"Escrow -{BountyEscrowGold}g"));

            string sign = NetGold > 0 ? "+" : string.Empty;
            string header = Invariant($"Today: {sign}{NetGold}g (in {TotalIncome}g · out {TotalExpense}g)");
            return _breakdownParts.Count > 0 ? Invariant($"{header} | {string.Join(" · ", _breakdownParts)}") : header;
        }

        private static bool AnyCounterDecreased(in LedgerSnapshot now, in LedgerSnapshot baseline) =>
            now.PurchaseGold < baseline.PurchaseGold ||
            now.SaleGold < baseline.SaleGold ||
            now.CaravanExports < baseline.CaravanExports ||
            now.EscrowLocked < baseline.EscrowLocked ||
            now.EscrowRefunded < baseline.EscrowRefunded ||
            now.WagesAndFees < baseline.WagesAndFees ||
            now.SupplySinks < baseline.SupplySinks;

        private static bool SameSnapshot(in LedgerSnapshot a, in LedgerSnapshot b) =>
            a.PurchaseGold == b.PurchaseGold &&
            a.SaleGold == b.SaleGold &&
            a.CaravanExports == b.CaravanExports &&
            a.EscrowLocked == b.EscrowLocked &&
            a.EscrowRefunded == b.EscrowRefunded &&
            a.WagesAndFees == b.WagesAndFees &&
            a.SupplySinks == b.SupplySinks;

        private static LedgerSnapshot Capture(IEconomyLedger ledger)
        {
            if (ledger == null) return default;
            var flows = ledger.Flows;
            long playerPurchase = (long)flows.PurchaseGold - ledger.BusinessPurchaseGold;
            if (playerPurchase < 0) playerPurchase = 0;
            long playerArtisanWages = (long)flows.ArtisanWageGold - ledger.BusinessArtisanWageGold;
            if (playerArtisanWages < 0) playerArtisanWages = 0;
            long wages = (long)flows.FeeGold + flows.WageGold + flows.ShareGold + playerArtisanWages;
            long sinks = (long)ledger.GetSinkTotal(SupplyService.UpkeepSinkName)
                + ledger.GetSinkTotal(SupplyService.CaravanSinkName)
                + ledger.GetSinkTotal(SupplyService.GearSinkName)
                + ledger.GetSinkTotal(SupplyService.ManualSinkName)
                + ledger.GetSinkTotal(SupplyService.PersonalSinkName)
                + ledger.GetSinkTotal(WorkshopService.ConstructionSinkName)
                + ledger.GetSinkTotal(Simpiens.Simulation.Places.DecorService.SinkName);
            return new LedgerSnapshot(
                playerPurchase,
                flows.SaleGold,
                ledger.GetFaucetTotal(SupplyService.SalvageSalesFaucetName),
                flows.EscrowLockedGold,
                flows.EscrowRefundedGold,
                wages,
                sinks);
        }

        private readonly struct LedgerSnapshot
        {
            public readonly long PurchaseGold, SaleGold, CaravanExports, EscrowLocked, EscrowRefunded, WagesAndFees, SupplySinks;

            public LedgerSnapshot(long purchaseGold, long saleGold, long caravanExports, long escrowLocked, long escrowRefunded, long wagesAndFees, long supplySinks)
            {
                PurchaseGold = purchaseGold;
                SaleGold = saleGold;
                CaravanExports = caravanExports;
                EscrowLocked = escrowLocked;
                EscrowRefunded = escrowRefunded;
                WagesAndFees = wagesAndFees;
                SupplySinks = supplySinks;
            }
        }
    }
}
