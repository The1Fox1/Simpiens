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
using Simpiens.Presentation.Dashboard;
using Simpiens.Simulation.Places;
using static System.FormattableString;

namespace Simpiens.Client.Ui
{
    /// <summary>
    /// The building window (Epic PLACES plan 4, W.3, D11): one building at a time, its owner and staff when a business
    /// (a click on a face finds it on the map), the stations it hosts (a click opens the station window), its beauty with its
    /// reason, and its decor slots with the player's buy and take-out buttons. Built once for the most buildings, staff, stations
    /// and decor slots there can be, and shown as the model fills them. Views decide nothing.
    /// </summary>
    public sealed class BuildingWindow
    {
        public const float Width = 760f;
        private const float SlotHeight = 38f;
        private const int VisibleSlots = 4;

        private readonly BuildingModel _model;
        private readonly PortraitAtlas _portraits;
        private readonly TextRuntime _status, _description, _beautyReason, _ownerLine, _staffNote, _noDecorNote, _feedback;
        private readonly ContainerRuntime _businessSection, _stationsSection;
        private readonly List<Button> _tabs = new List<Button>(4);
        private readonly List<StaffCard> _staffCards = new List<StaffCard>(6);
        private readonly List<StationItem> _stationButtons = new List<StationItem>(4);
        private readonly List<SlotRow> _slotRows = new List<SlotRow>(6);

        private sealed class StaffCard
        {
            public ContainerRuntime Root, FaceBox;
            public SpriteRuntime Face;
            public TextRuntime Name, Role;
            public EntityId CrawlerId;
        }

        private sealed class StationItem
        {
            public Button Button;
            public int StationIndex;
        }

        private sealed class SlotRow
        {
            public ContainerRuntime Root;
            public TextRuntime Label;
            public Button TakeOut;
            public readonly List<OptionItem> Options = new List<OptionItem>(6);
            public int SlotIndex;
        }

        private sealed class OptionItem
        {
            public Button Button;
            public DecorKind Kind;
        }

        /// <summary>A click on a staff face: the dashboard view finds it on the map.</summary>
        public Action<EntityId> FindOnMap { get; set; }

        /// <summary>A click on one of the building's stations: the dashboard view opens the station window on it.</summary>
        public Action<int> OpenStation { get; set; }

        public BuildingWindow(BuildingModel model, int buildings, int maxSlots, PortraitAtlas portraits = null, int maxStaff = 4, int maxStations = 4)
        {
            _model = model;
            _portraits = portraits;
            Window = new Window("building", "Buildings", "Inspect a building's staff, stations, beauty and decor.", Width,
                Simpiens.Presentation.Art.UiKit.FrameBronze, Simpiens.Presentation.Art.UiKit.Lantern);
            var body = Window.Body;

            // Tabs: up to six per row, top-aligned inside the column stack
            const int TabsPerRow = 6;
            body.Children.Add(Window.Gap(6f));
            var tabRows = UiParts.Column(6f);
            ContainerRuntime tabRow = null;
            for (int i = 0; i < buildings; i++)
            {
                if (i % TabsPerRow == 0)
                {
                    tabRow = UiParts.Row(6f);
                    tabRow.YUnits = GeneralUnitType.PixelsFromSmall;
                    tabRow.YOrigin = VerticalAlignment.Top;
                    tabRows.Children.Add(tabRow);
                }
                int index = i;
                var tab = UiParts.Button(string.Empty, 110f, 28f, UiText.BodyBold);
                tab.Click += (_, _) => { _model.Show(index); Bind(); };
                _tabs.Add(tab);
                tabRow.Children.Add(tab.Visual);
            }
            body.Children.Add(tabRows);
            body.Children.Add(Window.Gap(8f));

            var statusBar = new ContainerRuntime { WidthUnits = DimensionUnitType.RelativeToParent, Width = 0f, Height = 34f };
            UiParts.AddInset(statusBar);
            _status = UiParts.Text(string.Empty, UiStyle.Text, UiText.StatusBold);
            _status.X = 12f;
            UiParts.CentreVertically(_status);
            statusBar.Children.Add(_status);
            body.Children.Add(statusBar);
            body.Children.Add(Window.Gap(4f));
            _description = UiParts.Text(string.Empty, UiStyle.TextMuted, UiText.Small);
            body.Children.Add(_description);
            body.Children.Add(Window.Gap(4f));
            _beautyReason = UiParts.Text(string.Empty, UiStyle.TextLight, UiText.Small);
            body.Children.Add(_beautyReason);
            body.Children.Add(Window.Gap(8f));

            // Business: owner and staff
            _businessSection = UiParts.Column(4f);
            _businessSection.WidthUnits = DimensionUnitType.RelativeToParent;
            _businessSection.Width = 0f;
            _businessSection.Children.Add(Window.SubHeader("BUSINESS"));
            _ownerLine = UiParts.Text(string.Empty, UiStyle.Accent, UiText.BodyBold);
            _businessSection.Children.Add(_ownerLine);
            var staffRow = UiParts.Row(8f);
            staffRow.YUnits = GeneralUnitType.PixelsFromSmall;
            staffRow.YOrigin = VerticalAlignment.Top;
            for (int i = 0; i < maxStaff; i++) _staffCards.Add(AddStaffCard(staffRow));
            _businessSection.Children.Add(staffRow);
            _staffNote = UiParts.Text(string.Empty, UiStyle.TextMuted, UiText.Small);
            _businessSection.Children.Add(_staffNote);
            _businessSection.Children.Add(Window.Gap(6f));
            body.Children.Add(_businessSection);

            // Hosted stations: a click opens the station window
            _stationsSection = UiParts.Column(4f);
            _stationsSection.WidthUnits = DimensionUnitType.RelativeToParent;
            _stationsSection.Width = 0f;
            _stationsSection.Children.Add(Window.SubHeader("STATIONS"));
            var stationRow = UiParts.Row(8f);
            stationRow.YUnits = GeneralUnitType.PixelsFromSmall;
            stationRow.YOrigin = VerticalAlignment.Top;
            for (int i = 0; i < maxStations; i++)
            {
                var item = new StationItem();
                item.Button = UiParts.Button(string.Empty, 170f, 28f, UiText.SmallBold);
                item.Button.Click += (_, _) => { if (item.StationIndex >= 0) OpenStation?.Invoke(item.StationIndex); };
                _stationButtons.Add(item);
                stationRow.Children.Add(item.Button.Visual);
            }
            _stationsSection.Children.Add(stationRow);
            _stationsSection.Children.Add(Window.Gap(6f));
            body.Children.Add(_stationsSection);

            // Decor slots: scrollable list of wall, corner and floor spots
            body.Children.Add(Window.SubHeader("DECOR"));
            _noDecorNote = UiParts.Text("No decor slots here.", UiStyle.TextMuted, UiText.Small);
            body.Children.Add(_noDecorNote);
            body.Children.Add(Window.Gap(4f));

            var scroll = new ScrollViewer();
            scroll.Visual.WidthUnits = DimensionUnitType.RelativeToParent;
            scroll.Width = 0f;
            scroll.Visual.HeightUnits = DimensionUnitType.Absolute;
            scroll.Height = Math.Min(Math.Max(1, maxSlots), VisibleSlots) * (SlotHeight + 6f);
            var list = scroll.InnerPanel;
            list.ChildrenLayout = ChildrenLayout.TopToBottomStack;
            list.StackSpacing = 6f;
            SlotScroll = scroll;
            int optionSlots = Math.Max(4, DecorTable.All.Count);
            for (int i = 0; i < maxSlots; i++) _slotRows.Add(AddSlotRow(list, optionSlots));
            body.Children.Add(scroll.Visual);

            body.Children.Add(Window.Gap(6f));
            body.Children.Add(Window.Rule());
            var footer = new ContainerRuntime { WidthUnits = DimensionUnitType.RelativeToParent, Width = 0f, Height = 32f };
            _feedback = UiParts.Text(string.Empty, UiStyle.Success, UiText.Small);
            UiParts.CentreVertically(_feedback);
            footer.Children.Add(_feedback);
            body.Children.Add(footer);
        }

        public Window Window { get; }
        /// <summary>Raised when decor is placed (<c>true</c>) or taken out (<c>false</c>) cleanly so UI SFX can chime.</summary>
        public Action<bool> DecorChanged { get; set; }
        public ScrollViewer SlotScroll { get; }
        public Button Tab(int index) => _tabs[index];
        public Button StationButton(int index) => _stationButtons[index].Button;
        public Button TakeOutButton(int slotRow) => _slotRows[slotRow].TakeOut;
        public Button BuyButton(int slotRow, int option) => _slotRows[slotRow].Options[option].Button;
        public string StatusText => _status.Text;
        public string BeautyReasonText => _beautyReason.Text;
        public string OwnerText => _ownerLine.Text;
        public string FeedbackText => _feedback.Text;
        public int SlotsShown { get; private set; }

        private StaffCard AddStaffCard(ContainerRuntime parent)
        {
            var card = new StaffCard();
            card.Root = new ContainerRuntime { Width = 168f, Height = 38f };
            UiParts.AddFill(card.Root, UiStyle.Card, UiStyle.CardBorder);
            card.FaceBox = UiParts.FaceBox(_portraits, out card.Face);
            card.FaceBox.X = 4f;
            UiParts.CentreVertically(card.FaceBox);
            card.FaceBox.Click += (_, _) => { if (card.CrawlerId != default) FindOnMap?.Invoke(card.CrawlerId); };
            card.Root.Children.Add(card.FaceBox);
            card.Name = UiParts.Text(string.Empty, UiStyle.TextBright, UiText.SmallBold);
            card.Name.X = PortraitAtlas.FaceSize + 10f;
            card.Name.Y = 5f;
            card.Root.Children.Add(card.Name);
            card.Role = UiParts.Text(string.Empty, UiStyle.TextSecondary, UiText.Small);
            card.Role.X = PortraitAtlas.FaceSize + 10f;
            card.Role.Y = 19f;
            card.Root.Children.Add(card.Role);
            parent.Children.Add(card.Root);
            return card;
        }

        private SlotRow AddSlotRow(GraphicalUiElement parent, int optionSlots)
        {
            var row = new SlotRow();
            row.Root = new ContainerRuntime { WidthUnits = DimensionUnitType.RelativeToParent, Width = 0f, Height = SlotHeight };
            UiParts.AddInset(row.Root);
            row.Label = UiParts.Text(string.Empty, UiStyle.TextLight, UiText.Small);
            row.Label.X = 10f;
            UiParts.CentreVertically(row.Label);
            row.Root.Children.Add(row.Label);

            row.TakeOut = UiParts.Button("Take out", 88f, 26f, UiText.SmallBold);
            row.TakeOut.Visual.XUnits = GeneralUnitType.PixelsFromLarge;
            row.TakeOut.Visual.XOrigin = HorizontalAlignment.Right;
            row.TakeOut.Visual.X = -8f;
            UiParts.CentreVertically(row.TakeOut.Visual);
            row.TakeOut.Click += (_, _) => { _model.TakeOutDecor(row.SlotIndex); Bind(); if (_model.Feedback.Tone == FeedbackTone.Ok) DecorChanged?.Invoke(false); };
            row.Root.Children.Add(row.TakeOut.Visual);

            var options = UiParts.Row(4f);
            options.XUnits = GeneralUnitType.PixelsFromLarge;
            options.XOrigin = HorizontalAlignment.Right;
            options.X = -8f;
            UiParts.CentreVertically(options);
            for (int i = 0; i < optionSlots; i++)
            {
                var opt = new OptionItem();
                opt.Button = UiParts.Button(string.Empty, 108f, 26f, UiText.Small);
                opt.Button.Click += (_, _) => { _model.PlaceDecor(row.SlotIndex, opt.Kind); Bind(); if (_model.Feedback.Tone == FeedbackTone.Ok) DecorChanged?.Invoke(true); };
                row.Options.Add(opt);
                options.Children.Add(opt.Button.Visual);
            }
            row.Root.Children.Add(options);
            parent.Children.Add(row.Root);
            return row;
        }

        public void Bind()
        {
            Window.IsShown = _model.IsOpen;
            if (!_model.IsOpen) return;
            Window.SnapToPixels();

            for (int i = 0; i < _tabs.Count; i++)
            {
                bool shown = i < _model.BuildingCount;
                _tabs[i].IsVisible = shown;
                if (!shown) continue;
                string name = _model.TabName(i);
                if (_tabs[i].Text != name) _tabs[i].Text = name;
                StoneSkin.SetActive(_tabs[i], i == _model.Index);
            }

            string beautyText = _model.Beauty > 0 ? Invariant($"+{_model.Beauty}") : _model.Beauty.ToString(System.Globalization.CultureInfo.InvariantCulture);
            UiParts.SetText(_status, Invariant($"{_model.Title} · {_model.ZoneName} · Beauty {beautyText}"));
            UiParts.SetText(_description, _model.Description);
            UiParts.SetText(_beautyReason, _model.BeautyReason);
            _beautyReason.Color = _model.Beauty >= PlaceRules.Pleasant ? UiStyle.Success : _model.Beauty <= PlaceRules.Dreary ? UiStyle.Warning : UiStyle.TextLight;

            _businessSection.Visible = _model.IsBusiness;
            if (_model.IsBusiness)
            {
                UiParts.SetText(_ownerLine, _model.OwnerLine);
                var staff = _model.Staff;
                for (int i = 0; i < _staffCards.Count; i++)
                {
                    var card = _staffCards[i];
                    bool shown = i < staff.Count;
                    card.Root.Visible = shown;
                    if (!shown) continue;
                    var s = staff[i];
                    card.CrawlerId = s.CrawlerId;
                    UiParts.SetFace(card.FaceBox, card.Face, _portraits, s.HasPortrait, s.Portrait);
                    UiParts.SetText(card.Name, s.Name);
                    UiParts.SetText(card.Role, s.Role);
                }
                bool hasNote = _model.StaffNote.Length > 0;
                _staffNote.Visible = hasNote;
                if (hasNote) UiParts.SetText(_staffNote, _model.StaffNote);
            }

            var stations = _model.Stations;
            _stationsSection.Visible = stations.Count > 0;
            for (int i = 0; i < _stationButtons.Count; i++)
            {
                var item = _stationButtons[i];
                bool shown = i < stations.Count;
                item.Button.IsVisible = shown;
                if (!shown) { item.StationIndex = -1; continue; }
                item.StationIndex = stations[i].StationIndex;
                string label = Invariant($"{stations[i].Name} · {stations[i].Status}");
                if (item.Button.Text != label) item.Button.Text = label;
            }

            var slots = _model.Slots;
            SlotsShown = slots.Count;
            _noDecorNote.Visible = slots.Count == 0;
            SlotScroll.Visual.Visible = slots.Count > 0;
            for (int i = 0; i < _slotRows.Count; i++)
            {
                var row = _slotRows[i];
                bool shown = i < slots.Count;
                row.Root.Visible = shown;
                if (!shown) continue;
                var modelRow = slots[i];
                row.SlotIndex = modelRow.SlotIndex;
                UiParts.SetText(row.Label, modelRow.Summary);
                bool hasPiece = modelRow.Piece != DecorKind.None;
                row.TakeOut.IsVisible = hasPiece;
                row.TakeOut.IsEnabled = modelRow.CanTakeOut;
                var opts = modelRow.Options;
                for (int o = 0; o < row.Options.Count; o++)
                {
                    var optUi = row.Options[o];
                    bool optShown = !hasPiece && o < opts.Count;
                    optUi.Button.IsVisible = optShown;
                    if (!optShown) continue;
                    optUi.Kind = opts[o].Kind;
                    if (optUi.Button.Text != opts[o].ButtonLabel) optUi.Button.Text = opts[o].ButtonLabel;
                    optUi.Button.IsEnabled = opts[o].CanBuy;
                }
            }

            UiParts.SetText(_feedback, _model.Feedback.Text);
            _feedback.Color = _model.Feedback.Tone == FeedbackTone.Error ? UiStyle.Warning : UiStyle.Success;
        }
    }
}
