using System;
using System.Collections.Generic;
using System.Globalization;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.GueDeriving;
using Gum.Wireframe;
using Simpiens.Core.Session;
using Simpiens.Presentation;
using Simpiens.Presentation.Art;
using Simpiens.Simulation;

namespace Simpiens.Client.Ui
{
    /// <summary>
    /// Lightweight New Game setup modal (Epic SHELL, SHL-2, D4): optional outpost name, numeric or text-hashed world seed
    /// with Random button, Objectives Guide toggle, and Debug-only session selector when extra sessions are registered.
    /// </summary>
    public sealed class NewGameModal
    {
        public const float Width = 460f;
        private const float Inner = Width - 2f * Window.Padding;

        private readonly TextRuntime _seedPreview;
        private readonly ContainerRuntime _sessionRow;
        private readonly List<ISessionDefinition> _sessions = new List<ISessionDefinition>(4);
        private int _sessionIndex;
        private bool _objectivesOn = true;
        private ulong _fallbackSeed = SimulationSettings.DefaultSeed;

        public NewGameModal(UiLayer ui)
        {
            Window = new Window("new-game-modal", "NEW OUTPOST", "Name your settlement and choose a world seed", Width, UiKit.FrameBronze, UiKit.Lantern, fullScreenVeil: true);
            Window.CloseButton.Click += (_, _) => { Close(); Cancelled?.Invoke(); };

            var body = Window.Body;
            body.Children.Add(Ui.Window.SubHeader("OUTPOST NAME"));
            body.Children.Add(Ui.Window.Gap(4f));
            NameBox = UiParts.TextBox(Inner, 30f, SessionHost.DefaultOutpostName, UiText.Body);
            body.Children.Add(NameBox.Visual);
            body.Children.Add(Ui.Window.Gap(12f));

            body.Children.Add(Ui.Window.SubHeader("WORLD SEED"));
            body.Children.Add(Ui.Window.Gap(4f));
            var seedRow = UiParts.TopRow(8f);
            SeedBox = UiParts.TextBox(Inner - 104f, 30f, "Number or phrase", UiText.Body);
            SeedBox.TextChanged += (_, _) => UpdateSeedPreview();
            seedRow.Children.Add(SeedBox.Visual);
            RandomSeedButton = UiParts.Button("Random", 96f, 30f, UiText.SmallBold);
            RandomSeedButton.Click += (_, _) =>
            {
                SeedBox.Text = SeedHash.NextRandom().ToString(CultureInfo.InvariantCulture);
                UpdateSeedPreview();
            };
            seedRow.Children.Add(RandomSeedButton.Visual);
            body.Children.Add(seedRow);
            body.Children.Add(Ui.Window.Gap(4f));
            _seedPreview = UiParts.Text(string.Empty, UiStyle.TextMuted, UiText.Small);
            body.Children.Add(_seedPreview);
            body.Children.Add(Ui.Window.Gap(12f));

            ObjectivesButton = UiParts.Button("Objectives guide: On", Inner, 30f, UiText.StatusBold);
            ObjectivesButton.Click += (_, _) =>
            {
                _objectivesOn = !_objectivesOn;
                UpdateToggleLabels();
            };
            body.Children.Add(ObjectivesButton.Visual);

            _sessionRow = UiParts.Column(6f);
            _sessionRow.Visible = false;
            _sessionRow.Children.Add(Ui.Window.Gap(10f));
            _sessionRow.Children.Add(Ui.Window.SubHeader("SESSION (DEBUG)"));
            SessionButton = UiParts.Button("Session: Outpost", Inner, 28f, UiText.SmallBold);
            SessionButton.Click += (_, _) =>
            {
                if (_sessions.Count <= 1) return;
                _sessionIndex = (_sessionIndex + 1) % _sessions.Count;
                UpdateToggleLabels();
            };
            _sessionRow.Children.Add(SessionButton.Visual);
            body.Children.Add(_sessionRow);

            body.Children.Add(Ui.Window.Gap(16f));
            body.Children.Add(Ui.Window.Rule());
            body.Children.Add(Ui.Window.Gap(12f));

            var actions = UiParts.TopRow(8f);
            StartButton = UiParts.PrimaryButton("Start Outpost", Inner - 118f, 34f, UiText.StatusBold);
            StartButton.Click += (_, _) =>
            {
                string name = string.IsNullOrWhiteSpace(NameBox.Text) ? SessionHost.DefaultOutpostName : NameBox.Text.Trim();
                if (name.Length > 32) name = name.Substring(0, 32).Trim();
                ulong seed = SeedHash.Parse(SeedBox.Text, _fallbackSeed);
                string sessionId = _sessions.Count > 0 ? _sessions[_sessionIndex].Id : OutpostSession.SessionId;
                Close();
                Started?.Invoke(name, seed, _objectivesOn, sessionId);
            };
            CancelButton = UiParts.Button("Cancel", 110f, 34f, UiText.StatusBold);
            CancelButton.Click += (_, _) => { Close(); Cancelled?.Invoke(); };
            actions.Children.Add(StartButton.Visual);
            actions.Children.Add(CancelButton.Visual);
            body.Children.Add(actions);
            body.Children.Add(Ui.Window.Gap(4f));

            ui?.Root.Children.Add(Window.Veil);
        }

        public Window Window { get; }
        public TextBox NameBox { get; }
        public TextBox SeedBox { get; }
        public Button RandomSeedButton { get; }
        public Button ObjectivesButton { get; }
        public Button SessionButton { get; }
        public Button StartButton { get; }
        public Button CancelButton { get; }
        public bool IsOpen => Window.IsShown;
        public string SeedPreviewText => _seedPreview.Text;

        public event Action<string, ulong, bool, string> Started;
        public event Action Cancelled;

        public void Open(ClientOptions defaults, IReadOnlyList<ISessionDefinition> sessions = null)
        {
            _fallbackSeed = defaults?.Seed ?? SimulationSettings.DefaultSeed;
            NameBox.Text = string.IsNullOrWhiteSpace(defaults?.OutpostName) ? SessionHost.DefaultOutpostName : defaults.OutpostName;
            SeedBox.Text = _fallbackSeed.ToString(CultureInfo.InvariantCulture);
            _objectivesOn = defaults?.ObjectivesGuide ?? true;

            _sessions.Clear();
            _sessionIndex = 0;
            if (sessions != null)
            {
                for (int i = 0; i < sessions.Count; i++)
                {
                    if (sessions[i] == null) continue;
                    if (sessions[i].Id == OutpostSession.SessionId) _sessionIndex = _sessions.Count;
                    _sessions.Add(sessions[i]);
                }
            }
            _sessionRow.Visible = _sessions.Count > 1;

            UpdateToggleLabels();
            UpdateSeedPreview();
            Window.IsShown = true;
            Window.Veil.UpdateLayout();
            Window.SnapToPixels();
        }

        public bool Close()
        {
            if (!Window.IsShown) return false;
            InteractiveGue.CurrentInputReceiver = null;
            Window.IsShown = false;
            return true;
        }

        private void UpdateSeedPreview()
        {
            ulong parsed = SeedHash.Parse(SeedBox.Text, _fallbackSeed);
            UiParts.SetText(_seedPreview, $"Resolved seed: {parsed.ToString(CultureInfo.InvariantCulture)}");
        }

        private void UpdateToggleLabels()
        {
            ObjectivesButton.Text = _objectivesOn ? "Objectives guide: On" : "Objectives guide: Off";
            StoneSkin.SetActive(ObjectivesButton, _objectivesOn);
            if (_sessions.Count > 0)
                SessionButton.Text = $"Session: {_sessions[_sessionIndex].DisplayName}";
        }
    }
}
