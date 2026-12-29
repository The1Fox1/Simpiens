using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Gum.Converters;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.GueDeriving;
using Gum.Wireframe;
using Microsoft.Xna.Framework;
using RenderingLibrary.Graphics;
using Simpiens.Core.Session;
using Simpiens.Presentation.Art;
using Simpiens.Simulation.Persistence;
using static System.FormattableString;

namespace Simpiens.Client.Ui
{
    public enum SaveLoadMode : byte
    {
        Save = 0,
        Load = 1,
    }

    /// <summary>
    /// Multi-slot Save/Load browser modal (Epic SHELL, SHL-2, D5/D7): displays format-19 <see cref="SavePreview"/>
    /// cards with kind badges, outpost/day/gold/crawler/guild summaries, status pills (LOAN, ARREARS, BREACHED),
    /// named saving with overwrite confirmation, quick save, and safe deletion with inline confirmation.
    /// </summary>
    public sealed class SaveLoadModal
    {
        public const float Width = 620f;
        public const int RowsPerPage = 6;
        private const float Inner = Width - 2f * Window.Padding;
        private const float RowHeight = 52f;

        private enum PendingKind : byte { None, Overwrite, Load, Delete }

        private sealed class SaveSlotRow
        {
            public ContainerRuntime Root;
            public ContainerRuntime Badge;
            public TextRuntime BadgeText;
            public TextRuntime Title;
            public TextRuntime Meta;
            public TextRuntime Pills;
            public TextRuntime Timestamp;
            public Button ActionButton;
            public Button DeleteButton;
            public SaveSlotInfo Info;
        }

        private readonly ContainerRuntime _saveBar, _confirmBar, _pageRow;
        private readonly TextRuntime _emptyText, _confirmText, _statusText, _pageText;
        private readonly List<SaveSlotRow> _rows = new List<SaveSlotRow>(RowsPerPage);
        private readonly List<SaveSlotInfo> _saves = new List<SaveSlotInfo>(24);
        private ISaveGameService _service;
        private int _page;
        private PendingKind _pending;
        private string _pendingTarget;
        private string _pendingDisplay;

        public SaveLoadModal(UiLayer ui)
        {
            Window = new Window("saveload-modal", "SAVE & LOAD", "Format 19 outpost saves", Width, UiKit.FrameSteel, UiKit.Notice, fullScreenVeil: true);
            Window.CloseButton.Click += (_, _) => Close();

            var body = Window.Body;

            _saveBar = UiParts.Column(6f);
            _saveBar.WidthUnits = DimensionUnitType.Absolute;
            _saveBar.Width = Inner;
            _saveBar.Children.Add(Ui.Window.SubHeader("NEW MANUAL SAVE"));
            var inputRow = UiParts.TopRow(8f);
            SlotNameBox = UiParts.TextBox(Inner - 270f, 30f, "Save slot name...", UiText.Body);
            inputRow.Children.Add(SlotNameBox.Visual);
            SaveButton = UiParts.PrimaryButton("Save Slot", 112f, 30f, UiText.SmallBold);
            SaveButton.Click += (_, _) => OnSaveClicked();
            inputRow.Children.Add(SaveButton.Visual);
            QuickSaveButton = UiParts.Button("Quick Save (F5)", 142f, 30f, UiText.SmallBold);
            QuickSaveButton.Click += (_, _) =>
            {
                ClearPending();
                QuickSaveRequested?.Invoke();
                SetStatus("Saving quick slot...");
            };
            inputRow.Children.Add(QuickSaveButton.Visual);
            _saveBar.Children.Add(inputRow);
            _saveBar.Children.Add(Ui.Window.Gap(8f));
            _saveBar.Children.Add(Ui.Window.Rule());
            _saveBar.Children.Add(Ui.Window.Gap(8f));
            body.Children.Add(_saveBar);

            body.Children.Add(Ui.Window.SubHeader("SAVED OUTPOSTS"));
            body.Children.Add(Ui.Window.Gap(6f));

            var list = UiParts.Column(6f);
            list.WidthUnits = DimensionUnitType.Absolute;
            list.Width = Inner;
            for (int i = 0; i < RowsPerPage; i++)
            {
                int idx = i;
                var row = BuildRow(idx);
                _rows.Add(row);
                list.Children.Add(row.Root);
            }
            _emptyText = UiParts.Text("No saves found yet.", UiStyle.TextMuted, UiText.Status);
            _emptyText.Visible = false;
            list.Children.Add(_emptyText);
            body.Children.Add(list);

            body.Children.Add(Ui.Window.Gap(6f));
            _pageRow = new ContainerRuntime { WidthUnits = DimensionUnitType.Absolute, Width = Inner, Height = 26f, Visible = false };
            PrevPageButton = UiParts.Button("Prev", 72f, 24f, UiText.SmallBold);
            PrevPageButton.Click += (_, _) =>
            {
                if (_page > 0)
                {
                    ClearPending();
                    _page--;
                    BindRows();
                    if (Window.IsShown) { Window.Veil.UpdateLayout(); Window.SnapToPixels(); }
                }
            };
            _pageRow.Children.Add(PrevPageButton.Visual);
            _pageText = UiParts.Text("Page 1 / 1", UiStyle.TextSecondary, UiText.Small);
            _pageText.XUnits = GeneralUnitType.PixelsFromMiddle;
            _pageText.XOrigin = HorizontalAlignment.Center;
            UiParts.CentreVertically(_pageText);
            _pageRow.Children.Add(_pageText);
            NextPageButton = UiParts.Button("Next", 72f, 24f, UiText.SmallBold);
            NextPageButton.Visual.XUnits = GeneralUnitType.PixelsFromLarge;
            NextPageButton.Visual.XOrigin = HorizontalAlignment.Right;
            NextPageButton.Click += (_, _) =>
            {
                ClearPending();
                _page++;
                BindRows();
                if (Window.IsShown) { Window.Veil.UpdateLayout(); Window.SnapToPixels(); }
            };
            _pageRow.Children.Add(NextPageButton.Visual);
            body.Children.Add(_pageRow);

            // Inline confirmation strip
            _confirmBar = new ContainerRuntime
            {
                WidthUnits = DimensionUnitType.Absolute,
                Width = Inner,
                Height = 40f,
                Visible = false,
            };
            UiParts.AddFill(_confirmBar, UiParts.Alpha(UiStyle.Accent, 0.14f), UiStyle.Accent);
            _confirmText = UiParts.Text(string.Empty, UiStyle.TextBright, UiText.SmallBold);
            _confirmText.X = 10f;
            UiParts.CentreVertically(_confirmText);
            _confirmBar.Children.Add(_confirmText);
            var confirmBtns = UiParts.Row(6f);
            confirmBtns.XUnits = GeneralUnitType.PixelsFromLarge;
            confirmBtns.XOrigin = HorizontalAlignment.Right;
            confirmBtns.X = -8f;
            ConfirmButton = UiParts.PrimaryButton("Confirm", 90f, 26f, UiText.SmallBold);
            ConfirmButton.Click += (_, _) => ExecutePending();
            CancelConfirmButton = UiParts.Button("Cancel", 74f, 26f, UiText.SmallBold);
            CancelConfirmButton.Click += (_, _) => ClearPending();
            confirmBtns.Children.Add(ConfirmButton.Visual);
            confirmBtns.Children.Add(CancelConfirmButton.Visual);
            _confirmBar.Children.Add(confirmBtns);
            body.Children.Add(Ui.Window.Gap(6f));
            body.Children.Add(_confirmBar);

            body.Children.Add(Ui.Window.Gap(6f));
            _statusText = UiParts.Text(string.Empty, UiStyle.TextSecondary, UiText.Small);
            _statusText.WidthUnits = DimensionUnitType.Absolute;
            _statusText.Width = Inner;
            body.Children.Add(_statusText);
            body.Children.Add(Ui.Window.Gap(4f));

            ui?.Root.Children.Add(Window.Veil);
        }

        public Window Window { get; }
        public SaveLoadMode Mode { get; private set; }
        public TextBox SlotNameBox { get; }
        public Button SaveButton { get; }
        public Button QuickSaveButton { get; }
        public Button ConfirmButton { get; }
        public Button CancelConfirmButton { get; }
        public Button PrevPageButton { get; }
        public Button NextPageButton { get; }
        public bool IsOpen => Window.IsShown;
        public bool ConfirmPending => _pending != PendingKind.None;
        public int VisibleRowCount { get; private set; }
        public string StatusText => _statusText.Text;

        public event Action<string> SaveSlotRequested;
        public event Action QuickSaveRequested;
        public event Action<string> LoadFileRequested;
        public event Action<string> DeleteRequested;
        public event Action Closed;

        public Button RowActionButton(int index) => _rows[index].ActionButton;
        public Button RowDeleteButton(int index) => _rows[index].DeleteButton;
        public string RowTitle(int index) => _rows[index].Title.Text;
        public string RowMeta(int index) => _rows[index].Meta.Text;
        public string RowPills(int index) => _rows[index].Pills.Text;
        public SaveSlotInfo RowInfo(int index) => _rows[index].Info;

        private bool _warnUnsaved = true;

        public void Open(SaveLoadMode mode, ISaveGameService service, string suggestedName = null, bool warnUnsaved = true)
        {
            Mode = mode;
            _service = service;
            _warnUnsaved = warnUnsaved;
            _page = 0;
            ClearPending();
            SetStatus(string.Empty);
            _saveBar.Visible = mode == SaveLoadMode.Save;
            if (mode == SaveLoadMode.Save)
                SlotNameBox.Text = string.IsNullOrWhiteSpace(suggestedName) ? "Outpost Save" : suggestedName;

            Refresh();
            Window.IsShown = true;
            Window.Veil.UpdateLayout();
            Window.SnapToPixels();
        }

        public bool Close()
        {
            if (!Window.IsShown) return false;
            ClearPending();
            InteractiveGue.CurrentInputReceiver = null;
            Window.IsShown = false;
            Closed?.Invoke();
            return true;
        }

        public void SetStatus(string message, bool isError = false)
        {
            UiParts.SetText(_statusText, message ?? string.Empty);
            _statusText.Color = isError ? UiStyle.Danger : UiStyle.TextSecondary;
        }

        public void Refresh()
        {
            _saves.Clear();
            if (_service != null)
            {
                var found = _service.ListSaves();
                for (int i = 0; i < found.Count; i++) _saves.Add(found[i]);
            }
            BindRows();
            if (Window.IsShown)
            {
                Window.Veil.UpdateLayout();
                Window.SnapToPixels();
            }
        }

        private SaveSlotRow BuildRow(int index)
        {
            var root = new ContainerRuntime { WidthUnits = DimensionUnitType.Absolute, Width = Inner, Height = RowHeight, Visible = false };
            UiParts.AddFill(root, UiStyle.Card, UiStyle.CardBorder);

            var badge = UiParts.Pill(out var badgeText, "MANUAL", UiStyle.Header, UiStyle.ControlBorder, UiStyle.TextSecondary, UiText.Badge);
            badge.X = 8f;
            badge.Y = 7f;
            root.Children.Add(badge);

            var title = UiParts.Text(string.Empty, UiStyle.TextBright, UiText.StatusBold);
            title.X = 72f;
            title.Y = 7f;
            root.Children.Add(title);

            var pills = UiParts.Text(string.Empty, UiStyle.Warning, UiText.Badge);
            pills.X = 285f;
            pills.Y = 9f;
            root.Children.Add(pills);

            var meta = UiParts.Text(string.Empty, UiStyle.TextSecondary, UiText.Small);
            meta.X = 8f;
            meta.Y = 29f;
            root.Children.Add(meta);

            var timestamp = UiParts.Text(string.Empty, UiStyle.TextMuted, UiText.Small);
            timestamp.XUnits = GeneralUnitType.PixelsFromLarge;
            timestamp.XOrigin = HorizontalAlignment.Right;
            timestamp.X = -164f;
            timestamp.Y = 29f;
            root.Children.Add(timestamp);

            var buttons = UiParts.Row(6f);
            buttons.XUnits = GeneralUnitType.PixelsFromLarge;
            buttons.XOrigin = HorizontalAlignment.Right;
            buttons.X = -8f;
            var actionBtn = UiParts.Button("Load", 76f, 26f, UiText.SmallBold);
            var deleteBtn = UiParts.Button("Delete", 62f, 26f, UiText.SmallBold);
            buttons.Children.Add(actionBtn.Visual);
            buttons.Children.Add(deleteBtn.Visual);
            root.Children.Add(buttons);

            var row = new SaveSlotRow
            {
                Root = root,
                Badge = badge,
                BadgeText = badgeText,
                Title = title,
                Meta = meta,
                Pills = pills,
                Timestamp = timestamp,
                ActionButton = actionBtn,
                DeleteButton = deleteBtn,
            };

            actionBtn.Click += (_, _) => OnRowAction(index);
            deleteBtn.Click += (_, _) => OnRowDelete(index);
            return row;
        }

        private void BindRows()
        {
            int totalPages = Math.Max(1, (_saves.Count + RowsPerPage - 1) / RowsPerPage);
            if (_page >= totalPages) _page = totalPages - 1;
            int start = _page * RowsPerPage;
            int visible = 0;

            for (int i = 0; i < RowsPerPage; i++)
            {
                int dataIdx = start + i;
                var row = _rows[i];
                if (dataIdx >= _saves.Count)
                {
                    row.Root.Visible = false;
                    row.Info = default;
                    continue;
                }

                visible++;
                var info = _saves[dataIdx];
                row.Info = info;
                row.Root.Visible = true;

                var preview = info.Preview;
                string kindText = preview == null ? "FILE" : preview.SlotKind switch
                {
                    SaveSlotKind.Quick => "QUICK",
                    SaveSlotKind.Auto => "AUTO",
                    _ => "MANUAL",
                };
                Color badgeColor = preview == null ? UiStyle.Danger
                    : preview.SlotKind == SaveSlotKind.Quick ? UiStyle.Accent
                    : preview.SlotKind == SaveSlotKind.Auto ? UiStyle.DriveEnergy
                    : UiStyle.TextSecondary;
                UiParts.SetText(row.BadgeText, kindText);
                row.BadgeText.Color = badgeColor;

                string display = preview != null && !string.IsNullOrWhiteSpace(preview.SlotName)
                    ? preview.SlotName
                    : Path.GetFileNameWithoutExtension(info.FileName);
                UiParts.SetText(row.Title, display);

                if (preview != null && info.IsCompatible)
                {
                    string outpost = string.IsNullOrWhiteSpace(preview.OutpostName) ? "Outpost" : preview.OutpostName;
                    UiParts.SetText(row.Meta, Invariant($"{outpost} · Day {preview.Day} · {preview.Hour:D2}:00 · {preview.TreasuryGold}g · {preview.LivingCrawlers} crawlers · {preview.GuildMembers} guild"));
                    row.Meta.Color = UiStyle.TextSecondary;

                    string pillStr = BuildPills(preview);
                    UiParts.SetText(row.Pills, pillStr);
                    row.Pills.Color = preview.InArrears ? UiStyle.Danger : UiStyle.Warning;

                    string when = preview.SavedUtcTicks >= DateTime.MinValue.Ticks + TimeSpan.TicksPerDay && preview.SavedUtcTicks <= DateTime.MaxValue.Ticks - TimeSpan.TicksPerDay
                        ? new DateTime(preview.SavedUtcTicks, DateTimeKind.Utc).ToLocalTime().ToString("MMM d HH:mm", CultureInfo.InvariantCulture)
                        : Invariant($"t{preview.Tick}");
                    UiParts.SetText(row.Timestamp, when);
                }
                else
                {
                    UiParts.SetText(row.Meta, string.IsNullOrWhiteSpace(info.Refusal) ? "Unreadable or incompatible save." : info.Refusal);
                    row.Meta.Color = UiStyle.Danger;
                    UiParts.SetText(row.Pills, preview != null ? Invariant($"FORMAT {preview.FormatVersion}") : "CORRUPT");
                    row.Pills.Color = UiStyle.Danger;
                    UiParts.SetText(row.Timestamp, string.Empty);
                }

                bool canOverwrite = Mode == SaveLoadMode.Save && (preview == null || preview.SlotKind == SaveSlotKind.Manual);
                bool canLoad = Mode == SaveLoadMode.Load && info.IsReadable && info.IsCompatible;
                row.ActionButton.Text = Mode == SaveLoadMode.Save ? "Overwrite" : "Load";
                row.ActionButton.IsEnabled = Mode == SaveLoadMode.Save ? canOverwrite : canLoad;
            }

            VisibleRowCount = visible;
            _emptyText.Visible = _saves.Count == 0;
            _pageRow.Visible = totalPages > 1;
            if (_pageRow.Visible)
            {
                UiParts.SetText(_pageText, Invariant($"Page {_page + 1} / {totalPages}"));
                PrevPageButton.IsEnabled = _page > 0;
                NextPageButton.IsEnabled = _page < totalPages - 1;
            }
        }

        private static string BuildPills(SavePreview preview)
        {
            var pills = string.Empty;
            if (preview.InArrears) pills = "ARREARS";
            if (preview.LoanBalance > 0) pills = pills.Length == 0 ? "LOAN" : pills + " · LOAN";
            if (preview.GateBreached) pills = pills.Length == 0 ? "BREACHED" : pills + " · BREACHED";
            return pills;
        }

        private void OnSaveClicked()
        {
            string name = SlotNameBox.Text?.Trim();
            if (string.IsNullOrEmpty(name))
            {
                SetStatus("Enter a save name first.", isError: true);
                return;
            }
            string slug = SaveGameService.ResolveManualSlug(name);
            for (int i = 0; i < _saves.Count; i++)
            {
                var info = _saves[i];
                string existingSlug = Path.GetFileNameWithoutExtension(info.FileName);
                if (string.Equals(existingSlug, slug, StringComparison.OrdinalIgnoreCase))
                {
                    Ask(PendingKind.Overwrite, name, name, $"Overwrite '{name}'? The previous save will be replaced.");
                    return;
                }
            }
            ClearPending();
            SaveSlotRequested?.Invoke(name);
            SetStatus($"Saving '{name}'...");
        }

        private void OnRowAction(int index)
        {
            var info = _rows[index].Info;
            if (string.IsNullOrEmpty(info.Path)) return;
            string display = _rows[index].Title.Text;
            if (Mode == SaveLoadMode.Save)
            {
                Ask(PendingKind.Overwrite, display, display, $"Overwrite '{display}'? The previous save will be replaced.");
            }
            else
            {
                Ask(PendingKind.Load, info.Path, display, _warnUnsaved ? $"Load '{display}'? Unsaved progress is lost." : $"Load '{display}'?");
            }
        }

        private void OnRowDelete(int index)
        {
            var info = _rows[index].Info;
            if (string.IsNullOrEmpty(info.Path)) return;
            string display = _rows[index].Title.Text;
            Ask(PendingKind.Delete, info.Path, display, $"Delete '{display}'? This cannot be undone.");
        }

        private void Ask(PendingKind kind, string target, string display, string message)
        {
            _pending = kind;
            _pendingTarget = target;
            _pendingDisplay = display;
            UiParts.SetText(_confirmText, message);
            ConfirmButton.Text = kind == PendingKind.Delete ? "Delete" : kind == PendingKind.Overwrite ? "Overwrite" : "Load";
            _confirmBar.Visible = true;
            Window.Veil.UpdateLayout();
            Window.SnapToPixels();
        }

        public void ClearPending()
        {
            _pending = PendingKind.None;
            _pendingTarget = null;
            _pendingDisplay = null;
            _confirmBar.Visible = false;
        }

        private void ExecutePending()
        {
            var kind = _pending;
            string target = _pendingTarget;
            string display = _pendingDisplay;
            ClearPending();
            switch (kind)
            {
                case PendingKind.Overwrite:
                    SaveSlotRequested?.Invoke(target);
                    SetStatus($"Saving '{display}'...");
                    break;
                case PendingKind.Load:
                    LoadFileRequested?.Invoke(target);
                    break;
                case PendingKind.Delete:
                    DeleteRequested?.Invoke(target);
                    break;
            }
        }
    }
}
