using System;
using System.Collections.Generic;
using Gum.Converters;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.GueDeriving;
using Gum.Managers;
using RenderingLibrary.Graphics;
using Simpiens.Presentation.Dashboard;

namespace Simpiens.Client.Ui
{
    /// <summary>
    /// Dismissible dawn digest overlay ("Yesterday at the outpost") styled in Lantern &amp; Stone (Epic LIFE-2, L6.6, Q10).
    /// Preallocates five clickable highlight rows that jump to the actor on the map and dismiss the card.
    /// </summary>
    public sealed class MorningCardView
    {
        public const float Width = 460f;

        private readonly DashboardModel _model;
        private readonly TextRuntime _title;
        private readonly List<(ContainerRuntime Row, TextRuntime Text)> _rows = new List<(ContainerRuntime, TextRuntime)>(MorningCardModel.MaxEntries);

        public MorningCardView(UiLayer ui, DashboardModel model, Action onChanged = null)
        {
            _model = model ?? throw new ArgumentNullException(nameof(model));
            Root = new ContainerRuntime
            {
                Name = "morning-card-root",
                Width = Width,
                HeightUnits = DimensionUnitType.RelativeToChildren,
                Height = 20f,
                XUnits = GeneralUnitType.PixelsFromMiddle,
                XOrigin = HorizontalAlignment.Center,
                YUnits = GeneralUnitType.PixelsFromMiddle,
                YOrigin = VerticalAlignment.Center,
                Visible = false,
                HasEvents = true,
            };
            UiParts.AddFrame(Root);

            var column = UiParts.Column(8f);
            column.X = 16f;
            column.Y = 14f;
            column.WidthUnits = DimensionUnitType.RelativeToParent;
            column.Width = -32f;

            _title = UiParts.Text("YESTERDAY AT THE OUTPOST", UiStyle.Accent, UiText.Heading);
            column.Children.Add(_title);

            for (int i = 0; i < MorningCardModel.MaxEntries; i++)
            {
                int idx = i;
                var row = new ContainerRuntime
                {
                    WidthUnits = DimensionUnitType.RelativeToParent,
                    Width = 0f,
                    HeightUnits = DimensionUnitType.RelativeToChildren,
                    Height = 6f,
                    HasEvents = true,
                    Visible = false,
                };
                var text = UiParts.Text(string.Empty, UiStyle.TextLight, UiText.Small);
                text.WidthUnits = DimensionUnitType.RelativeToParent;
                text.Width = 0f;
                row.Children.Add(text);
                row.Click += (_, _) =>
                {
                    var card = _model.MorningCard;
                    if (idx >= card.Entries.Count) return;
                    var entry = card.Entries[idx];
                    if (entry.CanLocate) _model.FindOnMap(entry.ActorId);
                    card.Dismiss();
                    Bind();
                    onChanged?.Invoke();
                };
                _rows.Add((row, text));
                column.Children.Add(row);
            }

            DismissButton = UiParts.Button("Dismiss", 96f, 26f, UiText.SmallBold);
            DismissButton.Click += (_, _) =>
            {
                _model.MorningCard.Dismiss();
                Bind();
                onChanged?.Invoke();
            };
            column.Children.Add(DismissButton.Visual);
            column.Children.Add(Window.Gap(4f));
            Root.Children.Add(column);
            ui?.Root.Children.Add(Root);
        }

        public ContainerRuntime Root { get; }
        public Button DismissButton { get; }
        public bool Shown => Root.Visible;
        public string TitleShown => _title.Text;

        public bool Close()
        {
            if (!_model.MorningCard.IsOpen) return false;
            _model.MorningCard.Dismiss();
            Bind();
            return true;
        }

        public void Bind()
        {
            var card = _model.MorningCard;
            bool show = card.IsOpen;
            if (Root.Visible != show) Root.Visible = show;
            if (!show) return;

            UiParts.SetText(_title, card.Title);
            for (int i = 0; i < _rows.Count; i++)
            {
                if (i < card.Entries.Count)
                {
                    UiParts.SetText(_rows[i].Text, card.Entries[i].Text);
                    if (!_rows[i].Row.Visible) _rows[i].Row.Visible = true;
                }
                else if (_rows[i].Row.Visible)
                {
                    _rows[i].Row.Visible = false;
                }
            }
        }
    }
}
