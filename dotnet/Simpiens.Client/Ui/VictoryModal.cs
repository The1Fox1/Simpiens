using System;
using Gum.Converters;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.GueDeriving;
using Gum.Managers;
using RenderingLibrary.Graphics;
using Simpiens.Presentation.Art;
using Simpiens.Presentation.Dashboard;
using static System.FormattableString;

namespace Simpiens.Client.Ui
{
    /// <summary>
    /// Campaign Victory / Run Summary modal displayed after defeating the final floor's boss (Epic 12, D3.3, Q7).
    /// Offers Hall of Legends, Continue Playing, and Return to Title.
    /// </summary>
    public sealed class VictoryModal
    {
        public const float Width = 560f;
        private const float Inner = Width - 2f * Window.Padding;

        private readonly TextRuntime _subtitle, _leftStats, _rightStats, _topLegend;

        public VictoryModal(UiLayer ui)
        {
            Model = new VictoryModalModel();
            Window = new Window("victory-modal", "THE DEEP CONQUERED", "Campaign complete", Width, UiKit.FrameSteel, UiKit.Shield, fullScreenVeil: true);
            Window.CloseButton.Click += (_, _) =>
            {
                Close();
                ContinueRequested?.Invoke();
            };

            var body = Window.Body;
            _subtitle = UiParts.Text(string.Empty, UiStyle.Accent, UiText.BodyBold);
            _subtitle.WidthUnits = DimensionUnitType.Absolute;
            _subtitle.Width = Inner;
            body.Children.Add(_subtitle);
            body.Children.Add(Ui.Window.Gap(8f));

            var grid = new ContainerRuntime
            {
                WidthUnits = DimensionUnitType.Absolute,
                Width = Inner,
                HeightUnits = DimensionUnitType.RelativeToChildren,
                Height = 10f,
            };
            UiParts.AddInset(grid);

            var cols = new ContainerRuntime
            {
                X = 12f,
                Y = 10f,
                WidthUnits = DimensionUnitType.Absolute,
                Width = Inner - 24f,
                HeightUnits = DimensionUnitType.RelativeToChildren,
                Height = 0f,
                ChildrenLayout = ChildrenLayout.LeftToRightStack,
                StackSpacing = 12f,
            };
            float colW = (Inner - 36f) * 0.5f;
            _leftStats = UiParts.Text(string.Empty, UiStyle.TextLight, UiText.Body);
            _leftStats.WidthUnits = DimensionUnitType.Absolute;
            _leftStats.Width = colW;
            _rightStats = UiParts.Text(string.Empty, UiStyle.TextLight, UiText.Body);
            _rightStats.WidthUnits = DimensionUnitType.Absolute;
            _rightStats.Width = colW;
            cols.Children.Add(_leftStats);
            cols.Children.Add(_rightStats);
            grid.Children.Add(cols);
            body.Children.Add(grid);
            body.Children.Add(Ui.Window.Gap(8f));

            var legendBox = new ContainerRuntime
            {
                WidthUnits = DimensionUnitType.Absolute,
                Width = Inner,
                HeightUnits = DimensionUnitType.RelativeToChildren,
                Height = 6f,
            };
            UiParts.AddFill(legendBox, UiStyle.Card, UiStyle.CardBorder);
            _topLegend = UiParts.Text(string.Empty, UiStyle.TextBright, UiText.SmallBold);
            _topLegend.X = 10f;
            _topLegend.Y = 6f;
            _topLegend.WidthUnits = DimensionUnitType.Absolute;
            _topLegend.Width = Inner - 20f;
            legendBox.Children.Add(_topLegend);
            body.Children.Add(legendBox);
            body.Children.Add(Ui.Window.Gap(12f));

            var footer = new ContainerRuntime { WidthUnits = DimensionUnitType.Absolute, Width = Inner, Height = 34f };
            LegendsButton = UiParts.Button("Hall of Legends", 142f, 32f, UiText.SmallBold);
            LegendsButton.Click += (_, _) =>
            {
                Close();
                HallOfLegendsRequested?.Invoke();
            };
            footer.Children.Add(LegendsButton.Visual);

            ReturnToTitleButton = UiParts.Button("Return to Title", 136f, 32f, UiText.SmallBold);
            ReturnToTitleButton.X = 152f;
            ReturnToTitleButton.Click += (_, _) =>
            {
                Close();
                ReturnToTitleRequested?.Invoke();
            };
            footer.Children.Add(ReturnToTitleButton.Visual);

            ContinueButton = UiParts.PrimaryButton("Continue Playing", 160f, 32f, UiText.StatusBold);
            ContinueButton.Visual.XUnits = GeneralUnitType.PixelsFromLarge;
            ContinueButton.Visual.XOrigin = HorizontalAlignment.Right;
            ContinueButton.Click += (_, _) =>
            {
                Close();
                ContinueRequested?.Invoke();
            };
            footer.Children.Add(ContinueButton.Visual);
            body.Children.Add(footer);

            ui?.Root.Children.Add(Window.Veil);
            Window.IsShown = false;
        }

        public Window Window { get; }
        public VictoryModalModel Model { get; }
        public Button LegendsButton { get; }
        public Button ContinueButton { get; }
        public Button ReturnToTitleButton { get; }
        public bool IsOpen => Window.IsShown;
        public event Action HallOfLegendsRequested;
        public event Action ContinueRequested;
        public event Action ReturnToTitleRequested;

        public void Open(DashboardContext context)
        {
            Model.Refresh(context);
            UiParts.SetText(_subtitle, $"{Model.OutpostName} · {Model.SeedText}");
            UiParts.SetText(_leftStats, Invariant($"Days elapsed: {Model.DaysElapsed}\nFloors cleared: {Model.FloorsCleared}\nBosses slain: {Model.BossesSlain}\nNemeses slain: {Model.NamedSlain}"));
            UiParts.SetText(_rightStats, Invariant($"Living veterans: {Model.LivingVeterans}\nFallen crawlers: {Model.FallenCount}\nMasterpieces: {Model.MasterpiecesCrafted}\nSalvage refund: {Model.TotalSalvageRefundGold}g"));
            UiParts.SetText(_topLegend, $"Top Legend: {Model.TopVeteranSummary}");
            Window.IsShown = true;
            Window.Veil.UpdateLayout();
            Window.SnapToPixels();
        }

        public bool Close()
        {
            if (!Window.IsShown) return false;
            Window.IsShown = false;
            return true;
        }
    }
}
