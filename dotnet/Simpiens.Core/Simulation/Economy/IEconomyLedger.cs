using System;
using Simpiens.Simulation;
namespace Simpiens.Simulation.Economy
{
    /// <summary>What a stall pays a crawler for besides goods (Epic 10 G4).</summary>
    public enum StallPayment : byte
    {
        GuildFee = 0,
        GuildWage = 1,
        /// <summary>A member's share of an expedition's haul (Epic 10 G5, D13).</summary>
        GuildShare = 2,
        /// <summary>A station's artisan's wage (Epic 10 Part 2, D9).</summary>
        ArtisanWage = 3,
        /// <summary>The patron's gold for a technique it sponsors (Epic 11, S4.6, D16): a transfer, counted with the wages' tally, so the ledger's save holds no new tally.</summary>
        Sponsorship = 4,
        /// <summary>A business's owner takes the day's takings past the reserve from its till (Epic PLACES plan 3, B.3, D4): a transfer, in its own tally.</summary>
        OwnerProfit = 5
    }

    /// <summary>
    /// Authoritative double-entry ledger tracking circulating gold,
    /// bounty escrow allocations, and named faucets/sinks.
    /// Enforces the conservation invariant: TotalCirculatingGold = Faucets - Sinks.
    /// </summary>
    public interface IEconomyLedger
    {
        uint TotalEscrowGold { get; }

        /// <summary>Gold lying in piles on the ground (Epic 10 Part 3, K5.4b), counted by conservation.</summary>
        uint TotalGroundGold { get; }
        void DropToGround(uint amount);
        void TakeFromGround(uint amount);
        void FadeFromGround(uint amount);
        void RestoreGroundGold(uint amount);
        uint TotalFaucetedGold { get; }
        uint TotalSinkedGold { get; }

        bool HasEscrow(ushort bountyId);
        uint GetEscrowAmount(ushort bountyId);

        bool TryLockEscrow(EntityId stallId, ushort bountyId, uint amount, ref TradeStallData stall);
        bool TryReleaseEscrowToClaimant(ushort bountyId, EntityId claimantId, IAgentRegistry agentRegistry, out uint releasedAmount);
        bool TryRefundEscrow(ushort bountyId, EntityId stallId, ref TradeStallData stall, out uint refundedAmount);

        /// <summary>A bounty's escrow released in shares, which must add up to it (Epic 10 Part 3, K6.1).</summary>
        bool TryReleaseEscrowSplit(ushort bountyId, System.ReadOnlySpan<EntityId> claimants, System.ReadOnlySpan<uint> shares, IAgentRegistry agentRegistry);

        bool TryExecuteStallPurchase(EntityId stallId, ref TradeStallData stall, EntityId buyerAgentId, IAgentRegistry agentRegistry, uint totalCost);
        bool TryExecuteStallSale(EntityId stallId, ref TradeStallData stall, EntityId sellerAgentId, IAgentRegistry agentRegistry, uint totalPayout);

        /// <summary>Stall purchase against an inventory the caller already holds (intent handlers). Agent → stall.</summary>
        bool TryExecuteStallPurchase(EntityId stallId, ref TradeStallData stall, Simpiens.Cognition.Inventory.AgentInventory buyer, uint totalCost);

        /// <summary>Stall sale against an inventory the caller already holds (intent handlers). Stall → agent.</summary>
        bool TryExecuteStallSale(EntityId stallId, ref TradeStallData stall, Simpiens.Cognition.Inventory.AgentInventory seller, uint totalPayout);

        /// <summary>
        /// The stall pays a crawler what it isn't buying goods for (Epic 10 G4): a guild member's signing fee, wage or share of a haul (G5), or an artisan's wage (Part 2). A
        /// conserved transfer, stall → agent, counted under its kind; refused when the treasury can't cover it.
        /// </summary>
        bool TryPayFromStall(EntityId stallId, ref TradeStallData stall, Simpiens.Cognition.Inventory.AgentInventory payee, uint amount, StallPayment kind);

        /// <summary>
        /// Strictly conserved peer-to-peer gold transfer (Epic LIFE-2, L5.5, Q6: friendly tavern dice wagers).
        /// Mints and sinks zero gold; returns false without mutating either purse when invalid or insufficient.
        /// </summary>
        bool TryTransferBetweenAgents(Simpiens.Cognition.Inventory.AgentInventory from, Simpiens.Cognition.Inventory.AgentInventory to, uint amount)
        {
            if (from == null || to == null || ReferenceEquals(from, to) || amount == 0 || from.Gold < amount) return false;
            from.Gold -= (int)amount;
            to.AddGold((int)amount);
            return true;
        }

        void RecordFaucet(uint amount, string faucetName);
        void RecordSink(uint amount, string sinkName);

        bool ValidateConservation(uint currentTotalStallGold, uint currentTotalAgentGold, out int discrepancy) => ValidateConservation(currentTotalStallGold, currentTotalAgentGold, 0, out discrepancy);

        /// <summary>
        /// The conservation invariant with the businesses' tills among the holders (Epic PLACES plan 3, B.3, D4): the stalls' treasuries,
        /// the crawlers' purses, the tills, escrow and the ground together equal the faucets less the sinks.
        /// </summary>
        bool ValidateConservation(uint currentTotalStallGold, uint currentTotalAgentGold, uint currentTotalTillGold, out int discrepancy);

        /// <summary>Cumulative conserved transfers (purchases, sales, escrow) since the last Reset. Observation only.</summary>
        EconomyFlowTotals Flows { get; }

        /// <summary>Gold recorded under one faucet name since the last Reset (0 if never recorded).</summary>
        uint GetFaucetTotal(string faucetName);

        /// <summary>Gold recorded under one sink name since the last Reset (0 if never recorded).</summary>
        uint GetSinkTotal(string sinkName);

        /// <summary>Observation-only subset of <see cref="EconomyFlowTotals.PurchaseGold"/> received by private NPC business tills.</summary>
        uint BusinessPurchaseGold => 0u;

        /// <summary>Observation-only subset of <see cref="EconomyFlowTotals.ArtisanWageGold"/> paid from private NPC business tills.</summary>
        uint BusinessArtisanWageGold => 0u;

        /// <summary>Clears all escrows and faucet/sink totals (session respawn).</summary>
        void Reset();

        /// <summary>Writes every total, escrow and named faucet and sink into a save (Milestone 1 save/load).</summary>
        void CaptureTo(Simpiens.Simulation.Persistence.LedgerSave save);

        /// <summary>Replaces every total, escrow and named faucet and sink with a save's (a load). No InitialSeed is recorded.</summary>
        void RestoreFrom(Simpiens.Simulation.Persistence.LedgerSave save);
    }
}
