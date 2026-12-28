using System;
using System.Collections.Generic;
using Simpiens.Core.Session;
using Simpiens.Intervention;
using Simpiens.Narrative;
using Simpiens.Simulation;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Persistence;

namespace Simpiens.Testing.Economy
{
    /// <summary>
    /// Epic SHELL Plan 1 (`SHL-1.1`–`SHL-1.3`, `D2`): validates emergency caravan loan eligibility, single active loan cap,
    /// flat 20% interest, immediate arrears clear, ledger conservation, caravan auto-garnishment respecting WorkingCapital,
    /// early partial/full repayment, chronicle events, and format-19 persistence.
    /// </summary>
    public sealed class CaravanLoanValidator
    {
        public void RunAllValidationTests()
        {
            TestLog.Log("[CaravanLoanValidator] Beginning emergency caravan loan validation...");

            ValidateEligibilityAndRequest();
            ValidateGarnishmentAndWorkingCapital();
            ValidateEarlyRepaymentAndPersistence();

            TestLog.Log("<color=green>[CaravanLoanValidator] ALL 3 TESTS PASSED SUCCESSFULLY!</color>");
        }

        private static (Market Market, EconomyLedger Ledger, NarrativeChronicleService Chronicle, EntityId StallId) Setup(uint treasury, bool inArrears)
        {
            var ledger = new EconomyLedger();
            var chronicle = new NarrativeChronicleService(globalCapacity: 64, sectorCapacity: 32);
            var market = new Market(ledger, chronicleService: chronicle);
            var stallId = new EntityId(10u, 20u, 30u, 40u);
            market.RegisterTradeStall(new TradeStallData(stallId, Vec2.Zero, treasuryGold: treasury, inArrears: inArrears));
            ledger.RecordFaucet(treasury, "InitialSeed");
            return (market, ledger, chronicle, stallId);
        }

        private static void ValidateEligibilityAndRequest()
        {
            var economy = EconomyTuning.Default;

            // Healthy stall (>= 100g, not in arrears) is refused
            var (healthy, hLedger, _, hStall) = Setup(treasury: 150, inArrears: false);
            Assert(!healthy.CanRequestLoan(hStall, economy, out string healthyRefusal) && !string.IsNullOrEmpty(healthyRefusal),
                "Healthy stall should not qualify for emergency loan.");
            Assert(!healthy.RequestLoan(hStall, economy, 100u, out _), "RequestLoan must refuse healthy stall.");
            Assert(healthy.CaravanLoanBalance == 0 && hLedger.GetFaucetTotal(EconomyLedger.CaravanLoanFaucetName) == 0,
                "Refused loan must not mutate balance or ledger.");

            // Low treasury (< 100g) qualifies
            var (low, lLedger, lChronicle, lStall) = Setup(treasury: 99, inArrears: false);
            Assert(low.RequestLoan(lStall, economy, 200u, out string err), $"Low treasury stall qualifies ({err}).");
            Assert(low.TryGetStall(lStall, out var afterLow) && afterLow.TreasuryGold == 299u, "Principal 200g credited.");
            Assert(low.CaravanLoanBalance == 240u && low.CaravanLoanTakenCount == 1u, "240g flat owed, count 1.");
            Assert(lLedger.GetFaucetTotal(EconomyLedger.CaravanLoanFaucetName) == 200u, "CaravanLoan faucet recorded 200g.");
            Assert(lLedger.ValidateConservation(afterLow.TreasuryGold, 0u, out int disc1) && disc1 == 0, $"Ledger balanced ({disc1}).");

            // Second concurrent loan refused
            Assert(!low.RequestLoan(lStall, economy, 210u, out string dupRefusal) && dupRefusal.Contains("already active"),
                $"Second concurrent loan must be refused ({dupRefusal}).");

            // Arrears qualifies even with >= 100g and clears InArrears immediately
            var (arrears, _, _, aStall) = Setup(treasury: 120, inArrears: true);
            Assert(arrears.RequestLoan(aStall, economy, 300u, out _), "InArrears stall qualifies.");
            Assert(arrears.TryGetStall(aStall, out var afterArrears) && !afterArrears.InArrears && afterArrears.TreasuryGold == 320u,
                "InArrears cleared immediately and principal credited.");

            // Chronicle event emitted
            var events = new List<ChronicleEvent>();
            lChronicle.GetAllRecentEvents(events, 16);
            Assert(events.Exists(e => e.EventType == ChronicleEventType.LoanTaken && (int)e.ExtraData == 200),
                "LoanTaken chronicle event recorded.");

            TestLog.Log("[PASS] Test 1: eligibility, 1-loan cap, arrears clear, 200/240 terms, ledger & chronicle.");
        }

        private static void ValidateGarnishmentAndWorkingCapital()
        {
            var economy = EconomyTuning.Default; // WorkingCapital = 80, Installment = 60
            var (market, ledger, chronicle, stallId) = Setup(treasury: 40, inArrears: true);
            Assert(market.RequestLoan(stallId, economy, 100u, out _), "Loan granted.");

            // Treasury is 240g -> surplus past 80g is 160g -> garnishes full 60g per visit
            market.TryGetStall(stallId, out var stall);
            stall = market.PayLoanInstallment(stall, economy, 2520u);
            Assert(stall.TreasuryGold == 180u && market.CaravanLoanBalance == 180u, "First visit garnishes 60g.");

            stall = market.PayLoanInstallment(stall, economy, 5040u);
            Assert(stall.TreasuryGold == 120u && market.CaravanLoanBalance == 120u, "Second visit garnishes 60g.");

            // Now treasury is 120g -> surplus past 80g is only 40g -> garnishes 40g, leaving 80g WorkingCapital
            stall = market.PayLoanInstallment(stall, economy, 7560u);
            Assert(stall.TreasuryGold == 80u && market.CaravanLoanBalance == 80u, "Garnishment never dips below WorkingCapital (80g).");

            // At WorkingCapital -> garnishes 0g
            stall = market.PayLoanInstallment(stall, economy, 10080u);
            Assert(stall.TreasuryGold == 80u && market.CaravanLoanBalance == 80u, "Zero garnishment at WorkingCapital.");

            // Refill treasury via faucet and verify final payoff emits LoanRepaid
            stall = stall.WithTreasury(200u);
            market.UpdateStall(stall);
            ledger.RecordFaucet(120u, "TestExport");
            stall = market.PayLoanInstallment(stall, economy, 12600u);
            Assert(stall.TreasuryGold == 140u && market.CaravanLoanBalance == 20u, "Garnishes 60g down to 20g.");
            stall = market.PayLoanInstallment(stall, economy, 15120u);
            Assert(stall.TreasuryGold == 120u && market.CaravanLoanBalance == 0u, "Final visit clears remaining 20g.");

            Assert(ledger.GetSinkTotal(EconomyLedger.LoanRepaymentSinkName) == 240u, "Total LoanRepayment sink == 240g.");
            Assert(ledger.ValidateConservation(stall.TreasuryGold, 0u, out int disc) && disc == 0, $"Ledger balanced ({disc}).");

            var events = new List<ChronicleEvent>();
            chronicle.GetAllRecentEvents(events, 16);
            Assert(events.Exists(e => e.EventType == ChronicleEventType.LoanRepaid && (int)e.ExtraData == 20),
                "Final payoff emits LoanRepaid.");

            TestLog.Log("[PASS] Test 2: caravan auto-garnishment respects WorkingCapital and closes loan cleanly.");
        }

        private static void ValidateEarlyRepaymentAndPersistence()
        {
            var economy = EconomyTuning.Default;
            var (market, ledger, _, stallId) = Setup(treasury: 50, inArrears: true);
            Assert(market.RequestLoan(stallId, economy, 100u, out _), "Loan granted (treasury 250g, balance 240g).");

            // Partial repayment
            Assert(market.RepayLoan(stallId, 100u, 150u, out uint paid1, out _) && paid1 == 100u, "Partial repayment of 100g.");
            Assert(market.CaravanLoanBalance == 140u, "Remaining balance 140g.");

            // Save & restore mid-loan through format-19 SaveFile
            var captured = market.Capture();
            Assert(captured.CaravanLoanBalance == 140u && captured.CaravanLoanTakenCount == 1u, "Captured loan state.");
            var sessionSave = new SessionSave
            {
                Header = new SessionSaveHeader { BuildVersion = "test", SessionId = "outpost", Seed = 7UL, Tick = 150, OutpostName = "LoanPost" },
                Crawlers = Array.Empty<CrawlerSave>(),
                Economy = captured,
                World = new WorldSave(),
                Groups = new GroupSave(),
                Chronicle = new ChronicleSave(),
            };
            byte[] encoded = SaveFile.Encode(sessionSave);
            Assert(SaveFile.TryDecode(encoded, out var decoded, out string refusal), $"Decode succeeds ({refusal}).");

            var restoredMarket = new Market(new EconomyLedger());
            restoredMarket.RestoreFrom(decoded.Economy);
            Assert(restoredMarket.CaravanLoanBalance == 140u && restoredMarket.CaravanLoanTakenCount == 1u, "Restored loan state.");

            // Full early payoff (amount == 0)
            Assert(market.RepayLoan(stallId, 0u, 200u, out uint paid2, out _) && paid2 == 140u, "Amount 0 pays full remaining 140g.");
            Assert(market.CaravanLoanBalance == 0u, "Loan fully cleared.");
            Assert(!market.RepayLoan(stallId, 0u, 210u, out _, out _), "Repaying with no active loan is refused.");
            Assert(market.TryGetStall(stallId, out var finalStall) && finalStall.TreasuryGold == 10u, "Treasury left at 10g.");
            Assert(ledger.ValidateConservation(finalStall.TreasuryGold, 0u, out int disc) && disc == 0, $"Ledger balanced ({disc}).");

            TestLog.Log("[PASS] Test 3: early partial/full repayment and format-19 loan persistence.");
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new Exception($"[ASSERTION FAILED] {message}");
        }
    }
}
