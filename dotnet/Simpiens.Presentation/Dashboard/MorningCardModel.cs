using System;
using System.Collections.Generic;
using Simpiens.Narrative;
using Simpiens.Simulation;

namespace Simpiens.Presentation.Dashboard
{
    /// <summary>One highlight line on the dawn Morning Card (Epic LIFE-2, L6.6, Q10).</summary>
    public readonly struct MorningEntry
    {
        public MorningEntry(string text, EntityId actorId)
        {
            Text = text ?? string.Empty;
            ActorId = actorId;
        }

        public string Text { get; }
        public EntityId ActorId { get; }
        public bool CanLocate => !ActorId.IsEmpty;
    }

    /// <summary>
    /// Dismissible dawn summary ("Yesterday at the outpost") showing up to five top charted highlights from the
    /// previous day at 06:00 on Day 2+ (Epic LIFE-2, L6.6, Q10). Zero steady-frame allocations when closed and day unchanged.
    /// </summary>
    public sealed class MorningCardModel
    {
        public const int MaxEntries = 5;
        private const int ScanLimit = 512;

        private readonly DashboardContext _context;
        private readonly List<MorningEntry> _entries = new List<MorningEntry>(MaxEntries);
        private readonly List<ChronicleEvent> _scratch = new List<ChronicleEvent>(ScanLimit);
        private readonly List<(ChronicleEvent Event, int Priority)> _ranked = new List<(ChronicleEvent, int)>(32);
        private uint _lastEpoch = uint.MaxValue;
        private int _lastShownDay;
        private bool _epochSeen;

        public MorningCardModel(DashboardContext context)
        {
            _context = context;
        }

        public bool IsOpen { get; private set; }
        public string Title { get; private set; } = string.Empty;
        public int ShownDay { get; private set; }
        public IReadOnlyList<MorningEntry> Entries => _entries;

        public void Refresh()
        {
            var clock = _context?.Clock;
            if (clock == null) return;
            long tick = clock.CurrentTick;
            int day = (int)DayClock.Day(tick);
            uint epoch = _context.Simulation?.SessionEpoch ?? 0u;

            if (!_epochSeen || epoch != _lastEpoch)
            {
                _epochSeen = true;
                _lastEpoch = epoch;
                int hour = DayClock.HourOfDay(tick);
                _lastShownDay = hour >= DayClock.HourOfDay(DayClock.StartMinute * DayClock.TicksPerMinute) ? day : day - 1;
                IsOpen = false;
                return;
            }

            if (day >= 2 && DayClock.MinuteOfDay(tick) >= DayClock.StartMinute && day > _lastShownDay)
            {
                _lastShownDay = day;
                BuildForDay(day - 1);
            }
        }

        /// <summary>Builds highlights for completed 1-based <paramref name="completedDay"/> (used at dawn and by tests).</summary>
        public bool BuildForDay(int completedDay)
        {
            _entries.Clear();
            IsOpen = false;
            ShownDay = completedDay;
            Title = $"YESTERDAY AT THE OUTPOST - DAY {completedDay}";

            var chronicle = _context?.Chronicle;
            if (chronicle == null || completedDay < 1) return false;

            long endTick = (long)completedDay * DayClock.TicksPerDay - (long)DayClock.StartMinute * DayClock.TicksPerMinute;
            long startTick = Math.Max(0L, endTick - DayClock.TicksPerDay);

            _scratch.Clear();
            _ranked.Clear();
            chronicle.GetAllRecentEvents(_scratch, ScanLimit);

            for (int i = 0; i < _scratch.Count; i++)
            {
                var evt = _scratch[i];
                if (evt.SimulationTick < startTick || evt.SimulationTick >= endTick) continue;
                if (_context.Sectors != null && evt.SectorId > 0 && !_context.Sectors.IsExplored(evt.SectorId)) continue;
                int prio = PriorityOf(evt);
                if (prio <= 0) continue;
                _ranked.Add((evt, prio));
            }

            if (_ranked.Count == 0) return false;

            _ranked.Sort((a, b) =>
            {
                int byPrio = b.Priority.CompareTo(a.Priority);
                return byPrio != 0 ? byPrio : b.Event.SimulationTick.CompareTo(a.Event.SimulationTick);
            });

            int count = Math.Min(MaxEntries, _ranked.Count);
            for (int i = 0; i < count; i++)
            {
                var evt = _ranked[i].Event;
                string line = _context.Formatter != null ? _context.Formatter.FormatEvent(in evt) : evt.EventType.ToString();
                EntityId actor = LocateActor(evt);
                _entries.Add(new MorningEntry(line, actor));
            }

            IsOpen = _entries.Count > 0;
            return IsOpen;
        }

        public void Dismiss() => IsOpen = false;

        public void Reset()
        {
            _entries.Clear();
            IsOpen = false;
            ShownDay = 0;
            _epochSeen = false;
        }

        private EntityId LocateActor(in ChronicleEvent evt)
        {
            var registry = _context?.Registry;
            if (!evt.ActorAId.IsEmpty && (registry == null || registry.GetEntity(evt.ActorAId)?.Agent != null))
                return evt.ActorAId;
            if (!evt.ActorBId.IsEmpty && (registry == null || registry.GetEntity(evt.ActorBId)?.Agent != null))
                return evt.ActorBId;
            return default;
        }

        private static int PriorityOf(in ChronicleEvent evt) => evt.EventType switch
        {
            ChronicleEventType.GateBreached => 100,
            ChronicleEventType.PartnerFormed => 95,
            ChronicleEventType.CrawlerDied => 90,
            ChronicleEventType.NamedCreatureSlain => 85,
            ChronicleEventType.MasterpieceMade => 80,
            ChronicleEventType.PartnerEnded => 75,
            ChronicleEventType.EpithetEarned => 70,
            ChronicleEventType.AspirationFulfilled => 68,
            ChronicleEventType.GiftGiven when evt.Intensity >= ChronicleIntensity.Dramatic => 65,
            ChronicleEventType.SupplyCaravanArrived => 50,
            _ => 0,
        };
    }
}
