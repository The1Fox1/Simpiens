using System;
using System.Collections.Generic;
using Gum.Converters;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.GueDeriving;
using RenderingLibrary.Graphics;
using Simpiens.Presentation.Art;
using Simpiens.Presentation.Audio;
using static System.FormattableString;

namespace Simpiens.Client.Ui
{
    /// <summary>
    /// Settings modal v1 (Epic SHELL, SHL-2, D7/D10): hosts Display (window sizes, borderless fullscreen) and Audio
    /// (Master/Ambient/SFX/UI sliders, Mute toggle) previously cramped inside <c>HeaderBar.Menu</c>.
    /// Expanded to 4 tabs in Plan 3 (<c>SHL-3</c>).
    /// </summary>
    public sealed class SettingsModal
    {
        public const float Width = 500f;
        private const float Inner = Width - 2f * Window.Padding;
        private const float SizeGap = 6f;

        private readonly ContainerRuntime _displayPage, _audioPage;
        private readonly TextRuntime _masterPct, _ambientPct, _sfxPct, _uiPct;
        private bool _bindingAudio, _audioBoundOnce;
        private AudioSettings _boundAudio = AudioSettings.Default;
        private int _windowWidth, _windowHeight;
        private bool _fullScreen;

        public SettingsModal(UiLayer ui)
        {
            Window = new Window("settings-modal", "SETTINGS", "Display and audio preferences", Width, UiKit.FrameIron, UiKit.Menu, fullScreenVeil: true);
            Window.CloseButton.Click += (_, _) => Close();

            var body = Window.Body;
            var tabs = UiParts.TopRow(6f);
            DisplayTab = UiParts.Button("Display", 110f, 28f, UiText.StatusBold);
            AudioTab = UiParts.Button("Audio", 110f, 28f, UiText.StatusBold);
            DisplayTab.Click += (_, _) => SelectTab(0);
            AudioTab.Click += (_, _) => SelectTab(1);
            tabs.Children.Add(DisplayTab.Visual);
            tabs.Children.Add(AudioTab.Visual);
            body.Children.Add(tabs);
            body.Children.Add(Ui.Window.Gap(10f));
            body.Children.Add(Ui.Window.Rule());
            body.Children.Add(Ui.Window.Gap(12f));

            // Display page
            _displayPage = UiParts.Column(8f);
            _displayPage.WidthUnits = DimensionUnitType.Absolute;
            _displayPage.Width = Inner;
            _displayPage.Children.Add(Ui.Window.SubHeader("WINDOW SIZE"));
            var sizeRow = UiParts.TopRow(SizeGap);
            float pipWidth = (Inner - SizeGap * (WindowSizes.All.Length - 1)) / WindowSizes.All.Length;
            var sizeButtons = new Button[WindowSizes.All.Length];
            for (int i = 0; i < sizeButtons.Length; i++)
            {
                var size = WindowSizes.All[i];
                sizeButtons[i] = UiParts.Button(WindowSizes.Text(size), pipWidth, 30f, UiText.SmallBold);
                sizeButtons[i].Click += (_, _) => WindowSizeRequested?.Invoke(size.X, size.Y);
                sizeRow.Children.Add(sizeButtons[i].Visual);
            }
            WindowSizeButtons = sizeButtons;
            _displayPage.Children.Add(sizeRow);
            FullScreenButton = UiParts.Button("Full screen", Inner, 30f, UiText.SmallBold);
            FullScreenButton.Click += (_, _) => FullScreenRequested?.Invoke(!_fullScreen);
            _displayPage.Children.Add(FullScreenButton.Visual);
            _displayPage.Children.Add(UiParts.Text("Display changes apply immediately and persist across launches.", UiStyle.TextMuted, UiText.Small));
            body.Children.Add(_displayPage);

            // Audio page
            _audioPage = UiParts.Column(8f);
            _audioPage.WidthUnits = DimensionUnitType.Absolute;
            _audioPage.Width = Inner;
            _audioPage.Visible = false;
            _audioPage.Children.Add(Ui.Window.SubHeader("AUDIO MIX"));
            MasterVolumeSlider = AudioRow("Master", _boundAudio.Master, out _masterPct, _audioPage);
            AmbientVolumeSlider = AudioRow("Ambient", _boundAudio.Ambient, out _ambientPct, _audioPage);
            SfxVolumeSlider = AudioRow("SFX", _boundAudio.Sfx, out _sfxPct, _audioPage);
            UiVolumeSlider = AudioRow("UI", _boundAudio.Ui, out _uiPct, _audioPage);
            _audioPage.Children.Add(Ui.Window.Gap(4f));
            MuteAudioButton = UiParts.Button("Mute audio (F8)", Inner, 30f, UiText.SmallBold);
            MuteAudioButton.Click += (_, _) =>
            {
                if (!_bindingAudio) AudioSettingsChanged?.Invoke(ReadAudioSettings(toggleMute: true));
            };
            _audioPage.Children.Add(MuteAudioButton.Visual);
            body.Children.Add(_audioPage);

            body.Children.Add(Ui.Window.Gap(16f));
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
        public Button DoneButton { get; }
        public IReadOnlyList<Button> WindowSizeButtons { get; }
        public Button FullScreenButton { get; }
        public Slider MasterVolumeSlider { get; }
        public Slider AmbientVolumeSlider { get; }
        public Slider SfxVolumeSlider { get; }
        public Slider UiVolumeSlider { get; }
        public Button MuteAudioButton { get; }
        public bool IsOpen => Window.IsShown;
        public int ActiveTab { get; private set; }

        public event Action<int, int> WindowSizeRequested;
        public event Action<bool> FullScreenRequested;
        public event Action<AudioSettings> AudioSettingsChanged;
        public event Action Closed;

        public void Open(int tab = 0)
        {
            SelectTab(tab);
            Window.IsShown = true;
            Window.Veil.UpdateLayout();
            Window.SnapToPixels();
        }

        public bool Close()
        {
            if (!Window.IsShown) return false;
            Window.IsShown = false;
            Closed?.Invoke();
            return true;
        }

        public void SelectTab(int tab)
        {
            ActiveTab = tab == 1 ? 1 : 0;
            _displayPage.Visible = ActiveTab == 0;
            _audioPage.Visible = ActiveTab == 1;
            StoneSkin.SetActive(DisplayTab, ActiveTab == 0);
            StoneSkin.SetActive(AudioTab, ActiveTab == 1);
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

        public void BindAudioSettings(in AudioSettings settings)
        {
            var clamped = settings.Clamp();
            if (_audioBoundOnce && _boundAudio == clamped) return;
            _audioBoundOnce = true;
            _boundAudio = clamped;
            _bindingAudio = true;
            SetAudioRow(MasterVolumeSlider, _masterPct, clamped.Master);
            SetAudioRow(AmbientVolumeSlider, _ambientPct, clamped.Ambient);
            SetAudioRow(SfxVolumeSlider, _sfxPct, clamped.Sfx);
            SetAudioRow(UiVolumeSlider, _uiPct, clamped.Ui);
            StoneSkin.SetActive(MuteAudioButton, clamped.Muted);
            _bindingAudio = false;
        }

        private AudioSettings ReadAudioSettings(bool toggleMute)
        {
            var next = _boundAudio;
            next.Master = (float)(MasterVolumeSlider.Value / 100.0);
            next.Ambient = (float)(AmbientVolumeSlider.Value / 100.0);
            next.Sfx = (float)(SfxVolumeSlider.Value / 100.0);
            next.Ui = (float)(UiVolumeSlider.Value / 100.0);
            if (toggleMute) next.Muted = !next.Muted;
            return next.Clamp();
        }

        private Slider AudioRow(string label, float initial, out TextRuntime pctText, ContainerRuntime parent)
        {
            var row = new ContainerRuntime { WidthUnits = DimensionUnitType.Absolute, Width = Inner, Height = 26f };
            var name = UiParts.Text(label, UiStyle.TextSecondary, UiText.Status);
            UiParts.CentreVertically(name);
            row.Children.Add(name);

            int pct = (int)MathF.Round(initial * 100f);
            var slider = UiParts.Slider(0, 100, 1);
            slider.Visual.WidthUnits = DimensionUnitType.Absolute;
            slider.Width = Inner - 140f;
            slider.Visual.X = 78f;
            UiParts.CentreVertically(slider.Visual);
            slider.Value = pct;
            row.Children.Add(slider.Visual);

            var pctLabel = UiParts.Text(Invariant($"{pct}%"), UiStyle.Text, UiText.StatusBold);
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
                if (!_bindingAudio) AudioSettingsChanged?.Invoke(ReadAudioSettings(toggleMute: false));
            };

            parent.Children.Add(row);
            return slider;
        }

        private static void SetAudioRow(Slider slider, TextRuntime label, float value)
        {
            int pct = (int)MathF.Round(value * 100f);
            if ((int)Math.Round(slider.Value) != pct) slider.Value = pct;
            int shown = (int)Math.Round(slider.Value);
            UiParts.SetText(label, Invariant($"{shown}%"));
        }
    }
}
