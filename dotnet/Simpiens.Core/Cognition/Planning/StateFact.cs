namespace Simpiens.Cognition.Planning
{
    /// <summary>
    /// Discrete world and agent state facts used by the GOAP planning system.
    /// Values correspond to bit positions in the 64-bit WorldState bitmask.
    /// </summary>
    public enum StateFact : byte
    {
        IsHungry = 0,
        HasFoodInInventory = 1,
        KnowsResourceLocation = 2,
        AtResourceLocation = 3,
        ResourceHarvested = 4,
        IsNearPeer = 5,
        HasExchangedGossip = 6,
        HasTool = 7,
        HasHazardGear = 8,
        IsThreatened = 9,
        AtHomeLocation = 10,
        IsResting = 11,
        IsStressed = 12,
        HasWarmCompanion = 13,
        HasTrustedPeer = 14,
        HasFearedThreat = 15,
        HasRespectedLeader = 16,
        HasAidedPeer = 17,
        KnowsAnchorLocation = 18,
        AtAnchorLocation = 19,
        IsGatheredAtAnchor = 20,
        HasActiveDirective = 21,
        AtDirectiveLocation = 22,
        DirectiveFulfilled = 23,
        IsGroupLeader = 24,
        HasActiveBounty = 25,
        AtTradeStall = 26,
        BountyDelivered = 27,
        HasProvisions = 28,
        HasSalvageInInventory = 29,
        KnowsSalvageLocation = 30,
        HasGatherBounty = 31,
        HasScoutBounty = 32,
        HasBountyItem = 33,
        HasScoutReport = 34,
        HasSoldSalvage = 35,
        KnowsBunkLocation = 36,
        AtBunk = 37,
        HasLeftOutpost = 38, // a drifter's last goal (Epic 10 G1); never true in a built state: leaving ends the crawler
        AtDirectiveWork = 39, // a member whose directive gives it work at a site: a party at its node (Epic 10 G5), an artisan on shift (Epic 10 Part 2, W1.3)
        HasMedicine = 40, // carries medicine: a herb, or a draught bought to carry into danger (Epic 10 Part 2, W2.3)
        HasWeapon = 41, // what it wields strikes harder than a bare hand (Epic 10 Part 3, K3.3)
        LootCollected = 42, // no pile in sight it would take from (Epic 10 Part 3, K4.3)
        FallenRescued = 43, // no fallen friend within earshot it would come for (Epic 10 Part 3, K5.3)
        HasHuntBounty = 44, // it is in a hunt's party (Epic 10 Part 3, K6.2)
        LairHunted = 45, // no hunt it is in or would join (K6.2)
        HasManual = 46, // carries a manual to read (Epic 11, S3.3, D11): bought by StudyGoal, read away by ReadManualGoal. A new fact: no other says a book is in the pack (47 of 64)
        Drilled = 47, // a spell of drill at the guildhall's yard done (Epic 11, S3.4, D10); never true in a built state, as HasLeftOutpost: a member drills a game hour, then decides afresh (48 of 64)
        Recreated = 48, // a spell of free time at a venue done (Epic LIFE-1 plan 2, L2.6, D14); never true in a built state, as Drilled: a spell, then a fresh choice (49 of 64)
        WantMet = 49, // a spell spent on a want (Epic LIFE-1 plan 2, W.3, D20); never true in a built state: the spell, then a fresh choice (50 of 64)
        HasGift = 50, // carries a personal good to give a peer or enjoy as a treat (Epic LIFE-2, L5.4, A3: 51 of 64)
        GiftGiven = 51 // delivered a gift or enjoyed a personal treat this plan; never true in a built state (52 of 64)
    }
}
