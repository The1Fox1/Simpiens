using System.Collections.Generic;
using System.Text;
using Gum.Converters;
using Gum.DataTypes;
using Gum.GueDeriving;
using Gum.Managers;
using Microsoft.Xna.Framework.Input;
using RenderingLibrary.Graphics;
using Simpiens.Presentation;

namespace Simpiens.Client.Ui
{
    /// <summary>
    /// The key help (Epic UI-Beta B5): F1 shows a panel listing every key binding, read from the bindings themselves so it
    /// can't drift from them, an action a line with its keys. F1 again, or Esc's next window close, hides it.
    /// </summary>
    public sealed class KeyHelpOverlay
    {
        public const float Width = 380f;

        private readonly TextRuntime _lines;

        public KeyHelpOverlay(UiLayer ui)
        {
            Root = new ContainerRuntime
            {
                Width = Width,
                HeightUnits = DimensionUnitType.RelativeToChildren,
                Height = 24f,
                XUnits = GeneralUnitType.PixelsFromMiddle,
                XOrigin = HorizontalAlignment.Center,
                YUnits = GeneralUnitType.PixelsFromMiddle,
                YOrigin = VerticalAlignment.Center,
                HasEvents = true,
                Visible = false,
            };
            UiParts.AddFrame(Root);
            var column = UiParts.Column(8f);
            column.X = 16f;
            column.Y = 14f;
            column.WidthUnits = DimensionUnitType.Absolute;
            column.Width = Width - 32f;
            column.Children.Add(UiParts.Text("KEYS", UiStyle.Accent, UiText.BodyBold));
            _lines = UiParts.Text(string.Empty, UiStyle.TextLight, UiText.Small);
            column.Children.Add(_lines);
            EditInSettingsButton = UiParts.Button("Edit in Settings", 160f, 26f, UiText.SmallBold);
            EditInSettingsButton.Click += (_, _) =>
            {
                Close();
                EditRequested?.Invoke();
            };
            CloseButton = UiParts.Button("Close", 86f, 26f, UiText.SmallBold);
            CloseButton.Click += (_, _) => Close();
            var buttons = UiParts.TopRow(8f);
            buttons.Children.Add(EditInSettingsButton.Visual);
            buttons.Children.Add(CloseButton.Visual);
            column.Children.Add(Window.Gap(4f));
            column.Children.Add(buttons);
            Root.Children.Add(column);
            ui?.Root.Children.Add(Root);
        }

        public ContainerRuntime Root { get; }
        public Gum.Forms.Controls.Button EditInSettingsButton { get; }
        public Gum.Forms.Controls.Button CloseButton { get; }
        public event System.Action EditRequested;

        public bool Shown => Root.Visible;

        /// <summary>What the panel lists, a line per action.</summary>
        public string Text => _lines.Text;

        /// <summary>Shows the bindings, or hides them.</summary>
        public void Toggle(KeyBindings bindings)
        {
            if (Root.Visible)
            {
                Root.Visible = false;
                return;
            }
            UiParts.SetText(_lines, Describe(bindings ?? KeyBindings.Default()));
            Root.Visible = true;
        }

        /// <summary>Closes the key help; false when it wasn't open.</summary>
        public bool Close()
        {
            if (!Root.Visible) return false;
            Root.Visible = false;
            return true;
        }

        /// <summary>Every bound action with its keys, in the actions' order: "Pan left: A, Left".</summary>
        public static string Describe(KeyBindings bindings)
        {
            var keys = new SortedDictionary<InputAction, List<Keys>>();
            foreach (var binding in bindings.All)
            {
                if (!keys.TryGetValue(binding.Action, out var list)) keys[binding.Action] = list = new List<Keys>(2);
                list.Add(binding.Key);
            }
            var text = new StringBuilder();
            foreach (var (action, list) in keys)
            {
                if (text.Length > 0) text.Append('\n');
                text.Append(ActionWords(action)).Append(": ");
                for (int i = 0; i < list.Count; i++) text.Append(i > 0 ? ", " : string.Empty).Append(KeyName(list[i]));
            }
            return text.ToString();
        }

        public static string ActionWords(InputAction action) => action switch
        {
            InputAction.PanLeft => "Pan left",
            InputAction.PanRight => "Pan right",
            InputAction.PanUp => "Pan up",
            InputAction.PanDown => "Pan down",
            InputAction.Reframe => "Frame the floor",
            InputAction.Close => "Close a window, stop following, pause menu",
            InputAction.TogglePanels => "Dashboard or map",
            InputAction.WallStyle => "Wall style",
            InputAction.ToggleView => "Isometric or top-down",
            InputAction.Advance => "Next line",
            InputAction.DemoCutscene => "Demonstration cutscene (development)",
            InputAction.Timings => "Frame timings (development)",
            InputAction.Pause => "Pause",
            InputAction.Speed1 or InputAction.Speed2 or InputAction.Speed3 or InputAction.Speed4
                => System.FormattableString.Invariant($"Speed {Simpiens.Presentation.Dashboard.HeaderModel.Speeds[action - InputAction.Speed1]:0.#}x"),
            InputAction.Help => "These keys",
            InputAction.OpenMerchant => "Merchant stall",
            InputAction.OpenBounties => "Bounty board",
            InputAction.OpenGuild => "Guild roster",
            InputAction.OpenWorkshop => "Workshops",
            InputAction.OpenBuildings => "Buildings",
            InputAction.FollowSelected => "Follow selected",
            InputAction.ToggleMute => "Mute / unmute audio",
            InputAction.QuickSave => "Quick save",
            InputAction.QuickLoad => "Quick load",
            _ => action.ToString(),
        };

        public static string KeyName(Keys key) => key switch
        {
            Keys.None => "-",
            Keys.D0 => "0",
            Keys.D1 => "1",
            Keys.D2 => "2",
            Keys.D3 => "3",
            Keys.D4 => "4",
            Keys.D5 => "5",
            Keys.D6 => "6",
            Keys.D7 => "7",
            Keys.D8 => "8",
            Keys.D9 => "9",
            Keys.Escape => "Esc",
            _ => key.ToString(),
        };
    }
}
