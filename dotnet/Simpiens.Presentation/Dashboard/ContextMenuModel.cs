using System.Collections.Generic;
using Simpiens.Simulation;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Items;
using Simpiens.Simulation.Places;

namespace Simpiens.Presentation.Dashboard
{
    public enum ContextActionKind : byte
    {
        InspectDossier = 0,
        ToggleFollow = 1,
        RecruitCrawler = 2,
        OpenTechniques = 3,
        OpenMerchant = 4,
        OpenStation = 5,
        OpenBuilding = 6,
        PostScoutBounty = 7,
        PostHuntBounty = 8,
        PostGatherBounty = 9,
        OpenSectorInLedger = 10,
        PrepareDescent = 11,
    }

    public readonly struct ContextMenuAction
    {
        public readonly ContextActionKind Kind;
        public readonly string Label;
        public readonly bool Enabled;
        public readonly EntityId Entity;
        public readonly int Index;
        public readonly string Hint;

        public ContextMenuAction(ContextActionKind kind, string label, bool enabled, EntityId entity = default, int index = -1, string hint = "")
        {
            Kind = kind;
            Label = label ?? string.Empty;
            Enabled = enabled;
            Entity = entity;
            Index = index;
            Hint = hint ?? string.Empty;
        }
    }

    /// <summary>
    /// Right-click quick-action menu over map entities, props, buildings and sectors (Epic UI-6, UI6-2).
    /// Reads simulation snapshots; dispatches only through <see cref="DashboardModel"/> and <see cref="IPlayerInterventionService"/>.
    /// </summary>
    public sealed class ContextMenuModel
    {
        public const int MaxActions = 5;

        private readonly DashboardModel _dashboard;
        private readonly DashboardContext _context;
        private readonly List<ContextMenuAction> _actions = new List<ContextMenuAction>(MaxActions);

        internal ContextMenuModel(DashboardModel dashboard, DashboardContext context)
        {
            _dashboard = dashboard;
            _context = context;
        }

        public bool IsOpen { get; private set; }
        public Vec2 ScreenPosition { get; private set; }
        public string Title { get; private set; } = string.Empty;
        public IReadOnlyList<ContextMenuAction> Actions => _actions;

        public void Close()
        {
            IsOpen = false;
            _actions.Clear();
            Title = string.Empty;
        }

        public void OpenAt(Vec2 screen, Vec2 world, EntityId picked, WorldViewFrame frame, bool following = false)
        {
            _actions.Clear();
            ScreenPosition = screen;

            if (picked != default && TryPopulateEntity(picked, frame, following))
            {
                IsOpen = _actions.Count > 0;
                return;
            }

            if (TryPopulateFloor(world))
            {
                IsOpen = _actions.Count > 0;
                return;
            }

            Close();
        }

        private bool TryPopulateEntity(EntityId picked, WorldViewFrame frame, bool following)
        {
            // 1. Stall
            if (frame != null)
            {
                for (int i = 0; i < frame.StallCount; i++)
                {
                    if (frame.Stall(i).StallEntityId == picked)
                    {
                        Title = "Outpost Stall";
                        _actions.Add(new ContextMenuAction(ContextActionKind.OpenMerchant, "Open merchant stall", true));
                        return true;
                    }
                }
            }

            // 2. Station
            if (frame != null && StationPick.TryIndex(picked, frame, out int station))
            {
                var st = frame.Station(station);
                string title = StationTable.Get(st.Kind).Title;
                Title = title;
                _actions.Add(new ContextMenuAction(ContextActionKind.OpenStation, $"Open {title}", true, index: station));
                return true;
            }

            // 3. Building sign
            var map = _context.Sectors?.Map;
            if (map != null && BuildingPick.TryIndex(picked, map, out int building))
            {
                string title = BuildingTable.Get(map.Buildings[building].Kind).Title;
                Title = title;
                _actions.Add(new ContextMenuAction(ContextActionKind.OpenBuilding, $"Inspect {title}", true, index: building));
                return true;
            }

            // 3b. Trade caravan
            if (CaravanPick.IsCaravan(picked))
            {
                var sim = _context.Simulation;
                Title = sim != null ? Simpiens.Simulation.Economy.CaravanPersona.For(sim.Seed).Name : "Trade Caravan";
                bool isFollowing = following && _dashboard.CaravanSelected;
                _actions.Add(new ContextMenuAction(ContextActionKind.ToggleFollow, isFollowing ? "Stop following" : "Follow caravan", true, entity: picked));
                _actions.Add(new ContextMenuAction(ContextActionKind.OpenMerchant, "Open merchant stall", true));
                return true;
            }

            // 3c. Descent gate (Epic 12, D3.1)
            if (map != null && GatePick.TryIndex(picked, map, out _))
            {
                Simpiens.Simulation.World.FloorDefinition next = null;
                string refusal = null;
                bool canDescend = _context.Host != null && _context.Host.CanDescend(out next, out refusal);
                string label = canDescend ? "Prepare descent" : "Descent gate (sealed)";
                string hint = canDescend ? $"Relocate to {next.DisplayName}" : (refusal ?? "Defeat the floor guardian first.");
                Title = "Descent Gate";
                _actions.Add(new ContextMenuAction(ContextActionKind.PrepareDescent, label, canDescend, entity: picked, hint: hint));
                return true;
            }

            // 4. Crawler or creature
            var node = _context.Registry?.GetEntity(picked);
            if (node?.Agent != null)
            {
                var agent = node.Agent;
                Title = _context.LegendName(node.Id, node.Name);
                _actions.Add(new ContextMenuAction(ContextActionKind.InspectDossier, "Inspect dossier", true, entity: picked));
                bool isSelectedFollowing = following && _dashboard.SelectedCrawler == picked;
                _actions.Add(new ContextMenuAction(ContextActionKind.ToggleFollow, isSelectedFollowing ? "Stop following" : "Follow", true, entity: picked));

                var sim = _context.Simulation;
                bool ours = sim != null && (sim.Guild.IsMember(picked) || sim.Workshops.IsArtisan(picked));
                if (!ours)
                {
                    string hint = _dashboard.Guild.RecruitText(picked);
                    _actions.Add(new ContextMenuAction(ContextActionKind.RecruitCrawler, "Recruit to guild", _dashboard.Guild.CanRecruit(picked), entity: picked, hint: hint));
                }
                else
                {
                    _actions.Add(new ContextMenuAction(ContextActionKind.OpenTechniques, "Techniques", true, entity: picked));
                }
                return true;
            }

            if (node?.Creature != null)
            {
                var creature = node.Creature;
                var kind = creature.Definition;
                if (kind == null || !creature.IsAlive) return false;
                Title = creature.IsNamed ? _context.FriendlyName(creature.Id, kind.DisplayName) : kind.DisplayName;
                bool isSelectedFollowing = following && _dashboard.SelectedCreature == picked;
                _actions.Add(new ContextMenuAction(ContextActionKind.ToggleFollow, isSelectedFollowing ? "Stop following" : "Follow creature", true, entity: picked));

                var creatures = _context.Simulation?.Creatures;
                if (creatures != null && creature.LairIndex >= 0 && creature.LairIndex < creatures.Lairs.Count
                    && creatures.IsCharted(creature.LairIndex) && creatures.Lairs[creature.LairIndex].Alive > 0)
                {
                    _actions.Add(new ContextMenuAction(ContextActionKind.PostHuntBounty, "Post hunt bounty", true, entity: picked, index: creature.LairIndex));
                }
                return true;
            }

            return false;
        }

        private bool TryPopulateFloor(Vec2 world)
        {
            var map = _context.Sectors?.Map;
            var sectors = _context.Sectors;
            if (sectors == null) return false;

            // Check inside explored building footprint if not clicking its sign directly
            if (map != null)
            {
                for (int i = 0; i < map.Buildings.Count; i++)
                {
                    var b = map.Buildings[i];
                    if (b.Footprint.Contains(world) && sectors.IsExplored(b.SectorId))
                    {
                        string bTitle = BuildingTable.Get(b.Kind).Title;
                        Title = bTitle;
                        _actions.Add(new ContextMenuAction(ContextActionKind.OpenBuilding, $"Inspect {bTitle}", true, index: i));
                        return true;
                    }
                }
            }

            var sector = sectors.GetSectorAt(world);
            if (sector.Id == 0) return false;

            Title = sector.Name;
            bool explored = sectors.IsExplored(sector.Id);
            if (!explored)
            {
                _actions.Add(new ContextMenuAction(ContextActionKind.PostScoutBounty, $"Scout {sector.Name}", true, index: sector.Id));
                return true;
            }

            _actions.Add(new ContextMenuAction(ContextActionKind.OpenSectorInLedger, "Open sector in Ledger", true, index: sector.Id));

            var zone = _context.Zones.GetZoneById(sector.Id);
            if (!zone.IsFacility)
            {
                var creatures = _context.Simulation?.Creatures;
                if (creatures != null)
                {
                    for (int i = 0; i < creatures.Lairs.Count; i++)
                    {
                        var lair = creatures.Lairs[i];
                        if (lair.Alive > 0 && creatures.IsCharted(i) && sectors.GetSectorAt(lair.Definition.Position).Id == sector.Id)
                        {
                            _actions.Add(new ContextMenuAction(ContextActionKind.PostHuntBounty, "Post hunt bounty", true, index: sector.Id));
                            break;
                        }
                    }
                }
                _actions.Add(new ContextMenuAction(ContextActionKind.PostGatherBounty, "Post gather bounty", true, index: sector.Id));
            }
            return true;
        }

        public bool Execute(int actionIndex)
        {
            if ((uint)actionIndex >= (uint)_actions.Count) return false;
            var action = _actions[actionIndex];
            if (!action.Enabled) return false;

            Close();
            switch (action.Kind)
            {
                case ContextActionKind.InspectDossier:
                    _dashboard.SelectCrawler(action.Entity);
                    _dashboard.OpenDossier();
                    return true;
                case ContextActionKind.ToggleFollow:
                    if (CaravanPick.IsCaravan(action.Entity))
                    {
                        if (_dashboard.CaravanSelected) _dashboard.ToggleFollow();
                        else _dashboard.SelectCaravanFollow();
                    }
                    else if (_context.Registry?.GetEntity(action.Entity)?.Creature != null)
                    {
                        if (_dashboard.SelectedCreature == action.Entity) _dashboard.ToggleFollow();
                        else _dashboard.SelectCreatureFollow(action.Entity);
                    }
                    else
                    {
                        if (_dashboard.SelectedCrawler == action.Entity) _dashboard.ToggleFollow();
                        else _dashboard.SelectCrawler(action.Entity);
                    }
                    return true;
                case ContextActionKind.RecruitCrawler:
                    _dashboard.Guild.Recruit(action.Entity);
                    _dashboard.Refresh();
                    return true;
                case ContextActionKind.OpenTechniques:
                    _dashboard.OpenTechniques(action.Entity);
                    return true;
                case ContextActionKind.OpenMerchant:
                    _dashboard.OpenMerchant();
                    return true;
                case ContextActionKind.OpenStation:
                    _dashboard.OpenStation(action.Index);
                    return true;
                case ContextActionKind.OpenBuilding:
                    _dashboard.OpenBuilding(action.Index);
                    return true;
                case ContextActionKind.PrepareDescent:
                    _dashboard.RequestDescentModal();
                    return true;
                case ContextActionKind.PostScoutBounty:
                    _dashboard.OpenBounties();
                    _dashboard.Bounties.SetType(BountyType.ScoutSector);
                    _dashboard.Bounties.SelectSector(action.Index);
                    _dashboard.Refresh();
                    return true;
                case ContextActionKind.PostHuntBounty:
                    _dashboard.OpenBounties();
                    _dashboard.Bounties.SetType(BountyType.Hunt);
                    if (action.Entity != default)
                    {
                        if (!_dashboard.Bounties.SelectHuntQuarry(action.Entity))
                            _dashboard.Bounties.SelectHuntLair(action.Index);
                    }
                    else
                    {
                        _dashboard.Bounties.SelectHuntForSector(action.Index);
                    }
                    _dashboard.Refresh();
                    return true;
                case ContextActionKind.PostGatherBounty:
                    _dashboard.OpenBounties();
                    _dashboard.Bounties.SetType(BountyType.GatherResource);
                    _dashboard.Bounties.SelectSector(action.Index);
                    _dashboard.Refresh();
                    return true;
                case ContextActionKind.OpenSectorInLedger:
                    _dashboard.PanelsVisible = true;
                    _dashboard.SelectSector(action.Index);
                    return true;
                default:
                    return false;
            }
        }
    }
}
