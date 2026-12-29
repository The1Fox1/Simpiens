using System.Collections.Generic;
using Simpiens.Narrative;
using Simpiens.Simulation;
using Simpiens.Simulation.Skills;

namespace Simpiens.Presentation.Dashboard
{
    public enum AlertSeverity : byte
    {
        Milestone = 0,
        Warning = 1,
        Crisis = 2,
    }

    public enum AlertTargetWindow : byte
    {
        None = 0,
        Guild = 1,
        Stations = 2,
        Merchant = 3,
        Bounties = 4,
        DossierMind = 5,
        Descent = 6,
        HallOfLegends = 7,
    }

    public readonly struct AlertItem
    {
        public readonly ulong EventId;
        public readonly AlertSeverity Severity;
        public readonly string Title;
        public readonly string Detail;
        public readonly string TimeAgo;
        public readonly EntityId FocusEntity;
        public readonly int FocusSectorId;
        public readonly AlertTargetWindow TargetWindow;

        public AlertItem(ulong eventId, AlertSeverity severity, string title, string detail, string timeAgo,
            EntityId focusEntity, int focusSectorId, AlertTargetWindow targetWindow = AlertTargetWindow.None)
        {
            EventId = eventId;
            Severity = severity;
            Title = title;
            Detail = detail;
            TimeAgo = timeAgo;
            FocusEntity = focusEntity;
            FocusSectorId = focusSectorId;
            TargetWindow = targetWindow;
        }
    }

    /// <summary>
    /// Map-view clickable alert rail (Epic UI-6, UI6-2): surfaces high-signal Crisis, Warning, and Milestone
    /// events from the chronicle while keeping routine chatter out of the player's HUD.
    /// </summary>
    public sealed class AlertModel
    {
        public const int MaxVisible = 5;
        private const int ScanCapacity = 512;

        private readonly DashboardModel _dashboard;
        private readonly DashboardContext _context;
        private readonly List<AlertItem> _items = new List<AlertItem>(MaxVisible);
        private readonly List<ChronicleEvent> _buffer = new List<ChronicleEvent>(ScanCapacity);
        private readonly HashSet<ulong> _dismissed = new HashSet<ulong>(64);
        private ulong _lastSeenCrisisId;
        private bool _seededCrisis;

        internal AlertModel(DashboardModel dashboard, DashboardContext context)
        {
            _dashboard = dashboard;
            _context = context;
        }

        public IReadOnlyList<AlertItem> Items => _items;

        /// <summary>Most recent newly observed Crisis alert since the last <see cref="ConsumeTriggeredCrisis"/> (Epic SHELL, SHL-3, D10).</summary>
        public AlertItem? NewlyTriggeredCrisis { get; private set; }

        public void ConsumeTriggeredCrisis() => NewlyTriggeredCrisis = null;

        public void Reset()
        {
            _items.Clear();
            _dismissed.Clear();
            _lastSeenCrisisId = 0;
            _seededCrisis = false;
            NewlyTriggeredCrisis = null;
        }

        public void Dismiss(int index)
        {
            if ((uint)index >= (uint)_items.Count) return;
            _dismissed.Add(_items[index].EventId);
            _items.RemoveAt(index);
        }

        public void DismissAll()
        {
            for (int i = 0; i < _items.Count; i++) _dismissed.Add(_items[i].EventId);
            _items.Clear();
        }

        public void Activate(int index)
        {
            if ((uint)index >= (uint)_items.Count) return;
            var item = _items[index];
            switch (item.TargetWindow)
            {
                case AlertTargetWindow.Guild:
                    _dashboard.OpenGuild();
                    return;
                case AlertTargetWindow.Stations:
                    _dashboard.OpenStation();
                    return;
                case AlertTargetWindow.Merchant:
                    _dashboard.OpenMerchant();
                    return;
                case AlertTargetWindow.Bounties:
                    _dashboard.OpenBounties();
                    return;
                case AlertTargetWindow.DossierMind:
                    if (item.FocusEntity != default)
                    {
                        _dashboard.SelectCrawler(item.FocusEntity);
                        _dashboard.PanelsVisible = true;
                        _dashboard.RequestDossierTab(1);
                        _dashboard.Refresh();
                    }
                    return;
                case AlertTargetWindow.Descent:
                    _dashboard.RequestDescentModal();
                    return;
                case AlertTargetWindow.HallOfLegends:
                    _dashboard.RequestHallOfLegends();
                    return;
            }
            if (item.FocusEntity != default && _context.Registry?.GetEntity(item.FocusEntity) is var entity && entity != null)
            {
                var sectors = _context.Sectors;
                int entitySector = sectors != null ? sectors.GetSectorAt(entity.Position).Id : item.FocusSectorId;
                if (!WorldViewFrame.IsPositionExplored(sectors, entitySector, entity.Position)) return;
                if (entity.Agent != null)
                {
                    _dashboard.FindOnMap(item.FocusEntity);
                    return;
                }
                _dashboard.SelectCreatureFollow(item.FocusEntity);
                return;
            }
            if (item.FocusSectorId > 0)
            {
                if (_context.Sectors != null && !_context.Sectors.IsExplored(item.FocusSectorId)) return;
                _dashboard.FocusSector(item.FocusSectorId);
            }
        }

        public void Refresh()
        {
            _items.Clear();
            var chronicle = _context.Chronicle;
            if (chronicle == null) return;
            _buffer.Clear();
            chronicle.GetAllRecentEvents(_buffer, ScanCapacity);
            uint now = (uint)(_context.Clock?.CurrentTick ?? 0);

            for (int i = 0; i < _buffer.Count && _items.Count < MaxVisible; i++)
            {
                var evt = _buffer[i];
                if (evt.EventType == ChronicleEventType.OutpostDescended)
                {
                    if (!_dismissed.Contains(evt.EventId) && TryClassify(evt, now, out var descSev, out var descTitle, out var descWin, out var descFocus))
                    {
                        string descDetail = _context.Formatter != null ? _context.Formatter.FormatEvent(evt) : evt.EventType.ToString();
                        _items.Add(new AlertItem(evt.EventId, descSev, descTitle, descDetail, ShortAge(evt.SimulationTick, now), descFocus, evt.SectorId, descWin));
                    }
                    break; // Stop before pre-descent Floor N-1 alerts whose sector IDs map to the new floor's names
                }
                if (_dismissed.Contains(evt.EventId)) continue;
                if (!TryClassify(evt, now, out var severity, out var title, out var window, out var focus)) continue;
                string detail = _context.Formatter != null ? _context.Formatter.FormatEvent(evt) : evt.EventType.ToString();
                string ago = ShortAge(evt.SimulationTick, now);
                _items.Add(new AlertItem(evt.EventId, severity, title, detail, ago, focus, evt.SectorId, window));
            }

            // Detect newly triggered Crisis alerts across ALL recent chronicle events (not just top MaxVisible or non-dismissed)
            // so crises behind 5+ non-crisis events are never missed and dismissing an alert never re-fires an old crisis.
            if (!_seededCrisis)
            {
                for (int i = 0; i < _buffer.Count; i++)
                {
                    var evt = _buffer[i];
                    if (TryClassify(evt, now, out var sev, out _, out _, out _) && sev == AlertSeverity.Crisis && evt.EventId > _lastSeenCrisisId)
                        _lastSeenCrisisId = evt.EventId;
                }
                _seededCrisis = true;
            }
            else
            {
                ulong maxCrisis = _lastSeenCrisisId;
                for (int i = 0; i < _buffer.Count; i++)
                {
                    var evt = _buffer[i];
                    if (evt.EventId <= maxCrisis) continue;
                    if (!TryClassify(evt, now, out var sev, out var title, out var window, out var focus) || sev != AlertSeverity.Crisis) continue;
                    maxCrisis = evt.EventId;
                    string detail = _context.Formatter != null ? _context.Formatter.FormatEvent(evt) : evt.EventType.ToString();
                    string ago = ShortAge(evt.SimulationTick, now);
                    NewlyTriggeredCrisis = new AlertItem(evt.EventId, sev, title, detail, ago, focus, evt.SectorId, window);
                }
                _lastSeenCrisisId = maxCrisis;
            }
        }

        private static string ShortAge(uint tick, uint now)
        {
            uint elapsed = now > tick ? now - tick : 0u;
            if (elapsed < DayClock.TicksPerHour) return $"{elapsed * 60 / DayClock.TicksPerHour}m";
            return $"{elapsed / DayClock.TicksPerHour}h";
        }

        private bool TryClassify(in ChronicleEvent evt, uint now, out AlertSeverity severity, out string title,
            out AlertTargetWindow window, out EntityId focus)
        {
            severity = AlertSeverity.Milestone;
            title = null;
            window = AlertTargetWindow.None;
            focus = evt.ActorAId;

            switch (evt.EventType)
            {
                case ChronicleEventType.CrawlerDied:
                    severity = AlertSeverity.Crisis; title = "Crawler fell"; break;
                case ChronicleEventType.CrawlerDowned:
                case ChronicleEventType.ExpeditionDowned:
                    severity = AlertSeverity.Crisis; title = "Crawler downed"; break;
                case ChronicleEventType.UpkeepUnpaid:
                    severity = AlertSeverity.Crisis; title = "Upkeep unpaid"; window = AlertTargetWindow.Merchant; break;
                case ChronicleEventType.ArtisanBrokeDown:
                    severity = AlertSeverity.Crisis; title = "Artisan broke down"; window = AlertTargetWindow.Stations; break;
                case ChronicleEventType.StarvationPanic:
                    severity = AlertSeverity.Crisis; title = "Starvation panic"; break;
                case ChronicleEventType.TantrumStarted:
                    severity = AlertSeverity.Crisis; title = "Tantrum"; break;
                case ChronicleEventType.GroupSchism:
                    severity = AlertSeverity.Crisis; title = "Group schism"; break;
                case ChronicleEventType.CreatureNamed:
                case ChronicleEventType.CreatureRankRose:
                    severity = AlertSeverity.Crisis; title = "Nemesis emerged"; break;
                case ChronicleEventType.GateBreached:
                    if (_context.Simulation?.IsFinalFloor == true) return false; // FloorVictory alert covers final boss breach
                    severity = AlertSeverity.Crisis;
                    if (_context.Host?.CanDescend(out _, out _) == true)
                    {
                        title = "Gate breached - descend";
                        window = AlertTargetWindow.Descent;
                    }
                    else
                    {
                        title = "Gate breached";
                    }
                    break;
                case ChronicleEventType.OutpostDescended:
                    severity = AlertSeverity.Milestone; title = "Descended"; break;
                case ChronicleEventType.FloorVictory:
                    severity = AlertSeverity.Milestone; title = "Floor conquered"; window = AlertTargetWindow.HallOfLegends; break;

                case ChronicleEventType.RaiseAsked:
                    severity = AlertSeverity.Warning;
                    title = "Raise requested";
                    window = _context.Simulation?.Workshops?.IsArtisan(evt.ActorAId) == true
                        ? AlertTargetWindow.Stations
                        : AlertTargetWindow.Guild;
                    break;
                case ChronicleEventType.GuildUnpaid:
                    severity = AlertSeverity.Warning; title = "Guild wage unpaid"; window = AlertTargetWindow.Guild; break;
                case ChronicleEventType.ArtisanUnpaid:
                    severity = AlertSeverity.Warning; title = "Artisan wage unpaid"; window = AlertTargetWindow.Stations; break;
                case ChronicleEventType.GearWornOut:
                    severity = AlertSeverity.Warning; title = "Hazard gear spent"; break;
                case ChronicleEventType.ToolWornOut:
                    severity = AlertSeverity.Warning;
                    var brokenItem = (Simpiens.Simulation.Economy.ItemType)(int)evt.ExtraData;
                    title = brokenItem != Simpiens.Simulation.Economy.ItemType.None
                        ? $"{ItemTexts.Of(brokenItem).MerchantName} broke"
                        : "Tool broke";
                    break;
                case ChronicleEventType.ExpeditionTurnedBack:
                    severity = AlertSeverity.Warning; title = "Expedition turned back"; window = AlertTargetWindow.Guild; break;
                case ChronicleEventType.BountyExpired:
                    severity = AlertSeverity.Warning; title = "Bounty expired"; window = AlertTargetWindow.Bounties; break;

                case ChronicleEventType.MasterpieceMade:
                    severity = AlertSeverity.Milestone; title = "Masterpiece crafted"; break;
                case ChronicleEventType.NamedCreatureSlain:
                    severity = AlertSeverity.Milestone; title = "Nemesis slain"; break;
                case ChronicleEventType.CallingEarned:
                    severity = AlertSeverity.Milestone; title = "Calling earned"; break;
                case ChronicleEventType.EpithetEarned:
                    severity = AlertSeverity.Milestone; title = "Legend earned"; break;
                case ChronicleEventType.SkillBandReached:
                    var band = (SkillBand)((int)evt.ExtraData % 256);
                    if (band < SkillBand.Journeyman) return false;
                    severity = AlertSeverity.Milestone;
                    title = band >= SkillBand.Master ? "Master reached" : "Journeyman reached";
                    break;
                case ChronicleEventType.CrawlerRescued:
                    severity = AlertSeverity.Milestone; title = "Rescue";
                    focus = evt.ActorBId != default ? evt.ActorBId : evt.ActorAId;
                    break;
                case ChronicleEventType.SupplyCaravanArrived:
                    severity = AlertSeverity.Milestone; title = "Caravan arrived"; window = AlertTargetWindow.Merchant; break;
                case ChronicleEventType.NewcomerArrived:
                    severity = AlertSeverity.Milestone; title = "Newcomer arrived"; break;
                case ChronicleEventType.AspirationFulfilled:
                    severity = AlertSeverity.Milestone; title = "Dream fulfilled"; break;
                case ChronicleEventType.PetitionRaised:
                {
                    var petitioner = _context.Registry?.GetEntity(evt.ActorAId)?.Agent;
                    if (petitioner == null || petitioner.HasLeft || !petitioner.Life.HasOpenPetition) return false;
                    severity = AlertSeverity.Milestone;
                    title = "Petition";
                    window = AlertTargetWindow.DossierMind;
                    return true; // keep open as long as the petition remains open
                }
                default:
                    return false;
            }

            uint ttl = (uint)(severity == AlertSeverity.Crisis ? 24 * DayClock.TicksPerHour : 12 * DayClock.TicksPerHour);
            return now < evt.SimulationTick || now - evt.SimulationTick <= ttl;
        }
    }
}
