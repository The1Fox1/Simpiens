using System;
using Gum.Converters;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.GueDeriving;
using RenderingLibrary.Graphics;
using Simpiens.Client.Ui;
using Simpiens.Presentation.Art;
using Simpiens.Presentation.Dashboard;

namespace Simpiens.Client
{
    /// <summary>
    /// Full Pause Menu modal on <see cref="ScreenStack"/> (Epic SHELL, SHL-2, D6/D7):
    /// pauses the simulation (<see cref="AdvancesWorld"/> = false), provides session actions (Resume, Save, Load,
    /// Settings, Key Help, Quit to Title, Quit to Desktop), and warns before quitting with unsaved progress.
    /// </summary>
    public sealed class PauseMenuScreen : IScreen
    {
        public const float CardWidth = 320f;
        private const float Inner = CardWidth - 2f * Window.Padding;
        private const float ButtonHeight = 32f;

        private enum PendingQuit : byte { None, Title, Desktop }

        private readonly SimpiensGame _game;
        private ContainerRuntime _root, _frame, _quitConfirm;
        private TextRuntime _subtitle, _quitConfirmText, _statusText;
        private KeyHelpOverlay _help;
        private PendingQuit _pendingQuit;
        private bool _waitingForSaveAndQuit;

        public PauseMenuScreen(SimpiensGame game)
        {
            _game = game ?? throw new ArgumentNullException(nameof(game));
        }

        public bool Covers => false;
        public bool AdvancesWorld => false;

        public ContainerRuntime Root => _root;
        public Button ResumeButton { get; private set; }
        public Button HallOfLegendsButton { get; private set; }
        public Button SaveGameButton { get; private set; }
        public Button LoadGameButton { get; private set; }
        public Button SettingsButton { get; private set; }
        public Button KeyHelpButton { get; private set; }
        public Button QuitToTitleButton { get; private set; }
        public Button QuitToDesktopButton { get; private set; }
        public Button SaveAndQuitButton { get; private set; }
        public Button QuitWithoutSavingButton { get; private set; }
        public Button CancelQuitButton { get; private set; }
        public KeyHelpOverlay Help => _help;
        public bool IsOpen => _root != null && _root.Visible;
        public bool QuitConfirmPending => _pendingQuit != PendingQuit.None;

        public void LoadContent()
        {
            _root = new ContainerRuntime
            {
                Name = "pause-menu-screen",
                WidthUnits = DimensionUnitType.RelativeToParent,
                HeightUnits = DimensionUnitType.RelativeToParent,
                Width = 0f,
                Height = 0f,
                HasEvents = true,
                Visible = false,
            };
            UiParts.AddFill(_root, new Microsoft.Xna.Framework.Color(12, 9, 7, 152));

            _frame = new ContainerRuntime
            {
                Width = CardWidth,
                HeightUnits = DimensionUnitType.RelativeToChildren,
                Height = Window.Padding,
                XUnits = GeneralUnitType.PixelsFromMiddle,
                XOrigin = HorizontalAlignment.Center,
                YUnits = GeneralUnitType.PixelsFromMiddle,
                YOrigin = VerticalAlignment.Center,
                HasEvents = true,
            };
            _frame.Children.Add(new RectangleRuntime
            {
                IsFilled = true,
                StrokeWidth = 0,
                FillColor = new Microsoft.Xna.Framework.Color(0, 0, 0, 118),
                WidthUnits = DimensionUnitType.RelativeToParent,
                HeightUnits = DimensionUnitType.RelativeToParent,
                Width = 0f,
                Height = 0f,
                X = 4f,
                Y = 4f,
            });
            UiParts.AddKitFill(_frame, UiKit.FrameIron, UiKit.FrameCorner, UiStyle.Panel);

            var column = UiParts.Column(6f);
            column.X = Window.Padding;
            column.Y = Window.Padding;
            column.WidthUnits = DimensionUnitType.Absolute;
            column.Width = Inner;

            var header = UiParts.TopRow(8f);
            var lantern = UiParts.Glyph(UiKit.Lantern, UiStyle.Accent);
            UiParts.CentreVertically(lantern);
            header.Children.Add(lantern);
            var titles = UiParts.Column(1f);
            titles.Children.Add(UiParts.Text("PAUSED", UiStyle.TextTitle, UiText.Title));
            _subtitle = UiParts.Text("Outpost · Day 1 · 06:00", UiStyle.TextSecondary, UiText.Small);
            titles.Children.Add(_subtitle);
            header.Children.Add(titles);
            column.Children.Add(header);
            column.Children.Add(Ui.Window.Gap(4f));
            column.Children.Add(Ui.Window.Rule());
            column.Children.Add(Ui.Window.Gap(6f));

            ResumeButton = UiParts.PrimaryButton("Resume", Inner, ButtonHeight, UiText.StatusBold);
            ResumeButton.Click += (_, _) => _game.ClosePauseMenu();
            column.Children.Add(ResumeButton.Visual);

            HallOfLegendsButton = UiParts.Button("Hall of Legends", Inner, ButtonHeight, UiText.StatusBold);
            HallOfLegendsButton.Click += (_, _) => _game.OpenHallOfLegends();
            column.Children.Add(HallOfLegendsButton.Visual);

            SaveGameButton = UiParts.Button("Save Game", Inner, ButtonHeight, UiText.StatusBold);
            SaveGameButton.Click += (_, _) => _game.OpenSaveLoadModal(SaveLoadMode.Save);
            column.Children.Add(SaveGameButton.Visual);

            LoadGameButton = UiParts.Button("Load Game", Inner, ButtonHeight, UiText.StatusBold);
            LoadGameButton.Click += (_, _) => _game.OpenSaveLoadModal(SaveLoadMode.Load);
            column.Children.Add(LoadGameButton.Visual);

            SettingsButton = UiParts.Button("Settings", Inner, ButtonHeight, UiText.StatusBold);
            SettingsButton.Click += (_, _) => _game.OpenSettingsModal();
            column.Children.Add(SettingsButton.Visual);

            KeyHelpButton = UiParts.Button("Key Help (F1)", Inner, ButtonHeight, UiText.StatusBold);
            KeyHelpButton.Click += (_, _) =>
            {
                _help.Toggle((_game.Input as IRawKeySource)?.Bindings);
                _game.Audio?.PlayUi(Simpiens.Presentation.Audio.SoundId.UiClick);
            };
            column.Children.Add(KeyHelpButton.Visual);

            column.Children.Add(Ui.Window.Gap(4f));
            column.Children.Add(Ui.Window.Rule());
            column.Children.Add(Ui.Window.Gap(4f));

            QuitToTitleButton = UiParts.Button("Quit to Title", Inner, ButtonHeight, UiText.StatusBold);
            QuitToTitleButton.Click += (_, _) => RequestQuit(PendingQuit.Title);
            column.Children.Add(QuitToTitleButton.Visual);

            QuitToDesktopButton = UiParts.Button("Quit to Desktop", Inner, ButtonHeight, UiText.StatusBold);
            QuitToDesktopButton.Click += (_, _) => RequestQuit(PendingQuit.Desktop);
            column.Children.Add(QuitToDesktopButton.Visual);

            _quitConfirm = UiParts.Column(6f);
            _quitConfirm.WidthUnits = DimensionUnitType.Absolute;
            _quitConfirm.Width = Inner;
            _quitConfirm.Visible = false;
            _quitConfirm.Children.Add(Ui.Window.Gap(4f));
            _quitConfirm.Children.Add(Ui.Window.Rule());
            _quitConfirmText = UiParts.Text("Unsaved progress will be lost.", UiStyle.Warning, UiText.SmallBold);
            _quitConfirmText.WidthUnits = DimensionUnitType.Absolute;
            _quitConfirmText.Width = Inner;
            _quitConfirm.Children.Add(_quitConfirmText);
            SaveAndQuitButton = UiParts.PrimaryButton("Save & Quit", Inner, 30f, UiText.SmallBold);
            SaveAndQuitButton.Click += (_, _) => StartSaveAndQuit();
            _quitConfirm.Children.Add(SaveAndQuitButton.Visual);
            var bottomRow = UiParts.TopRow(6f);
            QuitWithoutSavingButton = UiParts.Button("Quit Without Saving", Inner - 88f, 28f, UiText.SmallBold);
            QuitWithoutSavingButton.Click += (_, _) => ExecuteQuit(_pendingQuit);
            CancelQuitButton = UiParts.Button("Cancel", 82f, 28f, UiText.SmallBold);
            CancelQuitButton.Click += (_, _) => CancelQuit();
            bottomRow.Children.Add(QuitWithoutSavingButton.Visual);
            bottomRow.Children.Add(CancelQuitButton.Visual);
            _quitConfirm.Children.Add(bottomRow);
            column.Children.Add(_quitConfirm);

            _statusText = UiParts.Text(string.Empty, UiStyle.TextSecondary, UiText.Small);
            _statusText.WidthUnits = DimensionUnitType.Absolute;
            _statusText.Width = Inner;
            column.Children.Add(_statusText);
            column.Children.Add(Ui.Window.Gap(2f));

            _frame.Children.Add(column);
            _root.Children.Add(_frame);

            _help = new KeyHelpOverlay(null);
            _help.EditRequested += () => _game.OpenSettingsModal(tab: 3);
            _root.Children.Add(_help.Root);
            _game.Ui.Root.Children.Add(_root);
        }

        public void Open()
        {
            if (_root == null) LoadContent();
            CancelQuit();
            _waitingForSaveAndQuit = false;
            _help.Close();
            _frame.Visible = true;
            RefreshHeader();
            UiParts.SetText(_statusText, _game.Session.DashboardModel.Saves.Status);
            _root.Visible = true;
            _root.UpdateLayout();
        }

        public void Close()
        {
            CancelQuit();
            _waitingForSaveAndQuit = false;
            _help.Close();
            _root.Visible = false;
        }

        public void Update(float seconds, float cameraSeconds, bool active)
        {
            // Hide the Pause card behind any opened shared modal or Key Help so two stone frames never visually clash
            bool hideBehindModal = _game.AnySharedModalOpen || _help.Shown;
            if (_frame.Visible == hideBehindModal) _frame.Visible = !hideBehindModal;

            if (_waitingForSaveAndQuit)
            {
                _game.Session.DashboardModel.Saves.Poll();
                if (_game.Session.HostCommands.Count == 0 && !_game.Session.DashboardModel.Saves.IsSaving)
                {
                    var target = _pendingQuit;
                    _waitingForSaveAndQuit = false;
                    if (_game.Session.DashboardModel.Saves.LastSaveSucceeded)
                    {
                        CancelQuit();
                        ExecuteQuit(target);
                    }
                    else
                    {
                        string msg = string.IsNullOrWhiteSpace(_game.Session.DashboardModel.Saves.Status)
                            ? "Save failed; quit cancelled."
                            : _game.Session.DashboardModel.Saves.Status;
                        UiParts.SetText(_statusText, msg);
                        _statusText.Color = UiStyle.Danger;
                    }
                }
                return;
            }

            if (active)
            {
                var keys = _game.CurrentInput.Keys;
                if (!_game.Ui.HasKeyboardFocus)
                {
                    if (keys.HelpPressed)
                    {
                        _help.Toggle((_game.Input as IRawKeySource)?.Bindings);
                        _game.Audio?.PlayUi(Simpiens.Presentation.Audio.SoundId.UiClick);
                    }
                    if (keys.EscapePressed)
                    {
                        if (_game.CloseTopModal())
                        {
                            _game.Audio?.PlayUi(Simpiens.Presentation.Audio.SoundId.UiWindowClose);
                        }
                        else if (_help.Close())
                        {
                            _game.Audio?.PlayUi(Simpiens.Presentation.Audio.SoundId.UiWindowClose);
                        }
                        else if (QuitConfirmPending)
                        {
                            CancelQuit();
                            _game.Audio?.PlayUi(Simpiens.Presentation.Audio.SoundId.UiClick);
                        }
                        else
                        {
                            _game.ClosePauseMenu();
                        }
                    }
                }
            }

            UiParts.SetText(_statusText, _game.Session.DashboardModel.Saves.Status);
            RefreshHeader();
        }

        public void Draw(int width, int height) { }

        private void RefreshHeader()
        {
            string outpost = _game.Session.OutpostName;
            string clock = OutpostClock.Text(_game.Session.Simulation.Clock.CurrentTick);
            UiParts.SetText(_subtitle, $"{outpost} · {clock}");
        }

        private void RequestQuit(PendingQuit target)
        {
            if (!_game.Session.HasUnsavedProgress)
            {
                ExecuteQuit(target);
                return;
            }
            _pendingQuit = target;
            UiParts.SetText(_quitConfirmText, target == PendingQuit.Title
                ? "Unsaved progress! Return to title?"
                : "Unsaved progress! Quit to desktop?");
            _quitConfirm.Visible = true;
            _root.UpdateLayout();
        }

        private void CancelQuit()
        {
            _pendingQuit = PendingQuit.None;
            _quitConfirm.Visible = false;
        }

        private void StartSaveAndQuit()
        {
            var target = _pendingQuit;
            if (target == PendingQuit.None) return;
            _waitingForSaveAndQuit = true;
            UiParts.SetText(_statusText, "Saving...");
            _game.Session.DashboardModel.Saves.Save();
        }

        private void ExecuteQuit(PendingQuit target)
        {
            CancelQuit();
            if (target == PendingQuit.Title) _game.RequestReturnToTitle();
            else if (target == PendingQuit.Desktop) _game.RequestExit();
        }
    }
}
