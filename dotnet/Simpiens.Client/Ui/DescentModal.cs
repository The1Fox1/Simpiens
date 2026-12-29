using System;
using System.Collections.Generic;
using Gum.Converters;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.GueDeriving;
using Gum.Managers;
using Gum.Wireframe;
using Microsoft.Xna.Framework;
using RenderingLibrary.Graphics;
using Simpiens.Core.Session;
using Simpiens.Presentation.Art;
using Simpiens.Presentation.Dashboard;
using Simpiens.Simulation;
using static System.FormattableString;

namespace Simpiens.Client.Ui
{
    /// <summary>
    /// Descent Packing / Confirmation modal shown after breaching a floor's gate (Epic 12, D3.3, Q2-Q4).
    /// Displays carried gold/salvage/loan/stock/masterpieces, descending roster with Story Director reasons,
    /// staying-behind count, new arrivals, and a one-way warning before committing relocation.
    /// </summary>
    public sealed class DescentModal
    {
        public const float Width = 640f;
        private const float Inner = Width - 2f * Window.Padding;
        private const float RosterHeight = 200f;

        private readonly TextRuntime _subtitle, _carriesText, _resetsText, _countsText, _warningText, _statusText;
        private readonly GraphicalUiElement _rosterList;
        private readonly List<ContainerRuntime> _rosterRows = new List<ContainerRuntime>(16);

        public DescentModal(UiLayer ui)
        {
            Model = new DescentModalModel();
            Window = new Window("descent-modal", "PREPARE DESCENT", "Relocate your outpost deeper", Width, UiKit.FrameSteel, UiKit.Shield, fullScreenVeil: true);
            Window.CloseButton.Click += (_, _) => Close();

            var body = Window.Body;
            _subtitle = UiParts.Text(string.Empty, UiStyle.TextSecondary, UiText.Small);
            _subtitle.WidthUnits = DimensionUnitType.Absolute;
            _subtitle.Width = Inner;
            body.Children.Add(_subtitle);
            body.Children.Add(Ui.Window.Gap(6f));

            // Two side-by-side summary plaques: Carries | Resets
            var summary = new ContainerRuntime
            {
                WidthUnits = DimensionUnitType.Absolute,
                Width = Inner,
                HeightUnits = DimensionUnitType.RelativeToChildren,
                Height = 0f,
                ChildrenLayout = ChildrenLayout.LeftToRightStack,
                StackSpacing = 10f,
            };
            float halfW = (Inner - 10f) * 0.5f;

            var carriesBox = MakeSummaryBox(halfW, "CARRIES DOWN", UiStyle.Success, out _carriesText);
            var resetsBox = MakeSummaryBox(halfW, "RESETS ON UPPER FLOOR", UiStyle.Warning, out _resetsText);
            summary.Children.Add(carriesBox);
            summary.Children.Add(resetsBox);
            body.Children.Add(summary);
            body.Children.Add(Ui.Window.Gap(8f));

            body.Children.Add(Ui.Window.SubHeader("DESCENDING COMPANY"));
            _countsText = UiParts.Text(string.Empty, UiStyle.TextSecondary, UiText.Small);
            _countsText.WidthUnits = DimensionUnitType.Absolute;
            _countsText.Width = Inner;
            body.Children.Add(_countsText);
            body.Children.Add(Ui.Window.Gap(4f));

            var scroll = new ScrollViewer();
            scroll.Visual.WidthUnits = DimensionUnitType.Absolute;
            scroll.Width = Inner;
            scroll.Visual.HeightUnits = DimensionUnitType.Absolute;
            scroll.Height = RosterHeight;
            _rosterList = scroll.InnerPanel;
            _rosterList.ChildrenLayout = ChildrenLayout.TopToBottomStack;
            _rosterList.StackSpacing = 3f;
            body.Children.Add(scroll.Visual);
            body.Children.Add(Ui.Window.Gap(8f));

            var warningBox = new ContainerRuntime
            {
                WidthUnits = DimensionUnitType.Absolute,
                Width = Inner,
                HeightUnits = DimensionUnitType.RelativeToChildren,
                Height = 6f,
            };
            UiParts.AddFill(warningBox, UiParts.Alpha(UiStyle.Danger, 0.16f), UiStyle.Danger);
            _warningText = UiParts.Text(string.Empty, UiStyle.Warning, UiText.SmallBold);
            _warningText.X = 8f;
            _warningText.Y = 5f;
            _warningText.WidthUnits = DimensionUnitType.Absolute;
            _warningText.Width = Inner - 16f;
            warningBox.Children.Add(_warningText);
            body.Children.Add(warningBox);
            body.Children.Add(Ui.Window.Gap(8f));

            _statusText = UiParts.Text(string.Empty, UiStyle.Danger, UiText.Small);
            _statusText.WidthUnits = DimensionUnitType.Absolute;
            _statusText.Width = Inner;
            body.Children.Add(_statusText);
            body.Children.Add(Ui.Window.Gap(4f));

            var footer = new ContainerRuntime { WidthUnits = DimensionUnitType.Absolute, Width = Inner, Height = 34f };
            ConfirmButton = UiParts.PrimaryButton("Descend", 210f, 32f, UiText.StatusBold);
            ConfirmButton.Visual.XUnits = GeneralUnitType.PixelsFromLarge;
            ConfirmButton.Visual.XOrigin = HorizontalAlignment.Right;
            ConfirmButton.Click += (_, _) =>
            {
                if (Model.CanDescend) Confirmed?.Invoke();
            };
            footer.Children.Add(ConfirmButton.Visual);

            CancelButton = UiParts.Button("Not Yet", 110f, 32f, UiText.StatusBold);
            CancelButton.Click += (_, _) => Close();
            footer.Children.Add(CancelButton.Visual);
            body.Children.Add(footer);

            ui?.Root.Children.Add(Window.Veil);
            Window.IsShown = false;
        }

        public Window Window { get; }
        public DescentModalModel Model { get; }
        public Button ConfirmButton { get; }
        public Button CancelButton { get; }
        public bool IsOpen => Window.IsShown;
        public event Action Confirmed;
        public event Action Closed;

        public void Open(SessionHost host, ISimulationClock clock = null)
        {
            Model.Refresh(host, clock);
            Bind();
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

        private void Bind()
        {
            if (Model.CanDescend)
            {
                UiParts.SetText(_subtitle, $"{Model.ToFloorName} · Calendar continues ({Model.CalendarText})");
                ConfirmButton.Text = $"Descend to Floor {Model.ToFloorIndex}";
                ConfirmButton.IsEnabled = true;
                UiParts.SetText(_statusText, string.Empty);
            }
            else
            {
                UiParts.SetText(_subtitle, $"Floor {Model.FromFloorIndex} · Calendar ({Model.CalendarText})");
                ConfirmButton.Text = "Descent Unavailable";
                ConfirmButton.IsEnabled = false;
                UiParts.SetText(_statusText, Model.Refusal);
            }

            string loanLine = Model.CarriedLoanBalance > 0 ? $"\nLoan carried: {Model.CarriedLoanBalance}g" : string.Empty;
            UiParts.SetText(_carriesText, Invariant($"Treasury: {Model.CarriedTreasuryGold}g (+{Model.OpenBountyRefundGold}g bounties)\nSalvage refund (50%): +{Model.SalvageRefundGold}g\nArriving total: {Model.TotalArrivingTreasury}g\nStock: {Model.CarriedStockUnits} units · {Model.CarriedMasterpieces} masterpieces{loanLine}"));
            UiParts.SetText(_resetsText, Invariant($"Map, fog & bounties reset.\nBuildings, stations & decor cleared.\nStaying behind: {Model.StayingCount}\nFresh Floor {Model.ToFloorIndex} arrivals: +{Model.NewArrivalsCount}"));
            UiParts.SetText(_countsText, Invariant($"Descending {Model.Descending.Count}: {Model.GuildCount} guild · {Model.ArtisanCount} artisans · {Model.PartnerCount} partners · {Model.StoryFollowerCount} followers"));
            UiParts.SetText(_warningText, Model.WarningText);

            RebuildRoster();
        }

        private void RebuildRoster()
        {
            _rosterList.Children.Clear();
            _rosterRows.Clear();
            float rowW = Inner - 18f;
            for (int i = 0; i < Model.Descending.Count; i++)
            {
                var c = Model.Descending[i];
                var row = new ContainerRuntime
                {
                    WidthUnits = DimensionUnitType.Absolute,
                    Width = rowW,
                    Height = 26f,
                };
                UiParts.AddFill(row, UiStyle.Card, UiStyle.CardBorder);

                var name = UiParts.Text(c.GivenName, UiStyle.TextBright, UiText.SmallBold);
                name.X = 8f;
                UiParts.CentreVertically(name);
                row.Children.Add(name);

                var role = UiParts.Text(DescentModalModel.RoleLabel(c.Role), RoleColor(c.Role), UiText.SmallBold);
                role.X = 148f;
                UiParts.CentreVertically(role);
                row.Children.Add(role);

                string reasonText = string.IsNullOrEmpty(c.Reason) ? "Relocating with the outpost" : c.Reason;
                var reason = UiParts.Text(reasonText, UiStyle.TextSecondary, UiText.Small);
                reason.X = 224f;
                reason.WidthUnits = DimensionUnitType.Absolute;
                reason.Width = rowW - 232f;
                UiParts.CentreVertically(reason);
                row.Children.Add(reason);

                _rosterRows.Add(row);
                _rosterList.Children.Add(row);
            }
        }

        private static Color RoleColor(Simpiens.Simulation.Descent.DescentRole role) => role switch
        {
            Simpiens.Simulation.Descent.DescentRole.GuildMember => UiStyle.Accent,
            Simpiens.Simulation.Descent.DescentRole.HiredArtisan => UiStyle.Warning,
            Simpiens.Simulation.Descent.DescentRole.Partner => UiStyle.Success,
            _ => UiStyle.TextLight,
        };

        private static ContainerRuntime MakeSummaryBox(float width, string heading, Color headingColor, out TextRuntime bodyText)
        {
            var box = new ContainerRuntime
            {
                WidthUnits = DimensionUnitType.Absolute,
                Width = width,
                HeightUnits = DimensionUnitType.RelativeToChildren,
                Height = 8f,
            };
            UiParts.AddInset(box);
            var col = UiParts.Column(3f);
            col.X = 8f;
            col.Y = 6f;
            col.WidthUnits = DimensionUnitType.Absolute;
            col.Width = width - 16f;
            col.Children.Add(UiParts.Text(heading, headingColor, UiText.SmallBold));
            bodyText = UiParts.Text(string.Empty, UiStyle.TextLight, UiText.Small);
            bodyText.WidthUnits = DimensionUnitType.Absolute;
            bodyText.Width = width - 16f;
            col.Children.Add(bodyText);
            box.Children.Add(col);
            return box;
        }
    }
}
