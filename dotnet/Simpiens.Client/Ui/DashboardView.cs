using Simpiens.Presentation.Dashboard;

namespace Simpiens.Client.Ui
{
    /// <summary>
    /// The dashboard in Gum (Epic CLIENT M2): the views over <see cref="DashboardModel"/>. They draw what the model says
    /// and forward the player's clicks to it; nothing here decides anything. Refreshed at 10 Hz, as Unity's presenter
    /// was (tests refresh every frame).
    /// </summary>
    public sealed class DashboardView
    {
        private readonly float _refreshSeconds;
        private float _sinceRefresh;
        private bool _merchantWasOpen, _bountiesWereOpen;
        private int _sessionVersion;

        /// <param name="motion">The interface moves (<see cref="ClientOptions.UiMotion"/>): windows arrive, the gold rolls.</param>
        /// <param name="playtest">The dossier's playtest tools (<see cref="ClientOptions.PlaytestTools"/>).</param>
        public DashboardView(UiLayer ui, DashboardModel model, float refreshSeconds, IconAtlas icons, PortraitAtlas portraits = null, bool motion = false, bool playtest = false)
        {
            Model = model;
            _refreshSeconds = refreshSeconds;
            Header = new HeaderBar(icons) { Motion = motion };
            Panels = new DashboardPanels(model, icons, portraits, playtest);
            ui.Root.Children.Add(Panels.Root); // under the windows and the header
            // A tracker per party (Epic 10 Part 2, W5.3b), the second under the first; Objectives stacks below them with zero overlap (Epic SHELL, D8)
            var trackers = ExpeditionTracker.Column();
            for (byte slot = 1; slot <= Simpiens.Simulation.Guild.GuildService.PartySlots; slot++)
            {
                var tracker = new ExpeditionTracker(slot, Simpiens.Intervention.DispatchExpeditionCommand.MaxMembers);
                trackers.Children.Add(tracker.Root);
                _trackers.Add(tracker);
            }
            Objectives = new ObjectivesView(model, Refresh);
            trackers.Children.Add(Objectives.Root);
            ui.Root.Children.Add(trackers);
            Inspector = new InspectorCard(model, portraits); // Epic UI-Beta B4: on the map, under the windows
            Inspector.OpenDossierButton.Click += (_, _) => PlaySound?.Invoke(Simpiens.Presentation.Audio.SoundId.UiClick);
            Inspector.FollowButton.Click += (_, _) => PlaySound?.Invoke(Simpiens.Presentation.Audio.SoundId.UiClick);
            ui.Root.Children.Add(Inspector.Root);
            Alerts = new AlertRail(model, Refresh);
            ui.Root.Children.Add(Alerts.Root);
            Minimap = new MinimapView(ui, model, Refresh);
            ui.Root.Children.Add(Minimap.Root);
            Panels.FindOnMap = FindOnMap;
            Panels.FindBuildingOnMap = b => { Model.FindBuildingOnMap(b); Refresh(); };
            Panels.OpenBuilding = b => { Model.OpenBuilding(b); Refresh(); PlaySound?.Invoke(Simpiens.Presentation.Audio.SoundId.DoorWood); };
            Panels.OpenTechniques = OpenTechniques;
            Model.DossierTabRequested += tab => Panels.ShowTab(tab);
            Merchant = new MerchantWindow(model.Merchant, icons);
            Merchant.Window.CloseButton.Click += (_, _) => { Model.Merchant.Close(); Refresh(); PlaySound?.Invoke(Simpiens.Presentation.Audio.SoundId.UiWindowClose); };
            Merchant.PriceSliderAdjusted = () => PlaySound?.Invoke(Simpiens.Presentation.Audio.SoundId.UiSliderTick);
            Merchant.LoanActionTriggered = () => PlaySound?.Invoke(Simpiens.Presentation.Audio.SoundId.UiCoin);
            Merchant.ApplyButton.Click += (_, _) => { if (Model.Merchant.Feedback.Tone != FeedbackTone.Error) PlaySound?.Invoke(Simpiens.Presentation.Audio.SoundId.UiCoin); };
            ui.Root.Children.Add(Merchant.Window.Veil);
            Bounties = new BountyBoardWindow(model.Bounties, icons);
            Bounties.Window.CloseButton.Click += (_, _) => { Model.Bounties.Close(); Refresh(); PlaySound?.Invoke(Simpiens.Presentation.Audio.SoundId.UiWindowClose); };
            Bounties.PostButton.Click += (_, _) => { if (Model.Bounties.Feedback.Tone == FeedbackTone.Ok) PlaySound?.Invoke(Simpiens.Presentation.Audio.SoundId.UiParchment); };
            ui.Root.Children.Add(Bounties.Window.Veil);
            Guild = new GuildWindow(model.Guild, icons, model.Context.Simulation?.Economy?.Guild.MaxMembers ?? Simpiens.Simulation.Economy.GuildTuning.Default.MaxMembers, portraits);
            Guild.FindOnMap = FindOnMap;
            Guild.Window.CloseButton.Click += (_, _) => { Model.Guild.Close(); Refresh(); PlaySound?.Invoke(Simpiens.Presentation.Audio.SoundId.UiWindowClose); };
            Guild.ApplyButton.Click += (_, _) => { if (Model.Guild.Feedback.Tone == FeedbackTone.Ok) PlaySound?.Invoke(Simpiens.Presentation.Audio.SoundId.UiCoin); };
            Guild.DispatchButton.Click += (_, _) => { if (Model.Guild.Expedition.Feedback.Tone == FeedbackTone.Ok) PlaySound?.Invoke(Simpiens.Presentation.Audio.SoundId.UiParchment); };
            Guild.MembersTab.Click += (_, _) => PlaySound?.Invoke(Simpiens.Presentation.Audio.SoundId.UiClick);
            Guild.ExpeditionsTab.Click += (_, _) => PlaySound?.Invoke(Simpiens.Presentation.Audio.SoundId.UiClick);
            ui.Root.Children.Add(Guild.Window.Veil);
            Stations = new StationWindow(model.Stations, icons, MostStations(model), MostRecipes(), portraits);
            Stations.FindOnMap = FindOnMap;
            Stations.PlaySound = id => PlaySound?.Invoke(id);
            Stations.Window.CloseButton.Click += (_, _) => { Model.Stations.Close(); Refresh(); PlaySound?.Invoke(Simpiens.Presentation.Audio.SoundId.UiWindowClose); };
            ui.Root.Children.Add(Stations.Window.Veil);
            Buildings = new BuildingWindow(model.Buildings, MostBuildings(model), MostDecorSlots(model), portraits);
            Buildings.FindOnMap = FindOnMap;
            Buildings.OpenStation = s => { Model.OpenStation(s); Refresh(); PlaySound?.Invoke(Simpiens.Presentation.Audio.SoundId.UiWindowOpen); };
            Buildings.Window.CloseButton.Click += (_, _) => { Model.Buildings.Close(); Refresh(); PlaySound?.Invoke(Simpiens.Presentation.Audio.SoundId.UiWindowClose); };
            Buildings.DecorChanged = placed => PlaySound?.Invoke(placed ? Simpiens.Presentation.Audio.SoundId.UiCoin : Simpiens.Presentation.Audio.SoundId.UiClick);
            ui.Root.Children.Add(Buildings.Window.Veil);
            Techniques = new TechniqueTreeWindow(model.Techniques, portraits);
            Techniques.PlaySound = id => PlaySound?.Invoke(id);
            Techniques.Window.CloseButton.Click += (_, _) => { Model.Techniques.Close(); Refresh(); PlaySound?.Invoke(Simpiens.Presentation.Audio.SoundId.UiWindowClose); };
            ui.Root.Children.Add(Techniques.Window.Veil);
            Alerts.Activated = () => PlaySound?.Invoke(Simpiens.Presentation.Audio.SoundId.UiAlert);
            Alerts.Dismissed = () => PlaySound?.Invoke(Simpiens.Presentation.Audio.SoundId.UiClick);
            Header.MerchantButton.Click += (_, _) => { Model.ToggleMerchant(); Refresh(); PlayToggleSound(Model.Merchant.IsOpen); };
            Header.BountiesButton.Click += (_, _) => { Model.ToggleBounties(); Refresh(); PlayToggleSound(Model.Bounties.IsOpen); };
            Header.GuildButton.Click += (_, _) => { Model.ToggleGuild(); Refresh(); PlayToggleSound(Model.Guild.IsOpen); };
            Header.WorkshopButton.Click += (_, _) => { Model.ToggleStations(); Refresh(); PlayToggleSound(Model.Stations.IsOpen); };
            Header.BuildingsButton.Click += (_, _) => { bool wasOpen = Model.Buildings.IsOpen; Model.ToggleBuildings(); Refresh(); if (Model.Buildings.IsOpen != wasOpen) PlaySound?.Invoke(Model.Buildings.IsOpen ? Simpiens.Presentation.Audio.SoundId.DoorWood : Simpiens.Presentation.Audio.SoundId.UiWindowClose); };
            Header.TabButton.Click += (_, _) => { TogglePanels(); PlaySound?.Invoke(Simpiens.Presentation.Audio.SoundId.UiClick); };
            Header.MenuButton.Click += (_, _) => { MenuRequested?.Invoke(); PlaySound?.Invoke(Simpiens.Presentation.Audio.SoundId.UiClick); };
            Header.PauseButton.Click += (_, _) => { Model.Header.TogglePause(); PlaySound?.Invoke(Simpiens.Presentation.Audio.SoundId.UiPause); };
            for (int i = 0; i < Header.SpeedButtons.Count; i++)
            {
                int step = i;
                Header.SpeedButtons[i].Click += (_, _) => { Model.Header.SetSpeedStep(step); Refresh(); PlaySound?.Invoke(Simpiens.Presentation.Audio.SoundId.UiPause); };
            }
            ui.Root.Children.Add(Header.Root);
            ui.Root.Children.Add(Header.Status);
            ui.Root.Children.Add(Header.CrisisBanner);
            ui.Root.Children.Add(Header.DescentBanner.Visual);
            Header.DescentRequested += () => { Model.RequestDescentModal(); PlaySound?.Invoke(Simpiens.Presentation.Audio.SoundId.UiWindowOpen); };
            Merchant.Window.Motion = motion;
            Bounties.Window.Motion = motion;
            Guild.Window.Motion = motion;
            Stations.Window.Motion = motion;
            Buildings.Window.Motion = motion;
            Techniques.Window.Motion = motion;
            Sessions = new SessionSwitchBar(model.Sessions);
            ui.Root.Children.Add(Sessions.Root);
            ContextMenu = new MapContextMenu(model, Refresh);
            ContextMenu.ActionTriggered = () => PlaySound?.Invoke(Simpiens.Presentation.Audio.SoundId.UiClick);
            ui.Root.Children.Add(ContextMenu.Root);
            Refresh();
        }

        public DashboardModel Model { get; }
        public HeaderBar Header { get; }
        public DashboardPanels Panels { get; }
        public MerchantWindow Merchant { get; }
        public BountyBoardWindow Bounties { get; }
        public GuildWindow Guild { get; }

        /// <summary>The station window (Epic 10 Part 2, W1.6a).</summary>
        public StationWindow Stations { get; }

        /// <summary>The building window (Epic PLACES plan 4, W.3, D11).</summary>
        public BuildingWindow Buildings { get; }

        /// <summary>The most stations any floor holds: the window's rows, built once (Epic 12, D3.1).</summary>
        private static int MostStations(DashboardModel model)
        {
            int most = model.Context.Simulation?.Workshops?.Count ?? 0;
            var floors = Simpiens.Simulation.World.FloorCatalog.All;
            for (int i = 0; i < floors.Count; i++)
                most = System.Math.Max(most, floors[i].Map.Stations.Count);
            return most;
        }

        /// <summary>The most buildings any floor holds: the window's rows, built once (Epic 12, D3.1).</summary>
        private static int MostBuildings(DashboardModel model)
        {
            int most = model.Context.Sectors?.Map?.Buildings.Count ?? 0;
            var floors = Simpiens.Simulation.World.FloorCatalog.All;
            for (int i = 0; i < floors.Count; i++)
                most = System.Math.Max(most, floors[i].Map.Buildings.Count);
            return most;
        }

        /// <summary>The most decor slots any building on any floor holds: the window's rows, built once.</summary>
        private static int MostDecorSlots(DashboardModel model)
        {
            int most = MaxDecorSlotsOn(model.Context.Sectors?.Map);
            var floors = Simpiens.Simulation.World.FloorCatalog.All;
            for (int i = 0; i < floors.Count; i++)
                most = System.Math.Max(most, MaxDecorSlotsOn(floors[i].Map));
            return System.Math.Max(1, most);
        }

        private static int MaxDecorSlotsOn(Simpiens.Simulation.World.MapDefinition map)
        {
            if (map == null || map.DecorSlots.Count == 0) return 0;
            var counts = new int[map.Buildings.Count];
            int most = 0;
            for (int i = 0; i < map.DecorSlots.Count; i++)
            {
                int b = map.DecorSlots[i].Building;
                if ((uint)b < (uint)counts.Length && ++counts[b] > most) most = counts[b];
            }
            return most;
        }

        /// <summary>A crawler's technique tree (Epic 11, S4.11, D25).</summary>
        public TechniqueTreeWindow Techniques { get; }

        /// <summary>The most recipes any station has: the window's rows, built once.</summary>
        private static int MostRecipes()
        {
            int most = 0;
            foreach (Simpiens.Simulation.Items.StationKind kind in System.Enum.GetValues(typeof(Simpiens.Simulation.Items.StationKind)))
                most = System.Math.Max(most, Simpiens.Simulation.Items.RecipeBook.At(kind).Count);
            return most;
        }

        private readonly System.Collections.Generic.List<ExpeditionTracker> _trackers = new System.Collections.Generic.List<ExpeditionTracker>(2);

        /// <summary>The expedition trackers on the map view, one per party, each shown while its party is out (Epic 10 G5; W5.3b).</summary>
        public System.Collections.Generic.IReadOnlyList<ExpeditionTracker> Trackers => _trackers;

        /// <summary>Party 1's tracker.</summary>
        public ExpeditionTracker Tracker => _trackers[0];

        /// <summary>The map inspector (Epic UI-Beta B4): the selected crawler's card on the map.</summary>
        public InspectorCard Inspector { get; }
        /// <summary>The top-left map alert rail (Epic UI-6, UI6-2).</summary>
        public AlertRail Alerts { get; }
        /// <summary>Collapsible top-right Patron's Objectives guide (Epic SHELL, SHL-3, D8).</summary>
        public ObjectivesView Objectives { get; }
        /// <summary>The compact bottom-right corner minimap (Epic UI-6, UI6-3).</summary>
        public MinimapView Minimap { get; }
        /// <summary>Optional live frame + camera view provider for <see cref="Minimap"/>.</summary>
        public System.Func<(Simpiens.Presentation.WorldViewFrame Frame, Simpiens.Presentation.View View)> MinimapSource { get; set; }

        /// <summary>Optional tactile UI sound sink (Epic AUDIO, AUD-3).</summary>
        public System.Action<Simpiens.Presentation.Audio.SoundId> PlaySound { get; set; }

        /// <summary>Raised when the header's Menu button is clicked (opens <see cref="PauseMenuScreen"/>; Epic SHELL, SHL-2).</summary>
        public event System.Action MenuRequested;

        private void PlayToggleSound(bool nowOpen) => PlaySound?.Invoke(nowOpen ? Simpiens.Presentation.Audio.SoundId.UiWindowOpen : Simpiens.Presentation.Audio.SoundId.UiWindowClose);
        /// <summary>The right-click quick-action popup on the map (Epic UI-6, UI6-2).</summary>
        public MapContextMenu ContextMenu { get; }
        public SessionSwitchBar Sessions { get; }

        /// <summary>True unless a hard cutscene hid it.</summary>
        public bool Shown { get; private set; } = true;

        /// <summary>Hides the whole dashboard (a hard cutscene or Title Screen covers the game).</summary>
        public void Hide()
        {
            Shown = false;
            Header.Root.Visible = false;
            Header.Status.Visible = false;
            Header.CrisisBanner.Visible = false;
            Header.DescentBanner.Visual.Visible = false;
            Objectives.Root.Visible = false;
            Panels.IsShown = false;
            Merchant.Window.IsShown = false;
            Bounties.Window.IsShown = false;
            Guild.Window.IsShown = false;
            Stations.Window.IsShown = false;
            Buildings.Window.IsShown = false;
            Techniques.Window.IsShown = false;
            for (int i = 0; i < _trackers.Count; i++) _trackers[i].Root.Visible = false;
            Inspector.Root.Visible = false;
            Alerts.Root.Visible = false;
            Minimap.Root.Visible = false;
            ContextMenu.Root.Visible = false;
            Sessions.Root.Visible = false;
        }

        /// <summary>Shows it again as the model has it.</summary>
        public void Show()
        {
            Shown = true;
            Header.Root.Visible = true;
            Refresh();
        }

        /// <summary>A click on a face (Epic UI-Beta B4, D4): the map, with that crawler selected and followed, and its card.</summary>
        public void FindOnMap(EntityId crawler)
        {
            Model.FindOnMap(crawler);
            Refresh();
        }

        /// <summary>Sponsor, or the dossier's techniques line (Epic 11, S4.11, D25): that crawler's technique tree.</summary>
        public void OpenTechniques(EntityId crawler)
        {
            Model.OpenTechniques(crawler);
            Refresh();
        }

        public void TogglePanels()
        {
            Model.TogglePanels();
            Refresh();
        }

        /// <summary>Esc: closes the context menu or open window; false when there was none.</summary>
        public bool CloseWindow()
        {
            if (Model.ContextMenu.IsOpen) { Model.ContextMenu.Close(); Refresh(); PlaySound?.Invoke(Simpiens.Presentation.Audio.SoundId.UiClick); return true; }
            if (!Model.CloseWindow()) return false;
            Refresh();
            PlaySound?.Invoke(Simpiens.Presentation.Audio.SoundId.UiWindowClose);
            return true;
        }

        public void Update(float realSeconds)
        {
            Model.Saves.Poll();
            if (realSeconds > 0f)
            {
                // Motion runs every frame on real time; the binds below stay at the refresh's rate
                Header.Animate(realSeconds);
                Merchant.Window.Animate(realSeconds);
                Bounties.Window.Animate(realSeconds);
                Guild.Window.Animate(realSeconds);
                Stations.Window.Animate(realSeconds);
                Buildings.Window.Animate(realSeconds);
                Techniques.Window.Animate(realSeconds);
            }
            if (realSeconds > 0f) _sinceRefresh += realSeconds;
            bool newSession = Model.SessionVersion != _sessionVersion; // a switch or a load shows at once, not at the next refresh
            if (!newSession && _refreshSeconds > 0f && _sinceRefresh < _refreshSeconds) return;
            _sinceRefresh = 0f;
            Refresh();
        }

        public void Refresh()
        {
            _sessionVersion = Model.SessionVersion;
            Model.Refresh();
            Header.Bind(Model);
            Panels.Bind();
            if (Model.Merchant.IsOpen && !_merchantWasOpen) Merchant.LoadPrices(); // opening loads the stall's prices into the sliders
            _merchantWasOpen = Model.Merchant.IsOpen;
            Merchant.Bind();
            if (Model.Bounties.IsOpen && !_bountiesWereOpen) Bounties.LoadForm();
            _bountiesWereOpen = Model.Bounties.IsOpen;
            Bounties.Bind();
            Guild.Bind();
            Stations.Bind();
            Buildings.Bind();
            Techniques.Bind();
            for (int i = 0; i < _trackers.Count; i++) _trackers[i].Bind(Model.Guild.Expedition.Trackers[i], mapView: !Model.PanelsVisible);
            Inspector.Bind();
            Alerts.Bind();
            Objectives.Bind();
            var (miniFrame, miniView) = MinimapSource != null ? MinimapSource() : default;
            Minimap.Bind(miniFrame, miniView);
            ContextMenu.Bind();
            Sessions?.Bind();
        }
    }
}
