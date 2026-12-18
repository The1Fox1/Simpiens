using System;
using System.Collections.Generic;
using Gum.Converters;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.GueDeriving;
using Gum.Managers;
using Microsoft.Xna.Framework;
using RenderingLibrary.Graphics;
using Simpiens.Presentation.Dashboard;

namespace Simpiens.Client.Ui
{
    /// <summary>
    /// Top-left map alert rail (Epic UI-6, UI6-2): displays up to <see cref="AlertModel.MaxVisible"/> clickable
    /// Crisis, Warning, and Milestone alerts when the map is visible, with one-click focus/jump and dismissal.
    /// </summary>
    public sealed class AlertRail
    {
        public const float Width = 310f;
        private const float Padding = 8f, DismissSize = 22f;

        private readonly DashboardModel _model;
        private readonly Action _onChanged;
        private readonly ContainerRuntime _headerRow;
        private readonly Button _clearAll;
        private readonly List<AlertCard> _cards = new List<AlertCard>(AlertModel.MaxVisible);

        public AlertRail(DashboardModel model, Action onChanged)
        {
            _model = model;
            _onChanged = onChanged;

            Root = UiParts.Column(6f);
            Root.Name = "alert-rail";
            Root.XUnits = GeneralUnitType.PixelsFromSmall;
            Root.XOrigin = HorizontalAlignment.Left;
            Root.X = 16f;
            Root.YUnits = GeneralUnitType.PixelsFromSmall;
            Root.YOrigin = VerticalAlignment.Top;
            Root.Y = HeaderBar.Height + 12f;
            Root.WidthUnits = DimensionUnitType.Absolute;
            Root.Width = Width;
            Root.Visible = false;

            _headerRow = new ContainerRuntime
            {
                WidthUnits = DimensionUnitType.Absolute,
                Width = Width,
                Height = 22f,
            };
            var headerLabel = UiParts.Text("ALERTS", UiStyle.TextMuted, UiText.SmallBold);
            headerLabel.Y = 3f;
            _headerRow.Children.Add(headerLabel);

            _clearAll = UiParts.Button("Clear all", 72f, 22f, UiText.Small);
            _clearAll.Visual.XUnits = GeneralUnitType.PixelsFromLarge;
            _clearAll.Visual.XOrigin = HorizontalAlignment.Right;
            _clearAll.Visual.X = 0f;
            _clearAll.Click += (_, _) =>
            {
                _model.Alerts.DismissAll();
                Dismissed?.Invoke();
                _onChanged?.Invoke();
            };
            _headerRow.Children.Add(_clearAll.Visual);
            Root.Children.Add(_headerRow);

            for (int i = 0; i < AlertModel.MaxVisible; i++)
            {
                int slot = i;
                var card = BuildCard(slot);
                _cards.Add(card);
                Root.Children.Add(card.Container);
            }

            Bind();
        }

        public ContainerRuntime Root { get; }
        public Action Activated { get; set; }
        public Action Dismissed { get; set; }

        public int ShownCount
        {
            get
            {
                if (!Root.Visible) return 0;
                int count = 0;
                for (int i = 0; i < _cards.Count; i++)
                    if (_cards[i].Container.Visible) count++;
                return count;
            }
        }

        public string CardTitle(int index) => (uint)index < (uint)_cards.Count ? _cards[index].Title.Text : string.Empty;
        public string CardDetail(int index) => (uint)index < (uint)_cards.Count ? _cards[index].Detail.Text : string.Empty;

        public void ClickCard(int index)
        {
            if ((uint)index >= (uint)_cards.Count || !_cards[index].Container.Visible) return;
            _model.Alerts.Activate(index);
            _onChanged?.Invoke();
        }

        public void DismissCard(int index)
        {
            if ((uint)index >= (uint)_cards.Count || !_cards[index].Container.Visible) return;
            _model.Alerts.Dismiss(index);
            _onChanged?.Invoke();
        }

        public void ClearAll()
        {
            _model.Alerts.DismissAll();
            _onChanged?.Invoke();
        }

        public void Bind()
        {
            var items = _model.Alerts.Items;
            bool show = !_model.PanelsVisible && !_model.AnyWindowOpen && items.Count > 0;
            if (Root.Visible != show) Root.Visible = show;
            if (!show) return;

            _clearAll.Visual.Visible = items.Count > 1;
            int count = Math.Min(items.Count, _cards.Count);
            for (int i = 0; i < _cards.Count; i++)
            {
                var card = _cards[i];
                if (i < count)
                {
                    var item = items[i];
                    if (!card.Container.Visible) card.Container.Visible = true;
                    card.Stripe.FillColor = SeverityColor(item.Severity);
                    UiParts.SetText(card.Title, item.Title);
                    UiParts.SetText(card.TimeAgo, item.TimeAgo);
                    UiParts.SetText(card.Detail, item.Detail);
                }
                else
                {
                    if (card.Container.Visible) card.Container.Visible = false;
                }
            }
        }

        private AlertCard BuildCard(int slot)
        {
            var box = new ContainerRuntime
            {
                WidthUnits = DimensionUnitType.Absolute,
                Width = Width,
                HeightUnits = DimensionUnitType.RelativeToChildren,
                Height = Padding,
                HasEvents = true,
                Visible = false,
            };
            UiParts.AddFill(box, UiParts.Alpha(UiStyle.Panel, 0.94f), UiStyle.Border);

            var stripe = new RectangleRuntime
            {
                IsFilled = true,
                StrokeWidth = 0,
                FillColor = UiStyle.Accent,
                Width = 3f,
                HeightUnits = DimensionUnitType.RelativeToParent,
                Height = 0f,
            };
            box.Children.Add(stripe);

            float textWidth = Width - Padding * 2f - DismissSize - 10f;
            var body = new ContainerRuntime
            {
                X = 10f,
                Y = Padding,
                WidthUnits = DimensionUnitType.Absolute,
                Width = textWidth,
                HeightUnits = DimensionUnitType.RelativeToChildren,
                Height = 0f,
                ChildrenLayout = ChildrenLayout.TopToBottomStack,
                StackSpacing = 2f,
            };

            var topRow = new ContainerRuntime
            {
                WidthUnits = DimensionUnitType.Absolute,
                Width = textWidth,
                HeightUnits = DimensionUnitType.RelativeToChildren,
                Height = 0f,
            };
            var title = UiParts.Text(string.Empty, UiStyle.TextBright, UiText.SmallBold);
            title.WidthUnits = DimensionUnitType.Absolute;
            title.Width = textWidth - 46f;
            topRow.Children.Add(title);

            var timeAgo = UiParts.Text(string.Empty, UiStyle.TextMuted, UiText.Small);
            timeAgo.XUnits = GeneralUnitType.PixelsFromLarge;
            timeAgo.XOrigin = HorizontalAlignment.Right;
            timeAgo.X = 0f;
            topRow.Children.Add(timeAgo);
            body.Children.Add(topRow);

            var detail = UiParts.Text(string.Empty, UiStyle.TextSecondary, UiText.Small);
            detail.WidthUnits = DimensionUnitType.Absolute;
            detail.Width = textWidth;
            body.Children.Add(detail);

            box.Click += (_, _) =>
            {
                _model.Alerts.Activate(slot);
                Activated?.Invoke();
                _onChanged?.Invoke();
            };
            box.Children.Add(body);

            var dismiss = UiParts.Button("x", DismissSize, DismissSize, UiText.SmallBold);
            dismiss.Visual.XUnits = GeneralUnitType.PixelsFromLarge;
            dismiss.Visual.XOrigin = HorizontalAlignment.Right;
            dismiss.Visual.X = -6f;
            dismiss.Visual.Y = Padding;
            dismiss.Click += (_, _) =>
            {
                _model.Alerts.Dismiss(slot);
                Dismissed?.Invoke();
                _onChanged?.Invoke();
            };
            box.Children.Add(dismiss.Visual);

            return new AlertCard(box, stripe, title, timeAgo, detail);
        }

        private static Color SeverityColor(AlertSeverity severity) => severity switch
        {
            AlertSeverity.Crisis => UiStyle.Danger,
            AlertSeverity.Warning => UiStyle.Warning,
            _ => UiStyle.Accent,
        };

        private sealed record AlertCard(ContainerRuntime Container, RectangleRuntime Stripe, TextRuntime Title, TextRuntime TimeAgo, TextRuntime Detail);
    }
}
