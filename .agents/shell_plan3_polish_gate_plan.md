# Epic SHELL — Plan 3 (`SHL-3`): 4-Tab Settings, UI Scale, Key Rebinding, Objectives Guide, Loan Banner & `SHL-G` Gate

- **Complexity:** Possibly Complex (Gum canvas-zoom scaling, raw key capture UX, live `ObjectivesModel` derivation, `MerchantWindow` loan/arrears banner, `SHL-G` live client gate, close-out)
- **Status:** DONE (2026-12-28) on branch `feat/shell-core-saves` (Plans 1–2 at `b146be8d` / `eab7ba9f`; verified `440/440` Core, `766/766` clean container Client, `3/3` golden, `21/21` soak, format `19`, `0` alloc bytes, `0` unintended baseline diffs, 7 720p captures visually inspected, KNI & MonoGame `0` warnings).
- **Source:** [docs/epics/epic-shell.md](../docs/epics/epic-shell.md) (`D8`–`D13`).
- **Scope constraint:** Commit locally on `feat/shell-core-saves`. No push or PR until requested.

---

## Phase 3A — UI Scale, Camera Pan/Edge Scroll & Pause-on-Crisis
**Complexity:** Possibly Complex (Gum `EnableExpandToWindow(zoom)` clamping, tooltip/context scaling, crisis auto-pause)

- **SHL-3.1 Gum canvas-zoom UI Scale** `[Possibly Complex: coordinates scaling across Gum, Tooltips, and MapContextMenu]`:
  - `UiLayer.cs`: add `ClampUiScalePercent`, `RequestedScalePercent`, `AppliedScalePercent`, `Scale`, `ApplyScale`, and optional `uiScalePercent` parameter on `Initialize`.
  - `Tooltips.cs`: use `XRespectingGumZoomAndBounds()` / `YRespectingGumZoomAndBounds()` and scale clamp bounds by `1 / UiLayer.Scale`.
  - `MapContextMenu.cs`: add `UiScale` property and divide `ScreenPosition` by `UiScale`.
- **SHL-3.2 Camera pan speed, edge scroll & options** `[Basic]`:
  - `CameraInput.cs`: add `PanSpeedScale` (`0.5..2.0`) and `EdgeScroll` (`false` default, `16px` margin).
  - `ClientOptions.cs`, `Program.cs`, `WorldView.cs`: wire `UiScalePercent`, `CameraPanSpeedPercent`, `EdgeScroll`, `PauseOnCrisis`, and `KeyBindingOverrides`.
- **SHL-3.3 Pause on Crisis** `[Possibly Complex: alert edge detection and HUD indicator]`:
  - `AlertModel.cs`: track `_lastSeenCrisisId` / `_seededCrisis`, expose `NewlyTriggeredCrisis` and `ConsumeTriggeredCrisis()`.
  - `HeaderModel.cs`, `HeaderBar.cs`, `DashboardView.cs`, `Screens.cs`: add `CrisisPauseReason` and centered red-bordered `CrisisBanner` below the header; auto-pause on new `AlertSeverity.Crisis` when `PauseOnCrisis` is on.

---

## Phase 3B — 4-Tab `SettingsModal`, Dual-Slot Key Rebinding & `KeyHelpOverlay`
**Complexity:** Possibly Complex (raw key capture, conflict reassignment, 4-tab layout at 720p)

- **SHL-3.4 Raw key capture & `KeyHelpOverlay` link** `[Possibly Complex: raw keyboard state edge detection]`:
  - `ClientInput.cs`: add `IRawKeySource` (`BeginKeyCapture`, `TryConsumeNewKey`) and implement on `ClientInput` (and `ScriptedInput` in `UiTestInput.cs`).
  - `KeyHelpOverlay.cs`: expose `ActionWords` / `KeyName` and add `EditInSettingsButton` raising `EditRequested` (opens Controls tab).
- **SHL-3.5 4-Tab `SettingsModal` & live persistence** `[Possibly Complex: 4 tabs, paginated rebind list, live settings sync]`:
  - Expand `SettingsModal.cs` (`560f`) to `Display`, `Audio`, `Gameplay`, and `Controls` tabs with `UiParts.TopRow` inside columns.
  - Wire every toggle/slider/rebind and resize re-clamp in `SimpiensGame.cs`, persisting via `PersistShellSettings`.

---

## Phase 3C — Onboarding (`WelcomeCard` + `ObjectivesView`) & Merchant Loan/Arrears Banner
**Complexity:** Possibly Complex (derived live milestones, zero-overlap top-right stacking, loan UI keeping baseline unchanged)

- **SHL-3.6 Day-1 Welcome Card & 6-milestone Objectives guide** `[Possibly Complex: derived milestones and click navigation]`:
  - Add `ObjectivesModel.cs`, `ObjectivesView.cs` (inside `ExpeditionTracker.Column()`), and `WelcomeCardView.cs`.
  - Wire `Objectives` and mutable `EnableMorningCard` into `DashboardModel` / `ClientSession` / `DashboardView` / `PlayScreen`.
- **SHL-3.7 Merchant Loan & Arrears Recovery banner** `[Possibly Complex: preserves existing merchant render baseline when hidden]`:
  - Expose loan/arrears properties, `RequestLoan()`, `RepayLoan()`, and `OnPricesApplied` on `MerchantModel.cs`.
  - Add conditional `_loanBanner` in `MerchantWindow.cs` trimming `GoodsList.Height` only while visible so `render-outpost-merchant-t300.png` stays pixel-identical.

---

## Phase 3D — `SHL-G` Gate, Visual Captures, Full Verification & Close-Out
**Complexity:** Possibly Complex (end-to-end client gate, 4 new 720p captures, epic close-out)

- **SHL-3.8 `ShellClientGateTests` & `UiTextTests` sweep** `[Possibly Complex: covers all 4 tabs, UI scale, key capture, crisis pause, onboarding, loan, zero-alloc]`:
  - Create `dotnet/Simpiens.Client.Tests/ShellClientGateTests.cs` (7 tests incl. 4 720p captures).
  - Expand `UiTextTests.cs` across all new tabs/cards/banners.
- **SHL-3.9 Build, test, inspect renders, close out & commit** `[Basic]`:
  - Verify KNI & MonoGame builds (0 warnings), `golden check` (3/3), `soak` (21/21), `Simpiens.Core.Tests` (440/440), `scripts/test-client-in-container.sh` (all pass, 0 unintended baseline diffs, 0 alloc bytes).
  - Inspect all 4 `render-shell-*.png` captures via `read_file`.
  - Reconcile `docs/ROADMAP.md`, `docs/epics/epic-shell.md`, `.agents/curentfocus.txt`, `.agents/architecture_history.md`, `AGENTS.md`, and this plan; re-run `AtlasExporterTests` (2/2).
  - Commit cleanly on `feat/shell-core-saves` (no push, no PR).
