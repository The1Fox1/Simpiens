using System;
using Gum.Converters;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.GueDeriving;
using Microsoft.Xna.Framework;
using RenderingLibrary.Graphics;
using Simpiens.Client.Ui;
using Simpiens.Core.Session;
using Simpiens.Presentation;
using Simpiens.Presentation.Art;
using Simpiens.Simulation;
using Simpiens.Simulation.Persistence;
using Simpiens.Simulation.World;
using static System.FormattableString;

namespace Simpiens.Client
{
    /// <summary>
    /// Live isometric outpost Title Screen (Epic SHELL, SHL-2, D3/D4/D5): runs Floor 1 behind a translucent dark-stone
    /// vignette and a 360px left Lantern &amp; Stone sidebar in warm dusk hearthlight (<see cref="WorldScene.LightingTickOverride"/>).
    /// </summary>
    public sealed class TitleScreen : IScreen
    {
        public const float SidebarWidth = 360f;
        private const float ButtonWidth = 280f;
        private const float ButtonHeight = 36f;

        private readonly SimpiensGame _game;
        private ContainerRuntime _root, _sidebar;
        private TextRuntime _continueMeta;
        private SaveSlotInfo? _latestSave;
        private bool _dioramaFramed;
        private bool _warmedUp;
        private int _framedW, _framedH;
        private float _framedScale;

        public TitleScreen(SimpiensGame game)
        {
            _game = game ?? throw new ArgumentNullException(nameof(game));
        }

        public bool Covers => false;
        public bool AdvancesWorld => true;

        public ContainerRuntime Root => _root;
        public Button ContinueButton { get; private set; }
        public Button NewGameButton { get; private set; }
        public Button LoadGameButton { get; private set; }
        public Button SettingsButton { get; private set; }
        public Button QuitButton { get; private set; }
        public string ContinueMetaText => _continueMeta?.Text ?? string.Empty;
        public bool IsOpen => _root != null && _root.Visible;

        public void LoadContent()
        {
            _root = new ContainerRuntime
            {
                Name = "title-screen",
                WidthUnits = DimensionUnitType.RelativeToParent,
                HeightUnits = DimensionUnitType.RelativeToParent,
                Width = 0f,
                Height = 0f,
                Visible = false,
            };

            // Lighter stone vignette wash so the warm dusk hearthlight glows cleanly on the right
            _root.Children.Add(new RectangleRuntime
            {
                IsFilled = true,
                StrokeWidth = 0,
                FillColor = new Color(14, 10, 8, 42),
                WidthUnits = DimensionUnitType.RelativeToParent,
                HeightUnits = DimensionUnitType.RelativeToParent,
                Width = 0f,
                Height = 0f,
            });

            _sidebar = new ContainerRuntime
            {
                Name = "title-sidebar",
                Width = SidebarWidth,
                HeightUnits = DimensionUnitType.RelativeToParent,
                Height = 0f,
                HasEvents = true,
            };
            _sidebar.Children.Add(new RectangleRuntime
            {
                IsFilled = true,
                StrokeWidth = 0,
                FillColor = new Color(22, 17, 14, 232),
                WidthUnits = DimensionUnitType.RelativeToParent,
                HeightUnits = DimensionUnitType.RelativeToParent,
                Width = 0f,
                Height = 0f,
            });
            // Subtle lamplight vertical accent rule along sidebar right edge
            _sidebar.Children.Add(new RectangleRuntime
            {
                IsFilled = true,
                StrokeWidth = 0,
                FillColor = UiStyle.Hex(0x5a3c1a),
                Width = 1f,
                HeightUnits = DimensionUnitType.RelativeToParent,
                Height = 0f,
                XUnits = GeneralUnitType.PixelsFromLarge,
                XOrigin = HorizontalAlignment.Right,
                X = 0f,
            });
            _root.Children.Add(_sidebar);

            var column = UiParts.Column(10f);
            column.X = 40f;
            column.Y = 140f;
            column.WidthUnits = DimensionUnitType.Absolute;
            column.Width = ButtonWidth;

            // Title crest
            var brandRow = UiParts.TopRow(10f);
            brandRow.Children.Add(UiParts.Glyph(UiKit.Lantern, UiStyle.Accent));
            var titles = UiParts.Column(2f);
            titles.Children.Add(UiParts.Text("SIMPIENS", UiStyle.Accent, UiText.Title));
            titles.Children.Add(UiParts.Text("CHRONICLES OF THE OUTPOST", UiStyle.TextSecondary, UiText.Badge));
            brandRow.Children.Add(titles);
            column.Children.Add(brandRow);
            column.Children.Add(Ui.Window.Gap(16f));

            ContinueButton = UiParts.PrimaryButton("Continue", ButtonWidth, ButtonHeight, UiText.StatusBold);
            ContinueButton.Click += (_, _) =>
            {
                if (_latestSave is not SaveSlotInfo save) return;
                _game.Audio?.PlayUi(Simpiens.Presentation.Audio.SoundId.UiClick);
                _game.RequestLoadSaveFile(save.Path);
            };
            column.Children.Add(ContinueButton.Visual);

            _continueMeta = UiParts.Text("No saved outpost yet", UiStyle.TextMuted, UiText.Small);
            _continueMeta.WidthUnits = DimensionUnitType.Absolute;
            _continueMeta.Width = ButtonWidth;
            column.Children.Add(_continueMeta);
            column.Children.Add(Ui.Window.Gap(6f));

            NewGameButton = UiParts.Button("New Game", ButtonWidth, ButtonHeight, UiText.StatusBold);
            NewGameButton.Click += (_, _) =>
            {
                _game.Audio?.PlayUi(Simpiens.Presentation.Audio.SoundId.UiWindowOpen);
                _game.OpenNewGameModal();
            };
            column.Children.Add(NewGameButton.Visual);

            LoadGameButton = UiParts.Button("Load Game", ButtonWidth, ButtonHeight, UiText.StatusBold);
            LoadGameButton.Click += (_, _) =>
            {
                _game.Audio?.PlayUi(Simpiens.Presentation.Audio.SoundId.UiWindowOpen);
                _game.OpenSaveLoadModal(SaveLoadMode.Load);
            };
            column.Children.Add(LoadGameButton.Visual);

            SettingsButton = UiParts.Button("Settings", ButtonWidth, ButtonHeight, UiText.StatusBold);
            SettingsButton.Click += (_, _) =>
            {
                _game.Audio?.PlayUi(Simpiens.Presentation.Audio.SoundId.UiWindowOpen);
                _game.OpenSettingsModal();
            };
            column.Children.Add(SettingsButton.Visual);

            column.Children.Add(Ui.Window.Gap(6f));
            column.Children.Add(Ui.Window.Rule());
            column.Children.Add(Ui.Window.Gap(6f));

            QuitButton = UiParts.Button("Quit", ButtonWidth, ButtonHeight, UiText.StatusBold);
            QuitButton.Click += (_, _) =>
            {
                _game.Audio?.PlayUi(Simpiens.Presentation.Audio.SoundId.UiClick);
                _game.RequestExit();
            };
            column.Children.Add(QuitButton.Visual);
            _sidebar.Children.Add(column);

            var version = UiParts.Text(Invariant($"Pre-Alpha · Save Format {SessionSaveHeader.CurrentFormatVersion}"), UiStyle.TextMuted, UiText.Small);
            version.X = 40f;
            version.YUnits = GeneralUnitType.PixelsFromLarge;
            version.YOrigin = VerticalAlignment.Bottom;
            version.Y = -20f;
            _sidebar.Children.Add(version);

            _game.Ui.Root.Children.Add(_root);
        }

        public void Open()
        {
            if (_root == null) LoadContent();
            _game.Session.IsOnTitleScreen = true;
            _game.Play?.Dashboard?.Hide();
            _game.Play?.MorningCard?.Close();
            if (_game.Play?.WelcomeCard != null) _game.Play.WelcomeCard.Root.Visible = false;
            _game.Play?.Scenes?.Bubble?.Hide();
            _game.Play?.Scenes?.Box?.Hide();
            _game.Play?.Help?.Close();
            _game.Play?.ResetCursor();

            _game.World.Mode = ViewMode.Isometric;
            _game.World.Scene.LightingTickOverride = DayClock.Hours(14); // 20:00 warm dusk hearthlight

            if (!_warmedUp && _game.Session.Simulation.Clock.CurrentTick == 0 && _game.Session.Simulation.Host.Current?.Id == OutpostSession.SessionId)
            {
                _warmedUp = true;
                _game.Session.Simulation.Clock.SetTimeMultiplier(1f);
                _game.Session.Simulation.Step(60);
            }

            _dioramaFramed = false;
            RefreshContinue();
            _root.Visible = true;
            _root.UpdateLayout();
        }

        public void Close()
        {
            _root.Visible = false;
            _game.Session.IsOnTitleScreen = false;
            _game.World.Scene.LightingTickOverride = null;
        }

        public void RefreshContinue()
        {
            _latestSave = _game.Session.SaveGame?.GetLatestCompatibleSave();
            bool hasSave = _latestSave.HasValue;
            ContinueButton.IsEnabled = hasSave;
            StoneSkin.Apply(ContinueButton, hasSave ? ButtonLook.Primary : ButtonLook.Stone);
            if (hasSave && _latestSave.Value.Preview is SavePreview preview)
            {
                string outpost = string.IsNullOrWhiteSpace(preview.OutpostName) ? "Outpost" : preview.OutpostName;
                UiParts.SetText(_continueMeta, Invariant($"{outpost} · Day {preview.Day} · {preview.Hour:D2}:00 · {preview.TreasuryGold}g"));
                _continueMeta.Color = UiStyle.TextSecondary;
            }
            else
            {
                UiParts.SetText(_continueMeta, "No saved outpost yet");
                _continueMeta.Color = UiStyle.TextMuted;
            }
        }

        public void SetLoadError(string message)
        {
            if (_continueMeta == null || string.IsNullOrWhiteSpace(message)) return;
            UiParts.SetText(_continueMeta, message);
            _continueMeta.Color = UiStyle.Danger;
        }

        public void Update(float seconds, float cameraSeconds, bool active)
        {
            var viewport = _game.GraphicsDevice.Viewport;
            float scale = MathF.Max(1f, _game.Ui.Scale);
            if (!_dioramaFramed || _framedW != viewport.Width || _framedH != viewport.Height || MathF.Abs(_framedScale - scale) > 0.001f)
            {
                FrameDiorama(viewport.Width, viewport.Height, scale);
            }

            if (active && _game.CurrentInput.Keys.EscapePressed)
            {
                if (_game.CloseTopModal())
                {
                    RefreshContinue();
                    _game.Audio?.PlayUi(Simpiens.Presentation.Audio.SoundId.UiWindowClose);
                }
            }

            _game.World.Update(cameraSeconds, viewport.Width, viewport.Height, default, default, hasInput: false);
        }

        public void Draw(int width, int height) => _game.World.Draw(width, height, _game.RenderDestination);

        private void FrameDiorama(int width, int height, float scale)
        {
            if (width <= 0 || height <= 0) return;
            _framedW = width;
            _framedH = height;
            _framedScale = scale;
            _dioramaFramed = true;

            var rig = _game.World.Rig;
            var map = _game.Session.Simulation.Host.Current?.Map;
            Vec2 focus = new Vec2(1.5f, -2.5f); // Floor1Layout.Hearth fallback
            if (map != null)
            {
                for (int i = 0; i < map.Pois.Count; i++)
                {
                    if (map.Pois[i].Kind == PoiKind.Hearth)
                    {
                        focus = map.Pois[i].Position;
                        break;
                    }
                }
            }

            rig.SetPixelHeight(height);
            rig.SetAspect((float)width / height);
            float targetSize = Math.Clamp(rig.FitSize * 0.55f, CameraRig.MinSize, rig.MaxSize);
            rig.ZoomAt(rig.Position, targetSize / MathF.Max(0.01f, rig.Size));
            // Shift camera slightly left in screen units so the hearth glows comfortably right of the sidebar
            float shiftViewX = -(SidebarWidth * scale * 0.5f) / width * (2f * rig.Size * rig.Aspect);
            Vec2 targetFloor = focus + rig.Projection.ToFloor(new Vec2(shiftViewX, 0f));
            rig.Pan(targetFloor - rig.Position);
        }
    }
}
