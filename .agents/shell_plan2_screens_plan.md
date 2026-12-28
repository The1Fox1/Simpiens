# Epic SHELL — Plan 2 (`SHL-2`): Title Screen, New Game, Pause Menu, Save/Load Browser & Autosaves

- **Complexity:** Possibly Complex (multi-screen `ScreenStack` flow, deferred cross-seed session restart-and-load coordination, new Lantern & Stone modals, retiring `HeaderBar.Menu` and migrating 5 test files)
- **Status:** DONE (2026-12-28) on branch `feat/shell-core-saves` (cut from `main` `85ebed1a`; Plan 1 `SHL-1` complete at `b146be8d`). Verified: KNI & MonoGame `0` warnings/`0` errors, `golden check` `3/3` exact, `Simpiens.Core.Tests` `440/440` PASS, `scripts/test-client-in-container.sh` `758/758` PASS (`0` changed baselines, `0` steady-frame alloc bytes), and all 3 720p captures (`render-shell-title-720p.png`, `render-shell-pause-720p.png`, `render-shell-saveload-720p.png`) visually inspected and verified clean.
- **Source:** [docs/epics/epic-shell.md](../docs/epics/epic-shell.md) (`D3`–`D7`, `D13`).
- **Scope constraint:** Commit cleanly on `feat/shell-core-saves`. No push or PR until requested.

---

## Phase 2A — Foundations & Autosaves
**Complexity:** Possibly Complex (new `HostCommandType` values, `WorldScene` lighting override, `ClientOptions` boot flags, autosave scheduler, `UiParts.TextBox`)

- **SHL-2.1 Diorama lighting override & seed hashing** `[Basic]`:
  - Add `public long? LightingTickOverride { get; set; }` to `WorldScene.cs` and use `LightingTickOverride ?? frame.Tick` in `AddNight`, `AddLights`, and `AddEmissives`.
  - Add `dotnet/Simpiens.Presentation/SeedHash.cs` (`Parse(string, ulong fallback)` supporting numeric seeds or non-zero 64-bit FNV-1a text hashing, plus `NextRandom()` returning an 8-digit positive seed).
- **SHL-2.2 Host commands, outpost name & save-slot model** `[Possibly Complex: extends HostCommand and DashboardModel]`:
  - Extend `HostCommands.cs` with `AutoSave`, `SaveSlot` (`SlotName`, `SlotKind`), and `LoadFile` (`FilePath`).
  - Expose `OutpostName` on `DashboardContext`; update `HeaderModel.Place` to return `OutpostPlace` when blank/`"Outpost"`, otherwise `$"Floor 1 · {OutpostName}"`.
  - Add `SaveSlot`, `AutoSave`, and `LoadFile` on `SaveSlotModel`.
- **SHL-2.3 Boot options, autosave scheduler & UI primitives** `[Possibly Complex: dirty-save tracking and Gum TextBox baked-font styling]`:
  - Extend `ClientOptions.cs` with `StartAtTitle`, `OutpostName`, `ObjectivesGuide`, `Autosave` (default `Off` for tests), `SuppressExit`, and `Clone()`.
  - Update `Simpiens.Desktop/Program.cs` with `--play` bypass (also bypass title on `--seed`, `--session`, `--ticks-per-frame`) and apply persisted `ClientSettings` values.
  - Add `dotnet/Simpiens.Client/AutosaveScheduler.cs` (`Off` / `DailyDawn` at `06:00` Day 2+ / `EveryTwoDays` / `CaravanVisits`, `OutpostSession` only, never on Title Screen).
  - Update `ClientSession.cs`: stamp `Simulation.Host.OutpostName`, track `_lastSavedTick` / `HasUnsavedProgress` / `MarkSaved()`, handle `SaveSlot`/`AutoSave`/`LoadFile` in `Apply(...)`, and tick `Autosave`.
  - Add optional `bool fullScreenVeil = false` to `Window(...)` and `UiParts.TextBox(...)` recursively styling internal `TextRuntime`s to `UiText.Body` (1:1 baked Inter).

---

## Phase 2B — Title Screen & New Game Modal
**Complexity:** Possibly Complex (live isometric diorama framing, screen-stack layering, SFX suppression on title)

- **SHL-2.4 `NewGameModal`** `[Possibly Complex: Gum TextBox input and session selector]`:
  - Add `dotnet/Simpiens.Client/Ui/NewGameModal.cs`: Outpost Name, Seed + Random + live parsed seed preview, Objectives Guide toggle, Debug-only session toggle (when `Sessions.Count > 1`), `Start Outpost` / `Cancel`.
- **SHL-2.5 `TitleScreen`** `[Possibly Complex: live diorama framing and ambient bed]`:
  - Add `dotnet/Simpiens.Client/TitleScreen.cs` (`Covers => false`, `AdvancesWorld => true`): dusk isometric Floor 1 diorama (`LightingTickOverride = DayClock.Hours(14)`), step ~60 ticks once on initial title boot, frame `Floor1Layout.Hearth` offset right of a `360px` left Lantern & Stone sidebar + vignette.
  - Menu actions: `Continue` (latest compatible save + preview summary line, primary amber when available), `New Game`, `Load Game`, `Settings`, `Quit`. Suppress world one-shot SFX on Title Screen while keeping calm ambient hearth audio.

---

## Phase 2C — Pause Menu, Save/Load Browser, Settings v1 & `HeaderBar.Menu` Retirement
**Complexity:** Possibly Complex (cross-seed restart-and-restore, retiring `HeaderBar.Menu`, unsaved-progress quit safety)

- **SHL-2.6 `SettingsModal` v1 (`Display` & `Audio`)** `[Possibly Complex: migrates window size and audio controls from HeaderBar.Menu]`:
  - Add `dotnet/Simpiens.Client/Ui/SettingsModal.cs` with `Display` tab (`WindowSizeButtons` + `FullScreenButton`) and `Audio` tab (4 volume sliders + `MuteAudioButton`), `BindWindowSize` & `BindAudioSettings`, flushing debounced audio saves on close.
- **SHL-2.7 `SaveLoadModal`** `[Possibly Complex: pooled slot cards, overwrite/load/delete inline confirmations]`:
  - Add `dotnet/Simpiens.Client/Ui/SaveLoadModal.cs` (`Save` / `Load` modes, slot name box, Quick Save button, pooled up to 24 `SaveSlotRow` cards with kind badges, day/time/gold/crawler/guild previews, `LOAN`/`ARREARS`/`BREACHED` pills, inline confirm bar, refusal status line).
- **SHL-2.8 `PauseMenuScreen`, `HeaderBar.Menu` retirement & `SimpiensGame` transitions** `[Possibly Complex: deferred restarts and Esc hierarchy]`:
  - Add `dotnet/Simpiens.Client/PauseMenuScreen.cs` (`Covers => false`, `AdvancesWorld => false`, `320px` centered frame): `Resume`, `Save Game`, `Load Game`, `Settings`, `Key Help (F1)`, `Quit to Title`, `Quit to Desktop`, inline unsaved-progress `Save & Quit` / `Quit Without Saving` / `Cancel` panel.
  - Retire `HeaderBar.Menu` dropdown (keep `MenuButton` + bottom-left `Status` pill); add `DashboardView.MenuRequested`; update `PlayScreen` `Esc` hierarchy (`MorningCard` -> `Help` -> `Dashboard.CloseWindow()` -> stop follow -> open `PauseMenuScreen`).
  - Wire `SimpiensGame.cs` to own shared `TitleScreen`, `PauseMenuScreen`, `NewGameModal`, `SaveLoadModal`, `SettingsModal`; deferred transitions `RequestStartNewGame`, `RequestLoadSaveFile` (cross-seed/session restart-and-restore), `RequestReturnToTitle`, and `RequestExit` (`SuppressExit` guard).

---

## Phase 2D — Tests, Visual Inspection & Verification Gate
**Complexity:** Possibly Complex (migrating 5 test files, visual review of 3 new 720p captures, zero-alloc gate)

- **SHL-2.9 Migrate existing tests & add `ShellScreensTests`** `[Possibly Complex: covers multi-screen flow and cross-seed restart]`:
  - Migrate `HeaderTests.cs`, `SaveAndSessionTests.cs`, `WindowSizeTests.cs`, `AudioPolishTests.cs`, and `UiTextTests.cs` (sweeping new screens/modals for 1:1 baked Inter faces).
  - Add `dotnet/Simpiens.Client.Tests/ShellScreensTests.cs` covering Title diorama, New Game custom name/hashed seed, Pause Menu `Esc` hierarchy + unsaved `Save & Quit`, Save/Load browser + overwrite/delete + cross-seed restart/load, rolling 3 autosaves, zero allocations on `TitleScreen` & `PlayScreen`, and writing `render-shell-title-720p.png`, `render-shell-pause-720p.png`, `render-shell-saveload-720p.png` into `render-output/`.
- **SHL-2.10 Verify, visually inspect renders, sync docs & commit** `[Basic]`:
  - Build `Simpiens.slnx` and `Simpiens.Desktop -p:XnaFramework=MonoGame` (0 warnings).
  - Run `golden check` (3/3 exact), `Simpiens.Core.Tests`, and `scripts/test-client-in-container.sh` (0 unintended baseline changes, 0 alloc bytes).
  - Inspect all 3 `render-shell-*.png` captures via `read_file` and fix any visual issues.
  - Update plan (`DONE`), `docs/ROADMAP.md`, `docs/epics/epic-shell.md`, `.agents/curentfocus.txt`; re-run `AtlasExporterTests`; commit cleanly on `feat/shell-core-saves` (no push, no PR).
