using System;
using Gum.Converters;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.Managers;
using Gum.Wireframe;
using Microsoft.Xna.Framework;
using Gum.GueDeriving;
using RenderingLibrary.Graphics;
using Simpiens.Presentation.Dashboard;

namespace Simpiens.Client.Ui
{
    /// <summary>
    /// The merchant terminal (Unity's merchant window, 600 px): the stall's status, treasury and stock, a price slider
    /// (1 to 50 gold) per good the model lists (item system I6: rows from the stall's goods, not one field per item), in a
    /// list that scrolls past nine (Epic 10 Part 3, K3.4), and Apply, which hands the prices to the model to queue.
    /// </summary>
    public sealed class MerchantWindow
    {
        public const float Width = 764f; // 600; 660 for Epic 10 G2's glowstone; 740 for G3's gear, with a four-digit treasury (TheTreasuryAndTheStockLineDoNotOverlapAtTheirLongest); 764 for the goods list's scrollbar (Epic 10 Part 3, K3.4)

        private readonly MerchantModel _model;
        private readonly System.Collections.Generic.List<Simpiens.Simulation.Economy.ItemType> _items = new System.Collections.Generic.List<Simpiens.Simulation.Economy.ItemType>(8);
        private readonly System.Collections.Generic.Dictionary<Simpiens.Simulation.Economy.ItemType, Slider> _sliders = new System.Collections.Generic.Dictionary<Simpiens.Simulation.Economy.ItemType, Slider>();
        private readonly System.Collections.Generic.Dictionary<Simpiens.Simulation.Economy.ItemType, TextRuntime> _values = new System.Collections.Generic.Dictionary<Simpiens.Simulation.Economy.ItemType, TextRuntime>();
        private readonly System.Collections.Generic.Dictionary<Simpiens.Simulation.Economy.ItemType, TextRuntime> _hints = new System.Collections.Generic.Dictionary<Simpiens.Simulation.Economy.ItemType, TextRuntime>();
        private readonly System.Collections.Generic.Dictionary<Simpiens.Simulation.Economy.ItemType, TextRuntime> _verdicts = new System.Collections.Generic.Dictionary<Simpiens.Simulation.Economy.ItemType, TextRuntime>();
        private readonly TextRuntime _status, _treasury, _cashflow, _caravan, _feedback, _loanHeadline, _loanDetail;
        private readonly ContainerRuntime _loanBanner, _loanGap;
        private bool _binding;
        private readonly IconAtlas _icons;
        private readonly System.Collections.Generic.List<SpriteRuntime> _iconViews = new System.Collections.Generic.List<SpriteRuntime>(8);
        private readonly int _rowCount;

        public MerchantWindow(MerchantModel model, IconAtlas icons)
        {
            _model = model;
            _icons = icons;
            Window = new Window("merchant-terminal", "The Stall's Prices", "What the stall asks and pays. Every crawler judges each price.", Width, Simpiens.Presentation.Art.UiKit.FrameBronze, Simpiens.Presentation.Art.UiKit.Stall);
            var body = Window.Body;

            var statusBar = new ContainerRuntime { WidthUnits = DimensionUnitType.RelativeToParent, Width = 0f, Height = 34f };
            UiParts.AddInset(statusBar);
            // Unity spread the three across the bar; at Inter's widths the treasury follows the status instead
            var left = UiParts.Row(14f);
            left.X = 12f;
            _status = UiParts.Text(string.Empty, UiStyle.Text, UiText.StatusBold);
            UiParts.CentreVertically(_status);
            _treasury = UiParts.Text(string.Empty, UiStyle.GoldText, UiText.StatusBold);
            UiParts.CentreVertically(_treasury);
            left.Children.Add(_status);
            left.Children.Add(_treasury);
            statusBar.Children.Add(left);
            body.Children.Add(statusBar);
            body.Children.Add(Window.Gap(6f));

            var cashflowBar = new ContainerRuntime { WidthUnits = DimensionUnitType.RelativeToParent, Width = 0f, Height = 38f };
            UiParts.AddInset(cashflowBar);
            _cashflow = UiParts.Text(string.Empty, UiStyle.TextLight, UiText.Small);
            _cashflow.X = 12f;
            _cashflow.Y = 4f;
            cashflowBar.Children.Add(_cashflow);
            _caravan = UiParts.Text(string.Empty, UiStyle.GoldText, UiText.Small);
            _caravan.X = 12f;
            _caravan.Y = 20f;
            cashflowBar.Children.Add(_caravan);
            body.Children.Add(cashflowBar);
            body.Children.Add(Window.Gap(8f));

            // Emergency Caravan Loan & Arrears Recovery Banner (hidden during normal operation so baseline stays identical; Epic SHELL, SHL-3, D12)
            _loanBanner = new ContainerRuntime { WidthUnits = DimensionUnitType.RelativeToParent, Width = 0f, Height = 64f, Visible = false };
            UiParts.AddFill(_loanBanner, UiParts.Alpha(UiStyle.Danger, 0.16f), UiStyle.Danger);
            _loanHeadline = UiParts.Text(string.Empty, UiStyle.Warning, UiText.StatusBold);
            _loanHeadline.X = 12f;
            _loanHeadline.Y = 8f;
            _loanBanner.Children.Add(_loanHeadline);
            _loanDetail = UiParts.Text(string.Empty, UiStyle.TextLight, UiText.Small);
            _loanDetail.X = 12f;
            _loanDetail.Y = 28f;
            _loanDetail.WidthUnits = DimensionUnitType.Absolute;
            _loanDetail.Width = Width - 2f * Window.Padding - 196f;
            _loanBanner.Children.Add(_loanDetail);

            var loanBtns = UiParts.Row(6f);
            loanBtns.XUnits = GeneralUnitType.PixelsFromLarge;
            loanBtns.XOrigin = HorizontalAlignment.Right;
            loanBtns.X = -10f;
            BorrowLoanButton = UiParts.PrimaryButton("Borrow 200g", 136f, 30f, UiText.SmallBold);
            BorrowLoanButton.Click += (_, _) => { _model.RequestLoan(); LoanActionTriggered?.Invoke(); Bind(); };
            RepayLoanButton = UiParts.Button("Repay Early", 156f, 30f, UiText.SmallBold);
            RepayLoanButton.Click += (_, _) => { _model.RepayLoan(); LoanActionTriggered?.Invoke(); Bind(); };
            loanBtns.Children.Add(BorrowLoanButton.Visual);
            loanBtns.Children.Add(RepayLoanButton.Visual);
            _loanBanner.Children.Add(loanBtns);
            body.Children.Add(_loanBanner);
            _loanGap = Window.Gap(6f);
            _loanGap.Visible = false;
            body.Children.Add(_loanGap);

            body.Children.Add(Window.SubHeader("PRICES"));
            body.Children.Add(Window.Gap(6f));
            // A row per good, in the model's order, in a list that scrolls past VisibleRows (Epic 10 Part 3, K3.4: the arms and
            // armour make fourteen); a slider sets the model's row for its item (rows are reloaded on open)
            var scroll = new ScrollViewer();
            scroll.Visual.WidthUnits = DimensionUnitType.RelativeToParent;
            scroll.Width = 0f;
            scroll.Visual.HeightUnits = DimensionUnitType.Absolute;
            int rows = 0;
            foreach (var _ in _model.Rows) rows++;
            _rowCount = rows;
            scroll.Height = Math.Min(rows, VisibleRows) * (RowHeight + RowGap);
            var list = scroll.InnerPanel;
            list.ChildrenLayout = ChildrenLayout.TopToBottomStack;
            list.StackSpacing = 0f;
            body.Children.Add(scroll.Visual);
            GoodsList = scroll;
            foreach (var row in _model.Rows)
            {
                var item = row.Item;
                _items.Add(item);
                var rarity = Simpiens.Simulation.Items.ItemCatalog.Get(item)?.Rarity ?? Simpiens.Simulation.Items.ItemRarity.Common;
                _sliders[item] = AddPriceRow(list, item, row.Label, UiStyle.RarityText(rarity, UiStyle.TextBright), row.Hint, row.Icon, row.MaxPrice, v =>
                {
                    var current = _model.Row(item);
                    if (current != null)
                    {
                        current.Price = v;
                        _model.RefreshPriceSignal(item);
                        BindVerdict(item);
                    }
                }, out var value, out var hint, out var verdict);
                _values[item] = value;
                _hints[item] = hint;
                _verdicts[item] = verdict;
            }

            body.Children.Add(Window.Gap(6f));
            body.Children.Add(Window.Rule());
            var footer = new ContainerRuntime { WidthUnits = DimensionUnitType.RelativeToParent, Width = 0f, Height = 48f };
            _feedback = UiParts.Text(string.Empty, UiStyle.Success, UiText.Small);
            UiParts.CentreVertically(_feedback);
            footer.Children.Add(_feedback);
            ApplyButton = UiParts.PrimaryButton("Set prices", 150f, 32f, UiText.BodyBold);
            ApplyButton.Visual.XUnits = GeneralUnitType.PixelsFromLarge;
            ApplyButton.Visual.XOrigin = HorizontalAlignment.Right;
            UiParts.CentreVertically(ApplyButton.Visual);
            footer.Children.Add(ApplyButton.Visual);
            body.Children.Add(footer);

            ApplyButton.Click += (_, _) => { _model.Apply(); Bind(); };
        }

        public Window Window { get; }
        public Action PriceSliderAdjusted { get; set; }
        public Action LoanActionTriggered { get; set; }
        public Button BorrowLoanButton { get; }
        public Button RepayLoanButton { get; }
        public bool LoanBannerShown => _loanBanner.Visible;
        public string LoanHeadlineText => _loanHeadline.Text;

        /// <summary>A good's row and the gap under it: nine goods fit the window at 720 rows (Epic 10 Part 2, W3; 48 and 8 until then).</summary>
        private const int RowHeight = 40;
        private const float RowGap = 4f;

        /// <summary>The goods shown at once; the list scrolls to the rest (Epic 10 Part 3, K3.4).</summary>
        public const int VisibleRows = 9;

        /// <summary>The goods' list, which scrolls once there are more than <see cref="VisibleRows"/>.</summary>
        public ScrollViewer GoodsList { get; private set; }

        /// <summary>The goods' icons, top to bottom (tests read where they land).</summary>
        public System.Collections.Generic.IReadOnlyList<SpriteRuntime> Icons => _iconViews;
        /// <summary>The goods the window prices, top to bottom.</summary>
        public System.Collections.Generic.IReadOnlyList<Simpiens.Simulation.Economy.ItemType> Items => _items;

        /// <summary>A good's price slider and the price shown beside it.</summary>
        public Slider PriceSlider(Simpiens.Simulation.Economy.ItemType item) => _sliders[item];
        public TextRuntime PriceValue(Simpiens.Simulation.Economy.ItemType item) => _values[item];
        public Button ApplyButton { get; }

        public string StatusText => _status.Text;
        public string TreasuryText => _treasury.Text;
        public string CashflowText => _cashflow.Text;
        public string CaravanText => _caravan.Text;
        public string FeedbackText => _feedback.Text;

        /// <summary>A good's live crawler price-acceptance verdict (Epic UI-6, UI6-3).</summary>
        public string VerdictText(Simpiens.Simulation.Economy.ItemType item) => _verdicts[item].Text;

        /// <summary>A good's line under its name: what it is to the stall, and the stall's stock of it.</summary>
        public TextRuntime HintText(Simpiens.Simulation.Economy.ItemType item) => _hints[item];

        private Slider AddPriceRow(GraphicalUiElement body, Simpiens.Simulation.Economy.ItemType item, string title, Color titleColour, string description, string icon, int maxPrice, Action<int> set, out TextRuntime value, out TextRuntime hint, out TextRuntime verdict)
        {
            var row = new ContainerRuntime { WidthUnits = DimensionUnitType.RelativeToParent, Width = 0f, Height = RowHeight };
            UiParts.AddFill(row, UiStyle.Card);
            // The good's icon at the row's left, at whole pixels (graphics V4)
            var picture = UiParts.Icon(_icons, icon);
            picture.X = 12f;
            picture.Y = (RowHeight - IconAtlas.Size) / 2;
            row.Children.Add(picture);
            _iconViews.Add(picture);
            var labels = UiParts.Column(2f);
            labels.X = 12f + IconAtlas.Size + 10f;
            UiParts.CentreVertically(labels);
            var titleRow = new ContainerRuntime
            {
                ChildrenLayout = ChildrenLayout.LeftToRightStack,
                StackSpacing = 8f,
                WidthUnits = DimensionUnitType.RelativeToChildren,
                HeightUnits = DimensionUnitType.RelativeToChildren,
                Width = 0f,
                Height = 0f,
            };
            titleRow.Children.Add(UiParts.Text(title, titleColour, UiText.BodyBold)); // in its rarity's colour (Epic 10 Part 3, K4.5b)
            verdict = UiParts.Text(string.Empty, UiStyle.TextSecondary, UiText.SmallBold);
            verdict.Y = 2f;
            titleRow.Children.Add(verdict);
            labels.Children.Add(titleRow);
            hint = UiParts.Text(description, UiStyle.TextMuted, UiText.Small);
            labels.Children.Add(hint);
            row.Children.Add(labels);

            var slider = UiParts.Slider(MerchantModel.MinPrice, maxPrice, 1);
            slider.Visual.WidthUnits = DimensionUnitType.Absolute;
            slider.Width = 220f;
            slider.Visual.XUnits = GeneralUnitType.PixelsFromLarge;
            slider.Visual.XOrigin = HorizontalAlignment.Right;
            slider.X = -86f;
            UiParts.CentreVertically(slider.Visual);
            row.Children.Add(slider.Visual);

            var shown = UiParts.Text(MerchantModel.PriceText(MerchantModel.MinPrice), UiStyle.Accent, UiText.BodyBold);
            shown.XUnits = GeneralUnitType.PixelsFromLarge;
            shown.XOrigin = HorizontalAlignment.Right;
            shown.X = -12f;
            UiParts.CentreVertically(shown);
            row.Children.Add(shown);
            value = shown;

            slider.ValueChanged += (_, _) =>
            {
                int gold = (int)Math.Round(slider.Value);
                shown.Text = MerchantModel.PriceText(gold);
                if (!_binding)
                {
                    set(gold);
                    PriceSliderAdjusted?.Invoke();
                }
            };
            body.Children.Add(row);
            body.Children.Add(Window.Gap(RowGap));
            return slider;
        }

        /// <summary>The model's prices into the sliders (when the window opens), then its status and feedback.</summary>
        public void LoadPrices()
        {
            _binding = true;
            for (int i = 0; i < _items.Count; i++)
            {
                var row = _model.Row(_items[i]);
                if (row == null) continue;
                _sliders[_items[i]].Value = row.Price;
                _values[_items[i]].Text = MerchantModel.PriceText(row.Price);
                _model.RefreshPriceSignal(_items[i]);
                BindVerdict(_items[i]);
            }
            _binding = false;
        }

        private string _lastCashflowRaw;

        public void Bind()
        {
            Window.IsShown = _model.IsOpen;
            if (!_model.IsOpen) return;
            Window.SnapToPixels();
            UiParts.SetText(_status, _model.StallStatus);
            UiParts.SetText(_treasury, _model.Treasury);
            var cash = _model.Cashflow;
            if (!string.Equals(_lastCashflowRaw, cash.DailySummary, StringComparison.Ordinal))
            {
                _lastCashflowRaw = cash.DailySummary;
                FitCashflowLine(_cashflow, cash.DailySummary, Width - 2f * Window.Padding - 24f);
            }
            _cashflow.Color = cash.NetGold > 0 ? UiStyle.Success : cash.NetGold < 0 ? UiStyle.Danger : UiStyle.TextLight;
            UiParts.SetText(_caravan, cash.CaravanForecast);
            _caravan.Color = cash.ShortfallWarning ? UiStyle.Danger : UiStyle.GoldText;

            bool showLoan = _model.ShowLoanBanner;
            if (_loanBanner.Visible != showLoan)
            {
                _loanBanner.Visible = showLoan;
                _loanGap.Visible = showLoan;
                int visibleLimit = showLoan ? Math.Max(4, VisibleRows - 2) : VisibleRows;
                GoodsList.Height = Math.Min(_rowCount, visibleLimit) * (RowHeight + RowGap);
            }
            if (showLoan)
            {
                UiParts.SetText(_loanHeadline, _model.LoanHeadline);
                _loanHeadline.Color = _model.InArrears ? UiStyle.Danger : UiStyle.Warning;
                UiParts.SetText(_loanDetail, _model.LoanDetail);
                BorrowLoanButton.Visual.Visible = _model.CanBorrowLoan;
                BorrowLoanButton.Text = _model.BorrowButtonLabel;
                RepayLoanButton.Visual.Visible = _model.LoanBalance > 0;
                RepayLoanButton.IsEnabled = _model.CanRepayLoan;
                RepayLoanButton.Text = _model.RepayButtonLabel;
            }

            for (int i = 0; i < _items.Count; i++)
            {
                var row = _model.Row(_items[i]);
                if (row != null) UiParts.SetText(_hints[_items[i]], row.Hint + " · " + row.Stock);
                if (row != null) UiParts.SetIcon(_iconViews[i], _icons, row.Icon); // rimmed for the best grade in stock (W4)
                BindVerdict(_items[i]);
            }
            UiParts.SetText(_feedback, _model.Feedback.Text);
            _feedback.Color = UiStyle.ToneColor(_model.Feedback.Tone);
        }

        private static void FitCashflowLine(TextRuntime label, string value, float maxWidth)
        {
            value ??= string.Empty;
            UiParts.SetText(label, value);
            if (value.Length <= 3 || label.AbsoluteWidth <= maxWidth) return;
            int low = 0, high = value.Length - 1;
            while (low < high)
            {
                int mid = (low + high + 1) / 2;
                UiParts.SetText(label, string.Concat(value.AsSpan(0, mid), "..."));
                if (label.AbsoluteWidth <= maxWidth) low = mid;
                else high = mid - 1;
            }
            UiParts.SetText(label, low > 0 ? string.Concat(value.AsSpan(0, low).TrimEnd(), "...") : "...");
        }

        private void BindVerdict(Simpiens.Simulation.Economy.ItemType item)
        {
            var row = _model.Row(item);
            if (row == null || !_verdicts.TryGetValue(item, out var label)) return;
            UiParts.SetText(label, row.PriceSignal);
            label.Color = row.PriceTone switch
            {
                PriceVerdictTone.Good => UiStyle.Success,
                PriceVerdictTone.Caution => UiStyle.Warning,
                PriceVerdictTone.Bad => UiStyle.Danger,
                _ => UiStyle.TextSecondary,
            };
        }
    }
}
