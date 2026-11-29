using System.Runtime.InteropServices;

namespace Simpiens.Simulation.Workshops
{
    /// <summary>
    /// An artisan's terms (Epic 10 Part 2, D9): who works which station, at what wage per caravan visit, since when, and
    /// how many visits in a row it has gone unpaid; which blocks of the day it works (D12), how long it has been on shift
    /// without a gap (D35), and whether it broke from its shift and is off until rested (D16). Saved as raw memory
    /// (format 10), in hire order: the order wages are paid in. Its practice is its skill now (Epic 10 Part 3, K9.3c): W4's
    /// count of makes left the contract inside format 11. Its employer (Epic PLACES plan 3, S.1, D7; format 16): the patron, or a
    /// business's owner, whose account pays it and toward whom it judges its work.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public readonly struct ArtisanContract
    {
        public readonly EntityId CrawlerId;
        public readonly uint JoinTick;
        public readonly ushort Wage;

        /// <summary>The station it works: its index among the map's stations.</summary>
        public readonly byte StationIndex;

        public readonly byte UnpaidVisits;

        /// <summary>The blocks of the day it works, a <see cref="ShiftBlocks"/> mask; none until the player sets them (D12).</summary>
        public readonly byte Shifts;

        /// <summary>It broke from an overlong shift and works none until rested (D16).</summary>
        public readonly bool OnBreak;

        /// <summary>Ticks on shift without a gap (D35): 0 off shift and on a break.</summary>
        public readonly ushort ShiftRunTicks;

        /// <summary>Who employs it: default for the patron (the player), else the business's owner (D7).</summary>
        public readonly EntityId Employer;

        public ArtisanContract(EntityId crawlerId, byte stationIndex, ushort wage, uint joinTick, byte unpaidVisits = 0, byte shifts = 0, bool onBreak = false, ushort shiftRunTicks = 0,
            EntityId employer = default)
        {
            Employer = employer == WorldRegistry.PlayerEntityId ? default : employer;
            ShiftRunTicks = shiftRunTicks;
            CrawlerId = crawlerId;
            StationIndex = stationIndex;
            Wage = wage;
            JoinTick = joinTick;
            UnpaidVisits = unpaidVisits;
            Shifts = shifts;
            OnBreak = onBreak;
        }

        /// <summary>The patron employs it: the player's commands reach it, the stall's treasury pays it.</summary>
        public bool ForPatron => Employer == default;

        /// <summary>Its employer's id, as the groups and memories know it: the player's entity for the patron.</summary>
        public EntityId EmployerId => ForPatron ? WorldRegistry.PlayerEntityId : Employer;

        /// <summary>It works for itself: a business's owner keeping its own station, at no wage (D7).</summary>
        public bool OwnHand => !ForPatron && Employer == CrawlerId;

        public ArtisanContract WithWage(ushort wage) => new ArtisanContract(CrawlerId, StationIndex, wage, JoinTick, UnpaidVisits, Shifts, OnBreak, ShiftRunTicks, Employer);
        public ArtisanContract WithUnpaidVisits(byte unpaidVisits) => new ArtisanContract(CrawlerId, StationIndex, Wage, JoinTick, unpaidVisits, Shifts, OnBreak, ShiftRunTicks, Employer);
        public ArtisanContract WithShifts(byte shifts) => new ArtisanContract(CrawlerId, StationIndex, Wage, JoinTick, UnpaidVisits, shifts, OnBreak, ShiftRunTicks, Employer);
        public ArtisanContract WithOnBreak(bool onBreak) => new ArtisanContract(CrawlerId, StationIndex, Wage, JoinTick, UnpaidVisits, Shifts, onBreak, onBreak ? (ushort)0 : ShiftRunTicks, Employer);
        public ArtisanContract WithShiftRun(ushort ticks) => new ArtisanContract(CrawlerId, StationIndex, Wage, JoinTick, UnpaidVisits, Shifts, OnBreak, ticks, Employer);

        /// <summary>The contract under a new employer (a business handed over, Epic PLACES plan 3, B.2): its own hand, at no wage, if it is the heir itself.</summary>
        public ArtisanContract WithEmployer(EntityId employer) => new ArtisanContract(CrawlerId, StationIndex, employer == CrawlerId ? (ushort)0 : Wage, JoinTick,
            employer == CrawlerId ? (byte)0 : UnpaidVisits, Shifts, OnBreak, ShiftRunTicks, employer);
    }
}
