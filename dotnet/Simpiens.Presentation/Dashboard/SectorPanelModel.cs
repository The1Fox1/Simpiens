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

    /// <summary>A building shown under its zone in the floor list (Epic PLACES plan 4, W.2, D10).</summary>
    public readonly struct BuildingRow
    {
        public readonly int BuildingIndex;
        public readonly int SectorId;
        public readonly string Name;
        public readonly string Owner;
        public readonly bool IsBusiness;
        public readonly bool IsLot;

        public BuildingRow(int buildingIndex, int sectorId, string name, string owner, bool isBusiness, bool isLot)
        {
            BuildingIndex = buildingIndex;
            SectorId = sectorId;
            Name = name;
            Owner = owner;
            IsBusiness = isBusiness;
            IsLot = isLot;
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
        private readonly List<BuildingRow> _buildings = new List<BuildingRow>(16);
        private readonly List<ResidentRow> _residents = new List<ResidentRow>(32);
        private readonly List<string> _events = new List<string>(MaxEvents);
        private readonly List<EntityId> _eventActors = new List<EntityId>(MaxEvents);
        private readonly List<ChronicleTier> _eventTiers = new List<ChronicleTier>(MaxEvents);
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

        /// <summary>Active chronicle category filter (Epic UI-6, UI6-2).</summary>
        public ChronicleFilter Filter { get; set; } = ChronicleFilter.All;

        /// <summary>True when the current sector has events even if the active filter hides them all.</summary>
        public bool HasUnfilteredEvents { get; private set; }

        public IReadOnlyList<SectorRow> Sectors => _sectors;
        public IReadOnlyList<BuildingRow> Buildings => _buildings;
        public string Title { get; private set; } = string.Empty;
        public string Description { get; private set; } = string.Empty;
        public IReadOnlyList<ResidentRow> Residents => _residents;
        public IReadOnlyList<string> Events => _events;

        /// <summary>Each event row's first actor (Epic UI-Beta B5): a click on the row finds it on the map; default for none.</summary>
        public IReadOnlyList<EntityId> EventActors => _eventActors;

        /// <summary>Each event row's signal tier (Epic UI-6, UI6-2): drives its left stripe tint.</summary>
        public IReadOnlyList<ChronicleTier> EventTiers => _eventTiers;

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
            _buildings.Clear();
            var map = _context.Sectors?.Map;
            var businesses = _context.Simulation?.Businesses;
            for (int i = 0; i < zones.Count; i++)
            {
                var zone = zones[i];
                bool explored = _context.Zones.IsSectorExplored(zone.ZoneId);
                string badge = explored ? _context.Zones.GetOccupancyCount(zone.ZoneId, _context.Registry).ToString(System.Globalization.CultureInfo.InvariantCulture) : "UNCHARTED";
                _sectors.Add(new SectorRow(zone.ZoneId, zone.Name, badge, !explored, zone.ZoneId == SelectedSectorId));
                if (!explored || map == null) continue;
                for (int b = 0; b < map.Buildings.Count; b++)
                {
                    var building = map.Buildings[b];
                    if (building.SectorId != zone.ZoneId) continue;
                    var kindRow = Simpiens.Simulation.Places.BuildingTable.Get(building.Kind);
                    string owner = string.Empty;
                    if (kindRow.IsBusiness)
                    {
                        int biz = businesses != null ? businesses.IndexOfBuilding(b) : -1;
                        EntityId ownerId = biz >= 0 ? businesses[biz].Owner : default;
                        owner = ownerId != default
                            ? $"{Capital(kindRow.OwnerWord)}: {_context.FriendlyName(ownerId, DossierModel.UnknownName)}"
                            : $"No {kindRow.OwnerWord}";
                    }
                    _buildings.Add(new BuildingRow(b, zone.ZoneId, kindRow.Title, owner, kindRow.IsBusiness, building.IsLot));
                }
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
            _eventTiers.Clear();
            _chronicle.Clear();
            _context.Chronicle?.GetSectorEvents(SelectedSectorId, _chronicle, MaxEvents);
            HasUnfilteredEvents = _chronicle.Count > 0;
            uint now = _context.Clock != null ? (uint)_context.Clock.CurrentTick : 0u;
            string sectorLabel = string.IsNullOrWhiteSpace(selected.Name) ? "this zone" : selected.Name;
            // Grouped (Epic UI-Beta B5): events in a row with the same words are one line, at the newest's time, "×N" after it
            _lastNarrative = null;
            _repeats = 0;
            for (int i = 0; i < _chronicle.Count; i++)
            {
                var evt = _chronicle[i];
                if (!ChronicleCategories.Matches(Filter, evt)) continue;

                // Collapse consecutive campfire chatter in All view into one summary line (Epic UI-6, UI6-2)
                if (Filter == ChronicleFilter.All && ChronicleCategories.IsChatter(evt.EventType))
                {
                    int end = i;
                    int count = 1;
                    while (end + 1 < _chronicle.Count && ChronicleCategories.IsChatter(_chronicle[end + 1].EventType))
                    {
                        end++;
                        count++;
                    }
                    if (count >= 2)
                    {
                        CloseGroup();
                        _lastNarrative = null;
                        _events.Add(Invariant($"{RelativeTimeFormatter.Format(evt.SimulationTick, now)} Campfire chatter in {sectorLabel} ({count} exchanges)"));
                        _eventActors.Add(evt.ActorAId);
                        _eventTiers.Add(ChronicleTier.Routine);
                        i = end;
                        continue;
                    }
                }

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
                _eventTiers.Add(ChronicleCategories.TierOf(evt));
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

        private static string Capital(string word) => string.IsNullOrEmpty(word) ? string.Empty : char.ToUpperInvariant(word[0]) + word.Substring(1);
    }
}
