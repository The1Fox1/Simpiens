using System;
using Gum.Converters;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.GueDeriving;
using RenderingLibrary.Graphics;
using Simpiens.Presentation.Art;
using Simpiens.Presentation.Dashboard;

namespace Simpiens.Client.Ui
{
    /// <summary>
    /// Dismissible Day-1 Welcome card explaining indirect control on fresh New Games (Epic SHELL, SHL-3, D8).
    /// </summary>
    public sealed class WelcomeCardView
    {
        public const float Width = 480f;
        private const float Inner = Width - 32f;

        private readonly DashboardModel _model;
        private readonly Action _onChanged;
        private readonly Action _onHideGuide;

        public WelcomeCardView(UiLayer ui, DashboardModel model, Action onChanged = null, Action onHideGuide = null)
        {
            _model = model ?? throw new ArgumentNullException(nameof(model));
            _onChanged = onChanged;
            _onHideGuide = onHideGuide;

            Root = new ContainerRuntime
            {
                Name = "welcome-card-root",
                Width = Width,
                HeightUnits = DimensionUnitType.RelativeToChildren,
                Height = 20f,
                XUnits = GeneralUnitType.PixelsFromMiddle,
                XOrigin = HorizontalAlignment.Center,
                YUnits = GeneralUnitType.PixelsFromMiddle,
                YOrigin = VerticalAlignment.Center,
                HasEvents = true,
                Visible = false,
            };
            UiParts.AddFrame(Root, UiKit.FrameBronze);

            var column = UiParts.Column(8f);
            column.X = 16f;
            column.Y = 14f;
            column.WidthUnits = DimensionUnitType.Absolute;
            column.Width = Inner;

            var header = UiParts.TopRow(8f);
            var lantern = UiParts.Glyph(UiKit.Lantern, UiStyle.Accent);
            UiParts.CentreVertically(lantern);
            header.Children.Add(lantern);
            header.Children.Add(UiParts.Text("WELCOME, PATRON", UiStyle.TextTitle, UiText.Title));
            column.Children.Add(header);
            column.Children.Add(Window.Rule());

            AddBullet(column, "You guide the outpost indirectly: crawlers think, eat, sleep, and brave the delve on their own.");
            AddBullet(column, "Set Stall prices, post Bounties, build Workshops, and recruit a Guild to shape where they thrive.");
            AddBullet(column, "Use the Objectives card at the top right for your first milestones. Dismiss or toggle it anytime in Settings.");

            column.Children.Add(Window.Gap(4f));
            var buttons = UiParts.TopRow(8f);
            BeginButton = UiParts.PrimaryButton("Begin", 130f, 30f, UiText.StatusBold);
            BeginButton.Click += (_, _) =>
            {
                _model.Objectives.DismissWelcome();
                Bind();
                _onChanged?.Invoke();
            };
            HideGuideButton = UiParts.Button("Hide Objectives", 140f, 30f, UiText.SmallBold);
            HideGuideButton.Click += (_, _) =>
            {
                _model.Objectives.HideGuide();
                Bind();
                _onHideGuide?.Invoke();
                _onChanged?.Invoke();
            };
            buttons.Children.Add(BeginButton.Visual);
            buttons.Children.Add(HideGuideButton.Visual);
            column.Children.Add(buttons);
            column.Children.Add(Window.Gap(4f));

            Root.Children.Add(column);
            ui?.Root.Children.Add(Root);
        }

        public ContainerRuntime Root { get; }
        public Button BeginButton { get; }
        public Button HideGuideButton { get; }
        public bool Shown => Root.Visible;

        public bool Close()
        {
            if (!_model.Objectives.ShowWelcome) return false;
            _model.Objectives.DismissWelcome();
            Bind();
            return true;
        }

        public void Bind()
        {
            bool show = _model.Objectives.ShowWelcome && !_model.PanelsVisible && !_model.AnyWindowOpen;
            if (Root.Visible != show) Root.Visible = show;
        }

        private static void AddBullet(ContainerRuntime parent, string line)
        {
            var text = UiParts.Text("- " + line, UiStyle.TextLight, UiText.Small);
            text.WidthUnits = DimensionUnitType.Absolute;
            text.Width = Inner;
            parent.Children.Add(text);
        }
    }
}
