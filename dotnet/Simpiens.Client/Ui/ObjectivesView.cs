using System;
using System.Collections.Generic;
using Gum.Converters;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.GueDeriving;
using RenderingLibrary.Graphics;
using Simpiens.Presentation.Dashboard;
using static System.FormattableString;

namespace Simpiens.Client.Ui
{
    /// <summary>
    /// Collapsible top-right Patron's Objectives card (Epic SHELL, SHL-3, D8).
    /// Added directly inside <see cref="ExpeditionTracker.Column"/> so active expedition trackers push it down cleanly with zero overlap.
    /// </summary>
    public sealed class ObjectivesView
    {
        public const float Width = 280f;
        private const float Inner = Width - 20f;

        private readonly DashboardModel _model;
        private readonly Action _onChanged;
        private readonly TextRuntime _header;
        private readonly ContainerRuntime _list;
        private readonly List<(ContainerRuntime Root, TextRuntime Check, TextRuntime Title, TextRuntime Hint)> _rows =
            new List<(ContainerRuntime, TextRuntime, TextRuntime, TextRuntime)>(ObjectivesModel.MilestoneCount);

        public ObjectivesView(DashboardModel model, Action onChanged)
        {
            _model = model ?? throw new ArgumentNullException(nameof(model));
            _onChanged = onChanged;

            Root = new ContainerRuntime
            {
                Name = "objectives-card",
                Width = Width,
                HeightUnits = DimensionUnitType.RelativeToChildren,
                Height = 14f,
                HasEvents = true,
                Visible = false,
            };
            UiParts.AddFill(Root, UiParts.Alpha(UiStyle.Panel, 0.94f), UiStyle.Border);

            var column = UiParts.Column(4f);
            column.X = 10f;
            column.Y = 8f;
            column.WidthUnits = DimensionUnitType.Absolute;
            column.Width = Inner;

            var headerRow = new ContainerRuntime { WidthUnits = DimensionUnitType.Absolute, Width = Inner, Height = 22f };
            _header = UiParts.Text("OBJECTIVES (0/6)", UiStyle.Accent, UiText.SmallBold);
            UiParts.CentreVertically(_header);
            headerRow.Children.Add(_header);

            CollapseButton = UiParts.Button("-", 22f, 20f, UiText.SmallBold);
            CollapseButton.Visual.XUnits = GeneralUnitType.PixelsFromLarge;
            CollapseButton.Visual.XOrigin = HorizontalAlignment.Right;
            CollapseButton.Visual.X = -26f;
            UiParts.CentreVertically(CollapseButton.Visual);
            CollapseButton.Click += (_, _) =>
            {
                _model.Objectives.ToggleCollapsed();
                Bind();
                _onChanged?.Invoke();
            };
            headerRow.Children.Add(CollapseButton.Visual);

            DismissButton = UiParts.Button("x", 22f, 20f, UiText.SmallBold);
            DismissButton.Visual.XUnits = GeneralUnitType.PixelsFromLarge;
            DismissButton.Visual.XOrigin = HorizontalAlignment.Right;
            UiParts.CentreVertically(DismissButton.Visual);
            DismissButton.Click += (_, _) =>
            {
                _model.Objectives.DismissCard();
                Bind();
                _onChanged?.Invoke();
            };
            headerRow.Children.Add(DismissButton.Visual);
            column.Children.Add(headerRow);

            _list = UiParts.Column(3f);
            _list.WidthUnits = DimensionUnitType.Absolute;
            _list.Width = Inner;
            for (int i = 0; i < ObjectivesModel.MilestoneCount; i++)
            {
                int idx = i;
                var row = new ContainerRuntime
                {
                    WidthUnits = DimensionUnitType.Absolute,
                    Width = Inner,
                    HeightUnits = DimensionUnitType.RelativeToChildren,
                    Height = 6f,
                    HasEvents = true,
                };
                UiParts.AddFill(row, UiParts.Alpha(UiStyle.Card, 0.72f), UiStyle.CardBorder);

                var rowCol = UiParts.Column(1f);
                rowCol.X = 6f;
                rowCol.Y = 3f;
                rowCol.WidthUnits = DimensionUnitType.Absolute;
                rowCol.Width = Inner - 12f;

                var top = UiParts.TopRow(6f);
                var check = UiParts.Text("[ ]", UiStyle.TextMuted, UiText.Badge);
                var title = UiParts.Text(string.Empty, UiStyle.TextBright, UiText.SmallBold);
                top.Children.Add(check);
                top.Children.Add(title);
                rowCol.Children.Add(top);

                var hint = UiParts.Text(string.Empty, UiStyle.TextSecondary, UiText.Badge);
                hint.WidthUnits = DimensionUnitType.Absolute;
                hint.Width = Inner - 12f;
                hint.Visible = false;
                rowCol.Children.Add(hint);

                row.Children.Add(rowCol);
                row.Click += (_, _) =>
                {
                    _model.Objectives.Activate(idx);
                    _onChanged?.Invoke();
                };
                _rows.Add((row, check, title, hint));
                _list.Children.Add(row);
            }
            column.Children.Add(_list);
            Root.Children.Add(column);

            Bind();
        }

        public ContainerRuntime Root { get; }
        public Button CollapseButton { get; }
        public Button DismissButton { get; }
        public bool IsShown => Root.Visible;
        public bool IsCollapsed => _model.Objectives.Collapsed;
        public string HeaderText => _header.Text;

        public void ClickRow(int index)
        {
            if ((uint)index >= (uint)_rows.Count) return;
            _model.Objectives.Activate(index);
            _onChanged?.Invoke();
        }

        public void Bind()
        {
            var obj = _model.Objectives;
            bool show = obj.ShowCard;
            if (Root.Visible != show) Root.Visible = show;
            if (!show) return;

            UiParts.SetText(_header, Invariant($"OBJECTIVES ({obj.CompletedCount}/{ObjectivesModel.MilestoneCount})"));
            CollapseButton.Text = obj.Collapsed ? "+" : "-";
            if (_list.Visible == obj.Collapsed) _list.Visible = !obj.Collapsed;
            if (obj.Collapsed) return;

            var items = obj.Milestones;
            for (int i = 0; i < _rows.Count && i < items.Count; i++)
            {
                var r = _rows[i];
                var m = items[i];
                UiParts.SetText(r.Check, m.Completed ? "[x]" : "[ ]");
                r.Check.Color = m.Completed ? UiStyle.Success : UiStyle.TextMuted;
                UiParts.SetText(r.Title, m.Title);
                r.Title.Color = m.Completed ? UiStyle.TextMuted : (i == obj.NextIncompleteIndex ? UiStyle.Accent : UiStyle.TextLight);
                bool showHint = i == obj.NextIncompleteIndex && !m.Completed;
                if (r.Hint.Visible != showHint) r.Hint.Visible = showHint;
                if (showHint) UiParts.SetText(r.Hint, m.Hint);
            }
        }
    }
}
