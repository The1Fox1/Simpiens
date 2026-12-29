using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework.Input;
using Simpiens.Client.Ui;
using Simpiens.Presentation;

namespace Simpiens.Client
{
    /// <summary>
    /// One mode of the client (review A4): play, and from M3 a hard cutscene; later the developers' map designer. The
    /// top screen of the <see cref="ScreenStack"/> gets the frame's input and update.
    /// </summary>
    public interface IScreen
    {
        /// <summary>True when it fills the window: the screens under it aren't drawn.</summary>
        bool Covers { get; }

        /// <summary>True when the world advances while it is on top; a hard cutscene holds it.</summary>
        bool AdvancesWorld { get; }

        /// <summary>
        /// One update on top of the stack. <paramref name="seconds"/> is the frame's real time; <paramref name="cameraSeconds"/>
        /// the view's (real time live, the tick's time with the tick-based view clock); <paramref name="active"/> whether
        /// the window has focus (input is read only then).
        /// </summary>
        void Update(float seconds, float cameraSeconds, bool active);

        /// <summary>Draws into the bound render target, changing no state.</summary>
        void Draw(int width, int height);
    }

    /// <summary>The client's screens, bottom to top. Only the top one updates; drawing starts at the topmost that covers the window.</summary>
    public sealed class ScreenStack
    {
        private readonly List<IScreen> _screens = new List<IScreen>(4);

        public int Count => _screens.Count;

        public IScreen Top => _screens.Count > 0 ? _screens[_screens.Count - 1] : null;

        /// <summary>True unless the top screen holds the world (a hard cutscene).</summary>
        public bool WorldAdvances => Top == null || Top.AdvancesWorld;

        public void Push(IScreen screen) => _screens.Add(screen ?? throw new ArgumentNullException(nameof(screen)));

        /// <summary>Removes <paramref name="screen"/> (normally the top one); false when it isn't on the stack.</summary>
        public bool Remove(IScreen screen) => _screens.Remove(screen);

        public bool Contains(IScreen screen) => _screens.Contains(screen);

        public void Clear() => _screens.Clear();

        public void Update(float seconds, float cameraSeconds, bool active) => Top?.Update(seconds, cameraSeconds, active);

        public void Draw(int width, int height)
        {
            int first = 0;
            for (int i = _screens.Count - 1; i >= 0; i--)
            {
                if (_screens[i].Covers) { first = i; break; }
            }
            for (int i = first; i < _screens.Count; i++) _screens[i].Draw(width, height);
        }
    }

    /// <summary>
    /// Playing the outpost (Epic CLIENT): the world view and the dashboard over it. It routes the frame's input: the UI
    /// takes what lands on it, Tab and Esc go to the dashboard first, and the rest drives the camera and picking.
    /// </summary>
    public sealed class PlayScreen : IScreen
    {
        private readonly SimpiensGame _game;
        private EntityId _lastHovered;
        private float _hoverRefresh;
        private bool _handCursor;
        private bool _swallowLeftUntilRelease;
        private string _lastClockTip;

        public PlayScreen(SimpiensGame game) => _game = game ?? throw new ArgumentNullException(nameof(game));

        /// <summary>The dashboard's views (built with the UI, in <see cref="LoadContent"/>).</summary>
        public DashboardView Dashboard { get; private set; }

        /// <summary>Dynamic scenes over the world: their speech bubbles and box (M3 design D9).</summary>
        public DynamicSceneView Scenes { get; private set; }

        public bool Covers => true;

        public bool AdvancesWorld => true;

        /// <summary>Builds the dashboard's views, once the UI layer is up.</summary>
        /// <summary>Tooltips (Epic UI-Beta B5): a tip beside the cursor over a registered control.</summary>
        public Tooltips Tooltips { get; private set; }

        /// <summary>The key help (Epic UI-Beta B5): F1 shows every binding.</summary>
        public KeyHelpOverlay Help { get; private set; }

        /// <summary>Dismissible dawn digest card (Epic LIFE-2, L6.6, Q10).</summary>
        public MorningCardView MorningCard { get; private set; }

        /// <summary>Day-1 Welcome card explaining indirect control (Epic SHELL, SHL-3, D8).</summary>
        public WelcomeCardView WelcomeCard { get; private set; }

        public void LoadContent()
        {
            Dashboard = new DashboardView(_game.Ui, _game.Session.DashboardModel, _game.Options.DashboardRefreshSeconds, _game.Graphics.Icons, _game.Graphics.Portraits, _game.Options.UiMotion, _game.Options.PlaytestTools);
            _game.Session.DashboardModel.FocusRequested += at => { _game.World.ReleaseCamera(); _game.World.Rig.Pan(at - _game.World.Rig.Position); };
            Scenes = new DynamicSceneView(_game);
            Scenes.LoadContent();
            MorningCard = new MorningCardView(_game.Ui, _game.Session.DashboardModel, () => Dashboard.Refresh());
            WelcomeCard = new WelcomeCardView(_game.Ui, _game.Session.DashboardModel, () => Dashboard.Refresh(), () => _game.HandleWelcomeHideGuide());
            Help = new KeyHelpOverlay(_game.Ui);
            Help.EditRequested += () =>
            {
                _game.OpenPauseMenu();
                _game.OpenSettingsModal(tab: 3);
            };
            // Tooltips (Epic UI-Beta B5): over everything, on the header's and the inspector's buttons
            Tooltips = new Tooltips(_game.Ui);
            Dashboard.Panels.Tips = Tooltips; // the dossier's techniques line (Epic 11, S4.9)
            Dashboard.ContextMenu.Tips = Tooltips;
            Dashboard.MinimapSource = () => (_game.Session.Frames.Current, _game.World.View);
            Dashboard.Refresh();
            var header = Dashboard.Header;
            Tooltips.Register(header.GoldCounter, "Gold in the stall's treasury");
            Tooltips.Register(header.BountiesCounter, "Bounties on the board");
            var stock = Dashboard.Model.Header.Stock;
            for (int i = 0; i < header.StockCounters.Count && i < stock.Count; i++)
                Tooltips.Register(header.StockCounters[i], $"{Simpiens.Presentation.ItemTexts.Of(stock[i].Item).StockWord} in the stall");
            Tooltips.Register(header.MerchantButton.Visual, "The stall: its prices and stock (M)");
            Tooltips.Register(header.BountiesButton.Visual, "The bounty board: post and cancel bounties (B)");
            Tooltips.Register(header.GuildButton.Visual, "The guild roster: members, wages and expeditions (G)");
            Tooltips.Register(header.WorkshopButton.Visual, "Workshops and businesses: stations, shifts and orders (R)");
            Tooltips.Register(header.BuildingsButton.Visual, "Buildings: owners, beauty and decor (H)");
            Tooltips.Register(header.MenuButton.Visual, "Pause menu: save, load, settings and quit (Esc)");
            Tooltips.Register(header.PauseButton.Visual, "Pause or resume the world (Space / P)");
            for (int i = 0; i < header.SpeedButtons.Count; i++)
                Tooltips.Register(header.SpeedButtons[i].Visual, $"Run the world at {Simpiens.Presentation.Dashboard.HeaderModel.SpeedText(i)} ({i + 1})");
            Tooltips.Register(header.TabButton.Visual, "The map or the ledger (Tab / L)");
            Dashboard.MenuRequested += () => _game.OpenPauseMenu();
            _game.Session.DashboardModel.DescentModalRequested += () => _game.OpenDescentModal();
            _game.Session.DashboardModel.HallOfLegendsRequested += () => _game.OpenHallOfLegends();
            Dashboard.PlaySound = id => _game.Audio?.PlayUi(id);
            _game.World.PlaySound = id => _game.Audio?.PlayUi(id);
            Tooltips.Register(Dashboard.Inspector.OpenDossierButton.Visual, "Their dossier: drives, plan, bonds");
            Tooltips.Register(Dashboard.Inspector.FollowButton.Visual, "Follow with the camera, or stop (F / Esc)");
            Tooltips.Register(Dashboard.Panels.FollowButton.Visual, "Follow with the camera, or stop (F / Esc)");
            _game.Ui.Root.Children.Add(Tooltips.Panel);
        }

        private uint _storyEpoch = uint.MaxValue;
        private bool _breachSeen;
        private bool _victorySeen;
        private int _lastFloorIndex;
        private bool _pendingVictoryModal;

        /// <summary>Seeds story tracking to the loaded frame so saves never replay Breach/Descent/Victory cutscenes or modals.</summary>
        internal void SyncStoryState()
        {
            var frame = _game.Session?.Frames?.Current;
            if (frame == null) return;
            _storyEpoch = frame.Epoch;
            _breachSeen = frame.GateBreached;
            _victorySeen = frame.RunVictory;
            _lastFloorIndex = frame.FloorIndex;
            _pendingVictoryModal = false;
        }

        /// <summary>
        /// Tracks Breach, Descent, and Run Victory transitions once per live event (Epic 10 K10.5d, Epic 12 D3.3).
        /// Checks RunVictory before GateBreached so defeating Floor 2's Warden plays Victory, never Floor 1's Breach.
        /// </summary>
        private bool WatchStoryEvents()
        {
            var frame = _game.Session.Frames.Current;
            if (frame == null) return false;
            if (frame.Epoch != _storyEpoch)
            {
                bool initial = _storyEpoch == uint.MaxValue;
                int prevFloor = _lastFloorIndex;
                bool descended = !initial && prevFloor > 0 && frame.FloorIndex > prevFloor;
                _storyEpoch = frame.Epoch;
                _breachSeen = frame.GateBreached;
                _victorySeen = frame.RunVictory;
                _lastFloorIndex = frame.FloorIndex;
                _pendingVictoryModal = false;
                if (descended && _game.Options.StoryScenes)
                {
                    _game.PlayCutscene(Simpiens.Presentation.Cutscenes.StoryScenes.Descent);
                    return true;
                }
                return false;
            }
            if (!_victorySeen && frame.RunVictory)
            {
                _victorySeen = true;
                _breachSeen = true;
                _pendingVictoryModal = true;
                if (_game.Options.StoryScenes)
                {
                    _game.PlayCutscene(Simpiens.Presentation.Cutscenes.StoryScenes.Victory);
                    return true;
                }
            }
            if (_pendingVictoryModal)
            {
                _pendingVictoryModal = false;
                _game.OpenVictoryModal();
                return false;
            }
            if (!_breachSeen && frame.GateBreached && _game.Options.StoryScenes)
            {
                _breachSeen = true;
                _game.PlayCutscene(Simpiens.Presentation.Cutscenes.StoryScenes.Breach);
                return true;
            }
            return false;
        }

        public void Update(float seconds, float cameraSeconds, bool active)
        {
            var ui = _game.Ui;
            if (active && WatchStoryEvents()) return;
            PointerInput pointer = default;
            KeyInput keys = default;
            if (active)
            {
                pointer = _game.CurrentInput.Pointer;
                keys = _game.CurrentInput.Keys;
                pointer.OverUi |= ui.PointerOverUi;
                if (ui.HasKeyboardFocus) keys = default;
                if (_game.AnySharedModalOpen)
                {
                    if (keys.EscapePressed && _game.CloseTopModal())
                        _game.Audio?.PlayUi(Simpiens.Presentation.Audio.SoundId.UiWindowClose);
                    keys = default;
                    pointer = new PointerInput { Position = pointer.Position, OverUi = true };
                }
                if (keys.WallStylePressed) { _game.World.CycleWallStyle(); _game.Audio?.PlayUi(Simpiens.Presentation.Audio.SoundId.UiClick); }
                if (keys.ViewTogglePressed) { _game.World.ToggleView(); _game.Audio?.PlayUi(Simpiens.Presentation.Audio.SoundId.UiClick); }
                if (keys.TimingsPressed) _game.TimingsOverlay?.Toggle();
                if (keys.HelpPressed) { Help?.Toggle((_game.Input as IRawKeySource)?.Bindings); _game.Audio?.PlayUi(Simpiens.Presentation.Audio.SoundId.UiClick); }
                if (keys.DemoCutscenePressed && _game.Options.DemoScenes)
                {
                    _game.PlayCutscene(DemoScenes.Arrival);
                    return;
                }
                if (ui.IsOwner && Dashboard != null)
                {
                    if (keys.TabPressed) { Dashboard.TogglePanels(); _game.Audio?.PlayUi(Simpiens.Presentation.Audio.SoundId.UiClick); }
                    if (keys.OpenMerchantPressed) { Dashboard.Model.ToggleMerchant(); Dashboard.Refresh(); _game.Audio?.PlayUi(Dashboard.Model.Merchant.IsOpen ? Simpiens.Presentation.Audio.SoundId.UiWindowOpen : Simpiens.Presentation.Audio.SoundId.UiWindowClose); }
                    if (keys.OpenBountiesPressed) { Dashboard.Model.ToggleBounties(); Dashboard.Refresh(); _game.Audio?.PlayUi(Dashboard.Model.Bounties.IsOpen ? Simpiens.Presentation.Audio.SoundId.UiWindowOpen : Simpiens.Presentation.Audio.SoundId.UiWindowClose); }
                    if (keys.OpenGuildPressed) { Dashboard.Model.ToggleGuild(); Dashboard.Refresh(); _game.Audio?.PlayUi(Dashboard.Model.Guild.IsOpen ? Simpiens.Presentation.Audio.SoundId.UiWindowOpen : Simpiens.Presentation.Audio.SoundId.UiWindowClose); }
                    if (keys.OpenWorkshopPressed) { Dashboard.Model.ToggleStations(); Dashboard.Refresh(); _game.Audio?.PlayUi(Dashboard.Model.Stations.IsOpen ? Simpiens.Presentation.Audio.SoundId.UiWindowOpen : Simpiens.Presentation.Audio.SoundId.UiWindowClose); }
                    if (keys.OpenBuildingsPressed)
                    {
                        bool wasOpen = Dashboard.Model.Buildings.IsOpen;
                        Dashboard.Model.ToggleBuildings();
                        Dashboard.Refresh();
                        if (Dashboard.Model.Buildings.IsOpen != wasOpen)
                            _game.Audio?.PlayUi(Dashboard.Model.Buildings.IsOpen ? Simpiens.Presentation.Audio.SoundId.DoorWood : Simpiens.Presentation.Audio.SoundId.UiWindowClose);
                    }
                    if (keys.FollowSelectedPressed)
                    {
                        if (Dashboard.Model.SelectedCrawler != default || Dashboard.Model.SelectedCreature != default || Dashboard.Model.CaravanSelected)
                        {
                            Dashboard.Model.ToggleFollow();
                            Dashboard.Refresh();
                            _game.Audio?.PlayUi(Simpiens.Presentation.Audio.SoundId.UiClick);
                        }
                    }
                    if (keys.PausePressed) { Dashboard.Model.Header.TogglePause(); _game.Audio?.PlayUi(Simpiens.Presentation.Audio.SoundId.UiPause); }
                    if (keys.QuickSavePressed && Dashboard.Model.Saves.Available)
                    {
                        Dashboard.Model.Saves.Save();
                        Dashboard.Refresh();
                        _game.Audio?.PlayUi(Simpiens.Presentation.Audio.SoundId.UiClick);
                    }
                    if (keys.QuickLoadPressed && Dashboard.Model.Saves.Available)
                    {
                        if (_game.Session.SaveGame.HasQuickSave) _game.RequestLoadSaveFile(_game.Session.SaveGame.QuickSavePath);
                        else Dashboard.Model.Saves.Report("There is no quick save yet.");
                        Dashboard.Refresh();
                        _game.Audio?.PlayUi(Simpiens.Presentation.Audio.SoundId.UiClick);
                    }
                    if (keys.SpeedKey > 0) { Dashboard.Model.Header.SetSpeedStep(keys.SpeedKey - 1); _game.Audio?.PlayUi(Simpiens.Presentation.Audio.SoundId.UiPause); }
                    if (keys.EscapePressed)
                    {
                        if (WelcomeCard?.Close() == true)
                        {
                            _game.Audio?.PlayUi(Simpiens.Presentation.Audio.SoundId.UiWindowClose);
                            keys.EscapePressed = false;
                        }
                        else if (MorningCard?.Close() == true)
                        {
                            _game.Audio?.PlayUi(Simpiens.Presentation.Audio.SoundId.UiWindowClose);
                            keys.EscapePressed = false;
                        }
                        else if (Help?.Close() == true)
                        {
                            _game.Audio?.PlayUi(Simpiens.Presentation.Audio.SoundId.UiWindowClose);
                            keys.EscapePressed = false;
                        }
                        else if (Dashboard.CloseWindow())
                        {
                            keys.EscapePressed = false; // Esc closes help or a window before it stops the camera
                        }
                        else if (!_game.Session.Selection.Following && _game.World.DirectedAt == default)
                        {
                            _game.OpenPauseMenu();
                            keys.EscapePressed = false;
                        }
                    }
                }
            }

            // Clicking outside an open map context menu closes it and consumes the click so it cannot click through onto the map.
            if (active && ui.IsOwner && Dashboard != null)
            {
                if (Dashboard.Model.ContextMenu.IsOpen && !pointer.OverUi && pointer.Left)
                {
                    Dashboard.Model.ContextMenu.Close();
                    Dashboard.Refresh();
                    _swallowLeftUntilRelease = true;
                }
                if (_swallowLeftUntilRelease)
                {
                    if (!pointer.Left) _swallowLeftUntilRelease = false;
                    else pointer.Left = false;
                }
            }
            else
            {
                _swallowLeftUntilRelease = false;
            }

            var viewport = _game.GraphicsDevice.Viewport;
            FitPortraits((int)MathF.Round(viewport.Height / MathF.Max(1f, ui.Scale)));
            _game.World.Update(cameraSeconds, viewport.Width, viewport.Height, pointer, keys, active);
            if (ui.IsOwner)
            {
                if (active && Dashboard != null)
                {
                    var last = _game.World.LastInput;
                    if (last.RightClicked && !Dashboard.Model.PanelsVisible)
                    {
                        Simpiens.Presentation.WorldPicker.TryPick(_game.World.Scene.Items, _game.World.View, last.RightClickScreen, out var picked);
                        Dashboard.Model.ContextMenu.OpenAt(last.RightClickScreen, last.RightClickWorld, picked, _game.Session.Frames.Current, _game.Session.Selection.Following);
                        Dashboard.Refresh();
                    }
                }
                UpdateWorldHover(seconds, active);
            }
            if (ui.IsOwner) Scenes?.Update(seconds, cameraSeconds, keys);
            if (ui.IsOwner && Dashboard != null) Dashboard.ContextMenu.UiScale = ui.Scale;
            if (ui.IsOwner) Dashboard?.Update(seconds);
            if (ui.IsOwner && Dashboard != null)
            {
                if (_game.Options.PauseOnCrisis && !_game.Session.Paused && Dashboard.Model.Alerts.NewlyTriggeredCrisis is Simpiens.Presentation.Dashboard.AlertItem crisis)
                {
                    Dashboard.Model.Alerts.ConsumeTriggeredCrisis();
                    Dashboard.Model.Header.CrisisPauseReason = crisis.Title;
                    _game.Session.HostCommands.Enqueue(HostCommand.Pause);
                    _game.Audio?.PlayUi(Simpiens.Presentation.Audio.SoundId.UiAlert);
                    Dashboard.Refresh();
                }
                else
                {
                    // Drain stale crisis triggers when PauseOnCrisis is disabled so toggling it on later doesn't immediately pause on old alerts
                    Dashboard.Model.Alerts.ConsumeTriggeredCrisis();
                }
            }
            if (ui.IsOwner) MorningCard?.Bind();
            if (ui.IsOwner) WelcomeCard?.Bind();
            if (ui.IsOwner && Dashboard != null)
            {
                string clockTip = Dashboard.Model.Header.ClockTip;
                if (!string.Equals(clockTip, _lastClockTip, StringComparison.Ordinal))
                {
                    _lastClockTip = clockTip;
                    Tooltips?.Register(Dashboard.Header.ClockBox, string.IsNullOrEmpty(clockTip) ? null : clockTip);
                }
            }
            if (ui.IsOwner) Tooltips?.Update(seconds, viewport.Width, viewport.Height); // real time: a tip shows paused too
        }

        /// <summary>Restores the default pointer cursor when another screen covers PlayScreen (e.g., hard cutscene).</summary>
        internal void ResetCursor()
        {
            if (_handCursor)
            {
                _handCursor = false;
                Mouse.SetCursor(MouseCursor.Arrow);
            }
            if (_lastHovered != default)
            {
                _lastHovered = default;
                _hoverRefresh = 0f;
                Tooltips?.SetWorldTip(default, null);
            }
            Tooltips?.Hide();
        }

        private void UpdateWorldHover(float seconds, bool active)
        {
            var hovered = active && Dashboard != null && !Dashboard.Model.PanelsVisible && !Dashboard.Model.ContextMenu.IsOpen
                ? _game.World.HoveredEntity
                : default;
            bool wantHand = active && hovered != default;
            if (wantHand != _handCursor)
            {
                _handCursor = wantHand;
                Mouse.SetCursor(wantHand ? MouseCursor.Hand : MouseCursor.Arrow);
            }
            if (hovered == default)
            {
                if (_lastHovered != default)
                {
                    _lastHovered = default;
                    _hoverRefresh = 0f;
                    Tooltips?.SetWorldTip(default, null);
                }
                return;
            }
            _hoverRefresh += seconds;
            if (hovered != _lastHovered || _hoverRefresh >= 0.25f)
            {
                _lastHovered = hovered;
                _hoverRefresh = 0f;
                string tip = Simpiens.Presentation.Dashboard.MapHoverTexts.Describe(
                    Dashboard.Model.Context, _game.Session.Frames.Current, hovered, Dashboard.Model.Moods);
                Tooltips?.SetWorldTip(hovered, tip);
            }
        }

        public void Draw(int width, int height) => _game.World.Draw(width, height, _game.RenderDestination);

        /// <summary>Portraits grow with the window in whole steps: a new step re-bakes them and lays the dossier, the inspector and who is in the sector out for it.</summary>
        private void FitPortraits(int windowHeight)
        {
            var portraits = _game.Graphics?.Portraits;
            if (portraits == null) return;
            portraits.Fit(windowHeight);
            if (Dashboard == null) return;
            Dashboard.Panels.Fit(portraits.Size); // nothing to do unless the size changed
            Dashboard.Panels.FitFaces(portraits.ScaledFaceSize);
            Dashboard.Inspector.Fit(portraits.Size);
        }
    }
}
