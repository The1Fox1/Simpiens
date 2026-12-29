using Simpiens.Simulation;

namespace Simpiens.Presentation.Dashboard
{
    /// <summary>
    /// The dashboard as data (Epic CLIENT M2.1): everything Unity's <c>FacilityDashboardPresenter</c> showed and decided,
    /// with no UI types, so it is tested without a GPU. The client's Gum views draw it and forward the player's input
    /// to it; the player's actions leave as typed commands through <see cref="DashboardContext.Intervention"/>.
    /// <list type="bullet">
    /// <item><description>The header and an open window show over the map; the three panels show while <see cref="PanelsVisible"/>.</description></item>
    /// <item><description>One window at a time: opening one closes the others (<see cref="IDashboardWindow"/>).</description></item>
    /// <item><description>The selection follows the map's <see cref="WorldSelection"/> both ways, as Unity's did.</description></item>
    /// </list>
    /// </summary>
    public sealed class DashboardModel
    {
        private readonly DashboardContext _context;
        private readonly WorldSelection _selection;
        private EntityId _selectedCrawler;
        private readonly IDashboardWindow[] _windows;

        public DashboardModel(DashboardContext context, WorldSelection selection = null, bool enableMorningCard = false, bool enableObjectives = false)
        {
            _context = context ?? new DashboardContext();
            _selection = selection;
            EnableMorningCard = enableMorningCard;
            Header = new HeaderModel(_context);
            Cashflow = new EconomyLedgerModel(_context);
            Merchant = new MerchantModel(_context, Cashflow);
            Bounties = new BountyBoardModel(_context);
            Guild = new GuildModel(_context, Moods);
            Stations = new StationModel(_context, Moods);
            Buildings = new BuildingModel(_context, Moods);
            Techniques = new TechniqueTreeModel(_context, Moods);
            _windows = new IDashboardWindow[] { Merchant, Bounties, Guild, Stations, Buildings, Techniques };
            Sectors = new SectorPanelModel(_context, Moods);
            Dossier = new DossierModel(_context, Guild, Moods);
            Inspector = new InspectorModel(_context, Moods);
            Alerts = new AlertModel(this, _context);
            ContextMenu = new ContextMenuModel(this, _context);
            Minimap = new MinimapModel(this, _context);
            MorningCard = new MorningCardModel(_context);
            Objectives = new ObjectivesModel(this, _context, enableObjectives);
            Merchant.OnPricesApplied += Objectives.MarkPricesTuned;
            Saves = new SaveSlotModel(_context.SaveGame, _context.HostCommands);
            Sessions = new SessionSwitchModel(_context.Sessions, _context.HostCommands);
            if (_selection != null) _selection.Changed += OnSelectionChanged;
            Sectors.EnsureSelection();
        }

        /// <summary>When true, dawn triggers the Morning Card digest (mutable live from Settings; Epic SHELL, SHL-3, D10).</summary>
        public bool EnableMorningCard { get; set; }

        /// <summary>Live 6-milestone Patron's Objectives guide and Day-1 Welcome card model (Epic SHELL, SHL-3, D8).</summary>
        public ObjectivesModel Objectives { get; }

        /// <summary>Dismissible dawn digest of yesterday's charted highlights (Epic LIFE-2, L6.6, Q10).</summary>
        public MorningCardModel MorningCard { get; }

        public DashboardContext Context => _context;

        /// <summary>Daily P&amp;L cashflow ledger, caravan countdown and wage forecast (Epic UI-6, UI6-3).</summary>
        public EconomyLedgerModel Cashflow { get; }

        /// <summary>The map inspector (Epic UI-Beta B4): the selected crawler's card while the panels are hidden.</summary>
        public InspectorModel Inspector { get; }

        /// <summary>Map-view alert rail (Epic UI-6, UI6-2).</summary>
        public AlertModel Alerts { get; }

        /// <summary>Map right-click quick-action menu (Epic UI-6, UI6-2).</summary>
        public ContextMenuModel ContextMenu { get; }

        /// <summary>Compact bottom-right corner minimap (Epic UI-6, UI6-3).</summary>
        public MinimapModel Minimap { get; }

        /// <summary>Selects and centres the camera on a creature on the map (used by right-click Follow creature).</summary>
        public void SelectCreatureFollow(EntityId creatureId)
        {
            if (creatureId == default || _context.Registry?.GetEntity(creatureId)?.Creature == null) return;
            CloseAllBut(null);
            ContextMenu.Close();
            PanelsVisible = false;
            _selection?.SelectCreature(creatureId, follow: true);
            Refresh();
        }

        /// <summary>Selects and centres the camera on the trade caravan on the map (used by right-click Follow caravan).</summary>
        public void SelectCaravanFollow()
        {
            CloseAllBut(null);
            ContextMenu.Close();
            PanelsVisible = false;
            _selection?.SelectCaravan(follow: true);
            Refresh();
        }

        /// <summary>Closes any open context menu, stops following and pans the camera to <paramref name="world"/> (used by minimap click-to-pan).</summary>
        public void FocusPoint(Vec2 world)
        {
            ContextMenu.Close();
            _selection?.StopFollowing();
            FocusRequested?.Invoke(world);
            Refresh();
        }

        /// <summary>Closes windows/panels and centres the camera on sector <paramref name="sectorId"/>.</summary>
        public void FocusSector(int sectorId)
        {
            var sectors = _context.Sectors;
            if (sectors == null || !sectors.TryGetSector(sectorId, out var sector)) return;
            CloseAllBut(null);
            ContextMenu.Close();
            PanelsVisible = false;
            _selection?.StopFollowing();
            _selection?.SelectSector(sectorId);
            FocusRequested?.Invoke(sector.Bounds.Center);
            Refresh();
        }

        /// <summary>
        /// A click on a crawler's face anywhere (Epic UI-Beta B4, D4): the windows and panels close and the map shows it,
        /// selected, with the camera following, so the inspector shows it.
        /// </summary>
        public void FindOnMap(EntityId crawlerId)
        {
            if (crawlerId == default || _context.Registry?.GetEntity(crawlerId)?.Agent == null) return;
            CloseAllBut(null);
            ContextMenu.Close();
            PanelsVisible = false;
            _selectedCrawler = crawlerId;
            _selection?.SelectCrawler(crawlerId, follow: true);
            Refresh();
        }

        /// <summary>Raised when a click in the floor list asks the camera to look at a point (a building's centre).</summary>
        public event System.Action<Vec2> FocusRequested;

        /// <summary>
        /// A click on a building in the floor list (Epic PLACES plan 4, W.2, D10): closes windows and panels, selects the
        /// building's zone, stops following any crawler, and asks the camera to centre on the building.
        /// </summary>
        public void FindBuildingOnMap(int buildingIndex)
        {
            var map = _context.Sectors?.Map;
            if (map == null || (uint)buildingIndex >= (uint)map.Buildings.Count) return;
            var building = map.Buildings[buildingIndex];
            CloseAllBut(null);
            ContextMenu.Close();
            PanelsVisible = false;
            _selection?.StopFollowing();
            _selection?.SelectSector(building.SectorId);
            FocusRequested?.Invoke(building.Footprint.Center);
            Refresh();
        }

        /// <summary>The inspector's Open dossier: the panels, showing the selected crawler.</summary>
        public void OpenDossier()
        {
            if (SelectedCrawler == default) return;
            PanelsVisible = true;
            Refresh();
        }

        /// <summary>The inspector's Follow: the camera follows the selected crawler, creature, or caravan, or stops.</summary>
        public void ToggleFollow()
        {
            if (_selection == null || _selection.Selected == default) return;
            if (_selection.Following) _selection.StopFollowing();
            else if (_selection.CaravanSelected) _selection.SelectCaravan(follow: true); // L8.3
            else if (_selection.SelectedCreature != default) _selection.SelectCreature(_selection.SelectedCreature, follow: true); // K2.5
            else _selection.SelectCrawler(_selection.SelectedCrawler, follow: true);
            Refresh();
        }

        /// <summary>Each crawler's face over time (Epic UI-Beta B3): the dossier's portrait now, the inspector's and the lists' with B4.</summary>
        public Simpiens.Presentation.Art.People.MoodTracker Moods { get; } = new Simpiens.Presentation.Art.People.MoodTracker();
        public HeaderModel Header { get; }
        public MerchantModel Merchant { get; }
        public BountyBoardModel Bounties { get; }

        /// <summary>The guild's roster window and what the dossier says about recruiting (Epic 10 G4).</summary>
        public GuildModel Guild { get; }

        /// <summary>The station window (Epic 10 Part 2, W1.6a): building, the artisan, its shifts and the order.</summary>
        public StationModel Stations { get; }

        /// <summary>The building window (Epic PLACES plan 4, W.3, D11): owner and staff, hosted stations, beauty and decor.</summary>
        public BuildingModel Buildings { get; }

        /// <summary>A crawler's technique tree (Epic 11, S4.11, D25): its techniques by skill and band, and sponsorship.</summary>
        public TechniqueTreeModel Techniques { get; }
        public SectorPanelModel Sectors { get; }
        public DossierModel Dossier { get; }
        public SaveSlotModel Saves { get; }
        public SessionSwitchModel Sessions { get; }

        /// <summary>The three panels over the map (Tab / L). The game client opens on the map (<see cref="ClientSession"/>).</summary>
        public bool PanelsVisible { get; set; } = true;

        /// <summary>Counts the sessions this model has seen replaced (respawn, switch, load): a view that sees it move shows the new one at once.</summary>
        public int SessionVersion { get; private set; }

        /// <summary>The crawler the dossier shows.</summary>
        public EntityId SelectedCrawler => _selection != null ? _selection.SelectedCrawler : _selectedCrawler;

        // The dossier of the dead (Epic 10 Part 3, K5.8c): the map's selection drops a crawler that leaves the world, but the
        // dossier keeps one that died until something else is selected
        private EntityId _lastCrawler, _shownDead;

        /// <summary>Whom the dossier shows: the selected crawler, or the one selected when it died.</summary>
        public EntityId DossierCrawler => SelectedCrawler != default ? SelectedCrawler : _shownDead;

        /// <summary>The creature the inspector shows (Epic 10 Part 3, K2.5); the dossier is a crawler's alone.</summary>
        public EntityId SelectedCreature => _selection != null ? _selection.SelectedCreature : default;

        /// <summary>True while the trade caravan merchant is selected on the map (Epic LIFE-3, L8.3, A2).</summary>
        public bool CaravanSelected => _selection != null && _selection.CaravanSelected;

        /// <summary>Raised when an alert or action asks the dossier to switch to a specific tab (0 = Crawler, 1 = Mind, 2 = Today).</summary>
        public event System.Action<int> DossierTabRequested;

        public void RequestDossierTab(int tab) => DossierTabRequested?.Invoke(tab);

        /// <summary>Raised when the gate, banner, alert, or context menu asks to open the Descent Packing modal (Epic 12, D3.1).</summary>
        public event System.Action DescentModalRequested;

        /// <summary>Raised when the Pause menu, Ledger header, alert, or Victory modal asks to open the Hall of Legends (Epic 12, D3.1).</summary>
        public event System.Action HallOfLegendsRequested;

        public void RequestDescentModal() => DescentModalRequested?.Invoke();

        public void RequestHallOfLegends() => HallOfLegendsRequested?.Invoke();

        public void TogglePanels()
        {
            PanelsVisible = !PanelsVisible;
            ContextMenu.Close();
            Refresh();
        }

        public void OpenMerchant()
        {
            CloseAllBut(Merchant);
            Merchant.Open();
        }

        public void OpenBounties()
        {
            CloseAllBut(Bounties);
            Bounties.Open();
        }

        public void OpenGuild()
        {
            CloseAllBut(Guild);
            Guild.Open();
        }

        /// <summary>The station window on the station at <paramref name="index"/> (a click on it on the map), or the one shown last.</summary>
        public void OpenStation(int index = -1)
        {
            CloseAllBut(Stations);
            Stations.Open(index);
        }

        /// <summary>The building window on building <paramref name="index"/> (a click on its sign or its Open button), or the one shown last.</summary>
        public void OpenBuilding(int index = -1)
        {
            CloseAllBut(Buildings);
            Buildings.Open(index);
        }

        /// <summary>
        /// <paramref name="crawlerId"/>'s technique tree (Epic 11, S4.11, D25): the dossier's Sponsor for one of the patron's
        /// people, or its techniques line for anyone.
        /// </summary>
        public void OpenTechniques(EntityId crawlerId)
        {
            CloseAllBut(Techniques);
            Techniques.Open(crawlerId);
        }

        public void ToggleStations()
        {
            if (Stations.IsOpen) Stations.Close();
            else OpenStation();
        }

        public void ToggleGuild()
        {
            if (Guild.IsOpen) Guild.Close();
            else OpenGuild();
        }

        public void ToggleMerchant()
        {
            if (Merchant.IsOpen) Merchant.Close();
            else OpenMerchant();
        }

        public void ToggleBounties()
        {
            if (Bounties.IsOpen) Bounties.Close();
            else OpenBounties();
        }

        public void ToggleBuildings()
        {
            if (Buildings.BuildingCount == 0) return;
            if (Buildings.IsOpen) Buildings.Close();
            else OpenBuilding();
        }

        /// <summary>True when any modal dashboard window (Stall, Bounties, Guild, Station, Building, Techniques) is open.</summary>
        public bool AnyWindowOpen
        {
            get
            {
                for (int i = 0; i < _windows.Length; i++)
                    if (_windows[i].IsOpen) return true;
                return false;
            }
        }

        /// <summary>Closes the open window, if any (Esc); false when none was open.</summary>
        public bool CloseWindow()
        {
            bool open = false;
            for (int i = 0; i < _windows.Length; i++) open |= _windows[i].IsOpen;
            CloseAllBut(null);
            return open;
        }

        /// <summary>One window at a time: closes every window but <paramref name="keep"/> (none for null).</summary>
        private void CloseAllBut(IDashboardWindow keep)
        {
            ContextMenu?.Close();
            for (int i = 0; i < _windows.Length; i++) if (!ReferenceEquals(_windows[i], keep)) _windows[i].Close();
        }

        /// <summary>A sector picked in the list: shown here, and selected on the map.</summary>
        public void SelectSector(int sectorId)
        {
            Sectors.SelectedSectorId = sectorId;
            _selection?.SelectSector(sectorId);
            Refresh();
        }

        /// <summary>Sets the chronicle category filter (Epic UI-6, UI6-2).</summary>
        public void SetChronicleFilter(ChronicleFilter filter)
        {
            Sectors.Filter = filter;
            Refresh();
        }

        /// <summary>A resident picked in the list: the dossier shows it, and back on the map the camera follows it.</summary>
        public void SelectCrawler(EntityId crawlerId)
        {
            _selectedCrawler = crawlerId;
            _selection?.SelectCrawler(crawlerId, follow: true);
            Refresh();
        }

        /// <summary>Re-reads what is shown (Unity did this at 10 Hz): the header and open windows always, the panels while visible.</summary>
        public void Refresh()
        {
            Cashflow.Refresh();
            Header.Refresh(Cashflow.HeaderTip);
            Merchant.Refresh();
            Bounties.Refresh();
            Guild.Refresh();
            Stations.Refresh();
            Buildings.Refresh();
            Techniques.Refresh();
            Inspector.Refresh(
                PanelsVisible ? default : SelectedCrawler,
                _selection != null && _selection.Following,
                PanelsVisible ? default : SelectedCreature,
                !PanelsVisible && CaravanSelected);
            if (EnableMorningCard) MorningCard.Refresh();
            Objectives.Refresh();
            Alerts.Refresh();
            if (!PanelsVisible) return;
            Sectors.Refresh(SelectedCrawler);
            Dossier.Refresh(DossierCrawler, _selection != null && _selection.Following);
        }

        /// <summary>A respawn or a load replaced every entity (ids are reissued): drop the selection, close the windows, rebuild from the new map.</summary>
        public void SessionChanged()
        {
            _selectedCrawler = default;
            _lastCrawler = _shownDead = default;
            CloseAllBut(null);
            Header.CrisisPauseReason = string.Empty;
            MorningCard.Reset();
            Alerts.Reset();
            Cashflow.Reset();
            Minimap.Reset();
            ContextMenu.Close();
            Bounties.Reset();
            Stations.Reset();
            Objectives.Reset((_context.Clock?.CurrentTick ?? 0) > 0);
            Sectors.Filter = ChronicleFilter.All;
            Sectors.SelectedSectorId = -1;
            Sectors.EnsureSelection();
            Sectors.Refresh(SelectedCrawler);
            SessionVersion++;
            Refresh();
        }

        /// <summary>A click on the map (or a reset) changed the selection: show the same crawler and room here.</summary>
        private void OnSelectionChanged()
        {
            // Dropped because it died: its dossier stays; anything else selected, or a crawler that walked out, ends that
            var now = _selection.SelectedCrawler;
            bool otherSelected = _selection.SelectedCreature != default || _selection.CaravanSelected;
            _shownDead = now == default && !otherSelected && _lastCrawler != default && Died(_lastCrawler) ? _lastCrawler
                : now == default && !otherSelected ? _shownDead : default;
            _lastCrawler = now;
            int sector = _selection.SelectedSector;
            if (sector > 0 && sector != Sectors.SelectedSectorId && _context.Zones.TryGetZone(sector, out _)) Sectors.SelectedSectorId = sector;
            if (PanelsVisible)
            {
                Sectors.Refresh(SelectedCrawler);
                Dossier.Refresh(DossierCrawler, _selection.Following);
            }
            else Inspector.Refresh(SelectedCrawler, _selection.Following, SelectedCreature, _selection.CaravanSelected);
        }

        private bool Died(EntityId id)
        {
            var departed = _context.Departed?.Departed;
            if (departed == null) return false;
            for (int i = departed.Count - 1; i >= 0; i--) if (departed[i].Id == id) return departed[i].Died;
            return false;
        }
    }
}
