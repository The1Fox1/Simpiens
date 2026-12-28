using System;
using System.Collections.Generic;
using Gum.Converters;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.GueDeriving;
using Gum.Wireframe;
using Microsoft.Xna.Framework;
using RenderingLibrary.Graphics;
using Simpiens.Presentation.Dashboard;

namespace Simpiens.Client.Ui
{
    /// <summary>
    /// Map right-click context popup (Epic UI-6, UI6-2): lists contextual actions for the clicked crawler, creature,
    /// station, stall, building, or floor sector without opening the full ledger.
    /// </summary>
    public sealed class MapContextMenu
    {
        public const float MenuWidth = 224f;
        private const float Padding = 8f, RowHeight = 26f, Spacing = 4f;

        private readonly DashboardModel _model;
        private readonly Action _onChanged;
        private readonly TextRuntime _title;
        private readonly List<Button> _buttons = new List<Button>(ContextMenuModel.MaxActions);

        public MapContextMenu(DashboardModel model, Action onChanged)
        {
            _model = model;
            _onChanged = onChanged;

            Root = new ContainerRuntime
            {
                Name = "map-context-menu",
                WidthUnits = DimensionUnitType.Absolute,
                Width = MenuWidth,
                HeightUnits = DimensionUnitType.RelativeToChildren,
                Height = Padding,
                HasEvents = true,
                Visible = false,
            };
            UiParts.AddFrame(Root);

            var column = UiParts.Column(Spacing);
            column.X = Padding;
            column.Y = Padding;
            column.WidthUnits = DimensionUnitType.Absolute;
            column.Width = MenuWidth - Padding * 2f;

            _title = UiParts.Text(string.Empty, UiStyle.TextTitle, UiText.SmallBold);
            _title.WidthUnits = DimensionUnitType.Absolute;
            _title.Width = MenuWidth - Padding * 2f;
            column.Children.Add(_title);

            var rule = new RectangleRuntime
            {
                IsFilled = true,
                StrokeWidth = 0,
                FillColor = UiStyle.Border,
                WidthUnits = DimensionUnitType.RelativeToParent,
                Width = 0f,
                HeightUnits = DimensionUnitType.Absolute,
                Height = 1f,
            };
            column.Children.Add(rule);

            for (int i = 0; i < ContextMenuModel.MaxActions; i++)
            {
                int slot = i;
                var button = UiParts.Button(string.Empty, MenuWidth - Padding * 2f, RowHeight, UiText.SmallBold);
                button.Click += (_, _) =>
                {
                    _model.ContextMenu.Execute(slot);
                    ActionTriggered?.Invoke();
                    _onChanged?.Invoke();
                };
                _buttons.Add(button);
                column.Children.Add(button.Visual);
            }

            Root.Children.Add(column);
            Bind();
        }

        public ContainerRuntime Root { get; }
        /// <summary>Optional tooltip overlay set by <see cref="PlayScreen"/>.</summary>
        public Tooltips Tips { get; set; }
        /// <summary>Current Gum UI scale multiplier so raw screen coordinates map into logical canvas space.</summary>
        public float UiScale { get; set; } = 1f;
        /// <summary>Raised when a context menu item runs so UI SFX can click.</summary>
        public Action ActionTriggered { get; set; }
        public bool IsShown => Root.Visible;
        public string TitleShown => _title.Text;
        public int ActionCountShown
        {
            get
            {
                if (!Root.Visible) return 0;
                int count = 0;
                for (int i = 0; i < _buttons.Count; i++)
                    if (_buttons[i].Visual.Visible) count++;
                return count;
            }
        }

        public string ActionLabel(int index) => (uint)index < (uint)_buttons.Count ? _buttons[index].Text : string.Empty;
        public bool ActionEnabled(int index) => (uint)index < (uint)_buttons.Count && _buttons[index].IsEnabled;

        public void TriggerAction(int index)
        {
            if ((uint)index >= (uint)_buttons.Count || !_buttons[index].Visual.Visible || !_buttons[index].IsEnabled) return;
            _model.ContextMenu.Execute(index);
            _onChanged?.Invoke();
        }

        public void Bind()
        {
            var menu = _model.ContextMenu;
            bool show = !_model.PanelsVisible && menu.IsOpen && menu.Actions.Count > 0;
            if (Root.Visible != show) Root.Visible = show;
            if (!show) return;

            UiParts.SetText(_title, menu.Title);
            int count = Math.Min(menu.Actions.Count, _buttons.Count);
            for (int i = 0; i < _buttons.Count; i++)
            {
                var button = _buttons[i];
                if (i < count)
                {
                    var action = menu.Actions[i];
                    if (!button.Visual.Visible) button.Visual.Visible = true;
                    if (!string.Equals(button.Text, action.Label, StringComparison.Ordinal)) button.Text = action.Label;
                    if (button.IsEnabled != action.Enabled) button.IsEnabled = action.Enabled;
                    Tips?.Register(button.Visual, string.IsNullOrEmpty(action.Hint) ? null : action.Hint);
                }
                else
                {
                    if (button.Visual.Visible) button.Visual.Visible = false;
                    Tips?.Register(button.Visual, null);
                }
            }

            float canvasWidth = Root.Parent is GraphicalUiElement parentW && parentW.AbsoluteWidth > 0f ? parentW.AbsoluteWidth : 1280f;
            float canvasHeight = Root.Parent is GraphicalUiElement parentH && parentH.AbsoluteHeight > 0f ? parentH.AbsoluteHeight : 720f;
            float estimatedHeight = Padding * 2f + 22f + count * (RowHeight + Spacing);
            float scale = MathF.Max(1f, UiScale);
            float maxX = Math.Max(8f, canvasWidth - MenuWidth - 8f);
            float maxY = Math.Max(HeaderBar.Height + 4f, canvasHeight - estimatedHeight - 8f);
            Root.X = Math.Clamp(menu.ScreenPosition.X / scale + 4f, 8f, maxX);
            Root.Y = Math.Clamp(menu.ScreenPosition.Y / scale + 4f, HeaderBar.Height + 4f, maxY);
        }
    }
}
