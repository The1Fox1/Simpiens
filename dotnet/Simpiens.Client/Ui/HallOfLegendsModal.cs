using System;
using Gum.Converters;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.GueDeriving;
using Gum.Managers;
using Gum.Wireframe;
using RenderingLibrary.Graphics;
using Simpiens.Presentation.Art;
using Simpiens.Presentation.Dashboard;
using static System.FormattableString;

namespace Simpiens.Client.Ui
{
    /// <summary>
    /// Dedicated 5-tab Hall of Legends modal accessible from Pause Menu, Ledger header, Victory modal, and alerts (Epic 12, D3.3, Q7).
    /// </summary>
    public sealed class HallOfLegendsModal
    {
        public const float Width = 760f;
        private const float Inner = Width - 2f * Window.Padding;
        private const float ListHeight = 360f;

        private readonly TextRuntime _summary, _empty;
        private readonly GraphicalUiElement _list;
        private readonly Button[] _tabs = new Button[5];
        private DashboardContext _context;

        public HallOfLegendsModal(UiLayer ui)
        {
            Model = new HallOfLegendsModel();
            Window = new Window("hall-of-legends-modal", "HALL OF LEGENDS", "Heroes, relics, foes, and milestones of the run", Width, UiKit.FrameSteel, UiKit.Shield, fullScreenVeil: true);
            Window.CloseButton.Click += (_, _) => Close();

            var body = Window.Body;
            _summary = UiParts.Text(string.Empty, UiStyle.TextSecondary, UiText.Small);
            _summary.WidthUnits = DimensionUnitType.Absolute;
            _summary.Width = Inner;
            body.Children.Add(_summary);
            body.Children.Add(Ui.Window.Gap(6f));

            var tabBar = new ContainerRuntime { WidthUnits = DimensionUnitType.Absolute, Width = Inner, Height = 34f };
            UiParts.AddInset(tabBar);
            var tabRow = UiParts.Row(4f);
            tabRow.X = 4f;
            string[] labels = { "Veterans", "Masterpieces", "Slain Foes", "Fallen", "Milestones" };
            float[] widths = { 104f, 126f, 114f, 92f, 114f };
            for (int i = 0; i < 5; i++)
            {
                var tab = (LegendsTab)i;
                var btn = UiParts.Button(labels[i], widths[i], 26f, UiText.SmallBold);
                btn.Click += (_, _) =>
                {
                    Model.ActiveTab = tab;
                    Bind();
                };
                _tabs[i] = btn;
                tabRow.Children.Add(btn.Visual);
            }
            tabBar.Children.Add(tabRow);
            body.Children.Add(tabBar);
            body.Children.Add(Ui.Window.Gap(8f));

            _empty = UiParts.Text(string.Empty, UiStyle.TextMuted, UiText.Body);
            _empty.WidthUnits = DimensionUnitType.Absolute;
            _empty.Width = Inner;
            _empty.Visible = false;
            body.Children.Add(_empty);

            var scroll = new ScrollViewer();
            scroll.Visual.WidthUnits = DimensionUnitType.Absolute;
            scroll.Width = Inner;
            scroll.Visual.HeightUnits = DimensionUnitType.Absolute;
            scroll.Height = ListHeight;
            _list = scroll.InnerPanel;
            _list.ChildrenLayout = ChildrenLayout.TopToBottomStack;
            _list.StackSpacing = 4f;
            body.Children.Add(scroll.Visual);
            body.Children.Add(Ui.Window.Gap(8f));

            var footer = new ContainerRuntime { WidthUnits = DimensionUnitType.Absolute, Width = Inner, Height = 32f };
            CloseButton = UiParts.Button("Close", 110f, 30f, UiText.StatusBold);
            CloseButton.Visual.XUnits = GeneralUnitType.PixelsFromLarge;
            CloseButton.Visual.XOrigin = HorizontalAlignment.Right;
            CloseButton.Click += (_, _) => Close();
            footer.Children.Add(CloseButton.Visual);
            body.Children.Add(footer);

            ui?.Root.Children.Add(Window.Veil);
            Window.IsShown = false;
        }

        public Window Window { get; }
        public HallOfLegendsModel Model { get; }
        public Button CloseButton { get; }
        public bool IsOpen => Window.IsShown;
        public int ShownRows { get; private set; }
        public event Action Closed;

        public void Open(DashboardContext context, LegendsTab tab = LegendsTab.Veterans)
        {
            _context = context;
            Model.ActiveTab = tab;
            Model.Refresh(context);
            Bind();
            Window.IsShown = true;
            Window.Veil.UpdateLayout();
            Window.SnapToPixels();
        }

        public void SelectTab(LegendsTab tab)
        {
            Model.ActiveTab = tab;
            if (_context != null) Model.Refresh(_context);
            Bind();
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
            UiParts.SetText(_summary, Invariant($"{Model.OutpostName} · {Model.CurrentFloorLabel} · {Model.DaysElapsedText} · {Model.FloorsCleared} floors cleared"));
            for (int i = 0; i < _tabs.Length; i++)
                StoneSkin.SetActive(_tabs[i], (int)Model.ActiveTab == i);

            _list.Children.Clear();
            ShownRows = 0;
            float rowW = Inner - 18f;

            switch (Model.ActiveTab)
            {
                case LegendsTab.Veterans:
                    if (Model.Veterans.Count == 0) ShowEmpty("No living residents recorded yet.");
                    else
                    {
                        _empty.Visible = false;
                        for (int i = 0; i < Model.Veterans.Count; i++)
                        {
                            var v = Model.Veterans[i];
                            string right = Invariant($"{v.BestSkillText} · {v.Kills} kills · {v.Scars} scars");
                            AddRow(rowW, v.Name, Invariant($"{v.StandingText} · {v.RoleText}"), right, v.HasEpithet ? UiStyle.Accent : UiStyle.TextBright);
                        }
                    }
                    break;
                case LegendsTab.Masterpieces:
                    if (Model.Masterpieces.Count == 0) ShowEmpty("No masterpieces forged yet. Inspired Journeymen create them at workshops.");
                    else
                    {
                        _empty.Visible = false;
                        for (int i = 0; i < Model.Masterpieces.Count; i++)
                        {
                            var m = Model.Masterpieces[i];
                            string sub = Invariant($"{m.ItemName} · Forged by {m.MakerName}");
                            string right = Invariant($"{m.LocationText} · {m.Kills} kills");
                            AddRow(rowW, m.Title, sub, right, UiStyle.Accent);
                        }
                    }
                    break;
                case LegendsTab.SlainFoes:
                    if (Model.SlainFoes.Count == 0) ShowEmpty("No bosses or named nemeses have been slain yet.");
                    else
                    {
                        _empty.Visible = false;
                        for (int i = 0; i < Model.SlainFoes.Count; i++)
                        {
                            var s = Model.SlainFoes[i];
                            string sub = Invariant($"{s.KindTag} · Floor {s.FloorIndex} · Day {s.Day}");
                            string right = $"Slain by {s.SlayerName}";
                            AddRow(rowW, s.Name, sub, right, UiStyle.Danger);
                        }
                    }
                    break;
                case LegendsTab.Fallen:
                    if (Model.Fallen.Count == 0) ShowEmpty("No crawlers have fallen. May the lanterns burn bright.");
                    else
                    {
                        _empty.Visible = false;
                        for (int i = 0; i < Model.Fallen.Count; i++)
                        {
                            var f = Model.Fallen[i];
                            AddRow(rowW, f.Name, f.CauseText, Invariant($"Day {f.Day}"), UiStyle.TextSecondary);
                        }
                    }
                    break;
                case LegendsTab.Milestones:
                    if (Model.Milestones.Count == 0) ShowEmpty("No milestones recorded yet.");
                    else
                    {
                        _empty.Visible = false;
                        for (int i = 0; i < Model.Milestones.Count; i++)
                        {
                            var m = Model.Milestones[i];
                            string right = m.FloorIndex > 0 ? Invariant($"Floor {m.FloorIndex} · Day {m.Day}") : string.Empty;
                            AddRow(rowW, m.Title, m.Detail, right, UiStyle.Success);
                        }
                    }
                    break;
            }
        }

        private void ShowEmpty(string message)
        {
            UiParts.SetText(_empty, message);
            _empty.Visible = true;
        }

        private void AddRow(float width, string title, string subtitle, string rightText, Microsoft.Xna.Framework.Color titleColor)
        {
            var row = new ContainerRuntime
            {
                WidthUnits = DimensionUnitType.Absolute,
                Width = width,
                Height = 38f,
            };
            UiParts.AddFill(row, UiStyle.Card, UiStyle.CardBorder);

            var left = UiParts.Column(1f);
            left.X = 10f;
            left.WidthUnits = DimensionUnitType.Absolute;
            left.Width = width - 230f;
            UiParts.CentreVertically(left);
            left.Children.Add(UiParts.Text(title, titleColor, UiText.SmallBold));
            var sub = UiParts.Text(subtitle, UiStyle.TextSecondary, UiText.Small);
            sub.WidthUnits = DimensionUnitType.Absolute;
            sub.Width = width - 230f;
            left.Children.Add(sub);
            row.Children.Add(left);

            if (!string.IsNullOrEmpty(rightText))
            {
                var right = UiParts.Text(rightText, UiStyle.TextLight, UiText.Small);
                right.XUnits = GeneralUnitType.PixelsFromLarge;
                right.XOrigin = HorizontalAlignment.Right;
                right.X = -10f;
                UiParts.CentreVertically(right);
                row.Children.Add(right);
            }

            _list.Children.Add(row);
            ShownRows++;
        }
    }
}
