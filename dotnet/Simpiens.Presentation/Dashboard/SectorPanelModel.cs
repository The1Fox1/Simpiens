using System.Collections.Generic;
using Simpiens.Cognition;
using Simpiens.Entities;
using Simpiens.Narrative;
using Simpiens.UI;
using Simpiens.Simulation;
using static System.FormattableString;

namespace Simpiens.Presentation.Dashboard
{
    /// <summary>A sector in the dashboard's list: its crawler count, or SHROUDED while uncharted.</summary>
    public readonly struct SectorRow
    {
        public readonly int SectorId;
        public readonly string Name;
        public readonly string Badge;
        public readonly bool Shrouded;
        public readonly bool Selected;

        public SectorRow(int sectorId, string name, string badge, bool shrouded, bool selected)
        {
            SectorId = sectorId;
            Name = name;
            Badge = badge;
            Shrouded = shrouded;
            Selected = selected;
        }
    }

    /// <summary>A crawler in the selected sector, as Unity's resident card showed it.</summary>
    public readonly struct ResidentRow
    {
        public readonly EntityId CrawlerId;
        public readonly string Name;
        public readonly string Activity;
        public readonly AgentVisualState State;
        public readonly string Badge;
        public readonly bool Selected;

        /// <summary>Its face (Epic UI-Beta B4), when it has a look.</summary>
        public readonly bool HasPortrait;
        public readonly Simpiens.Presentation.Art.People.PortraitKey Portrait;

        /// <summary>Where the crawler stands now (Epic PLACES plan 4, W.1, D9).</summary>
        public readonly string Place;

        public ResidentRow(EntityId crawlerId, string name, string activity, AgentVisualState state, bool selected, bool downed = false,
            bool hasPortrait = false, Simpiens.Presentation.Art.People.PortraitKey portrait = default, string place = "")
        {
            HasPortrait = hasPortrait;
            Portrait = portrait;
            Place = place ?? string.Empty;
            CrawlerId = crawlerId;
            Name = name;
            Activity = activity;
            State = state;
            Badge = downed ? DossierModel.DownedBadge : state.ToString().ToUpperInvariant();
            Selected = selected;
        }
    }

    /// <summary>
    /// The dashboard's first two columns (Unity's sectors panel and sector detail): every sector with its occupancy,
    /// then the selected sector's description, its residents and its last 100 chronicle events.
    /// </summary>
    public sealed class SectorPanelModel
    {
        public const int MaxEvents = 100;
        public const string UnchartedSuffix = " [UNCHARTED: post a Scout bounty to have it mapped]";

        private readonly DashboardContext _context;
        private readonly List<SectorRow> _sectors = new List<SectorRow>(16);
        private readonly List<ResidentRow> _residents = new List<ResidentRow>(32);
        private readonly List<string> _events = new List<string>(MaxEvents);
        private readonly List<EntityId> _eventActors = new List<EntityId>(MaxEvents);
        private string _lastNarrative;
        private int _repeats;
        private readonly List<WorldEntity> _inZone = new List<WorldEntity>(32);
        private readonly List<ChronicleEvent> _chronicle = new List<ChronicleEvent>(MaxEvents);

        private readonly Simpiens.Presentation.Art.People.MoodTracker _moods;

        // The last line takes its repeats: "×3"
        private void CloseGroup()
        {
            if (_repeats > 0) _events[_events.Count - 1] += Invariant($" ×{_repeats + 1}");
            _repeats = 0;
        }

        internal SectorPanelModel(DashboardContext context, Simpiens.Presentation.Art.People.MoodTracker moods = null)
        {
            _context = context;
            _moods = moods ?? new Simpiens.Presentation.Art.People.MoodTracker();
        }

        /// <summary>The sector shown in the detail column (the map's first real sector by default).</summary>
        public int SelectedSectorId { get; internal set; } = -1;

        public IReadOnlyList<SectorRow> Sectors => _sectors;
        public string Title { get; private set; } = string.Empty;
        public string Description { get; private set; } = string.Empty;
        public IReadOnlyList<ResidentRow> Residents => _residents;
        public IReadOnlyList<string> Events => _events;

        /// <summary>Each event row's first actor (Epic UI-Beta B5): a click on the row finds it on the map; default for none.</summary>
        public IReadOnlyList<EntityId> EventActors => _eventActors;

        /// <summary>Keeps the selection while it exists on this map; otherwise picks the map's first real sector (id 0 is transit).</summary>
        internal void EnsureSelection()
        {
            if (_context.Zones.TryGetZone(SelectedSectorId, out _)) return;
            var zones = _context.Zones.GetAllZones();
            SelectedSectorId = 0;
            for (int i = 0; i < zones.Count; i++)
            {
                if (zones[i].ZoneId == 0) continue;
                SelectedSectorId = zones[i].ZoneId;
                break;
            }
        }

        public void Refresh(EntityId selectedCrawler)
        {
            EnsureSelection();
            var zones = _context.Zones.GetAllZones();
            _sectors.Clear();
            for (int i = 0; i < zones.Count; i++)
            {
                var zone = zones[i];
                bool explored = _context.Zones.IsSectorExplored(zone.ZoneId);
                string badge = explored ? _context.Zones.GetOccupancyCount(zone.ZoneId, _context.Registry).ToString(System.Globalization.CultureInfo.InvariantCulture) : "UNCHARTED";
                _sectors.Add(new SectorRow(zone.ZoneId, zone.Name, badge, !explored, zone.ZoneId == SelectedSectorId));
            }

            var selected = _context.Zones.GetZoneById(SelectedSectorId);
            Title = (selected.Name ?? string.Empty).ToUpperInvariant();
            Description = _context.Zones.IsSectorExplored(SelectedSectorId) ? selected.Description : selected.Description + UnchartedSuffix;

            _residents.Clear();
            _context.Zones.GetAgentsInZone(SelectedSectorId, _context.Registry, _inZone);
            for (int i = 0; i < _inZone.Count; i++)
            {
                var node = _inZone[i];
                if (node == null) continue;
                var agent = node.Agent;
                var state = agent != null ? agent.VisualState : AgentVisualState.Idle;
                bool face = agent.Look.IsComplete;
                var portrait = face ? Simpiens.Presentation.Art.People.PortraitKey.Of(node.Id, agent, _moods, _context.Clock?.CurrentTick ?? 0) : default;
                string place = PlaceTexts.Of(_context.Sectors?.Map, node.Position);
                _residents.Add(new ResidentRow(node.Id, _context.LegendName(node.Id, node.Name) + _context.DebugSuffix(node.Name), // with its epithet (Epic 11, S6.6)
                    PlaceTexts.WithDoing(CallingTexts.Before(CallingTexts.Title(agent.Skills, agent.Traits), ActivityOf(agent)), place), state, node.Id == selectedCrawler, agent.IsDowned, face, portrait, place)); // its calling and place (Epic 11, S5.7; Epic PLACES plan 4, W.1)
            }

            _events.Clear();
            _eventActors.Clear();
            _chronicle.Clear();
            _context.Chronicle?.GetSectorEvents(SelectedSectorId, _chronicle, MaxEvents);
            uint now = _context.Clock != null ? (uint)_context.Clock.CurrentTick : 0u;
            // Grouped (Epic UI-Beta B5): events in a row with the same words are one line, at the newest's time, "×N" after it
            _lastNarrative = null;
            _repeats = 0;
            for (int i = 0; i < _chronicle.Count; i++)
            {
                var evt = _chronicle[i];
                string narrative = _context.Formatter != null ? _context.Formatter.FormatEvent(evt) : Invariant($"{evt.EventType} (Sector {evt.SectorId})");
                if (narrative == _lastNarrative)
                {
                    _repeats++;
                    continue;
                }
                CloseGroup();
                _lastNarrative = narrative;
                _events.Add($"{RelativeTimeFormatter.Format(evt.SimulationTick, now)} {narrative}");
                _eventActors.Add(evt.ActorAId);
            }
            CloseGroup();
        }

        /// <summary>What a crawler is doing, in words (Unity's resident card).</summary>
        public static string ActivityOf(AgentState agent)
        {
            if (agent == null) return "Unknown";
            if (agent.IsInTantrum) return "Throwing tantrum in anger";
            if (agent.IsStarvationPanicking) return "Panicking from severe hunger!";
            if (agent.IsExhaustionCollapsed) return "Collapsed from exhaustion";
            if (agent.IsYielding) return "Yielding to dominant peer";
            if (agent.IsSharing) return "Sharing food rations";
            if (agent.IsGossiping) return "Gossiping with neighbor";
            if (agent.HasActivePlan && agent.ActivePlan.CurrentAction != null) return PlanText.Action(agent.ActivePlan.CurrentAction);
            return "Loitering / Idle";
        }
    }
}
