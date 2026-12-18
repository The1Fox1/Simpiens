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
            World = new WorldView(Session);
            Session.Frames.Captured += OnSessionFrameCaptured;
            Play = new PlayScreen(this);
            Screens.Push(Play);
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

        /// <summary>Flushes any pending debounced audio settings write to disk immediately.</summary>
        public void FlushAudioSettingsSave()
        {
            if (!_audioSettingsDirty) return;
            _audioSettingsDirty = false;
            _audioSaveDelay = 0f;
            if (string.IsNullOrEmpty(Options?.SettingsFile)) return;
            SaveAudioSettingsNow(Options.AudioSettings);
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
            if (bounds.Width == _graphics.PreferredBackBufferWidth && bounds.Height == _graphics.PreferredBackBufferHeight) return;
            _graphics.PreferredBackBufferWidth = bounds.Width;
            _graphics.PreferredBackBufferHeight = bounds.Height;
            _graphics.ApplyChanges();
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

        /// <summary>Starts the UI afresh: Gum, then what lives in it (the dashboard, the timings).</summary>
        private void InitializeUi()
        {
            Ui.Initialize(Graphics.Icons);
            Play.LoadContent();
            TimingsOverlay = Options.TimingsOverlay ? new TimingsOverlay(Ui, Timings) : null;
        }

        protected override void Update(GameTime gameTime)
        {
            // KNI can report a slightly negative frame time (seen offscreen, epic F5): time never runs backwards here
            var elapsed = gameTime.ElapsedGameTime < System.TimeSpan.Zero ? System.TimeSpan.Zero : gameTime.ElapsedGameTime;
            float seconds = (float)elapsed.TotalSeconds;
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
            start = FrameTimings.Start();
            Ui.Update(gameTime, CurrentInput.Pointer); // first, so the screens know what is under UI this frame
            Timings.Add(FramePhase.UiUpdate, start);
            if (IsActive && !Ui.HasKeyboardFocus && CurrentInput.Keys.ToggleMutePressed && Audio != null)
            {
                bool muted = Audio.ToggleMute();
                SetAudioSettings(Audio.Settings);
                if (!muted) Audio.PlayUi(Simpiens.Presentation.Audio.SoundId.UiClick);
            }
            start = FrameTimings.Start();
            Screens.Update(seconds, cameraSeconds, IsActive);
            Timings.Add(FramePhase.ScreenUpdate, start);
            bool effectivePaused = Session.Paused || !Screens.WorldAdvances;
            Audio?.UpdateWorld(Session.Frames, Session.Simulation.Sectors?.Map, World.View, seconds, Session.Speed, effectivePaused, IsActive);
            Audio?.Update(seconds, IsActive);
            if (_audioSettingsDirty)
            {
                _audioSaveDelay -= seconds;
                if (_audioSaveDelay <= 0f) FlushAudioSettingsSave();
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
