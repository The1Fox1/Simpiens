using Microsoft.Extensions.DependencyInjection;
using Simpiens.Core.Session;
using Simpiens.Hosting;
using Simpiens.Intervention;
using Simpiens.Simulation;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Persistence;
using Xunit;

namespace Simpiens.Core.Tests
{
    /// <summary>
    /// Live emergence DoD for Epic SHELL Plan 1 (`SHL-1`, `D2` & `D5`): on the real <see cref="OutpostSession"/> using
    /// typed commands only (nothing injected), drains treasury below the loan threshold via normal bounty escrow,
    /// takes an emergency caravan loan, observes caravan auto-garnishment respecting WorkingCapital, round-trips
    /// mid-loan through format-19 save/load preserving LoanBalance & OutpostName byte-identically, repays early, and
    /// verifies exact ledger conservation.
    /// </summary>
    public class CaravanLoanScenarioTests
    {
        [Fact]
        public void EmergencyCaravanLoanPlaysThroughSavesAndBalancesLedger()
        {
            using var sim = LocalSimulation.Create(SimulationSettings.DefaultSeed);
            sim.Host.OutpostName = "Emberwatch";
            sim.Respawn(OutpostSession.SessionId);
            sim.Step(10);

            var intervention = sim.Services.GetRequiredService<IPlayerInterventionService>();
            var stall = sim.Simulation.ActiveStalls[0];

            // Spend down treasury strictly via legal typed escrow command (PostBounty) so treasury drops below 100g.
            ushort escrowReward = (ushort)(stall.TreasuryGold > 50u ? stall.TreasuryGold - 50u : 0u);
            if (escrowReward > 0)
            {
                intervention.QueueInfluence(InfluenceEvent.CreatePostBounty("Test",
                    new PostBountyCommand(0, BountyType.GatherResource, OutpostSession.SeedBountySectorId, ItemType.IronOre, 1, escrowReward, 12000u, default, stall.StallEntityId)));
                sim.Step(2);
            }

            stall = sim.Simulation.ActiveStalls[0];
            Assert.True(stall.TreasuryGold < sim.Simulation.Economy.Loan.LowTreasuryThreshold,
                $"Treasury should be below loan threshold (got {stall.TreasuryGold}g).");

            // Request emergency loan via typed command
            uint treasuryBeforeLoan = stall.TreasuryGold;
            intervention.QueueInfluence(InfluenceEvent.CreateRequestLoan("Test", stall.StallEntityId));
            sim.Step(2);

            stall = sim.Simulation.ActiveStalls[0];
            Assert.Equal(treasuryBeforeLoan + sim.Simulation.Economy.Loan.Principal, stall.TreasuryGold);
            Assert.Equal(sim.Simulation.Economy.Loan.RepayTotal, sim.Simulation.CaravanLoanBalance);
            Assert.Equal(1u, sim.Simulation.CaravanLoanTakenCount);
            Assert.False(stall.InArrears);

            // Step across a caravan visit (every 6 game hours = 2520 ticks) so garnishment runs naturally
            long visitTick = sim.Simulation.Economy.Supply.RestockIntervalTicks + 2;
            sim.RunTo(visitTick);
            uint balanceAfterVisit = sim.Simulation.CaravanLoanBalance;
            Assert.True(balanceAfterVisit < sim.Simulation.Economy.Loan.RepayTotal,
                $"Caravan visit should garnish loan balance (still {balanceAfterVisit}g).");

            // Format-19 save/load mid-loan: deterministic byte identity & OutpostName preserved
            var capture1 = sim.Host.Capture();
            var capture2 = sim.Host.Capture();
            byte[] encoded1 = SaveFile.Encode(capture1);
            byte[] encoded2 = SaveFile.Encode(capture2);
            Assert.Equal(encoded1, encoded2);
            Assert.True(SaveFile.TryReadPreview(encoded1, out var preview, out string prevErr), prevErr);
            Assert.Equal("Emberwatch", preview.OutpostName);
            Assert.Equal(balanceAfterVisit, preview.LoanBalance);

            using var restored = LocalSimulation.Create(SimulationSettings.DefaultSeed);
            restored.Respawn(OutpostSession.SessionId);
            Assert.True(SaveFile.TryDecode(encoded1, out var decoded, out string decErr), decErr);
            Assert.True(restored.Host.TryRestore(decoded, out string resErr), resErr);
            Assert.Equal("Emberwatch", restored.Host.OutpostName);
            Assert.Equal(balanceAfterVisit, restored.Simulation.CaravanLoanBalance);
            Assert.Equal(encoded1, SaveFile.Encode(restored.Host.Capture()));

            // Early full repayment on restored simulation closes the loan with 0 ledger discrepancy
            var restoredIntervention = restored.Services.GetRequiredService<IPlayerInterventionService>();
            var restoredStall = restored.Simulation.ActiveStalls[0];
            uint repayAvailable = restoredStall.TreasuryGold;
            if (repayAvailable < balanceAfterVisit)
            {
                // Cancel our temporary escrow bounty so the stall can pay off the loan cleanly via legal refund
                foreach (var b in restored.Simulation.ActiveBounties)
                {
                    if (b.RewardGold == escrowReward)
                    {
                        restoredIntervention.QueueInfluence(InfluenceEvent.CreateCancelBounty("Test", b.BountyId));
                        restored.Step(2);
                        break;
                    }
                }
            }
            restoredIntervention.QueueInfluence(InfluenceEvent.CreateRepayLoan("Test", 0u, restoredStall.StallEntityId));
            restored.Step(2);
            // If the stall treasury was a few gold short after early escrow spending, wait across caravan visits to earn & pay off the remainder.
            for (int v = 0; v < 4 && restored.Simulation.CaravanLoanBalance > 0; v++)
            {
                restored.Step(restored.Simulation.Economy.Supply.RestockIntervalTicks);
                if (restored.Simulation.CaravanLoanBalance > 0)
                {
                    restoredIntervention.QueueInfluence(InfluenceEvent.CreateRepayLoan("Test", 0u, restoredStall.StallEntityId));
                    restored.Step(2);
                }
            }
            Assert.Equal(0u, restored.Simulation.CaravanLoanBalance);

            // Exact double-entry ledger conservation across stalls + crawlers + tills + escrow + ground
            uint crawlerGold = 0;
            for (int i = 0; i < restored.Host.CrawlerStates.Count; i++)
                crawlerGold += (uint)restored.Host.CrawlerStates[i].Inventory.Gold;
            uint tills = 0;
            for (int i = 0; i < restored.Simulation.Businesses.Count; i++)
                tills += restored.Simulation.Businesses[i].Account.TreasuryGold;
            uint finalStallGold = restored.Simulation.ActiveStalls[0].TreasuryGold;
            Assert.True(restored.Simulation.EconomyLedger.ValidateConservation(finalStallGold, crawlerGold, tills, out int discrepancy),
                $"Ledger discrepancy {discrepancy}g.");
        }
    }
}
