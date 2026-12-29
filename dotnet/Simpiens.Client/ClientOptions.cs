using Simpiens.Core.Session;
using Simpiens.Presentation;
using Simpiens.Simulation;

namespace Simpiens.Client
{
    /// <summary>How a <see cref="SimpiensGame"/> starts: its session, seed, window and pacing.</summary>
    public sealed class ClientOptions
    {
        public string SessionId { get; set; } = OutpostSession.SessionId;
        public ulong Seed { get; set; } = SimulationSettings.DefaultSeed;

        /// <summary>The window's size: 1920 by 1080 unless the host asks for another (<see cref="WindowSizes"/>).</summary>
        public int Width { get; set; } = WindowSizes.Default.X;
        public int Height { get; set; } = WindowSizes.Default.Y;
        public bool VSync { get; set; } = true;

        /// <summary>Fill the screen (borderless, at its own size) from the first update; the menu switches it.</summary>
        public bool FullScreen { get; set; }

        /// <summary>How the world is looked at first: isometric, the main view (producer P4); V switches to top-down and back.</summary>
        public ViewMode View { get; set; } = ViewMode.Isometric;

        /// <summary>
        /// 0 (the game): the clock follows real time, as Unity's clock driver did. N > 0 (tests, fast-forward): every
        /// update runs exactly N ticks, whatever time passed.
        /// </summary>
        public int TicksPerUpdate { get; set; }

        /// <summary>
        /// False (the game): animations and fades run on real time, the same at any simulation speed, as in Unity. True
        /// (tests, captures): the view's clock is the tick's time, so a frame drawn at a given tick is always the same.
        /// </summary>
        public bool ViewClockFromTicks { get; set; }

        /// <summary>How often the dashboard re-reads the simulation, in real seconds: Unity's 10 Hz. 0 (tests): every frame.</summary>
        public float DashboardRefreshSeconds { get; set; } = 0.1f;

        /// <summary>The quick-save slot's folder; null: <c>Simpiens/Saves</c> under the user's local application data.</summary>
        public string SaveDirectory { get; set; }

        /// <summary>
        /// The player's settings file (<see cref="ClientSettings"/>): a window size picked in the menu is kept there. Null
        /// (tests): nothing is kept. The desktop exe passes <see cref="ClientSettings.DefaultPath"/>.
        /// </summary>
        public string SettingsFile { get; set; }

        /// <summary>
        /// Development builds: the demonstration cutscenes (<see cref="DemoScenes"/>), F9 for the hard one and triggers for
        /// the dynamic ones. Off in release builds, which have no story content yet (the narrative work).
        /// </summary>
        public bool DemoScenes { get; set; }

        /// <summary>
        /// The story's hard cutscenes (Epic 10 Part 3, K10.5d: the breach), played once a session when the world reaches them.
        /// The desktop game turns it on; tests and the pinned renders leave it off, so a capture never meets a cutscene.
        /// </summary>
        public bool StoryScenes { get; set; }

        /// <summary>
        /// The skills' moments as dynamic scenes (Epic 11, S4.8, D17): a technique picked by one of the patron's people. The
        /// desktop game turns it on; tests and the pinned renders leave it off, unless a test looks at one.
        /// </summary>
        public bool SkillScenes { get; set; }

        /// <summary>Dismissible dawn Morning Card digest ("Yesterday at the outpost", Epic LIFE-2, L6.6, Q10). On in desktop; off in legacy render tests.</summary>
        public bool MorningCard { get; set; }

        /// <summary>Development builds: F3 shows the frame's timings by phase in a corner (review D1).</summary>
        public bool TimingsOverlay { get; set; }

        /// <summary>Development builds: names in the dashboard carry the entity's debug name, "[SwarmAgent_0]" (Epic UI-Beta B5).</summary>
        public bool ShowDebugIds { get; set; }

        /// <summary>
        /// Development builds: playtest tools in the dossier (2026-11-20, the producer's "make simulations a bit easier to control
        /// for playtesting"): Max trust (warmth and trust toward the player at their most) and Down (downed where it stands).
        /// They leave as typed commands, as every action does. Tests and the pinned renders leave them off.
        /// </summary>
        public bool PlaytestTools { get; set; }

        /// <summary>
        /// The interface moves (the UI polish plan, U7): windows arrive, figures roll. The desktop game turns it on; tests and
        /// the pinned renders leave it off, so nothing they capture is mid-tween.
        /// </summary>
        public bool UiMotion { get; set; }

        /// <summary>Crisp whole-pixel zoom tiers (Epic ATMOSPHERE, ATM-3). Enabled in the desktop game; off in continuous unit tests.</summary>
        public bool SnapZoom { get; set; }

        /// <summary>Procedural audio playback (Epic AUDIO, AUD-1). Enabled in the desktop game; off by default in headless tests.</summary>
        public bool Audio { get; set; }

        /// <summary>Initial audio volumes and mute state (Epic AUDIO, AUD-1/AUD-3).</summary>
        public Simpiens.Presentation.Audio.AudioSettings AudioSettings { get; set; } = Simpiens.Presentation.Audio.AudioSettings.Default;

        /// <summary>Optional injected backend override for tests (Epic AUDIO).</summary>
        public Simpiens.Client.Audio.IAudioBackend AudioBackend { get; set; }

        /// <summary>Boot on the live isometric Title Screen (true in desktop game unless bypassed; false default for tests; Epic SHELL, SHL-2, D4).</summary>
        public bool StartAtTitle { get; set; }

        /// <summary>Player-chosen outpost name persisted in format-19 save headers (Epic SHELL, SHL-2, D4).</summary>
        public string OutpostName { get; set; } = SessionHost.DefaultOutpostName;

        /// <summary>Show the Day-1 Welcome card and Patron's Objectives guide on new games (Epic SHELL, SHL-2/SHL-3, D8).</summary>
        public bool ObjectivesGuide { get; set; }

        /// <summary>Rolling 3-slot autosave cadence (Off default for tests; DailyDawn in desktop game; Epic SHELL, SHL-2, D6).</summary>
        public AutosaveCadence Autosave { get; set; } = AutosaveCadence.Off;

        /// <summary>When true (offscreen tests), <see cref="SimpiensGame.RequestExit"/> sets <c>ExitRequested</c> without calling <c>Game.Exit()</c>.</summary>
        public bool SuppressExit { get; set; }

        /// <summary>Requested Gum UI scale preset (100/115/125/150, clamped safely for window size; Epic SHELL, SHL-3, D9).</summary>
        public int UiScalePercent { get; set; } = 100;

        /// <summary>Keyboard and edge-scroll camera pan speed percent (50..200; Epic SHELL, SHL-3, D10).</summary>
        public int CameraPanSpeedPercent { get; set; } = 100;

        /// <summary>Edge-scroll panning when cursor approaches viewport border (default off; D10).</summary>
        public bool EdgeScroll { get; set; }

        /// <summary>Automatically pause the simulation on newly triggered <c>AlertSeverity.Crisis</c> alerts (default false in tests, true in desktop; D10).</summary>
        public bool PauseOnCrisis { get; set; }

        /// <summary>Persisted per-action keybinding overrides (Epic SHELL, SHL-3, D11).</summary>
        public System.Collections.Generic.Dictionary<InputAction, Microsoft.Xna.Framework.Input.Keys[]> KeyBindingOverrides { get; set; }

        /// <summary>Extra registrations for the simulation (development builds add the Dev Map; tests add doubles).</summary>
        public System.Action<Microsoft.Extensions.DependencyInjection.IServiceCollection> ConfigureServices { get; set; }

        public ClientOptions Clone() => new ClientOptions
        {
            SessionId = SessionId,
            Seed = Seed,
            Width = Width,
            Height = Height,
            VSync = VSync,
            FullScreen = FullScreen,
            View = View,
            TicksPerUpdate = TicksPerUpdate,
            ViewClockFromTicks = ViewClockFromTicks,
            DashboardRefreshSeconds = DashboardRefreshSeconds,
            SaveDirectory = SaveDirectory,
            SettingsFile = SettingsFile,
            DemoScenes = DemoScenes,
            StoryScenes = StoryScenes,
            SkillScenes = SkillScenes,
            MorningCard = MorningCard,
            TimingsOverlay = TimingsOverlay,
            ShowDebugIds = ShowDebugIds,
            PlaytestTools = PlaytestTools,
            UiMotion = UiMotion,
            SnapZoom = SnapZoom,
            Audio = Audio,
            AudioSettings = AudioSettings,
            AudioBackend = AudioBackend,
            StartAtTitle = StartAtTitle,
            OutpostName = OutpostName,
            ObjectivesGuide = ObjectivesGuide,
            Autosave = Autosave,
            SuppressExit = SuppressExit,
            UiScalePercent = UiScalePercent,
            CameraPanSpeedPercent = CameraPanSpeedPercent,
            EdgeScroll = EdgeScroll,
            PauseOnCrisis = PauseOnCrisis,
            KeyBindingOverrides = KeyBindingOverrides != null
                ? new System.Collections.Generic.Dictionary<InputAction, Microsoft.Xna.Framework.Input.Keys[]>(KeyBindingOverrides)
                : null,
            ConfigureServices = ConfigureServices,
        };

        public static string DefaultSaveDirectory()
            => System.IO.Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.LocalApplicationData), "Simpiens", "Saves");
    }
}
