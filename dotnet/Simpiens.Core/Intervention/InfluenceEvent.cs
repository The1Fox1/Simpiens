using System;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Guild;
namespace Simpiens.Intervention
{
    public enum InfluenceCommandType : byte
    {
        None = 0,
        PostBounty = 1,
        CancelBounty = 2,
        UpdateStallPrices = 3,
        /// <summary>The player calms a crawler: its frustration drops to zero and a tantrum or collapse ends (Epic CLIENT M2.2).</summary>
        CalmCrawler = 4,
        /// <summary>The guild (Epic 10 G4): sign a crawler on at a wage, let a member go, set a member's wage.</summary>
        Recruit = 5,
        Dismiss = 6,
        SetWage = 7,
        /// <summary>Expeditions (Epic 10 G5): send a party, call it home, give a member gear from the stall's stock.</summary>
        DispatchExpedition = 8,
        RecallExpedition = 9,
        GiveGear = 10,
        /// <summary>The workshops (Epic 10 Part 2): build a station, hire an artisan to work one (Dismiss and SetWage serve artisans too).</summary>
        BuildStation = 11,
        HireArtisan = 12,
        /// <summary>Shifts (Epic 10 Part 2, W1.3): order makes at a station, set which blocks of the day an artisan works.</summary>
        OrderStation = 13,
        SetShifts = 14,
        /// <summary>The guildhall (Epic 10 Part 2, W5, D65): set one of the guild's parties' members.</summary>
        FormParty = 15,
        /// <summary>Techniques (Epic 11, S4.6, D16): offer a member or an artisan gold to take up a band's other technique.</summary>
        SponsorTechnique = 16,
        /// <summary>
        /// A playtest tool (2026-11-20, the producer's "make simulations a bit easier to control for playtesting"): a crawler's
        /// standing with the player at its most, or the crawler downed. Development builds offer it; a server would refuse it
        /// outside a development session.
        /// </summary>
        Playtest = 17,
        /// <summary>Decor (Epic PLACES plan 4, E.5, D6): buy a piece for a building's free decor slot, or take one out (no refund).</summary>
        PlaceDecor = 18,
        TakeOutDecor = 19,
        /// <summary>Petitions (Epic LIFE-3, L7.2, Q3): grant or decline a resident's open petition.</summary>
        AnswerPetition = 20,
        /// <summary>Emergency caravan loan (Epic SHELL, SHL-1, D2): borrow rescue gold or repay early.</summary>
        RequestLoan = 21,
        RepayLoan = 22,
        /// <summary>Relocate the outpost one-way down to the next floor after breaching the descent gate (Epic 12, D1.4, Q4).</summary>
        DescendToNextFloor = 23,
    }

    /// <summary>The patron initiates a one-way descent to the next floor (Epic 12, D1.4, Q3–Q4). Negative story share uses the floor's default (15%).</summary>
    public readonly struct DescendCommand
    {
        public readonly float StoryFollowerShare;

        public DescendCommand(float storyFollowerShare = -1f)
        {
            StoryFollowerShare = storyFollowerShare;
        }
    }

    /// <summary>The patron requests an emergency loan from the Caravan Merchant (Epic SHELL, SHL-1, D2).</summary>
    public readonly struct RequestLoanCommand
    {
        public readonly EntityId StallId;

        public RequestLoanCommand(EntityId stallId = default)
        {
            StallId = stallId;
        }
    }

    /// <summary>The patron repays part or all of the active emergency caravan loan early (Epic SHELL, SHL-1, D2). Amount 0 repays the full balance.</summary>
    public readonly struct RepayLoanCommand
    {
        public readonly EntityId StallId;
        public readonly uint Amount;

        public RepayLoanCommand(EntityId stallId = default, uint amount = 0)
        {
            StallId = stallId;
            Amount = amount;
        }
    }

    /// <summary>The patron answers a resident's open petition (Epic LIFE-3, L7.2, Q3).</summary>
    public readonly struct AnswerPetitionCommand
    {
        public readonly EntityId CrawlerId;
        public readonly bool Grant;

        public AnswerPetitionCommand(EntityId crawlerId, bool grant)
        {
            CrawlerId = crawlerId;
            Grant = grant;
        }
    }

    /// <summary>What a playtest command does to its crawler.</summary>
    public enum PlaytestAction : byte
    {
        None = 0,
        /// <summary>Its warmth and trust toward the player at their most (100), its fear of the player none.</summary>
        MaxStanding = 1,
        /// <summary>Downed where it stands, as a stone beetle's blow would: the fallen's rule takes it from there.</summary>
        Down = 2
    }

    /// <summary>A playtest tool applied to one crawler (development builds; see <see cref="InfluenceCommandType.Playtest"/>).</summary>
    public readonly struct PlaytestCommand
    {
        public readonly EntityId CrawlerId;
        public readonly PlaytestAction Action;

        public PlaytestCommand(EntityId crawlerId, PlaytestAction action)
        {
            CrawlerId = crawlerId;
            Action = action;
        }
    }

    /// <summary>The patron offers one of its people gold to take up <see cref="Technique"/> in place of the band's other (Epic 11, S4.6, D16).</summary>
    public readonly struct SponsorTechniqueCommand
    {
        public readonly EntityId CrawlerId;
        public readonly Simpiens.Simulation.Skills.Technique Technique;

        public SponsorTechniqueCommand(EntityId crawlerId, Simpiens.Simulation.Skills.Technique technique)
        {
            CrawlerId = crawlerId;
            Technique = technique;
        }
    }

    /// <summary>The player signs a crawler on with the guild at a wage per caravan visit (Epic 10 G4, D2).</summary>
    public readonly struct RecruitCommand
    {
        public readonly EntityId CrawlerId;
        public readonly ushort Wage;

        public RecruitCommand(EntityId crawlerId, ushort wage)
        {
            CrawlerId = crawlerId;
            Wage = wage;
        }
    }

    /// <summary>The player lets a guild member go (D4).</summary>
    public readonly struct DismissCommand
    {
        public readonly EntityId CrawlerId;

        public DismissCommand(EntityId crawlerId)
        {
            CrawlerId = crawlerId;
        }
    }

    /// <summary>The player sets a guild member's wage per caravan visit.</summary>
    public readonly struct SetWageCommand
    {
        public readonly EntityId CrawlerId;
        public readonly ushort Wage;

        public SetWageCommand(EntityId crawlerId, ushort wage)
        {
            CrawlerId = crawlerId;
            Wage = wage;
        }
    }

    /// <summary>
    /// The player sends one of the guild's parties out (Epic 10 G5, D7; the party by its slot since Epic 10 Part 2, W5,
    /// D65): the sector, how many of what its nodes yield to bring back, when to turn back, and how many draughts each
    /// member carries from the stall's stock (W2, D44). Its members are the party's. Zero-allocation.
    /// </summary>
    public readonly struct DispatchExpeditionCommand
    {
        /// <summary>A party's members at most.</summary>
        public const int MaxMembers = 4;

        /// <summary>The most draughts a member is given to carry (D44).</summary>
        public const byte MaxDraughts = 2;

        public readonly byte PartySlot;
        public readonly byte TargetSectorId;
        public readonly byte Goal;
        public readonly RetreatRule Rule;
        public readonly byte Draughts;

        /// <summary>A gathering, or a clear of a lair (Epic 10 Part 3, K7.1, Q8): its index in the map's lairs; a clear's sector is the lair's.</summary>
        public readonly ExpeditionKind Kind;
        public readonly byte LairIndex;

        public DispatchExpeditionCommand(byte partySlot, byte targetSectorId, byte goal, RetreatRule rule, byte draughts = 0, ExpeditionKind kind = ExpeditionKind.Gather, byte lairIndex = 0)
        {
            if (draughts > MaxDraughts) throw new ArgumentException($"A member carries at most {MaxDraughts} draughts.", nameof(draughts));
            Kind = kind;
            LairIndex = lairIndex;
            PartySlot = partySlot;
            TargetSectorId = targetSectorId;
            Goal = goal;
            Rule = rule;
            Draughts = draughts;
        }
    }

    /// <summary>The player calls one of the guild's parties home (D7), by its slot.</summary>
    public readonly struct RecallExpeditionCommand
    {
        public readonly byte PartySlot;

        public RecallExpeditionCommand(byte partySlot)
        {
            PartySlot = partySlot;
        }
    }

    /// <summary>
    /// The player sets the members of one of the guild's parties (Epic 10 Part 2, W5, D65): up to
    /// <see cref="DispatchExpeditionCommand.MaxMembers"/> guild members, in order; a member in another party moves over,
    /// and none empties the party. The party outlives its expeditions. Zero-allocation.
    /// </summary>
    public readonly struct FormPartyCommand
    {
        public readonly byte PartySlot;
        public readonly int Count;
        private readonly EntityId _member0, _member1, _member2, _member3;

        public FormPartyCommand(byte partySlot, ReadOnlySpan<EntityId> members)
        {
            if (members.Length > DispatchExpeditionCommand.MaxMembers) throw new ArgumentException($"A party has at most {DispatchExpeditionCommand.MaxMembers} members.", nameof(members));
            PartySlot = partySlot;
            Count = members.Length;
            _member0 = Count > 0 ? members[0] : default;
            _member1 = Count > 1 ? members[1] : default;
            _member2 = Count > 2 ? members[2] : default;
            _member3 = Count > 3 ? members[3] : default;
        }

        public EntityId this[int index] => index switch
        {
            0 => _member0,
            1 => _member1,
            2 => _member2,
            3 => _member3,
            _ => throw new ArgumentOutOfRangeException(nameof(index)),
        };
    }

    /// <summary>The player buys a piece of decor (Epic PLACES plan 4, E.5, D6) for the map's decor slot at this index.</summary>
    public readonly struct PlaceDecorCommand
    {
        public readonly byte SlotIndex;
        public readonly Simpiens.Simulation.Places.DecorKind Kind;

        public PlaceDecorCommand(byte slotIndex, Simpiens.Simulation.Places.DecorKind kind)
        {
            SlotIndex = slotIndex;
            Kind = kind;
        }
    }

    /// <summary>The player takes the piece out of the map's decor slot at this index (Epic PLACES plan 4, E.5, D6): no refund.</summary>
    public readonly struct TakeOutDecorCommand
    {
        public readonly byte SlotIndex;

        public TakeOutDecorCommand(byte slotIndex)
        {
            SlotIndex = slotIndex;
        }
    }

    /// <summary>The player builds a station (Epic 10 Part 2, D10): the one at this index of the map's stations.</summary>
    public readonly struct BuildStationCommand
    {
        public readonly byte StationIndex;

        public BuildStationCommand(byte stationIndex)
        {
            StationIndex = stationIndex;
        }
    }

    /// <summary>The player hires a crawler to work a station at a wage per caravan visit (Epic 10 Part 2, D8, D9).</summary>
    public readonly struct HireArtisanCommand
    {
        public readonly EntityId CrawlerId;
        public readonly ushort Wage;
        public readonly byte StationIndex;

        public HireArtisanCommand(EntityId crawlerId, byte stationIndex, ushort wage)
        {
            CrawlerId = crawlerId;
            StationIndex = stationIndex;
            Wage = wage;
        }
    }

    /// <summary>The player orders makes at a station (Epic 10 Part 2, D32): this many of an item its recipe makes; none cancels.</summary>
    public readonly struct OrderStationCommand
    {
        public readonly ItemType Item;
        public readonly ushort Count;
        public readonly byte StationIndex;

        /// <summary>Mend worn pieces of the item instead of making new ones (Epic 10 Part 2, W4, D59).</summary>
        public readonly bool Repair;

        public OrderStationCommand(byte stationIndex, ItemType item, ushort count, bool repair = false)
        {
            StationIndex = stationIndex;
            Item = item;
            Count = count;
            Repair = repair;
        }
    }

    /// <summary>The player sets which of the day's six blocks an artisan works (Epic 10 Part 2, D12): a mask, block 0 from 06:00.</summary>
    public readonly struct SetShiftsCommand
    {
        public readonly EntityId CrawlerId;
        public readonly byte Shifts;

        public SetShiftsCommand(EntityId crawlerId, byte shifts)
        {
            CrawlerId = crawlerId;
            Shifts = shifts;
        }
    }

    /// <summary>The player gives a guild member gear from the stall's stock (D12): no gold changes hands.</summary>
    public readonly struct GiveGearCommand
    {
        public readonly EntityId CrawlerId;
        public readonly ItemType Item;

        /// <summary>The hazard it is given for (Epic 10 Part 2, W3, D50): gear that cuts it more may replace what the member wears; None for none.</summary>
        public readonly Simpiens.Simulation.World.HazardKind Against;

        /// <summary>Given for a fight (Epic 10 Part 3, K7.4: arms and armour for a clear): a piece that outfits it better for fighting may replace what it wears.</summary>
        public readonly bool ForFighting;

        public GiveGearCommand(EntityId crawlerId, ItemType item, Simpiens.Simulation.World.HazardKind against = Simpiens.Simulation.World.HazardKind.None, bool forFighting = false)
        {
            CrawlerId = crawlerId;
            Item = item;
            Against = against;
            ForFighting = forFighting;
        }
    }

    public readonly struct PostBountyCommand
    {
        public readonly ushort BountyId;
        public readonly BountyType Type;
        public readonly byte SectorId;
        public readonly ItemType ItemType;
        public readonly byte Quantity;
        public readonly ushort RewardGold;
        public readonly uint DurationTicks;
        public readonly Vec2 TargetLocation;
        public readonly EntityId CreatorStallId;

        /// <summary>A hunt's lair, its index in the map's lairs (Epic 10 Part 3, K6.1); <see cref="NoLair"/> for any other kind.</summary>
        public readonly byte LairIndex;
        public const byte NoLair = byte.MaxValue;

        /// <summary>
        /// A hunt's quarry (Epic 11, S7.4, D34): a named creature of the lair, paid on its death by the damage each hunter dealt
        /// it, not on the lair emptied; empty for a hunt of the whole lair.
        /// </summary>
        public readonly EntityId Quarry;

        public PostBountyCommand(
            ushort bountyId,
            BountyType type,
            byte sectorId,
            ItemType itemType,
            byte quantity,
            ushort rewardGold,
            uint durationTicks = 1000,
            Vec2 targetLocation = default,
            EntityId creatorStallId = default,
            byte lairIndex = NoLair,
            EntityId quarry = default)
        {
            LairIndex = lairIndex;
            Quarry = quarry;
            BountyId = bountyId;
            Type = type;
            SectorId = sectorId;
            ItemType = itemType;
            Quantity = quantity;
            RewardGold = rewardGold;
            DurationTicks = durationTicks > 0 ? durationTicks : 1000;
            TargetLocation = targetLocation;
            CreatorStallId = creatorStallId;
        }
    }

    public readonly struct CancelBountyCommand
    {
        public readonly ushort BountyId;

        public CancelBountyCommand(ushort bountyId)
        {
            BountyId = bountyId;
        }
    }

    /// <summary>One price in a price command: the item and its new price (0 keeps the current one).</summary>
    public readonly struct StallPrice
    {
        public readonly ItemType Item;
        public readonly ushort Price;

        public StallPrice(ItemType item, ushort price)
        {
            Item = item;
            Price = price;
        }
    }

    [System.Runtime.CompilerServices.InlineArray(UpdateStallPricesCommand.Capacity)]
    public struct StallPrices
    {
        private StallPrice _entry;
    }

    /// <summary>
    /// The player sets a stall's prices (item system I5): up to <see cref="Capacity"/> (item, price) pairs, applied
    /// together on the next tick in their order. A price of 0 keeps the current one, and an item the stall doesn't trade
    /// is ignored. Zero-allocation: the pairs are a fixed table.
    /// </summary>
    public readonly struct UpdateStallPricesCommand
    {
        /// <summary>As many prices as a stall trades goods.</summary>
        public const int Capacity = Simpiens.Simulation.Economy.TradeStallData.GoodsCapacity;

        public readonly EntityId StallId;
        public readonly int Count;
        private readonly StallPrices _prices;

        public UpdateStallPricesCommand(EntityId stallId) : this(stallId, 0, default)
        {
        }

        private UpdateStallPricesCommand(EntityId stallId, int count, in StallPrices prices)
        {
            StallId = stallId;
            Count = count;
            _prices = prices;
        }

        public StallPrice this[int index] => _prices[index];

        /// <summary>The same command setting one more price (replacing an earlier price for the same item).</summary>
        public UpdateStallPricesCommand With(ItemType item, ushort price)
        {
            var prices = _prices;
            for (int i = 0; i < Count; i++)
            {
                if (prices[i].Item == item)
                {
                    prices[i] = new StallPrice(item, price);
                    return new UpdateStallPricesCommand(StallId, Count, prices);
                }
            }
            if (Count >= Capacity) throw new System.InvalidOperationException($"A price command sets at most {Capacity} prices.");
            prices[Count] = new StallPrice(item, price);
            return new UpdateStallPricesCommand(StallId, Count + 1, prices);
        }
    }

    /// <summary>The player calms one crawler (the dossier's Calm Frustration).</summary>
    public readonly struct CalmCrawlerCommand
    {
        public readonly EntityId CrawlerId;

        public CalmCrawlerCommand(EntityId crawlerId)
        {
            CrawlerId = crawlerId;
        }
    }

    /// <summary>
    /// A strongly-typed data object representing a player input or external intervention.
    /// Operates as a zero-allocation command struct applied at fixed simulation tick boundaries.
    /// </summary>
    public readonly struct InfluenceEvent
    {
        public readonly string SourceId;
        public readonly InfluenceCommandType CommandType;
        public readonly PostBountyCommand PostBounty;
        public readonly CancelBountyCommand CancelBounty;
        public readonly UpdateStallPricesCommand UpdateStallPrices;
        public readonly CalmCrawlerCommand CalmCrawler;
        public readonly RecruitCommand Recruit;
        public readonly DismissCommand Dismiss;
        public readonly SetWageCommand SetWage;
        public readonly DispatchExpeditionCommand DispatchExpedition;
        public readonly RecallExpeditionCommand RecallExpedition;
        public readonly FormPartyCommand FormParty;
        public readonly GiveGearCommand GiveGear;
        public readonly BuildStationCommand BuildStation;
        public readonly HireArtisanCommand HireArtisan;
        public readonly OrderStationCommand OrderStation;
        public readonly SetShiftsCommand SetShifts;
        public readonly SponsorTechniqueCommand SponsorTechnique;
        public readonly PlaytestCommand Playtest;
        public readonly PlaceDecorCommand PlaceDecor;
        public readonly TakeOutDecorCommand TakeOutDecor;
        public readonly AnswerPetitionCommand AnswerPetition;
        public readonly RequestLoanCommand RequestLoan;
        public readonly RepayLoanCommand RepayLoan;
        public readonly DescendCommand Descend;

        public string LegacyCommandName => CommandType switch
        {
            InfluenceCommandType.PostBounty => "PostBounty",
            InfluenceCommandType.CancelBounty => "CancelBounty",
            InfluenceCommandType.UpdateStallPrices => "UpdateStallPrices",
            InfluenceCommandType.CalmCrawler => "CalmCrawler",
            InfluenceCommandType.Recruit => "Recruit",
            InfluenceCommandType.Dismiss => "Dismiss",
            InfluenceCommandType.SetWage => "SetWage",
            InfluenceCommandType.DispatchExpedition => "DispatchExpedition",
            InfluenceCommandType.RecallExpedition => "RecallExpedition",
            InfluenceCommandType.GiveGear => "GiveGear",
            InfluenceCommandType.BuildStation => "BuildStation",
            InfluenceCommandType.HireArtisan => "HireArtisan",
            InfluenceCommandType.OrderStation => "OrderStation",
            InfluenceCommandType.SetShifts => "SetShifts",
            InfluenceCommandType.FormParty => "FormParty",
            InfluenceCommandType.SponsorTechnique => "SponsorTechnique",
            InfluenceCommandType.Playtest => "Playtest",
            InfluenceCommandType.PlaceDecor => "PlaceDecor",
            InfluenceCommandType.TakeOutDecor => "TakeOutDecor",
            InfluenceCommandType.AnswerPetition => "AnswerPetition",
            InfluenceCommandType.RequestLoan => "RequestLoan",
            InfluenceCommandType.RepayLoan => "RepayLoan",
            InfluenceCommandType.DescendToNextFloor => "DescendToNextFloor",
            _ => string.Empty
        };

        public InfluenceEvent(
            string sourceId,
            InfluenceCommandType commandType,
            in PostBountyCommand postBounty = default,
            in CancelBountyCommand cancelBounty = default,
            in UpdateStallPricesCommand updateStallPrices = default,
            in CalmCrawlerCommand calmCrawler = default,
            in RecruitCommand recruit = default,
            in DismissCommand dismiss = default,
            in SetWageCommand setWage = default,
            in DispatchExpeditionCommand dispatchExpedition = default,
            in GiveGearCommand giveGear = default,
            in BuildStationCommand buildStation = default,
            in HireArtisanCommand hireArtisan = default,
            in OrderStationCommand orderStation = default,
            in SetShiftsCommand setShifts = default,
            in RecallExpeditionCommand recallExpedition = default,
            in FormPartyCommand formParty = default,
            in SponsorTechniqueCommand sponsorTechnique = default,
            in PlaytestCommand playtest = default,
            in PlaceDecorCommand placeDecor = default,
            in TakeOutDecorCommand takeOutDecor = default,
            in AnswerPetitionCommand answerPetition = default,
            in RequestLoanCommand requestLoan = default,
            in RepayLoanCommand repayLoan = default,
            in DescendCommand descend = default)
        {
            Descend = descend;
            RequestLoan = requestLoan;
            RepayLoan = repayLoan;
            AnswerPetition = answerPetition;
            PlaceDecor = placeDecor;
            TakeOutDecor = takeOutDecor;
            SponsorTechnique = sponsorTechnique;
            Playtest = playtest;
            RecallExpedition = recallExpedition;
            FormParty = formParty;
            BuildStation = buildStation;
            HireArtisan = hireArtisan;
            OrderStation = orderStation;
            SetShifts = setShifts;
            DispatchExpedition = dispatchExpedition;
            GiveGear = giveGear;
            SourceId = sourceId;
            CommandType = commandType;
            PostBounty = postBounty;
            CancelBounty = cancelBounty;
            UpdateStallPrices = updateStallPrices;
            CalmCrawler = calmCrawler;
            Recruit = recruit;
            Dismiss = dismiss;
            SetWage = setWage;
        }

        public static InfluenceEvent CreateRecruit(string sourceId, EntityId crawlerId, ushort wage)
        {
            return new InfluenceEvent(sourceId, InfluenceCommandType.Recruit, recruit: new RecruitCommand(crawlerId, wage));
        }

        public static InfluenceEvent CreateDismiss(string sourceId, EntityId crawlerId)
        {
            return new InfluenceEvent(sourceId, InfluenceCommandType.Dismiss, dismiss: new DismissCommand(crawlerId));
        }

        public static InfluenceEvent CreateSetWage(string sourceId, EntityId crawlerId, ushort wage)
        {
            return new InfluenceEvent(sourceId, InfluenceCommandType.SetWage, setWage: new SetWageCommand(crawlerId, wage));
        }

        public static InfluenceEvent CreateDispatchExpedition(string sourceId, in DispatchExpeditionCommand cmd)
        {
            return new InfluenceEvent(sourceId, InfluenceCommandType.DispatchExpedition, dispatchExpedition: cmd);
        }

        public static InfluenceEvent CreateRecallExpedition(string sourceId, byte partySlot)
        {
            return new InfluenceEvent(sourceId, InfluenceCommandType.RecallExpedition, recallExpedition: new RecallExpeditionCommand(partySlot));
        }

        public static InfluenceEvent CreateFormParty(string sourceId, in FormPartyCommand cmd)
        {
            return new InfluenceEvent(sourceId, InfluenceCommandType.FormParty, formParty: cmd);
        }

        public static InfluenceEvent CreateGiveGear(string sourceId, EntityId crawlerId, ItemType item, Simpiens.Simulation.World.HazardKind against = Simpiens.Simulation.World.HazardKind.None, bool forFighting = false)
        {
            return new InfluenceEvent(sourceId, InfluenceCommandType.GiveGear, giveGear: new GiveGearCommand(crawlerId, item, against, forFighting));
        }

        public static InfluenceEvent CreateBuildStation(string sourceId, byte stationIndex)
        {
            return new InfluenceEvent(sourceId, InfluenceCommandType.BuildStation, buildStation: new BuildStationCommand(stationIndex));
        }

        public static InfluenceEvent CreateHireArtisan(string sourceId, EntityId crawlerId, byte stationIndex, ushort wage)
        {
            return new InfluenceEvent(sourceId, InfluenceCommandType.HireArtisan, hireArtisan: new HireArtisanCommand(crawlerId, stationIndex, wage));
        }

        public static InfluenceEvent CreateOrderStation(string sourceId, byte stationIndex, ItemType item, ushort count, bool repair = false)
        {
            return new InfluenceEvent(sourceId, InfluenceCommandType.OrderStation, orderStation: new OrderStationCommand(stationIndex, item, count, repair));
        }

        public static InfluenceEvent CreateSetShifts(string sourceId, EntityId crawlerId, byte shifts)
        {
            return new InfluenceEvent(sourceId, InfluenceCommandType.SetShifts, setShifts: new SetShiftsCommand(crawlerId, shifts));
        }

        /// <summary>A playtest tool on <paramref name="crawlerId"/> (development builds).</summary>
        public static InfluenceEvent CreatePlaytest(string sourceId, EntityId crawlerId, PlaytestAction action)
        {
            return new InfluenceEvent(sourceId, InfluenceCommandType.Playtest, playtest: new PlaytestCommand(crawlerId, action));
        }

        /// <summary>The player buys <paramref name="kind"/> for the map's decor slot <paramref name="slotIndex"/> (Epic PLACES plan 4, E.5).</summary>
        public static InfluenceEvent CreatePlaceDecor(string sourceId, byte slotIndex, Simpiens.Simulation.Places.DecorKind kind)
        {
            return new InfluenceEvent(sourceId, InfluenceCommandType.PlaceDecor, placeDecor: new PlaceDecorCommand(slotIndex, kind));
        }

        /// <summary>The player takes the piece out of the map's decor slot <paramref name="slotIndex"/> (Epic PLACES plan 4, E.5).</summary>
        public static InfluenceEvent CreateTakeOutDecor(string sourceId, byte slotIndex)
        {
            return new InfluenceEvent(sourceId, InfluenceCommandType.TakeOutDecor, takeOutDecor: new TakeOutDecorCommand(slotIndex));
        }

        /// <summary>The player grants or declines <paramref name="crawlerId"/>'s open petition (Epic LIFE-3, L7.2, Q3).</summary>
        public static InfluenceEvent CreateAnswerPetition(string sourceId, EntityId crawlerId, bool grant)
        {
            return new InfluenceEvent(sourceId, InfluenceCommandType.AnswerPetition, answerPetition: new AnswerPetitionCommand(crawlerId, grant));
        }

        /// <summary>The player requests an emergency caravan loan for the outpost stall (Epic SHELL, SHL-1, D2).</summary>
        public static InfluenceEvent CreateRequestLoan(string sourceId, EntityId stallId = default)
        {
            return new InfluenceEvent(sourceId, InfluenceCommandType.RequestLoan, requestLoan: new RequestLoanCommand(stallId));
        }

        /// <summary>The player repays part or all (amount 0 = full balance) of the active emergency caravan loan (Epic SHELL, SHL-1, D2).</summary>
        public static InfluenceEvent CreateRepayLoan(string sourceId, uint amount = 0, EntityId stallId = default)
        {
            return new InfluenceEvent(sourceId, InfluenceCommandType.RepayLoan, repayLoan: new RepayLoanCommand(stallId, amount));
        }

        /// <summary>The player descends one-way to the next floor after breaching its gate (Epic 12, D1.4, Q3–Q4).</summary>
        public static InfluenceEvent CreateDescend(string sourceId, float storyFollowerShare = -1f)
        {
            return new InfluenceEvent(sourceId, InfluenceCommandType.DescendToNextFloor, descend: new DescendCommand(storyFollowerShare));
        }

        public static InfluenceEvent CreateSponsorTechnique(string sourceId, EntityId crawlerId, Simpiens.Simulation.Skills.Technique technique)
        {
            return new InfluenceEvent(sourceId, InfluenceCommandType.SponsorTechnique, sponsorTechnique: new SponsorTechniqueCommand(crawlerId, technique));
        }

        public static InfluenceEvent CreatePostBounty(string sourceId, in PostBountyCommand cmd)
        {
            return new InfluenceEvent(sourceId, InfluenceCommandType.PostBounty, postBounty: cmd);
        }

        public static InfluenceEvent CreateCancelBounty(string sourceId, ushort bountyId)
        {
            return new InfluenceEvent(sourceId, InfluenceCommandType.CancelBounty, cancelBounty: new CancelBountyCommand(bountyId));
        }

        public static InfluenceEvent CreateUpdateStallPrices(string sourceId, in UpdateStallPricesCommand cmd)
        {
            return new InfluenceEvent(sourceId, InfluenceCommandType.UpdateStallPrices, updateStallPrices: cmd);
        }

        public static InfluenceEvent CreateCalmCrawler(string sourceId, EntityId crawlerId)
        {
            return new InfluenceEvent(sourceId, InfluenceCommandType.CalmCrawler, calmCrawler: new CalmCrawlerCommand(crawlerId));
        }

        /// <summary>
        /// Legacy constructor for backward compatibility with string-based tests and tools.
        /// Parses CSV payloads at instantiation time rather than inside the simulation hot loop.
        /// </summary>
        public InfluenceEvent(string sourceId, string commandType, string payload)
        {
            SourceId = sourceId;
            PostBounty = default;
            CancelBounty = default;
            UpdateStallPrices = default;
            CalmCrawler = default;
            Recruit = default;
            Dismiss = default;
            SetWage = default;

            if (string.Equals(commandType, "PostBounty", StringComparison.OrdinalIgnoreCase))
            {
                CommandType = InfluenceCommandType.PostBounty;
                if (!string.IsNullOrEmpty(payload))
                {
                    string[] parts = payload.Split(new char[] { ',', ':', ';' }, StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length >= 6)
                    {
                        ushort.TryParse(parts[0].Trim(), out ushort bId);
                        Enum.TryParse<BountyType>(parts[1].Trim(), true, out var bType);
                        byte.TryParse(parts[2].Trim(), out byte sId);
                        Enum.TryParse<ItemType>(parts[3].Trim(), true, out var iType);
                        byte.TryParse(parts[4].Trim(), out byte qty);
                        ushort.TryParse(parts[5].Trim(), out ushort reward);

                        uint duration = 1000;
                        if (parts.Length > 6) uint.TryParse(parts[6].Trim(), out duration);

                        Vec2 loc = Vec2.Zero;
                        if (parts.Length > 8)
                        {
                            float.TryParse(parts[7].Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float x);
                            float.TryParse(parts[8].Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float y);
                            loc = new Vec2(x, y);
                        }

                        PostBounty = new PostBountyCommand(bId, bType, sId, iType, qty, reward, duration, loc);
                    }
                }
            }
            else if (string.Equals(commandType, "CancelBounty", StringComparison.OrdinalIgnoreCase))
            {
                CommandType = InfluenceCommandType.CancelBounty;
                if (!string.IsNullOrEmpty(payload) && ushort.TryParse(payload.Trim(), out ushort bId))
                {
                    CancelBounty = new CancelBountyCommand(bId);
                }
            }
            else if (string.Equals(commandType, "CalmCrawler", StringComparison.OrdinalIgnoreCase))
            {
                CommandType = InfluenceCommandType.CalmCrawler;
                if (!string.IsNullOrEmpty(payload) && EntityId.TryParse(payload.Trim(), out var crawlerId))
                {
                    CalmCrawler = new CalmCrawlerCommand(crawlerId);
                }
            }
            else
            {
                CommandType = InfluenceCommandType.None;
            }
        }
    }
}
