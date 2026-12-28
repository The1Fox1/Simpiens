using System;
using System.Collections.Generic;
using Simpiens.Core.Session;
using Simpiens.Simulation;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.World;

namespace Simpiens.Presentation.Dashboard
{
    public enum ObjectiveAction : byte
    {
        None = 0,
        OpenMerchant = 1,
        OpenBounties = 2,
        OpenStations = 3,
        OpenGuild = 4,
    }

    public readonly struct ObjectiveMilestone
    {
        public readonly string Title;
        public readonly string Hint;
        public readonly bool Completed;
        public readonly ObjectiveAction Action;

        public ObjectiveMilestone(string title, string hint, bool completed, ObjectiveAction action)
        {
            Title = title;
            Hint = hint;
            Completed = completed;
            Action = action;
        }
    }

    /// <summary>
    /// Live 6-milestone Patron's Objectives guide and Day-1 Welcome card state (Epic SHELL, SHL-3, D8).
    /// Derived purely from live simulation state — zero Core edits, zero save format changes.
    /// </summary>
    public sealed class ObjectivesModel
    {
        public const int MilestoneCount = 6;

        private readonly DashboardModel _dashboard;
        private readonly DashboardContext _context;
        private readonly ObjectiveMilestone[] _milestones = new ObjectiveMilestone[MilestoneCount];
        private bool _pricesTuned;
        private bool _welcomeDismissed;

        internal ObjectivesModel(DashboardModel dashboard, DashboardContext context, bool enabled = false)
        {
            _dashboard = dashboard;
            _context = context;
            Enabled = enabled;
            Refresh();
        }

        public bool Enabled { get; set; }
        public bool Collapsed { get; private set; }
        public bool Dismissed { get; private set; }
        public int CompletedCount { get; private set; }
        public int NextIncompleteIndex { get; private set; } = -1;
        public IReadOnlyList<ObjectiveMilestone> Milestones => _milestones;

        public bool ShowCard => Enabled && !Dismissed && !_dashboard.PanelsVisible && !_dashboard.AnyWindowOpen;

        public bool ShowWelcome
        {
            get
            {
                if (!Enabled || _welcomeDismissed) return false;
                var session = _context.Sessions?.Current;
                if (session != null && session.Id != OutpostSession.SessionId) return false;
                long tick = _context.Clock?.CurrentTick ?? 0;
                return tick < DayClock.Hours(4);
            }
        }

        public void MarkPricesTuned()
        {
            _pricesTuned = true;
            Refresh();
        }

        public void ToggleCollapsed() => Collapsed = !Collapsed;

        public void DismissCard() => Dismissed = true;

        public void RestoreCard()
        {
            Enabled = true;
            Dismissed = false;
            Collapsed = false;
            Refresh();
        }

        public void DismissWelcome() => _welcomeDismissed = true;

        public void HideGuide()
        {
            Enabled = false;
            Dismissed = true;
            _welcomeDismissed = true;
        }

        public void Reset(bool isLoadedMidRun)
        {
            _pricesTuned = false;
            _welcomeDismissed = isLoadedMidRun;
            Dismissed = false;
            Collapsed = false;
            Refresh();
        }

        public void Activate(int index)
        {
            if ((uint)index >= (uint)_milestones.Length) return;
            switch (_milestones[index].Action)
            {
                case ObjectiveAction.OpenMerchant: _dashboard.OpenMerchant(); break;
                case ObjectiveAction.OpenBounties: _dashboard.OpenBounties(); break;
                case ObjectiveAction.OpenStations: _dashboard.OpenStation(); break;
                case ObjectiveAction.OpenGuild: _dashboard.OpenGuild(); break;
            }
        }

        public void Refresh()
        {
            bool watchTrade = false;
            var flows = _context.Simulation?.EconomyLedger?.Flows;
            if (flows != null)
                watchTrade = flows.Value.Purchases + flows.Value.Sales > 0;

            bool chartFrontier = false;
            var sectors = _context.Sectors;
            if (sectors != null)
            {
                var all = sectors.All;
                for (int i = 0; i < all.Count; i++)
                {
                    if (!all[i].StartsExplored && sectors.IsExplored(all[i].Id))
                    {
                        chartFrontier = true;
                        break;
                    }
                }
            }

            bool tunedPrices = _pricesTuned || HasCustomPrice();

            bool builtWorkshop = false;
            var workshops = _context.Simulation?.Workshops;
            if (workshops != null)
            {
                for (int i = 0; i < workshops.Count; i++)
                {
                    var st = workshops[i];
                    if (st.Built && (st.Kind == Simpiens.Simulation.Items.StationKind.Forge || st.Kind == Simpiens.Simulation.Items.StationKind.Still))
                    {
                        builtWorkshop = true;
                        break;
                    }
                }
            }

            bool formedGuild = (_context.Simulation?.Guild?.Members.Count ?? 0) > 0;

            bool clearedLair = false;
            var sim = _context.Simulation;
            if (sim != null)
            {
                if ((sim.WorldFlags & WorldFlags.GateBreached) != 0)
                {
                    clearedLair = true;
                }
                else if (sim.Creatures != null)
                {
                    var lairs = sim.Creatures.Lairs;
                    for (int i = 0; i < lairs.Count; i++)
                    {
                        if (lairs[i].Pack > 0 && lairs[i].Alive == 0)
                        {
                            clearedLair = true;
                            break;
                        }
                    }
                }
            }

            _milestones[0] = new ObjectiveMilestone("Watch a Trade", "Observe crawlers buying or selling at the Stall.", watchTrade, ObjectiveAction.OpenMerchant);
            _milestones[1] = new ObjectiveMilestone("Chart the Frontier", "Post a scout bounty to reveal an uncharted zone.", chartFrontier, ObjectiveAction.OpenBounties);
            _milestones[2] = new ObjectiveMilestone("Tune Stall Prices", "Adjust rates in the Stall window and press Set prices.", tunedPrices, ObjectiveAction.OpenMerchant);
            _milestones[3] = new ObjectiveMilestone("Build a Workshop", "Open Workshops and construct a Forge or Still.", builtWorkshop, ObjectiveAction.OpenStations);
            _milestones[4] = new ObjectiveMilestone("Form Your Guild", "Select a crawler and recruit them into your Guild.", formedGuild, ObjectiveAction.OpenGuild);
            _milestones[5] = new ObjectiveMilestone("Clear a Lair & Gate", "Outfit a guild party to clear a lair and break the Gatekeeper.", clearedLair, ObjectiveAction.OpenGuild);

            int done = 0;
            int next = -1;
            for (int i = 0; i < _milestones.Length; i++)
            {
                if (_milestones[i].Completed) done++;
                else if (next < 0) next = i;
            }
            CompletedCount = done;
            NextIncompleteIndex = next;
        }

        private bool HasCustomPrice()
        {
            if (!_context.TryGetStall(out var stall)) return false;
            var economy = _context.Simulation?.Economy ?? EconomyTuning.Default;
            for (int i = 0; i < TradeStallData.GoodsCapacity; i++)
            {
                var good = stall.GoodAt(i);
                if (good.Item == ItemType.None || good.Role == StallRole.None) continue;
                int opening = economy.Terms(good.Item).StallPrice;
                if (opening > 0 && good.Price != opening) return true;
            }
            return false;
        }
    }
}
