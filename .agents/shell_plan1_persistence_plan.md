# Epic SHELL — Plan 1 (`SHL-1`): Core Emergency Loan, Format `19` & Multi-Slot Persistence

- **Status:** DONE & verified (2026-12-28) on branch `feat/shell-core-saves` (`0` warnings KNI & MonoGame, `golden check` `3/3` exact unchanged, `soak` `21/21`, `440/440` Core, `752/752` clean container Client with `0` changed baselines).
- **Epic:** [docs/epics/epic-shell.md](../docs/epics/epic-shell.md) (`ACTIVE`).
- **Complexity:** Possibly Complex (save format bump to `19`, two new player-invoked Core commands + ledger flows, multi-slot save container with embedded preview, `ClientSettings` & `KeyBindings` schema).

---

## Phase 1A — Emergency Caravan Loan (Core)
**Complexity:** Possibly Complex (new Core economy commands, save block fields, ledger faucet/sink, caravan visit hook)

- **SHL-1.1 Add `LoanTuning` and `Market` loan state** `[Possibly Complex: authoritative saved economy state & ledger flows]`
  - Add immutable `LoanTuning` struct on `EconomyTuning` (`dotnet/Simpiens.Core/Simulation/Economy/EconomyTuning.cs`):
    - `Principal = 200`, `RepayTotal = 240` (`20%` flat interest, no compounding), `InstallmentPerVisit = 60`, `LowTreasuryThreshold = 100`, `MaxActiveLoans = 1`.
    - Expose `EconomyTuning.Loan` (`LoanTuning.Default`) and `WithLoan(in LoanTuning loan)`.
  - Add `CaravanLoanBalance` (`uint`) and `CaravanLoanTakenCount` (`uint`) on `Market` (exposed read-only on `ISimulationManager` / `Market`), persisted in `EconomySave` (`dotnet/Simpiens.Core/Simulation/Persistence/EconomySave.cs`).
  - Add ledger constants on `EconomyLedger` / `SupplyService`: `CaravanLoanFaucetName = "CaravanLoan"` and `LoanRepaymentSinkName = "LoanRepayment"`.
  - Implement on `Market`:
    - `CanRequestLoan(out string reason)`: eligible when `stall.IsActive`, `CaravanLoanBalance == 0`, and (`stall.InArrears || stall.TreasuryGold < tuning.Loan.LowTreasuryThreshold`).
    - `RequestLoan(EntityId stallId, uint currentTick)`: validates eligibility, credits `Principal` (`200g`) to stall treasury, sets `CaravanLoanBalance = RepayTotal` (`240g`), clears `stall.InArrears = false`, increments `CaravanLoanTakenCount`, records `RecordFaucet(Principal, CaravanLoanFaucetName)`, records `ChronicleEventType.LoanTaken`.
    - `RepayLoan(EntityId stallId, uint amount, uint currentTick)`: player early repayment (`amount == 0` means full balance capped by available treasury); deducts `paid = min(requested, CaravanLoanBalance, stall.TreasuryGold)`, lowers `CaravanLoanBalance`, records `RecordSink(paid, LoanRepaymentSinkName)`, records `ChronicleEventType.LoanRepaid` (with `ExtraData` indicating remaining balance / paid amount).
    - `PayLoanInstallment(TradeStallData stall, uint currentTick)`: automatic caravan-visit garnishment — if `CaravanLoanBalance > 0`, takes `min(InstallmentPerVisit, CaravanLoanBalance, max(0, stall.TreasuryGold - WorkingCapital))`, records `LoanRepayment` sink, updates balance, emits `LoanRepaid` when paid off (or notable installment event/log).
  - Verify `Market.Reset()` clears loan fields and `CaptureTo`/`RestoreFrom` round-trips them cleanly.

- **SHL-1.2 Wire typed commands & caravan visit order** `[Possibly Complex: typed InfluenceEvent dispatch & tick boundary]`
  - Append to `InfluenceCommandType` (`dotnet/Simpiens.Core/Intervention/InfluenceEvent.cs`):
    - `RequestLoan = 21` (`RequestLoanCommand(EntityId stallId)`)
    - `RepayLoan = 22` (`RepayLoanCommand(EntityId stallId, uint amount)`)
    - Add `CreateRequestLoan` / `CreateRepayLoan` factories and `CommandName` entries.
  - Dispatch both in `SimulationManager.cs` right beside `AnswerPetition` (`line ~929`).
  - Extend `ISupplyHost` + `SimulationManager` adapter with `PayLoanInstallment(TradeStallData stall, uint currentTick)`.
  - In `SupplyService.TickCaravan` (`dotnet/Simpiens.Core/Simulation/Economy/SupplyService.cs:220-228`), call `stall = host.PayLoanInstallment(stall, currentTick)` immediately after `RestockSupplies(stall, currentTick, host, food: true)` and before `PayWages`, leaving `WorkingCapital` (`80g`) untouched so the stall never starves export buying.

- **SHL-1.3 Chronicle events, formatting & Merchant arrears copy fix** `[Basic]`
  - Append `LoanTaken = 68` and `LoanRepaid = 69` to `ChronicleEventType` (`dotnet/Simpiens.Core/Narrative/ChronicleEvent.cs`).
  - Format both in `TemplateNarrativeFormatter.cs` using warm in-world prose.
  - Categorize both as `Economy` in `ChronicleCategories.cs`.
  - Fix stale copy in `MerchantModel.cs:139`: replace `"(in arrears: not buying salvage)"` with accurate F9 wording (`"(in arrears: buying export salvage only)"`).

---

## Phase 1B — Format `19` Self-Contained Save Container & Fast Preview
**Complexity:** Possibly Complex (save format bump, binary framing, preview reader)

- **SHL-1.4 Bump `SessionSaveHeader` to format `19`** `[Possibly Complex: save format version bump]`
  - Update `SessionSaveHeader.CurrentFormatVersion = 19` (`dotnet/Simpiens.Core/Simulation/Persistence/SessionSaveHeader.cs`) with clear version comment.
  - Add metadata properties on `SessionSaveHeader`:
    - `string OutpostName { get; set; }` (defaults to `"Outpost"` when null/empty)
    - `string SlotName { get; set; }`
    - `SaveSlotKind SlotKind { get; set; }` (`public enum SaveSlotKind : byte { Manual = 0, Quick = 1, Auto = 2 }`)
    - `long SavedUtcTicks { get; set; }`
  - Determinism rule: `SessionHost.Capture()` keeps `SavedUtcTicks = 0` so two captures at the same tick remain 100% byte-identical; `SaveGameService` populates `SavedUtcTicks = DateTime.UtcNow.Ticks` only when encoding to disk.
  - Expose `OutpostName` on `SessionHost` (default `"Outpost"`, settable for New Game and restored on `TryRestore`).

- **SHL-1.5 Add `SavePreview` & update `SaveFile` container** `[Possibly Complex: binary framing & header-only scan]`
  - Add `[MemoryPackable] public sealed partial class SavePreview` holding:
    - `FormatVersion`, `SessionId`, `Seed`, `Tick`, `Day`, `Hour`, `OutpostName`, `SlotName`, `SlotKind`, `SavedUtcTicks`, `TreasuryGold`, `LoanBalance`, `LivingCrawlers`, `GuildMembers`, `GateBreached`, `InArrears`.
    - Static factory `SavePreview.From(SessionSave save)` deriving `Day`/`Hour` via `DayClock`, `TreasuryGold`/`InArrears` from primary stall, `LoanBalance` from `Economy`, `LivingCrawlers`/`GuildMembers`/`GateBreached` from saved blocks.
  - Update `SaveFile` (`dotnet/Simpiens.Core/Simulation/Persistence/SaveFile.cs`):
    - Keep `SaveFile.HeaderSize == 24` (`"SIMPSAVE"` magic, `FormatVersion`, `PayloadLength`, FNV-1a `Checksum`).
    - Payload bytes under format `19`: `[4B LE PreviewLength] [PreviewBytes] [SessionSaveBytes]`.
    - Preserve exact round-trip: `Encode(Decode(bytes))` produces identical bytes.
    - Add `SaveFile.TryReadPreview(ReadOnlySpan<byte> data, out SavePreview preview, out string refusal)`, `TryReadPreview(Stream stream, out SavePreview preview, out string refusal)`, and `TryReadPreview(string path, out SavePreview preview, out string refusal)` — reading only `28 + PreviewLength` bytes from disk without reading or deserializing the full `SessionSave` payload.

- **SHL-1.6 Reconcile historical format-pin validators** `[Basic]`
  - Update `AspirationsValidator.cs:35`, `DrifterArchetypeValidator.cs:34`, and `BondsValidator.cs:35` from `CurrentFormatVersion == 18` to `>= 18` so they still assert no regression while allowing format `19`.
  - Pin `SessionSaveHeader.CurrentFormatVersion == 19` in the new `ShellSaveValidator` (`SHL-1.9`).

---

## Phase 1C — Multi-Slot `SaveGameService`, `ClientSettings` & Keybind Serialization
**Complexity:** Possibly Complex (multi-slot file management, settings & keybind persistence, hotkey move)

- **SHL-1.7 Extend `ISaveGameService` / `SaveGameService` for multi-slot & rolling autosaves** `[Possibly Complex: atomic multi-slot persistence & directory scanning]`
  - Preserve existing `QuickSavePath`, `HasQuickSave`, `IsSaving`, `QuickSaveAsync()`, `QuickSave()`, `QuickLoad()` APIs unchanged in behavior.
  - Add `SaveSlotInfo` record/struct (`Path`, `FileName`, `Preview`, `IsReadable`, `IsCompatible`, `Refusal`).
  - Add methods on `ISaveGameService` and `SaveGameService`:
    - `SaveSlot(string slotName, SaveSlotKind kind = SaveSlotKind.Manual)` and `SaveSlotAsync(...)` with safe filename slug sanitization (preventing path traversal / invalid characters, writing atomically via `.tmp` + `File.Replace`).
    - `AutoSave()` and `AutoSaveAsync()` rotating `autosave-1.simsave`, `autosave-2.simsave`, `autosave-3.simsave` (picking the first empty slot or the oldest `SavedUtcTicks` slot).
    - `LoadFile(string path)` (reads, verifies format + checksum, restores session).
    - `TryInspectFile(string path, out SavePreview preview, out string refusal)` (fast header-only read, used by `SHL-2` for cross-seed restart before loading).
    - `ListSaves()` (scans `*.simsave`, reads previews via `SaveFile.TryReadPreview`, marks unreadable/incompatible files gracefully instead of crashing, sorts newest-first by `SavedUtcTicks` then `Tick`).
    - `DeleteSave(string path)` (confines deletion strictly to files inside `Directory`).
    - `GetLatestCompatibleSave()` (first readable, compatible entry from `ListSaves()`, used by Title Screen `Continue`).

- **SHL-1.8 Extend `ClientSettings`, `KeyBindings` & `InputAction` hotkeys** `[Possibly Complex: settings schema & F5/F9 hotkey reassignment]`
  - Extend `ClientSettings` (`dotnet/Simpiens.Client/ClientSettings.cs`) with version-tolerant `key=value` parsing, clamping, and safe defaults:
    - `UiScalePercent` (`ui.scale`, allowed `{ 100, 115, 125, 150 }`, default `100`)
    - `SnapZoom` (`display.snap_zoom`, default `true`)
    - `UiMotion` (`display.ui_motion`, default `true`)
    - `AudioMuteWhenUnfocused` (`audio.mute_unfocused`, default `true`)
    - `CameraPanSpeedPercent` (`camera.pan_speed`, clamped `50..200`, default `100`)
    - `EdgeScroll` (`camera.edge_scroll`, default `false`)
    - `AutosaveMode` (`gameplay.autosave`: `Off | DailyDawn | EveryTwoDays | CaravanVisits`, default `DailyDawn`)
    - `PauseOnCrisis` (`gameplay.pause_on_crisis`, default `true`)
    - `ObjectivesGuide` (`gameplay.objectives`, default `true`)
    - `MorningCard` (`gameplay.morning_card`, default `true`)
    - `KeyBindingsOverrides` (`bind.<InputAction>=<Key1>,<Key2>`), preserving unknown/future lines gracefully.
  - Add helper methods on `KeyBindings`: `ApplyOverrides(IReadOnlyDictionary<InputAction, Keys[]>)`, `ToOverrides()`, `GetKeysFor(InputAction)`, `ResetToDefaults()`, `BindSlot(InputAction, int slot, Keys key, out InputAction? displaced)`.
  - Append `QuickSave` and `QuickLoad` to the end of `InputAction` (`dotnet/Simpiens.Presentation/InputActions.cs`) so no existing enum integer moves; wire `QuickSavePressed` / `QuickLoadPressed` in `KeyInput`.
  - Default bindings in `KeyBindings.Default()`: `Keys.F5` → `InputAction.QuickSave`, `Keys.F9` → `InputAction.QuickLoad`, move Debug `InputAction.DemoCutscene` from `Keys.F9` to `Keys.F10`.
  - Update `CameraTests.cs:261-262` (which currently presses `Keys.F9` expecting `DemoCutscenePressed`) to press `Keys.F10` and verify `F5`/`F9` map to `QuickSave`/`QuickLoad`.
  - Wire `F5`/`F9` in `PlayScreen.Update` to queue `HostCommand.QuickSave` / `HostCommand.QuickLoad` when `SaveGame` is available (and check `KeyHelpOverlay.Words`).

---

## Phase 1D — Validators, Live DoD Scenario & Verification Gate
**Complexity:** Basic (copying existing validator/scenario test conventions)

- **SHL-1.9 Add Core & Client unit validators** `[Basic]`
  - `dotnet/Simpiens.Testing.Core/Economy/CaravanLoanValidator.cs` (eligibility, 1-loan cap, `200g`/`240g` flat interest, immediate `InArrears` clear, caravan garnishment respecting `WorkingCapital`, early `RepayLoan` partial/full, refusal cases, ledger conservation == `0`).
  - `dotnet/Simpiens.Testing.Core/Persistence/ShellSaveValidator.cs` (format `19` pin, `SavePreview.From`, fast `SaveFile.TryReadPreview` header-only read, `Encode(Decode(x))` byte identity, multi-slot manual/quick/rolling-3 autosave rotation, slug sanitization, delete confinement, corrupt/wrong-format file listing & refusal).
  - `dotnet/Simpiens.Client.Tests/ClientSettingsTests.cs` (round-trip of all new settings, out-of-range clamping, malformed-file resilience, `KeyBindings` dual-slot overrides, conflict displacement, `ResetToDefaults`, `F5`/`F9`/`F10` defaults).

- **SHL-1.10 Add live DoD scenario & run full `SHL-1` verification gate** `[Basic]`
  - `dotnet/Simpiens.Core.Tests/CaravanLoanScenarioTests.cs`: live emergence on the real `OutpostSession` (nothing injected — typed commands only): push treasury low / into arrears, invoke `RequestLoan` via `InfluenceEvent.CreateRequestLoan`, verify `InArrears` clears and salvage buying resumes, advance past caravan visits verifying auto-garnishment reduces `CaravanLoanBalance` while keeping `WorkingCapital`, perform a mid-loan format-`19` save/load verifying byte-identical restoration (including `LoanBalance` and `OutpostName`), finish with `RepayLoan`, assert `EconomyLedger.ValidateConservation` discrepancy == `0`.
  - Run full verification gate:
    1. `dotnet build dotnet/Simpiens.slnx` (**0 warnings, 0 errors**)
    2. `dotnet build dotnet/Simpiens.Desktop -p:XnaFramework=MonoGame` (**0 warnings, 0 errors**)
    3. `dotnet run --project dotnet/Simpiens.Host -- golden check --baseline Baselines/golden-world-hash.txt` (**3/3 exact unchanged**)
    4. `dotnet run --project dotnet/Simpiens.Host -- soak` (**21/21 PASS**)
    5. `dotnet test dotnet/Simpiens.Core.Tests` (all pass, incl. `CaravanLoanScenarioTests` & `AtlasExporterTests`)
    6. `scripts/test-client-in-container.sh` (clean, **0** changed baselines, **0** alloc bytes)

---

## Re-plan if:
- Any `golden check` hash moves or any `EconomySoak` band fails (loan code must be strictly unreachable without explicit `RequestLoan` command).
- `SaveFile.TryReadPreview` fails to stay backward-clean with `SaveFileValidator` tests or breaks `SaveFile.HeaderSize == 24`.
- `KeyBindings` override parsing introduces any collision with existing `ClientSettingsTests` or `CameraTests` beyond the planned `F9` → `F10` move for `DemoCutscene`.
- `Simpiens.Client` or `Simpiens.Desktop` MonoGame build emits any warning.
