using System;
using System.Collections.Generic;
using Gum.Converters;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.GueDeriving;
using Microsoft.Xna.Framework.Input;
using RenderingLibrary.Graphics;
using Simpiens.Presentation;
using Simpiens.Presentation.Art;
using Simpiens.Presentation.Audio;
using static System.FormattableString;

namespace Simpiens.Client.Ui
{
    /// <summary>
    /// 4-tab Settings modal (Epic SHELL, SHL-3, D7/D9/D10/D11):
    /// Display (window size, fullscreen, UI scale, snap zoom, UI motion),
    /// Audio (4 mix sliders, mute, mute unfocused),
    /// Gameplay (pan speed, edge scroll, autosave cadence, pause on crisis, objectives guide, morning card),
    /// Controls (paginated dual-slot key rebinding with conflict reassignment, Escape cancel, and Reset to Defaults).
    /// </summary>
    public sealed class SettingsModal
    {
        public const float Width = 560f;
        public const int ControlsRowsPerPage = 7;
        private const float Inner = Width - 2f * Window.Padding;
        private const float Gap = 6f;

        private sealed class BindRow
        {
            public ContainerRuntime Root;
            public TextRuntime Label;
            public Button PrimaryButton;
            public Button SecondaryButton;
            public Button ClearButton;
            public InputAction Action;
        }

        private readonly ContainerRuntime _displayPage, _audioPage, _gameplayPage, _controlsPage;
        private readonly TextRuntime _masterPct, _ambientPct, _sfxPct, _uiPct, _uiScaleNote, _panSpeedPct, _controlsNotice, _controlsPageText;
        private readonly List<BindRow> _bindRows = new List<BindRow>(ControlsRowsPerPage);
        private readonly List<InputAction> _rebindActions = new List<InputAction>(24);
        private bool _bindingAudio, _audioBoundOnce, _bindingGameplay;
        private AudioSettings _boundAudio = AudioSettings.Default;
        private int _windowWidth, _windowHeight, _controlsPageIndex;
        private bool _fullScreen, _snapZoom = true, _uiMotion = true, _muteUnfocused = true;
        private bool _edgeScroll, _pauseOnCrisis = true, _objectivesGuide = true, _morningCard = true;
        private AutosaveCadence _autosave = AutosaveCadence.DailyDawn;
        private int _panSpeedPercent = 100;
        private int _requestedScalePercent = 100, _appliedScalePercent = 100;
        private KeyBindings _bindings;
        private InputAction? _capturingAction;
        private int _capturingSlot;

        public SettingsModal(UiLayer ui, bool includeDebugActions = false)
        {
            Window = new Window("settings-modal", "SETTINGS", "Display, audio, gameplay and controls", Width, UiKit.FrameIron, UiKit.Menu, fullScreenVeil: true);
            Window.CloseButton.Click += (_, _) => Close();

            PopulateRebindActions(includeDebugActions);

            var body = Window.Body;
            var tabs = UiParts.TopRow(Gap);
            float tabW = (Inner - Gap * 3f) / 4f;
            DisplayTab = UiParts.Button("Display", tabW, 28f, UiText.StatusBold);
            AudioTab = UiParts.Button("Audio", tabW, 28f, UiText.StatusBold);
            GameplayTab = UiParts.Button("Gameplay", tabW, 28f, UiText.StatusBold);
            ControlsTab = UiParts.Button("Controls", tabW, 28f, UiText.StatusBold);
            DisplayTab.Click += (_, _) => SelectTab(0);
            AudioTab.Click += (_, _) => SelectTab(1);
            GameplayTab.Click += (_, _) => SelectTab(2);
            ControlsTab.Click += (_, _) => SelectTab(3);
            tabs.Children.Add(DisplayTab.Visual);
            tabs.Children.Add(AudioTab.Visual);
            tabs.Children.Add(GameplayTab.Visual);
            tabs.Children.Add(ControlsTab.Visual);
            body.Children.Add(tabs);
            body.Children.Add(Ui.Window.Gap(10f));
            body.Children.Add(Ui.Window.Rule());
            body.Children.Add(Ui.Window.Gap(12f));

            // ── Display page (0) ─────────────────────────────────────────
            _displayPage = UiParts.Column(8f);
            _displayPage.WidthUnits = DimensionUnitType.Absolute;
            _displayPage.Width = Inner;
            _displayPage.Children.Add(Ui.Window.SubHeader("WINDOW SIZE"));
            var sizeRow = UiParts.TopRow(Gap);
            float pipW = (Inner - Gap * (WindowSizes.All.Length - 1)) / WindowSizes.All.Length;
            var sizeButtons = new Button[WindowSizes.All.Length];
            for (int i = 0; i < sizeButtons.Length; i++)
            {
                var size = WindowSizes.All[i];
                sizeButtons[i] = UiParts.Button(WindowSizes.Text(size), pipW, 30f, UiText.SmallBold);
                sizeButtons[i].Click += (_, _) => WindowSizeRequested?.Invoke(size.X, size.Y);
                sizeRow.Children.Add(sizeButtons[i].Visual);
            }
            WindowSizeButtons = sizeButtons;
            _displayPage.Children.Add(sizeRow);
            FullScreenButton = UiParts.Button("Full screen", Inner, 30f, UiText.SmallBold);
            FullScreenButton.Click += (_, _) => FullScreenRequested?.Invoke(!_fullScreen);
            _displayPage.Children.Add(FullScreenButton.Visual);

            _displayPage.Children.Add(Ui.Window.Gap(4f));
            _displayPage.Children.Add(Ui.Window.SubHeader("UI SCALE"));
            var scaleRow = UiParts.TopRow(Gap);
            float scaleW = (Inner - Gap * (ClientSettings.UiScalePresets.Length - 1)) / ClientSettings.UiScalePresets.Length;
            var scaleButtons = new Button[ClientSettings.UiScalePresets.Length];
            for (int i = 0; i < scaleButtons.Length; i++)
            {
                int preset = ClientSettings.UiScalePresets[i];
                scaleButtons[i] = UiParts.Button(Invariant($"{preset}%"), scaleW, 28f, UiText.SmallBold);
                scaleButtons[i].Click += (_, _) => UiScaleRequested?.Invoke(preset);
                scaleRow.Children.Add(scaleButtons[i].Visual);
            }
            UiScaleButtons = scaleButtons;
            _displayPage.Children.Add(scaleRow);
            _uiScaleNote = UiParts.Text(string.Empty, UiStyle.TextMuted, UiText.Small);
            _displayPage.Children.Add(_uiScaleNote);

            _displayPage.Children.Add(Ui.Window.Gap(4f));
            _displayPage.Children.Add(Ui.Window.SubHeader("RENDERING"));
            var renderRow = UiParts.TopRow(Gap);
            float halfW = (Inner - Gap) * 0.5f;
            SnapZoomButton = UiParts.Button("Crisp pixel zoom: On", halfW, 30f, UiText.SmallBold);
            SnapZoomButton.Click += (_, _) => SnapZoomToggled?.Invoke(!_snapZoom);
            UiMotionButton = UiParts.Button("UI motion: On", halfW, 30f, UiText.SmallBold);
            UiMotionButton.Click += (_, _) => UiMotionToggled?.Invoke(!_uiMotion);
            renderRow.Children.Add(SnapZoomButton.Visual);
            renderRow.Children.Add(UiMotionButton.Visual);
            _displayPage.Children.Add(renderRow);
            body.Children.Add(_displayPage);

            // ── Audio page (1) ───────────────────────────────────────────
            _audioPage = UiParts.Column(8f);
            _audioPage.WidthUnits = DimensionUnitType.Absolute;
            _audioPage.Width = Inner;
            _audioPage.Visible = false;
            _audioPage.Children.Add(Ui.Window.SubHeader("AUDIO MIX"));
            MasterVolumeSlider = SliderRow("Master", _boundAudio.Master, out _masterPct, _audioPage, v =>
            {
                if (!_bindingAudio) AudioSettingsChanged?.Invoke(ReadAudioSettings(toggleMute: false));
            });
            AmbientVolumeSlider = SliderRow("Ambient", _boundAudio.Ambient, out _ambientPct, _audioPage, v =>
            {
                if (!_bindingAudio) AudioSettingsChanged?.Invoke(ReadAudioSettings(toggleMute: false));
            });
            SfxVolumeSlider = SliderRow("SFX", _boundAudio.Sfx, out _sfxPct, _audioPage, v =>
            {
                if (!_bindingAudio) AudioSettingsChanged?.Invoke(ReadAudioSettings(toggleMute: false));
            });
            UiVolumeSlider = SliderRow("UI", _boundAudio.Ui, out _uiPct, _audioPage, v =>
            {
                if (!_bindingAudio) AudioSettingsChanged?.Invoke(ReadAudioSettings(toggleMute: false));
            });
            _audioPage.Children.Add(Ui.Window.Gap(4f));
            var audioToggles = UiParts.TopRow(Gap);
            MuteAudioButton = UiParts.Button("Mute audio (F8)", halfW, 30f, UiText.SmallBold);
            MuteAudioButton.Click += (_, _) =>
            {
                if (!_bindingAudio) AudioSettingsChanged?.Invoke(ReadAudioSettings(toggleMute: true));
            };
            MuteUnfocusedButton = UiParts.Button("Mute unfocused: On", halfW, 30f, UiText.SmallBold);
            MuteUnfocusedButton.Click += (_, _) =>
            {
                if (_bindingAudio) return;
                var next = ReadAudioSettings(toggleMute: false);
                next.MuteWhenUnfocused = !_muteUnfocused;
                AudioSettingsChanged?.Invoke(next);
            };
            audioToggles.Children.Add(MuteAudioButton.Visual);
            audioToggles.Children.Add(MuteUnfocusedButton.Visual);
            _audioPage.Children.Add(audioToggles);
            body.Children.Add(_audioPage);

            // ── Gameplay page (2) ────────────────────────────────────────
            _gameplayPage = UiParts.Column(8f);
            _gameplayPage.WidthUnits = DimensionUnitType.Absolute;
            _gameplayPage.Width = Inner;
            _gameplayPage.Visible = false;
            _gameplayPage.Children.Add(Ui.Window.SubHeader("CAMERA & AUTOMATION"));
            CameraPanSpeedSlider = SliderRow("Pan speed", _panSpeedPercent, 50, 200, 10, out _panSpeedPct, _gameplayPage, v =>
            {
                if (!_bindingGameplay) CameraPanSpeedChanged?.Invoke(v);
            });
            var camRow = UiParts.TopRow(Gap);
            EdgeScrollButton = UiParts.Button("Edge scroll: Off", halfW, 30f, UiText.SmallBold);
            EdgeScrollButton.Click += (_, _) => EdgeScrollToggled?.Invoke(!_edgeScroll);
            PauseOnCrisisButton = UiParts.Button("Pause on crisis: On", halfW, 30f, UiText.SmallBold);
            PauseOnCrisisButton.Click += (_, _) => PauseOnCrisisToggled?.Invoke(!_pauseOnCrisis);
            camRow.Children.Add(EdgeScrollButton.Visual);
            camRow.Children.Add(PauseOnCrisisButton.Visual);
            _gameplayPage.Children.Add(camRow);

            AutosaveButton = UiParts.Button("Autosave: Daily Dawn", Inner, 30f, UiText.SmallBold);
            AutosaveButton.Click += (_, _) =>
            {
                var next = (AutosaveCadence)(((int)_autosave + 1) % 4);
                AutosaveChanged?.Invoke(next);
            };
            _gameplayPage.Children.Add(AutosaveButton.Visual);

            _gameplayPage.Children.Add(Ui.Window.Gap(4f));
            _gameplayPage.Children.Add(Ui.Window.SubHeader("GUIDANCE & DIGESTS"));
            var guideRow = UiParts.TopRow(Gap);
            ObjectivesGuideButton = UiParts.Button("Objectives guide: On", halfW, 30f, UiText.SmallBold);
            ObjectivesGuideButton.Click += (_, _) => ObjectivesGuideToggled?.Invoke(!_objectivesGuide);
            MorningCardButton = UiParts.Button("Dawn morning card: On", halfW, 30f, UiText.SmallBold);
            MorningCardButton.Click += (_, _) => MorningCardToggled?.Invoke(!_morningCard);
            guideRow.Children.Add(ObjectivesGuideButton.Visual);
            guideRow.Children.Add(MorningCardButton.Visual);
            _gameplayPage.Children.Add(guideRow);
            body.Children.Add(_gameplayPage);

            // ── Controls page (3) ────────────────────────────────────────
            _controlsPage = UiParts.Column(6f);
            _controlsPage.WidthUnits = DimensionUnitType.Absolute;
            _controlsPage.Width = Inner;
            _controlsPage.Visible = false;
            var headerRow = new ContainerRuntime { WidthUnits = DimensionUnitType.Absolute, Width = Inner, Height = 18f };
            headerRow.Children.Add(UiParts.Text("ACTION", UiStyle.TextMuted, UiText.Badge));
            var pLbl = UiParts.Text("PRIMARY", UiStyle.TextMuted, UiText.Badge);
            pLbl.X = 240f;
            headerRow.Children.Add(pLbl);
            var sLbl = UiParts.Text("SECONDARY", UiStyle.TextMuted, UiText.Badge);
            sLbl.X = 368f;
            headerRow.Children.Add(sLbl);
            _controlsPage.Children.Add(headerRow);

            for (int i = 0; i < ControlsRowsPerPage; i++)
            {
                var row = BuildBindRow(i);
                _bindRows.Add(row);
                _controlsPage.Children.Add(row.Root);
            }

            var pageRow = new ContainerRuntime { WidthUnits = DimensionUnitType.Absolute, Width = Inner, Height = 26f };
            ControlsPrevButton = UiParts.Button("Prev", 70f, 24f, UiText.SmallBold);
            ControlsPrevButton.Click += (_, _) =>
            {
                if (_controlsPageIndex > 0)
                {
                    CancelKeyCapture();
                    _controlsPageIndex--;
                    RefreshControls();
                    if (Window.IsShown) { Window.Veil.UpdateLayout(); Window.SnapToPixels(); }
                }
            };
            pageRow.Children.Add(ControlsPrevButton.Visual);
            _controlsPageText = UiParts.Text("Page 1 / 1", UiStyle.TextSecondary, UiText.Small);
            _controlsPageText.XUnits = GeneralUnitType.PixelsFromMiddle;
            _controlsPageText.XOrigin = HorizontalAlignment.Center;
            UiParts.CentreVertically(_controlsPageText);
            pageRow.Children.Add(_controlsPageText);
            ControlsNextButton = UiParts.Button("Next", 70f, 24f, UiText.SmallBold);
            ControlsNextButton.Visual.XUnits = GeneralUnitType.PixelsFromLarge;
            ControlsNextButton.Visual.XOrigin = HorizontalAlignment.Right;
            ControlsNextButton.Click += (_, _) =>
            {
                CancelKeyCapture();
                _controlsPageIndex++;
                RefreshControls();
                if (Window.IsShown) { Window.Veil.UpdateLayout(); Window.SnapToPixels(); }
            };
            pageRow.Children.Add(ControlsNextButton.Visual);
            _controlsPage.Children.Add(pageRow);

            var ctrlFooter = new ContainerRuntime { WidthUnits = DimensionUnitType.Absolute, Width = Inner, Height = 28f };
            _controlsNotice = UiParts.Text("Click a slot to rebind. Esc cancels.", UiStyle.TextSecondary, UiText.Small);
            UiParts.CentreVertically(_controlsNotice);
            ctrlFooter.Children.Add(_controlsNotice);
            ResetControlsButton = UiParts.Button("Reset to Defaults", 138f, 26f, UiText.SmallBold);
            ResetControlsButton.Visual.XUnits = GeneralUnitType.PixelsFromLarge;
            ResetControlsButton.Visual.XOrigin = HorizontalAlignment.Right;
            UiParts.CentreVertically(ResetControlsButton.Visual);
            ResetControlsButton.Click += (_, _) =>
            {
                CancelKeyCapture();
                if (_bindings == null) return;
                _bindings.ResetToDefaults();
                UiParts.SetText(_controlsNotice, "Controls reset to defaults.");
                RefreshControls();
                KeyBindingsChanged?.Invoke(_bindings);
            };
            ctrlFooter.Children.Add(ResetControlsButton.Visual);
            _controlsPage.Children.Add(ctrlFooter);
            body.Children.Add(_controlsPage);

            // ── Shared Footer ────────────────────────────────────────────
            body.Children.Add(Ui.Window.Gap(12f));
            body.Children.Add(Ui.Window.Rule());
            body.Children.Add(Ui.Window.Gap(10f));
            var footer = new ContainerRuntime { WidthUnits = DimensionUnitType.Absolute, Width = Inner, Height = 30f };
            DoneButton = UiParts.PrimaryButton("Done", 104f, 30f, UiText.StatusBold);
            DoneButton.Visual.XUnits = GeneralUnitType.PixelsFromLarge;
            DoneButton.Visual.XOrigin = HorizontalAlignment.Right;
            DoneButton.Click += (_, _) => Close();
            footer.Children.Add(DoneButton.Visual);
            body.Children.Add(footer);
            body.Children.Add(Ui.Window.Gap(4f));

            SelectTab(0);
            ui?.Root.Children.Add(Window.Veil);
        }

        public Window Window { get; }
        public Button DisplayTab { get; }
        public Button AudioTab { get; }
        public Button GameplayTab { get; }
        public Button ControlsTab { get; }
        public Button DoneButton { get; }

        // Display
        public IReadOnlyList<Button> WindowSizeButtons { get; }
        public Button FullScreenButton { get; }
        public IReadOnlyList<Button> UiScaleButtons { get; }
        public Button SnapZoomButton { get; }
        public Button UiMotionButton { get; }
        public string UiScaleNoteText => _uiScaleNote.Text;

        // Audio
        public Slider MasterVolumeSlider { get; }
        public Slider AmbientVolumeSlider { get; }
        public Slider SfxVolumeSlider { get; }
        public Slider UiVolumeSlider { get; }
        public Button MuteAudioButton { get; }
        public Button MuteUnfocusedButton { get; }

        // Gameplay
        public Slider CameraPanSpeedSlider { get; }
        public Button EdgeScrollButton { get; }
        public Button PauseOnCrisisButton { get; }
        public Button AutosaveButton { get; }
        public Button ObjectivesGuideButton { get; }
        public Button MorningCardButton { get; }

        // Controls
        public Button ControlsPrevButton { get; }
        public Button ControlsNextButton { get; }
        public Button ResetControlsButton { get; }
        public string ControlsNoticeText => _controlsNotice.Text;
        public bool IsCapturingKey => _capturingAction.HasValue;
        public InputAction? CapturingAction => _capturingAction;
        public int CapturingSlot => _capturingSlot;
        public int VisibleBindRowCount { get; private set; }
        public InputAction RowAction(int index) => _bindRows[index].Action;
        public Button RowPrimaryButton(int index) => _bindRows[index].PrimaryButton;
        public Button RowSecondaryButton(int index) => _bindRows[index].SecondaryButton;
        public Button RowClearButton(int index) => _bindRows[index].ClearButton;

        public bool IsOpen => Window.IsShown;
        public int ActiveTab { get; private set; }

        public event Action<int, int> WindowSizeRequested;
        public event Action<bool> FullScreenRequested;
        public event Action<int> UiScaleRequested;
        public event Action<bool> SnapZoomToggled;
        public event Action<bool> UiMotionToggled;
        public event Action<AudioSettings> AudioSettingsChanged;
        public event Action<int> CameraPanSpeedChanged;
        public event Action<bool> EdgeScrollToggled;
        public event Action<bool> PauseOnCrisisToggled;
        public event Action<AutosaveCadence> AutosaveChanged;
        public event Action<bool> ObjectivesGuideToggled;
        public event Action<bool> MorningCardToggled;
        public event Action CaptureStarted;
        public event Action<KeyBindings> KeyBindingsChanged;
        public event Action Closed;

        public void Open(int tab = 0)
        {
            CancelKeyCapture();
            SelectTab(tab);
            Window.IsShown = true;
            Window.Veil.UpdateLayout();
            Window.SnapToPixels();
        }

        public bool Close()
        {
            if (!Window.IsShown) return false;
            CancelKeyCapture();
            Window.IsShown = false;
            Closed?.Invoke();
            return true;
        }

        public void SelectTab(int tab)
        {
            CancelKeyCapture();
            ActiveTab = Math.Clamp(tab, 0, 3);
            _displayPage.Visible = ActiveTab == 0;
            _audioPage.Visible = ActiveTab == 1;
            _gameplayPage.Visible = ActiveTab == 2;
            _controlsPage.Visible = ActiveTab == 3;
            StoneSkin.SetActive(DisplayTab, ActiveTab == 0);
            StoneSkin.SetActive(AudioTab, ActiveTab == 1);
            StoneSkin.SetActive(GameplayTab, ActiveTab == 2);
            StoneSkin.SetActive(ControlsTab, ActiveTab == 3);
            if (ActiveTab == 3) RefreshControls();
            if (Window.IsShown)
            {
                Window.Veil.UpdateLayout();
                Window.SnapToPixels();
            }
        }

        public void BindWindowSize(int width, int height, bool fullScreen)
        {
            if (width == _windowWidth && height == _windowHeight && fullScreen == _fullScreen) return;
            _windowWidth = width;
            _windowHeight = height;
            _fullScreen = fullScreen;
            for (int i = 0; i < WindowSizeButtons.Count; i++)
                StoneSkin.SetActive(WindowSizeButtons[i], !fullScreen && WindowSizes.All[i].X == width && WindowSizes.All[i].Y == height);
            StoneSkin.SetActive(FullScreenButton, fullScreen);
        }

        public void BindDisplayOptions(int requestedScalePercent, int appliedScalePercent, bool snapZoom, bool uiMotion)
        {
            _requestedScalePercent = ClientSettings.NormalizeUiScale(requestedScalePercent);
            _appliedScalePercent = ClientSettings.NormalizeUiScale(appliedScalePercent);
            _snapZoom = snapZoom;
            _uiMotion = uiMotion;

            for (int i = 0; i < UiScaleButtons.Count; i++)
                StoneSkin.SetActive(UiScaleButtons[i], ClientSettings.UiScalePresets[i] == _requestedScalePercent);

            string note = _appliedScalePercent < _requestedScalePercent
                ? Invariant($"Applied: {_appliedScalePercent}% (clamped to keep 1280×720 logical room)")
                : Invariant($"Applied: {_appliedScalePercent}%");
            UiParts.SetText(_uiScaleNote, note);

            SnapZoomButton.Text = snapZoom ? "Crisp pixel zoom: On" : "Crisp pixel zoom: Off";
            StoneSkin.SetActive(SnapZoomButton, snapZoom);
            UiMotionButton.Text = uiMotion ? "UI motion: On" : "UI motion: Off";
            StoneSkin.SetActive(UiMotionButton, uiMotion);
        }

        public void BindAudioSettings(in AudioSettings settings)
        {
            var clamped = settings.Clamp();
            if (_audioBoundOnce && _boundAudio == clamped) return;
            _audioBoundOnce = true;
            _boundAudio = clamped;
            _muteUnfocused = clamped.MuteWhenUnfocused;
            _bindingAudio = true;
            SetSliderRow(MasterVolumeSlider, _masterPct, (int)MathF.Round(clamped.Master * 100f));
            SetSliderRow(AmbientVolumeSlider, _ambientPct, (int)MathF.Round(clamped.Ambient * 100f));
            SetSliderRow(SfxVolumeSlider, _sfxPct, (int)MathF.Round(clamped.Sfx * 100f));
            SetSliderRow(UiVolumeSlider, _uiPct, (int)MathF.Round(clamped.Ui * 100f));
            StoneSkin.SetActive(MuteAudioButton, clamped.Muted);
            MuteUnfocusedButton.Text = clamped.MuteWhenUnfocused ? "Mute unfocused: On" : "Mute unfocused: Off";
            StoneSkin.SetActive(MuteUnfocusedButton, clamped.MuteWhenUnfocused);
            _bindingAudio = false;
        }

        public void BindGameplayOptions(int panSpeedPercent, bool edgeScroll, AutosaveCadence autosave, bool pauseOnCrisis, bool objectivesGuide, bool morningCard)
        {
            _panSpeedPercent = Math.Clamp(panSpeedPercent, 50, 200);
            _edgeScroll = edgeScroll;
            _autosave = autosave;
            _pauseOnCrisis = pauseOnCrisis;
            _objectivesGuide = objectivesGuide;
            _morningCard = morningCard;

            _bindingGameplay = true;
            SetSliderRow(CameraPanSpeedSlider, _panSpeedPct, _panSpeedPercent);
            _bindingGameplay = false;

            EdgeScrollButton.Text = edgeScroll ? "Edge scroll: On" : "Edge scroll: Off";
            StoneSkin.SetActive(EdgeScrollButton, edgeScroll);
            PauseOnCrisisButton.Text = pauseOnCrisis ? "Pause on crisis: On" : "Pause on crisis: Off";
            StoneSkin.SetActive(PauseOnCrisisButton, pauseOnCrisis);
            AutosaveButton.Text = $"Autosave: {AutosaveLabel(autosave)}";
            ObjectivesGuideButton.Text = objectivesGuide ? "Objectives guide: On" : "Objectives guide: Off";
            StoneSkin.SetActive(ObjectivesGuideButton, objectivesGuide);
            MorningCardButton.Text = morningCard ? "Dawn morning card: On" : "Dawn morning card: Off";
            StoneSkin.SetActive(MorningCardButton, morningCard);
        }

        public void BindKeyBindings(KeyBindings bindings)
        {
            _bindings = bindings;
            if (ActiveTab == 3) RefreshControls();
        }

        public void BeginKeyCapture(InputAction action, int slot)
        {
            if (_bindings == null) return;
            _capturingAction = action;
            _capturingSlot = Math.Clamp(slot, 0, KeyBindings.SlotsPerAction - 1);
            UiParts.SetText(_controlsNotice, $"Press any key for {KeyHelpOverlay.ActionWords(action)} (Esc to cancel)");
            RefreshControls();
            CaptureStarted?.Invoke();
        }

        public void CancelKeyCapture()
        {
            if (!_capturingAction.HasValue) return;
            _capturingAction = null;
            UiParts.SetText(_controlsNotice, "Rebind cancelled.");
            if (ActiveTab == 3) RefreshControls();
        }

        public void CompleteKeyCapture(Keys key)
        {
            if (!_capturingAction.HasValue || _bindings == null) return;
            if (key == Keys.Escape)
            {
                CancelKeyCapture();
                return;
            }
            if (IsIgnoredCaptureKey(key)) return;
            var action = _capturingAction.Value;
            int slot = _capturingSlot;
            _capturingAction = null;
            _bindings.BindSlot(action, slot, key, out var displaced);
            string notice = displaced.HasValue
                ? $"Bound {KeyHelpOverlay.KeyName(key)} to {KeyHelpOverlay.ActionWords(action)} (reassigned from {KeyHelpOverlay.ActionWords(displaced.Value)})."
                : $"Bound {KeyHelpOverlay.KeyName(key)} to {KeyHelpOverlay.ActionWords(action)}.";
            UiParts.SetText(_controlsNotice, notice);
            RefreshControls();
            KeyBindingsChanged?.Invoke(_bindings);
        }

        private static bool IsIgnoredCaptureKey(Keys key) => key switch
        {
            Keys.None or Keys.LeftShift or Keys.RightShift or Keys.LeftControl or Keys.RightControl
                or Keys.LeftAlt or Keys.RightAlt or Keys.LeftWindows or Keys.RightWindows
                or Keys.CapsLock or Keys.NumLock or Keys.Scroll or Keys.Pause or Keys.PrintScreen => true,
            _ => false,
        };

        private void PopulateRebindActions(bool includeDebugActions)
        {
            _rebindActions.Clear();
            foreach (InputAction action in Enum.GetValues(typeof(InputAction)))
            {
                if (action == InputAction.Close) continue; // Esc stays reserved for cancel/pause
                if (!includeDebugActions && (action == InputAction.DemoCutscene || action == InputAction.Timings)) continue;
                _rebindActions.Add(action);
            }
        }

        private BindRow BuildBindRow(int rowIndex)
        {
            var root = new ContainerRuntime { WidthUnits = DimensionUnitType.Absolute, Width = Inner, Height = 28f };
            UiParts.AddFill(root, UiStyle.Card, UiStyle.CardBorder);

            var label = UiParts.Text(string.Empty, UiStyle.TextLight, UiText.Small);
            label.X = 8f;
            UiParts.CentreVertically(label);
            root.Children.Add(label);

            var primary = UiParts.Button("-", 120f, 22f, UiText.SmallBold);
            primary.Visual.X = 232f;
            UiParts.CentreVertically(primary.Visual);
            root.Children.Add(primary.Visual);

            var secondary = UiParts.Button("-", 120f, 22f, UiText.SmallBold);
            secondary.Visual.X = 360f;
            UiParts.CentreVertically(secondary.Visual);
            root.Children.Add(secondary.Visual);

            var clear = UiParts.Button("×", 28f, 22f, UiText.SmallBold);
            clear.Visual.XUnits = GeneralUnitType.PixelsFromLarge;
            clear.Visual.XOrigin = HorizontalAlignment.Right;
            clear.Visual.X = -6f;
            UiParts.CentreVertically(clear.Visual);
            root.Children.Add(clear.Visual);

            var row = new BindRow
            {
                Root = root,
                Label = label,
                PrimaryButton = primary,
                SecondaryButton = secondary,
                ClearButton = clear,
            };

            primary.Click += (_, _) => BeginKeyCapture(_bindRows[rowIndex].Action, 0);
            secondary.Click += (_, _) => BeginKeyCapture(_bindRows[rowIndex].Action, 1);
            clear.Click += (_, _) =>
            {
                CancelKeyCapture();
                if (_bindings == null) return;
                var act = _bindRows[rowIndex].Action;
                var keys = _bindings.GetKeysFor(act);
                int slotToClear = keys.Length > 1 ? 1 : 0;
                _bindings.BindSlot(act, slotToClear, Keys.None, out _);
                UiParts.SetText(_controlsNotice, $"Cleared slot for {KeyHelpOverlay.ActionWords(act)}.");
                RefreshControls();
                KeyBindingsChanged?.Invoke(_bindings);
            };
            return row;
        }

        private void RefreshControls()
        {
            int totalPages = Math.Max(1, (_rebindActions.Count + ControlsRowsPerPage - 1) / ControlsRowsPerPage);
            if (_controlsPageIndex >= totalPages) _controlsPageIndex = totalPages - 1;
            int start = _controlsPageIndex * ControlsRowsPerPage;
            int visible = 0;

            for (int i = 0; i < ControlsRowsPerPage; i++)
            {
                int idx = start + i;
                var row = _bindRows[i];
                if (idx >= _rebindActions.Count)
                {
                    row.Root.Visible = false;
                    continue;
                }
                visible++;
                var action = _rebindActions[idx];
                row.Action = action;
                row.Root.Visible = true;
                UiParts.SetText(row.Label, KeyHelpOverlay.ActionWords(action));

                var keys = _bindings != null ? _bindings.GetKeysFor(action) : Array.Empty<Keys>();
                bool capPrimary = _capturingAction == action && _capturingSlot == 0;
                bool capSecondary = _capturingAction == action && _capturingSlot == 1;
                row.PrimaryButton.Text = capPrimary ? "[Press key...]" : (keys.Length > 0 ? KeyHelpOverlay.KeyName(keys[0]) : "-");
                row.SecondaryButton.Text = capSecondary ? "[Press key...]" : (keys.Length > 1 ? KeyHelpOverlay.KeyName(keys[1]) : "-");
                StoneSkin.SetActive(row.PrimaryButton, capPrimary);
                StoneSkin.SetActive(row.SecondaryButton, capSecondary);
                row.ClearButton.IsEnabled = keys.Length > 0;
            }

            VisibleBindRowCount = visible;
            UiParts.SetText(_controlsPageText, Invariant($"Page {_controlsPageIndex + 1} / {totalPages}"));
            ControlsPrevButton.IsEnabled = _controlsPageIndex > 0;
            ControlsNextButton.IsEnabled = _controlsPageIndex < totalPages - 1;
        }

        private AudioSettings ReadAudioSettings(bool toggleMute)
        {
            var next = _boundAudio;
            next.Master = (float)(MasterVolumeSlider.Value / 100.0);
            next.Ambient = (float)(AmbientVolumeSlider.Value / 100.0);
            next.Sfx = (float)(SfxVolumeSlider.Value / 100.0);
            next.Ui = (float)(UiVolumeSlider.Value / 100.0);
            next.MuteWhenUnfocused = _muteUnfocused;
            if (toggleMute) next.Muted = !next.Muted;
            return next.Clamp();
        }

        private Slider SliderRow(string label, float initial, out TextRuntime pctText, ContainerRuntime parent, Action<int> onChanged)
            => SliderRow(label, (int)MathF.Round(initial * 100f), 0, 100, 1, out pctText, parent, onChanged);

        private Slider SliderRow(string label, int initial, int min, int max, int step, out TextRuntime pctText, ContainerRuntime parent, Action<int> onChanged)
        {
            var row = new ContainerRuntime { WidthUnits = DimensionUnitType.Absolute, Width = Inner, Height = 26f };
            var name = UiParts.Text(label, UiStyle.TextSecondary, UiText.Status);
            UiParts.CentreVertically(name);
            row.Children.Add(name);

            var slider = UiParts.Slider(min, max, step);
            slider.Visual.WidthUnits = DimensionUnitType.Absolute;
            slider.Width = Inner - 150f;
            slider.Visual.X = 86f;
            UiParts.CentreVertically(slider.Visual);
            slider.Value = Math.Clamp(initial, min, max);
            row.Children.Add(slider.Visual);

            var pctLabel = UiParts.Text(Invariant($"{(int)Math.Round(slider.Value)}%"), UiStyle.Text, UiText.StatusBold);
            pctLabel.XUnits = GeneralUnitType.PixelsFromLarge;
            pctLabel.XOrigin = HorizontalAlignment.Right;
            pctLabel.X = 0f;
            UiParts.CentreVertically(pctLabel);
            row.Children.Add(pctLabel);
            pctText = pctLabel;

            slider.ValueChanged += (_, _) =>
            {
                int v = (int)Math.Round(slider.Value);
                UiParts.SetText(pctLabel, Invariant($"{v}%"));
                onChanged?.Invoke(v);
            };

            parent.Children.Add(row);
            return slider;
        }

        private static void SetSliderRow(Slider slider, TextRuntime label, int value)
        {
            int clamped = (int)Math.Clamp(value, slider.Minimum, slider.Maximum);
            if ((int)Math.Round(slider.Value) != clamped) slider.Value = clamped;
            UiParts.SetText(label, Invariant($"{(int)Math.Round(slider.Value)}%"));
        }

        public static string AutosaveLabel(AutosaveCadence cadence) => cadence switch
        {
            AutosaveCadence.Off => "Off",
            AutosaveCadence.DailyDawn => "Daily Dawn",
            AutosaveCadence.EveryTwoDays => "Every 2 Days",
            AutosaveCadence.CaravanVisits => "Caravan Visits",
            _ => "Daily Dawn",
        };
    }
}
