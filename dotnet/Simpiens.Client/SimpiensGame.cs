using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Simpiens.Client.Audio;
using Simpiens.Client.Ui;
using Simpiens.Presentation;

namespace Simpiens.Client
{
    /// <summary>
    /// The game client (Epic CLIENT): the XNA shell around what it plays (review A4). It owns the window, the device,
    /// the content, the UI layer and a stack of screens; the <see cref="ClientSession"/> holds the simulation and the
    /// player's state, and the <see cref="WorldView"/> draws the world. It reads the simulation's state and never writes
    /// it; the player's actions reach the simulation as typed commands (ROADMAP §1A.1).
    /// </summary>
    public sealed class SimpiensGame : Game
    {
        private readonly GraphicsDeviceManager _graphics;
        private float _lastViewSeconds;
        // A window size or full screen asked for, applied at the start of the next update; kept in the settings when the menu asked
        private Point? _requestedWindowSize;
        private bool _requestedFullScreen, _keepRequest;
        private Point _windowedSize;
        private bool _audioSettingsDirty;
        private float _audioSaveDelay;
        private bool _shellSettingsDirty;
        private float _shellSaveDelay;
        // Deferred shell transitions (never applied inside a Gum click handler; Epic SHELL, SHL-2)
        private ClientOptions _pendingNewGame;
        private string _pendingLoadFile;
        private bool _pendingReturnToTitle;
        private bool _pendingExit;
        private bool _refreshSaveLoadWhenIdle;

        public SimpiensGame(ClientOptions options = null)
        {
            _graphics = new GraphicsDeviceManager(this);
            IsFixedTimeStep = false;
            IsMouseVisible = true;
            Ui = new UiLayer(this);
            Compose(options ?? new ClientOptions());
        }

        /// <summary>A client session and its views, for <paramref name="options"/>: the simulation, the world view, the play screen.</summary>
        private bool Compose(ClientOptions options)
        {
            _requestedWindowSize = null;
            _pendingNewGame = null;
            _pendingLoadFile = null;
            _pendingReturnToTitle = false;
            _pendingExit = false;
            _refreshSaveLoadWhenIdle = false;
            ExitRequested = false;
            _graphics.PreferredBackBufferWidth = options.Width;
            _graphics.PreferredBackBufferHeight = options.Height;
            _graphics.SynchronizeWithVerticalRetrace = options.VSync;
            _graphics.IsFullScreen = false;
            _windowedSize = new Point(options.Width, options.Height);
            _lastViewSeconds = 0f;
            _requestedFullScreen = options.FullScreen; // a window first, then the whole screen at the first update, once the device knows the screen
            _keepRequest = false;

            var oldBackend = Audio?.Backend;
            bool sameInjected = options.AudioBackend != null && ReferenceEquals(options.AudioBackend, oldBackend);
            bool hadInjected = Options?.AudioBackend != null;
            bool needNewAudio = !sameInjected && (Audio == null || Options?.Audio != options.Audio || hadInjected || options.AudioBackend != null);
            Options = options;
            bool audioCreated = false;
            if (needNewAudio)
            {
                Audio?.Dispose();
                Audio = new ClientAudio(Options, Options.AudioBackend);
                audioCreated = true;
            }
            else
            {
                Audio.ResetSession(Options.AudioSettings);
            }

            Session = new ClientSession(Options);
            if (Input is IRawKeySource rawKeys)
            {
                rawKeys.Bindings.ResetToDefaults();
                if (Options.KeyBindingOverrides != null && Options.KeyBindingOverrides.Count > 0)
                    rawKeys.Bindings.ApplyOverrides(Options.KeyBindingOverrides);
            }
            World = new WorldView(Session);
            Session.Frames.Captured += OnSessionFrameCaptured;
            Play = new PlayScreen(this);
            Title = new TitleScreen(this);
            PauseMenu = new PauseMenuScreen(this);
            Screens.Push(Play);
            if (Options.StartAtTitle) Screens.Push(Title);
            return audioCreated;
        }

        /// <summary>
        /// Starts a new client session in this window, on this device: a new simulation, world view and play screen, as a
        /// new game would, without opening a new window (a "new game" menu later; the tests reuse a few windows for all
        /// their games, epic-client F15). Whatever was playing ends, cutscenes included, and the UI starts afresh.
        /// </summary>
        public void Restart(ClientOptions options)
        {
            FlushAudioSettingsSave();
            while (Screens.Top is CutsceneScreen cutscene) EndCutscene(cutscene);
            Screens.Clear();
            if (Session != null) Session.Frames.Captured -= OnSessionFrameCaptured;
            World.Dispose();
            Session.Dispose();
            Timings.Clear(); // a new game's frames
            bool audioCreated = Compose(options ?? new ClientOptions());
            if (Graphics == null) return; // the content isn't loaded yet: LoadContent does the rest
            if (audioCreated) Audio?.Load();
            _graphics.ApplyChanges();
            World.LoadContent(Graphics);
            InitializeUi();
        }

        private void OnSessionFrameCaptured(WorldViewFrames frames)
        {
            if (Audio == null || Session == null || World == null) return;
            if (Screens.Top is TitleScreen) return; // suppress world one-shot SFX on Title diorama
            bool effectivePaused = Session.Paused || !Screens.WorldAdvances;
            Audio.ObserveTick(frames, Session.Simulation.Sectors?.Map, World.View, Session.Speed, effectivePaused);
        }

        public ClientOptions Options { get; private set; }

        /// <summary>What the client plays: the simulation, the frames, the selection, the dashboard model and the save slot.</summary>
        public ClientSession Session { get; private set; }

        /// <summary>Procedural audio coordinator and mixer (Epic AUDIO, AUD-1).</summary>
        public ClientAudio Audio { get; private set; }

        /// <summary>Updates active audio mix settings and persists them (immediately or debounced for slider drags) when the host provides a settings file.</summary>
        public void SetAudioSettings(in Simpiens.Presentation.Audio.AudioSettings settings, bool persist = true, bool debounce = false)
        {
            var clamped = settings.Clamp();
            Options.AudioSettings = clamped;
            Audio?.SetSettings(clamped);
            if (!persist || string.IsNullOrEmpty(Options.SettingsFile)) return;
            if (debounce)
            {
                _audioSettingsDirty = true;
                _audioSaveDelay = 0.35f;
                return;
            }
            _audioSettingsDirty = false;
            _audioSaveDelay = 0f;
            SaveAudioSettingsNow(clamped);
        }

        /// <summary>Flushes any pending debounced audio/shell settings writes to disk immediately.</summary>
        public void FlushAudioSettingsSave()
        {
            if (_audioSettingsDirty)
            {
                _audioSettingsDirty = false;
                _audioSaveDelay = 0f;
                if (!string.IsNullOrEmpty(Options?.SettingsFile)) SaveAudioSettingsNow(Options.AudioSettings);
            }
            if (_shellSettingsDirty)
            {
                _shellSettingsDirty = false;
                _shellSaveDelay = 0f;
                if (!string.IsNullOrEmpty(Options?.SettingsFile)) PersistShellSettings(s => s.CameraPanSpeedPercent = Options.CameraPanSpeedPercent);
            }
        }

        internal void HandleWelcomeHideGuide()
        {
            Options.ObjectivesGuide = false;
            SyncGameplaySettings();
            PersistShellSettings(s => s.ObjectivesGuide = false);
        }

        private void SaveAudioSettingsNow(in Simpiens.Presentation.Audio.AudioSettings settings)
        {
            var file = ClientSettings.Load(Options.SettingsFile);
            file.ApplyAudioSettings(settings);
            file.Save(Options.SettingsFile);
        }

        /// <summary>How the world is drawn: the projection, the camera, the scene, the map's text and picking.</summary>
        public WorldView World { get; private set; }

        /// <summary>The UI layer over the screens (Gum).</summary>
        public UiLayer Ui { get; }

        /// <summary>The client's screens; the top one gets the input and the update.</summary>
        public ScreenStack Screens { get; } = new ScreenStack();

        /// <summary>Playing the outpost: the world view and the dashboard (the bottom screen).</summary>
        public PlayScreen Play { get; private set; }

        /// <summary>Live isometric Title Screen (Epic SHELL, SHL-2, D3).</summary>
        public TitleScreen Title { get; private set; }

        /// <summary>Full Pause Menu screen on <see cref="ScreenStack"/> (Epic SHELL, SHL-2, D7).</summary>
        public PauseMenuScreen PauseMenu { get; private set; }

        /// <summary>Shared New Game setup modal (Epic SHELL, SHL-2, D4).</summary>
        public NewGameModal NewGameModal { get; private set; }

        /// <summary>Shared multi-slot Save/Load browser modal (Epic SHELL, SHL-2, D5).</summary>
        public SaveLoadModal SaveLoadModal { get; private set; }

        /// <summary>Shared Settings modal (v1: Display &amp; Audio; Epic SHELL, SHL-2, D7/D10).</summary>
        public SettingsModal SettingsModal { get; private set; }

        /// <summary>Descent Packing / Confirmation modal (Epic 12, D3.3).</summary>
        public DescentModal DescentModal { get; private set; }

        /// <summary>Dedicated 5-tab Hall of Legends modal (Epic 12, D3.3).</summary>
        public HallOfLegendsModal HallOfLegendsModal { get; private set; }

        /// <summary>Run Victory / Campaign Complete summary modal (Epic 12, D3.3).</summary>
        public VictoryModal VictoryModal { get; private set; }

        /// <summary>Set when <see cref="RequestExit"/> is called (used by tests with <see cref="ClientOptions.SuppressExit"/>).</summary>
        public bool ExitRequested { get; private set; }

        public void OpenPauseMenu()
        {
            if (Screens.Top is TitleScreen || Screens.Top is PauseMenuScreen) return;
            Play?.ResetCursor();
            Screens.Push(PauseMenu);
            PauseMenu.Open();
            Audio?.PlayUi(Simpiens.Presentation.Audio.SoundId.UiWindowOpen);
        }

        public void ClosePauseMenu()
        {
            CloseTopModal();
            if (Screens.Remove(PauseMenu))
            {
                PauseMenu.Close();
                Audio?.PlayUi(Simpiens.Presentation.Audio.SoundId.UiWindowClose);
            }
        }

        public void OpenNewGameModal()
        {
            if (NewGameModal == null) return;
            SaveLoadModal?.Close();
            SettingsModal?.Close();
            DescentModal?.Close();
            HallOfLegendsModal?.Close();
            VictoryModal?.Close();
            NewGameModal.Open(Options, Session?.Simulation?.Host?.Sessions);
        }

        public void OpenSaveLoadModal(SaveLoadMode mode)
        {
            if (SaveLoadModal == null) return;
            NewGameModal?.Close();
            SettingsModal?.Close();
            DescentModal?.Close();
            HallOfLegendsModal?.Close();
            VictoryModal?.Close();
            string suggested = string.IsNullOrWhiteSpace(Session?.OutpostName) ? Simpiens.Core.Session.SessionHost.DefaultOutpostName : Session.OutpostName;
            bool warnUnsaved = !(Screens.Top is TitleScreen) && (Session?.HasUnsavedProgress ?? false);
            SaveLoadModal.Open(mode, Session?.SaveGame, suggested, warnUnsaved);
        }

        public void OpenSettingsModal(int tab = 0)
        {
            if (SettingsModal == null) return;
            NewGameModal?.Close();
            SaveLoadModal?.Close();
            DescentModal?.Close();
            HallOfLegendsModal?.Close();
            VictoryModal?.Close();
            var viewport = GraphicsDevice?.Viewport ?? default;
            SettingsModal.BindWindowSize(viewport.Width, viewport.Height, IsFullScreen);
            SettingsModal.BindDisplayOptions(Options.UiScalePercent, Ui.AppliedScalePercent, Options.SnapZoom, Options.UiMotion);
            if (Audio != null) SettingsModal.BindAudioSettings(Audio.Settings);
            SettingsModal.BindGameplayOptions(Options.CameraPanSpeedPercent, Options.EdgeScroll, Options.Autosave, Options.PauseOnCrisis,
                Session?.DashboardModel?.Objectives?.Enabled ?? Options.ObjectivesGuide,
                Session?.DashboardModel?.EnableMorningCard ?? Options.MorningCard);
            SettingsModal.BindKeyBindings((Input as IRawKeySource)?.Bindings ?? KeyBindings.Default());
            SettingsModal.Open(tab);
        }

        public void OpenDescentModal()
        {
            if (DescentModal == null || Session == null) return;
            NewGameModal?.Close();
            SaveLoadModal?.Close();
            SettingsModal?.Close();
            HallOfLegendsModal?.Close();
            VictoryModal?.Close();
            Play?.ResetCursor();
            DescentModal.Open(Session.Simulation.Host, Session.Simulation.Clock);
            Audio?.PlayUi(Simpiens.Presentation.Audio.SoundId.UiWindowOpen);
        }

        public void OpenHallOfLegends(Simpiens.Presentation.Dashboard.LegendsTab tab = Simpiens.Presentation.Dashboard.LegendsTab.Veterans)
        {
            if (HallOfLegendsModal == null || Session == null) return;
            NewGameModal?.Close();
            SaveLoadModal?.Close();
            SettingsModal?.Close();
            DescentModal?.Close();
            VictoryModal?.Close();
            Play?.ResetCursor();
            HallOfLegendsModal.Open(Session.DashboardModel.Context, tab);
            Audio?.PlayUi(Simpiens.Presentation.Audio.SoundId.UiWindowOpen);
        }

        public void OpenVictoryModal()
        {
            if (VictoryModal == null || Session == null) return;
            NewGameModal?.Close();
            SaveLoadModal?.Close();
            SettingsModal?.Close();
            DescentModal?.Close();
            HallOfLegendsModal?.Close();
            Play?.ResetCursor();
            VictoryModal.Open(Session.DashboardModel.Context);
            Audio?.PlayUi(Simpiens.Presentation.Audio.SoundId.UiAlert);
        }

        public bool AnySharedModalOpen => SaveLoadModal?.IsOpen == true || SettingsModal?.IsOpen == true || NewGameModal?.IsOpen == true
            || DescentModal?.IsOpen == true || HallOfLegendsModal?.IsOpen == true || VictoryModal?.IsOpen == true;

        public bool CloseTopModal()
        {
            if (SaveLoadModal?.IsOpen == true) { SaveLoadModal.Close(); return true; }
            if (SettingsModal?.IsOpen == true) { SettingsModal.Close(); return true; }
            if (NewGameModal?.IsOpen == true) { NewGameModal.Close(); return true; }
            if (DescentModal?.IsOpen == true) { DescentModal.Close(); return true; }
            if (HallOfLegendsModal?.IsOpen == true) { HallOfLegendsModal.Close(); return true; }
            if (VictoryModal?.IsOpen == true) { VictoryModal.Close(); return true; }
            return false;
        }

        public void RequestStartNewGame(string outpostName, ulong seed, bool objectivesGuide, string sessionId = null)
        {
            var next = Options.Clone();
            next.StartAtTitle = false;
            next.OutpostName = string.IsNullOrWhiteSpace(outpostName) ? Simpiens.Core.Session.SessionHost.DefaultOutpostName : outpostName.Trim();
            next.Seed = seed;
            next.ObjectivesGuide = objectivesGuide;
            next.SessionId = string.IsNullOrWhiteSpace(sessionId) ? Simpiens.Core.Session.OutpostSession.SessionId : sessionId;
            _pendingNewGame = next;
        }

        public void RequestLoadSaveFile(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return;
            _pendingLoadFile = path;
        }

        public void RequestReturnToTitle() => _pendingReturnToTitle = true;

        public void RequestExit() => _pendingExit = true;

        /// <summary>What the screens draw with (made in LoadContent).</summary>
        public ClientGraphics Graphics { get; private set; }

        /// <summary>Current off-screen capture render target (or null for back buffer), restored after off-screen passes (Epic ATMOSPHERE).</summary>
        internal RenderTarget2D RenderDestination { get; set; }

        /// <summary>How long each part of a frame takes, over the last few seconds (review D1).</summary>
        public FrameTimings Timings { get; } = new FrameTimings();

        /// <summary>The timings in a corner, in development builds (F3); null without <see cref="ClientOptions.TimingsOverlay"/>.</summary>
        public TimingsOverlay TimingsOverlay { get; private set; }

        /// <summary>Where the pointer and keys come from while the window has focus: the devices, or a script in tests.</summary>
        public IClientInputSource Input { get; set; } = new ClientInput();

        /// <summary>
        /// This update's input, read once from <see cref="Input"/> while the window has focus, nothing otherwise (review U1):
        /// Gum's cursor and the top screen both take it.
        /// </summary>
        public InputFrame CurrentInput { get; private set; }

        /// <summary>Plays a hard cutscene over the game (M3): it covers the world and holds it until it ends.</summary>
        public CutsceneScreen PlayCutscene(Simpiens.Presentation.Cutscenes.CutsceneScript script)
        {
            var screen = new CutsceneScreen(this, script);
            Screens.Push(screen);
            screen.Open();
            return screen;
        }

        /// <summary>A cutscene ended (or was skipped): it leaves the stack and the game goes on.</summary>
        internal void EndCutscene(CutsceneScreen screen)
        {
            if (Screens.Remove(screen)) screen.Close();
        }

        protected override void Initialize()
        {
            Window.Title = "Simpiens";
            Window.AllowUserResizing = true;
            Window.ClientSizeChanged += OnClientSizeChanged;
            base.Initialize();
        }

        private void OnClientSizeChanged(object sender, System.EventArgs e)
        {
            var bounds = Window.ClientBounds;
            if (bounds.Width <= 0 || bounds.Height <= 0) return;
            if (!_graphics.IsFullScreen) _windowedSize = new Point(bounds.Width, bounds.Height); // a dragged window: full screen returns to it
            Options.Width = _windowedSize.X;
            Options.Height = _windowedSize.Y;
            Options.FullScreen = _graphics.IsFullScreen;
            if (bounds.Width == _graphics.PreferredBackBufferWidth && bounds.Height == _graphics.PreferredBackBufferHeight) return;
            _graphics.PreferredBackBufferWidth = bounds.Width;
            _graphics.PreferredBackBufferHeight = bounds.Height;
            _graphics.ApplyChanges();
            Ui.ApplyScale(Options.UiScalePercent, bounds.Width, bounds.Height);
            SettingsModal?.BindDisplayOptions(Options.UiScalePercent, Ui.AppliedScalePercent, Options.SnapZoom, Options.UiMotion);
        }

        /// <summary>True while the game fills the screen it is on (borderless, at the screen's own size).</summary>
        public bool IsFullScreen => _graphics.IsFullScreen;

        /// <summary>
        /// Asks for a window <paramref name="width"/> by <paramref name="height"/> (the menu's sizes, <see cref="WindowSizes"/>),
        /// leaving full screen. It changes at the start of the next update, never inside the UI's click, and the host's
        /// settings file keeps it.
        /// </summary>
        public void RequestWindowSize(int width, int height)
        {
            if (width <= 0 || height <= 0) return;
            _requestedWindowSize = new Point(width, height);
            _requestedFullScreen = false;
            _keepRequest = true;
        }

        /// <summary>
        /// Asks for the whole screen, or (<paramref name="on"/> false) the window it left, as <see cref="RequestWindowSize"/>
        /// does: borderless at the screen's own size, for a screen too small to hold the window sizes with their title bar.
        /// </summary>
        public void RequestFullScreen(bool on)
        {
            if (!on)
            {
                RequestWindowSize(_windowedSize.X, _windowedSize.Y);
                return;
            }
            _requestedFullScreen = true;
            _requestedWindowSize = null;
            _keepRequest = true;
        }

        private void ApplyRequestedWindow()
        {
            if (_requestedFullScreen) EnterFullScreen();
            else if (_requestedWindowSize is Point size) EnterWindow(size);
            else return;
            _requestedFullScreen = false;
            _requestedWindowSize = null;
            Options.Width = _windowedSize.X;
            Options.Height = _windowedSize.Y;
            Options.FullScreen = _graphics.IsFullScreen;
            var vp = GraphicsDevice?.Viewport ?? default;
            Ui.ApplyScale(Options.UiScalePercent, vp.Width, vp.Height);
            SettingsModal?.BindDisplayOptions(Options.UiScalePercent, Ui.AppliedScalePercent, Options.SnapZoom, Options.UiMotion);
            if (!_keepRequest || Options.SettingsFile == null) return;
            _keepRequest = false;
            var settings = ClientSettings.Load(Options.SettingsFile);
            settings.WindowWidth = _windowedSize.X;
            settings.WindowHeight = _windowedSize.Y;
            settings.FullScreen = _graphics.IsFullScreen;
            settings.Save(Options.SettingsFile);
        }

        private void EnterFullScreen()
        {
            if (_graphics.IsFullScreen) return;
            var screen = GraphicsDevice.Adapter.CurrentDisplayMode; // the screen the window is on
            _graphics.HardwareModeSwitch = false; // borderless at the screen's own size: the screen's mode never changes
            _graphics.IsFullScreen = true;
            _graphics.PreferredBackBufferWidth = screen.Width;
            _graphics.PreferredBackBufferHeight = screen.Height;
            _graphics.ApplyChanges();
        }

        private void EnterWindow(Point size)
        {
            _windowedSize = size;
            if (!_graphics.IsFullScreen && size.X == _graphics.PreferredBackBufferWidth && size.Y == _graphics.PreferredBackBufferHeight) return;
            _graphics.IsFullScreen = false;
            _graphics.PreferredBackBufferWidth = size.X;
            _graphics.PreferredBackBufferHeight = size.Y;
            _graphics.ApplyChanges();
        }

        protected override void LoadContent()
        {
            Graphics = new ClientGraphics(GraphicsDevice);
            Audio?.Load();
            World.LoadContent(Graphics);
            InitializeUi();
        }

        /// <summary>Starts the UI afresh: Gum, then what lives in it (the dashboard, title/pause screens, shared modals, timings).</summary>
        private void InitializeUi()
        {
            Ui.Initialize(Graphics.Icons, Options.UiScalePercent);
            Play.LoadContent();
            Title.LoadContent();
            PauseMenu.LoadContent();

            NewGameModal = new NewGameModal(Ui);
            NewGameModal.Started += (name, seed, objectives, sessionId) => RequestStartNewGame(name, seed, objectives, sessionId);

            SaveLoadModal = new SaveLoadModal(Ui);
            SaveLoadModal.SaveSlotRequested += slotName =>
            {
                _refreshSaveLoadWhenIdle = true;
                Session.DashboardModel.Saves.SaveSlot(slotName, Simpiens.Simulation.Persistence.SaveSlotKind.Manual);
                Audio?.PlayUi(Simpiens.Presentation.Audio.SoundId.UiClick);
            };
            SaveLoadModal.QuickSaveRequested += () =>
            {
                _refreshSaveLoadWhenIdle = true;
                Session.DashboardModel.Saves.Save();
                Audio?.PlayUi(Simpiens.Presentation.Audio.SoundId.UiClick);
            };
            SaveLoadModal.LoadFileRequested += path =>
            {
                Audio?.PlayUi(Simpiens.Presentation.Audio.SoundId.UiClick);
                RequestLoadSaveFile(path);
            };
            SaveLoadModal.DeleteRequested += path =>
            {
                if (Session.SaveGame.DeleteSave(path, out string error))
                {
                    SaveLoadModal.SetStatus("Deleted save.");
                    Title?.RefreshContinue();
                    Audio?.PlayUi(Simpiens.Presentation.Audio.SoundId.UiClick);
                }
                else
                {
                    SaveLoadModal.SetStatus(error, isError: true);
                }
                SaveLoadModal.Refresh();
            };
            SaveLoadModal.Closed += () =>
            {
                if (Screens.Top is TitleScreen) Title?.RefreshContinue();
            };

            SettingsModal = new SettingsModal(Ui, includeDebugActions: Options.DemoScenes);
            SettingsModal.WindowSizeRequested += (w, h) => { RequestWindowSize(w, h); Audio?.PlayUi(Simpiens.Presentation.Audio.SoundId.UiClick); };
            SettingsModal.FullScreenRequested += on => { RequestFullScreen(on); Audio?.PlayUi(Simpiens.Presentation.Audio.SoundId.UiClick); };
            SettingsModal.UiScaleRequested += pct =>
            {
                Options.UiScalePercent = ClientSettings.NormalizeUiScale(pct);
                var vp = GraphicsDevice?.Viewport ?? default;
                Ui.ApplyScale(Options.UiScalePercent, vp.Width, vp.Height);
                SettingsModal.BindDisplayOptions(Options.UiScalePercent, Ui.AppliedScalePercent, Options.SnapZoom, Options.UiMotion);
                PersistShellSettings(s => s.UiScalePercent = Options.UiScalePercent);
                Audio?.PlayUi(Simpiens.Presentation.Audio.SoundId.UiClick);
            };
            SettingsModal.SnapZoomToggled += on =>
            {
                Options.SnapZoom = on;
                World.Rig.SnapZoom = on;
                SettingsModal.BindDisplayOptions(Options.UiScalePercent, Ui.AppliedScalePercent, Options.SnapZoom, Options.UiMotion);
                PersistShellSettings(s => s.SnapZoom = on);
                Audio?.PlayUi(Simpiens.Presentation.Audio.SoundId.UiClick);
            };
            SettingsModal.UiMotionToggled += on =>
            {
                Options.UiMotion = on;
                ApplyUiMotion(on);
                SettingsModal.BindDisplayOptions(Options.UiScalePercent, Ui.AppliedScalePercent, Options.SnapZoom, Options.UiMotion);
                PersistShellSettings(s => s.UiMotion = on);
                Audio?.PlayUi(Simpiens.Presentation.Audio.SoundId.UiClick);
            };
            SettingsModal.AudioSettingsChanged += next =>
            {
                bool mutedChanged = next.Muted != Audio.Settings.Muted;
                bool unfocusedChanged = next.MuteWhenUnfocused != Audio.Settings.MuteWhenUnfocused;
                SetAudioSettings(next, persist: true, debounce: !(mutedChanged || unfocusedChanged));
                if (unfocusedChanged) PersistShellSettings(s => s.AudioMuteWhenUnfocused = next.MuteWhenUnfocused);
                SettingsModal.BindAudioSettings(Audio.Settings);
                if (!next.Muted) Audio.PlayUi((mutedChanged || unfocusedChanged) ? Simpiens.Presentation.Audio.SoundId.UiClick : Simpiens.Presentation.Audio.SoundId.UiSliderTick);
            };
            SettingsModal.CameraPanSpeedChanged += pct =>
            {
                Options.CameraPanSpeedPercent = System.Math.Clamp(pct, 50, 200);
                World.Controls.PanSpeedScale = Options.CameraPanSpeedPercent / 100f;
                if (!string.IsNullOrEmpty(Options.SettingsFile))
                {
                    _shellSettingsDirty = true;
                    _shellSaveDelay = 0.35f;
                }
            };
            SettingsModal.EdgeScrollToggled += on =>
            {
                Options.EdgeScroll = on;
                World.Controls.EdgeScroll = on;
                SyncGameplaySettings();
                PersistShellSettings(s => s.EdgeScroll = on);
                Audio?.PlayUi(Simpiens.Presentation.Audio.SoundId.UiClick);
            };
            SettingsModal.PauseOnCrisisToggled += on =>
            {
                Options.PauseOnCrisis = on;
                SyncGameplaySettings();
                PersistShellSettings(s => s.PauseOnCrisis = on);
                Audio?.PlayUi(Simpiens.Presentation.Audio.SoundId.UiClick);
            };
            SettingsModal.AutosaveChanged += cadence =>
            {
                Options.Autosave = cadence;
                Session.Autosave.Reset(Session.Simulation.Clock.CurrentTick, Session.CaravanIntervalTicks());
                SyncGameplaySettings();
                PersistShellSettings(s => s.Autosave = cadence);
                Audio?.PlayUi(Simpiens.Presentation.Audio.SoundId.UiClick);
            };
            SettingsModal.ObjectivesGuideToggled += on =>
            {
                Options.ObjectivesGuide = on;
                if (on) Session.DashboardModel.Objectives.RestoreCard();
                else Session.DashboardModel.Objectives.HideGuide();
                Play.Dashboard.Refresh();
                SyncGameplaySettings();
                PersistShellSettings(s => s.ObjectivesGuide = on);
                Audio?.PlayUi(Simpiens.Presentation.Audio.SoundId.UiClick);
            };
            SettingsModal.MorningCardToggled += on =>
            {
                Options.MorningCard = on;
                Session.DashboardModel.EnableMorningCard = on;
                SyncGameplaySettings();
                PersistShellSettings(s => s.MorningCard = on);
                Audio?.PlayUi(Simpiens.Presentation.Audio.SoundId.UiClick);
            };
            SettingsModal.CaptureStarted += () => (Input as IRawKeySource)?.BeginKeyCapture();
            SettingsModal.KeyBindingsChanged += bindings =>
            {
                Options.KeyBindingOverrides = bindings.ToOverrides();
                if (!string.IsNullOrEmpty(Options.SettingsFile))
                {
                    var file = ClientSettings.Load(Options.SettingsFile);
                    file.ApplyKeyBindings(bindings);
                    file.Save(Options.SettingsFile);
                }
                Audio?.PlayUi(Simpiens.Presentation.Audio.SoundId.UiClick);
            };
            SettingsModal.Closed += FlushAudioSettingsSave;

            DescentModal = new DescentModal(Ui);
            DescentModal.Confirmed += () =>
            {
                if (DescentModal.Model.ConfirmDescent(Session.DashboardModel.Context))
                {
                    DescentModal.Close();
                    Audio?.PlayUi(Simpiens.Presentation.Audio.SoundId.UiParchment);
                }
            };
            HallOfLegendsModal = new HallOfLegendsModal(Ui);
            VictoryModal = new VictoryModal(Ui);
            VictoryModal.HallOfLegendsRequested += () => OpenHallOfLegends();
            VictoryModal.ContinueRequested += () => Audio?.PlayUi(Simpiens.Presentation.Audio.SoundId.UiClick);
            VictoryModal.ReturnToTitleRequested += RequestReturnToTitle;

            TimingsOverlay = Options.TimingsOverlay ? new TimingsOverlay(Ui, Timings) : null;
            if (Options.StartAtTitle) Title.Open();
        }

        private void ApplyUiMotion(bool on)
        {
            var d = Play?.Dashboard;
            if (d == null) return;
            d.Header.Motion = on;
            d.Merchant.Window.Motion = on;
            d.Bounties.Window.Motion = on;
            d.Guild.Window.Motion = on;
            d.Stations.Window.Motion = on;
            d.Buildings.Window.Motion = on;
            d.Techniques.Window.Motion = on;
        }

        private void SyncGameplaySettings()
            => SettingsModal?.BindGameplayOptions(Options.CameraPanSpeedPercent, Options.EdgeScroll, Options.Autosave, Options.PauseOnCrisis,
                Session?.DashboardModel?.Objectives?.Enabled ?? Options.ObjectivesGuide,
                Session?.DashboardModel?.EnableMorningCard ?? Options.MorningCard);

        private void PersistShellSettings(System.Action<ClientSettings> mutate)
        {
            if (string.IsNullOrEmpty(Options?.SettingsFile)) return;
            var file = ClientSettings.Load(Options.SettingsFile);
            mutate(file);
            file.HasShellSettings = true;
            file.Save(Options.SettingsFile);
        }

        private void ApplyPendingTransitions()
        {
            if (_pendingExit)
            {
                _pendingExit = false;
                FlushAudioSettingsSave();
                ExitRequested = true;
                if (!Options.SuppressExit) Exit();
                return;
            }
            if (_pendingNewGame != null)
            {
                var next = _pendingNewGame;
                _pendingNewGame = null;
                Restart(next);
                return;
            }
            if (_pendingReturnToTitle)
            {
                _pendingReturnToTitle = false;
                ReturnToTitleNow();
                return;
            }
            if (_pendingLoadFile != null)
            {
                string path = _pendingLoadFile;
                _pendingLoadFile = null;
                LoadSaveFileNow(path);
            }
        }

        private void ReturnToTitleNow()
        {
            FlushAudioSettingsSave();
            CloseTopModal();
            while (Screens.Top is CutsceneScreen cutscene) EndCutscene(cutscene);
            if (Screens.Remove(PauseMenu)) PauseMenu.Close();
            if (Session != null)
            {
                if (Session.Paused) Session.HostCommands.Enqueue(HostCommand.Resume);
                Session.DashboardModel.Header.CrisisPauseReason = string.Empty;
            }
            if (!Screens.Contains(Title)) Screens.Push(Title);
            Title.Open();
        }

        private void LoadSaveFileNow(string path)
        {
            if (Session?.SaveGame == null) return;
            if (Session.SaveGame.IsSaving)
            {
                ReportLoadRefusal("Wait for the save to finish.");
                return;
            }

            byte[] bytes;
            try
            {
                if (string.IsNullOrWhiteSpace(path) || !System.IO.File.Exists(path))
                {
                    ReportLoadRefusal("The save file was not found.");
                    return;
                }
                bytes = System.IO.File.ReadAllBytes(path);
            }
            catch (System.Exception e) when (e is System.IO.IOException || e is System.UnauthorizedAccessException)
            {
                ReportLoadRefusal($"The save could not be read ({e.GetType().Name}).");
                return;
            }

            if (!Simpiens.Simulation.Persistence.SaveFile.TryDecode(bytes, out var decoded, out string refusal))
            {
                ReportLoadRefusal(refusal);
                return;
            }
            if (decoded.Header.FormatVersion != Simpiens.Simulation.Persistence.SessionSaveHeader.CurrentFormatVersion)
            {
                ReportLoadRefusal($"Incompatible save format {decoded.Header.FormatVersion} (expected {Simpiens.Simulation.Persistence.SessionSaveHeader.CurrentFormatVersion}).");
                return;
            }

            string targetSession = string.IsNullOrEmpty(decoded.Header.SessionId) ? Simpiens.Core.Session.OutpostSession.SessionId : decoded.Header.SessionId;
            Simpiens.Core.Session.ISessionDefinition foundSession = null;
            var registered = Session.Simulation.Host.Sessions;
            for (int i = 0; registered != null && i < registered.Count; i++)
            {
                if (string.Equals(registered[i].Id, targetSession, System.StringComparison.Ordinal))
                {
                    foundSession = registered[i];
                    break;
                }
            }
            if (foundSession == null)
            {
                ReportLoadRefusal($"The save is of a session this game doesn't have ('{targetSession}').");
                return;
            }
            var targetMap = Simpiens.Core.Session.SessionHost.ResolveMapForSave(foundSession, decoded.Header, out _, out string mapRefusal);
            if (mapRefusal != null)
            {
                ReportLoadRefusal(mapRefusal);
                return;
            }
            if (decoded.Header.MapFingerprint != Simpiens.Simulation.Persistence.SaveFingerprint.Of(targetMap))
            {
                ReportLoadRefusal($"The save was made on a different version of the map '{targetMap.Name}'.");
                return;
            }

            if (decoded.Header.Seed != Session.Options.Seed || !string.Equals(targetSession, Session.Simulation.Host.Current?.Id, System.StringComparison.Ordinal))
            {
                var next = Options.Clone();
                next.StartAtTitle = false;
                next.Seed = decoded.Header.Seed;
                next.SessionId = targetSession;
                next.OutpostName = string.IsNullOrWhiteSpace(decoded.Header.OutpostName) ? Simpiens.Core.Session.SessionHost.DefaultOutpostName : decoded.Header.OutpostName;
                Restart(next);
            }

            var outcome = Session.SaveGame.LoadFile(path);
            Session.DashboardModel.Saves.Report(outcome.Message);
            if (!outcome.Succeeded)
            {
                ReportLoadRefusal(outcome.Message);
                return;
            }

            CloseTopModal();
            if (Screens.Remove(PauseMenu)) PauseMenu.Close();
            if (Screens.Remove(Title)) Title.Close();
            Play?.SyncStoryState();
            Play.Dashboard.Show();
            Play.Dashboard.Refresh();
        }

        private void ReportLoadRefusal(string message)
        {
            Session?.DashboardModel?.Saves?.Report(message);
            if (SaveLoadModal?.IsOpen == true) SaveLoadModal.SetStatus(message, isError: true);
            else if (Title?.IsOpen == true) Title.SetLoadError(message);
        }

        protected override void Update(GameTime gameTime)
        {
            // KNI can report a slightly negative frame time (seen offscreen, epic F5): time never runs backwards here
            var elapsed = gameTime.ElapsedGameTime < System.TimeSpan.Zero ? System.TimeSpan.Zero : gameTime.ElapsedGameTime;
            float seconds = (float)elapsed.TotalSeconds;
            ApplyPendingTransitions();
            if (ExitRequested && !Options.SuppressExit) return;
            ApplyRequestedWindow(); // first: everything after lays out for the new window
            Audio?.BeginFrame(seconds);
            long start = FrameTimings.Start();
            Session.Update(elapsed, Screens.WorldAdvances);
            Timings.Add(FramePhase.Tick, start);
            // The camera's time: real time in the game; with the tick-based view clock (tests, captures), view time
            float view = Session.ViewSeconds;
            float cameraSeconds = Options.ViewClockFromTicks ? System.Math.Max(0f, view - _lastViewSeconds) : seconds;
            _lastViewSeconds = view;
            ReadInput();
            bool capturingKey = SettingsModal?.IsCapturingKey == true;
            if (capturingKey && IsActive)
            {
                if ((Input as IRawKeySource)?.TryConsumeNewKey(out var captured) == true)
                    SettingsModal.CompleteKeyCapture(captured);
                CurrentInput = new InputFrame(CurrentInput.Pointer, default); // suppress gameplay/Esc while capturing
            }
            start = FrameTimings.Start();
            Ui.Update(gameTime, CurrentInput.Pointer); // first, so the screens know what is under UI this frame
            Timings.Add(FramePhase.UiUpdate, start);
            if (!capturingKey && IsActive && !Ui.HasKeyboardFocus && CurrentInput.Keys.ToggleMutePressed && Audio != null)
            {
                bool muted = Audio.ToggleMute();
                SetAudioSettings(Audio.Settings);
                if (!muted) Audio.PlayUi(Simpiens.Presentation.Audio.SoundId.UiClick);
            }
            start = FrameTimings.Start();
            Screens.Update(seconds, cameraSeconds, IsActive);
            Timings.Add(FramePhase.ScreenUpdate, start);
            Session.DashboardModel.Saves.Poll();
            if (SaveLoadModal != null && SaveLoadModal.IsOpen)
            {
                if (_refreshSaveLoadWhenIdle && Session.HostCommands.Count == 0 && !Session.DashboardModel.Saves.IsSaving)
                {
                    _refreshSaveLoadWhenIdle = false;
                    SaveLoadModal.Refresh();
                    SaveLoadModal.SetStatus(Session.DashboardModel.Saves.Status, isError: !Session.DashboardModel.Saves.LastSaveSucceeded && Session.DashboardModel.Saves.Status.Length > 0);
                }
            }
            else if (!Session.DashboardModel.Saves.IsSaving)
            {
                _refreshSaveLoadWhenIdle = false;
            }
            var viewport = GraphicsDevice.Viewport;
            if (SettingsModal != null)
            {
                SettingsModal.BindWindowSize(viewport.Width, viewport.Height, IsFullScreen);
                if (Audio != null) SettingsModal.BindAudioSettings(Audio.Settings);
            }
            bool onTitle = Screens.Top is TitleScreen;
            bool effectivePaused = Session.Paused || !Screens.WorldAdvances;
            Audio?.UpdateWorld(Session.Frames, Session.Simulation.Sectors?.Map, World.View, seconds, Session.Speed, effectivePaused, IsActive, suppressOneShots: onTitle);
            Audio?.Update(seconds, IsActive);
            if (_audioSettingsDirty)
            {
                _audioSaveDelay -= seconds;
                if (_audioSaveDelay <= 0f)
                {
                    _audioSettingsDirty = false;
                    _audioSaveDelay = 0f;
                    if (!string.IsNullOrEmpty(Options?.SettingsFile)) SaveAudioSettingsNow(Options.AudioSettings);
                }
            }
            if (_shellSettingsDirty)
            {
                _shellSaveDelay -= seconds;
                if (_shellSaveDelay <= 0f)
                {
                    _shellSettingsDirty = false;
                    _shellSaveDelay = 0f;
                    if (!string.IsNullOrEmpty(Options?.SettingsFile)) PersistShellSettings(s => s.CameraPanSpeedPercent = Options.CameraPanSpeedPercent);
                }
            }
            TimingsOverlay?.Update(seconds);
            base.Update(gameTime);
        }

        private void ReadInput()
        {
            if (!IsActive)
            {
                CurrentInput = default;
                return;
            }
            Input.Read(out var pointer, out var keys);
            CurrentInput = new InputFrame(pointer, keys);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                FlushAudioSettingsSave();
                if (Session != null) Session.Frames.Captured -= OnSessionFrameCaptured;
                Audio?.Dispose();
                World.Dispose();
                Graphics?.Dispose();
                Ui.Shutdown();
                Session.Dispose();
            }
            base.Dispose(disposing);
        }

        protected override void Draw(GameTime gameTime)
        {
            var viewport = GraphicsDevice.Viewport;
            DrawFrame(viewport.Width, viewport.Height);
            Timings.EndFrame();
            base.Draw(gameTime);
        }

        /// <summary>Draws the whole frame, the screens and then the UI over them, into the bound render target (the back buffer, or a capture).</summary>
        public void DrawFrame(int width, int height)
        {
            long start = FrameTimings.Start();
            Screens.Draw(width, height);
            Timings.Add(FramePhase.ScreenDraw, start);
            start = FrameTimings.Start();
            Ui.Draw();
            Timings.Add(FramePhase.UiDraw, start);
        }

        /// <summary>Draws the map alone into the bound render target (the map's render references).</summary>
        public void DrawScene(int width, int height) => World.Draw(width, height, RenderDestination);
    }
}
